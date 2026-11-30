using System.Collections;
using LumiWorld.Acs;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LumiWorld.WildIncident
{
    /// <summary>
    /// Persistent top-center HUD alert banner whenever one or more Wild Packs occupy Starter Island biomes.
    /// Scaled with ResourceInventoryUILayout.FitScale so it sits cleanly below the Starter island switcher
    /// without colliding with HUD bars or side panels, and clicks smoothly focus camera onto the Alpha.
    /// </summary>
    public sealed class WildPackWarningUI : MonoBehaviour
    {
        private static WildPackWarningUI instance;
        public static WildPackWarningUI Instance => instance;

        private WildPackIncidentManager manager;
        private Canvas targetCanvas;
        private RectTransform stageRect;
        private RectTransform bannerRect;
        private Image bannerBg;
        private Image warnIconImg;
        private TextMeshProUGUI titleText;
        private TextMeshProUGUI subtitleText;
        private Button focusButton;

        private int lastScreenW;
        private int lastScreenH;
        private float lastCanvasScale;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void InstallAfterSceneLoad()
        {
            if (WorldLaunch.IsVisit || SceneManager.GetActiveScene().name == VisitSession.VisitScene) return;
            var mgr = WildPackIncidentManager.Instance != null
                ? WildPackIncidentManager.Instance
                : FindAnyObjectByType<WildPackIncidentManager>(FindObjectsInactive.Include);
            if (mgr != null) AttachWhenReady(mgr);
        }

        public static void AttachWhenReady(WildPackIncidentManager incidentManager)
        {
            if (incidentManager == null) return;
            if (WorldLaunch.IsVisit || SceneManager.GetActiveScene().name == VisitSession.VisitScene) return;

            if (instance != null)
            {
                if (instance.manager == incidentManager)
                {
                    instance.Refresh();
                    return;
                }
                Destroy(instance.gameObject);
                instance = null;
            }

            var go = new GameObject("WildPackWarningUI");
            var ui = go.AddComponent<WildPackWarningUI>();
            instance = ui;
            ui.Initialize(incidentManager);
        }

        private void Initialize(WildPackIncidentManager incidentManager)
        {
            manager = incidentManager;
            targetCanvas = FindPreferredScreenCanvas();
            if (targetCanvas == null)
            {
                StartCoroutine(WaitForCanvasAndBuild());
                return;
            }

            BuildBanner(targetCanvas.transform);
            SubscribeEvents();
            Refresh();
        }

        private IEnumerator WaitForCanvasAndBuild()
        {
            for (int i = 0; i < 60 && targetCanvas == null; i++)
            {
                yield return null;
                targetCanvas = FindPreferredScreenCanvas();
            }

            if (targetCanvas == null) yield break;
            BuildBanner(targetCanvas.transform);
            SubscribeEvents();
            Refresh();
        }

        private void SubscribeEvents()
        {
            if (manager == null) return;
            manager.OnIncidentSpawned -= OnIncidentsChanged;
            manager.OnIncidentSpawned += OnIncidentsChanged;
            manager.OnIncidentResolved -= OnIncidentResolvedChanged;
            manager.OnIncidentResolved += OnIncidentResolvedChanged;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            if (manager != null)
            {
                manager.OnIncidentSpawned -= OnIncidentsChanged;
                manager.OnIncidentResolved -= OnIncidentResolvedChanged;
            }
            if (stageRect != null) Destroy(stageRect.gameObject);
        }

        private void OnIncidentsChanged(WildPackIncident _)
        {
            Refresh();
        }

        private void OnIncidentResolvedChanged(WildPackIncident _, bool __)
        {
            Refresh();
        }

        private Canvas FindPreferredScreenCanvas()
        {
            var hud = FindAnyObjectByType<EconomyHUD>();
            if (hud != null)
            {
                var c = hud.GetComponentInParent<Canvas>();
                if (c != null && c.isActiveAndEnabled && c.renderMode == RenderMode.ScreenSpaceOverlay)
                    return c.rootCanvas;
            }

            Canvas best = null;
            var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude);
            foreach (var c in canvases)
            {
                if (c == null || !c.isActiveAndEnabled || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                if (c.sortingOrder >= 500) continue;
                if (best == null || c.sortingOrder > best.sortingOrder) best = c;
            }
            return best;
        }

        private void BuildBanner(Transform canvasParent)
        {
            if (bannerRect != null) return;

            var stageObj = new GameObject("WildPackBannerStage", typeof(RectTransform));
            stageObj.transform.SetParent(canvasParent, false);
            stageRect = stageObj.GetComponent<RectTransform>();
            stageRect.anchorMin = stageRect.anchorMax = Vector2.zero;
            stageRect.pivot = Vector2.zero;
            stageRect.anchoredPosition = Vector2.zero;
            SyncStageScale(force: true);

            var rootObj = new GameObject("WildPackWarningBanner", typeof(RectTransform), typeof(Image), typeof(Button));
            rootObj.transform.SetParent(stageRect, false);
            bannerRect = rootObj.GetComponent<RectTransform>();
            bannerRect.anchorMin = bannerRect.anchorMax = bannerRect.pivot = new Vector2(0.5f, 1f);
            // Dock cleanly below top HUD bar & Starter island switcher tray
            bannerRect.anchoredPosition = new Vector2(0f, -104f);
            bannerRect.sizeDelta = new Vector2(468f, 58f);

            bannerBg = rootObj.GetComponent<Image>();
            bannerBg.sprite = LumiWorldUITheme.GetBorderedSurfaceSprite(
                "WildPackBanner_R24",
                LumiWorldUITheme.Window,
                new Color(0.80f, 0.32f, 0.24f, 1f),
                24,
                1.8f);
            bannerBg.type = Image.Type.Sliced;
            bannerBg.color = Color.white;
            bannerBg.raycastTarget = true;
            LumiWorldUITheme.AddSoftElevation(rootObj, 4f, 0.22f);
            rootObj.AddComponent<ResourceUIInputBlocker>();

            // Official warning exclamation glyph (LumiWorldUITheme.StatusLowSprite)
            var iconObj = new GameObject("WarnIcon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(bannerRect, false);
            var iRect = iconObj.GetComponent<RectTransform>();
            iRect.anchorMin = iRect.anchorMax = iRect.pivot = new Vector2(0f, 0.5f);
            iRect.anchoredPosition = new Vector2(12f, 0f);
            iRect.sizeDelta = new Vector2(30f, 30f);
            warnIconImg = iconObj.GetComponent<Image>();
            warnIconImg.sprite = LumiWorldUITheme.StatusLowSprite;
            warnIconImg.preserveAspect = true;
            warnIconImg.color = Color.white;
            warnIconImg.raycastTarget = false;

            // Boxed Title Strip + High-Contrast Description Line
            Image innerBox = LumiWorldUITheme.CreateRoundedSurface(
                bannerRect,
                "TextBox",
                LumiWorldUITheme.Surface,
                LumiWorldUITheme.Edge,
                12,
                1f,
                0f,
                0f,
                raycastTarget: false);
            innerBox.rectTransform.anchorMin = innerBox.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            innerBox.rectTransform.pivot = new Vector2(0f, 0.5f);
            innerBox.rectTransform.anchoredPosition = new Vector2(50f, 0f);
            innerBox.rectTransform.sizeDelta = new Vector2(320f, 44f);

            titleText = LumiWorldUITheme.CreateLabel(
                innerBox.transform,
                "Title",
                "Wild Pack occupies Biome",
                14f,
                new Color(0.68f, 0.16f, 0.11f, 1f),
                headingFont: true,
                align: TextAlignmentOptions.MidlineLeft);
            titleText.overflowMode = TextOverflowModes.Ellipsis;
            titleText.rectTransform.anchorMin = titleText.rectTransform.anchorMax = new Vector2(0f, 1f);
            titleText.rectTransform.pivot = new Vector2(0f, 1f);
            titleText.rectTransform.anchoredPosition = new Vector2(10f, -3f);
            titleText.rectTransform.sizeDelta = new Vector2(300f, 20f);

            subtitleText = LumiWorldUITheme.CreateLabel(
                innerBox.transform,
                "Subtitle",
                "Production halted (0% rate) · Tap Alpha to calm",
                12.5f,
                LumiWorldUITheme.Text,
                headingFont: true,
                align: TextAlignmentOptions.MidlineLeft);
            subtitleText.overflowMode = TextOverflowModes.Ellipsis;
            subtitleText.rectTransform.anchorMin = subtitleText.rectTransform.anchorMax = new Vector2(0f, 1f);
            subtitleText.rectTransform.pivot = new Vector2(0f, 1f);
            subtitleText.rectTransform.anchoredPosition = new Vector2(10f, -22f);
            subtitleText.rectTransform.sizeDelta = new Vector2(300f, 19f);

            var locateBadge = LumiWorldUITheme.CreateRoundedSurface(
                bannerRect,
                "LocatePill",
                new Color(0.82f, 0.26f, 0.20f, 1f),
                Color.clear,
                14,
                0f,
                0f,
                0f,
                raycastTarget: false);
            var lbRect = locateBadge.rectTransform;
            lbRect.anchorMin = lbRect.anchorMax = lbRect.pivot = new Vector2(1f, 0.5f);
            lbRect.anchoredPosition = new Vector2(-10f, 0f);
            lbRect.sizeDelta = new Vector2(78f, 28f);

            var lbLbl = LumiWorldUITheme.CreateLabel(
                lbRect,
                "Label",
                "Locate",
                12f,
                Color.white,
                headingFont: true,
                align: TextAlignmentOptions.Center);
            EconomyHUD.Stretch(lbLbl.rectTransform);

            focusButton = rootObj.GetComponent<Button>();
            focusButton.targetGraphic = bannerBg;
            focusButton.navigation = new Navigation { mode = Navigation.Mode.None };
            focusButton.onClick.AddListener(OnFocusBannerClicked);
            rootObj.AddComponent<DialogButtonJuice>();

            rootObj.SetActive(false);
        }

        private void SyncStageScale(bool force = false)
        {
            if (stageRect == null || targetCanvas == null) return;
            float canvasScale = targetCanvas.scaleFactor > 0.01f ? targetCanvas.scaleFactor : 1f;
            if (!force && lastScreenW == Screen.width && lastScreenH == Screen.height &&
                Mathf.Approximately(lastCanvasScale, canvasScale))
            {
                return;
            }

            lastScreenW = Screen.width;
            lastScreenH = Screen.height;
            lastCanvasScale = canvasScale;

            Vector2 pixels = ((RectTransform)targetCanvas.transform).rect.size * canvasScale;
            float fit = ResourceInventoryUILayout.FitScale(pixels.x, pixels.y);
            if (fit <= 0.01f) return;

            stageRect.sizeDelta = pixels / fit;
            stageRect.localScale = Vector3.one * (fit / canvasScale);
        }

        private void OnFocusBannerClicked()
        {
            if (manager == null || manager.ActiveIncidents == null || manager.ActiveIncidents.Count == 0) return;
            for (int i = 0; i < manager.ActiveIncidents.Count; i++)
            {
                var inc = manager.ActiveIncidents[i];
                if (inc == null || !inc.IsActive) continue;
                Vector3 targetPos = inc.AlphaObject != null
                    ? inc.AlphaObject.transform.position
                    : (inc.HostCluster != null ? inc.HostCluster.CenterPosition : Vector3.zero);
                manager.FocusCameraOnAlpha(targetPos);
                GameAudioManager.Instance?.PlayClick();
                return;
            }
        }

        private void Update()
        {
            if (bannerRect == null || !bannerRect.gameObject.activeSelf) return;
            SyncStageScale(force: false);
            if (warnIconImg != null)
            {
                float pulse = 0.90f + 0.10f * Mathf.Sin(Time.unscaledTime * 4f);
                warnIconImg.rectTransform.localScale = Vector3.one * pulse;
            }
        }

        public void Refresh()
        {
            if (bannerRect == null) return;
            // Unified HUD notification policy: active events are surfaced exclusively via the
            // HUD notification bell & Active Events popover to avoid duplicate top-center banners.
            bannerRect.gameObject.SetActive(false);
        }
    }
}
