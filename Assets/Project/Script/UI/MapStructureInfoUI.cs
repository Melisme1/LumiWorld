using System;
using System.Collections;
using System.Collections.Generic;
using LumiWorld.Acs;
using LumiWorld.Economy.Crafting;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Top-right inspect panel for Buildings and Streams, strictly synchronized with P-05 (HabitatCreaturePanelUI) & P-06:
/// - Opens ONLY on Double-Click (0.35s) to prevent accidental clicks on the map.
/// - Same 416 du main width & 314 du left drawer width as P-05 / P-06, docked cleanly at y = -82 du below the top HUD.
/// - Concise scannable hierarchy: Card Artwork + Lv pill + Footprint + Live Effect card + Local Auto-Feed Slot Editor.
/// - Bidirectional live sync with AutoFeedUI: editing slots locally updates AutoFeedUI immediately and vice versa.
/// </summary>
[DefaultExecutionOrder(-50)]
public class MapStructureInfoUI : MonoBehaviour
{
    private static MapStructureInfoUI instance;
    public static MapStructureInfoUI Instance => instance;

    private enum InspectedKind
    {
        None = 0,
        Building = 1,
        River = 2
    }

    private const float PanelWidth = 448f;
    private const float AssignPopupWidth = 920f;
    private const float AssignPopupHeight = 580f;

    private const float GranaryPanelHeight = 492f;
    private const float BuildingCompactHeight = 290f;
    private const float BuildingDirectUpgradeHeight = 360f;
    private const float RiverPanelHeight = 392f;

    private const float DoubleClickMaxInterval = 0.50f;
    private const float DoubleClickMaxDistance = 28f;

    private sealed class SlotRowView
    {
        public RectTransform root;
        public Image bg;
        public Shadow shadow;
        public Image selectedBorder;
        public Image iconWell;
        public Image icon;
        public TextMeshProUGUI title;
        public TextMeshProUGUI sub;
        public GameObject actionBtnObj;
        public Image actionBtnBg;
        public TextMeshProUGUI actionBtnLabel;
        public Button actionBtn;
        public Button button;
    }

    private GameObject rootModal;
    private RectTransform stageRect;
    private RectTransform panelRect;

    // Header (mirrors P-05)
    private Image emblemImage;
    private Image emblemFallbackBg;
    private Image emblemFallbackIcon;
    private TextMeshProUGUI titleText;
    private Image levelPillBg;
    private TextMeshProUGUI levelPillText;
    private RectTransform footprintGroup;
    private Image footprintGlyphImg;
    private TextMeshProUGUI subtitleText;

    // Section 1: Concise Effect Card
    private Image effectCardBg;
    private Image effectWellBg;
    private Image effectIcon;
    private TextMeshProUGUI effectTitleText;
    private TextMeshProUGUI effectText;

    // Section 2A: Granary Post 3-Slot Cards
    private GameObject slotsSectionObj;
    private TextMeshProUGUI slotsHeaderText;
    private TextMeshProUGUI slotsHintText;
    private readonly SlotRowView[] slotRows = new SlotRowView[3];
    private TextMeshProUGUI mainFeedbackText;

    // Section 2B: Stat Pair + Optional Stream Bonus List
    private GameObject metricsSectionObj;
    private TextMeshProUGUI metric1Label;
    private TextMeshProUGUI metric1Value;
    private TextMeshProUGUI metric1Sub;
    private TextMeshProUGUI metric2Label;
    private TextMeshProUGUI metric2Value;
    private TextMeshProUGUI metric2Sub;

    private GameObject rulesContainer;
    private TextMeshProUGUI rulesHeaderText;
    private Image rulesCardBg;
    private readonly TextMeshProUGUI[] ruleLeftTexts = new TextMeshProUGUI[3];
    private readonly TextMeshProUGUI[] ruleRightTexts = new TextMeshProUGUI[3];
    private readonly GameObject[] ruleRows = new GameObject[3];

    // Bottom CTA
    private Button actionButton;
    private Image actionButtonBg;
    private TextMeshProUGUI actionButtonLabel;

    // Centered Assign Food Popup (mirrors Habitat P-07 Assign Resource Dialog)
    private GameObject slotPickerOverlay;
    private RectTransform slotPickerRect;
    private TextMeshProUGUI pickerHeaderTitle;
    private TextMeshProUGUI pickerHeaderSub;
    private Button pickerClearBtn;
    private RectTransform pickerFoodContent;
    private TextMeshProUGUI pickerEmptyFoodText;
    private Image pickerDetailIcon;
    private TextMeshProUGUI pickerDetailName;
    private TextMeshProUGUI pickerDetailStatus;
    private GameObject pickerCapCard;
    private TextMeshProUGUI pickerCapStockText;
    private TMP_InputField pickerCapInput;
    private int pickerCapMax = 1;
    private Button pickerDecBtn;
    private Button pickerIncBtn;
    private Button pickerMaxBtn;
    private Slider pickerCapSlider;
    private Button pickerAssignBtn;
    private TextMeshProUGUI pickerFeedbackText;

    private readonly Dictionary<string, Image> pickerFoodBorders = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
    private string pendingFoodId = string.Empty;
    private int pendingBudget = 0;
    private bool suppressSliderCallback;

    // Click & double-click tracking
    private Vector2 pressPosition;
    private bool mapPress;
    private InspectedKind lastClickKind = InspectedKind.None;
    private HexCoordinates lastClickHex;
    private float lastClickTime = -10f;
    private Vector2 lastClickPos;

    private bool isQuitting;
    private InspectedKind currentKind = InspectedKind.None;
    private HexCoordinates currentHex;
    private string currentBuildingClusterKey;
    private int editingSlotIndex = -1;
    private Coroutine popRoutine;
    private Coroutine sidePopRoutine;
    private Coroutine feedbackFadeRoutine;
    private Coroutine pickerFeedbackRoutine;
    private MissingFoodRecipePrompt.HoverTooltipController recipeTooltipController;
    private GameObject missingFoodRecipeModal;

    public bool IsOpen => rootModal != null && rootModal.activeSelf;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        AutoFeedUI.OnClusterSlotsUpdated += HandleAutoFeedClusterUpdated;
        SettlementClusterManager.OnBuildingClustersChanged += HandleBuildingClustersChanged;
        if (BuildingConstructionRuntime.Instance != null)
        {
            BuildingConstructionRuntime.Instance.OnConstructionStateChanged += HandleBuildingClustersChanged;
        }
        BuildUI();
    }

    private void Start()
    {
        if (rootModal != null)
        {
            EconomyHUD.RegisterWindow(rootModal, () =>
            {
                if (IsSlotPickerOpen()) CloseSlotPicker();
                else Close();
            });
        }
    }

    private void OnApplicationQuit()
    {
        isQuitting = true;
    }

    private void OnDestroy()
    {
        AutoFeedUI.OnClusterSlotsUpdated -= HandleAutoFeedClusterUpdated;
        SettlementClusterManager.OnBuildingClustersChanged -= HandleBuildingClustersChanged;
        if (BuildingConstructionRuntime.HasInstance)
        {
            BuildingConstructionRuntime.Instance.OnConstructionStateChanged -= HandleBuildingClustersChanged;
        }
        EconomyHUD.UnregisterWindow(rootModal);
        if (instance == this) instance = null;
    }

    private void Update()
    {
        if (IsOpen)
        {
            SyncStageScale();
            if (currentKind == InspectedKind.Building && !string.IsNullOrEmpty(currentBuildingClusterKey) &&
                BuildingConstructionRuntime.HasInstance &&
                BuildingConstructionRuntime.Instance.IsUnderConstruction(currentBuildingClusterKey))
            {
                float rem = BuildingConstructionRuntime.Instance.GetRemainingSeconds(currentBuildingClusterKey);
                bool initialConst = BuildingConstructionRuntime.Instance.IsInitialConstruction(currentBuildingClusterKey);
                if (effectTitleText != null)
                {
                    effectTitleText.text = initialConst
                        ? $"Under Construction · {BuildingRules.FormatDurationCompact(rem)}"
                        : effectTitleText.text;
                }
                if (slotsSectionObj != null && slotsSectionObj.activeSelf && slotsHintText != null)
                {
                    int configured = AutoFeedUI.Instance != null
                        ? AutoFeedUI.Instance.GetClusterConfiguredSlotCount(currentBuildingClusterKey)
                        : 0;
                    slotsHintText.text = initialConst
                        ? $"Building · {BuildingRules.FormatDurationCompact(rem)}"
                        : (configured > 0
                            ? $"Upgrading ({BuildingRules.FormatDurationCompact(rem)}) · Active feed continues"
                            : $"Upgrading · Locked ({BuildingRules.FormatDurationCompact(rem)})");
                }
                if (actionButton != null && actionButton.gameObject.activeSelf && actionButtonLabel != null && !actionButton.interactable)
                {
                    actionButtonLabel.text = initialConst
                        ? $"Building · {BuildingRules.FormatDurationCompact(rem)}"
                        : $"Upgrading · {BuildingRules.FormatDurationCompact(rem)}";
                }
            }
        }

        if (WorldLaunch.IsVisit) return;
        HandleMapClick();
    }

    private void HandleAutoFeedClusterUpdated(string clusterKey)
    {
        if (!IsOpen || currentKind != InspectedKind.Building) return;
        if (!string.IsNullOrEmpty(clusterKey) &&
            !string.Equals(clusterKey, currentBuildingClusterKey, StringComparison.Ordinal))
        {
            return;
        }

        var worldGen = FindAnyObjectByType<HexWorldGenerator>();
        if (worldGen != null)
        {
            RefreshBuildingView(currentHex, worldGen);
        }
        if (IsSlotPickerOpen())
        {
            RefreshSlotPickerUI();
        }
    }

    private void HandleBuildingClustersChanged()
    {
        if (!IsOpen || currentKind != InspectedKind.Building) return;
        var mgr = SettlementClusterManager.Instance;
        if (mgr == null || !mgr.HasSettlement(currentHex))
        {
            Close();
            return;
        }

        var worldGen = FindAnyObjectByType<HexWorldGenerator>();
        if (worldGen != null)
        {
            RefreshBuildingView(currentHex, worldGen);
            if (IsSlotPickerOpen()) RefreshSlotPickerUI();
        }
    }

    private void HandleMapClick()
    {
        var mouse = Mouse.current;
        if (mouse == null) return;

        Vector2 pos = mouse.position.ReadValue();
        if (mouse.leftButton.wasPressedThisFrame)
        {
            pressPosition = pos;
            mapPress = !EconomyHUD.IsPointerOverInteractiveUI(pos);
        }

        if (!mouse.leftButton.wasReleasedThisFrame || !mapPress) return;
        mapPress = false;

        if (Vector2.Distance(pos, pressPosition) > 12f || EconomyHUD.IsPointerOverInteractiveUI(pos)) return;
        if (!CanInspectWorld()) return;

        if (TryResolveStructureAtScreenPos(pos, out InspectedKind kind, out HexCoordinates hex))
        {
            float now = Time.unscaledTime;
            bool isDoubleClick =
                IsSameInspectedTarget(kind, hex, lastClickKind, lastClickHex) &&
                (now - lastClickTime) <= DoubleClickMaxInterval &&
                Vector2.Distance(pos, lastClickPos) <= DoubleClickMaxDistance;

            if (isDoubleClick)
            {
                lastClickKind = InspectedKind.None;
                lastClickTime = -10f;
                if (kind == InspectedKind.Building)
                {
                    var cluster = SettlementClusterManager.Instance != null
                        ? SettlementClusterManager.Instance.GetClusterInfo(hex)
                        : null;
                    if (cluster != null && cluster.FunctionKind == BuildingFunctionKind.Breeding)
                    {
                        bool labReady = (!cluster.IsUnderConstruction) &&
                            (!FeatureUnlockRuntime.HasInstance || FeatureUnlockRuntime.Instance.IsUnlocked(GameFeatureId.CreationLab));
                        if (labReady)
                        {
                            OpenBreedingTowerUI(hex);
                        }
                        else
                        {
                            OpenForBuilding(hex);
                        }
                    }
                    else
                    {
                        OpenForBuilding(hex);
                    }
                }
                else if (kind == InspectedKind.River) OpenForRiver(hex);
            }
            else
            {
                lastClickKind = kind;
                lastClickHex = hex;
                lastClickTime = now;
                lastClickPos = pos;
            }
        }
        else
        {
            lastClickKind = InspectedKind.None;
            lastClickTime = -10f;
        }
    }

    public bool RegisterExternalFirstClick(Vector2 screenPos)
    {
        if (!CanInspectWorld()) return false;
        if (TryResolveStructureAtScreenPos(screenPos, out InspectedKind kind, out HexCoordinates hex))
        {
            lastClickKind = kind;
            lastClickHex = hex;
            lastClickTime = Time.unscaledTime;
            lastClickPos = screenPos;
            return true;
        }
        lastClickKind = InspectedKind.None;
        lastClickTime = -10f;
        return false;
    }

    private static bool IsSameInspectedTarget(InspectedKind kindA, HexCoordinates hexA, InspectedKind kindB, HexCoordinates hexB)
    {
        if (kindA == InspectedKind.None || kindA != kindB) return false;
        if (hexA == hexB) return true;
        if (kindA == InspectedKind.Building && SettlementClusterManager.Instance != null)
        {
            var cA = SettlementClusterManager.Instance.GetClusterInfo(hexA);
            var cB = SettlementClusterManager.Instance.GetClusterInfo(hexB);
            if (cA != null && cB != null && string.Equals(cA.ClusterKey, cB.ClusterKey, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    public bool ShouldInterceptMapHit(in RaycastHit hit)
    {
        if (hit.collider == null) return false;
        return TryResolveStructureFromHit(hit, out _, out _);
    }

    private bool CanInspectWorld()
    {
        if (FeatureUnlockRuntime.HasInstance && FeatureUnlockRuntime.Instance.IsUnlockSequenceActive) return false;
        if (WildAlphaInteractable.IsModalOpen) return false;
        var kb = Keyboard.current;
        if (kb != null && (kb.leftAltKey.isPressed || kb.rightAltKey.isPressed)) return false;
        foreach (var drag in FindObjectsByType<CardDrag>())
        {
            if (drag != null && drag.IsDragging) return false;
        }
        if (TerraformToolController.IsActiveToolMode) return false;
        return true;
    }

    private static void OpenBreedingTowerUI(HexCoordinates hex)
    {
        if (FeatureUnlockRuntime.HasInstance && FeatureUnlockRuntime.Instance.IsUnlockSequenceActive) return;
        if (CreationLabUI.Instance != null)
        {
            CreationLabUI.Instance.OpenForTower(hex);
            return;
        }

        var canvas = FindAnyObjectByType<Canvas>();
        if (canvas != null)
        {
            var uiGo = new GameObject("CreationLabUI", typeof(CreationLabUI));
            uiGo.transform.SetParent(canvas.transform, false);
            CreationLabUI.Instance?.OpenForTower(hex);
        }
    }

    public void OpenForBuilding(HexCoordinates hex)
    {
        if (FeatureUnlockRuntime.HasInstance && FeatureUnlockRuntime.Instance.IsUnlockSequenceActive) return;
        var worldGen = FindAnyObjectByType<HexWorldGenerator>();
        if (worldGen == null || worldGen.MapTiles == null) return;

        bool wasOpen = IsOpen;
        bool switchedHex = !wasOpen || currentKind != InspectedKind.Building || currentHex != hex;
        currentKind = InspectedKind.Building;
        currentHex = hex;

        if (switchedHex)
        {
            CloseSlotPicker(refreshParent: false);
            if (mainFeedbackText != null) mainFeedbackText.text = string.Empty;
        }

        ShowModal(!wasOpen);
        RefreshBuildingView(hex, worldGen);
        BiomeBuffVisualManager.Instance?.ShowSelectedBuildingBuff(hex, worldGen);
        GameAudioManager.Instance?.PlayClick();
    }

    public void OpenForRiver(HexCoordinates hex)
    {
        var worldGen = FindAnyObjectByType<HexWorldGenerator>();
        if (worldGen == null || worldGen.MapTiles == null) return;

        bool wasOpen = IsOpen;
        currentKind = InspectedKind.River;
        currentHex = hex;
        currentBuildingClusterKey = string.Empty;
        CloseSlotPicker(refreshParent: false);
        if (mainFeedbackText != null) mainFeedbackText.text = string.Empty;

        ShowModal(!wasOpen);
        RefreshRiverView(hex);
        BiomeBuffVisualManager.Instance?.ShowSelectedRiverBuff(hex, worldGen);
        GameAudioManager.Instance?.PlayClick();
    }

    public void Close()
    {
        bool wasOpen = IsOpen;
        currentKind = InspectedKind.None;
        currentBuildingClusterKey = string.Empty;
        CloseSlotPicker(refreshParent: false);

        if (popRoutine != null)
        {
            StopCoroutine(popRoutine);
            popRoutine = null;
        }

        if (rootModal != null && rootModal.activeSelf)
        {
            rootModal.SetActive(false);
            EconomyHUD.MarkWindowClosed();
        }

        BiomeBuffVisualManager.ExistingInstance?.ClearSelectionBuff();
        if (wasOpen && !isQuitting) GameAudioManager.Instance?.PlayClick();
    }

    private void OnBackdropClicked()
    {
        var mouse = Mouse.current;
        if (mouse != null && CanInspectWorld())
        {
            Vector2 pos = mouse.position.ReadValue();
            if (TryResolveStructureAtScreenPos(pos, out InspectedKind kind, out HexCoordinates hex))
            {
                if (IsSameInspectedTarget(kind, hex, currentKind, currentHex))
                {
                    Close();
                    return;
                }

                // Record first click so quick double-clicking onto another Building/River opens it right away
                lastClickKind = kind;
                lastClickHex = hex;
                lastClickTime = Time.unscaledTime;
                lastClickPos = pos;
                Close();
                return;
            }

            Close();
            lastClickKind = InspectedKind.None;
            lastClickTime = -10f;
            ResourceInventoryUIController.Instance?.RegisterExternalFirstClick(pos);
            return;
        }

        lastClickKind = InspectedKind.None;
        lastClickTime = -10f;
        Close();
    }

    private void ShowModal(bool animateEntrance)
    {
        if (rootModal == null) BuildUI();
        rootModal.SetActive(true);
        EconomyHUD.BringWindowToFront(rootModal);
        SyncStageScale();

        if (animateEntrance && panelRect != null && gameObject.activeInHierarchy)
        {
            if (popRoutine != null) StopCoroutine(popRoutine);
            popRoutine = StartCoroutine(AnimateRectPopIn(panelRect, r => popRoutine = null));
        }
        else if (panelRect != null)
        {
            panelRect.localScale = Vector3.one;
        }
    }

    private IEnumerator AnimateRectPopIn(RectTransform target, Action<RectTransform> onDone, float targetScale = 1f)
    {
        float duration = 0.14f;
        float elapsed = 0f;
        target.localScale = Vector3.one * (targetScale * 0.94f);
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float ease = 1f - Mathf.Pow(1f - t, 3f);
            float s = targetScale * Mathf.Lerp(0.94f, 1f, ease);
            target.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        target.localScale = Vector3.one * targetScale;
        onDone?.Invoke(target);
    }

    private bool IsSlotPickerOpen() => slotPickerOverlay != null && slotPickerOverlay.activeSelf && editingSlotIndex >= 0;

    private void OpenSlotPicker(int slotIndex)
    {
        if (currentKind != InspectedKind.Building || string.IsNullOrEmpty(currentBuildingClusterKey)) return;
        var cluster = SettlementClusterManager.Instance != null
            ? SettlementClusterManager.Instance.GetClusterInfo(currentHex)
            : null;
        if (cluster != null && cluster.IsUnderConstruction)
        {
            ShowMainFeedback("Building is upgrading — locked until complete.", LumiWorldUITheme.Warning);
            return;
        }
        int unlocked = cluster != null ? cluster.UnlockedFoodSlots : 1;
        if (slotIndex < 0 || slotIndex >= unlocked) return;

        bool wasClosed = !IsSlotPickerOpen();
        editingSlotIndex = slotIndex;

        // Pre-seed pending selection from existing slot value (or clear so first eligible food picks automatically)
        if (AutoFeedUI.Instance != null &&
            AutoFeedUI.Instance.TryGetClusterSlot(currentBuildingClusterKey, editingSlotIndex, out string curId, out int curBud))
        {
            pendingFoodId = curId;
            pendingBudget = curBud;
        }
        else
        {
            pendingFoodId = string.Empty;
            pendingBudget = 0;
        }

        if (slotPickerOverlay != null)
        {
            slotPickerOverlay.SetActive(true);
            slotPickerOverlay.transform.SetAsLastSibling();
            float modalScale = LumiWorldUITheme.ComputeResponsiveModalScale(this, AssignPopupWidth, AssignPopupHeight, marginX: 44f, marginY: 88f);
            if (wasClosed && gameObject.activeInHierarchy)
            {
                if (sidePopRoutine != null) StopCoroutine(sidePopRoutine);
                sidePopRoutine = StartCoroutine(AnimateRectPopIn(slotPickerRect, _ => sidePopRoutine = null, modalScale));
            }
            else if (slotPickerRect != null)
            {
                slotPickerRect.localScale = Vector3.one * modalScale;
            }
        }

        if (pickerFeedbackText != null) pickerFeedbackText.text = string.Empty;
        RefreshSlotPickerUI();
        UpdateSlotSelectionOutlines();
        GameAudioManager.Instance?.PlayClick();
    }

    private void CloseSlotPicker(bool refreshParent = true)
    {
        recipeTooltipController?.Hide();
        if (missingFoodRecipeModal != null)
        {
            Destroy(missingFoodRecipeModal);
            missingFoodRecipeModal = null;
        }
        editingSlotIndex = -1;
        pendingFoodId = string.Empty;
        pendingBudget = 0;
        if (sidePopRoutine != null)
        {
            StopCoroutine(sidePopRoutine);
            sidePopRoutine = null;
        }
        if (slotPickerOverlay != null && slotPickerOverlay.activeSelf)
        {
            slotPickerOverlay.SetActive(false);
        }
        if (refreshParent)
        {
            UpdateSlotSelectionOutlines();
        }
    }

    private void UpdateSlotSelectionOutlines()
    {
        for (int i = 0; i < 3; i++)
        {
            if (slotRows[i] != null && slotRows[i].selectedBorder != null)
            {
                slotRows[i].selectedBorder.gameObject.SetActive(IsSlotPickerOpen() && editingSlotIndex == i);
            }
        }
    }

    private void RefreshBuildingView(HexCoordinates hex, HexWorldGenerator worldGen)
    {
        var cluster = SettlementClusterManager.Instance != null
            ? SettlementClusterManager.Instance.GetClusterInfo(hex)
            : null;

        SettlementTile tile = null;
        Sprite cardArtwork = null;
        if (worldGen.MapTiles.TryGetValue(hex, out GameObject tileObj) && tileObj != null)
        {
            tile = tileObj.GetComponent<SettlementTile>();
            cardArtwork = ResolveBuildingCardSprite(tileObj);
        }

        string displayName = cluster != null && !string.IsNullOrEmpty(cluster.DisplayName)
            ? cluster.DisplayName
            : (tile != null && !string.IsNullOrEmpty(tile.BuildingDisplayName) ? tile.BuildingDisplayName : BuildingRules.GranaryPostDisplayName);
        string typeId = cluster != null ? cluster.BuildingTypeId : (tile != null ? tile.BuildingTypeId : BuildingRules.GranaryPostTypeId);
        BuildingUpgradeMethod upgradeMethod = cluster != null ? cluster.UpgradeMethod : (tile != null ? tile.UpgradeMethod : BuildingUpgradeMethod.ClusterExpansion);
        BuildingFunctionKind funcKind = cluster != null ? cluster.FunctionKind : (tile != null ? tile.FunctionKind : BuildingFunctionKind.AutoFeeding);
        int level = cluster != null ? cluster.Level : (tile != null ? Mathf.Max(1, tile.BuildingLevel) : 1);
        int maxLevel = cluster != null ? cluster.MaxLevel : (tile != null ? Mathf.Max(1, tile.MaxLevel) : BuildingRules.GranaryPostMaxLevel);
        List<HexCoordinates> clusterHexes = cluster != null && cluster.Hexes.Count > 0 ? cluster.Hexes : new List<HexCoordinates> { hex };
        int tileCount = clusterHexes.Count;
        int radius = cluster != null ? cluster.AuraRadius : BuildingRules.GetAuraRadius(typeId, level);
        int unlockedSlots = cluster != null ? cluster.UnlockedFoodSlots : BuildingRules.GetUnlockedFoodSlots(typeId, level);
        currentBuildingClusterKey = cluster != null ? cluster.ClusterKey : BuildingRules.BuildClusterKey(typeId, clusterHexes);

        // Sync Granary #N numbering cleanly with Automatic Feeding tabs
        if (funcKind == BuildingFunctionKind.AutoFeeding && SettlementClusterManager.Instance != null)
        {
            var granaries = SettlementClusterManager.Instance.GetGranaryPostClusters();
            int granaryIndex = granaries.FindIndex(c => c != null && string.Equals(c.ClusterKey, currentBuildingClusterKey, StringComparison.Ordinal));
            if (granaryIndex >= 0)
            {
                displayName = $"{displayName} #{granaryIndex + 1}";
            }
        }

        ApplyHeaderEmblem(cardArtwork, LumiWorldUITheme.Glyph("G-30") ?? LumiWorldUITheme.Glyph("G-06"), new Color(0.95f, 0.78f, 0.28f, 0.28f));

        bool isInitialBuild = cluster != null && cluster.IsInitialConstruction;
        bool isUnderConst = cluster != null && cluster.IsUnderConstruction;
        float buildRem = (isUnderConst && BuildingConstructionRuntime.HasInstance)
            ? BuildingConstructionRuntime.Instance.GetRemainingSeconds(currentBuildingClusterKey)
            : 0f;

        titleText.text = displayName;
        levelPillBg.gameObject.SetActive(true);
        if (isInitialBuild)
        {
            levelPillBg.color = new Color(0.97f, 0.92f, 0.80f, 1f);
            levelPillText.text = "Building Lv. 1";
            levelPillText.color = new Color(0.62f, 0.39f, 0.08f, 1f);
        }
        else
        {
            levelPillBg.color = level >= maxLevel ? new Color(0.84f, 0.90f, 0.80f, 1f) : LumiWorldUITheme.Inset;
            levelPillText.text = $"Lv. {level}/{maxLevel}";
            levelPillText.color = level >= maxLevel ? LumiWorldUITheme.Success : LumiWorldUITheme.Text;
        }

        LumiWorldUITheme.PlaceTopLeft(footprintGroup, 174f, 52f, 180f, 24f);
        footprintGlyphImg.sprite = LumiWorldUITheme.FootprintGlyph(tileCount);
        subtitleText.text = $"{tileCount} {(tileCount == 1 ? "tile" : "tiles")}";

        List<string> buffedBiomeNames = CollectBuffedBiomeNamesInAura(BiomeBuffCalculator.CollectAuraHexesAroundCluster(clusterHexes, radius));
        int buffedCount = buffedBiomeNames.Count;

        if (funcKind == BuildingFunctionKind.AutoFeeding)
        {
            effectWellBg.color = LumiWorldUITheme.Slot;
            effectIcon.sprite = LumiWorldUITheme.Glyph("G-06") ?? LumiWorldUITheme.Glyph("G-17");

            if (isInitialBuild)
            {
                effectIcon.color = new Color(0.82f, 0.56f, 0.14f, 1f);
                effectTitleText.text = $"Under Construction · {BuildingRules.FormatDurationCompact(buildRem)}";
                effectTitleText.color = new Color(0.62f, 0.39f, 0.08f, 1f);
                effectText.text = "Completes Lv. 1 to unlock Auto Feeding";
            }
            else if (buffedCount > 0)
            {
                effectIcon.color = LumiWorldUITheme.Success;
                string joined = buffedCount <= 2
                    ? string.Join(", ", buffedBiomeNames)
                    : $"{buffedBiomeNames[0]}, {buffedBiomeNames[1]} +{buffedCount - 2}";
                effectTitleText.text = $"Feeding {joined}";
                effectTitleText.color = LumiWorldUITheme.Success;
                effectText.text = isUnderConst
                    ? $"{radius}-hex aura · Expanding to Lv. {cluster.TargetLevel}"
                    : $"{radius}-hex aura · {buffedCount} {(buffedCount == 1 ? "Biome" : "Biomes")}";
            }
            else
            {
                effectIcon.color = LumiWorldUITheme.Muted;
                effectTitleText.text = $"Auto-Feed · {radius}-hex aura";
                effectTitleText.color = LumiWorldUITheme.Text;
                effectText.text = isUnderConst
                    ? $"Expanding to Lv. {cluster.TargetLevel}"
                    : "No Biomes within range yet";
            }

            slotsSectionObj.SetActive(true);
            metricsSectionObj.SetActive(false);
            rulesContainer.SetActive(false);

            int configuredSlots = AutoFeedUI.Instance != null
                ? AutoFeedUI.Instance.GetClusterConfiguredSlotCount(currentBuildingClusterKey)
                : 0;
            int threshold = ResourceProductionRuntime.Instance?.CareSettings != null
                ? Mathf.RoundToInt(ResourceProductionRuntime.Instance.CareSettings.autoFeedAtSatiety)
                : 20;
            slotsHeaderText.text = $"Auto-Feed ({configuredSlots}/{unlockedSlots})";
            if (isInitialBuild)
            {
                slotsHintText.text = $"Building · {BuildingRules.FormatDurationCompact(buildRem)}";
            }
            else if (isUnderConst)
            {
                slotsHintText.text = configuredSlots > 0
                    ? $"Upgrading ({BuildingRules.FormatDurationCompact(buildRem)}) · Active feed continues"
                    : $"Upgrading · Locked ({BuildingRules.FormatDurationCompact(buildRem)})";
            }
            else
            {
                slotsHintText.text = $"Auto-eats at ≤ {threshold}% Fullness";
            }

            for (int i = 0; i < 3; i++)
            {
                bool unlocked = !isInitialBuild && i < unlockedSlots;
                int unlockLv = BuildingRules.GetRequiredLevelForFoodSlot(i);
                string foodId = string.Empty;
                int budget = 0;
                bool hasFood = unlocked && AutoFeedUI.Instance != null &&
                               AutoFeedUI.Instance.TryGetClusterSlot(currentBuildingClusterKey, i, out foodId, out budget);
                BindSlotRow(i, unlocked, unlockLv, hasFood, foodId, budget, lockedByUpgrade: isUnderConst);
            }
            UpdateSlotSelectionOutlines();

            bool canFeedNow = !isUnderConst && configuredSlots > 0;
            string granaryActionLabel = isInitialBuild
                ? $"Building · {BuildingRules.FormatDurationCompact(buildRem)}"
                : (isUnderConst
                    ? $"Upgrading · {BuildingRules.FormatDurationCompact(buildRem)}"
                    : (canFeedNow ? "Feed Nearby Now" : "Tap a slot to add food"));
            ConfigureActionButton(
                visible: true,
                interactable: canFeedNow,
                label: granaryActionLabel,
                primary: canFeedNow,
                topY: GranaryPanelHeight - 64f);
            panelRect.sizeDelta = new Vector2(PanelWidth, GranaryPanelHeight);
        }
        else
        {
            CloseSlotPicker(refreshParent: false);
            effectWellBg.color = LumiWorldUITheme.Slot;
            effectIcon.sprite = LumiWorldUITheme.Glyph("G-17");
            if (isInitialBuild)
            {
                effectIcon.color = new Color(0.82f, 0.56f, 0.14f, 1f);
                effectTitleText.text = $"Under Construction · {BuildingRules.FormatDurationCompact(buildRem)}";
                effectTitleText.color = new Color(0.62f, 0.39f, 0.08f, 1f);
                effectText.text = "Locked until construction completes";
            }
            else if (isUnderConst)
            {
                effectIcon.color = new Color(0.82f, 0.56f, 0.14f, 1f);
                effectTitleText.text = $"Upgrading to Lv. {cluster.TargetLevel}";
                effectTitleText.color = new Color(0.62f, 0.39f, 0.08f, 1f);
                effectText.text = "Locked until upgrade completes";
            }
            else
            {
                effectIcon.color = buffedCount > 0 ? LumiWorldUITheme.Success : LumiWorldUITheme.Text;
                effectTitleText.text = buffedCount > 0 ? $"Buffing {buffedCount} {(buffedCount == 1 ? "Biome" : "Biomes")}" : $"{radius}-hex aura";
                effectTitleText.color = buffedCount > 0 ? LumiWorldUITheme.Success : LumiWorldUITheme.Text;
                effectText.text = upgradeMethod == BuildingUpgradeMethod.DirectUpgrade
                    ? "Direct upgrade"
                    : "Expand adjacent";
            }

            slotsSectionObj.SetActive(false);
            metricsSectionObj.SetActive(true);
            rulesContainer.SetActive(false);

            metric1Label.text = "Aura";
            metric1Value.text = $"{radius} hex";
            metric1Value.color = LumiWorldUITheme.Success;
            metric1Sub.text = buffedCount > 0 ? $"{buffedCount} in range" : "0 in range";
            metric1Sub.color = buffedCount > 0 ? LumiWorldUITheme.Success : LumiWorldUITheme.Muted;

            metric2Label.text = "Upgrade";
            metric2Value.text = upgradeMethod == BuildingUpgradeMethod.DirectUpgrade ? "Direct" : "Expand";
            metric2Value.color = LumiWorldUITheme.Text;
            metric2Sub.text = isUnderConst ? $"-> Lv. {cluster.TargetLevel}" : (level >= maxLevel ? "Max level" : $"Lv. {level}/{maxLevel}");
            metric2Sub.color = LumiWorldUITheme.Muted;

            bool showUpgradeBtn = upgradeMethod == BuildingUpgradeMethod.DirectUpgrade;
            bool canDirectUpgrade = showUpgradeBtn && !isUnderConst && level < maxLevel;
            string directLabel = isInitialBuild
                ? $"Building · {BuildingRules.FormatDurationCompact(buildRem)}"
                : (isUnderConst
                    ? $"Upgrading · {BuildingRules.FormatDurationCompact(buildRem)}"
                    : (canDirectUpgrade ? $"Upgrade to Lv. {level + 1}" : "Max Level"));
            ConfigureActionButton(
                visible: showUpgradeBtn,
                interactable: canDirectUpgrade,
                label: directLabel,
                primary: canDirectUpgrade,
                topY: BuildingDirectUpgradeHeight - 64f);
            panelRect.sizeDelta = new Vector2(PanelWidth, showUpgradeBtn ? BuildingDirectUpgradeHeight : BuildingCompactHeight);
        }
    }

    private void BindSlotRow(int index, bool unlocked, int unlockLevel, bool hasFood, string foodId, int budget, bool lockedByUpgrade)
    {
        SlotRowView view = slotRows[index];
        if (view == null) return;

        // Matches HabitatCreaturePanelUI.CreateResourceSlotCard 1:1
        if (!unlocked)
        {
            view.bg.color = LumiWorldUITheme.Inset;
            if (view.shadow != null) view.shadow.enabled = false;
            view.iconWell.color = LumiWorldUITheme.Slot;
            view.icon.sprite = LumiWorldUITheme.Glyph("Lock");
            view.icon.color = LumiWorldUITheme.Muted;
            var icRt = view.icon.rectTransform;
            icRt.anchorMin = icRt.anchorMax = icRt.pivot = new Vector2(0.5f, 0.5f);
            icRt.offsetMin = Vector2.zero;
            icRt.offsetMax = Vector2.zero;
            icRt.sizeDelta = new Vector2(18f, 18f);

            view.title.text = "Locked slot";
            view.title.color = LumiWorldUITheme.Muted;
            view.sub.text = $"Unlocks at Lv. {unlockLevel}";
            view.sub.color = LumiWorldUITheme.Muted;
            if (view.actionBtnObj != null) view.actionBtnObj.SetActive(false);
            view.button.interactable = false;
            return;
        }

        view.button.interactable = !lockedByUpgrade;
        view.bg.color = LumiWorldUITheme.Surface;
        if (view.shadow != null) view.shadow.enabled = true;
        view.iconWell.color = LumiWorldUITheme.Slot;
        if (view.actionBtnObj != null) view.actionBtnObj.SetActive(!lockedByUpgrade || hasFood);

        if (hasFood)
        {
            var res = ResourceCatalog.Find(foodId);
            string foodName = ResourceInventoryUIPresentation.LocalizeResourceName(foodId, res != null ? res.resourceName : foodId);
            int stock = GetInventoryStock(foodId);

            if (res != null && res.icon != null)
            {
                view.icon.sprite = res.icon;
                view.icon.color = Color.white;
                var icRt = view.icon.rectTransform;
                icRt.anchorMin = Vector2.zero;
                icRt.anchorMax = Vector2.one;
                icRt.offsetMin = new Vector2(4f, 4f);
                icRt.offsetMax = new Vector2(-4f, -4f);
            }
            else
            {
                view.icon.sprite = LumiWorldUITheme.Glyph("G-06");
                view.icon.color = LumiWorldUITheme.Muted;
                var icRt = view.icon.rectTransform;
                icRt.anchorMin = icRt.anchorMax = icRt.pivot = new Vector2(0.5f, 0.5f);
                icRt.offsetMin = Vector2.zero;
                icRt.offsetMax = Vector2.zero;
                icRt.sizeDelta = new Vector2(18f, 18f);
            }

            view.title.text = foodName;
            view.title.color = LumiWorldUITheme.Text;
            view.sub.text = lockedByUpgrade
                ? $"Budget {budget} · Auto-Feed active"
                : (stock > 0 ? $"Budget {budget} · Stock {stock}" : "Out of stock");
            view.sub.color = lockedByUpgrade
                ? LumiWorldUITheme.Muted
                : (stock > 0 ? LumiWorldUITheme.Success : LumiWorldUITheme.Warning);

            if (view.actionBtnBg != null) view.actionBtnBg.color = LumiWorldUITheme.Inset;
            if (view.actionBtnLabel != null)
            {
                view.actionBtnLabel.text = lockedByUpgrade ? "Locked" : "Change";
                view.actionBtnLabel.color = lockedByUpgrade ? LumiWorldUITheme.Muted : LumiWorldUITheme.Text;
            }
        }
        else
        {
            view.icon.sprite = lockedByUpgrade ? (LumiWorldUITheme.Glyph("Lock") ?? LumiWorldUITheme.Glyph("G-06")) : (LumiWorldUITheme.Glyph("Plus") ?? LumiWorldUITheme.Glyph("G-06"));
            view.icon.color = LumiWorldUITheme.Muted;
            var icRt = view.icon.rectTransform;
            icRt.anchorMin = icRt.anchorMax = icRt.pivot = new Vector2(0.5f, 0.5f);
            icRt.offsetMin = Vector2.zero;
            icRt.offsetMax = Vector2.zero;
            icRt.sizeDelta = new Vector2(18f, 18f);

            view.title.text = lockedByUpgrade ? "Slot locked" : "Unassigned slot";
            view.title.color = lockedByUpgrade ? LumiWorldUITheme.Muted : LumiWorldUITheme.Text;
            view.sub.text = lockedByUpgrade ? "Locked while upgrading" : "Tap to assign food";
            view.sub.color = LumiWorldUITheme.Muted;

            if (view.actionBtnBg != null) view.actionBtnBg.color = LumiWorldUITheme.Primary;
            if (view.actionBtnLabel != null)
            {
                view.actionBtnLabel.text = "Assign";
                view.actionBtnLabel.color = Color.white;
            }
        }
    }

    private void RefreshSlotPickerUI()
    {
        if (!IsSlotPickerOpen() || pickerFoodContent == null) return;

        var cluster = SettlementClusterManager.Instance != null
            ? SettlementClusterManager.Instance.GetClusterInfo(currentHex)
            : null;
        if (pickerHeaderTitle != null)
        {
            pickerHeaderTitle.text = $"Assign food · Slot {editingSlotIndex + 1}";
        }
        if (pickerHeaderSub != null)
        {
            pickerHeaderSub.text = cluster != null
                ? $"Granary Post · Lv.{cluster.Level}/{cluster.MaxLevel} ({cluster.AuraRadius}-hex aura)"
                : "Granary Post";
        }

        string assignedFoodId = string.Empty;
        int assignedBudget = 0;
        bool hasAssigned = AutoFeedUI.Instance != null &&
                           AutoFeedUI.Instance.TryGetClusterSlot(currentBuildingClusterKey, editingSlotIndex, out assignedFoodId, out assignedBudget);

        if (pickerClearBtn != null)
        {
            pickerClearBtn.gameObject.SetActive(hasAssigned);
        }

        // Collect all foods (stocked first, then unowned craftable foods for tooltip/Crafting navigation)
        var production = ResourceProductionRuntime.Instance;
        var inventory = production != null ? production.Inventory : null;
        var foodItems = new List<ResourceUIItem>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (production != null && production.FoodTypes != null)
        {
            foreach (var f in production.FoodTypes)
            {
                if (f == null || string.IsNullOrEmpty(f.ResourceId)) continue;
                int stock = inventory != null ? inventory.GetAmount(f.ResourceId) : 0;
                if (!seen.Add(f.ResourceId)) continue;

                var res = CraftingCatalog.GetResource(f.ResourceId) ?? ResourceCatalog.Find(f.ResourceId);
                foodItems.Add(new ResourceUIItem
                {
                    id = f.ResourceId,
                    name = ResourceInventoryUIPresentation.LocalizeResourceName(f.ResourceId, res != null ? res.resourceName : f.ResourceId),
                    icon = res != null ? res.icon : null,
                    stock = stock
                });
            }
        }

        if (hasAssigned && !seen.Contains(assignedFoodId))
        {
            var res = CraftingCatalog.GetResource(assignedFoodId) ?? ResourceCatalog.Find(assignedFoodId);
            foodItems.Insert(0, new ResourceUIItem
            {
                id = assignedFoodId,
                name = ResourceInventoryUIPresentation.LocalizeResourceName(assignedFoodId, res != null ? res.resourceName : assignedFoodId),
                icon = res != null ? res.icon : null,
                stock = inventory != null ? inventory.GetAmount(assignedFoodId) : 0
            });
        }

        foodItems.Sort((a, b) =>
        {
            bool aCur = hasAssigned && string.Equals(a.id, assignedFoodId, StringComparison.OrdinalIgnoreCase);
            bool bCur = hasAssigned && string.Equals(b.id, assignedFoodId, StringComparison.OrdinalIgnoreCase);
            if (aCur != bCur) return aCur ? -1 : 1;
            int hasA = a.stock > 0 ? 0 : 1;
            int hasB = b.stock > 0 ? 0 : 1;
            if (hasA != hasB) return hasA.CompareTo(hasB);
            return string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase);
        });

        // Ensure valid pending selection if empty or no longer available
        if (string.IsNullOrEmpty(pendingFoodId) || !foodItems.Exists(f => string.Equals(f.id, pendingFoodId, StringComparison.OrdinalIgnoreCase) && f.stock > 0))
        {
            var firstEligible = foodItems.Find(f => f.stock > 0 && FindOtherSlotUsingFood(f.id) < 0);
            if (firstEligible != null)
            {
                pendingFoodId = firstEligible.id;
                pendingBudget = Mathf.Min(Mathf.Max(1, firstEligible.stock), 20);
            }
            else if (hasAssigned && foodItems.Exists(f => string.Equals(f.id, assignedFoodId, StringComparison.OrdinalIgnoreCase)))
            {
                pendingFoodId = assignedFoodId;
                pendingBudget = assignedBudget;
            }
            else
            {
                pendingFoodId = string.Empty;
                pendingBudget = 0;
            }
        }

        ResourceUIGraphics.Clear(pickerFoodContent);
        pickerFoodBorders.Clear();

        if (pickerEmptyFoodText != null)
        {
            pickerEmptyFoodText.gameObject.SetActive(foodItems.Count == 0);
        }

        const float rowW = 460f;
        const float rowH = 72f;
        const float gapY = 10f;
        float curY = 4f;

        ResourceUIItem pendingItem = null;
        for (int i = 0; i < foodItems.Count; i++)
        {
            var item = foodItems[i];
            bool isSelected = string.Equals(item.id, pendingFoodId, StringComparison.OrdinalIgnoreCase);
            if (isSelected) pendingItem = item;
            int otherSlotIdx = FindOtherSlotUsingFood(item.id);
            bool usedElsewhere = otherSlotIdx >= 0;

            var rowObj = new GameObject("PickFood_" + item.id, typeof(RectTransform), typeof(Image), typeof(Button));
            rowObj.transform.SetParent(pickerFoodContent, false);
            var rowRt = rowObj.GetComponent<RectTransform>();
            LumiWorldUITheme.PlaceTopLeft(rowRt, 4f, curY, rowW, rowH);

            bool isCurrentFood = hasAssigned && string.Equals(item.id, assignedFoodId, StringComparison.OrdinalIgnoreCase);
            bool isMissingAndCraftable = item.stock <= 0 && !usedElsewhere && !isCurrentFood;

            var rowBg = rowObj.GetComponent<Image>();
            rowBg.sprite = LumiWorldUITheme.SurfaceSprite;
            rowBg.type = Image.Type.Sliced;
            rowBg.color = (usedElsewhere || isMissingAndCraftable) ? new Color(0.89f, 0.87f, 0.84f, 0.78f) : LumiWorldUITheme.Surface;
            rowObj.AddComponent<ResourceUIInputBlocker>();
            LumiWorldUITheme.AddSoftElevation(rowObj, 3f, 0.14f);

            var icWell = LumiWorldUITheme.CreateRoundedSurface(rowRt, "IconBox", LumiWorldUITheme.Slot, Color.clear, 12, 0f, 0f, 0f);
            LumiWorldUITheme.PlaceTopLeft(icWell.rectTransform, 12f, 10f, 52f, 52f);

            if (item.icon != null)
            {
                var icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                icObj.transform.SetParent(icWell.transform, false);
                LumiWorldUITheme.Stretch(icObj.GetComponent<RectTransform>(), 4f);
                var icImg = icObj.GetComponent<Image>();
                icImg.sprite = item.icon;
                icImg.preserveAspect = true;
                icImg.color = (usedElsewhere || isMissingAndCraftable) ? new Color(0.75f, 0.75f, 0.75f, 0.50f) : Color.white;
                icImg.raycastTarget = false;
            }

            var nameTmp = LumiWorldUITheme.CreateLabel(rowRt, "Name", item.name, 16.5f, (usedElsewhere || isMissingAndCraftable) ? LumiWorldUITheme.Muted : LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineLeft);
            LumiWorldUITheme.PlaceTopLeft(nameTmp.rectTransform, 76f, 12f, 224f, 24f);

            string stockSubText = item.stock > 0
                ? $"Stock: {item.stock:N0} available"
                : (isMissingAndCraftable ? "Out of stock · Tap to craft" : "Out of stock");
            var stockTmp = LumiWorldUITheme.CreateLabel(rowRt, "Stock", stockSubText, 13f, item.stock > 0 ? LumiWorldUITheme.Muted : LumiWorldUITheme.Warning, false, TextAlignmentOptions.MidlineLeft);
            LumiWorldUITheme.PlaceTopLeft(stockTmp.rectTransform, 76f, 36f, 224f, 20f);

            // Status pill on right ("Available" vs "In Slot N" vs "Craft ->")
            if (usedElsewhere)
            {
                var badgeBg = LumiWorldUITheme.CreateRoundedSurface(rowRt, "UsedBadge", LumiWorldUITheme.Inset, LumiWorldUITheme.Edge, 14, 1f, 0f, 0f);
                LumiWorldUITheme.PlaceTopRight(badgeBg.rectTransform, 14f, 20f, 96f, 32f);
                var badgeTxt = LumiWorldUITheme.CreateLabel(badgeBg.transform, "Text", $"In Slot {otherSlotIdx + 1}", 12.5f, LumiWorldUITheme.Muted, true, TextAlignmentOptions.Center);
                LumiWorldUITheme.Stretch(badgeTxt.rectTransform);
            }
            else if (isMissingAndCraftable)
            {
                var craftBg = LumiWorldUITheme.CreateRoundedSurface(rowRt, "CraftBadge", new Color(0.98f, 0.92f, 0.86f, 1f), new Color(0.83f, 0.54f, 0.27f, 1f), 14, 1.2f, 0f, 0f);
                LumiWorldUITheme.PlaceTopRight(craftBg.rectTransform, 14f, 20f, 96f, 32f);
                var craftTxt = LumiWorldUITheme.CreateLabel(craftBg.transform, "Text", "Craft →", 12.5f, new Color(0.56f, 0.29f, 0.06f, 1f), true, TextAlignmentOptions.Center);
                LumiWorldUITheme.Stretch(craftTxt.rectTransform);
            }
            else
            {
                var statusObj = new GameObject("StatusBadge", typeof(RectTransform));
                statusObj.transform.SetParent(rowRt, false);
                LumiWorldUITheme.PlaceTopRight(statusObj.GetComponent<RectTransform>(), 14f, 20f, 108f, 32f);
                var stIcObj = new GameObject("Check", typeof(RectTransform), typeof(Image));
                stIcObj.transform.SetParent(statusObj.transform, false);
                LumiWorldUITheme.PlaceTopLeft(stIcObj.GetComponent<RectTransform>(), 4f, 6f, 20f, 20f);
                var stIc = stIcObj.GetComponent<Image>();
                stIc.sprite = LumiWorldUITheme.StatusReadySprite;
                stIc.preserveAspect = true;
                stIc.raycastTarget = false;
                var stTxt = LumiWorldUITheme.CreateLabel(statusObj.transform, "Text", "Available", 14f, LumiWorldUITheme.Success, true, TextAlignmentOptions.MidlineLeft);
                LumiWorldUITheme.PlaceTopLeft(stTxt.rectTransform, 28f, 0f, 80f, 32f);
            }

            var borderObj = new GameObject("SelectedBorder", typeof(RectTransform), typeof(Image));
            borderObj.transform.SetParent(rowRt, false);
            LumiWorldUITheme.Stretch(borderObj.GetComponent<RectTransform>());
            var borderImg = borderObj.GetComponent<Image>();
            borderImg.sprite = LumiWorldUITheme.GetBorderedSurfaceSprite("SelOutline_R16_S3.0", Color.clear, LumiWorldUITheme.Primary, 16, 3f);
            borderImg.type = Image.Type.Sliced;
            borderImg.color = Color.white;
            borderImg.raycastTarget = false;
            borderImg.gameObject.SetActive(isSelected);
            pickerFoodBorders[item.id] = borderImg;

            var btn = rowObj.GetComponent<Button>();
            btn.targetGraphic = rowBg;
            LumiWorldUITheme.ApplyButtonDisabledNeutral(btn);
            btn.interactable = !usedElsewhere;
            string capturedId = item.id;
            int capturedStock = item.stock;
            if (isMissingAndCraftable)
            {
                MissingFoodRecipePrompt.AttachHoverTooltip(rowObj, rowRt, capturedId, recipeTooltipController);
                btn.onClick.AddListener(() => OpenMissingFoodRecipeModal(capturedId));
            }
            else
            {
                MissingFoodRecipePrompt.DetachHoverTooltip(rowObj);
                btn.onClick.AddListener(() => OnPickFoodRow(capturedId, capturedStock));
            }

            curY += rowH + gapY;
        }

        pickerFoodContent.sizeDelta = new Vector2(rowW + 8f, Mathf.Max(468f, curY + 8f));
        RefreshPickerDetailCard(pendingItem, hasAssigned && string.Equals(assignedFoodId, pendingFoodId, StringComparison.OrdinalIgnoreCase) ? assignedBudget : 0);
    }

    private void RefreshPickerDetailCard(ResourceUIItem item, int existingBudget)
    {
        bool valid = item != null && FindOtherSlotUsingFood(item.id) < 0;
        int stock = item != null ? item.stock : 0;
        int maxCap = Mathf.Max(1, Mathf.Max(stock, existingBudget));

        if (valid)
        {
            if (pendingBudget <= 0)
            {
                pendingBudget = existingBudget > 0 ? existingBudget : Mathf.Min(stock, 20);
            }
            pendingBudget = Mathf.Clamp(pendingBudget, 1, maxCap);
        }

        if (pickerDetailIcon != null)
        {
            pickerDetailIcon.sprite = item != null ? item.icon : null;
            pickerDetailIcon.gameObject.SetActive(item != null && item.icon != null);
        }
        if (pickerDetailName != null)
        {
            pickerDetailName.text = item != null ? item.name : "Select a food";
        }
        if (pickerDetailStatus != null)
        {
            pickerDetailStatus.text = item == null
                ? "Choose from Inventory on the left"
                : (stock > 0 ? $"Available · {stock:N0} in Inventory" : "Out of stock in Inventory");
            pickerDetailStatus.color = item != null && stock > 0 ? LumiWorldUITheme.Success : LumiWorldUITheme.Muted;
        }

        if (pickerCapCard != null)
        {
            pickerCapMax = maxCap;
            pickerCapStockText.text = valid ? $"Max: {maxCap:N0}" : "Max: —";
            if (pickerCapInput != null)
            {
                pickerCapInput.interactable = valid;
                pickerCapInput.SetTextWithoutNotify(valid ? pendingBudget.ToString() : "");
            }

            if (pickerDecBtn != null) pickerDecBtn.interactable = valid && pendingBudget > 1;
            if (pickerIncBtn != null) pickerIncBtn.interactable = valid && pendingBudget < maxCap;
            if (pickerMaxBtn != null) pickerMaxBtn.interactable = valid && maxCap > 0 && pendingBudget != maxCap;

            if (pickerCapSlider != null)
            {
                suppressSliderCallback = true;
                pickerCapSlider.interactable = valid && maxCap > 1;
                pickerCapSlider.minValue = 1;
                pickerCapSlider.maxValue = maxCap;
                pickerCapSlider.SetValueWithoutNotify(valid ? pendingBudget : 1);
                suppressSliderCallback = false;
            }
        }

        if (pickerAssignBtn != null)
        {
            pickerAssignBtn.interactable = valid && (stock > 0 || existingBudget > 0);
        }
    }

    private int FindOtherSlotUsingFood(string foodId)
    {
        if (AutoFeedUI.Instance == null || string.IsNullOrEmpty(currentBuildingClusterKey)) return -1;
        for (int i = 0; i < 3; i++)
        {
            if (i == editingSlotIndex) continue;
            if (AutoFeedUI.Instance.TryGetClusterSlot(currentBuildingClusterKey, i, out string otherId, out _) &&
                string.Equals(otherId, foodId, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }
        return -1;
    }

    private void OpenMissingFoodRecipeModal(string foodId)
    {
        recipeTooltipController?.Hide();
        GameAudioManager.Instance?.PlayClick();
        if (missingFoodRecipeModal != null)
        {
            Destroy(missingFoodRecipeModal);
        }
        missingFoodRecipeModal = MissingFoodRecipePrompt.OpenRecipeModalForFood(
            slotPickerOverlay != null ? slotPickerOverlay.transform : transform,
            foodId,
            onBeforeOpenCrafting: () =>
            {
                CloseSlotPicker(refreshParent: false);
                Close();
            });
    }

    private void OnPickFoodRow(string foodId, int stock)
    {
        if (editingSlotIndex < 0) return;
        GameAudioManager.Instance?.PlayClick();

        pendingFoodId = foodId;
        int existing = 0;
        if (AutoFeedUI.Instance != null &&
            AutoFeedUI.Instance.TryGetClusterSlot(currentBuildingClusterKey, editingSlotIndex, out string curId, out int curBud) &&
            string.Equals(curId, foodId, StringComparison.OrdinalIgnoreCase))
        {
            existing = curBud;
        }
        pendingBudget = existing > 0 ? existing : Mathf.Min(Mathf.Max(1, stock), 20);
        RefreshSlotPickerUI();
    }

    private void ChangePickerBudget(int delta)
    {
        if (string.IsNullOrEmpty(pendingFoodId)) return;
        int maxCap = Mathf.Max(pendingBudget, GetInventoryStock(pendingFoodId));
        int next = Mathf.Clamp(pendingBudget + delta, 1, Mathf.Max(1, maxCap));
        if (next == pendingBudget) return;

        pendingBudget = next;
        GameAudioManager.Instance?.PlayClick();
        RefreshSlotPickerUI();
    }

    private void SetPickerBudgetToMax()
    {
        if (string.IsNullOrEmpty(pendingFoodId)) return;
        int stock = GetInventoryStock(pendingFoodId);
        if (stock <= 0 || pendingBudget == stock) return;

        pendingBudget = stock;
        GameAudioManager.Instance?.PlayClick();
        RefreshSlotPickerUI();
    }

    private void OnPickerSliderChanged(float val)
    {
        if (suppressSliderCallback || string.IsNullOrEmpty(pendingFoodId)) return;
        int next = Mathf.RoundToInt(val);
        if (next == pendingBudget) return;

        pendingBudget = next;
        if (pickerCapInput != null) pickerCapInput.SetTextWithoutNotify(pendingBudget.ToString());
        int maxCap = Mathf.Max(pendingBudget, GetInventoryStock(pendingFoodId));
        pickerCapMax = maxCap;
        if (pickerDecBtn != null) pickerDecBtn.interactable = pendingBudget > 1;
        if (pickerIncBtn != null) pickerIncBtn.interactable = pendingBudget < maxCap;
        if (pickerMaxBtn != null) pickerMaxBtn.interactable = maxCap > 0 && pendingBudget != maxCap;
    }

    private void OnPickerInputChanged(string raw)
    {
        if (string.IsNullOrEmpty(pendingFoodId) || string.IsNullOrEmpty(raw)) return;
        if (!int.TryParse(raw, out int parsed)) return;

        int maxCap = Mathf.Max(1, pickerCapMax);
        int clamped = Mathf.Clamp(parsed, 1, maxCap);
        if (clamped != parsed && pickerCapInput != null)
        {
            pickerCapInput.SetTextWithoutNotify(clamped.ToString());
        }

        pendingBudget = clamped;
        if (pickerCapSlider != null)
        {
            suppressSliderCallback = true;
            pickerCapSlider.SetValueWithoutNotify(pendingBudget);
            suppressSliderCallback = false;
        }
        if (pickerDecBtn != null) pickerDecBtn.interactable = pendingBudget > 1;
        if (pickerIncBtn != null) pickerIncBtn.interactable = pendingBudget < maxCap;
        if (pickerMaxBtn != null) pickerMaxBtn.interactable = maxCap > 0 && pendingBudget != maxCap;
    }

    private void OnPickerInputEnded(string raw)
    {
        if (string.IsNullOrEmpty(pendingFoodId)) return;
        int maxCap = Mathf.Max(1, pickerCapMax);
        int parsed = int.TryParse(raw, out int v) ? v : pendingBudget;
        pendingBudget = Mathf.Clamp(parsed, 1, maxCap);
        if (pickerCapInput != null) pickerCapInput.SetTextWithoutNotify(pendingBudget.ToString());
        if (pickerCapSlider != null)
        {
            suppressSliderCallback = true;
            pickerCapSlider.SetValueWithoutNotify(pendingBudget);
            suppressSliderCallback = false;
        }
        if (pickerDecBtn != null) pickerDecBtn.interactable = pendingBudget > 1;
        if (pickerIncBtn != null) pickerIncBtn.interactable = pendingBudget < maxCap;
        if (pickerMaxBtn != null) pickerMaxBtn.interactable = maxCap > 0 && pendingBudget != maxCap;
    }

    private void OnConfirmAssignSlotClicked()
    {
        if (AutoFeedUI.Instance == null || editingSlotIndex < 0 || string.IsNullOrEmpty(pendingFoodId)) return;

        if (AutoFeedUI.Instance.SetClusterSlot(currentBuildingClusterKey, editingSlotIndex, pendingFoodId, pendingBudget, out string err))
        {
            GameAudioManager.Instance?.PlayClick();
            int assignedCap = pendingBudget;
            CloseSlotPicker(refreshParent: true);
            ShowMainFeedback($"Assigned ({assignedCap} cap)", LumiWorldUITheme.Success);
        }
        else if (!string.IsNullOrEmpty(err))
        {
            ShowPickerFeedback(err, LumiWorldUITheme.Warning);
        }
    }

    private void OnClearCurrentSlotClicked()
    {
        if (AutoFeedUI.Instance == null || editingSlotIndex < 0) return;
        if (AutoFeedUI.Instance.ClearClusterSlot(currentBuildingClusterKey, editingSlotIndex))
        {
            GameAudioManager.Instance?.PlayClick();
            CloseSlotPicker(refreshParent: true);
            ShowMainFeedback("Cleared slot", LumiWorldUITheme.Muted);
        }
    }

    private static int GetInventoryStock(string resourceId)
    {
        if (string.IsNullOrEmpty(resourceId)) return 0;
        var prod = ResourceProductionRuntime.Instance;
        return prod != null && prod.Inventory != null ? prod.Inventory.GetAmount(resourceId) : 0;
    }

    private void RefreshRiverView(HexCoordinates hex)
    {
        var riverMgr = RiverNetworkManager.Instance;
        RiverTileSegment seg = riverMgr != null ? riverMgr.GetRiver(hex) : null;

        List<HexCoordinates> riverCluster = BiomeBuffCalculator.CollectConnectedRiverCluster(
            hex,
            h => riverMgr != null && riverMgr.HasRiver(h));
        int tileCount = Mathf.Max(1, riverCluster.Count);
        HashSet<HexCoordinates> riverSet = new HashSet<HexCoordinates>(riverCluster);

        int buffedBiomes = 0;
        var boostedResidentIds = new HashSet<string>(StringComparer.Ordinal);
        if (HabitatRuntimeManager.TryGetActive(out var hm) && hm.Habitats != null)
        {
            foreach (var hab in hm.Habitats)
            {
                if (hab == null || !hab.IsFormedBiome) continue;
                var habHexes = new List<HexCoordinates>(hab.members.Count);
                foreach (var m in hab.members) habHexes.Add(m.hex);

                RiverBuffTier rTier = BiomeBuffCalculator.EvaluateRiverBuffForCluster(
                    habHexes,
                    h => riverMgr != null && riverMgr.HasRiver(h),
                    riverSet);

                if (rTier != RiverBuffTier.None)
                {
                    buffedBiomes++;
                    if (hab.residents != null)
                    {
                        foreach (var res in hab.residents)
                        {
                            if (res != null && !string.IsNullOrEmpty(res.individualId))
                                boostedResidentIds.Add(res.individualId);
                        }
                    }
                }
            }
        }

        int boostedCreatures = boostedResidentIds.Count;
        int bonusPct = Mathf.RoundToInt(ResourceProductionRuntime.ActiveRiverProductivityBonus * 100f);

        Sprite waterIcon = LumiWorldUITheme.GetWaterDropletSprite();
        Color deepWater = new Color(0.08f, 0.44f, 0.60f, 1f);
        ApplyHeaderEmblem(null, waterIcon, new Color(0.84f, 0.94f, 0.99f, 1f));
        if (emblemFallbackIcon != null)
        {
            emblemFallbackIcon.color = deepWater;
        }

        titleText.text = FormatRiverPiece(seg != null ? seg.pieceType : RiverPieceType.Straight);
        levelPillBg.gameObject.SetActive(true);
        levelPillBg.color = new Color(0.84f, 0.94f, 0.99f, 1f);
        levelPillText.text = "Water";
        levelPillText.color = deepWater;
        LumiWorldUITheme.PlaceTopLeft(footprintGroup, 166f, 52f, 150f, 24f);
        footprintGlyphImg.sprite = LumiWorldUITheme.FootprintGlyph(tileCount);
        subtitleText.text = $"{tileCount} {(tileCount == 1 ? "tile" : "tiles")}";

        effectWellBg.color = new Color(0.87f, 0.95f, 0.99f, 1f);
        effectIcon.sprite = waterIcon;
        effectIcon.color = deepWater;
        effectTitleText.text = buffedBiomes > 0 ? $"Active Stream · +{bonusPct}% Prod" : "Place Near Biomes";
        effectTitleText.color = buffedBiomes > 0 ? deepWater : LumiWorldUITheme.Text;
        effectText.text = buffedBiomes > 0
            ? $"Fireproof {buffedBiomes} {(buffedBiomes == 1 ? "biome" : "biomes")} · {boostedCreatures} {(boostedCreatures == 1 ? "creature" : "creatures")}"
            : "Shields touching biomes & boosts output";

        slotsSectionObj.SetActive(false);
        metricsSectionObj.SetActive(true);
        rulesContainer.SetActive(true);

        metric1Label.text = "Biomes";
        metric1Value.text = $"{buffedBiomes}";
        metric1Value.color = buffedBiomes > 0 ? LumiWorldUITheme.Success : LumiWorldUITheme.Muted;
        metric1Sub.text = buffedBiomes > 0 ? "Fireproof" : "None bordering";
        metric1Sub.color = buffedBiomes > 0 ? LumiWorldUITheme.Success : LumiWorldUITheme.Muted;

        metric2Label.text = "Creatures";
        metric2Value.text = $"{boostedCreatures}";
        metric2Value.color = boostedCreatures > 0 ? LumiWorldUITheme.Text : LumiWorldUITheme.Muted;
        metric2Sub.text = boostedCreatures > 0 ? $"+{bonusPct}% productivity" : "None in buffed biomes";
        metric2Sub.color = boostedCreatures > 0 ? LumiWorldUITheme.Success : LumiWorldUITheme.Muted;

        rulesHeaderText.text = "Stream Effects";
        SetRuleRow(0, "Productivity", $"+{bonusPct}% creature output");
        if (ruleRightTexts[0] != null) ruleRightTexts[0].color = LumiWorldUITheme.Success;
        SetRuleRow(1, "Fire Protection", "Blocks Forest Fire");
        if (ruleRightTexts[1] != null) ruleRightTexts[1].color = LumiWorldUITheme.Text;
        if (ruleRows[2] != null) ruleRows[2].SetActive(false);
        if (rulesCardBg != null) rulesCardBg.rectTransform.sizeDelta = new Vector2(PanelWidth - 40f, 62f);

        ConfigureActionButton(visible: false, interactable: false, label: string.Empty, primary: false, topY: 222f);
        panelRect.sizeDelta = new Vector2(PanelWidth, RiverPanelHeight);
    }

    private void ApplyHeaderEmblem(Sprite artwork, Sprite fallbackGlyph, Color fallbackBgColor)
    {
        bool hasArt = artwork != null;
        if (emblemImage != null)
        {
            emblemImage.gameObject.SetActive(hasArt);
            emblemImage.sprite = artwork;
        }
        if (emblemFallbackBg != null)
        {
            emblemFallbackBg.gameObject.SetActive(!hasArt);
            emblemFallbackBg.color = fallbackBgColor;
        }
        if (emblemFallbackIcon != null)
        {
            emblemFallbackIcon.sprite = fallbackGlyph;
            emblemFallbackIcon.color = LumiWorldUITheme.Text;
        }
    }

    private static Sprite ResolveBuildingCardSprite(GameObject tileObj)
    {
        if (tileObj == null) return null;
        foreach (var pc in tileObj.GetComponentsInChildren<PlacedCard>(true))
        {
            if (pc != null && pc.cardData != null && pc.cardData.IsSettlementCard() && pc.cardData.cardImage != null)
            {
                return pc.cardData.cardImage;
            }
        }
        foreach (var card in Resources.LoadAll<CardData>("Cards"))
        {
            if (card != null && card.IsSettlementCard() && card.cardImage != null)
            {
                return card.cardImage;
            }
        }
        return null;
    }

    private void OnActionButtonClicked()
    {
        if (currentKind != InspectedKind.Building) return;

        var cluster = SettlementClusterManager.Instance != null
            ? SettlementClusterManager.Instance.GetClusterInfo(currentHex)
            : null;
        if (cluster != null && cluster.FunctionKind == BuildingFunctionKind.AutoFeeding)
        {
            if (cluster.IsUnderConstruction)
            {
                ShowMainFeedback("Granary Post is upgrading — locked until complete.", LumiWorldUITheme.Warning);
                return;
            }
            if (AutoFeedUI.Instance == null) return;
            string key = !string.IsNullOrEmpty(currentBuildingClusterKey) ? currentBuildingClusterKey : cluster.ClusterKey;
            int deposited = AutoFeedUI.Instance.TriggerClusterFeedingNow(key, out int creatures, out string reason);
            GameAudioManager.Instance?.PlayClick();

            if (deposited > 0)
            {
                ShowMainFeedback($"Fed {deposited} unit(s) nearby", LumiWorldUITheme.Success);
            }
            else if (creatures == 0)
            {
                ShowMainFeedback($"No residents within {cluster.AuraRadius} hex", LumiWorldUITheme.Muted);
            }
            else if (!string.IsNullOrEmpty(reason))
            {
                ShowMainFeedback(reason, LumiWorldUITheme.Warning);
            }
            else
            {
                ShowMainFeedback("Nearby residents are full", LumiWorldUITheme.Success);
            }
            return;
        }

        if (cluster != null && cluster.UpgradeMethod == BuildingUpgradeMethod.DirectUpgrade &&
            SettlementClusterManager.Instance != null &&
            SettlementClusterManager.Instance.TryDirectUpgrade(currentHex, out _))
        {
            OpenForBuilding(currentHex);
        }
    }

    private void ConfigureActionButton(bool visible, bool interactable, string label, bool primary, float topY)
    {
        if (actionButton == null) return;
        actionButton.gameObject.SetActive(visible);
        if (!visible) return;
        LumiWorldUITheme.PlaceTopLeft(actionButton.GetComponent<RectTransform>(), 20f, topY, PanelWidth - 40f, 46f);
        actionButton.interactable = interactable;
        if (actionButtonLabel != null)
        {
            actionButtonLabel.text = label;
            actionButtonLabel.color = Color.white;
        }
        if (actionButtonBg != null)
        {
            actionButtonBg.color = primary ? LumiWorldUITheme.Primary : new Color(0.62f, 0.59f, 0.55f, 1f);
        }
    }

    private void ShowMainFeedback(string msg, Color col)
    {
        if (mainFeedbackText == null) return;
        mainFeedbackText.text = msg;
        mainFeedbackText.color = col;
        if (feedbackFadeRoutine != null) StopCoroutine(feedbackFadeRoutine);
        feedbackFadeRoutine = StartCoroutine(ClearTextAfterDelay(mainFeedbackText, 3f));
    }

    private void ShowPickerFeedback(string msg, Color col)
    {
        if (pickerFeedbackText == null) return;
        pickerFeedbackText.text = msg;
        pickerFeedbackText.color = col;
        if (pickerFeedbackRoutine != null) StopCoroutine(pickerFeedbackRoutine);
        pickerFeedbackRoutine = StartCoroutine(ClearTextAfterDelay(pickerFeedbackText, 2.5f));
    }

    private static IEnumerator ClearTextAfterDelay(TextMeshProUGUI target, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        if (target != null) target.text = string.Empty;
    }

    private void SetRuleRow(int index, string left, string right)
    {
        if (index < 0 || index >= ruleRows.Length) return;
        if (ruleRows[index] != null) ruleRows[index].SetActive(true);
        if (ruleLeftTexts[index] != null) ruleLeftTexts[index].text = left;
        if (ruleRightTexts[index] != null) ruleRightTexts[index].text = right;
    }

    private static List<string> CollectBuffedBiomeNamesInAura(HashSet<HexCoordinates> auraHexes)
    {
        var names = new List<string>();
        if (auraHexes == null || auraHexes.Count == 0) return names;
        if (!HabitatRuntimeManager.TryGetActive(out var hm) || hm.Habitats == null) return names;

        foreach (var hab in hm.Habitats)
        {
            if (hab == null || !hab.IsFormedBiome) continue;
            bool touches = false;
            foreach (var member in hab.members)
            {
                if (auraHexes.Contains(member.hex))
                {
                    touches = true;
                    break;
                }
            }
            if (touches)
            {
                names.Add(HabitatCreaturePanelStyle.GetAffinityDisplayName(hab.affinity));
            }
        }
        return names;
    }

    private bool TryResolveStructureAtScreenPos(Vector2 screenPos, out InspectedKind kind, out HexCoordinates hex)
    {
        kind = InspectedKind.None;
        hex = default;

        Camera cam = Camera.main;
        if (cam == null) return false;

        var hits = Physics.RaycastAll(cam.ScreenPointToRay(screenPos), 1000f);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < hits.Length; i++)
        {
            if (TryResolveStructureFromHit(hits[i], out kind, out hex))
            {
                return true;
            }

            if (hits[i].collider != null &&
                (hits[i].collider.GetComponentInParent<HexTileInfo>() != null ||
                 hits[i].collider.GetComponentInParent<BiomeSurface>() != null))
            {
                break;
            }
        }

        return false;
    }

    private static bool TryResolveStructureFromHit(in RaycastHit hit, out InspectedKind kind, out HexCoordinates hex)
    {
        kind = InspectedKind.None;
        hex = default;
        if (hit.collider == null) return false;

        SettlementTile settlement = hit.collider.GetComponentInParent<SettlementTile>();
        if (settlement != null)
        {
            kind = InspectedKind.Building;
            hex = settlement.Coordinates;
            return true;
        }

        RiverTileSegment riverSeg = hit.collider.GetComponentInParent<RiverTileSegment>();
        if (riverSeg != null)
        {
            kind = InspectedKind.River;
            hex = riverSeg.placedHex;
            return true;
        }

        if (hit.collider.GetComponentInParent<SettlementBorderBuilder>() != null ||
            hit.collider.GetComponentInParent<SettlementClusterManager>() != null)
        {
            HexCoordinates approx = HexMetrics.WorldToHex(hit.point);
            if (SettlementClusterManager.Instance != null)
            {
                if (SettlementClusterManager.Instance.HasSettlement(approx))
                {
                    kind = InspectedKind.Building;
                    hex = approx;
                    return true;
                }
                HexCoordinates bestNb = default;
                float bestDistSq = float.MaxValue;
                for (int d = 0; d < 6; d++)
                {
                    var nb = approx.GetNeighbor(d);
                    if (!SettlementClusterManager.Instance.HasSettlement(nb)) continue;
                    Vector3 center = HexMetrics.HexToWorldPosition(nb, hit.point.y);
                    float dx = hit.point.x - center.x;
                    float dz = hit.point.z - center.z;
                    float distSq = dx * dx + dz * dz;
                    if (distSq < bestDistSq)
                    {
                        bestDistSq = distSq;
                        bestNb = nb;
                    }
                }
                if (bestDistSq < float.MaxValue)
                {
                    kind = InspectedKind.Building;
                    hex = bestNb;
                    return true;
                }
            }
        }

        HexTileInfo tileInfo = hit.collider.GetComponentInParent<HexTileInfo>();
        if (tileInfo != null)
        {
            if (tileInfo.GetComponent<SettlementTile>() != null ||
                (SettlementClusterManager.Instance != null && SettlementClusterManager.Instance.HasSettlement(tileInfo.coordinates)))
            {
                kind = InspectedKind.Building;
                hex = tileInfo.coordinates;
                return true;
            }

            if (HexMetrics.IsTopSurfaceHit(hit) &&
                RiverNetworkManager.Instance != null &&
                RiverNetworkManager.Instance.HasRiver(tileInfo.coordinates))
            {
                bool hasFormedBiome = HabitatRuntimeManager.TryGetActive(out var hm) &&
                                      hm.FindHabitatByHex(tileInfo.coordinates) is HabitatState hab &&
                                      hab.IsFormedBiome;

                if (!hasFormedBiome || IsPointNearTileRiver(tileInfo.coordinates, hit.point))
                {
                    kind = InspectedKind.River;
                    hex = tileInfo.coordinates;
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsPointNearTileRiver(HexCoordinates hex, Vector3 worldPoint)
    {
        var riverMgr = RiverNetworkManager.Instance;
        if (riverMgr == null) return false;
        RiverTileSegment seg = riverMgr.GetRiver(hex);
        if (seg == null) return false;

        const float maxDistSq = 0.34f * 0.34f;
        Vector3 segPos = seg.transform.position;
        if (seg.CachedPaths != null && seg.CachedPaths.Count > 0)
        {
            for (int p = 0; p < seg.CachedPaths.Count; p++)
            {
                var path = seg.CachedPaths[p];
                for (int w = 0; w < path.Count; w++)
                {
                    Vector3 wp = segPos + path[w].position;
                    float dx = worldPoint.x - wp.x;
                    float dz = worldPoint.z - wp.z;
                    if (dx * dx + dz * dz <= maxDistSq) return true;
                }
            }
        }

        float cdx = worldPoint.x - segPos.x;
        float cdz = worldPoint.z - segPos.z;
        return cdx * cdx + cdz * cdz <= 0.30f * 0.30f;
    }

    private static string FormatRiverPiece(RiverPieceType piece)
    {
        switch (piece)
        {
            case RiverPieceType.SpringHead: return "Spring Head";
            case RiverPieceType.PondBasin: return "Pond Basin";
            case RiverPieceType.Waterfall: return "Waterfall";
            default: return "Mountain Stream";
        }
    }

    private void BuildUI()
    {
        if (rootModal != null) return;

        rootModal = new GameObject("MapStructureInfoModal", typeof(RectTransform));
        rootModal.transform.SetParent(transform, false);
        EconomyHUD.Stretch(rootModal.GetComponent<RectTransform>());

        GameObject backdropObj = new GameObject("Backdrop", typeof(RectTransform), typeof(Image), typeof(Button));
        backdropObj.transform.SetParent(rootModal.transform, false);
        EconomyHUD.Stretch(backdropObj.GetComponent<RectTransform>());
        Image bdImg = backdropObj.GetComponent<Image>();
        bdImg.color = new Color(0.10f, 0.09f, 0.08f, 0.14f);
        Button bdBtn = backdropObj.GetComponent<Button>();
        bdBtn.transition = Selectable.Transition.None;
        bdBtn.onClick.AddListener(OnBackdropClicked);

        GameObject stageObj = new GameObject("Stage", typeof(RectTransform));
        stageObj.transform.SetParent(rootModal.transform, false);
        stageRect = stageObj.GetComponent<RectTransform>();
        SyncStageScale();

        // --- MAIN PANEL (448 du wide, anchored far-right & vertically centered) ---
        GameObject panelObj = new GameObject("StructureInfoPanel", typeof(RectTransform), typeof(Image));
        panelObj.transform.SetParent(stageRect, false);
        panelRect = panelObj.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(1f, 0.5f);
        panelRect.anchorMax = new Vector2(1f, 0.5f);
        panelRect.pivot = new Vector2(1f, 0.5f);
        panelRect.anchoredPosition = new Vector2(-14f, 0f);
        panelRect.sizeDelta = new Vector2(PanelWidth, GranaryPanelHeight);

        Image pBg = panelObj.GetComponent<Image>();
        pBg.sprite = LumiWorldUITheme.WindowSprite;
        pBg.type = Image.Type.Sliced;
        pBg.color = LumiWorldUITheme.Window;
        pBg.raycastTarget = true;
        panelObj.AddComponent<ResourceUIInputBlocker>();
        LumiWorldUITheme.AddSoftElevation(panelObj, 6f, 0.24f);

        // 1. Header: 64x64 Card Art Emblem + Title + Level Pill + Footprint + [x]
        GameObject artObj = new GameObject("StructureArtwork", typeof(RectTransform), typeof(Image));
        artObj.transform.SetParent(panelRect, false);
        LumiWorldUITheme.PlaceTopLeft(artObj.GetComponent<RectTransform>(), 20f, 14f, 64f, 64f);
        emblemImage = artObj.GetComponent<Image>();
        emblemImage.preserveAspect = true;
        emblemImage.raycastTarget = false;

        GameObject fbObj = new GameObject("FallbackBadge", typeof(RectTransform), typeof(Image));
        fbObj.transform.SetParent(panelRect, false);
        LumiWorldUITheme.PlaceTopLeft(fbObj.GetComponent<RectTransform>(), 22f, 16f, 58f, 58f);
        emblemFallbackBg = fbObj.GetComponent<Image>();
        emblemFallbackBg.sprite = LumiWorldUITheme.GetCapsuleSprite(58);
        emblemFallbackBg.type = Image.Type.Sliced;
        emblemFallbackBg.color = LumiWorldUITheme.Inset;
        emblemFallbackBg.raycastTarget = false;

        GameObject fbIcObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        fbIcObj.transform.SetParent(fbObj.transform, false);
        RectTransform fbIcRt = fbIcObj.GetComponent<RectTransform>();
        fbIcRt.anchorMin = fbIcRt.anchorMax = fbIcRt.pivot = new Vector2(0.5f, 0.5f);
        fbIcRt.sizeDelta = new Vector2(28f, 28f);
        emblemFallbackIcon = fbIcObj.GetComponent<Image>();
        emblemFallbackIcon.preserveAspect = true;
        emblemFallbackIcon.raycastTarget = false;

        titleText = LumiWorldUITheme.CreateLabel(panelRect, "Title", "Granary Post", 24f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineLeft);
        titleText.enableAutoSizing = true;
        titleText.fontSizeMin = 17f;
        titleText.fontSizeMax = 24.5f;
        titleText.overflowMode = TextOverflowModes.Overflow;
        LumiWorldUITheme.PlaceTopLeft(titleText.rectTransform, 96f, 14f, 292f, 36f);

        GameObject lvObj = new GameObject("LevelPill", typeof(RectTransform), typeof(Image));
        lvObj.transform.SetParent(panelRect, false);
        LumiWorldUITheme.PlaceTopLeft(lvObj.GetComponent<RectTransform>(), 96f, 52f, 70f, 24f);
        levelPillBg = lvObj.GetComponent<Image>();
        levelPillBg.sprite = LumiWorldUITheme.GetCapsuleSprite(24);
        levelPillBg.type = Image.Type.Sliced;
        levelPillBg.color = LumiWorldUITheme.Inset;
        levelPillBg.raycastTarget = false;
        levelPillText = LumiWorldUITheme.CreateLabel(lvObj.transform, "Text", "Lv. 1/5", 12.5f, LumiWorldUITheme.Text, true, TextAlignmentOptions.Center);
        LumiWorldUITheme.Stretch(levelPillText.rectTransform);

        GameObject fpObj = new GameObject("FootprintRow", typeof(RectTransform));
        fpObj.transform.SetParent(panelRect, false);
        footprintGroup = fpObj.GetComponent<RectTransform>();
        LumiWorldUITheme.PlaceTopLeft(footprintGroup, 174f, 52f, 180f, 24f);

        GameObject fpIcObj = new GameObject("Glyph", typeof(RectTransform), typeof(Image));
        fpIcObj.transform.SetParent(footprintGroup, false);
        LumiWorldUITheme.PlaceTopLeft(fpIcObj.GetComponent<RectTransform>(), 0f, 2.5f, 19f, 19f);
        footprintGlyphImg = fpIcObj.GetComponent<Image>();
        footprintGlyphImg.preserveAspect = true;
        footprintGlyphImg.color = LumiWorldUITheme.Muted;
        footprintGlyphImg.raycastTarget = false;

        subtitleText = LumiWorldUITheme.CreateLabel(footprintGroup, "Count", "5 tiles", 14f, LumiWorldUITheme.Muted, true, TextAlignmentOptions.MidlineLeft);
        subtitleText.overflowMode = TextOverflowModes.Overflow;
        LumiWorldUITheme.PlaceTopLeft(subtitleText.rectTransform, 24f, 0f, 146f, 24f);

        LumiWorldUITheme.CreateCloseButton(panelRect, 16f, 16f, Close, 32f);

        // 2. Concise Effect Card (borderless SurfaceSprite + elevation matching P-05 ResidentsContainer)
        GameObject effObj = new GameObject("EffectCard", typeof(RectTransform), typeof(Image));
        effObj.transform.SetParent(panelRect, false);
        effectCardBg = effObj.GetComponent<Image>();
        effectCardBg.sprite = LumiWorldUITheme.SurfaceSprite;
        effectCardBg.type = Image.Type.Sliced;
        effectCardBg.color = LumiWorldUITheme.Surface;
        effectCardBg.raycastTarget = false;
        LumiWorldUITheme.AddSoftElevation(effObj, 2.5f, 0.14f);
        LumiWorldUITheme.PlaceTopLeft(effectCardBg.rectTransform, 20f, 92f, PanelWidth - 40f, 70f);

        GameObject effWellObj = new GameObject("IconWell", typeof(RectTransform), typeof(Image));
        effWellObj.transform.SetParent(effectCardBg.transform, false);
        effectWellBg = effWellObj.GetComponent<Image>();
        effectWellBg.sprite = LumiWorldUITheme.SurfaceSprite;
        effectWellBg.type = Image.Type.Sliced;
        effectWellBg.color = LumiWorldUITheme.Slot;
        effectWellBg.raycastTarget = false;
        LumiWorldUITheme.PlaceTopLeft(effectWellBg.rectTransform, 12f, 13f, 44f, 44f);

        GameObject effIcObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        effIcObj.transform.SetParent(effectWellBg.transform, false);
        RectTransform effIcRt = effIcObj.GetComponent<RectTransform>();
        effIcRt.anchorMin = effIcRt.anchorMax = effIcRt.pivot = new Vector2(0.5f, 0.5f);
        effIcRt.sizeDelta = new Vector2(22f, 22f);
        effectIcon = effIcObj.GetComponent<Image>();
        effectIcon.preserveAspect = true;
        effectIcon.raycastTarget = false;

        effectTitleText = LumiWorldUITheme.CreateLabel(effectCardBg.transform, "EffectTitle", "", 15f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineLeft);
        effectTitleText.enableAutoSizing = true;
        effectTitleText.fontSizeMin = 12.5f;
        effectTitleText.fontSizeMax = 15.5f;
        LumiWorldUITheme.PlaceTopLeft(effectTitleText.rectTransform, 68f, 13f, PanelWidth - 124f, 22f);

        effectText = LumiWorldUITheme.CreateLabel(effectCardBg.transform, "EffectDesc", "", 12.5f, LumiWorldUITheme.Muted, true, TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(effectText.rectTransform, 68f, 37f, PanelWidth - 124f, 20f);

        // 3A. Granary Post Auto-Feed Slots Section (spacious P-05 Production slot rhythm)
        slotsSectionObj = new GameObject("AutoFeedSlotsSection", typeof(RectTransform));
        slotsSectionObj.transform.SetParent(panelRect, false);
        LumiWorldUITheme.PlaceTopLeft(slotsSectionObj.GetComponent<RectTransform>(), 20f, 178f, PanelWidth - 40f, 242f);

        slotsHeaderText = LumiWorldUITheme.CreateLabel(slotsSectionObj.transform, "SlotsHeader", "Auto-Feed (0/3)", 16f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineLeft);
        slotsHeaderText.overflowMode = TextOverflowModes.Overflow;
        LumiWorldUITheme.PlaceTopLeft(slotsHeaderText.rectTransform, 0f, 0f, 250f, 26f);

        slotsHintText = LumiWorldUITheme.CreateLabel(slotsSectionObj.transform, "SlotsHint", "Max Lv. 5", 12.5f, LumiWorldUITheme.Muted, false, TextAlignmentOptions.MidlineRight);
        LumiWorldUITheme.PlaceTopLeft(slotsHintText.rectTransform, 250f, 2f, PanelWidth - 290f, 22f);

        for (int i = 0; i < 3; i++)
        {
            slotRows[i] = BuildSlotRow(slotsSectionObj.transform, i, 34f + i * 72f);
        }

        mainFeedbackText = LumiWorldUITheme.CreateLabel(panelRect, "FeedbackText", "", 12f, LumiWorldUITheme.Success, true, TextAlignmentOptions.Center);
        LumiWorldUITheme.PlaceTopLeft(mainFeedbackText.rectTransform, 20f, GranaryPanelHeight - 84f, PanelWidth - 40f, 18f);

        // 3B. Metrics Section (Streams & Non-AutoFeed Buildings)
        metricsSectionObj = new GameObject("MetricsSection", typeof(RectTransform));
        metricsSectionObj.transform.SetParent(panelRect, false);
        LumiWorldUITheme.PlaceTopLeft(metricsSectionObj.GetComponent<RectTransform>(), 20f, 178f, PanelWidth - 40f, 88f);

        float cardW = (PanelWidth - 40f - 12f) * 0.5f;
        BuildMetricBox(metricsSectionObj.transform, 0f, 0f, cardW, 88f, out metric1Label, out metric1Value, out metric1Sub);
        BuildMetricBox(metricsSectionObj.transform, cardW + 12f, 0f, cardW, 88f, out metric2Label, out metric2Value, out metric2Sub);
        metricsSectionObj.SetActive(false);

        // 3C. Stream Bonuses List
        rulesContainer = new GameObject("RulesSection", typeof(RectTransform));
        rulesContainer.transform.SetParent(panelRect, false);
        LumiWorldUITheme.PlaceTopLeft(rulesContainer.GetComponent<RectTransform>(), 20f, 282f, PanelWidth - 40f, 116f);

        rulesHeaderText = LumiWorldUITheme.CreateLabel(rulesContainer.transform, "RulesHeader", "Bonuses", 16f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(rulesHeaderText.rectTransform, 0f, 0f, PanelWidth - 40f, 24f);

        GameObject rcObj = new GameObject("RulesCard", typeof(RectTransform), typeof(Image));
        rcObj.transform.SetParent(rulesContainer.transform, false);
        rulesCardBg = rcObj.GetComponent<Image>();
        rulesCardBg.sprite = LumiWorldUITheme.SurfaceSprite;
        rulesCardBg.type = Image.Type.Sliced;
        rulesCardBg.color = LumiWorldUITheme.Surface;
        rulesCardBg.raycastTarget = false;
        LumiWorldUITheme.AddSoftElevation(rcObj, 2.5f, 0.14f);
        LumiWorldUITheme.PlaceTopLeft(rulesCardBg.rectTransform, 0f, 28f, PanelWidth - 40f, 86f);

        for (int i = 0; i < 3; i++)
        {
            GameObject rowObj = new GameObject("RuleRow_" + i, typeof(RectTransform));
            rowObj.transform.SetParent(rulesCardBg.transform, false);
            LumiWorldUITheme.PlaceTopLeft(rowObj.GetComponent<RectTransform>(), 16f, 8f + i * 24f, PanelWidth - 72f, 22f);
            ruleRows[i] = rowObj;

            var leftTmp = LumiWorldUITheme.CreateLabel(rowObj.transform, "Left", "", 13f, LumiWorldUITheme.Muted, false, TextAlignmentOptions.MidlineLeft);
            LumiWorldUITheme.PlaceTopLeft(leftTmp.rectTransform, 0f, 0f, 156f, 22f);
            ruleLeftTexts[i] = leftTmp;

            var rightTmp = LumiWorldUITheme.CreateLabel(rowObj.transform, "Right", "", 13f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineRight);
            rightTmp.overflowMode = TextOverflowModes.Overflow;
            LumiWorldUITheme.PlaceTopLeft(rightTmp.rectTransform, 158f, 0f, PanelWidth - 230f, 22f);
            ruleRightTexts[i] = rightTmp;
        }
        rulesContainer.SetActive(false);

        // 4. Bottom Primary CTA (capsule pill + elevation matching P-05 CollectAllBtn)
        GameObject actObj = new GameObject("ActionBtn", typeof(RectTransform), typeof(Image), typeof(Button));
        actObj.transform.SetParent(panelRect, false);
        RectTransform actRt = actObj.GetComponent<RectTransform>();
        LumiWorldUITheme.PlaceTopLeft(actRt, 20f, GranaryPanelHeight - 64f, PanelWidth - 40f, 46f);

        actionButtonBg = actObj.GetComponent<Image>();
        actionButtonBg.sprite = LumiWorldUITheme.GetCapsuleSprite(46);
        actionButtonBg.type = Image.Type.Sliced;
        actionButtonBg.color = LumiWorldUITheme.Primary;
        LumiWorldUITheme.AddSoftElevation(actObj, 3f, 0.20f);

        actionButton = actObj.GetComponent<Button>();
        actionButton.targetGraphic = actionButtonBg;
        actionButton.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock actColors = actionButton.colors;
        actColors.disabledColor = Color.white;
        actionButton.colors = actColors;
        actionButton.onClick.AddListener(OnActionButtonClicked);
        actObj.AddComponent<DialogButtonJuice>();

        GameObject actContent = new GameObject("Content", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        actContent.transform.SetParent(actRt, false);
        LumiWorldUITheme.Stretch(actContent.GetComponent<RectTransform>(), 12f);
        var hlg = actContent.GetComponent<HorizontalLayoutGroup>();
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.spacing = 8f;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        GameObject actIcObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        actIcObj.transform.SetParent(actContent.transform, false);
        actIcObj.GetComponent<RectTransform>().sizeDelta = new Vector2(17f, 17f);
        Image actIcImg = actIcObj.GetComponent<Image>();
        actIcImg.sprite = LumiWorldUITheme.Glyph("G-06");
        actIcImg.preserveAspect = true;
        actIcImg.color = Color.white;
        actIcImg.raycastTarget = false;

        actionButtonLabel = LumiWorldUITheme.CreateLabel(actContent.transform, "Label", "Feed Nearby Now", 15f, Color.white, true, TextAlignmentOptions.Center);
        actionButtonLabel.overflowMode = TextOverflowModes.Overflow;
        var csf = actionButtonLabel.gameObject.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        actionButton.gameObject.SetActive(false);

        // --- CENTERED ASSIGN FOOD POPUP (mirrors Habitat P-07 Assign Resource) ---
        BuildSlotPickerDrawer();

        rootModal.SetActive(false);
    }

    private void BuildSlotPickerDrawer()
    {
        slotPickerOverlay = new GameObject("GranaryAssignFoodOverlay", typeof(RectTransform), typeof(Image), typeof(Button));
        slotPickerOverlay.transform.SetParent(rootModal.transform, false);
        LumiWorldUITheme.Stretch(slotPickerOverlay.GetComponent<RectTransform>());
        Image dimImg = slotPickerOverlay.GetComponent<Image>();
        dimImg.color = LumiWorldUITheme.Backdrop;
        dimImg.raycastTarget = true;
        slotPickerOverlay.AddComponent<ResourceUIInputBlocker>();
        Button dimBtn = slotPickerOverlay.GetComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.onClick.AddListener(() => CloseSlotPicker(true));

        GameObject spObj = new GameObject("GranarySlotAssignDialog", typeof(RectTransform), typeof(Image));
        spObj.transform.SetParent(slotPickerOverlay.transform, false);
        slotPickerRect = spObj.GetComponent<RectTransform>();
        slotPickerRect.anchorMin = slotPickerRect.anchorMax = slotPickerRect.pivot = new Vector2(0.5f, 0.5f);
        slotPickerRect.anchoredPosition = Vector2.zero;
        slotPickerRect.sizeDelta = new Vector2(AssignPopupWidth, AssignPopupHeight);

        Image spBg = spObj.GetComponent<Image>();
        spBg.sprite = LumiWorldUITheme.GetBorderedSurfaceSprite("AssignPopupFrame", LumiWorldUITheme.Window, LumiWorldUITheme.Edge, 22, 1.5f);
        spBg.type = Image.Type.Sliced;
        spBg.color = Color.white;
        spBg.raycastTarget = true;
        spObj.AddComponent<ResourceUIInputBlocker>();
        LumiWorldUITheme.AddSoftElevation(spObj, 6f, 0.24f);

        // Header: Title + Sub + [Clear slot] + [x]
        pickerHeaderTitle = LumiWorldUITheme.CreateLabel(slotPickerRect, "Title", "Assign food · Slot 1", 24f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(pickerHeaderTitle.rectTransform, 30f, 16f, 440f, 34f);

        pickerHeaderSub = LumiWorldUITheme.CreateLabel(slotPickerRect, "Subtitle", "Granary Post · Lv. 5/5", 13f, LumiWorldUITheme.Muted, false, TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(pickerHeaderSub.rectTransform, 30f, 46f, 440f, 20f);

        pickerClearBtn = LumiWorldUITheme.CreatePillButton(
            slotPickerRect, "ClearSlotBtn", "Clear slot", null, primary: false, fontSize: 13f,
            onClick: OnClearCurrentSlotClicked, out Image clrBg, out _, out TextMeshProUGUI clrLbl, radius: 14);
        clrBg.color = new Color(0.95f, 0.87f, 0.86f, 1f);
        if (clrLbl != null) clrLbl.color = LumiWorldUITheme.Error;
        pickerClearBtn.gameObject.AddComponent<DialogButtonJuice>();
        LumiWorldUITheme.PlaceTopRight(pickerClearBtn.GetComponent<RectTransform>(), 78f, 18f, 110f, 36f);

        LumiWorldUITheme.CreateCloseButton(slotPickerRect, 24f, 16f, () => CloseSlotPicker(true), 40f);

        GameObject divObj = new GameObject("HeaderDivider", typeof(RectTransform), typeof(Image));
        divObj.transform.SetParent(slotPickerRect, false);
        LumiWorldUITheme.PlaceTopLeft(divObj.GetComponent<RectTransform>(), 28f, 70f, AssignPopupWidth - 56f, 2f);
        divObj.GetComponent<Image>().color = LumiWorldUITheme.Inset;

        // Left Column: Scrollable Food List (476 x 468, matches P-07)
        GameObject scrollObj = new GameObject("Choices", typeof(RectTransform), typeof(ScrollRect));
        scrollObj.transform.SetParent(slotPickerRect, false);
        LumiWorldUITheme.PlaceTopLeft(scrollObj.GetComponent<RectTransform>(), 28f, 84f, 476f, 468f);

        var scroll = scrollObj.GetComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 28f;

        GameObject vpObj = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        vpObj.transform.SetParent(scrollObj.transform, false);
        LumiWorldUITheme.Stretch(vpObj.GetComponent<RectTransform>());
        Image vpImg = vpObj.GetComponent<Image>();
        vpImg.color = Color.clear;
        vpImg.raycastTarget = true;

        GameObject contentObj = new GameObject("Content", typeof(RectTransform));
        contentObj.transform.SetParent(vpObj.transform, false);
        pickerFoodContent = contentObj.GetComponent<RectTransform>();
        pickerFoodContent.anchorMin = new Vector2(0f, 1f);
        pickerFoodContent.anchorMax = new Vector2(1f, 1f);
        pickerFoodContent.pivot = new Vector2(0f, 1f);
        pickerFoodContent.anchoredPosition = Vector2.zero;
        pickerFoodContent.sizeDelta = new Vector2(468f, 468f);

        scroll.viewport = vpObj.GetComponent<RectTransform>();
        scroll.content = pickerFoodContent;

        pickerEmptyFoodText = LumiWorldUITheme.CreateLabel(scrollObj.transform, "Empty", "No creature food in Inventory.", 15f, LumiWorldUITheme.Muted, true, TextAlignmentOptions.Center, wrap: true);
        LumiWorldUITheme.Stretch(pickerEmptyFoodText.rectTransform, 24f);
        pickerEmptyFoodText.gameObject.SetActive(false);

        recipeTooltipController = new MissingFoodRecipePrompt.HoverTooltipController(slotPickerRect);

        // Right Column: Detail Card (372 x 468, matches P-07)
        const float detailW = 372f;
        const float detailH = 468f;
        Image detailCard = LumiWorldUITheme.CreateRoundedSurface(
            slotPickerRect, "DetailCard", LumiWorldUITheme.Surface, LumiWorldUITheme.Edge, 18, 1.2f, 4f, 0.16f, raycastTarget: true);
        LumiWorldUITheme.PlaceTopLeft(detailCard.rectTransform, 520f, 84f, detailW, detailH);
        detailCard.gameObject.AddComponent<ResourceUIInputBlocker>();

        Image artBox = LumiWorldUITheme.CreateRoundedSurface(
            detailCard.transform, "ArtworkBox", LumiWorldUITheme.Window, LumiWorldUITheme.Edge, 14, 1f, 0f, 0f);
        LumiWorldUITheme.PlaceTopLeft(artBox.rectTransform, 24f, 20f, detailW - 48f, 148f);

        GameObject dIcObj = new GameObject("FoodIcon", typeof(RectTransform), typeof(Image));
        dIcObj.transform.SetParent(artBox.transform, false);
        RectTransform dIcRt = dIcObj.GetComponent<RectTransform>();
        dIcRt.anchorMin = dIcRt.anchorMax = dIcRt.pivot = new Vector2(0.5f, 0.5f);
        dIcRt.sizeDelta = new Vector2(104f, 104f);
        pickerDetailIcon = dIcObj.GetComponent<Image>();
        pickerDetailIcon.preserveAspect = true;
        pickerDetailIcon.raycastTarget = false;

        pickerDetailName = LumiWorldUITheme.CreateLabel(detailCard.transform, "Name", "Raspberries", 22f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(pickerDetailName.rectTransform, 24f, 178f, detailW - 48f, 30f);

        pickerDetailStatus = LumiWorldUITheme.CreateLabel(detailCard.transform, "Status", "", 14f, LumiWorldUITheme.Success, true, TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(pickerDetailStatus.rectTransform, 24f, 210f, detailW - 48f, 22f);

        // Allocation Budget Card (clean icon steppers + unbreakable circular slider)
        Image capCardImg = LumiWorldUITheme.CreateRoundedSurface(
            detailCard.transform, "CapCard", LumiWorldUITheme.Window, LumiWorldUITheme.Edge, 14, 1f, 0f, 0f);
        pickerCapCard = capCardImg.gameObject;
        float capW = detailW - 48f;
        LumiWorldUITheme.PlaceTopLeft(capCardImg.rectTransform, 24f, 244f, capW, 134f);

        TextMeshProUGUI capTitle = LumiWorldUITheme.CreateLabel(capCardImg.transform, "Title", "Allocation budget", 14f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(capTitle.rectTransform, 14f, 12f, 160f, 22f);

        pickerCapStockText = LumiWorldUITheme.CreateLabel(capCardImg.transform, "Stock", "Max: 0", 13f, LumiWorldUITheme.Muted, false, TextAlignmentOptions.MidlineRight);
        LumiWorldUITheme.PlaceTopRight(pickerCapStockText.rectTransform, 14f, 12f, 130f, 22f);

        pickerDecBtn = LumiWorldUITheme.CreateIconSquareButton(capCardImg.transform, "Dec", "Minus", 42f, 38f, () => ChangePickerBudget(-1), surfaceBg: true);
        LumiWorldUITheme.PlaceTopLeft(pickerDecBtn.GetComponent<RectTransform>(), 14f, 44f, 42f, 38f);

        Image valBg = LumiWorldUITheme.CreateRoundedSurface(capCardImg.transform, "Val", LumiWorldUITheme.Surface, LumiWorldUITheme.Edge, 10, 1.4f, 0f, 0f, raycastTarget: true);
        LumiWorldUITheme.PlaceTopLeft(valBg.rectTransform, 64f, 44f, 102f, 38f);
        GameObject valArea = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
        valArea.transform.SetParent(valBg.transform, false);
        LumiWorldUITheme.Stretch(valArea.GetComponent<RectTransform>(), 4f);
        TextMeshProUGUI valTmp = LumiWorldUITheme.CreateLabel(valArea.transform, "Text", "20", 16.5f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.Center);
        LumiWorldUITheme.Stretch(valTmp.rectTransform);
        pickerCapInput = valBg.gameObject.AddComponent<TMP_InputField>();
        pickerCapInput.textViewport = valArea.GetComponent<RectTransform>();
        pickerCapInput.textComponent = valTmp;
        pickerCapInput.contentType = TMP_InputField.ContentType.IntegerNumber;
        pickerCapInput.characterLimit = 5;
        LumiWorldUITheme.StyleInputField(pickerCapInput, valBg, radius: 10, normalFill: LumiWorldUITheme.Surface, focusBorder: LumiWorldUITheme.Primary, textSize: 16.5f);
        pickerCapInput.onValueChanged.AddListener(OnPickerInputChanged);
        pickerCapInput.onEndEdit.AddListener(OnPickerInputEnded);

        pickerIncBtn = LumiWorldUITheme.CreateIconSquareButton(capCardImg.transform, "Inc", "Plus", 42f, 38f, () => ChangePickerBudget(1), surfaceBg: true);
        LumiWorldUITheme.PlaceTopLeft(pickerIncBtn.GetComponent<RectTransform>(), 174f, 44f, 42f, 38f);

        pickerMaxBtn = LumiWorldUITheme.CreatePillButton(
            capCardImg.transform, "MaxBtn", "Max", null, primary: false, fontSize: 13.5f, onClick: SetPickerBudgetToMax, out _, out _, out _, radius: 10);
        LumiWorldUITheme.PlaceTopRight(pickerMaxBtn.GetComponent<RectTransform>(), 14f, 44f, 80f, 38f);

        pickerCapSlider = LumiWorldUITheme.CreateCleanSlider(capCardImg.transform, "Slider", trackHeight: 8f, knobDiameter: 22f);
        LumiWorldUITheme.PlaceTopLeft(pickerCapSlider.GetComponent<RectTransform>(), 14f, 94f, capW - 28f, 28f);
        pickerCapSlider.onValueChanged.AddListener(OnPickerSliderChanged);

        pickerFeedbackText = LumiWorldUITheme.CreateLabel(detailCard.transform, "Feedback", "", 12f, LumiWorldUITheme.Warning, true, TextAlignmentOptions.Center);
        LumiWorldUITheme.PlaceTopLeft(pickerFeedbackText.rectTransform, 24f, 384f, capW, 18f);

        pickerAssignBtn = LumiWorldUITheme.CreatePillButton(
            detailCard.transform,
            "AssignSlotBtn",
            "Assign",
            null,
            primary: true,
            fontSize: 15f,
            onClick: OnConfirmAssignSlotClicked,
            out _,
            out _,
            out _,
            radius: 14);
        pickerAssignBtn.gameObject.AddComponent<DialogButtonJuice>();
        LumiWorldUITheme.PlaceTopLeft(pickerAssignBtn.GetComponent<RectTransform>(), 24f, detailH - 60f, capW, 44f);

        slotPickerOverlay.SetActive(false);
    }

    private SlotRowView BuildSlotRow(Transform parent, int index, float yTop)
    {
        float w = PanelWidth - 40f;
        const float h = 62f;
        int capturedSlot = index;

        GameObject rowObj = new GameObject($"AutoFeedSlot_{index}", typeof(RectTransform), typeof(Image), typeof(Button));
        rowObj.transform.SetParent(parent, false);
        RectTransform rt = rowObj.GetComponent<RectTransform>();
        LumiWorldUITheme.PlaceTopLeft(rt, 0f, yTop, w, h);

        Image bg = rowObj.GetComponent<Image>();
        bg.sprite = LumiWorldUITheme.SurfaceSprite;
        bg.type = Image.Type.Sliced;
        bg.color = LumiWorldUITheme.Surface;
        LumiWorldUITheme.AddSoftElevation(rowObj, 2.5f, 0.14f);
        Shadow rowShadow = rowObj.GetComponent<Shadow>();

        Button btn = rowObj.GetComponent<Button>();
        btn.targetGraphic = bg;
        LumiWorldUITheme.ApplyButtonDisabledNeutral(btn);
        btn.onClick.AddListener(() => OpenSlotPicker(capturedSlot));

        // 1. Icon Box (42x42, SurfaceSprite in Slot color — roomy P-05 Production slot)
        GameObject iconBox = new GameObject("IconBox", typeof(RectTransform), typeof(Image));
        iconBox.transform.SetParent(rt, false);
        LumiWorldUITheme.PlaceTopLeft(iconBox.GetComponent<RectTransform>(), 10f, 10f, 42f, 42f);
        Image iconWell = iconBox.GetComponent<Image>();
        iconWell.sprite = LumiWorldUITheme.SurfaceSprite;
        iconWell.type = Image.Type.Sliced;
        iconWell.color = LumiWorldUITheme.Slot;
        iconWell.raycastTarget = false;

        GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        icObj.transform.SetParent(iconWell.transform, false);
        RectTransform icRt = icObj.GetComponent<RectTransform>();
        icRt.anchorMin = icRt.anchorMax = icRt.pivot = new Vector2(0.5f, 0.5f);
        icRt.sizeDelta = new Vector2(20f, 20f);
        Image ic = icObj.GetComponent<Image>();
        ic.preserveAspect = true;
        ic.raycastTarget = false;

        // 2. Title & Status lines (strictly bounded before Assign/Change button at right edge)
        TextMeshProUGUI title = LumiWorldUITheme.CreateLabel(rt, "Title", "", 14.5f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(title.rectTransform, 62f, 9f, 200f, 22f);

        TextMeshProUGUI sub = LumiWorldUITheme.CreateLabel(rt, "Sub", "", 12f, LumiWorldUITheme.Muted, true, TextAlignmentOptions.MidlineLeft);
        sub.overflowMode = TextOverflowModes.Ellipsis;
        LumiWorldUITheme.PlaceTopLeft(sub.rectTransform, 62f, 33f, 200f, 20f);

        // 3. Action capsule button on the right ("Assign" / "Change")
        GameObject btnObj = new GameObject("SlotActionBtn", typeof(RectTransform), typeof(Image), typeof(Button));
        btnObj.transform.SetParent(rt, false);
        RectTransform bRect = btnObj.GetComponent<RectTransform>();
        bRect.anchorMin = bRect.anchorMax = bRect.pivot = new Vector2(1f, 0.5f);
        bRect.anchoredPosition = new Vector2(-12f, 0f);
        bRect.sizeDelta = new Vector2(84f, 32f);

        Image actionBg = btnObj.GetComponent<Image>();
        actionBg.sprite = LumiWorldUITheme.GetCapsuleSprite(32);
        actionBg.type = Image.Type.Sliced;
        actionBg.color = LumiWorldUITheme.Primary;

        TextMeshProUGUI actionLbl = LumiWorldUITheme.CreateLabel(bRect, "Label", "Assign", 12.5f, Color.white, true, TextAlignmentOptions.Center);
        LumiWorldUITheme.Stretch(actionLbl.rectTransform);

        Button actionBtn = btnObj.GetComponent<Button>();
        actionBtn.targetGraphic = actionBg;
        actionBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        actionBtn.onClick.AddListener(() => OpenSlotPicker(capturedSlot));

        GameObject selObj = new GameObject("SelectedBorder", typeof(RectTransform), typeof(Image));
        selObj.transform.SetParent(rt, false);
        LumiWorldUITheme.Stretch(selObj.GetComponent<RectTransform>());
        Image selImg = selObj.GetComponent<Image>();
        selImg.sprite = LumiWorldUITheme.GetBorderedSurfaceSprite("SelOutline_R20_S2.5", Color.clear, LumiWorldUITheme.Primary, 20, 2.5f);
        selImg.type = Image.Type.Sliced;
        selImg.color = Color.white;
        selImg.raycastTarget = false;
        selObj.SetActive(false);

        return new SlotRowView
        {
            root = rt,
            bg = bg,
            shadow = rowShadow,
            selectedBorder = selImg,
            iconWell = iconWell,
            icon = ic,
            title = title,
            sub = sub,
            actionBtnObj = btnObj,
            actionBtnBg = actionBg,
            actionBtnLabel = actionLbl,
            actionBtn = actionBtn,
            button = btn
        };
    }

    private static void BuildMetricBox(
        Transform parent,
        float x,
        float y,
        float w,
        float h,
        out TextMeshProUGUI labelTmp,
        out TextMeshProUGUI valueTmp,
        out TextMeshProUGUI subTmp)
    {
        GameObject boxObj = new GameObject("MetricBox", typeof(RectTransform), typeof(Image));
        boxObj.transform.SetParent(parent, false);
        Image box = boxObj.GetComponent<Image>();
        box.sprite = LumiWorldUITheme.SurfaceSprite;
        box.type = Image.Type.Sliced;
        box.color = LumiWorldUITheme.Surface;
        box.raycastTarget = false;
        LumiWorldUITheme.AddSoftElevation(boxObj, 2.5f, 0.14f);
        LumiWorldUITheme.PlaceTopLeft(box.rectTransform, x, y, w, h);

        labelTmp = LumiWorldUITheme.CreateLabel(box.transform, "Label", "", 13f, LumiWorldUITheme.Muted, false, TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(labelTmp.rectTransform, 16f, 10f, w - 32f, 20f);

        valueTmp = LumiWorldUITheme.CreateLabel(box.transform, "Value", "", 21f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineLeft);
        valueTmp.overflowMode = TextOverflowModes.Overflow;
        LumiWorldUITheme.PlaceTopLeft(valueTmp.rectTransform, 16f, 32f, w - 32f, 26f);

        subTmp = LumiWorldUITheme.CreateLabel(box.transform, "Sub", "", 12f, LumiWorldUITheme.Muted, false, TextAlignmentOptions.MidlineLeft);
        subTmp.overflowMode = TextOverflowModes.Overflow;
        LumiWorldUITheme.PlaceTopLeft(subTmp.rectTransform, 16f, 60f, w - 32f, 18f);
    }

    private void SyncStageScale()
    {
        if (stageRect != null)
        {
            float relScale = LumiWorldUITheme.ComputeFitScale(this, out Vector2 stageSize);
            stageRect.anchorMin = Vector2.zero;
            stageRect.anchorMax = Vector2.zero;
            stageRect.pivot = Vector2.zero;
            stageRect.anchoredPosition = Vector2.zero;
            stageRect.sizeDelta = stageSize;
            stageRect.localScale = Vector3.one * relScale;
        }

        SyncSlotPickerScale();
    }

    private void SyncSlotPickerScale()
    {
        if (slotPickerRect == null) return;
        float modalScale = LumiWorldUITheme.ComputeResponsiveModalScale(this, AssignPopupWidth, AssignPopupHeight, marginX: 44f, marginY: 88f);
        if (sidePopRoutine == null)
        {
            slotPickerRect.localScale = Vector3.one * modalScale;
        }
    }
}
