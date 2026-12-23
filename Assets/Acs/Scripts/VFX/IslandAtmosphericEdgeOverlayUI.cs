using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Reusable, decoupled full-screen animated atmospheric border overlay (2.5-3.0s).
    /// Triggers when Island 3 disasters (Sandstorm, Heatwave, VolcanicEruption) begin while
    /// the player is viewing Ember Dune ("desert"). Runs procedurally in URP UI shader using
    /// unscaled time so ribbons, heatwaves, and magma veins move dynamically (never a static mask),
    /// while leaving the center ~80% clear and never blocking input raycasts.
    /// </summary>
    public sealed class IslandAtmosphericEdgeOverlayUI : MonoBehaviour
    {
        private const int OverlaySortingOrder = 150;
        private const float DefaultDurationSeconds = 2.85f;
        private const float FadeInSeconds = 0.38f;
        private const float FadeOutSeconds = 0.85f;

        private static readonly int PropMode = Shader.PropertyToID("_Mode");
        private static readonly int PropIntensity = Shader.PropertyToID("_Intensity");
        private static readonly int PropAnimTime = Shader.PropertyToID("_AnimTime");
        private static readonly int PropAspect = Shader.PropertyToID("_Aspect");
        private static readonly int PropEdgeScale = Shader.PropertyToID("_EdgeScale");
        private static readonly int PropSandstormTex = Shader.PropertyToID("_SandstormTex");
        private static readonly int PropHeatwaveTex = Shader.PropertyToID("_HeatwaveTex");
        private static readonly int PropVolcanicTex = Shader.PropertyToID("_VolcanicTex");
        private static readonly int PropVolcanicEmissiveTex = Shader.PropertyToID("_VolcanicEmissiveTex");
        private static readonly int PropFrostGaleTex = Shader.PropertyToID("_FrostGaleTex");
        private static readonly int PropBlizzardTex = Shader.PropertyToID("_BlizzardTex");
        private static readonly int PropHailstormTex = Shader.PropertyToID("_HailstormTex");
        private static readonly int PropHailstormEmissiveTex = Shader.PropertyToID("_HailstormEmissiveTex");
        private static readonly int PropIsland12FrameTex = Shader.PropertyToID("_Island12FrameTex");
        private static readonly int PropIsland12EmissiveTex = Shader.PropertyToID("_Island12EmissiveTex");

        private static IslandAtmosphericEdgeOverlayUI activeInstance;

        private DisasterRuntimeManager manager;
        private Canvas overlayCanvas;
        private RawImage overlayImage;
        private Material overlayMaterial;

        private bool isPlaying;
        private float elapsed;
        private float duration = DefaultDurationSeconds;
        private float animTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => activeInstance = null;

        public static IslandAtmosphericEdgeOverlayUI AttachWhenReady(DisasterRuntimeManager disasterManager)
        {
            if (disasterManager == null || !Application.isPlaying) return null;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            if (WorldLaunch.IsVisit || SceneManager.GetActiveScene().name == VisitSession.VisitScene) return null;

            if (activeInstance != null)
            {
                if (activeInstance.manager == disasterManager) return activeInstance;
                Destroy(activeInstance.gameObject);
                activeInstance = null;
            }

            var go = new GameObject("IslandAtmosphericEdgeOverlayUI");
            SceneManager.MoveGameObjectToScene(go, disasterManager.gameObject.scene);
            var ui = go.AddComponent<IslandAtmosphericEdgeOverlayUI>();
            ui.Bind(disasterManager);
            activeInstance = ui;
            return activeInstance;
        }

        public static bool TryPreviewOverlay(DisasterKind kind, float durationSeconds = DefaultDurationSeconds)
        {
            if (activeInstance == null) return false;
            return activeInstance.TriggerForDisaster(kind, durationSeconds, ignoreIslandGate: true);
        }

        private void Bind(DisasterRuntimeManager disasterManager)
        {
            manager = disasterManager;
            BuildOverlayCanvas();

            if (manager != null)
                manager.DisasterStarted += OnDisasterStarted;
        }

        private void BuildOverlayCanvas()
        {
            overlayCanvas = gameObject.AddComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.overrideSorting = true;
            overlayCanvas.sortingOrder = OverlaySortingOrder;

            // Intentionally no GraphicRaycaster so clicks/drags always pass through seamlessly.
            var imgGo = new GameObject("AtmosphericEdgeFrame", typeof(RectTransform));
            imgGo.transform.SetParent(transform, false);
            var rect = (RectTransform)imgGo.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            overlayImage = imgGo.AddComponent<RawImage>();
            overlayImage.texture = Texture2D.whiteTexture;
            overlayImage.color = Color.white;
            overlayImage.raycastTarget = false;

            Material baseMat = Island3VfxMeshFactory.LoadMaterial(
                "VFX/Mat_UI_AtmosphericEdgeOverlay",
                "LumiWorld/UI/AtmosphericEdgeOverlay");
            if (baseMat != null)
            {
                overlayMaterial = new Material(baseMat) { name = "Mat_UI_AtmosphericEdgeOverlay_Inst" };
                BindOverlayTextures(overlayMaterial);
                overlayMaterial.SetFloat(PropIntensity, 0f);
                overlayMaterial.SetFloat(PropEdgeScale, 1f);
                overlayImage.material = overlayMaterial;
            }

            overlayImage.enabled = false;
        }

        private static void BindOverlayTextures(Material mat)
        {
            if (mat == null) return;
            EnsureTexture(mat, PropSandstormTex, "VFX/Textures/T_Overlay_Sandstorm_Frame");
            EnsureTexture(mat, PropHeatwaveTex, "VFX/Textures/T_Overlay_Heatwave_Frame");
            EnsureTexture(mat, PropVolcanicTex, "VFX/Textures/T_Overlay_Volcanic_Frame");
            EnsureTexture(mat, PropVolcanicEmissiveTex, "VFX/Textures/T_Overlay_Volcanic_Emissive");
            EnsureTexture(mat, PropFrostGaleTex, "VFX/Textures/T_Overlay_FrostGale_Frame");
            EnsureTexture(mat, PropBlizzardTex, "VFX/Textures/T_Overlay_Blizzard_Frame");
            EnsureTexture(mat, PropHailstormTex, "VFX/Textures/T_Overlay_Hailstorm_Frame");
            EnsureTexture(mat, PropHailstormEmissiveTex, "VFX/Textures/T_Overlay_Hailstorm_Emissive");
        }

        private static void EnsureTexture(Material mat, int propId, string resourcePath)
        {
            if (!mat.HasProperty(propId) || mat.GetTexture(propId) != null) return;
            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null) mat.SetTexture(propId, tex);
        }

        private void OnDisasterStarted(DisasterInstance instance)
        {
            if (instance == null || WorldLaunch.IsVisit) return;
            TriggerForDisaster(instance.kind, DefaultDurationSeconds, ignoreIslandGate: false);
        }

        public bool TriggerForDisaster(DisasterKind kind, float durationSeconds = DefaultDurationSeconds, bool ignoreIslandGate = false)
        {
            if (overlayImage == null || overlayMaterial == null) return false;
            if (!TryMapShaderMode(kind, out float mode, out string requiredIslandId)) return false;

            if (!ignoreIslandGate && !string.IsNullOrEmpty(requiredIslandId))
            {
                var islands = Islands.IslandRuntimeManager.Instance;
                if (islands != null && islands.ActiveIslandId != requiredIslandId)
                    return false;
            }

            duration = Mathf.Max(1.2f, durationSeconds);
            elapsed = 0f;
            isPlaying = true;

            BindIsland12TexturesIfNeeded(kind);
            overlayMaterial.SetFloat(PropMode, mode);
            overlayMaterial.SetFloat(PropAspect, Screen.width / Mathf.Max(1f, (float)Screen.height));
            overlayMaterial.SetFloat(PropIntensity, 0f);
            overlayImage.enabled = true;
            return true;
        }

        private void BindIsland12TexturesIfNeeded(DisasterKind kind)
        {
            if (overlayMaterial == null || !overlayMaterial.HasProperty(PropIsland12FrameTex)) return;
            string framePath = null;
            string emissivePath = null;
            Color tint = Color.white;

            switch (kind)
            {
                case DisasterKind.RainSquall:
                    framePath = "VFX/Textures/T_Overlay_RainSquall_Frame";
                    break;
                case DisasterKind.Drought:
                    framePath = "VFX/Textures/T_Overlay_Drought_Frame";
                    break;
                case DisasterKind.DampMist:
                    framePath = "VFX/Textures/T_Overlay_DampMist_Frame";
                    break;
                case DisasterKind.Cyclone:
                    framePath = "VFX/Textures/T_Overlay_Cyclone_Frame";
                    break;
                case DisasterKind.MonsoonTempest:
                    framePath = "VFX/Textures/T_Overlay_Monsoon_Frame";
                    emissivePath = "VFX/Textures/T_Overlay_Monsoon_Emissive";
                    break;
                case DisasterKind.SolarEclipse:
                    framePath = "VFX/Textures/T_Overlay_SolarEclipse_Frame";
                    break;
                case DisasterKind.LunarEclipse:
                    framePath = "VFX/Textures/T_Overlay_LunarEclipse_Frame";
                    break;
                case DisasterKind.SolarStorm:
                    framePath = "VFX/Textures/T_Overlay_SolarStorm_Frame";
                    emissivePath = "VFX/Textures/T_Overlay_SolarStorm_Emissive";
                    break;
                case DisasterKind.UmbralCorruption:
                    framePath = "VFX/Textures/T_Overlay_UmbralCorruption_Frame";
                    emissivePath = "VFX/Textures/T_Overlay_UmbralCorruption_Emissive";
                    break;
                default:
                    overlayImage.color = Color.white;
                    return;
            }

            Texture2D frameTex = !string.IsNullOrEmpty(framePath) ? Resources.Load<Texture2D>(framePath) : null;
            if (frameTex == null && kind == DisasterKind.MonsoonTempest)
            {
                // Graceful dark-storm fallback until dedicated T_Overlay_Monsoon_Frame is imported
                frameTex = Resources.Load<Texture2D>("VFX/Textures/T_Overlay_Cyclone_Frame");
                tint = new Color(0.58f, 0.72f, 0.94f, 1f);
            }

            Texture2D emissiveTex = !string.IsNullOrEmpty(emissivePath) ? Resources.Load<Texture2D>(emissivePath) : null;
            overlayMaterial.SetTexture(PropIsland12FrameTex, frameTex != null ? frameTex : Texture2D.blackTexture);
            if (overlayMaterial.HasProperty(PropIsland12EmissiveTex))
                overlayMaterial.SetTexture(PropIsland12EmissiveTex, emissiveTex != null ? emissiveTex : Texture2D.blackTexture);
            overlayImage.color = tint;
        }

        private static bool TryMapShaderMode(DisasterKind kind, out float shaderMode, out string requiredIslandId)
        {
            switch (kind)
            {
                case DisasterKind.Sandstorm:
                    shaderMode = 0f;
                    requiredIslandId = "desert";
                    return true;
                case DisasterKind.Heatwave:
                    shaderMode = 1f;
                    requiredIslandId = "desert";
                    return true;
                case DisasterKind.VolcanicEruption:
                    shaderMode = 2f;
                    requiredIslandId = "desert";
                    return true;
                case DisasterKind.FrostGale:
                    shaderMode = 3f;
                    requiredIslandId = "frost";
                    return true;
                case DisasterKind.Blizzard:
                    shaderMode = 4f;
                    requiredIslandId = "frost";
                    return true;
                case DisasterKind.Hailstorm:
                    shaderMode = 5f;
                    requiredIslandId = "frost";
                    return true;
                case DisasterKind.RainSquall:
                    shaderMode = 6f;
                    requiredIslandId = "starter";
                    return true;
                case DisasterKind.Drought:
                    shaderMode = 7f;
                    requiredIslandId = "starter";
                    return true;
                case DisasterKind.DampMist:
                    shaderMode = 8f;
                    requiredIslandId = "wet";
                    return true;
                case DisasterKind.Cyclone:
                    shaderMode = 9f;
                    requiredIslandId = "wet";
                    return true;
                case DisasterKind.MonsoonTempest:
                    shaderMode = 10f;
                    requiredIslandId = "wet";
                    return true;
                case DisasterKind.SolarEclipse:
                    shaderMode = 11f;
                    requiredIslandId = "solumbra";
                    return true;
                case DisasterKind.LunarEclipse:
                    shaderMode = 12f;
                    requiredIslandId = "solumbra";
                    return true;
                case DisasterKind.SolarStorm:
                    shaderMode = 13f;
                    requiredIslandId = "solumbra";
                    return true;
                case DisasterKind.UmbralCorruption:
                    shaderMode = 14f;
                    requiredIslandId = "solumbra";
                    return true;
                default:
                    shaderMode = 0f;
                    requiredIslandId = null;
                    return false;
            }
        }

        private void Update()
        {
            if (!isPlaying || overlayMaterial == null || overlayImage == null) return;

            float dt = Time.unscaledDeltaTime;
            elapsed += dt;
            animTime += dt;

            if (elapsed >= duration)
            {
                isPlaying = false;
                overlayMaterial.SetFloat(PropIntensity, 0f);
                overlayImage.enabled = false;
                return;
            }

            float fadeIn = Mathf.Clamp01(elapsed / FadeInSeconds);
            fadeIn = fadeIn * fadeIn * (3f - 2f * fadeIn); // Smooth cubic ease-in

            float remain = duration - elapsed;
            float fadeOut = Mathf.Clamp01(remain / FadeOutSeconds);
            fadeOut = fadeOut * fadeOut * (3f - 2f * fadeOut); // Smooth cubic ease-out

            float intensity = Mathf.Min(fadeIn, fadeOut);
            overlayMaterial.SetFloat(PropIntensity, intensity);
            overlayMaterial.SetFloat(PropAnimTime, animTime);
            overlayMaterial.SetFloat(PropAspect, Screen.width / Mathf.Max(1f, (float)Screen.height));
        }

        private void OnDestroy()
        {
            if (manager != null)
                manager.DisasterStarted -= OnDisasterStarted;
            if (overlayMaterial != null)
                Destroy(overlayMaterial);
            if (activeInstance == this)
                activeInstance = null;
        }
    }
}
