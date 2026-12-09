using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Component gắn trực tiếp lên Thú Đầu Đàn (Alpha Leader):
/// 1. Chống click xuyên (Spawn Grace Period 1.2s & Pointer Over UI guard).
/// 2. Hỗ trợ đầy đủ Unity Input System Package (New Input System):
///    - Phím ESC đóng bảng modal mượt mà.
///    - Click chuột trái vào thân thú để kích hoạt bảng tương tác.
/// 3. Khi người chơi click vào con Alpha: MỞ BẢNG QUAN SÁT & TƯƠNG TÁC (Inspection Modal):
///    - Người chơi có thể thoải mái xem thông tin chi tiết, cấp sao, hiệu ứng phong tỏa.
///    - Chọn "Thuần Hóa (Lấy Thẻ)" -> mới bắt đầu giải quyết sự cố và nhận Thẻ Thú vào tay.
///    - Chọn "Giữ Lại (Chỉ Ngắm)" -> đóng bảng, đàn thú tiếp tục ở lại chạy nhảy trên đảo.
/// </summary>
public class WildAlphaInteractable : MonoBehaviour
{
    private WildPackIncident associatedIncident;
    private float spawnTimestamp;
    private const float SpawnProtectionDuration = 1.2f;

    // Singleton modal controller để chỉ mở tối đa 1 bảng tại 1 thời điểm
    private static GameObject activeModalCanvasObj;

    public static bool IsModalOpen => activeModalCanvasObj != null;

    public event Action<WildPackIncident> OnAlphaClicked;

    private void Awake()
    {
        spawnTimestamp = Time.time;
    }

    public void Initialize(WildPackIncident incident)
    {
        this.associatedIncident = incident;
    }

    private void Update()
    {
        // 1. Phím ESC để đóng Modal nếu đang mở
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (activeModalCanvasObj != null)
            {
                CloseModal();
                return;
            }
        }

        // 2. Bắt click chuột bằng New Input System
        HandleMouseClickDetection();
    }

    private void HandleMouseClickDetection()
    {
        // Đảo đang xem của người khác: không thu phục hay tương tác với thú
        if (WorldLaunch.IsVisit) return;

        // Chống click xuyên trong 1.2s đầu sau khi spawn
        if (Time.time < spawnTimestamp + SpawnProtectionDuration) return;

        var mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;

        // Chặn nếu chuột đang nằm trên giao diện UI (Button, HUD, Card, etc.)
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
        if (Physics.Raycast(ray, out RaycastHit hit, 200f))
        {
            if (hit.transform == this.transform || hit.transform.IsChildOf(this.transform))
            {
                HandleClick();
            }
        }
    }

    /// <summary>
    /// Xử lý khi người chơi click vào con Alpha: Mở bảng thông tin chi tiết
    /// </summary>
    public void HandleClick()
    {
        if (associatedIncident == null || !associatedIncident.IsActive) return;

        OnAlphaClicked?.Invoke(associatedIncident);
        ShowInspectionModal();

        // Tạm dừng bước chân để người chơi dễ quan sát thú khi bảng thông tin mở
        var moveAI = GetComponent<AnimalMovementAI>();
        if (moveAI != null)
        {
            moveAI.InterruptWandering();
        }
    }

    /// <summary>
    /// Hiển thị Bảng Thông Tin Chi Tiết & Tùy Chọn Hành Động cho Thú Đầu Đàn
    /// (Thiết kế theo hệ LumiWorldUITheme: phân tách hộp Tiêu đề / Thông tin loài / Cảnh báo tác động)
    /// </summary>
    private void ShowInspectionModal()
    {
        CloseModal();

        var invController = FindAnyObjectByType<LumiWorld.Acs.ResourceInventoryUIController>();
        invController?.CloseHabitatPanel();

        activeModalCanvasObj = new GameObject("WildAlpha_InspectionModal");
        Canvas canvas = activeModalCanvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;

        CanvasScaler scaler = activeModalCanvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;

        activeModalCanvasObj.AddComponent<GraphicRaycaster>();
        EconomyHUD.RegisterWindow(activeModalCanvasObj, CloseModal);

        // 1. Dimmed backdrop
        GameObject backdrop = new GameObject("Backdrop", typeof(RectTransform), typeof(Image), typeof(Button));
        backdrop.transform.SetParent(activeModalCanvasObj.transform, false);
        Image bgImg = backdrop.GetComponent<Image>();
        bgImg.color = LumiWorld.Acs.LumiWorldUITheme.Backdrop;
        RectTransform bgRect = backdrop.GetComponent<RectTransform>();
        EconomyHUD.Stretch(bgRect);
        backdrop.AddComponent<LumiWorld.Acs.ResourceUIInputBlocker>();
        Button bgBtn = backdrop.GetComponent<Button>();
        bgBtn.transition = Selectable.Transition.None;
        bgBtn.onClick.AddListener(CloseModal);

        // 2. Main Parchment Card (560 x 468, harmonious with P-06 & P-08)
        const float panelW = 560f;
        const float panelH = 468f;
        var panelBg = LumiWorld.Acs.LumiWorldUITheme.CreateVectorSurface(
            activeModalCanvasObj.transform,
            "PanelCard",
            LumiWorld.Acs.LumiWorldUITheme.Window,
            LumiWorld.Acs.LumiWorldUITheme.Edge,
            radius: 24f,
            borderThickness: 1.5f,
            shadowDepth: 6f,
            shadowAlpha: 0.24f,
            fullCapsule: false,
            raycastTarget: true);
        RectTransform panelRect = panelBg.rectTransform;
        panelRect.anchorMin = panelRect.anchorMax = panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;
        panelRect.sizeDelta = new Vector2(panelW, panelH);
        panelBg.gameObject.AddComponent<LumiWorld.Acs.ResourceUIInputBlocker>();

        // --- Header Box ---
        GameObject hdrIconObj = new GameObject("WarnBadge", typeof(RectTransform), typeof(Image));
        hdrIconObj.transform.SetParent(panelRect, false);
        LumiWorld.Acs.LumiWorldUITheme.PlaceTopLeft(hdrIconObj.GetComponent<RectTransform>(), 24f, 18f, 30f, 30f);
        Image hdrIcon = hdrIconObj.GetComponent<Image>();
        hdrIcon.sprite = LumiWorld.Acs.LumiWorldUITheme.StatusLowSprite;
        hdrIcon.preserveAspect = true;
        hdrIcon.color = Color.white;
        hdrIcon.raycastTarget = false;

        TextMeshProUGUI titleText = LumiWorld.Acs.LumiWorldUITheme.CreateLabel(
            panelRect,
            "Title",
            "Wild Alpha Encounter",
            22f,
            LumiWorld.Acs.LumiWorldUITheme.Text,
            headingFont: true,
            align: TextAlignmentOptions.MidlineLeft);
        LumiWorld.Acs.LumiWorldUITheme.PlaceTopLeft(titleText.rectTransform, 64f, 17f, 410f, 32f);

        Button closeBtn = LumiWorld.Acs.LumiWorldUITheme.CreateCloseButton(panelRect, 20f, 17f, CloseModal, 34f);
        LumiWorld.Acs.LumiWorldUITheme.AddSoftElevation(closeBtn.gameObject, 2f, 0.14f);

        GameObject hdrDiv = new GameObject("HeaderDivider", typeof(RectTransform), typeof(Image));
        hdrDiv.transform.SetParent(panelRect, false);
        LumiWorld.Acs.LumiWorldUITheme.PlaceTopLeft(hdrDiv.GetComponent<RectTransform>(), 24f, 62f, panelW - 48f, 2f);
        hdrDiv.GetComponent<Image>().color = LumiWorld.Acs.LumiWorldUITheme.Inset;
        hdrDiv.GetComponent<Image>().raycastTarget = false;

        // --- Box 1: Wild Alpha Identity & Location Card ---
        string speciesName = GetSpeciesDisplayName();
        AnimalDifficulty alphaRank = associatedIncident != null ? associatedIncident.AlphaRank : AnimalDifficulty.Easy;
        string rankTitle = GetRankDisplayName(alphaRank);
        string hostBiome = associatedIncident?.HostCluster != null ? associatedIncident.HostCluster.BiomeName : "Wilderness";
        int satelliteCount = associatedIncident?.SatelliteClusters != null ? associatedIncident.SatelliteClusters.Count : 0;

        var idCard = LumiWorld.Acs.LumiWorldUITheme.CreateVectorSurface(
            panelRect,
            "AlphaIdentityBox",
            LumiWorld.Acs.LumiWorldUITheme.Surface,
            LumiWorld.Acs.LumiWorldUITheme.Edge,
            radius: 16f,
            borderThickness: 1.3f,
            shadowDepth: 2.5f,
            shadowAlpha: 0.12f,
            fullCapsule: false,
            raycastTarget: false);
        LumiWorld.Acs.LumiWorldUITheme.PlaceTopLeft(idCard.rectTransform, 24f, 78f, panelW - 48f, 108f);

        // Left biome emblem well inside Identity card
        var emWell = LumiWorld.Acs.LumiWorldUITheme.CreateVectorSurface(
            idCard.transform,
            "BiomeEmblemWell",
            LumiWorld.Acs.LumiWorldUITheme.Well,
            LumiWorld.Acs.LumiWorldUITheme.Edge,
            radius: 14f,
            borderThickness: 1.1f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: false,
            raycastTarget: false);
        LumiWorld.Acs.LumiWorldUITheme.PlaceTopLeft(emWell.rectTransform, 16f, 16f, 76f, 76f);

        Sprite cardArt = associatedIncident?.AlphaCreatureCard != null ? associatedIncident.AlphaCreatureCard.cardImage : null;
        Sprite biomeArt = LumiWorld.Acs.LumiWorldUITheme.BiomeEmblem(hostBiome);
        GameObject portraitObj = new GameObject("Artwork", typeof(RectTransform), typeof(Image));
        portraitObj.transform.SetParent(emWell.transform, false);
        LumiWorld.Acs.LumiWorldUITheme.Stretch(portraitObj.GetComponent<RectTransform>(), 6f);
        Image pImg = portraitObj.GetComponent<Image>();
        pImg.sprite = cardArt != null ? cardArt : biomeArt;
        pImg.preserveAspect = true;
        pImg.color = pImg.sprite != null ? Color.white : Color.clear;
        pImg.raycastTarget = false;

        TextMeshProUGUI spLbl = LumiWorld.Acs.LumiWorldUITheme.CreateLabel(
            idCard.transform,
            "AlphaName",
            $"Alpha {speciesName}",
            20f,
            LumiWorld.Acs.LumiWorldUITheme.Text,
            headingFont: true,
            align: TextAlignmentOptions.MidlineLeft);
        LumiWorld.Acs.LumiWorldUITheme.PlaceTopLeft(spLbl.rectTransform, 108f, 16f, 384f, 28f);

        // Two clean pill tags inside Identity box: Rank + Biome
        var rankTagBg = LumiWorld.Acs.LumiWorldUITheme.CreateVectorSurface(
            idCard.transform,
            "RankPill",
            new Color(0.97f, 0.94f, 0.87f, 1f),
            new Color(0.73f, 0.61f, 0.38f, 1f),
            radius: 13f,
            borderThickness: 1.2f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: true,
            raycastTarget: false);
        LumiWorld.Acs.LumiWorldUITheme.PlaceTopLeft(rankTagBg.rectTransform, 108f, 54f, 156f, 28f);
        TextMeshProUGUI rkTxt = LumiWorld.Acs.LumiWorldUITheme.CreateLabel(
            rankTagBg.transform,
            "Label",
            rankTitle,
            12.5f,
            new Color(0.36f, 0.27f, 0.11f, 1f),
            headingFont: true,
            align: TextAlignmentOptions.Center);
        LumiWorld.Acs.LumiWorldUITheme.StretchHorizontal(rkTxt.rectTransform, 8f);

        var biomeTagBg = LumiWorld.Acs.LumiWorldUITheme.CreateVectorSurface(
            idCard.transform,
            "BiomePill",
            new Color(0.90f, 0.94f, 0.88f, 1f),
            new Color(0.50f, 0.64f, 0.43f, 1f),
            radius: 13f,
            borderThickness: 1.2f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: true,
            raycastTarget: false);
        LumiWorld.Acs.LumiWorldUITheme.PlaceTopLeft(biomeTagBg.rectTransform, 274f, 54f, 198f, 28f);
        TextMeshProUGUI bmTxt = LumiWorld.Acs.LumiWorldUITheme.CreateLabel(
            biomeTagBg.transform,
            "Label",
            satelliteCount > 0 ? $"{hostBiome} (+{satelliteCount} nearby)" : hostBiome,
            12.5f,
            new Color(0.16f, 0.33f, 0.11f, 1f),
            headingFont: true,
            align: TextAlignmentOptions.Center);
        LumiWorld.Acs.LumiWorldUITheme.StretchHorizontal(bmTxt.rectTransform, 8f);

        // --- Box 2: Structured Effect & Instruction Card ---
        var effectBox = LumiWorld.Acs.LumiWorldUITheme.CreateVectorSurface(
            panelRect,
            "TerritoryEffectBox",
            new Color(0.99f, 0.94f, 0.92f, 1f),
            new Color(0.80f, 0.35f, 0.28f, 1f),
            radius: 16f,
            borderThickness: 1.4f,
            shadowDepth: 2f,
            shadowAlpha: 0.10f,
            fullCapsule: false,
            raycastTarget: false);
        LumiWorld.Acs.LumiWorldUITheme.PlaceTopLeft(effectBox.rectTransform, 24f, 200f, panelW - 48f, 176f);

        var effectHeaderStrip = LumiWorld.Acs.LumiWorldUITheme.CreateVectorSurface(
            effectBox.transform,
            "EffectHeaderStrip",
            new Color(0.84f, 0.27f, 0.20f, 0.14f),
            Color.clear,
            radius: 11f,
            borderThickness: 0f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: false,
            raycastTarget: false);
        LumiWorld.Acs.LumiWorldUITheme.PlaceTopLeft(effectHeaderStrip.rectTransform, 14f, 14f, panelW - 76f, 34f);

        TextMeshProUGUI alertHeaderText = LumiWorld.Acs.LumiWorldUITheme.CreateLabel(
            effectHeaderStrip.transform,
            "AlertHeader",
            "TERRITORY BLOCKED · -100% PRODUCTION",
            13.5f,
            new Color(0.58f, 0.14f, 0.10f, 1f),
            headingFont: true,
            align: TextAlignmentOptions.MidlineLeft);
        EconomyHUD.Stretch(alertHeaderText.rectTransform);
        alertHeaderText.rectTransform.offsetMin = new Vector2(14f, 0f);
        alertHeaderText.rectTransform.offsetMax = new Vector2(-14f, 0f);

        string affectedText = satelliteCount > 0
            ? $"<b>{hostBiome}</b> and <b>{satelliteCount} nearby {(satelliteCount == 1 ? "biome are" : "biomes are")}</b> occupied. Resource production is halted."
            : $"<b>{hostBiome}</b> is currently occupied by this Wild Pack. Resource production is halted.";

        TextMeshProUGUI effectBody1 = LumiWorld.Acs.LumiWorldUITheme.CreateLabel(
            effectBox.transform,
            "EffectLine1",
            affectedText,
            14.5f,
            LumiWorld.Acs.LumiWorldUITheme.Text,
            headingFont: false,
            align: TextAlignmentOptions.TopLeft,
            wrap: true);
        effectBody1.lineSpacing = 4f;
        LumiWorld.Acs.LumiWorldUITheme.PlaceTopLeft(effectBody1.rectTransform, 18f, 58f, panelW - 84f, 52f);

        TextMeshProUGUI effectBody2 = LumiWorld.Acs.LumiWorldUITheme.CreateLabel(
            effectBox.transform,
            "EffectLine2",
            "<b>How to resolve:</b> Complete the taming minigame to calm the pack, resume production, and claim this Creature Card.",
            14.5f,
            LumiWorld.Acs.LumiWorldUITheme.Text,
            headingFont: false,
            align: TextAlignmentOptions.TopLeft,
            wrap: true);
        effectBody2.lineSpacing = 4f;
        LumiWorld.Acs.LumiWorldUITheme.PlaceTopLeft(effectBody2.rectTransform, 18f, 114f, panelW - 84f, 52f);

        // --- Bottom Capsule Actions ---
        Button leaveBtn = LumiWorld.Acs.LumiWorldUITheme.CreateVectorPillButton(
            panelRect,
            "LeaveButton",
            "Leave",
            null,
            primary: false,
            fontSize: 15f,
            onClick: CloseModal,
            out _,
            out _,
            out _,
            radius: 23f,
            fullCapsule: true);
        leaveBtn.gameObject.AddComponent<DialogButtonJuice>();
        RectTransform lRect = leaveBtn.GetComponent<RectTransform>();
        lRect.anchorMin = lRect.anchorMax = lRect.pivot = new Vector2(0f, 0f);
        lRect.anchoredPosition = new Vector2(24f, 22f);
        lRect.sizeDelta = new Vector2(244f, 46f);

        Button tameBtn = LumiWorld.Acs.LumiWorldUITheme.CreateVectorPillButton(
            panelRect,
            "TameButton",
            "Calm & Tame",
            null,
            primary: true,
            fontSize: 15.5f,
            onClick: () =>
            {
                CloseModal();
                if (associatedIncident != null)
                {
                    var context = new MinigameContext
                    {
                        SpeciesName = GetSpeciesDisplayName(),
                        Rank = associatedIncident.AlphaRank,
                        BiomeName = associatedIncident.HostCluster != null ? associatedIncident.HostCluster.BiomeName : "Wilderness",
                        CreatureCard = associatedIncident.AlphaCreatureCard,
                        Incident = associatedIncident,
                        TimeLimitSeconds = 24f
                    };

                    MinigameType chosenMinigame = UnityEngine.Random.value < 0.5f
                        ? MinigameType.ObstacleRunner
                        : MinigameType.RhythmResonance;

                    MinigameManager.Instance.StartMinigame(chosenMinigame, context, (result) =>
                    {
                        if (result != null && result.IsSuccess)
                        {
                            if (WildPackIncidentManager.Instance != null && associatedIncident != null)
                            {
                                WildPackIncidentManager.Instance.OnAlphaInteracted(associatedIncident);
                            }
                            HexPlacementPreviewHUD.ShowFeedbackToast($"Tamed {GetSpeciesDisplayName()}! +1 Card", 3.0f);
                        }
                        else if (result != null)
                        {
                            HexPlacementPreviewHUD.ShowFeedbackToast($"Tame failed — {GetSpeciesDisplayName()} stayed wild!", 2.5f);
                        }
                    });
                }
            },
            out _,
            out _,
            out _,
            radius: 23f,
            fullCapsule: true);
        LumiWorld.Acs.LumiWorldUITheme.SetVectorPillButtonColors(
            tameBtn,
            LumiWorld.Acs.LumiWorldUITheme.Success,
            Color.clear,
            Color.white,
            0f);
        tameBtn.gameObject.AddComponent<DialogButtonJuice>();
        RectTransform tRect = tameBtn.GetComponent<RectTransform>();
        tRect.anchorMin = tRect.anchorMax = tRect.pivot = new Vector2(1f, 0f);
        tRect.anchoredPosition = new Vector2(-24f, 22f);
        tRect.sizeDelta = new Vector2(244f, 46f);
    }

    private GameObject CreateActionButton(Transform parent, string name, Vector2 pos, Vector2 size, Sprite sprite, float ppu, Color fallbackColor, string label, TMP_FontAsset font, Color textColor, UnityEngine.Events.UnityAction action)
    {
        GameObject btnObj = new GameObject(name);
        btnObj.transform.SetParent(parent, false);
        RectTransform rect = btnObj.AddComponent<RectTransform>();
        rect.sizeDelta = size;
        rect.anchoredPosition = pos;

        Image img = btnObj.AddComponent<Image>();
        img.sprite = sprite != null ? sprite : LumiWorld.Acs.LumiWorldUITheme.PillSprite;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = ppu;
        img.color = fallbackColor;
        LumiWorld.Acs.LumiWorldUITheme.AddSoftElevation(btnObj, 2.5f, 0.14f);

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.05f, 1.05f, 1.02f, 1f);
        colors.pressedColor = new Color(0.88f, 0.88f, 0.84f, 1f);
        btn.colors = colors;
        btn.onClick.AddListener(action);

        GameObject textObj = new GameObject("Text");
        textObj.transform.SetParent(btnObj.transform, false);
        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.sizeDelta = size;
        textRect.anchoredPosition = Vector2.zero;

        TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = label;
        tmp.fontSize = 18;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = textColor;
        tmp.raycastTarget = false;

        return btnObj;
    }

    private GameObject CreateCloseButton(Transform parent, Vector2 pos, Vector2 size, LumiWorld.Acs.ResourceInventoryUISkin skin, TMP_FontAsset font, UnityEngine.Events.UnityAction action)
    {
        GameObject btnObj = new GameObject("CloseButton");
        btnObj.transform.SetParent(parent, false);
        RectTransform rect = btnObj.AddComponent<RectTransform>();
        rect.sizeDelta = size;
        rect.anchoredPosition = pos;

        Image img = btnObj.AddComponent<Image>();
        if (skin != null && skin.buttonIcon != null)
        {
            img.sprite = skin.buttonIcon;
            img.color = Color.white;
        }
        else
        {
            img.color = new Color32(235, 230, 218, 255);
            var outline = btnObj.AddComponent<Outline>();
            outline.effectColor = new Color32(120, 147, 109, 180);
            outline.effectDistance = new Vector2(1f, -1f);
        }

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.05f, 1.05f, 1f, 1f);
        colors.pressedColor = new Color(0.85f, 0.85f, 0.8f, 1f);
        btn.colors = colors;
        btn.onClick.AddListener(action);

        if (skin != null && skin.iconClose != null)
        {
            GameObject iconObj = new GameObject("Icon");
            iconObj.transform.SetParent(btnObj.transform, false);
            RectTransform iconRect = iconObj.AddComponent<RectTransform>();
            iconRect.sizeDelta = new Vector2(size.x * 0.48f, size.y * 0.48f);
            iconRect.anchoredPosition = Vector2.zero;
            Image iconImg = iconObj.AddComponent<Image>();
            iconImg.sprite = skin.iconClose;
            iconImg.color = skin.forest;
            iconImg.raycastTarget = false;
        }
        else
        {
            GameObject textObj = new GameObject("Text");
            textObj.transform.SetParent(btnObj.transform, false);
            RectTransform textRect = textObj.AddComponent<RectTransform>();
            textRect.sizeDelta = size;
            textRect.anchoredPosition = Vector2.zero;
            TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = "X";
            tmp.fontSize = 14;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = skin != null ? skin.forest : new Color(0.26f, 0.36f, 0.27f, 1f);
            tmp.raycastTarget = false;
        }

        return btnObj;
    }

    private string GetSpeciesDisplayName()
    {
        if (associatedIncident?.AlphaCreatureCard != null)
        {
            var card = associatedIncident.AlphaCreatureCard;
            if (card.animalSpeciesData != null && !string.IsNullOrEmpty(card.animalSpeciesData.speciesName))
            {
                return CardShop.TranslateToEnglish(card.animalSpeciesData.speciesName, card.animalSpeciesData.speciesID);
            }
            if (!string.IsNullOrEmpty(card.cardName))
            {
                return CardShop.TranslateToEnglish(card.cardName, card.cardID);
            }
        }
        return "Creature";
    }

    private static string GetRankDisplayName(AnimalDifficulty rank)
    {
        return rank switch
        {
            AnimalDifficulty.Easy => "Tier 1 - Easy",
            AnimalDifficulty.Normal => "Tier 2 - Normal",
            AnimalDifficulty.Hard => "Tier 3 - Hard",
            AnimalDifficulty.Expert => "Tier 4 - Expert",
            AnimalDifficulty.Master => "Tier 5 - Master",
            _ => $"Tier {(int)rank}"
        };
    }

    public static void CloseModal()
    {
        if (activeModalCanvasObj != null)
        {
            EconomyHUD.UnregisterWindow(activeModalCanvasObj);
            EconomyHUD.MarkWindowClosed();
            Destroy(activeModalCanvasObj);
            activeModalCanvasObj = null;
        }
    }

    private void OnDestroy()
    {
        CloseModal();
    }
}
