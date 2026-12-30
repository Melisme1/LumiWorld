using System.Collections.Generic;
using LumiWorld.Acs;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds the splash island from <see cref="SplashStage"/>, far below the menu scene, and films it with its own camera
/// into a texture. Tiles drop onto the sea one by one, then their trees and rocks spring up.
/// Lit the way the gameplay scene is (see GlobalDayNightLightingController): same day/night palette, sea, shoreline foam,
/// colour grade and fireflies. The island is built during one short sunrise, from moonlight to daylight.
/// </summary>
public sealed class SplashDiorama
{
    private const float FirstDrop = 0.15f, DropDelay = 0.12f, DropSeconds = 0.42f, DropHeight = 10f;
    private const float PropDelay = 0.05f, PropSeconds = 0.32f;

    private sealed class Block
    {
        public Transform root;
        public Vector3 home;
        public HexCoordinates hex;
        public float top;   // height of the ground above the tile's base
        public readonly List<(Transform transform, Vector3 scale)> props = new List<(Transform, Vector3)>();
    }

    private readonly List<Block> blocks = new List<Block>();
    private readonly List<Light> mutedLights = new List<Light>();
    private readonly Vector3 origin;
    private Camera camera;
    private Scene litScene;
    private bool lit;
    private AmbientMode ambientMode;
    private Color sky, equator, ground;
    private float ambient;
    private bool fog;

    // Same set-up as GlobalDayNightLightingController on the MapBuilding sun.
    private const float SunIntensity = 1.5f, AmbientIntensity = 0.75f;
    private const float SeaClock = 100f;
    private Light sun, rim;
    private VolumeProfile grade;
    private ColorAdjustments colors;
    private Bloom glow;
    private IslandShoreline shore;
    private readonly HashSet<HexCoordinates> land = new HashSet<HexCoordinates>();
    private ParticleSystem fireflies;
    private ParticleSystem.Particle[] sparks;
    private Material fireflyMaterial;

    public GameObject Root { get; }
    public Camera Camera => camera;
    public float BuiltAt => FirstDrop + DropDelay * (blocks.Count - 1) + DropSeconds;

    public SplashDiorama(SplashStage stage, RenderTexture target, Vector3 origin)
    {
        this.origin = origin;
        Root = new GameObject("SplashDiorama");
        Root.SetActive(false); // nothing wakes up until its scripts and colliders are off
        Root.transform.position = origin;

        foreach (SplashStage.Piece piece in stage.pieces)
        {
            if (piece == null || piece.tile == null) continue;
            var block = new Block { root = new GameObject("Hex").transform };
            block.root.SetParent(Root.transform, false);
            block.hex = new HexCoordinates(piece.q, piece.r);
            block.home = HexMetrics.HexToWorldPosition(block.hex);
            block.top = piece.props.Count > 0 && piece.props[0] != null ? piece.props[0].position.y : 1f;
            Object.Instantiate(piece.tile, block.root, false).transform.localPosition = Vector3.zero;
            foreach (SplashStage.Prop prop in piece.props)
            {
                if (prop == null || prop.prefab == null) continue;
                Transform item = Object.Instantiate(prop.prefab, block.root, false).transform;
                item.localPosition = prop.position;
                item.localRotation = Quaternion.Euler(0f, prop.yaw, 0f) * item.localRotation;
                block.props.Add((item, item.localScale * prop.scale));
            }
            blocks.Add(block);
        }
        foreach (Collider collider in Root.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        foreach (MonoBehaviour script in Root.GetComponentsInChildren<MonoBehaviour>(true))
            if (script != null) script.enabled = false;

        if (stage.ocean != null)
        {
            GameObject sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
            sea.name = "Ocean";
            sea.GetComponent<Collider>().enabled = false;
            sea.transform.SetParent(Root.transform, false);
            sea.transform.localPosition = new Vector3(0f, -0.3f, 0f);
            sea.transform.localScale = new Vector3(30f, 1f, 30f);
            var surface = sea.GetComponent<MeshRenderer>();
            surface.sharedMaterial = stage.ocean;
            surface.shadowCastingMode = ShadowCastingMode.Off;
            shore = new IslandShoreline(surface, () => land);
        }

        sun = AddLight("Sun", new Vector3(50f, -65f, 0f), Color.white, SunIntensity, LightShadows.Soft);
        AddLight("Fill", Vector3.zero, new Color(1f, 0.975f, 0.93f), 0.57f, LightShadows.None)
            .transform.localRotation = new Quaternion(0.10284744f, 0.89620084f, -0.32619038f, 0.28257108f); // MapBuilding "Creature Fill Light"
        rim = AddLight("Sky rim", new Vector3(12f, 0f, 0f), Color.white, 0.22f, LightShadows.None);
        AddGrade();
        AddFireflies();

        var eye = new GameObject("SplashCamera", typeof(Camera));
        eye.transform.SetParent(Root.transform, false);
        camera = eye.GetComponent<Camera>();
        camera.targetTexture = target;
        camera.fieldOfView = 28f;
        camera.nearClipPlane = 1f;
        camera.farClipPlane = 120f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.10f, 0.42f, 0.55f, 1f);
        UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
        data.requiresDepthTexture = true;   // the sea draws its shoreline foam from depth
        data.requiresColorTexture = true;
        data.renderShadows = true;
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        SetTime(0f);
    }

    public void Activate(bool muteSceneLights)
    {
        if (muteSceneLights)
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                if (light.enabled && light.type == LightType.Directional) { light.enabled = false; mutedLights.Add(light); }

        litScene = SceneManager.GetActiveScene();
        ambientMode = RenderSettings.ambientMode;
        sky = RenderSettings.ambientSkyColor;
        equator = RenderSettings.ambientEquatorColor;
        ground = RenderSettings.ambientGroundColor;
        ambient = RenderSettings.ambientIntensity;
        fog = RenderSettings.fog;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.fog = false;
        lit = true;
        Root.SetActive(true);
        SetTime(0f);
    }

    public int LandedCount(float time) =>
        Mathf.Clamp(Mathf.FloorToInt((time - FirstDrop - DropSeconds) / DropDelay) + 1, 0, blocks.Count);

    public void SetTime(float time)
    {
        for (int i = 0; i < blocks.Count; i++)
        {
            Block block = blocks[i];
            float u = (time - FirstDrop - DropDelay * i) / DropSeconds;
            float landed = (u - 1f) * DropSeconds;
            // Falls with gravity, then dips and settles in the water.
            float height = u < 0f ? DropHeight
                : u < 1f ? DropHeight * (1f - u * u)
                : -0.22f * Mathf.Exp(-7f * landed) * Mathf.Sin(17f * landed);
            block.root.localPosition = block.home + new Vector3(0f, height, 0f);
            for (int p = 0; p < block.props.Count; p++)
            {
                float k = Mathf.Clamp01((landed - PropDelay * p) / PropSeconds);
                (Transform item, Vector3 scale) = block.props[p];
                item.gameObject.SetActive(k > 0f);
                item.localScale = scale * Mathf.Max(0.001f, Overshoot(k));
            }
        }

        land.Clear();
        for (int i = 0; i < LandedCount(time); i++) land.Add(blocks[i].hex);
        // Once another scene is active it owns the lighting; leave it alone.
        if (lit && litScene == SceneManager.GetActiveScene()) ApplyLight(time);
        shore?.Update(SeaClock + time);

        // Slow orbit, ending near the default gameplay angle.
        float turn = Mathf.SmoothStep(0f, 1f, time / 4f);
        Quaternion view = Quaternion.Euler(Mathf.Lerp(36f, 40f, turn), Mathf.Lerp(-46f, -28f, turn), 0f);
        camera.transform.SetPositionAndRotation(
            origin + new Vector3(0f, 0.6f, 0f) - view * Vector3.up * 0.55f - view * Vector3.forward * Mathf.Lerp(24f, 22.5f, turn), view);
    }

    public void Dispose()
    {
        // A different scene brings its own lighting; only put back what belongs to the scene we borrowed from.
        if (litScene.IsValid() && litScene == SceneManager.GetActiveScene())
        {
            RenderSettings.ambientMode = ambientMode;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;
            RenderSettings.ambientIntensity = ambient;
            RenderSettings.fog = fog;
            Shader.SetGlobalVector("_LumiCloudTint", Vector4.zero);
            Shader.SetGlobalVector("_LumiSeaTime", Vector4.zero);
            Shader.SetGlobalVector("_LumiAurora", Vector4.zero);
        }
        shore?.Dispose();
        shore = null;
        foreach (Light light in mutedLights) if (light != null) light.enabled = true;
        mutedLights.Clear();
        if (camera != null) camera.targetTexture = null;
        Release(Root);
        Release(fireflyMaterial);
        if (grade != null)
        {
            foreach (VolumeComponent component in grade.components) Release(component);
            Release(grade);
        }
    }

    private static void Release(Object item)
    {
        if (item == null) return;
        if (Application.isPlaying) Object.Destroy(item);
        else Object.DestroyImmediate(item); // editor previews
    }

    // =========================================================
    // LIGHT: moonlight -> sunrise -> daylight, with the game's own palette
    // =========================================================

    private static WorldLightingPalette PaletteAt(float time)
    {
        WorldLightingPalette night = WorldLightingPalette.Key(SkyMoment.Moonlight);
        WorldLightingPalette dawn = WorldLightingPalette.Key(SkyMoment.Sunrise);
        WorldLightingPalette noon = WorldLightingPalette.Key(SkyMoment.Daylight);
        night.yaw = 60f;   // the sun rises along one arc instead of swinging back and forth
        dawn.yaw = 104f;
        noon.yaw = 185f;
        return time < 2.1f
            ? WorldLightingPalette.Mix(night, dawn, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.0f, 2.1f, time)))
            : WorldLightingPalette.Mix(dawn, noon, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.1f, 3.4f, time)));
    }

    private void ApplyLight(float time)
    {
        WorldLightingPalette p = PaletteAt(time);
        sun.color = p.sun;
        sun.intensity = SunIntensity * p.intensity;
        sun.transform.rotation = Quaternion.Euler(p.pitch, p.yaw, 0f);
        rim.transform.rotation = Quaternion.Euler(12f, p.yaw - 99f, 0f);
        rim.color = Color.Lerp(p.sun, new Color(0.69f, 0.63f, 1f), p.lamps);
        rim.intensity = 0.22f + 0.32f * p.lamps + 0.31f * p.dusk;
        colors.postExposure.Override(0.115f + 0.16f * p.dusk + 0.055f * p.lamps);
        colors.contrast.Override(1f - 5f * p.lamps);
        colors.saturation.Override(-6f - 1.5f * p.lamps);
        glow.intensity.Override(0.32f + 0.15f * p.lamps + 0.11f * p.dusk);
        RenderSettings.ambientSkyColor = p.sky;
        RenderSettings.ambientEquatorColor = p.equator;
        RenderSettings.ambientGroundColor = p.ground;
        RenderSettings.ambientIntensity = AmbientIntensity * (1f - 0.06f * p.lamps);
        Shader.SetGlobalVector("_LumiCloudTint", p.cloud.linear - Color.white);
        Shader.SetGlobalVector("_LumiDeep", p.deep.linear);
        Shader.SetGlobalVector("_LumiShelf", p.shallow.linear);
        Shader.SetGlobalVector("_LumiGleam", p.reflection.linear);
        Shader.SetGlobalVector("_LumiSeaTime", new Vector4(SeaClock + time, p.lamps, p.dusk, 1f));
        Shader.SetGlobalVector("_LumiAurora", Vector4.zero);
        PlaceFireflies(time, p.lamps);
    }

    private void AddGrade()
    {
        var volume = new GameObject("Island atmosphere", typeof(Volume)).GetComponent<Volume>();
        volume.transform.SetParent(Root.transform, false);
        volume.isGlobal = true;
        volume.priority = 5f;
        grade = ScriptableObject.CreateInstance<VolumeProfile>();
        volume.sharedProfile = grade;
        colors = grade.Add<ColorAdjustments>();
        glow = grade.Add<Bloom>();
        glow.threshold.Override(1.04f);
        glow.scatter.Override(0.58f);
        grade.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
    }

    // Same look and motion as IslandNightLights, two per landed tile.
    private void AddFireflies()
    {
        var shader = Resources.Load<Shader>("VFX/LumiFirefly");
        if (shader == null) return;
        fireflies = new GameObject("Fireflies", typeof(ParticleSystem)).GetComponent<ParticleSystem>();
        fireflies.transform.SetParent(Root.transform, false);
        fireflies.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        sparks = new ParticleSystem.Particle[blocks.Count * 2];
        ParticleSystem.MainModule main = fireflies.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = sparks.Length;
        main.playOnAwake = false;
        ParticleSystem.EmissionModule emission = fireflies.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = fireflies.shape;
        shape.enabled = false;
        fireflyMaterial = new Material(shader);
        fireflies.GetComponent<ParticleSystemRenderer>().sharedMaterial = fireflyMaterial;
    }

    private void PlaceFireflies(float time, float strength)
    {
        if (fireflies == null) return;
        int count = 0, landed = strength > 0.04f ? LandedCount(time) : 0;
        for (int i = 0; i < landed * 2; i++)
        {
            Block block = blocks[i / 2];
            float seed = i * 4.31f, t = SeaClock + time + seed;
            float pulse = Mathf.SmoothStep(0f, 1f, 0.4f + 0.6f * Mathf.Sin(t * 1.73f + seed));
            sparks[count++] = new ParticleSystem.Particle
            {
                position = origin + block.home + new Vector3(0.75f * Mathf.Sin(0.8f * t), block.top + 0.78f + 0.25f * Mathf.Cos(t), 0.7f * Mathf.Cos(0.57f * t)),
                startSize = 1f, // the splash camera stands further back than the gameplay one
                startLifetime = 2f, remainingLifetime = 1f,
                startColor = new Color(1f, 0.72f, 0.16f, (0.16f + 0.84f * pulse) * strength)
            };
        }
        fireflies.SetParticles(sparks, count);
        if (!Application.isPlaying) fireflies.Simulate(0.001f, true, false, false); // still previews
    }

    private static float Overshoot(float k)
    {
        float x = k - 1f;
        return 1f + 2.4f * x * x * x + 1.4f * x * x;
    }

    private Light AddLight(string name, Vector3 angles, Color color, float intensity, LightShadows shadows)
    {
        var light = new GameObject(name, typeof(Light)).GetComponent<Light>();
        light.transform.SetParent(Root.transform, false);
        light.transform.localRotation = Quaternion.Euler(angles);
        light.type = LightType.Directional;
        light.color = color;
        light.intensity = intensity;
        light.shadows = shadows;
        light.shadowStrength = 0.85f;
        light.shadowBias = 0.015f;
        light.shadowNormalBias = 0.1f;
        return light;
    }
}
