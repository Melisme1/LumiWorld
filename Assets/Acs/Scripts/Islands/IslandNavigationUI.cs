using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LumiWorld.Acs.Islands
{
    /// <summary>
    /// Top-center compact Island Switcher pill with dropdown menu:
    /// - Row 1 displays only a single compact Warm Stone capsule for the active island (e.g. "Starter v"),
    ///   offset cleanly into the free space between the left toolbar and right utility bar.
    /// - Clicking the pill toggles a dropdown panel listing all available islands plus contextual actions
    ///   ("Open · X Coins" / "Form biome") without ever expanding horizontally into neighboring HUD bars.
    /// </summary>
    public sealed class IslandNavigationUI : MonoBehaviour
    {
        private const float TopMargin = 16f;
        private const float NeighborGap = 9f; // khoảng trống tối thiểu tới thanh công cụ trái và cụm nút phải
        private const float PillHeight = 48f;
        private const float MinPillWidth = 128f;
        private const float MaxPillWidth = 210f;
        private const float DropdownWidth = 212f;
        private const float DropdownGap = 8f;
        private const float DropdownPadding = 10f;
        private const float ItemHeight = 36f;
        private const float ItemGap = 6f;

        private sealed class IslandButtonView
        {
            public string id;
            public string displayName;
            public RectTransform rect;
            public Button button;
            public RoundedCapsuleGraphic pill;
            public Image icon;
            public TextMeshProUGUI label;
        }

        private IslandRuntimeManager islands;
        private WetBiomePresentation presentation;
        private readonly List<IslandButtonView> islandButtons = new List<IslandButtonView>();

        private RectTransform hudRoot;
        private GameObject dismissBackdrop;
        private RectTransform trayRect;
        private RoundedCapsuleGraphic trayGraphic;
        private Image activeIcon;
        private TextMeshProUGUI activeLabel;
        private Image chevronGlyphImg;
        private GameObject actionBadgeDot;

        private RectTransform dropdownRect;
        private RoundedCapsuleGraphic dropdownGraphic;
        private GameObject dropdownDivider;

        private Button openButton;
        private RectTransform openButtonRect;
        private RoundedCapsuleGraphic openButtonPill;
        private TextMeshProUGUI openLabel;

        private Button formButton;
        private RectTransform formButtonRect;
        private RoundedCapsuleGraphic formButtonPill;

        private bool isExpanded;
        private int lastScreenW;
        private int lastScreenH;
        private float lastCanvasScale;
        private float rowCenterX;                      // tâm khoảng trống giữa hai cụm nút, tính từ giữa màn hình
        private float rowMaxPillWidth = MaxPillWidth;  // bề rộng tối đa để không chồng lên hai bên
        private string lastLayoutSignature;

        private IEnumerator Start()
        {
            while (IslandRuntimeManager.Instance == null || CardDeskController.Instance == null) yield return null;
            islands = IslandRuntimeManager.Instance;
            if (WorldLaunch.IsVisit) yield break;

            var canvas = CardDeskController.Instance.GetComponentInParent<Canvas>()?.rootCanvas;
            if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
            if (canvas == null) yield break;

            presentation = GetComponent<WetBiomePresentation>();
            BuildHud(canvas.transform);
            SyncResponsiveScale(force: true);
            RefreshStateAndLayout(forceLayout: true);
        }

        private void BuildHud(Transform canvasRoot)
        {
            // Full-screen click-away backdrop (active only while dropdown is open)
            dismissBackdrop = new GameObject("IslandDropdownBackdrop", typeof(RectTransform), typeof(Image), typeof(Button));
            dismissBackdrop.transform.SetParent(canvasRoot, false);
            RectTransform bdRt = (RectTransform)dismissBackdrop.transform;
            bdRt.anchorMin = Vector2.zero;
            bdRt.anchorMax = Vector2.one;
            bdRt.offsetMin = Vector2.zero;
            bdRt.offsetMax = Vector2.zero;
            dismissBackdrop.GetComponent<Image>().color = Color.clear;
            Button bdBtn = dismissBackdrop.GetComponent<Button>();
            bdBtn.transition = Selectable.Transition.None;
            bdBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            bdBtn.onClick.AddListener(CloseDropdown);
            dismissBackdrop.SetActive(false);

            GameObject rootObj = new GameObject("IslandNavigation", typeof(RectTransform));
            rootObj.transform.SetParent(canvasRoot, false);
            hudRoot = (RectTransform)rootObj.transform;
            hudRoot.anchorMin = new Vector2(0.5f, 1f);
            hudRoot.anchorMax = new Vector2(0.5f, 1f);
            hudRoot.pivot = new Vector2(0.5f, 1f);
            hudRoot.anchoredPosition = new Vector2(rowCenterX, -TopMargin);
            hudRoot.sizeDelta = new Vector2(DropdownWidth, PillHeight);

            // 1. Compact Trigger Pill (single active island + chevron)
            GameObject trayObj = new GameObject("P02_IslandTrayMonolith", typeof(RectTransform), typeof(RoundedCapsuleGraphic), typeof(Button));
            trayRect = (RectTransform)trayObj.transform;
            trayRect.SetParent(hudRoot, false);
            trayRect.anchorMin = new Vector2(0.5f, 1f);
            trayRect.anchorMax = new Vector2(0.5f, 1f);
            trayRect.pivot = new Vector2(0.5f, 1f);
            trayRect.anchoredPosition = Vector2.zero;
            trayRect.sizeDelta = new Vector2(MinPillWidth, PillHeight);

            trayGraphic = trayObj.GetComponent<RoundedCapsuleGraphic>();
            trayGraphic.ConfigurePill(
                fill: new Color(0.937f, 0.918f, 0.886f, 1f),
                border: new Color(0.835f, 0.808f, 0.765f, 1f),
                radius: PillHeight * 0.5f,
                fullCapsule: true,
                borderWidth: 1.5f,
                shadowAlpha: 0.16f,
                shadowDepth: 3f,
                shadowBlur: 5.5f);
            trayGraphic.raycastTarget = true;

            Button triggerBtn = trayObj.GetComponent<Button>();
            triggerBtn.targetGraphic = trayGraphic;
            LumiWorldUITheme.ApplyButtonDisabledNeutral(triggerBtn);
            triggerBtn.onClick.AddListener(ToggleExpanded);

            GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            RectTransform icRect = (RectTransform)icObj.transform;
            icRect.SetParent(trayRect, false);
            icRect.anchorMin = icRect.anchorMax = new Vector2(0f, 0.5f);
            icRect.pivot = new Vector2(0f, 0.5f);
            icRect.anchoredPosition = new Vector2(15f, 0f);
            icRect.sizeDelta = new Vector2(18f, 18f);
            activeIcon = icObj.GetComponent<Image>();
            activeIcon.preserveAspect = true;
            activeIcon.color = LumiWorldUITheme.Text;
            activeIcon.raycastTarget = false;

            activeLabel = LumiWorldUITheme.CreateLabel(trayRect, "Label", "Starter", 14f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineLeft);
            activeLabel.rectTransform.anchorMin = Vector2.zero;
            activeLabel.rectTransform.anchorMax = Vector2.one;
            activeLabel.rectTransform.offsetMin = new Vector2(39f, 0f);
            activeLabel.rectTransform.offsetMax = new Vector2(-32f, 0f);
            activeLabel.enableAutoSizing = true; // tên đảo dài thì thu chữ nhẹ thay vì nới nút đè lên bên cạnh
            activeLabel.fontSizeMin = 11f;
            activeLabel.fontSizeMax = 14f;

            GameObject chevObj = new GameObject("P02_IslandChevronButton", typeof(RectTransform), typeof(Image));
            RectTransform chevRect = (RectTransform)chevObj.transform;
            chevRect.SetParent(trayRect, false);
            chevRect.anchorMin = chevRect.anchorMax = new Vector2(1f, 0.5f);
            chevRect.pivot = new Vector2(1f, 0.5f);
            chevRect.anchoredPosition = new Vector2(-14f, 0f);
            chevRect.sizeDelta = new Vector2(12f, 12f);
            chevronGlyphImg = chevObj.GetComponent<Image>();
            chevronGlyphImg.preserveAspect = true;
            chevronGlyphImg.color = new Color(0.35f, 0.30f, 0.25f, 1f);
            chevronGlyphImg.raycastTarget = false;

            // Subtle notification dot when an island unlock or biome formation action is available
            actionBadgeDot = new GameObject("ActionDot", typeof(RectTransform), typeof(RoundedCapsuleGraphic));
            RectTransform dotRt = (RectTransform)actionBadgeDot.transform;
            dotRt.SetParent(trayRect, false);
            dotRt.anchorMin = dotRt.anchorMax = new Vector2(1f, 1f);
            dotRt.pivot = new Vector2(1f, 1f);
            dotRt.anchoredPosition = new Vector2(-5f, -5f);
            dotRt.sizeDelta = new Vector2(9f, 9f);
            var dotGraphic = actionBadgeDot.GetComponent<RoundedCapsuleGraphic>();
            dotGraphic.ConfigurePill(
                fill: LumiWorldUITheme.Primary,
                border: new Color(0.937f, 0.918f, 0.886f, 1f),
                radius: 4.5f,
                fullCapsule: true,
                borderWidth: 1.2f,
                shadowAlpha: 0f);
            dotGraphic.raycastTarget = false;
            actionBadgeDot.SetActive(false);

            // 2. Dropdown Panel (anchored directly below trigger pill)
            GameObject ddObj = new GameObject("IslandDropdownPanel", typeof(RectTransform), typeof(RoundedCapsuleGraphic));
            dropdownRect = (RectTransform)ddObj.transform;
            dropdownRect.SetParent(hudRoot, false);
            dropdownRect.anchorMin = new Vector2(0.5f, 1f);
            dropdownRect.anchorMax = new Vector2(0.5f, 1f);
            dropdownRect.pivot = new Vector2(0.5f, 1f);
            dropdownRect.anchoredPosition = new Vector2(0f, -(PillHeight + DropdownGap));
            dropdownRect.sizeDelta = new Vector2(DropdownWidth, 120f);

            dropdownGraphic = ddObj.GetComponent<RoundedCapsuleGraphic>();
            dropdownGraphic.ConfigurePill(
                fill: new Color(0.937f, 0.918f, 0.886f, 1f),
                border: new Color(0.835f, 0.808f, 0.765f, 1f),
                radius: 18f,
                fullCapsule: false,
                borderWidth: 1.5f,
                shadowAlpha: 0.20f,
                shadowDepth: 5f,
                shadowBlur: 9f);
            dropdownGraphic.raycastTarget = true;

            float innerWidth = DropdownWidth - DropdownPadding * 2f;
            foreach (var island in islands.Catalog.islands)
            {
                string id = island.id;
                var view = CreateIslandCapsuleButton(dropdownRect, id, island.displayName, innerWidth, () =>
                {
                    GameAudioManager.Instance?.PlayClick();
                    islands.FocusIsland(id);
                    if (islands.Stage(id) != IslandAccessStage.Discovered)
                    {
                        CloseDropdown();
                    }
                });
                islandButtons.Add(view);
            }

            dropdownDivider = new GameObject("Divider", typeof(RectTransform), typeof(Image));
            dropdownDivider.transform.SetParent(dropdownRect, false);
            RectTransform divRt = (RectTransform)dropdownDivider.transform;
            divRt.anchorMin = new Vector2(0.5f, 1f);
            divRt.anchorMax = new Vector2(0.5f, 1f);
            divRt.pivot = new Vector2(0.5f, 1f);
            divRt.sizeDelta = new Vector2(innerWidth - 8f, 1.5f);
            dropdownDivider.GetComponent<Image>().color = LumiWorldUITheme.Edge;
            dropdownDivider.GetComponent<Image>().raycastTarget = false;

            openButton = CreateActionCapsuleButton(dropdownRect, "OpenIsland", "Open · 200 Coins", innerWidth, () =>
            {
                GameAudioManager.Instance?.PlayClick();
                islands.RequestUnlock(islands.ActiveIslandId);
                CloseDropdown();
            }, out openButtonRect, out openButtonPill, out openLabel);

            formButton = CreateActionCapsuleButton(dropdownRect, "FormBiome", "Form biome", innerWidth, () =>
            {
                GameAudioManager.Instance?.PlayClick();
                presentation?.RequestFormation();
                CloseDropdown();
            }, out formButtonRect, out formButtonPill, out _);

            dropdownRect.gameObject.SetActive(false);
        }

        private static IslandButtonView CreateIslandCapsuleButton(
            Transform parent,
            string id,
            string displayName,
            float width,
            UnityEngine.Events.UnityAction onClick)
        {
            GameObject obj = new GameObject("IslandBtn_" + id, typeof(RectTransform), typeof(RoundedCapsuleGraphic), typeof(Button));
            RectTransform rt = (RectTransform)obj.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(width, ItemHeight);

            RoundedCapsuleGraphic pill = obj.GetComponent<RoundedCapsuleGraphic>();
            pill.ConfigurePill(
                fill: new Color(0.890f, 0.867f, 0.831f, 1f),
                border: new Color(0.845f, 0.818f, 0.778f, 1f),
                radius: ItemHeight * 0.5f,
                fullCapsule: true,
                borderWidth: 1.1f,
                shadowAlpha: 0f);
            pill.raycastTarget = true;

            Button btn = obj.GetComponent<Button>();
            btn.targetGraphic = pill;
            btn.transition = Selectable.Transition.ColorTint;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(0.97f, 0.96f, 0.94f, 1f);
            cb.pressedColor = new Color(0.91f, 0.89f, 0.86f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.88f, 0.86f, 0.83f, 0.7f);
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.onClick.AddListener(onClick);

            Sprite islandGlyph = LumiWorldUITheme.IslandGlyph(id);
            Image iconImg = null;
            float textLeft = 16f;
            if (islandGlyph != null)
            {
                GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                RectTransform icRect = (RectTransform)icObj.transform;
                icRect.SetParent(rt, false);
                icRect.anchorMin = icRect.anchorMax = new Vector2(0f, 0.5f);
                icRect.pivot = new Vector2(0f, 0.5f);
                icRect.anchoredPosition = new Vector2(14f, 0f);
                icRect.sizeDelta = new Vector2(18f, 18f);
                iconImg = icObj.GetComponent<Image>();
                iconImg.sprite = islandGlyph;
                iconImg.preserveAspect = true;
                iconImg.color = LumiWorldUITheme.Text;
                iconImg.raycastTarget = false;
                textLeft = 38f;
            }

            TextMeshProUGUI lbl = LumiWorldUITheme.CreateLabel(rt, "Label", displayName, 13.5f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineLeft);
            lbl.rectTransform.anchorMin = Vector2.zero;
            lbl.rectTransform.anchorMax = Vector2.one;
            lbl.rectTransform.offsetMin = new Vector2(textLeft, 0f);
            lbl.rectTransform.offsetMax = new Vector2(-12f, 0f);

            return new IslandButtonView
            {
                id = id,
                displayName = displayName,
                rect = rt,
                button = btn,
                pill = pill,
                icon = iconImg,
                label = lbl
            };
        }

        private static Button CreateActionCapsuleButton(
            Transform parent,
            string name,
            string text,
            float width,
            UnityEngine.Events.UnityAction onClick,
            out RectTransform rect,
            out RoundedCapsuleGraphic pill,
            out TextMeshProUGUI label)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(RoundedCapsuleGraphic), typeof(Button));
            rect = (RectTransform)obj.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(width, ItemHeight);

            pill = obj.GetComponent<RoundedCapsuleGraphic>();
            pill.ConfigurePill(
                fill: LumiWorldUITheme.Primary,
                border: Color.clear,
                radius: ItemHeight * 0.5f,
                fullCapsule: true,
                borderWidth: 0f,
                shadowAlpha: 0.14f,
                shadowDepth: 2f,
                shadowBlur: 4f);
            pill.raycastTarget = true;

            Button btn = obj.GetComponent<Button>();
            btn.targetGraphic = pill;
            LumiWorldUITheme.ApplyButtonDisabledNeutral(btn);
            btn.onClick.AddListener(onClick);

            label = LumiWorldUITheme.CreateLabel(rect, "Label", text, 12.5f, Color.white, true, TextAlignmentOptions.Center);
            LumiWorldUITheme.Stretch(label.rectTransform, 10f);
            return btn;
        }

        public void ToggleExpanded()
        {
            isExpanded = !isExpanded;
            GameAudioManager.Instance?.PlayClick();
            RefreshStateAndLayout(forceLayout: true);
        }

        private void CloseDropdown()
        {
            if (!isExpanded) return;
            isExpanded = false;
            RefreshStateAndLayout(forceLayout: true);
        }

        private void LateUpdate()
        {
            SyncResponsiveScale();
        }

        private void Update()
        {
            if (islands == null || openButton == null) return;
            if (isExpanded && HexCameraController.Instance?.IsCardDragging == true)
            {
                isExpanded = false;
                RefreshStateAndLayout(forceLayout: true);
                return;
            }
            RefreshStateAndLayout(forceLayout: false);
        }

        private void RefreshStateAndLayout(bool forceLayout)
        {
            if (islands == null || trayRect == null) return;

            bool dragging = HexCameraController.Instance?.IsCardDragging == true;
            string activeId = islands.ActiveIslandId ?? string.Empty;
            bool showOpen = islands.Stage(activeId) == IslandAccessStage.Discovered;
            bool showForm = islands.IsUnlocked(activeId) && activeId == "wet" &&
                            presentation != null && presentation.HasFormationCandidate;

            var activeDef = islands.Catalog.Find(activeId);
            string activeDisplayName = activeDef != null ? activeDef.displayName : "Starter";
            if (activeDef != null)
            {
                if (openLabel != null) openLabel.text = $"Open · {activeDef.unlockCoins} Coins";
                if (activeLabel != null) activeLabel.text = activeDisplayName;
                if (activeIcon != null)
                {
                    activeIcon.sprite = LumiWorldUITheme.IslandGlyph(activeDef.id);
                    activeIcon.enabled = activeIcon.sprite != null;
                }
            }

            if (actionBadgeDot != null)
            {
                actionBadgeDot.SetActive(showOpen || showForm);
            }

            int visibleIslandsMask = 0;
            for (int i = 0; i < islandButtons.Count; i++)
            {
                var view = islandButtons[i];
                bool visible = islands.Stage(view.id) != IslandAccessStage.Hidden;
                if (view.button.gameObject.activeSelf != visible) view.button.gameObject.SetActive(visible);
                if (visible) visibleIslandsMask |= (1 << i);

                bool isActive = string.Equals(view.id, activeId, System.StringComparison.OrdinalIgnoreCase);
                if (isActive)
                {
                    view.pill.ConfigurePill(
                        fill: LumiWorldUITheme.Slot,
                        border: new Color(0.84f, 0.81f, 0.77f, 1f),
                        radius: ItemHeight * 0.5f,
                        fullCapsule: true,
                        borderWidth: 1.1f,
                        shadowAlpha: 0.14f,
                        shadowDepth: 2f,
                        shadowBlur: 4f);
                }
                else
                {
                    view.pill.ConfigurePill(
                        fill: new Color(0.890f, 0.867f, 0.831f, 1f),
                        border: new Color(0.848f, 0.822f, 0.782f, 1f),
                        radius: ItemHeight * 0.5f,
                        fullCapsule: true,
                        borderWidth: 1.0f,
                        shadowAlpha: 0f);
                }

                Color fg = isActive ? LumiWorldUITheme.Text : new Color(0.39f, 0.34f, 0.30f, 1f);
                if (view.label != null) view.label.color = fg;
                if (view.icon != null) view.icon.color = fg;
                view.button.interactable = !dragging;
            }

            if (openButton.gameObject.activeSelf != showOpen) openButton.gameObject.SetActive(showOpen);
            if (formButton.gameObject.activeSelf != showForm) formButton.gameObject.SetActive(showForm);
            openButton.interactable = !dragging;
            formButton.interactable = !dragging;

            string sig = $"{isExpanded}:{activeId}:{visibleIslandsMask}:{showOpen}:{showForm}";
            if (!forceLayout && sig == lastLayoutSignature) return;
            lastLayoutSignature = sig;

            // Resize trigger pill smoothly to active island name width
            float labelW = activeLabel != null ? activeLabel.GetPreferredValues(activeDisplayName).x : 60f;
            float pillWidth = Mathf.Clamp(Mathf.Ceil(labelW) + 74f, MinPillWidth, Mathf.Max(MinPillWidth, rowMaxPillWidth));
            trayRect.sizeDelta = new Vector2(pillWidth, PillHeight);
            if (chevronGlyphImg != null)
            {
                chevronGlyphImg.sprite = LumiWorldUITheme.Glyph(isExpanded ? "ChevronUp" : "ChevronDown");
            }

            if (dismissBackdrop != null) dismissBackdrop.SetActive(isExpanded);
            if (dropdownRect != null) dropdownRect.gameObject.SetActive(isExpanded);

            if (isExpanded && dropdownRect != null)
            {
                if (dismissBackdrop != null) dismissBackdrop.transform.SetAsLastSibling();
                hudRoot.SetAsLastSibling();

                float y = -DropdownPadding;
                for (int i = 0; i < islandButtons.Count; i++)
                {
                    var view = islandButtons[i];
                    if (!view.button.gameObject.activeSelf) continue;
                    view.rect.anchoredPosition = new Vector2(0f, y);
                    y -= ItemHeight + ItemGap;
                }

                bool hasAction = showOpen || showForm;
                if (dropdownDivider != null) dropdownDivider.SetActive(hasAction);
                if (hasAction)
                {
                    y -= 2f;
                    ((RectTransform)dropdownDivider.transform).anchoredPosition = new Vector2(0f, y);
                    y -= 1.5f + ItemGap;
                }

                if (showOpen)
                {
                    openButtonRect.anchoredPosition = new Vector2(0f, y);
                    y -= ItemHeight + ItemGap;
                }
                if (showForm)
                {
                    formButtonRect.anchoredPosition = new Vector2(0f, y);
                    y -= ItemHeight + ItemGap;
                }

                float dropdownHeight = Mathf.Abs(y) - ItemGap + DropdownPadding;
                dropdownRect.sizeDelta = new Vector2(DropdownWidth, dropdownHeight);
                hudRoot.sizeDelta = new Vector2(Mathf.Max(pillWidth, DropdownWidth), PillHeight + DropdownGap + dropdownHeight);
            }
            else
            {
                hudRoot.sizeDelta = new Vector2(pillWidth, PillHeight);
            }
        }

        /// <summary>
        /// Đo khoảng trống giữa thanh công cụ trái và cụm nút phải (số nút hai bên có thể đổi) để đặt nút đảo vào giữa.
        /// Trả true khi vị trí hoặc bề rộng tối đa thay đổi.
        /// </summary>
        private bool UpdateTopRowSlot(Canvas rootCanvas)
        {
            var toolbar = CollapsibleHUDToolbar.Instance;
            if (toolbar == null || !toolbar.TryGetTopRowInsets(out float left, out float right)) return false;

            Vector2 pixels = ((RectTransform)rootCanvas.transform).rect.size * rootCanvas.scaleFactor;
            float fit = ResourceInventoryUILayout.FitScale(pixels.x, pixels.y);
            if (fit <= 0.01f) return false;

            float centerX = (left - right) * 0.5f;
            float maxWidth = Mathf.Min(MaxPillWidth, pixels.x / fit - left - right - NeighborGap * 2f);
            if (Mathf.Abs(centerX - rowCenterX) < 0.1f && Mathf.Abs(maxWidth - rowMaxPillWidth) < 0.1f) return false;

            rowCenterX = centerX;
            rowMaxPillWidth = maxWidth;
            return true;
        }

        private void SyncResponsiveScale(bool force = false)
        {
            if (hudRoot == null) return;
            Canvas rootCanvas = hudRoot.GetComponentInParent<Canvas>()?.rootCanvas;
            if (rootCanvas == null || rootCanvas.scaleFactor <= 0.01f) return;

            if (UpdateTopRowSlot(rootCanvas))
            {
                force = true;
                RefreshStateAndLayout(forceLayout: true);
            }

            if (!force && lastScreenW == Screen.width && lastScreenH == Screen.height &&
                Mathf.Approximately(lastCanvasScale, rootCanvas.scaleFactor))
            {
                return;
            }

            lastScreenW = Screen.width;
            lastScreenH = Screen.height;
            lastCanvasScale = rootCanvas.scaleFactor;

            Vector2 pixels = ((RectTransform)rootCanvas.transform).rect.size * rootCanvas.scaleFactor;
            float fit = ResourceInventoryUILayout.FitScale(pixels.x, pixels.y);
            if (fit <= 0.01f) return;

            float scale = fit / rootCanvas.scaleFactor;
            hudRoot.localScale = Vector3.one * scale;
            hudRoot.anchoredPosition = new Vector2(rowCenterX * scale, -TopMargin * scale);
        }

        private void OnDestroy()
        {
            if (dismissBackdrop != null) Destroy(dismissBackdrop);
            if (hudRoot != null) Destroy(hudRoot.gameObject);
        }
    }
}
