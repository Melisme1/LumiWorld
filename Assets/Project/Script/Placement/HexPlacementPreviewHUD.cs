using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using LumiWorld.Acs;

/// <summary>
/// P-04 Placement Tooltip & Feedback HUD:
/// - Displays a clean white floating pill (LumiWorldUITheme.Slot #FCFBF8) above the hovered hex tile
///   showing ONLY Card Name + Coin Cost (no Rain icon, no multi-line dark tech box).
/// - Nature/Rain highlights a single hex (via HexGhostVisual); Creature highlights the valid biome cluster (via HexCreatureTileGuide).
/// </summary>
public class HexPlacementPreviewHUD : MonoBehaviour
{
    private static HexPlacementPreviewHUD instance;
    public static HexPlacementPreviewHUD Instance => instance;

    private Canvas hudCanvas;
    private RectTransform tooltipPill;
    private Image tooltipBgImage;
    private RectTransform headerRowRect;
    private TextMeshProUGUI cardNameText;
    private RectTransform costGroup;
    private Image coinIconImg;
    private TextMeshProUGUI costValueText;
    private GameObject timerBadgeObj;
    private TextMeshProUGUI timerBadgeText;

    private GameObject reqDividerObj;
    private GameObject reqRowObj;
    private RectTransform reqRowRect;
    private struct ResourceChipView
    {
        public GameObject root;
        public RectTransform rect;
        public Image bg;
        public Image icon;
        public TextMeshProUGUI nameLabel;
        public TextMeshProUGUI qtyLabel;
    }
    private readonly ResourceChipView[] reqChips = new ResourceChipView[4];

    private GameObject inlineErrorObj;
    private TextMeshProUGUI inlineErrorText;

    private RectTransform toastPanel;
    private TextMeshProUGUI toastText;
    private Coroutine toastCoroutine;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        BuildHUD();
    }

    private void BuildHUD()
    {
        hudCanvas = gameObject.GetComponentInParent<Canvas>();
        if (hudCanvas == null)
        {
            hudCanvas = gameObject.AddComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudCanvas.sortingOrder = 999;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            gameObject.AddComponent<GraphicRaycaster>();
        }
        else
        {
            hudCanvas = hudCanvas.rootCanvas;
        }

        // =====================================================================
        // 1. P-04 FLOATING TOOLTIP CARD (Header + Visual Building Requirements + Inline Status)
        // =====================================================================
        GameObject pillObj = new GameObject("P04_PlacementTooltipPill", typeof(RectTransform), typeof(Image));
        pillObj.transform.SetParent(transform, false);
        tooltipPill = pillObj.GetComponent<RectTransform>();
        tooltipPill.anchorMin = new Vector2(0.5f, 0.5f);
        tooltipPill.anchorMax = new Vector2(0.5f, 0.5f);
        tooltipPill.pivot = new Vector2(0.5f, 0f);
        tooltipPill.sizeDelta = new Vector2(176f, 42f);

        tooltipBgImage = pillObj.GetComponent<Image>();
        tooltipBgImage.sprite = LumiWorldUITheme.SurfaceSprite ?? LumiWorldUITheme.PillSprite;
        tooltipBgImage.type = Image.Type.Sliced;
        tooltipBgImage.color = LumiWorldUITheme.Slot; // Clean warm white #FCFBF8
        tooltipBgImage.raycastTarget = false;
        LumiWorldUITheme.AddSoftElevation(pillObj, 4f, 0.22f);

        // Header Row (top 40px)
        GameObject headerObj = new GameObject("HeaderRow", typeof(RectTransform));
        headerObj.transform.SetParent(tooltipPill, false);
        headerRowRect = headerObj.GetComponent<RectTransform>();
        headerRowRect.anchorMin = new Vector2(0f, 1f);
        headerRowRect.anchorMax = new Vector2(1f, 1f);
        headerRowRect.pivot = new Vector2(0.5f, 1f);
        headerRowRect.anchoredPosition = Vector2.zero;
        headerRowRect.sizeDelta = new Vector2(0f, 40f);

        // Card Name (left)
        GameObject nameObj = new GameObject("CardName", typeof(RectTransform), typeof(TextMeshProUGUI));
        nameObj.transform.SetParent(headerRowRect, false);
        RectTransform nameRect = nameObj.GetComponent<RectTransform>();
        nameRect.anchorMin = new Vector2(0f, 0f);
        nameRect.anchorMax = new Vector2(1f, 1f);
        nameRect.offsetMin = new Vector2(16f, 0f);
        nameRect.offsetMax = new Vector2(-68f, 0f);

        cardNameText = nameObj.GetComponent<TextMeshProUGUI>();
        cardNameText.font = LumiWorldUITheme.Body;
        cardNameText.alignment = TextAlignmentOptions.MidlineLeft;
        cardNameText.fontSize = 16f;
        cardNameText.fontStyle = FontStyles.Bold;
        cardNameText.color = LumiWorldUITheme.Text;
        cardNameText.textWrappingMode = TextWrappingModes.NoWrap;
        cardNameText.raycastTarget = false;

        // Build Time Pill Badge (optional, Building cards)
        GameObject timerObj = new GameObject("TimerBadge", typeof(RectTransform), typeof(Image));
        timerObj.transform.SetParent(headerRowRect, false);
        timerBadgeObj = timerObj;
        RectTransform timerRt = timerObj.GetComponent<RectTransform>();
        timerRt.anchorMin = new Vector2(1f, 0.5f);
        timerRt.anchorMax = new Vector2(1f, 0.5f);
        timerRt.pivot = new Vector2(1f, 0.5f);
        timerRt.anchoredPosition = new Vector2(-14f, 0f);
        timerRt.sizeDelta = new Vector2(88f, 24f);
        Image timerBg = timerObj.GetComponent<Image>();
        timerBg.sprite = LumiWorldUITheme.GetCapsuleSprite(24);
        timerBg.type = Image.Type.Sliced;
        timerBg.color = LumiWorldUITheme.Inset;
        timerBg.raycastTarget = false;
        timerBadgeText = EconomyHUD.CreateText("Label", timerRt, 12f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
        EconomyHUD.Stretch(timerBadgeText.rectTransform);
        timerBadgeText.fontStyle = FontStyles.Bold;
        timerBadgeText.raycastTarget = false;
        timerBadgeObj.SetActive(false);

        // Cost Group (right: Coin Icon + Cost Number)
        GameObject costObj = new GameObject("CostGroup", typeof(RectTransform));
        costObj.transform.SetParent(headerRowRect, false);
        costGroup = costObj.GetComponent<RectTransform>();
        costGroup.anchorMin = new Vector2(1f, 0.5f);
        costGroup.anchorMax = new Vector2(1f, 0.5f);
        costGroup.pivot = new Vector2(1f, 0.5f);
        costGroup.anchoredPosition = new Vector2(-14f, 0f);
        costGroup.sizeDelta = new Vector2(54f, 28f);

        GameObject coinObj = new GameObject("CoinIcon", typeof(RectTransform), typeof(Image));
        coinObj.transform.SetParent(costGroup, false);
        RectTransform coinRect = coinObj.GetComponent<RectTransform>();
        coinRect.anchorMin = new Vector2(0f, 0.5f);
        coinRect.anchorMax = new Vector2(0f, 0.5f);
        coinRect.pivot = new Vector2(0f, 0.5f);
        coinRect.anchoredPosition = new Vector2(0f, 0f);
        coinRect.sizeDelta = new Vector2(18f, 18f);

        coinIconImg = coinObj.GetComponent<Image>();
        coinIconImg.sprite = EconomyHUD.CoinSprite;
        coinIconImg.preserveAspect = true;
        coinIconImg.raycastTarget = false;

        GameObject valObj = new GameObject("CostValue", typeof(RectTransform), typeof(TextMeshProUGUI));
        valObj.transform.SetParent(costGroup, false);
        RectTransform valRect = valObj.GetComponent<RectTransform>();
        valRect.anchorMin = new Vector2(0f, 0f);
        valRect.anchorMax = new Vector2(1f, 1f);
        valRect.offsetMin = new Vector2(22f, 0f);
        valRect.offsetMax = Vector2.zero;

        costValueText = valObj.GetComponent<TextMeshProUGUI>();
        costValueText.font = LumiWorldUITheme.Body;
        costValueText.alignment = TextAlignmentOptions.MidlineLeft;
        costValueText.fontSize = 15.5f;
        costValueText.fontStyle = FontStyles.Bold;
        costValueText.color = LumiWorldUITheme.Text;
        costValueText.raycastTarget = false;

        // Subtle divider + vertical Resource Requirement stack (for clear, spacious readability)
        reqDividerObj = new GameObject("ReqDivider", typeof(RectTransform), typeof(Image));
        reqDividerObj.transform.SetParent(tooltipPill, false);
        RectTransform divRt = reqDividerObj.GetComponent<RectTransform>();
        divRt.anchorMin = new Vector2(0f, 1f);
        divRt.anchorMax = new Vector2(1f, 1f);
        divRt.pivot = new Vector2(0.5f, 1f);
        divRt.anchoredPosition = new Vector2(0f, -43f);
        divRt.sizeDelta = new Vector2(-28f, 1.5f);
        Image divImg = reqDividerObj.GetComponent<Image>();
        divImg.color = LumiWorldUITheme.Edge;
        divImg.raycastTarget = false;
        reqDividerObj.SetActive(false);

        reqRowObj = new GameObject("ResourceReqColumn", typeof(RectTransform));
        reqRowObj.transform.SetParent(tooltipPill, false);
        reqRowRect = reqRowObj.GetComponent<RectTransform>();
        reqRowRect.anchorMin = new Vector2(0f, 1f);
        reqRowRect.anchorMax = new Vector2(1f, 1f);
        reqRowRect.pivot = new Vector2(0.5f, 1f);
        reqRowRect.anchoredPosition = new Vector2(0f, -52f);
        reqRowRect.sizeDelta = new Vector2(0f, 120f);

        for (int i = 0; i < reqChips.Length; i++)
        {
            GameObject cObj = new GameObject("ReqRow_" + i, typeof(RectTransform), typeof(Image));
            cObj.transform.SetParent(reqRowRect, false);
            RectTransform cRt = cObj.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.offsetMin = new Vector2(14f, 0f);
            cRt.offsetMax = new Vector2(-14f, 0f);
            cRt.sizeDelta = new Vector2(-28f, 34f);

            Image cBg = cObj.GetComponent<Image>();
            cBg.sprite = LumiWorldUITheme.SurfaceSprite ?? LumiWorldUITheme.GetCapsuleSprite(14);
            cBg.type = Image.Type.Sliced;
            cBg.color = LumiWorldUITheme.Inset;
            cBg.raycastTarget = false;

            GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icObj.transform.SetParent(cRt, false);
            RectTransform icRt = icObj.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0f, 0.5f);
            icRt.anchorMax = new Vector2(0f, 0.5f);
            icRt.pivot = new Vector2(0f, 0.5f);
            icRt.anchoredPosition = new Vector2(10f, 0f);
            icRt.sizeDelta = new Vector2(22f, 22f);
            Image icImg = icObj.GetComponent<Image>();
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            TextMeshProUGUI nLbl = EconomyHUD.CreateText("Name", cRt, 14f, LumiWorldUITheme.Text, TextAlignmentOptions.MidlineLeft);
            nLbl.rectTransform.anchorMin = Vector2.zero;
            nLbl.rectTransform.anchorMax = Vector2.one;
            nLbl.rectTransform.offsetMin = new Vector2(40f, 0f);
            nLbl.rectTransform.offsetMax = new Vector2(-86f, 0f);
            nLbl.fontStyle = FontStyles.Bold;
            nLbl.textWrappingMode = TextWrappingModes.NoWrap;
            nLbl.overflowMode = TextOverflowModes.Ellipsis;
            nLbl.raycastTarget = false;

            TextMeshProUGUI qLbl = EconomyHUD.CreateText("Qty", cRt, 14f, LumiWorldUITheme.Success, TextAlignmentOptions.MidlineRight);
            qLbl.rectTransform.anchorMin = new Vector2(1f, 0f);
            qLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            qLbl.rectTransform.pivot = new Vector2(1f, 0.5f);
            qLbl.rectTransform.anchoredPosition = new Vector2(-12f, 0f);
            qLbl.rectTransform.sizeDelta = new Vector2(78f, 0f);
            qLbl.fontStyle = FontStyles.Bold;
            qLbl.textWrappingMode = TextWrappingModes.NoWrap;
            qLbl.raycastTarget = false;

            cObj.SetActive(false);
            reqChips[i] = new ResourceChipView { root = cObj, rect = cRt, bg = cBg, icon = icImg, nameLabel = nLbl, qtyLabel = qLbl };
        }
        reqRowObj.SetActive(false);

        // Inline Placement Error Note (shown right inside hover tooltip instead of distracting top banner)
        inlineErrorObj = new GameObject("InlineError", typeof(RectTransform), typeof(TextMeshProUGUI));
        inlineErrorObj.transform.SetParent(tooltipPill, false);
        RectTransform errRt = inlineErrorObj.GetComponent<RectTransform>();
        errRt.anchorMin = new Vector2(0f, 0f);
        errRt.anchorMax = new Vector2(1f, 0f);
        errRt.pivot = new Vector2(0.5f, 0f);
        errRt.anchoredPosition = new Vector2(0f, 6f);
        errRt.sizeDelta = new Vector2(-28f, 20f);
        inlineErrorText = inlineErrorObj.GetComponent<TextMeshProUGUI>();
        inlineErrorText.font = LumiWorldUITheme.Body;
        inlineErrorText.fontSize = 12.5f;
        inlineErrorText.fontStyle = FontStyles.Bold;
        inlineErrorText.color = LumiWorldUITheme.Error;
        inlineErrorText.alignment = TextAlignmentOptions.Center;
        inlineErrorText.textWrappingMode = TextWrappingModes.NoWrap;
        inlineErrorText.overflowMode = TextOverflowModes.Ellipsis;
        inlineErrorText.raycastTarget = false;
        inlineErrorObj.SetActive(false);

        tooltipPill.gameObject.SetActive(false);

        // =====================================================================
        // 2. FEEDBACK TOAST (non-blocking bottom-center banner cleanly above Card Tray)
        // =====================================================================
        GameObject toastObj = new GameObject("FeedbackToast", typeof(RectTransform), typeof(Image));
        toastObj.transform.SetParent(transform, false);
        toastPanel = toastObj.GetComponent<RectTransform>();
        toastPanel.anchorMin = new Vector2(0.5f, 0f);
        toastPanel.anchorMax = new Vector2(0.5f, 0f);
        toastPanel.pivot = new Vector2(0.5f, 0f);
        toastPanel.anchoredPosition = new Vector2(0f, 210f);
        toastPanel.sizeDelta = new Vector2(360f, 40f);

        Image toastBg = toastObj.GetComponent<Image>();
        toastBg.sprite = LumiWorldUITheme.PillSprite;
        toastBg.type = Image.Type.Sliced;
        toastBg.color = LumiWorldUITheme.Slot;
        toastBg.raycastTarget = false;
        LumiWorldUITheme.AddSoftElevation(toastObj, 4f, 0.22f);

        GameObject toastLabelObj = new GameObject("ToastLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        toastLabelObj.transform.SetParent(toastPanel, false);
        RectTransform toastLabelRect = toastLabelObj.GetComponent<RectTransform>();
        EconomyHUD.Stretch(toastLabelRect);
        toastLabelRect.offsetMin = new Vector2(18f, 0f);
        toastLabelRect.offsetMax = new Vector2(-18f, 0f);

        toastText = toastLabelObj.GetComponent<TextMeshProUGUI>();
        toastText.font = LumiWorldUITheme.Body;
        toastText.alignment = TextAlignmentOptions.Center;
        toastText.fontSize = 14.5f;
        toastText.fontStyle = FontStyles.Bold;
        toastText.color = LumiWorldUITheme.Text;
        toastText.textWrappingMode = TextWrappingModes.Normal;
        toastText.overflowMode = TextOverflowModes.Ellipsis;
        toastText.raycastTarget = false;

        toastPanel.gameObject.SetActive(false);
    }

    public void UpdatePlacementPreview(
        CardData cardData,
        HexCoordinates targetHex,
        bool isValid,
        string validationError,
        int prospectiveClusterSize,
        int placementFee,
        bool canAffordFee,
        string harmonyWarning = null)
    {
        if (cardData == null || tooltipPill == null)
        {
            HidePreview();
            return;
        }

        string rawName = !string.IsNullOrEmpty(cardData.cardName) ? cardData.cardName : cardData.cardID;
        string displayName = CardShop.TranslateToEnglish(rawName, cardData.name);

        cardNameText.text = displayName;
        float textW = Mathf.Clamp(cardNameText.preferredWidth, 48f, 220f);

        bool isSettlement = cardData.IsSettlementCard();
        int targetLv = 1;
        BuildingUpgradeRequirement buildReq = null;
        if (isSettlement)
        {
            targetLv = SettlementClusterManager.Instance != null
                ? SettlementClusterManager.Instance.PredictProspectiveLevel(targetHex, cardData)
                : 1;
            buildReq = BuildingRules.GetConstructionRequirement(cardData.GetBuildingTypeId(), targetLv, cardData.GetBuildingMaxLevel());
        }

        // Building: Coins phải trả = phí đặt thẻ + Coins xây/nâng cấp lên cấp đó (trước đây chỉ hiện phí đặt thẻ,
        // nên thiếu Coins xây mà bảng vẫn trông như đủ).
        int totalCoins = Mathf.Max(0, placementFee) + (buildReq != null ? Mathf.Max(0, buildReq.Coins) : 0);
        bool hasFee = totalCoins > 0;
        bool hasEnoughCoins = !hasFee || (CurrencyWallet.Instance == null || CurrencyWallet.Instance.CanAfford(totalCoins));
        if (costGroup != null) costGroup.gameObject.SetActive(hasFee);

        float rightUsedW = 16f;
        if (timerBadgeObj != null)
        {
            if (isSettlement && buildReq != null)
            {
                timerBadgeObj.SetActive(true);
                timerBadgeText.text = $"Lv.{targetLv} · {BuildingRules.FormatDurationCompact(buildReq.DurationSeconds)}";
                float timerW = Mathf.Clamp(timerBadgeText.preferredWidth + 18f, 76f, 118f);
                timerBadgeObj.GetComponent<RectTransform>().sizeDelta = new Vector2(timerW, 24f);
                rightUsedW += timerW + 6f;
            }
            else
            {
                timerBadgeObj.SetActive(false);
            }
        }

        if (hasFee)
        {
            if (costValueText != null)
            {
                costValueText.text = totalCoins.ToString();
                costValueText.color = hasEnoughCoins ? LumiWorldUITheme.Text : LumiWorldUITheme.Error;
            }
            float costW = totalCoins >= 100 ? 62f : (totalCoins >= 10 ? 52f : 42f);
            costGroup.sizeDelta = new Vector2(costW, 28f);
            costGroup.anchoredPosition = new Vector2(-rightUsedW + 2f, 0f);
            rightUsedW += costW + 8f;
        }

        cardNameText.rectTransform.offsetMax = new Vector2(-(rightUsedW + 8f), 0f);
        float headerW = textW + rightUsedW + 28f;

        // Visual resource requirement rows (vertical stack with comfortable padding)
        const float reqRowH = 34f;
        const float reqRowGap = 7f;
        float reqColW = 0f;
        float reqBlockH = 0f;
        int shownChips = 0;
        if (isSettlement && buildReq != null && buildReq.Resources.Count > 0 && reqRowObj != null)
        {
            var inv = ResourceInventory.Instance;
            int count = Mathf.Min(buildReq.Resources.Count, reqChips.Length);
            float cursorY = 0f;
            float maxRowWidth = 264f;
            for (int i = 0; i < count; i++)
            {
                var stack = buildReq.Resources[i];
                var resData = ResourceCatalog.Find(stack.resourceId);
                string resName = ResourceInventoryUIPresentation.LocalizeResourceName(
                    stack.resourceId, resData != null ? resData.resourceName : stack.resourceId);
                int have = inv != null ? inv.GetAmount(stack.resourceId) : 0;
                bool ok = have >= stack.amount;

                ref var chip = ref reqChips[i];
                chip.root.SetActive(true);
                chip.icon.sprite = resData != null ? resData.icon : null;
                chip.icon.color = chip.icon.sprite != null ? Color.white : Color.clear;
                chip.nameLabel.text = resName;
                chip.qtyLabel.text = $"{have} / {stack.amount}";
                chip.qtyLabel.color = ok ? LumiWorldUITheme.Success : LumiWorldUITheme.Error;
                chip.bg.color = ok ? new Color(0.92f, 0.96f, 0.91f, 1f) : new Color(0.98f, 0.91f, 0.90f, 1f);

                float neededW = chip.nameLabel.GetPreferredValues(resName).x
                    + chip.qtyLabel.GetPreferredValues(chip.qtyLabel.text).x
                    + 94f;
                maxRowWidth = Mathf.Max(maxRowWidth, neededW);

                chip.rect.anchoredPosition = new Vector2(0f, -cursorY);
                chip.rect.sizeDelta = new Vector2(-28f, reqRowH);
                cursorY += reqRowH + reqRowGap;
                shownChips++;
            }
            for (int i = count; i < reqChips.Length; i++) reqChips[i].root.SetActive(false);

            reqColW = Mathf.Clamp(maxRowWidth, 264f, 340f);
            reqBlockH = count * reqRowH + Mathf.Max(0, count - 1) * reqRowGap;
            reqRowRect.sizeDelta = new Vector2(0f, reqBlockH);
            reqRowObj.SetActive(shownChips > 0);
            if (reqDividerObj != null) reqDividerObj.SetActive(shownChips > 0);
        }
        else
        {
            if (reqRowObj != null) reqRowObj.SetActive(false);
            if (reqDividerObj != null) reqDividerObj.SetActive(false);
        }

        bool showWarning = isValid && canAffordFee && !string.IsNullOrEmpty(harmonyWarning);
        string inlineErr = showWarning ? "! " + harmonyWarning : string.Empty;
        if (!isValid || !canAffordFee)
        {
            // Resource chips already show exact shortages visually; show text only for terrain/coin/placement rules
            bool isResourceShortage = isSettlement && buildReq != null && !BuildingRules.CanAffordRequirement(buildReq, 0, out _);
            if (!hasEnoughCoins)
            {
                int have = CurrencyWallet.Instance != null ? CurrencyWallet.Instance.Balance : 0;
                inlineErr = $"Need {totalCoins} Coins (have {have})";
            }
            else if (!isResourceShortage && !string.IsNullOrEmpty(validationError))
            {
                inlineErr = validationError;
            }
            else if (isResourceShortage && !string.IsNullOrEmpty(validationError) &&
                     !validationError.StartsWith("Need ", System.StringComparison.OrdinalIgnoreCase))
            {
                inlineErr = validationError;
            }
        }

        bool showErr = !string.IsNullOrEmpty(inlineErr) && inlineErrorObj != null;
        if (inlineErrorObj != null)
        {
            inlineErrorObj.SetActive(showErr);
            if (showErr)
            {
                inlineErrorText.color = showWarning ? new Color32(177, 72, 20, 255) : LumiWorldUITheme.Error;
                inlineErrorText.text = inlineErr;
            }
        }

        float errW = showErr ? Mathf.Clamp(inlineErrorText.GetPreferredValues(inlineErr).x + 36f, 160f, showWarning ? 460f : 380f) : 0f;
        float pillW = Mathf.Max(headerW, Mathf.Max(reqColW, errW));
        float pillH = 44f + (shownChips > 0 ? (10f + reqBlockH + 12f) : 0f) + (showErr ? 26f : 0f);
        tooltipPill.sizeDelta = new Vector2(pillW, pillH);

        // Position tooltip right above the dragged card / pointer in screen space
        RectTransform parentRect = tooltipPill.parent as RectTransform;
        if (hudCanvas != null && parentRect != null)
        {
            Vector2 screenPos = Vector2.zero;
            bool hasScreenPos = false;

            if (Pointer.current != null)
            {
                screenPos = Pointer.current.position.ReadValue();
                hasScreenPos = true;
            }
            else if (Camera.main != null)
            {
                Vector3 worldPos = HexMetrics.HexToWorldPosition(targetHex, HexMetrics.TileHeight + 0.65f);
                Vector3 sp = Camera.main.WorldToScreenPoint(worldPos);
                if (sp.z > 0f)
                {
                    screenPos = new Vector2(sp.x, sp.y);
                    hasScreenPos = true;
                }
            }

            if (hasScreenPos)
            {
                float scale = hudCanvas.scaleFactor > 0f ? hudCanvas.scaleFactor : 1f;
                float halfPillPx = (pillW * 0.5f + 12f) * scale;
                screenPos.x = Mathf.Clamp(screenPos.x, halfPillPx, Mathf.Max(halfPillPx, Screen.width - halfPillPx));
                float maxY = Mathf.Max(80f * scale, Screen.height - (pillH + 86f) * scale);
                screenPos.y = Mathf.Clamp(screenPos.y + 62f * scale, 80f * scale, maxY);

                Camera uiCam = hudCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : hudCanvas.worldCamera;
                if (RectTransformUtility.ScreenPointToWorldPointInRectangle(parentRect, screenPos, uiCam, out Vector3 worldPt))
                {
                    tooltipPill.position = worldPt;
                }
            }
        }

        if (!tooltipPill.gameObject.activeSelf)
        {
            tooltipPill.gameObject.SetActive(true);
        }

        if (toastCoroutine == null && toastPanel != null && toastPanel.gameObject.activeSelf)
        {
            toastPanel.gameObject.SetActive(false);
        }
    }

    public void HidePreview()
    {
        if (tooltipPill != null && tooltipPill.gameObject.activeSelf)
        {
            tooltipPill.gameObject.SetActive(false);
        }
        if (toastCoroutine == null && toastPanel != null && toastPanel.gameObject.activeSelf)
        {
            toastPanel.gameObject.SetActive(false);
        }
    }

    public static void ShowFeedbackToast(string message, float duration = 2.8f)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        if (instance == null)
        {
            instance = FindAnyObjectByType<HexPlacementPreviewHUD>();
        }
        if (instance == null) return;
        instance.ShowToastInternal(message, duration);
    }

    private void ShowToastInternal(string message, float duration)
    {
        if (toastPanel == null || toastText == null) return;

        if (toastCoroutine != null)
        {
            StopCoroutine(toastCoroutine);
            toastCoroutine = null;
        }

        toastText.text = message;
        toastText.color = LumiWorldUITheme.Text;
        ResizeToastToFit(message);

        // Position clearly above the bottom Card Tray so it never collides with Starter switcher or top toolbar
        float scale = hudCanvas != null && hudCanvas.scaleFactor > 0.01f ? hudCanvas.scaleFactor : 1f;
        float trayTopPx = CardDeskController.Instance != null ? CardDeskController.Instance.GetTrayTopScreenPixels() : 196f * scale;
        toastPanel.anchoredPosition = new Vector2(0f, Mathf.Max(140f, (trayTopPx / scale) + 16f));

        toastPanel.gameObject.SetActive(true);
        toastPanel.SetAsLastSibling();
        toastCoroutine = StartCoroutine(HideToastAfterDelay(Mathf.Max(0.8f, duration)));
    }

    private void ResizeToastToFit(string message)
    {
        if (toastPanel == null || toastText == null) return;
        float preferred = toastText.GetPreferredValues(message).x;
        float width = Mathf.Clamp(preferred + 40f, 220f, 620f);
        // Wrap long feedback instead of losing the recovery instruction to an ellipsis.
        float height = toastText.GetPreferredValues(message, width - 36f, Mathf.Infinity).y;
        toastPanel.sizeDelta = new Vector2(width, Mathf.Max(40f, height + 18f));
    }

    private IEnumerator HideToastAfterDelay(float duration)
    {
        yield return new WaitForSecondsRealtime(duration);
        toastCoroutine = null;
        if (toastPanel != null)
        {
            toastPanel.gameObject.SetActive(false);
        }
    }
}
