using System.Collections.Generic;
using LumiWorld.Acs;
using LumiWorld.Acs.Islands;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Raise / Lower Land, dùng kiểu kéo thả như các thẻ khác:
/// kéo thẻ thả vào 1 ô để bắt đầu, sau đó bấm thêm ô khác để chọn nhiều ô (bấm lại để bỏ chọn).
/// Mỗi ô được áp dụng tiêu hao 1 stack của thẻ (và phí Coins của thẻ); chọn tối đa bằng số stack đang có.
/// Apply (Enter) để xác nhận, Cancel (Esc) để huỷ — huỷ thì không mất thẻ hay Coins.
/// </summary>
public class TerraformToolController : MonoBehaviour
{
    private static TerraformToolController instance;
    private static bool quitting;

    public static bool IsActiveToolMode => instance != null && instance.isActive;

    /// <summary>Đang kéo thẻ Raise / Lower và con trỏ nằm trên một ô dùng được (CardDrag thu nhỏ thẻ như các thẻ khác).</summary>
    public static bool IsDragHoveringValidTile =>
        instance != null && instance.isActive && instance.cardDragging && instance.hoverShell != null && instance.hoverValid;

    public static TerraformToolController Instance
    {
        get
        {
            if (quitting) return null;
            if (instance == null)
            {
                instance = FindAnyObjectByType<TerraformToolController>();
                if (instance == null && !quitting)
                {
                    var go = new GameObject("TerraformToolController");
                    instance = go.AddComponent<TerraformToolController>();
                }
            }
            return instance;
        }
    }

    private static readonly Color RaiseSelectedColor = new Color(0.48f, 0.84f, 0.62f, 0.22f);
    private static readonly Color LowerSelectedColor = new Color(0.46f, 0.78f, 0.92f, 0.22f);
    private static readonly Color HoverInvalidColor  = new Color(0.88f, 0.46f, 0.42f, 0.25f);
    private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorProp = Shader.PropertyToID("_Color");

    private bool isActive;
    private CardUI activeCardUI;
    private CardData activeCardData;
    private int activeDirection = 1;
    private bool canRaise = true;
    private bool canLower = true;

    private readonly HashSet<HexCoordinates> selectedHexes = new HashSet<HexCoordinates>();
    private readonly Dictionary<HexCoordinates, GameObject> selectedShells = new Dictionary<HexCoordinates, GameObject>();

    private HexCoordinates? hoverHex;
    private GameObject hoverShell;
    private bool hoverValid;
    private int hoverEmptyElev = -1;

    private bool pointerDownOnMap;
    // Đang kéo lá thẻ từ tay; activeBeforeDrag = chế độ đã mở sẵn với chính thẻ này trước khi kéo.
    private bool cardDragging;
    private bool activeBeforeDrag;
    private Vector2 pointerDownPos;
    private string statusHint = string.Empty;
    private float statusHintUntil;

    private HexWorldGenerator worldGenerator;
    private HexPointerRaycaster raycaster;
    private Camera mainCamera;
    private Material highlightMaterial;
    private MaterialPropertyBlock propBlock;
    private readonly List<Renderer> shellRenderers = new List<Renderer>();

    // Floating Warm-Stone HUD Bar (vector-mesh capsules — zero stretched-sprite scratching)
    private Canvas hudCanvas;
    private RectTransform hudBarRect;
    private Button raiseBtn;
    private RoundedCapsuleGraphic raiseBtnBg;
    private TextMeshProUGUI raiseBtnLabel;
    private Button lowerBtn;
    private RoundedCapsuleGraphic lowerBtnBg;
    private TextMeshProUGUI lowerBtnLabel;
    private TextMeshProUGUI infoText;
    private Button applyBtn;
    private RoundedCapsuleGraphic applyBtnBg;
    private TextMeshProUGUI applyBtnLabel;
    private Button cancelBtn;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        propBlock = new MaterialPropertyBlock();
    }

    private void OnApplicationQuit() => quitting = true;

    private void OnDestroy()
    {
        ClearAllVisuals();
        if (hudCanvas != null) Destroy(hudCanvas.gameObject);
        if (instance == this) instance = null;
    }

    private void OnDisable()
    {
        if (!quitting && isActive) Deactivate();
    }

    public void HandleCardClick(CardUI cardUI, PointerEventData eventData)
    {
        if (WorldLaunch.IsVisit || cardUI == null || cardUI.CardData == null || !cardUI.CardData.IsTerraformTool())
        {
            return;
        }

        // Thẻ dùng kiểu kéo thả: bấm khi chưa dùng chỉ nhắc cách dùng.
        if (!isActive || activeCardUI != cardUI)
        {
            HexPlacementPreviewHUD.ShowFeedbackToast("Drag this card onto a tile to raise or lower it.");
            return;
        }

        // Đang dùng: bấm mũi tên trái / phải trên thẻ để đổi Raise / Lower.
        int clickZone = cardUI.GetTerraformClickZone(eventData);
        if (clickZone != 0 && clickZone != activeDirection) TrySetDirection(clickZone);
    }

    /// <summary>CardDrag gọi khi bắt đầu kéo thẻ Raise / Lower. Trả về false nếu không dùng được lúc này.</summary>
    public bool BeginCardDrag(CardUI cardUI)
    {
        if (WorldLaunch.IsVisit || cardUI == null || cardUI.CardData == null || !cardUI.CardData.IsTerraformTool()) return false;
        var islands = IslandRuntimeManager.Instance;
        if (islands != null && islands.Catalog.Find(islands.ActiveIslandId)?.allowsTerraform != true)
        {
            HexPlacementPreviewHUD.ShowFeedbackToast("Raise / Lower Land only works on islands that support terraforming.");
            return false;
        }

        activeBeforeDrag = isActive && activeCardUI == cardUI;
        if (!activeBeforeDrag) Activate(cardUI);
        cardDragging = isActive;
        return cardDragging;
    }

    /// <summary>
    /// CardDrag gọi khi thả thẻ. Thả trúng ô hợp lệ thì chọn ô đó (thẻ quay về tay, chưa tiêu hao gì);
    /// thả ra ngoài mà chưa chọn ô nào thì huỷ như thả hụt các thẻ khác.
    /// </summary>
    public void EndCardDrag(CardUI cardUI, Vector2 screenPosition)
    {
        bool wasDragging = cardDragging;
        cardDragging = false;
        if (!wasDragging || !isActive || activeCardUI != cardUI) return;

        bool selected = !IsPointerOverHudOrUI(screenPosition) && HandleTileClick(screenPosition, fromDrop: true);
        if (!selected && selectedHexes.Count == 0 && !activeBeforeDrag)
        {
            string reason = !string.IsNullOrEmpty(statusHint) ? statusHint : string.Empty;
            Deactivate();
            if (!string.IsNullOrEmpty(reason)) HexPlacementPreviewHUD.ShowFeedbackToast(reason);
        }
        activeBeforeDrag = false;
    }

    /// <summary>Số stack của thẻ đang dùng (mỗi ô tiêu hao 1).</summary>
    private int AvailableStacks()
    {
        if (activeCardData == null) return 0;
        if (CardDeskController.Instance != null)
            return CardDeskController.Instance.GetHeldCount(CardDeskController.GetCardKey(activeCardData));
        return activeCardUI != null ? activeCardUI.Count : 0;
    }

    public void Activate(CardUI cardUI)
    {
        if (isActive) Deactivate();
        if (cardUI == null || cardUI.CardData == null) return;

        if (HexSinglePlacementController.Instance != null && HexSinglePlacementController.Instance.IsPreviewing)
        {
            HexSinglePlacementController.Instance.CancelPreview();
        }
        if (HexPlacementController.Instance != null && HexPlacementController.Instance.IsInPlacementMode)
        {
            HexPlacementController.Instance.CancelPlacement();
        }

        EnsureSceneRefs();
        SyncHudPositionAboveCardTray();
        EnsureHudBuilt();

        isActive = true;
        activeCardUI = cardUI;
        activeCardData = cardUI.CardData;
        activeDirection = cardUI.CardData.elevationChange < 0 ? -1 : 1;
        selectedHexes.Clear();
        statusHint = string.Empty;
        pointerDownOnMap = false;

        RefreshDirectionConstraints();
        RefreshHud();
        if (hudBarRect != null) hudBarRect.gameObject.SetActive(true);
    }

    public void Deactivate()
    {
        isActive = false;
        pointerDownOnMap = false;
        cardDragging = false;
        statusHint = string.Empty;
        if (activeCardUI != null)
        {
            activeCardUI.SetTerraformVisualState(false, 1, true, true);
        }
        activeCardUI = null;
        activeCardData = null;
        selectedHexes.Clear();
        ClearAllVisuals();
        if (hudBarRect != null) hudBarRect.gameObject.SetActive(false);
    }

    public bool TrySetDirection(int dir)
    {
        int nextDir = dir >= 0 ? 1 : -1;
        if (nextDir > 0 && !canRaise)
        {
            SetHint("At High elevation — Raise is unavailable.");
            return false;
        }
        if (nextDir < 0 && !canLower)
        {
            SetHint("At Low elevation — Lower is unavailable.");
            return false;
        }

        activeDirection = nextDir;
        RebuildSelectedShellColors();
        if (activeCardUI != null)
        {
            activeCardUI.SetTerraformVisualState(true, activeDirection, canRaise, canLower);
        }
        RefreshHud();
        return true;
    }

    private void Update()
    {
        if (!isActive) return;

        if (WorldLaunch.IsVisit || activeCardUI == null || activeCardData == null ||
            !activeCardUI.gameObject.activeInHierarchy || EconomyHUD.IsWindowOpen ||
            (HexPlacementController.Instance != null && HexPlacementController.Instance.IsInPlacementMode) ||
            (IslandRuntimeManager.Instance != null && IslandRuntimeManager.Instance.Catalog.Find(IslandRuntimeManager.Instance.ActiveIslandId)?.allowsTerraform != true))
        {
            Deactivate();
            return;
        }

        EnsureSceneRefs();
        SyncHudPositionAboveCardTray();

        var kb = Keyboard.current;
        var mouse = Mouse.current;

        if (kb != null)
        {
            if (kb.escapeKey.wasPressedThisFrame)
            {
                Deactivate();
                return;
            }
            if (kb.tabKey.wasPressedThisFrame)
            {
                TrySetDirection(-activeDirection);
            }
            if ((kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) && selectedHexes.Count > 0)
            {
                ApplySelection();
                return;
            }
        }

        if (mouse == null) return;
        Vector2 mousePos = mouse.position.ReadValue();
        bool overHudOrUI = IsPointerOverHudOrUI(mousePos);

        if (mouse.leftButton.wasPressedThisFrame)
        {
            pointerDownOnMap = !overHudOrUI;
            pointerDownPos = mousePos;
        }

        UpdateHoverPreview(mousePos, overHudOrUI);

        if (mouse.leftButton.wasReleasedThisFrame)
        {
            bool altHeld = kb != null && (kb.leftAltKey.isPressed || kb.rightAltKey.isPressed);
            if (!cardDragging && pointerDownOnMap && !overHudOrUI && !altHeld && Vector2.Distance(mousePos, pointerDownPos) <= 6f)
            {
                HandleTileClick(mousePos, fromDrop: false);
            }
            pointerDownOnMap = false;
        }

        AnimateShells();
    }

    /// <summary>Chọn / bỏ chọn ô dưới con trỏ. Thả thẻ (fromDrop) chỉ chọn thêm, không bỏ chọn. Trả về true nếu ô đang được chọn.</summary>
    private bool HandleTileClick(Vector2 mousePos, bool fromDrop)
    {
        EnsureSceneRefs();
        if (raycaster == null || mainCamera == null || worldGenerator == null || worldGenerator.MapTiles == null)
        {
            return false;
        }

        if (!raycaster.TryRaycastHex(mousePos, mainCamera, out HexCoordinates hex, out _) ||
            !worldGenerator.MapTiles.TryGetValue(hex, out GameObject tileObj) || tileObj == null)
        {
            return false;
        }

        if (selectedHexes.Contains(hex))
        {
            if (fromDrop) return true;
            selectedHexes.Remove(hex);
            if (selectedShells.TryGetValue(hex, out GameObject shell))
            {
                if (shell != null) Destroy(shell);
                selectedShells.Remove(hex);
            }
            statusHint = string.Empty;
            RefreshDirectionConstraints();
            RefreshHud();
            return false;
        }

        if (!IslandPlacementRules.IsEmptyWetTerraformableTile(activeCardData, hex, tileObj, out int elev, out string reason))
        {
            SetHint(reason);
            return false;
        }

        int stacks = AvailableStacks();
        if (selectedHexes.Count >= stacks)
        {
            SetHint(stacks <= 0 ? "No cards left." : $"Only {stacks} card{(stacks > 1 ? "s" : "")} left — 1 card per tile.");
            return false;
        }

        if (selectedHexes.Count == 0)
        {
            if (elev >= 2)
            {
                activeDirection = -1;
                SetHint("High tile selected — switched to Lower.");
            }
            else if (elev <= 0)
            {
                activeDirection = 1;
                SetHint("Low tile selected — switched to Raise.");
            }
            else
            {
                statusHint = string.Empty;
            }
        }
        else if (!IslandPlacementRules.CanTerraformTile(activeCardData, hex, tileObj, activeDirection, out string stepReason))
        {
            SetHint(stepReason);
            return false;
        }

        selectedHexes.Add(hex);
        Color color = activeDirection > 0 ? RaiseSelectedColor : LowerSelectedColor;
        selectedShells[hex] = CreateTileShell(tileObj, color, "TerraformSelected_" + hex.Q + "_" + hex.R);
        ClearHoverVisual();

        RefreshDirectionConstraints();
        RefreshHud();
        return true;
    }

    private void UpdateHoverPreview(Vector2 mousePos, bool overHudOrUI)
    {
        if (overHudOrUI || raycaster == null || mainCamera == null || worldGenerator == null || worldGenerator.MapTiles == null)
        {
            ClearHoverVisual();
            if (hoverEmptyElev != -1)
            {
                hoverEmptyElev = -1;
                RefreshDirectionConstraints();
                RefreshHud();
            }
            return;
        }

        if (!raycaster.TryRaycastHex(mousePos, mainCamera, out HexCoordinates hex, out _) ||
            !worldGenerator.MapTiles.TryGetValue(hex, out GameObject tileObj) || tileObj == null)
        {
            ClearHoverVisual();
            if (hoverEmptyElev != -1)
            {
                hoverEmptyElev = -1;
                RefreshDirectionConstraints();
                RefreshHud();
            }
            return;
        }

        bool isEmptyWet = IslandPlacementRules.IsEmptyWetTerraformableTile(activeCardData, hex, tileObj, out int emptyElev, out _);
        int nextEmptyElev = isEmptyWet ? emptyElev : -1;
        bool validForDir = isEmptyWet && (selectedHexes.Count == 0 || (emptyElev + activeDirection >= 0 && emptyElev + activeDirection <= 2));
        // Hết stack thì ô mới hiện đỏ (ô đã chọn vẫn bấm được để bỏ chọn)
        if (validForDir && !selectedHexes.Contains(hex) && selectedHexes.Count >= AvailableStacks()) validForDir = false;

        bool changedHex = !hoverHex.HasValue || hoverHex.Value != hex || hoverShell == null || hoverValid != validForDir;
        if (changedHex)
        {
            ClearHoverVisual();
            if (!selectedHexes.Contains(hex))
            {
                Color c = HoverColor(validForDir, nextEmptyElev);
                hoverShell = CreateTileShell(tileObj, c, "TerraformHover_" + hex.Q + "_" + hex.R);
            }
            hoverHex = hex;
            hoverValid = validForDir;
        }

        if (hoverEmptyElev != nextEmptyElev)
        {
            hoverEmptyElev = nextEmptyElev;
            RefreshDirectionConstraints();
            RefreshHud();
        }
    }

    private void RefreshDirectionConstraints()
    {
        if (selectedHexes.Count > 0 && worldGenerator != null && worldGenerator.MapTiles != null)
        {
            bool allCanRaise = true;
            bool allCanLower = true;
            foreach (var hex in selectedHexes)
            {
                if (!worldGenerator.MapTiles.TryGetValue(hex, out GameObject tile) || tile == null) continue;
                var info = tile.GetComponent<HexTileInfo>();
                if (info == null) continue;
                if (info.ElevationLevel >= 2) allCanRaise = false;
                if (info.ElevationLevel <= 0) allCanLower = false;
            }
            canRaise = allCanRaise;
            canLower = allCanLower;
        }
        else if (hoverEmptyElev >= 0)
        {
            canRaise = hoverEmptyElev < 2;
            canLower = hoverEmptyElev > 0;
        }
        else
        {
            canRaise = true;
            canLower = true;
        }

        if (activeCardUI != null)
        {
            activeCardUI.SetTerraformVisualState(true, activeDirection, canRaise, canLower);
        }
    }

    private void ApplySelection()
    {
        if (selectedHexes.Count == 0 || activeCardData == null || worldGenerator == null) return;

        int feePerTile = Mathf.Max(0, activeCardData.placementFee);
        int totalFee = selectedHexes.Count * feePerTile;
        if (totalFee > 0 && (CurrencyWallet.Instance == null || !CurrencyWallet.Instance.CanAfford(totalFee)))
        {
            GameDialogUI.ShowNotice($"Not enough Coins! Need {totalFee} Coins to terraform {selectedHexes.Count} tile(s).", title: "NOTICE");
            return;
        }

        var snapshot = new List<HexCoordinates>(selectedHexes);
        int applied = 0;
        for (int i = 0; i < snapshot.Count; i++)
        {
            if (IslandPlacementRules.TryTerraform(activeCardData, snapshot[i], worldGenerator, activeDirection))
            {
                applied++;
            }
        }

        if (applied > 0)
        {
            GameAudioManager.Instance?.PlayPlace();
            GameAudioManager.Instance?.PlayCard();
        }

        // Mỗi ô đã đổi tiêu hao 1 stack, như đặt các thẻ khác.
        GameObject slot = activeCardUI != null ? activeCardUI.gameObject : null;
        for (int i = 0; i < applied && slot != null && CardDeskController.Instance != null; i++)
        {
            CardDeskController.Instance.RemoveCard(slot);
        }

        string message = applied > 0
            ? $"Terraformed {applied} tile{(applied > 1 ? "s" : "")} (-{applied} card{(applied > 1 ? "s" : "")}, -{applied * feePerTile} Coins)."
            : "No tiles changed.";
        Deactivate();
        HexPlacementPreviewHUD.ShowFeedbackToast(message);
    }

    private Color HoverColor(bool valid, int elevation)
    {
        if (!valid) return HoverInvalidColor;
        // The first click at an elevation limit selects the only possible direction.
        bool raise = selectedHexes.Count == 0 && (elevation == 0 || elevation == 2)
            ? elevation == 0 : activeDirection > 0;
        Color color = raise ? RaiseSelectedColor : LowerSelectedColor;
        color.a = 0.15f;
        return color;
    }

    private void RebuildSelectedShellColors()
    {
        Color c = activeDirection > 0 ? RaiseSelectedColor : LowerSelectedColor;
        foreach (var kv in selectedShells)
        {
            if (kv.Value != null) TintShell(kv.Value, c);
        }
        if (hoverShell != null && hoverHex.HasValue && worldGenerator != null && worldGenerator.MapTiles.TryGetValue(hoverHex.Value, out var t))
        {
            bool valid = IslandPlacementRules.CanTerraformTile(activeCardData, hoverHex.Value, t, activeDirection, out _);
            TintShell(hoverShell, HoverColor(valid, hoverEmptyElev));
            hoverValid = valid;
        }
    }

    private void AnimateShells()
    {
        float wave = Mathf.Sin(Time.unscaledTime * 2.6f);
        Color selColor = activeDirection > 0 ? RaiseSelectedColor : LowerSelectedColor;
        selColor.a = 0.22f + 0.04f * wave;
        foreach (var kv in selectedShells)
        {
            if (kv.Value != null) TintShell(kv.Value, selColor);
        }
        if (hoverShell != null)
        {
            Color hc = HoverColor(hoverValid, hoverEmptyElev);
            hc.a += 0.03f * wave;
            TintShell(hoverShell, hc);
        }
    }

    private GameObject CreateTileShell(GameObject tileObj, Color color, string shellName)
    {
        var shell = new GameObject(shellName);
        // Keep the hover marker alive even on a headless server (IsDragHoveringValidTile).
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return shell;
        EnsureHighlightMaterial();
        if (highlightMaterial == null) return shell;
        shell.transform.position = tileObj.transform.position + Vector3.up * 0.009f;
        shell.transform.rotation = tileObj.transform.rotation;
        shell.transform.localScale = Vector3.Scale(tileObj.transform.lossyScale, new Vector3(1.005f, 1f, 1.005f));

        HexHighlightShellUtility.PopulateMeshHierarchy(tileObj.transform, shell.transform, highlightMaterial, skipPlacedProps: true);

        var rim = shell.AddComponent<LineRenderer>();
        rim.sharedMaterial = highlightMaterial;
        rim.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rim.receiveShadows = false;
        rim.useWorldSpace = true;
        rim.loop = true;
        rim.widthMultiplier = 0.027f;
        rim.numCornerVertices = 3;
        rim.positionCount = 6;
        var center = tileObj.transform.position;
        center.y = HexBiomeClusterConnector.GetTileHeightLevels(tileObj).topY + 0.03f;
        for (int i = 0; i < 6; i++)
        {
            float angle = i * Mathf.PI / 3f;
            Vector3 corner = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            rim.SetPosition(i, center + corner * (HexMetrics.OuterRadius * 0.977f));
        }
        TintShell(shell, color);
        return shell;
    }

    private void TintShell(GameObject shell, Color c)
    {
        if (shell == null) return;
        if (propBlock == null) propBlock = new MaterialPropertyBlock();
        shell.GetComponentsInChildren(true, shellRenderers);
        foreach (var r in shellRenderers)
        {
            Color tint = c;
            if (r is LineRenderer)
            {
                tint = Color.Lerp(c, Color.white, 0.24f);
                tint.a = Mathf.Lerp(0.62f, 0.78f, Mathf.InverseLerp(0.12f, 0.28f, c.a));
            }
            r.GetPropertyBlock(propBlock);
            propBlock.SetColor(BaseColorProp, tint);
            propBlock.SetColor(LegacyColorProp, tint);
            r.SetPropertyBlock(propBlock);
        }
        shellRenderers.Clear();
    }

    private void EnsureHighlightMaterial()
    {
        if (highlightMaterial != null) return;
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) return;
        highlightMaterial = new Material(shader);
        highlightMaterial.SetFloat("_Surface", 1f);
        highlightMaterial.SetFloat("_Blend", 0f);
        highlightMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        highlightMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        highlightMaterial.SetInt("_ZWrite", 0);
        highlightMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        highlightMaterial.renderQueue = 3000;
    }

    private void ClearHoverVisual()
    {
        if (hoverShell != null) Destroy(hoverShell);
        hoverShell = null;
        hoverHex = null;
    }

    private void ClearAllVisuals()
    {
        ClearHoverVisual();
        foreach (var kv in selectedShells)
        {
            if (kv.Value != null) Destroy(kv.Value);
        }
        selectedShells.Clear();
        if (highlightMaterial != null) Destroy(highlightMaterial);
        highlightMaterial = null;
    }

    private bool IsPointerOverHudOrUI(Vector2 mousePos)
    {
        if (hudBarRect != null && hudBarRect.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint(hudBarRect, mousePos, null))
        {
            return true;
        }
        if (raycaster != null && raycaster.IsOverHandArea(mousePos))
        {
            return true;
        }
        return EconomyHUD.IsPointerOverInteractiveUI(mousePos);
    }

    private void EnsureSceneRefs()
    {
        if (worldGenerator == null) worldGenerator = FindAnyObjectByType<HexWorldGenerator>();
        if (mainCamera == null) mainCamera = Camera.main;
        if (raycaster == null) raycaster = FindAnyObjectByType<HexPointerRaycaster>() ?? gameObject.AddComponent<HexPointerRaycaster>();
    }

    private void SetHint(string message)
    {
        statusHint = message;
        statusHintUntil = Time.unscaledTime + 2.6f;
        RefreshHud();
    }

    private void EnsureHudBuilt()
    {
        if (hudBarRect != null) return;

        var cGo = new GameObject("P04_TerraformHUDCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        hudCanvas = cGo.GetComponent<Canvas>();
        hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        hudCanvas.sortingOrder = 995;

        var scaler = cGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject barObj = new GameObject("P04_TerraformModeBar", typeof(RectTransform), typeof(RoundedCapsuleGraphic));
        barObj.transform.SetParent(cGo.transform, false);
        hudBarRect = (RectTransform)barObj.transform;
        hudBarRect.anchorMin = new Vector2(0.5f, 0f);
        hudBarRect.anchorMax = new Vector2(0.5f, 0f);
        hudBarRect.pivot = new Vector2(0.5f, 0f);
        hudBarRect.anchoredPosition = new Vector2(0f, 326f);
        hudBarRect.sizeDelta = new Vector2(684f, 54f);

        RoundedCapsuleGraphic barGraphic = barObj.GetComponent<RoundedCapsuleGraphic>();
        barGraphic.ConfigurePill(
            fill: LumiWorldUITheme.Surface,
            border: LumiWorldUITheme.Edge,
            radius: 27f,
            fullCapsule: true,
            borderWidth: 1.5f,
            shadowAlpha: 0.18f,
            shadowDepth: 4f,
            shadowBlur: 7f);
        barGraphic.raycastTarget = true;

        raiseBtn = CreateVectorPillButton(hudBarRect, "RaiseBtn", "▲ Raise", 104f, 36f, () => TrySetDirection(1), out raiseBtnBg, out raiseBtnLabel);
        LumiWorldUITheme.PlaceTopLeft(raiseBtn.GetComponent<RectTransform>(), 12f, 9f, 104f, 36f);

        lowerBtn = CreateVectorPillButton(hudBarRect, "LowerBtn", "▼ Lower", 104f, 36f, () => TrySetDirection(-1), out lowerBtnBg, out lowerBtnLabel);
        LumiWorldUITheme.PlaceTopLeft(lowerBtn.GetComponent<RectTransform>(), 122f, 9f, 104f, 36f);

        infoText = LumiWorldUITheme.CreateLabel(hudBarRect, "InfoText", "Click tiles · 0 selected", 13.5f, LumiWorldUITheme.Text, false, TextAlignmentOptions.Center);
        LumiWorldUITheme.PlaceTopLeft(infoText.rectTransform, 232f, 7f, 240f, 40f);

        applyBtn = CreateVectorPillButton(hudBarRect, "ApplyBtn", "Apply", 106f, 36f, ApplySelection, out applyBtnBg, out applyBtnLabel);
        LumiWorldUITheme.PlaceTopLeft(applyBtn.GetComponent<RectTransform>(), 478f, 9f, 106f, 36f);

        cancelBtn = CreateVectorPillButton(hudBarRect, "CancelBtn", "Cancel", 82f, 36f, Deactivate, out var cancelBg, out var cancelLbl);
        LumiWorldUITheme.PlaceTopLeft(cancelBtn.GetComponent<RectTransform>(), 590f, 9f, 82f, 36f);
        cancelBg.ConfigurePill(LumiWorldUITheme.Inset, new Color(0.84f, 0.81f, 0.77f, 1f), 18f, true, 1.1f, 0f);
        cancelLbl.color = LumiWorldUITheme.Text;

        Canvas.ForceUpdateCanvases();
        SyncHudPositionAboveCardTray();
        hudBarRect.gameObject.SetActive(false);
    }

    private static Button CreateVectorPillButton(
        Transform parent,
        string name,
        string text,
        float w,
        float h,
        UnityEngine.Events.UnityAction onClick,
        out RoundedCapsuleGraphic pill,
        out TextMeshProUGUI label)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(RoundedCapsuleGraphic), typeof(Button));
        obj.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)obj.transform;
        rt.sizeDelta = new Vector2(w, h);

        pill = obj.GetComponent<RoundedCapsuleGraphic>();
        pill.ConfigurePill(LumiWorldUITheme.Inset, new Color(0.84f, 0.81f, 0.77f, 1f), h * 0.5f, true, 1.1f, 0f);
        pill.raycastTarget = true;

        Button btn = obj.GetComponent<Button>();
        btn.targetGraphic = pill;
        LumiWorldUITheme.ApplyButtonDisabledNeutral(btn);
        btn.onClick.AddListener(onClick);

        label = LumiWorldUITheme.CreateLabel(rt, "Label", text, 14f, LumiWorldUITheme.Text, true, TextAlignmentOptions.Center);
        LumiWorldUITheme.Stretch(label.rectTransform, 6f);
        return btn;
    }

    private void SyncHudPositionAboveCardTray()
    {
        if (hudBarRect == null || hudCanvas == null) return;

        float scaleFactor = hudCanvas.scaleFactor > 0.01f ? hudCanvas.scaleFactor : 1f;
        float trayTopCanvasY;

        if (CardDeskController.Instance != null)
        {
            float trayTopScreenPx = CardDeskController.Instance.GetTrayTopScreenPixels();
            trayTopCanvasY = trayTopScreenPx / scaleFactor;
        }
        else
        {
            Vector2 pixels = ((RectTransform)hudCanvas.transform).rect.size * scaleFactor;
            float fit = ResourceInventoryUILayout.FitScale(pixels.x, pixels.y);
            trayTopCanvasY = (203f * fit) / scaleFactor;
        }

        // Sit cleanly 22 ref-px above the live Card Tray top (chevron dome / collapsed pill) so Nature/Creature/Building/Special tabs are never covered
        float targetY = Mathf.Max(72f, trayTopCanvasY + 22f);
        Vector2 pos = hudBarRect.anchoredPosition;
        if (Mathf.Abs(pos.y - targetY) > 0.5f)
        {
            hudBarRect.anchoredPosition = new Vector2(0f, targetY);
        }
    }

    private void RefreshHud()
    {
        if (hudBarRect == null || activeCardData == null) return;
        SyncHudPositionAboveCardTray();

        Color raiseActiveColor = new Color(0.32f, 0.56f, 0.24f, 1f);
        Color lowerActiveColor = new Color(0.18f, 0.49f, 0.78f, 1f);
        Color idleColor = LumiWorldUITheme.Inset;
        Color dimBg = new Color(0.86f, 0.84f, 0.80f, 0.60f);
        Color subtleEdge = new Color(0.82f, 0.79f, 0.75f, 1f);

        raiseBtn.interactable = canRaise;
        Color raiseFill = !canRaise ? dimBg : (activeDirection > 0 ? raiseActiveColor : idleColor);
        raiseBtnBg.FillColor = raiseFill;
        raiseBtnBg.BorderColor = activeDirection > 0 && canRaise ? new Color(0.24f, 0.44f, 0.18f, 1f) : subtleEdge;
        raiseBtnLabel.color = !canRaise ? LumiWorldUITheme.Muted : (activeDirection > 0 ? Color.white : LumiWorldUITheme.Text);

        lowerBtn.interactable = canLower;
        Color lowerFill = !canLower ? dimBg : (activeDirection < 0 ? lowerActiveColor : idleColor);
        lowerBtnBg.FillColor = lowerFill;
        lowerBtnBg.BorderColor = activeDirection < 0 && canLower ? new Color(0.13f, 0.37f, 0.62f, 1f) : subtleEdge;
        lowerBtnLabel.color = !canLower ? LumiWorldUITheme.Muted : (activeDirection < 0 ? Color.white : LumiWorldUITheme.Text);

        int feePerTile = Mathf.Max(0, activeCardData.placementFee);
        int count = selectedHexes.Count;
        int total = count * feePerTile;
        bool affordable = total <= 0 || (CurrencyWallet.Instance != null && CurrencyWallet.Instance.CanAfford(total));

        if (!string.IsNullOrEmpty(statusHint) && Time.unscaledTime <= statusHintUntil)
        {
            infoText.text = statusHint;
            infoText.color = LumiWorldUITheme.Warning;
        }
        else if (count == 0)
        {
            infoText.text = $"Drop on a tile · {AvailableStacks()} cards · {feePerTile} Coins/tile";
            infoText.color = LumiWorldUITheme.Muted;
        }
        else
        {
            infoText.text = $"{count}/{AvailableStacks()} tiles · {count} card{(count > 1 ? "s" : "")} · {total} Coins";
            infoText.color = affordable ? LumiWorldUITheme.Text : LumiWorldUITheme.Error;
        }

        bool canApply = count > 0 && affordable;
        applyBtn.interactable = canApply;
        applyBtnBg.FillColor = canApply ? LumiWorldUITheme.Primary : new Color(0.62f, 0.59f, 0.55f, 1f);
        applyBtnBg.BorderColor = canApply ? new Color(0.20f, 0.19f, 0.17f, 1f) : new Color(0.55f, 0.52f, 0.48f, 1f);
        applyBtnLabel.color = Color.white;
        applyBtnLabel.text = count > 0 ? $"Apply ({total})" : "Apply";
    }
}
