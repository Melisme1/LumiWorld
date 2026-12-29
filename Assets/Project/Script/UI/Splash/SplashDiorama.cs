using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds the splash island from <see cref="SplashStage"/>, far below the menu scene, and films it with its own camera
/// into a texture. Tiles drop onto the sea one by one, then their trees and rocks spring up.
/// Uses the light, ambient colours and viewing angle of the gameplay scene, so it looks like the island being played.
/// </summary>
public sealed class SplashDiorama
{
    private const float FirstDrop = 0.15f, DropDelay = 0.12f, DropSeconds = 0.42f, DropHeight = 10f;
    private const float PropDelay = 0.05f, PropSeconds = 0.32f;

    private sealed class Block
    {
        public Transform root;
        public Vector3 home;
        public readonly List<(Transform transform, Vector3 scale)> props = new List<(Transform, Vector3)>();
    }

    private readonly List<Block> blocks = new List<Block>();
    private readonly List<Light> mutedLights = new List<Light>();
    private readonly Vector3 origin;
    private Camera camera;
    private Scene litScene;
    private AmbientMode ambientMode;
    private Color sky, equator, ground;
    private bool fog;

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
            block.home = HexMetrics.HexToWorldPosition(new HexCoordinates(piece.q, piece.r));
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
        }

        AddLight("Sun", new Vector3(50f, -65f, 0f), new Color(1f, 0.949f, 0.839f), 1.5f, LightShadows.Soft);
        AddLight("Fill", new Vector3(40f, 120f, 0f), new Color(1f, 0.975f, 0.93f), 0.45f, LightShadows.None);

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
        fog = RenderSettings.fog;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.45f, 0.65f, 0.85f);
        RenderSettings.ambientEquatorColor = new Color(0.52f, 0.62f, 0.64f);
        RenderSettings.ambientGroundColor = new Color(0.38f, 0.44f, 0.49f);
        RenderSettings.fog = false;
        Root.SetActive(true);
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
            RenderSettings.fog = fog;
        }
        foreach (Light light in mutedLights) if (light != null) light.enabled = true;
        mutedLights.Clear();
        if (camera != null) camera.targetTexture = null;
        if (Root == null) return;
        if (Application.isPlaying) Object.Destroy(Root);
        else Object.DestroyImmediate(Root);
    }

    private static float Overshoot(float k)
    {
        float x = k - 1f;
        return 1f + 2.4f * x * x * x + 1.4f * x * x;
    }

    private void AddLight(string name, Vector3 angles, Color color, float intensity, LightShadows shadows)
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
    }
}
