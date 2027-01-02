using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

namespace LumiWorld.Shields
{
    /// <summary>
    /// Full UI & VFX controller for Disaster Shields:
    /// 1) Top-right island shield strip showing 1..3 active shields (visible on BOTH own island & VisitWorld!).
    /// 2) Grant Prompt Modal when receiving a shield ("Activate on this island now?").
    /// 3) Passive Block Prompt Modal when a visitor disaster hits without active shields ("Use 1 reserve shield?").
    /// 4) Glowing Shield Shatter animation + dual notification banner when a shield blocks a disaster.
    /// </summary>
    public sealed class DisasterShieldUI : MonoBehaviour
    {
        public static DisasterShieldUI Instance { get; private set; }

        private Canvas canvas;
        private RectTransform hudStrip;
        private readonly Image[] shieldSlots = new Image[DisasterShieldState.MaxActiveShieldsPerIsland];
        private TextMeshProUGUI hudLabel;
        private GameObject activeModal;
        private GameObject activeToast;
        private Sprite shieldSprite;

        private string lastTrackedIsland = "";
        private int lastDisplayedActive = -1;
        private int lastDisplayedReserve = -1;
        private bool lastVisitState;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (Instance != null) return;
            var go = new GameObject("DisasterShieldUI_Bootstrap");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<DisasterShieldUI>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            shieldSprite = CreateShieldSprite();
            BuildCanvas();

            DisasterShieldState.OnShieldsChanged += RefreshHudImmediate;
            DisasterShieldState.OnShieldGranted += HandleShieldGranted;
            DisasterShieldState.OnShieldBlocked += HandleShieldBlocked;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            DisasterShieldState.OnShieldsChanged -= RefreshHudImmediate;
            DisasterShieldState.OnShieldGranted -= HandleShieldGranted;
            DisasterShieldState.OnShieldBlocked -= HandleShieldBlocked;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene s, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
            {
                // Câu hỏi của đảo cũ không còn hiệu lực; mục chưa trả lời vẫn ở hộp thư server và sẽ được hỏi lại
                waitingModals.Clear();
                ClearModal();
            }
            RefreshHudImmediate();
            if (!VisitSession.Active)
            {
                string note = DisasterShieldState.PopPendingOwnerNotification();
                if (!string.IsNullOrEmpty(note))
                    ShowToast(note, new Color(0.18f, 0.72f, 0.45f, 0.96f), 4.5f);
            }
        }

        private void Update()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            bool inGameplay = sceneName == VisitSession.OwnScene || sceneName == VisitSession.VisitScene;
            if (!inGameplay)
            {
                if (hudStrip != null && hudStrip.gameObject.activeSelf)
                    hudStrip.gameObject.SetActive(false);
                return;
            }

            string curIsland = ResolveCurrentIslandId();
            // Server chưa gửi số khiên của chủ đảo, nên khi thăm thì ẩn dải khiên thay vì hiện số không thật
            bool isVisit = VisitSession.Active;
            int activeCount = isVisit ? 0 : DisasterShieldState.GetActiveShields(curIsland);
            int reserveCount = isVisit ? 0 : DisasterShieldState.ReserveShields;

            if (curIsland != lastTrackedIsland || activeCount != lastDisplayedActive ||
                reserveCount != lastDisplayedReserve || isVisit != lastVisitState)
            {
                lastTrackedIsland = curIsland;
                lastDisplayedActive = activeCount;
                lastDisplayedReserve = reserveCount;
                lastVisitState = isVisit;
                UpdateHudStrip(activeCount, reserveCount, isVisit);
            }
        }

        public static string ResolveCurrentIslandId()
        {
            if (VisitSession.Active)
                return VisitSession.OwnerRegion;
            return LumiWorld.Guardians.IslandGuardianManager.GetCurrentIslandId();
        }

        private void RefreshHudImmediate()
        {
            lastDisplayedActive = -1;
            lastDisplayedReserve = -1;
        }

        // =========================================================================
        // 1. TOP-RIGHT ISLAND SHIELD HUD STRIP (VISIBLE TO OWNER & VISITORS!)
        // =========================================================================

        private void BuildCanvas()
        {
            var go = new GameObject("DisasterShieldCanvas");
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 540;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();

            // Compact top-right badge pill right below top bar
            var stripGo = new GameObject("IslandShieldStrip");
            stripGo.transform.SetParent(go.transform, false);
            hudStrip = stripGo.AddComponent<RectTransform>();
            hudStrip.anchorMin = new Vector2(1f, 1f);
            hudStrip.anchorMax = new Vector2(1f, 1f);
            hudStrip.pivot = new Vector2(1f, 1f);
            hudStrip.anchoredPosition = new Vector2(-24f, -118f);
            hudStrip.sizeDelta = new Vector2(124f, 44f);
            stripGo.SetActive(false); // Hidden by default until verified active/reserve > 0

            var bg = stripGo.AddComponent<Image>();
            bg.color = new Color(0.11f, 0.16f, 0.24f, 0.86f);
            var btn = stripGo.AddComponent<Button>();
            btn.onClick.AddListener(OnHudStripClicked);

            // 3 compact shield icon slots
            for (int i = 0; i < DisasterShieldState.MaxActiveShieldsPerIsland; i++)
            {
                var slotGo = new GameObject($"ShieldSlot_{i}");
                slotGo.transform.SetParent(stripGo.transform, false);
                var rt = slotGo.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 0.5f);
                rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = new Vector2(10f + i * 34f, 0f);
                rt.sizeDelta = new Vector2(28f, 28f);
                var img = slotGo.AddComponent<Image>();
                img.sprite = shieldSprite;
                img.preserveAspect = true;
                shieldSlots[i] = img;
            }

            // Optional compact reserve counter (+N) only when player has reserve shields on own island
            var txtGo = new GameObject("ShieldCountText");
            txtGo.transform.SetParent(stripGo.transform, false);
            var trt = txtGo.AddComponent<RectTransform>();
            trt.anchorMin = new Vector2(1f, 0f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(1f, 0.5f);
            trt.anchoredPosition = new Vector2(-8f, 0f);
            trt.sizeDelta = new Vector2(36f, 0f);
            hudLabel = txtGo.AddComponent<TextMeshProUGUI>();
            hudLabel.fontSize = 13.5f;
            hudLabel.fontStyle = FontStyles.Bold;
            hudLabel.alignment = TextAlignmentOptions.MidlineRight;
            hudLabel.color = new Color(1f, 0.92f, 0.48f, 1f);
        }

        private void UpdateHudStrip(int activeCount, int reserveCount, bool isVisit)
        {
            if (hudStrip == null) return;
            // On VisitWorld: ONLY show if the visited player ACTUALLY has active shields (> 0)
            // On Own Island: show if player has active shields OR reserve shields
            bool visible = isVisit ? activeCount > 0 : (activeCount > 0 || reserveCount > 0);
            hudStrip.gameObject.SetActive(visible);
            if (!visible) return;

            int visibleIcons = isVisit ? Mathf.Clamp(activeCount, 0, 3) : Mathf.Max(1, Mathf.Clamp(activeCount, 0, 3));
            for (int i = 0; i < shieldSlots.Length; i++)
            {
                if (shieldSlots[i] == null) continue;
                bool showSlot = i < visibleIcons;
                shieldSlots[i].gameObject.SetActive(showSlot);
                if (showSlot)
                {
                    bool isLit = i < activeCount;
                    shieldSlots[i].color = isLit ? Color.white : new Color(0.55f, 0.60f, 0.68f, 0.32f);
                }
            }

            bool showReserveBadge = !isVisit && reserveCount > 0;
            hudLabel.gameObject.SetActive(showReserveBadge);
            if (showReserveBadge)
                hudLabel.text = $"+{reserveCount}";

            // Dynamically shrink panel width to fit icons tightly (zero wasted space!)
            float width = 16f + visibleIcons * 34f + (showReserveBadge ? 34f : 4f);
            hudStrip.sizeDelta = new Vector2(width, 44f);
        }

        private void OnHudStripClicked()
        {
            if (VisitSession.Active) return;
            if (DisasterShieldState.ReserveShields > 0)
            {
                ShowGrantPrompt(DisasterShieldState.ReserveShields, "Reserve Inventory");
            }
            else
            {
                int active = DisasterShieldState.GetActiveShields(ResolveCurrentIslandId());
                ShowToast($"Active Shields on this island: {active}/3 (0 in reserve).", new Color(0.18f, 0.42f, 0.72f, 0.95f), 3.0f);
            }
        }

        // =========================================================================
        // 2. GRANT PROMPT MODAL ("Do you want to activate this shield now?")
        // =========================================================================

        private void HandleShieldGranted(int amount, string sourceLabel)
        {
            ShowGrantPrompt(amount, sourceLabel);
        }

        public void ShowGrantPrompt(int amount, string sourceLabel) => ShowOrQueue(() => BuildGrantPrompt(amount, sourceLabel));

        private void BuildGrantPrompt(int amount, string sourceLabel)
        {
            string islandId = ResolveCurrentIslandId();
            int curActive = DisasterShieldState.GetActiveShields(islandId);
            bool canActivate = curActive < DisasterShieldState.MaxActiveShieldsPerIsland && DisasterShieldState.ReserveShields > 0;

            string body = canActivate
                ? $"You have +{amount} Disaster Shield from {sourceLabel}.\n\nActivate 1 shield on this island now?\n(Active: {curActive}/3 | Reserve: {DisasterShieldState.ReserveShields})\n\nActive shields show on your island when visitors arrive and block 1 disaster card automatically."
                : $"You received +{amount} Disaster Shield from {sourceLabel}!\n\nThis island already has {curActive}/3 active shields.\nIt has been safely stored in your Passive Reserve ({DisasterShieldState.ReserveShields} ready for on-demand blocking).";

            BuildChoiceModal(
                title: "DISASTER SHIELD RECEIVED!",
                body: body,
                confirmLabel: canActivate ? "Yes, Activate Now" : "OK",
                cancelLabel: canActivate ? "Keep in Reserve" : null,
                onConfirm: () =>
                {
                    if (canActivate)
                    {
                        if (DisasterShieldState.TryActivateOnIsland(islandId, out string msg))
                            ShowToast(msg, new Color(0.18f, 0.72f, 0.45f, 0.96f), 3.6f);
                        else
                            ShowToast(msg, new Color(0.82f, 0.46f, 0.16f, 0.96f), 3.2f);
                    }
                    ClearModal();
                },
                onCancel: () =>
                {
                    ShowToast($"Stored in Reserve ({DisasterShieldState.ReserveShields} ready to block disasters).", new Color(0.20f, 0.44f, 0.72f, 0.95f), 3.4f);
                    ClearModal();
                }
            );
        }

        // =========================================================================
        // 3. PASSIVE BLOCK PROMPT MODAL ("Incoming visitor disaster! Use 1 shield?")
        // =========================================================================

        /// <summary>Hỏi có dùng khiên dự trữ không, lần lượt từng thẻ. onDecision nhận lựa chọn; bên gọi trừ khiên.</summary>
        public void ShowPassiveBlockPrompt(string disasterDisplayName, Action<bool> onDecision) =>
            ShowOrQueue(() => BuildBlockPrompt(disasterDisplayName, onDecision));

        private void BuildBlockPrompt(string disasterDisplayName, Action<bool> onDecision)
        {
            int reserve = DisasterShieldState.ReserveShields;
            if (reserve <= 0) { onDecision?.Invoke(false); return; } // câu hỏi trước đã dùng hết khiên
            BuildChoiceModal(
                title: "VISITOR DISASTER INCOMING!",
                body: $"Another player dropped [{disasterDisplayName}] on your island!\n\nDo you want to use 1 Disaster Shield from your reserve ({reserve} available) to block it?",
                confirmLabel: $"Yes, Use Shield ({reserve})",
                cancelLabel: "No, Take Hit",
                onConfirm: () =>
                {
                    onDecision?.Invoke(true);
                    ClearModal();
                },
                onCancel: () =>
                {
                    onDecision?.Invoke(false);
                    ClearModal();
                }
            );
        }

        // =========================================================================
        // 4. GLOWING SHIELD SHATTER VFX + DUAL NOTIFICATION BANNER
        // =========================================================================

        private void HandleShieldBlocked(string islandId, string disasterDisplayName, int remaining)
        {
            PlayShieldShatterEffect(disasterDisplayName, remaining);
        }

        public void PlayShieldShatterEffect(string disasterDisplayName, int remaining)
        {
            StartCoroutine(ShieldShatterRoutine(disasterDisplayName, remaining));
        }

        private IEnumerator ShieldShatterRoutine(string disasterDisplayName, int remaining)
        {
            if (canvas == null) yield break;

            var fxGo = new GameObject("ShieldShatterFX");
            fxGo.transform.SetParent(canvas.transform, false);
            var rt = fxGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.55f);
            rt.anchorMax = new Vector2(0.5f, 0.55f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(180f, 180f);

            var glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(fxGo.transform, false);
            var grt = glowGo.AddComponent<RectTransform>();
            grt.anchorMin = Vector2.zero;
            grt.anchorMax = Vector2.one;
            grt.offsetMin = new Vector2(-36f, -36f);
            grt.offsetMax = new Vector2(36f, 36f);
            var glowImg = glowGo.AddComponent<Image>();
            glowImg.sprite = shieldSprite;
            glowImg.color = new Color(1f, 0.94f, 0.45f, 0.85f);

            var iconImg = fxGo.AddComponent<Image>();
            iconImg.sprite = shieldSprite;
            iconImg.preserveAspect = true;
            iconImg.color = Color.white;

            ShowToast($"SHIELD BLOCKED {disasterDisplayName}! 1 Disaster Shield shattered ({remaining} left).", new Color(0.16f, 0.68f, 0.46f, 0.96f), 4.2f);

            float dur = 1.15f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                if (u < 0.35f)
                {
                    float s = Mathf.Lerp(0.65f, 1.38f, u / 0.35f);
                    rt.localScale = Vector3.one * s;
                    iconImg.color = Color.Lerp(Color.white, new Color(1f, 0.98f, 0.65f, 1f), u / 0.35f);
                }
                else
                {
                    float v = (u - 0.35f) / 0.65f;
                    rt.localScale = Vector3.one * Mathf.Lerp(1.38f, 2.05f, v);
                    float a = 1f - v;
                    iconImg.color = new Color(1f, 0.98f, 0.72f, a);
                    glowImg.color = new Color(1f, 0.92f, 0.38f, a * 0.75f);
                }
                yield return null;
            }
            Destroy(fxGo);
        }

        // =========================================================================
        // MODAL & TOAST HELPERS
        // =========================================================================

        // Mỗi lúc một hộp thoại; cái sau chờ cái trước đóng thay vì ghi đè lên nó
        private readonly Queue<Action> waitingModals = new Queue<Action>();

        private void ShowOrQueue(Action build)
        {
            waitingModals.Enqueue(build);
            ShowNextModal();
        }

        private void ShowNextModal()
        {
            while (activeModal == null && waitingModals.Count > 0) waitingModals.Dequeue()();
        }

        private void ClearModal()
        {
            if (activeModal != null)
            {
                Destroy(activeModal);
                activeModal = null;
            }
            ShowNextModal();
        }

        private void BuildChoiceModal(string title, string body, string confirmLabel, string cancelLabel, Action onConfirm, Action onCancel)
        {
            if (canvas == null) return;

            var overlay = new GameObject("ShieldChoiceModal");
            overlay.transform.SetParent(canvas.transform, false);
            var ort = overlay.AddComponent<RectTransform>();
            ort.anchorMin = Vector2.zero;
            ort.anchorMax = Vector2.one;
            ort.offsetMin = Vector2.zero;
            ort.offsetMax = Vector2.zero;
            var oimg = overlay.AddComponent<Image>();
            oimg.color = new Color(0.04f, 0.06f, 0.10f, 0.62f);

            var card = new GameObject("ModalCard");
            card.transform.SetParent(overlay.transform, false);
            var crt = card.AddComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 0.5f);
            crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.pivot = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(540f, 360f);
            var cimg = card.AddComponent<Image>();
            cimg.color = new Color(0.96f, 0.94f, 0.89f, 1f);

            // Shield Icon at top
            var icoGo = new GameObject("ShieldIcon");
            icoGo.transform.SetParent(card.transform, false);
            var irt = icoGo.AddComponent<RectTransform>();
            irt.anchorMin = new Vector2(0.5f, 1f);
            irt.anchorMax = new Vector2(0.5f, 1f);
            irt.pivot = new Vector2(0.5f, 1f);
            irt.anchoredPosition = new Vector2(0f, -20f);
            irt.sizeDelta = new Vector2(76f, 76f);
            var iimg = icoGo.AddComponent<Image>();
            iimg.sprite = shieldSprite;
            iimg.preserveAspect = true;

            // Title
            var tGo = new GameObject("Title");
            tGo.transform.SetParent(card.transform, false);
            var trt = tGo.AddComponent<RectTransform>();
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -104f);
            trt.sizeDelta = new Vector2(-40f, 36f);
            var ttmp = tGo.AddComponent<TextMeshProUGUI>();
            ttmp.text = title;
            ttmp.fontSize = 24f;
            ttmp.fontStyle = FontStyles.Bold;
            ttmp.alignment = TextAlignmentOptions.Center;
            ttmp.color = new Color(0.14f, 0.42f, 0.28f, 1f);

            // Body
            var bGo = new GameObject("Body");
            bGo.transform.SetParent(card.transform, false);
            var brt = bGo.AddComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 0f);
            brt.anchorMax = new Vector2(1f, 1f);
            brt.offsetMin = new Vector2(32f, 88f);
            brt.offsetMax = new Vector2(-32f, -146f);
            var btmp = bGo.AddComponent<TextMeshProUGUI>();
            btmp.text = body;
            btmp.fontSize = 17f;
            btmp.alignment = TextAlignmentOptions.Center;
            btmp.color = new Color(0.22f, 0.20f, 0.17f, 1f);

            // Buttons
            bool hasTwo = !string.IsNullOrEmpty(cancelLabel);
            CreateModalButton(card.transform, confirmLabel, hasTwo ? new Vector2(-115f, 38f) : new Vector2(0f, 38f),
                new Vector2(205f, 48f), new Color(0.20f, 0.66f, 0.36f, 1f), onConfirm);
            if (hasTwo)
            {
                CreateModalButton(card.transform, cancelLabel, new Vector2(115f, 38f),
                    new Vector2(205f, 48f), new Color(0.32f, 0.34f, 0.38f, 1f), onCancel);
            }

            activeModal = overlay;
        }

        private static void CreateModalButton(Transform parent, string label, Vector2 pos, Vector2 size, Color bgColor, Action onClick)
        {
            var go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = bgColor;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            var tGo = new GameObject("Label");
            tGo.transform.SetParent(go.transform, false);
            var trt = tGo.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            var tmp = tGo.AddComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.fontSize = 17f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
        }

        public void ShowToast(string message, Color bgColor, float duration = 3.5f)
        {
            if (activeToast != null) Destroy(activeToast);
            if (canvas == null) return;

            var go = new GameObject("ShieldToast");
            go.transform.SetParent(canvas.transform, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -124f);
            rt.sizeDelta = new Vector2(680f, 52f);
            var img = go.AddComponent<Image>();
            img.color = bgColor;

            var tGo = new GameObject("ToastText");
            tGo.transform.SetParent(go.transform, false);
            var trt = tGo.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(18f, 4f);
            trt.offsetMax = new Vector2(-18f, -4f);
            var tmp = tGo.AddComponent<TextMeshProUGUI>();
            tmp.text = message;
            tmp.fontSize = 17f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;

            activeToast = go;
            StartCoroutine(AutoHideToast(go, duration));
        }

        private IEnumerator AutoHideToast(GameObject toast, float sec)
        {
            yield return new WaitForSecondsRealtime(sec);
            if (toast != null) Destroy(toast);
            if (activeToast == toast) activeToast = null;
        }

        // Procedural crisp golden-rimmed emerald shield sprite (matches Welcome Gift Day 3 icon)
        private static Sprite CreateShieldSprite()
        {
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            Color clear = new Color(0, 0, 0, 0);
            Color gold = new Color(0.98f, 0.80f, 0.22f, 1f);
            Color teal = new Color(0.18f, 0.74f, 0.56f, 1f);
            Color tealHi = new Color(0.32f, 0.88f, 0.68f, 1f);

            for (int y = 0; y < s; y++)
            {
                float ny = (y / (float)(s - 1)) * 2f - 1f; // -1 bottom .. +1 top
                for (int x = 0; x < s; x++)
                {
                    float nx = Mathf.Abs((x / (float)(s - 1)) * 2f - 1f);
                    float maxW = ny >= 0.05f ? 0.76f : Mathf.Lerp(0.0f, 0.76f, Mathf.Clamp01((ny + 0.90f) / 0.95f));
                    bool inOuter = ny <= 0.84f && ny >= -0.90f && nx <= maxW;
                    if (!inOuter)
                    {
                        tex.SetPixel(x, y, clear);
                        continue;
                    }
                    bool inInner = ny <= 0.72f && ny >= -0.76f && nx <= Mathf.Max(0f, maxW - 0.12f);
                    if (!inInner)
                    {
                        tex.SetPixel(x, y, gold);
                    }
                    else
                    {
                        bool inCross = (nx < 0.11f && Mathf.Abs(ny - 0.05f) < 0.34f) ||
                                       (Mathf.Abs(ny - 0.05f) < 0.11f && nx < 0.34f);
                        if (inCross)
                            tex.SetPixel(x, y, new Color(1f, 0.93f, 0.48f, 1f));
                        else
                            tex.SetPixel(x, y, x < s / 2 ? tealHi : teal);
                    }
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
