using LumiWorld.Acs.TimeSystem;
using LumiWorld.Acs.Islands;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace LumiWorld.Acs
{
    // Scene-local, so a menu or the next world never inherits the previous world's palette.
    [DisallowMultipleComponent]
    public sealed class GlobalDayNightLightingController : MonoBehaviour
    {
        private struct DayBaseline
        {
            public Quaternion rotation;
            public Color sun, sky, equator, ground;
            public float intensity, ambient;
        }

        private static GlobalDayNightLightingController owner;
        private DayBaseline day;
        private Light sun;
        private GlobalDayNightRuntime cycle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= BindScene;
            SceneManager.sceneLoaded += BindScene;
        }

        private static void BindScene(Scene scene, LoadSceneMode mode)
        {
            if (scene != SceneManager.GetActiveScene() ||
                (scene.name != VisitSession.OwnScene && scene.name != VisitSession.VisitScene)) return;
            var main = RenderSettings.sun;
            if (main == null || main.type != LightType.Directional || main.gameObject.scene != scene) return;
            if (!main.TryGetComponent<GlobalDayNightLightingController>(out _))
                main.gameObject.AddComponent<GlobalDayNightLightingController>();
        }

        private void OnEnable()
        {
            sun = GetComponent<Light>();
            if (sun == null || sun != RenderSettings.sun) return;
            owner = this;
            aurora = Vector4.zero;
            changeSeconds = 0;
            day = new DayBaseline
            {
                rotation = sun.transform.rotation, sun = sun.color, intensity = sun.intensity,
                sky = RenderSettings.ambientSkyColor, equator = RenderSettings.ambientEquatorColor,
                ground = RenderSettings.ambientGroundColor, ambient = RenderSettings.ambientIntensity
            };
            CreateWorldGrade();
            cycle = GlobalDayNightRuntime.Instance;
            cycle.PhaseChanged += OnPhase;
            var water = FindAnyObjectByType<OceanFollowCamera>();
            var world = FindAnyObjectByType<HexWorldGenerator>();
            if (water && world && water.TryGetComponent<Renderer>(out var renderer))
                shore = new IslandShoreline(renderer, world);
            if (world) lights = new IslandNightLights(world);
            var manager = IslandRuntimeManager.Instance;
            var region = manager != null && manager.Catalog != null ? manager.Catalog.Find("solumbra") : null;
            if (region != null)
            {
                var center = HexMetrics.HexToWorldPosition(region.center, 0);
                aurora = new Vector4(center.x, center.z, IslandWorldCloudBridge.MeasureMaxLandRadius(region, center) + 5, 1);
            }
            LateUpdate();
        }

        private Volume grade;
        private VolumeProfile local;
        private ColorAdjustments colors;
        private Bloom glow;
        private Light edgeLight;

        // Own only this scene's overrides. Leave the project's shared profile and UI alone.
        private void CreateWorldGrade()
        {
            var go = new GameObject("Island atmosphere") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            grade = go.AddComponent<Volume>();
            grade.isGlobal = true;
            grade.priority = 5;
            local = grade.profile;
            colors = local.Add<ColorAdjustments>();
            glow = local.Add<Bloom>();
            glow.threshold.Override(1.04f);
            glow.scatter.Override(.58f);
            local.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            // Grazing skylight outlines silhouettes on Lit materials without duplicating shadow maps.
            var rim = new GameObject("Sky rim");
            rim.transform.SetParent(go.transform, false);
            edgeLight = rim.AddComponent<Light>();
            edgeLight.type = LightType.Directional;
            edgeLight.shadows = LightShadows.None;
        }

        private IslandShoreline shore;
        private IslandNightLights lights;
        private Vector4 aurora;
        private WorldLightingPalette current, previous;
        private double changeStart;
        private float changeSeconds;
        internal SkyMoment? Preview { get; set; }
        internal bool PreviewAurora { get; set; }

        private void OnPhase(DayNightPhase from, DayNightPhase to, bool manual)
        {
            previous = current;
            changeStart = cycle.GameSeconds;
            changeSeconds = Mathf.Min(2f, (float)cycle.PhaseDurationSeconds * .1f);
        }

        private void LateUpdate()
        {
            if (owner != this || !cycle || !sun || gameObject.scene != SceneManager.GetActiveScene()) return;
            double seconds = cycle.GameSeconds;
            current = WorldLightingPalette.Sample(cycle.IsNight, cycle.PhaseProgress01);
            if (changeSeconds > 0)
            {
                float t = (float)((seconds - changeStart) / changeSeconds);
                current = WorldLightingPalette.Mix(previous, current, Mathf.SmoothStep(0, 1, t));
                if (t >= 1) changeSeconds = 0;
            }
            var visible = Preview.HasValue ? WorldLightingPalette.Key(Preview.Value) : current;
            Apply(visible);
            shore?.Update(seconds);
            lights?.Update(seconds, visible.lamps);
        }

        private void Apply(WorldLightingPalette p)
        {
            sun.color = p.sun;
            sun.transform.rotation = Quaternion.Euler(p.pitch, p.yaw, 0);
            edgeLight.transform.rotation = Quaternion.Euler(12, p.yaw - 99, 0);
            edgeLight.color = Color.Lerp(p.sun, new Color(.69f,.63f,1), p.lamps);
            edgeLight.intensity = .22f + .32f*p.lamps + .31f*p.dusk;
            colors.postExposure.Override(.115f + .16f*p.dusk + .055f*p.lamps);
            colors.contrast.Override(1f - 5f*p.lamps);
            colors.saturation.Override(-6f - 1.5f*p.lamps);
            glow.intensity.Override(.32f + .15f*p.lamps + .11f*p.dusk);
            sun.intensity = day.intensity * p.intensity;
            RenderSettings.ambientSkyColor = p.sky;
            RenderSettings.ambientEquatorColor = p.equator;
            RenderSettings.ambientGroundColor = p.ground;
            RenderSettings.ambientIntensity = day.ambient * (1 - .06f * p.lamps);
            Shader.SetGlobalVector("_LumiCloudTint", p.cloud.linear - Color.white);
            Shader.SetGlobalVector("_LumiDeep", p.deep.linear);
            Shader.SetGlobalVector("_LumiShelf", p.shallow.linear);
            Shader.SetGlobalVector("_LumiGleam", p.reflection.linear);
            Shader.SetGlobalVector("_LumiSeaTime", new Vector4((float)cycle.GameSeconds, p.lamps, p.dusk, 1));
            Shader.SetGlobalVector("_LumiAurora", PreviewAurora ? new Vector4(0,0,0,2) : aurora);
        }

        private void OnDisable()
        {
            if (ReferenceEquals(cycle, null)) return;
            if (cycle) cycle.PhaseChanged -= OnPhase;
            if (grade)
            {
                grade.enabled = false;
                edgeLight.enabled = false;
                Destroy(grade.gameObject);
            }
            if (local)
            {
                foreach (var component in local.components) Destroy(component);
                local.components.Clear();
                Destroy(local);
                local = null;
            }
            shore?.Dispose();
            lights?.Dispose();
            shore = null;
            lights = null;
            cycle = null;
            if (sun)
            {
                sun.color = day.sun;
                sun.intensity = day.intensity;
                sun.transform.rotation = day.rotation;
            }
            if (owner != this) return;
            owner = null;
            Shader.SetGlobalVector("_LumiCloudTint", Vector4.zero);
            Shader.SetGlobalVector("_LumiSeaTime", Vector4.zero);
            Shader.SetGlobalVector("_LumiAurora", Vector4.zero);
            if (gameObject.scene != SceneManager.GetActiveScene()) return;
            RenderSettings.ambientSkyColor = day.sky;
            RenderSettings.ambientEquatorColor = day.equator;
            RenderSettings.ambientGroundColor = day.ground;
            RenderSettings.ambientIntensity = day.ambient;
        }
    }
}
