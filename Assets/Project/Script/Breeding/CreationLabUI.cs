using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.Video;
using TMPro;
using LumiWorld.Acs;

/// <summary>
/// Creation Lab UI (Lai tạo thú)
/// Fully updated according to designer instructions:
/// - Exact centered alignment inside jars (Shelf View 0) and glass cylinder (Progress View 2)
/// - Clean anti-aliased panel graphics with zero white borders and no Gemini watermark
/// - Avatar-based selection (tiles with creature chibi avatar + name, only owned creatures)
/// - Avatar display in parent slots (Parent A & B)
/// - Removed floating white stats box; values directly aligned onto pre-printed panel lines
/// - Removed Cancel button in progress view; resized creature card to fit inside glass dome
/// - Interactive Speed Up confirmation with random progress boost (30%, 50%, 70%, 100%)
/// - Tactile button bounce / punch animation and sound on every button
/// - Consumes 2 parent cards when breeding starts
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class CreationLabUI : MonoBehaviour
{
    public static CreationLabUI Instance { get; private set; }

    // ─── Theme Colors ─────────────────────────────────────────────────────────
    private static readonly Color DimmerColor     = new Color(0.04f, 0.08f, 0.14f, 0.70f);
    private static readonly Color TextDark        = new Color(0.20f, 0.15f, 0.10f, 1f);
    private static readonly Color TextMuted       = new Color(0.45f, 0.40f, 0.35f, 1f);
    private static readonly Color GreenSuccess    = new Color(0.18f, 0.72f, 0.35f, 1f);
    private static readonly Color GoldColor       = new Color(0.95f, 0.75f, 0.15f, 1f);
    private static readonly Color CardBgColor     = new Color(0.98f, 0.97f, 0.95f, 1f);

    // ─── State ───────────────────────────────────────────────────────────────
    private int activeChamberIndex = 0;
    private int currentViewMode = 0; // 0 = Shelf, 1 = Setup, 2 = InProgress
    private float timerUpdateCounter = 0f;

    private CardData selectedParentA;
    private CardData selectedParentB;
    private BreedingRecipe activeRecipe;

    // ─── Sprites ─────────────────────────────────────────────────────────────
    private Sprite spShelfPanel;
    private Sprite spBtnTapToBreed;
    private Sprite spSetupPanel;
    private Sprite spBtnConfirmBreed;
    private Sprite spBtnBack;
    private Sprite spBtnCloseX;
    private Sprite spProgressPanel;
    private Sprite spBtnSpeedUp;
    private Sprite spJarForeground;
    private Sprite spIncubatorDome;
    private Sprite spLabCreationBadge;
    private Sprite spBreedingEgg;
    private Sprite spBtnInfoHelp;

    // ─── UI References ────────────────────────────────────────────────────────
    private GameObject window;
    private RectTransform panelRoot;
    private Image flashOverlay;
    private bool isHatching = false;

    // View 0 (Shelf)
    private GameObject viewShelf;
    private Image shelfBgImage;
    private Button btnCloseShelf;
    private GameObject[] jarEmptyNodes = new GameObject[3];
    private GameObject[] jarBusyNodes = new GameObject[3];
    private GameObject[] jarLockedNodes = new GameObject[3];
    private TextMeshProUGUI[] jarLockedTexts = new TextMeshProUGUI[3];
    private Button[] jarUnlockGemButtons = new Button[3];
    private Image[] jarOffspringIcons = new Image[3];
    private Slider[] jarProgressSliders = new Slider[3];
    private TextMeshProUGUI[] jarTimeLabels = new TextMeshProUGUI[3];
    private Button[] jarTapButtons = new Button[3];
    private Button[] jarBusyButtons = new Button[3];
    private Button[] jarSpeedUpButtons = new Button[3];
    private TextMeshProUGUI[] jarHatchGuideTexts = new TextMeshProUGUI[3];

    // Breeding Tower Level & Upgrade Controls
    private HexCoordinates? focusedTowerHex;
    private GameObject towerHeaderBar;
    private TextMeshProUGUI towerLevelStatusText;
    private Button btnTowerUpgrade;
    private RoundedCapsuleGraphic btnTowerUpgradeBg;
    private TextMeshProUGUI btnTowerUpgradeText;
    private GameObject towerUpgradeModal;
    private RectTransform upgradeModalCardRect;
    private RectTransform upgradeModalCostBoxRect;
    private TextMeshProUGUI upgradeModalFromLevelText;
    private TextMeshProUGUI upgradeModalToLevelText;
    private TextMeshProUGUI upgradeModalChambersBeforeText;
    private Image upgradeModalChambersArrowImg;
    private TextMeshProUGUI upgradeModalChambersAfterText;
    private TextMeshProUGUI upgradeModalSpeedBeforeText;
    private Image upgradeModalSpeedArrowImg;
    private TextMeshProUGUI upgradeModalSpeedAfterText;
    private RectTransform upgradeModalCostList;
    private TextMeshProUGUI upgradeModalTimeText;
    private Button btnConfirmTowerUpgrade;
    private RoundedCapsuleGraphic btnConfirmTowerUpgradeBg;
    private TextMeshProUGUI btnConfirmTowerUpgradeText;
    private TextMeshProUGUI upgradeModalErrorText;

    // View 1 (Breeding Setup)
    private GameObject viewSetup;
    private Image setupBgImage;
    private Button btnBackSetup;
    private Button btnCloseSetup;
    private RectTransform creatureGridContent;
    private TextMeshProUGUI emptyCreaturesLabel;
    private List<CreatureSelectCardItem> creatureSelectCards = new List<CreatureSelectCardItem>();
    private Image slotParentAImg;
    private TextMeshProUGUI slotParentALbl;
    private TextMeshProUGUI slotParentANameLbl;
    private Image slotParentBImg;
    private TextMeshProUGUI slotParentBLbl;
    private TextMeshProUGUI slotParentBNameLbl;
    private Button slotParentABtn;
    private Button slotParentBBtn;
    // Breeding Setup stat rows: right edge of the values and the room they have before reaching the labels.
    private const float StatValueRight = 174f;
    private const float StatValueWidth = 226f;

    private static void FitStatValue(TextMeshProUGUI label, float minSize, float maxSize)
    {
        label.enableAutoSizing = true;
        label.fontSizeMin = minSize;
        label.fontSizeMax = maxSize;
        label.textWrappingMode = TextWrappingModes.NoWrap;
    }

    private TextMeshProUGUI valSuccessRateText;
    private TextMeshProUGUI valDurationText;
    private TextMeshProUGUI valCostText;
    private GameObject coinIconObj;
    private Button btnConfirmBreed;
    private CanvasGroup confirmBtnCanvasGroup;
    private Button btnInfoHelp;
    private GameObject infoNoticeObj;
    private GameObject infoNoticeBackdrop;
    private TextMeshProUGUI infoNoticeText;
    private Coroutine infoNoticeCoroutine;

    // Catalyst selector in Setup view (None / Silver Essence / Golden Essence)
    private BreedingCatalystType selectedCatalyst = BreedingCatalystType.None;
    private Button btnCatalystNone;
    private Button btnCatalystSilver;
    private Button btnCatalystGold;
    private Image bgCatalystNone;
    private Image bgCatalystSilver;
    private Image bgCatalystGold;
    private TextMeshProUGUI lblCatalystSilver;
    private TextMeshProUGUI lblCatalystGold;

    // View 2 (Breeding in Progress)
    private GameObject viewProgress;
    private Image progressBgImage;
    private Button btnBackProgress;
    private Button btnCloseProgress;
    private RectTransform cardFloatingRect;
    private Image progressCardImage;
    private Slider progressSlider;
    private TextMeshProUGUI progressPercentText;
    private TextMeshProUGUI progressTimeRemainingText;
    private Button btnSpeedUp;
    private TextMeshProUGUI progressHatchGuideText;

    // Speed Up Options Dialog (300 Coins / Watch Ad / Dynamic Gems)
    private GameObject speedUpDialog;
    private Button btnSpeedUpCoins;
    private Button btnSpeedUpAd;
    private Button btnSpeedUpGems;
    private Button btnSpeedUpClose;
    private TextMeshProUGUI speedUpGemsTitleText;
    private TextMeshProUGUI speedUpGemsSubText;

    // Spotlight / Rewarded Video Overlay (10-video randomized pool + server-configured daily limit, default 5/day)
    private static readonly string[] SpotlightVideoPool = new string[]
    {
        "LumiWorld_Intro.mp4",
        "LumiWorld_Spot02_HexBiomes.mp4",
        "LumiWorld_Spot03_CreatureCare.mp4",
        "LumiWorld_Spot04_GoodHybrids.mp4",
        "LumiWorld_Spot05_EpicLegends.mp4",
        "LumiWorld_Spot06_CraftingOrders.mp4",
        "LumiWorld_Spot07_ShopMarket.mp4",
        "LumiWorld_Spot08_WetIsland.mp4",
        "LumiWorld_Spot09_WeatherSeasons.mp4",
        "LumiWorld_Spot10_FriendsSanctuary.mp4",
    };
    private const float AdRequiredWatchSeconds = 20f;
    // Quảng cáo có thưởng do server xác nhận: game xin vé, mở trang /xem-quang-cao/ của server,
    // hỏi trạng thái vé mỗi vài giây, vé Completed thì gọi claim; claim OK mới tăng tốc.
    // Giới hạn lượt mỗi ngày, thời gian xem và bật/tắt quảng cáo đều do server (game_config ads.*) quyết định.
    private const string AdPurpose = "lab_speedup";
    private const float AdPollSeconds = 2.5f;
    private string lastPlayedSpotlightVideo = "";
    private GameObject adOverlay;
    private TextMeshProUGUI adTimerText;
    private Button btnAdSkip;
    private Image adSkipBg;
    private TextMeshProUGUI adSkipLabel;
    private Image adProgressBar;
    private Button btnAdCloseEarly;
    private Image adCreatureSpotlight;
    private GameObject adFallbackContent;
    private TextMeshProUGUI adFallbackHeadline;
    private TextMeshProUGUI adFallbackSubhead;
    private TextMeshProUGUI adFallbackFeatures;
    private TextMeshProUGUI adFooterText;
    private RawImage adVideoSurface;
    private VideoPlayer adVideoPlayer;
    private AudioSource adVideoAudioSource;
    private RenderTexture adVideoRenderTexture;
    private bool adVideoFailed;
    private Coroutine adRoutine;
    // Vé quảng cáo đang chờ (null = không có); Completed = server xác nhận đã xem đủ, được claim
    private string adTicketId;
    private string adTicketWatchUrl;
    private bool adTicketCompleted;
    private bool adClaiming;
    private int adTicketChamberIndex = -1;

    // Congrats Popup
    private GameObject congratsPopup;
    private Image congratsCardImage;
    private TextMeshProUGUI congratsRarityBadge;
    private TextMeshProUGUI congratsTitle;
    private TextMeshProUGUI congratsSub;
    private Button btnClaimCongrats;
    private Button btnRerollCongrats;
    private TextMeshProUGUI rerollCongratsLabel;
    private CardData pendingClaimOffspring;
    private int pendingClaimChamberIndex = -1;
    private bool rerollingCongrats;
    private Image congratsRarityOverlay;
    private Image congratsDummyRaise;
    private Image congratsDummyLower;

    public bool IsOpen => window != null && window.activeSelf;

    // ─── Lifecycle ───────────────────────────────────────────────────────────
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        EnsureBreedingManager();
        LoadSprites();
        BuildUI();
        SubscribeEvents();
    }

    private void EnsureBreedingManager()
    {
        if (BreedingManager.Instance == null)
        {
            var bm = FindAnyObjectByType<BreedingManager>();
            if (bm == null)
            {
                var bmGo = new GameObject("BreedingManager");
                bmGo.AddComponent<BreedingManager>();
            }
        }
    }

    private void OnDestroy()
    {
        if (adVideoPlayer != null)
        {
            adVideoPlayer.errorReceived -= OnAdVideoError;
        }
        StopSpotlightVideo();
        // Đổi scene khi vé web còn chờ: cất lại để màn sau hỏi tiếp, không mất lượt đã xem
        if (adTicketId != null) ParkAdTicket(adTicketId, adTicketWatchUrl, adTicketChamberIndex);
        ForgetAdTicket();
        if (adVideoRenderTexture != null)
        {
            adVideoRenderTexture.Release();
            Destroy(adVideoRenderTexture);
            adVideoRenderTexture = null;
        }

        if (BreedingManager.Instance != null)
        {
            BreedingManager.Instance.OnChamberStateChanged -= OnChamberStateChanged;
            BreedingManager.Instance.OnBreedingComplete    -= OnBreedingComplete;
        }
        if (BuildingConstructionRuntime.HasInstance)
        {
            BuildingConstructionRuntime.Instance.OnConstructionStateChanged -= HandleTowerStateChanged;
            BuildingConstructionRuntime.Instance.OnBuildingConstructionCompleted -= HandleTowerConstructionCompleted;
        }
        SettlementClusterManager.OnBuildingClustersChanged -= HandleTowerStateChanged;
    }

    private void SubscribeEvents()
    {
        if (BreedingManager.Instance != null)
        {
            BreedingManager.Instance.OnChamberStateChanged -= OnChamberStateChanged;
            BreedingManager.Instance.OnChamberStateChanged += OnChamberStateChanged;
            BreedingManager.Instance.OnBreedingComplete    -= OnBreedingComplete;
            BreedingManager.Instance.OnBreedingComplete    += OnBreedingComplete;
        }
        if (BuildingConstructionRuntime.Instance != null)
        {
            BuildingConstructionRuntime.Instance.OnConstructionStateChanged -= HandleTowerStateChanged;
            BuildingConstructionRuntime.Instance.OnConstructionStateChanged += HandleTowerStateChanged;
            BuildingConstructionRuntime.Instance.OnBuildingConstructionCompleted -= HandleTowerConstructionCompleted;
            BuildingConstructionRuntime.Instance.OnBuildingConstructionCompleted += HandleTowerConstructionCompleted;
        }
        SettlementClusterManager.OnBuildingClustersChanged -= HandleTowerStateChanged;
        SettlementClusterManager.OnBuildingClustersChanged += HandleTowerStateChanged;
    }

    private void HandleTowerStateChanged()
    {
        if (!IsOpen) return;
        RefreshTowerHeader();
        if (IsFocusedTowerUnderConstruction())
        {
            if (speedUpDialog != null && speedUpDialog.activeSelf) speedUpDialog.SetActive(false);
            if (currentViewMode != 0)
            {
                ShowView(0);
            }
        }
        if (currentViewMode == 0) RefreshShelfView();
        if (towerUpgradeModal != null && towerUpgradeModal.activeSelf) RefreshTowerUpgradeModal();
    }

    private bool IsFocusedTowerUnderConstruction()
    {
        var tower = ResolveFocusedTowerCluster();
        return tower != null && tower.IsUnderConstruction;
    }

    private void ShowTowerUpgradeLockedNotice()
    {
        var tower = ResolveFocusedTowerCluster();
        string actionLabel = tower != null && tower.IsInitialConstruction ? "building" : "upgrading";
        GameDialogUI.ShowNotice(
            $"Breeding Tower is currently {actionLabel}. Existing incubations continue automatically, and controls unlock once complete.",
            title: "Tower Locked");
    }

    private void HandleTowerConstructionCompleted(BuildingConstructionRuntime.CompletionInfo info)
    {
        if (info.FunctionKind == BuildingFunctionKind.Breeding)
        {
            HandleTowerStateChanged();
        }
    }

    private void LoadSprites()
    {
        spShelfPanel        = LoadSpriteSafe("UI_Breeding/chambers_shelf");
        spBtnTapToBreed     = LoadSpriteSafe("UI_Breeding/btn_tap_to_breed");
        spSetupPanel        = LoadSpriteSafe("UI_Breeding/breeding_setup_panel");
        spBtnConfirmBreed   = LoadSpriteSafe("UI_Breeding/btn_confirm_breed");
        spBtnBack           = LoadSpriteSafe("UI_Breeding/btn_back");
        spBtnCloseX         = LoadSpriteSafe("UI_Breeding/btn_close_x");
        spProgressPanel     = LoadSpriteSafe("UI_Breeding/breeding_progress_panel");
        spBtnSpeedUp        = LoadSpriteSafe("UI_Breeding/btn_speed_up");
        spJarForeground     = LoadSpriteSafe("UI_Breeding/creation_lab_jar_fg");
        spIncubatorDome     = LoadSpriteSafe("UI_Breeding/breeding_incubator_dome");
        spLabCreationBadge  = LoadSpriteSafe("UI_Breeding/title_lab_creation");
        spBreedingEgg       = LoadSpriteSafe("UI_Breeding/breeding_egg");
        spBtnInfoHelp       = LoadSpriteSafe("UI_Breeding/btn_info_help");
    }

    private void Update()
    {
        if (!IsOpen) return;

        timerUpdateCounter += Time.unscaledDeltaTime;
        if (timerUpdateCounter >= 0.25f)
        {
            timerUpdateCounter = 0f;
            if (currentViewMode == 0) RefreshShelfTimers();
            else if (currentViewMode == 2) RefreshProgressView();
        }

        // Gentle rocking animation for egg inside shelf jars (View 0)
        if (currentViewMode == 0 && !isHatching)
        {
            for (int i = 0; i < 3; i++)
            {
                if (jarOffspringIcons[i] != null && jarOffspringIcons[i].gameObject.activeSelf)
                {
                    float wobble = Mathf.Sin(Time.unscaledTime * 3.5f + i * 1.3f) * 4.5f;
                    jarOffspringIcons[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, wobble);
                }
            }
        }

        // Gentle floating bobbing & wobble animation for egg inside incubation dome (View 2)
        if (currentViewMode == 2 && cardFloatingRect != null && !isHatching)
        {
            float bobbing = Mathf.Sin(Time.unscaledTime * 2.2f) * 4f;
            float wobble = Mathf.Sin(Time.unscaledTime * 3.5f) * 5f;
            cardFloatingRect.anchoredPosition = new Vector2(0f, 44f + bobbing);
            cardFloatingRect.localRotation = Quaternion.Euler(0f, 0f, wobble);
        }

        // Solid bold black for "Tap egg to hatch!" instruction texts
        Color guideColor = Color.black;
        if (progressHatchGuideText != null && progressHatchGuideText.gameObject.activeSelf)
        {
            progressHatchGuideText.color = guideColor;
        }
        for (int i = 0; i < 3; i++)
        {
            if (jarHatchGuideTexts[i] != null && jarHatchGuideTexts[i].gameObject.activeSelf)
            {
                jarHatchGuideTexts[i].color = guideColor;
            }
        }
    }

    // ─── Public Control ──────────────────────────────────────────────────────
    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    public void Open()
    {
        focusedTowerHex = null;
        OpenInternal();
    }

    public void OpenForTower(HexCoordinates hex)
    {
        focusedTowerHex = hex;
        OpenInternal();
    }

    private void OpenInternal()
    {
        if (FeatureUnlockRuntime.HasInstance &&
            (FeatureUnlockRuntime.Instance.IsUnlockSequenceActive || !FeatureUnlockRuntime.Instance.IsUnlocked(GameFeatureId.CreationLab)))
        {
            return;
        }
        if (window == null) BuildUI();

        transform.SetAsLastSibling();
        window.SetActive(true);
        EconomyHUD.BringWindowToFront(window);
        GameAudioManager.Instance?.PlayClick();

        if (towerUpgradeModal != null && towerUpgradeModal.activeSelf) towerUpgradeModal.SetActive(false);
        ShowView(0);
        RefreshShelfView();
    }

    public void Close()
    {
        // Đóng panel khi đang chờ quảng cáo: xử lý như bấm X (hỏi vé lần cuối, cất vé); chưa có vé thì bỏ yêu cầu xin vé
        if (adOverlay != null && adOverlay.activeSelf) OnAdCancelled();
        else if (adTicketId == null && adRoutine != null) { StopCoroutine(adRoutine); adRoutine = null; }
        if (infoNoticeObj != null && infoNoticeObj.activeSelf) ShowInfoNotice(false);
        if (congratsPopup != null && congratsPopup.activeSelf) congratsPopup.SetActive(false);
        if (speedUpDialog != null && speedUpDialog.activeSelf) speedUpDialog.SetActive(false);
        if (towerUpgradeModal != null && towerUpgradeModal.activeSelf) towerUpgradeModal.SetActive(false);

        if (window != null && window.activeSelf)
        {
            window.SetActive(false);
            EconomyHUD.MarkWindowClosed();
            GameAudioManager.Instance?.PlayClick();
        }
    }

    public void ShowView(int viewIndex)
    {
        currentViewMode = viewIndex;
        if (infoNoticeObj != null && infoNoticeObj.activeSelf) ShowInfoNotice(false);
        if (viewShelf != null)    viewShelf.SetActive(viewIndex == 0);
        if (viewSetup != null)    viewSetup.SetActive(viewIndex == 1);
        if (viewProgress != null) viewProgress.SetActive(viewIndex == 2);

        if (viewIndex == 0) RefreshShelfView();
        else if (viewIndex == 1) RefreshSetupView();
        else if (viewIndex == 2) RefreshProgressView();
    }

    // ─── UI Builder ──────────────────────────────────────────────────────────
    private void BuildUI()
    {
        if (window != null) return;

        // Root Window
        RectTransform winRect = EconomyHUD.CreateRect("CreationLab_Window", transform);
        EconomyHUD.Stretch(winRect);
        window = winRect.gameObject;
        EconomyHUD.RegisterWindow(window, Close);

        // Backdrop Dimmer
        RectTransform backdropRect = EconomyHUD.CreateRect("Backdrop", winRect);
        EconomyHUD.Stretch(backdropRect);
        Image backdrop = backdropRect.gameObject.AddComponent<Image>();
        backdrop.color = DimmerColor;
        Button backdropBtn = backdropRect.gameObject.AddComponent<Button>();
        backdropBtn.transition = Selectable.Transition.None;
        backdropBtn.onClick.AddListener(Close);

        // Main Center Panel (890 x 478 - matching exact cropped panel dimensions)
        panelRoot = EconomyHUD.CreateRect("PanelRoot", winRect);
        panelRoot.anchorMin = panelRoot.anchorMax = panelRoot.pivot = new Vector2(0.5f, 0.5f);
        panelRoot.sizeDelta = new Vector2(890f, 478f);
        panelRoot.anchoredPosition = Vector2.zero;

        // Build 3 Views
        BuildShelfView(panelRoot);
        BuildSetupView(panelRoot);
        BuildProgressView(panelRoot);
        BuildSpeedUpDialog(winRect);
        BuildAdOverlay(winRect);
        BuildTowerUpgradeModal(winRect);
        BuildCongratsPopup(winRect);

        // Burst flash overlay for egg hatching
        RectTransform flashRect = EconomyHUD.CreateRect("FlashOverlay", winRect);
        EconomyHUD.Stretch(flashRect);
        flashOverlay = flashRect.gameObject.AddComponent<Image>();
        flashOverlay.color = new Color(1f, 1f, 1f, 0f);
        flashOverlay.raycastTarget = false;
        flashOverlay.gameObject.SetActive(false);

        window.SetActive(false);
    }

    // Vector-drawn title badge used only when the pre-rendered badge sprite is missing.
    private void BuildFallbackLabBadge(RectTransform root)
    {
        var labBadgeSurface = LumiWorldUITheme.CreateVectorSurface(
            root, "Badge_LabCreation",
            LumiWorldUITheme.Text, new Color(0.14f, 0.12f, 0.10f, 1f),
            radius: 19f, borderThickness: 1.2f, shadowDepth: 2f, shadowAlpha: 0.16f, fullCapsule: true, raycastTarget: false);
        RectTransform badgeRect = labBadgeSurface.rectTransform;
        badgeRect.anchorMin = badgeRect.anchorMax = badgeRect.pivot = new Vector2(0.5f, 0.5f);
        badgeRect.anchoredPosition = new Vector2(-316f, 205f);
        badgeRect.sizeDelta = new Vector2(194f, 38f);

        GameObject labContentObj = new GameObject("Content", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        labContentObj.transform.SetParent(badgeRect, false);
        RectTransform labContentRt = labContentObj.GetComponent<RectTransform>();
        EconomyHUD.Stretch(labContentRt);
        labContentRt.offsetMin = new Vector2(16f, 0f);
        labContentRt.offsetMax = new Vector2(-16f, 0f);
        var labHlg = labContentObj.GetComponent<HorizontalLayoutGroup>();
        labHlg.childAlignment = TextAnchor.MiddleCenter;
        labHlg.spacing = 9f;
        labHlg.childControlWidth = false;
        labHlg.childControlHeight = false;

        GameObject labIcObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        labIcObj.transform.SetParent(labContentRt, false);
        labIcObj.GetComponent<RectTransform>().sizeDelta = new Vector2(16f, 22f);
        Image labIcImg = labIcObj.GetComponent<Image>();
        labIcImg.sprite = LoadSpriteSafe("UI_Breeding/icon_lab_tube") ?? LumiWorldUITheme.Glyph("G-08");
        labIcImg.preserveAspect = true;
        labIcImg.color = Color.white;
        labIcImg.raycastTarget = false;

        TextMeshProUGUI labLbl = LumiWorldUITheme.CreateLabel(
            labContentRt, "Label", "LAB CREATION", 13.5f, Color.white, headingFont: true, align: TextAlignmentOptions.Center);
        labLbl.rectTransform.sizeDelta = new Vector2(124f, 24f);
        labLbl.textWrappingMode = TextWrappingModes.NoWrap;
        labLbl.raycastTarget = false;
    }

    // ─────────────────────── View 0: Shelf Overview ──────────────────────────
    private void BuildShelfView(RectTransform parent)
    {
        RectTransform root = EconomyHUD.CreateRect("View_Shelf", parent);
        EconomyHUD.Stretch(root);
        viewShelf = root.gameObject;

        shelfBgImage = root.gameObject.AddComponent<Image>();
        if (spShelfPanel != null)
        {
            shelfBgImage.sprite = spShelfPanel;
            shelfBgImage.preserveAspect = true;
        }

        // Close button 'X' lifted to outer top-right corner (+436, +240) so top header stays balanced
        RectTransform closeRect = EconomyHUD.CreateRect("Btn_Close", root);
        closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = new Vector2(0.5f, 0.5f);
        closeRect.anchoredPosition = new Vector2(436f, 240f);
        closeRect.sizeDelta = new Vector2(40f, 40f);
        btnCloseShelf = closeRect.gameObject.AddComponent<Button>();
        Image closeImg = closeRect.gameObject.AddComponent<Image>();
        if (spBtnCloseX != null)
        {
            closeImg.sprite = spBtnCloseX;
            closeImg.preserveAspect = true;
        }
        AddButtonFeedback(btnCloseShelf);
        btnCloseShelf.onClick.AddListener(Close);

        // Title Badge "LAB CREATION" aligned symmetrically at top left (-316, +205)
        Sprite labBadgeSprite = LoadSpriteSafe("UI_Breeding/lab_creation_badge");
        if (labBadgeSprite != null)
        {
            // Pre-rendered badge art (tube icon + outlined title) keeps its own aspect ratio.
            GameObject badgeObj = new GameObject("Badge_LabCreation", typeof(RectTransform), typeof(Image));
            badgeObj.transform.SetParent(root, false);
            RectTransform artRect = badgeObj.GetComponent<RectTransform>();
            artRect.anchorMin = artRect.anchorMax = artRect.pivot = new Vector2(0.5f, 0.5f);
            artRect.anchoredPosition = new Vector2(-316f, 205f);
            float badgeHeight = 46f;
            float aspect = labBadgeSprite.rect.height > 0f ? labBadgeSprite.rect.width / labBadgeSprite.rect.height : 4f;
            artRect.sizeDelta = new Vector2(badgeHeight * aspect, badgeHeight);
            Image artImg = badgeObj.GetComponent<Image>();
            artImg.sprite = labBadgeSprite;
            artImg.preserveAspect = true;
            artImg.raycastTarget = false;
        }
        else
        {
            BuildFallbackLabBadge(root);
        }

        // Breeding Tower Level + Upgrade Bar cleanly balanced across top center/right (+72, +205)
        BuildTowerHeaderBar(root);

        // 3 Glass Jars: Widened slightly to 258 x 258, perfectly balanced across the wooden table
        // Spaced at -266, 0, +266 with equal gap between rims
        Vector2[] jarPositions = new Vector2[] {
            new Vector2(-266f, 24f),
            new Vector2(0f, 24f),
            new Vector2(266f, 24f)
        };

        for (int i = 0; i < 3; i++)
        {
            int chamberIdx = i;
            RectTransform jarRect = EconomyHUD.CreateRect($"Jar_{i}", root);
            jarRect.anchorMin = jarRect.anchorMax = jarRect.pivot = new Vector2(0.5f, 0.5f);
            jarRect.anchoredPosition = jarPositions[i];
            jarRect.sizeDelta = new Vector2(258f, 258f);

            // ─── Layer 1 (BEHIND GLASS): Breeding Egg when incubating/busy ───
            // Sized 132 x 165 to fill the glass jar bulb, centered at Y = 6f
            RectTransform cardHolderRect = EconomyHUD.CreateRect("EggHolder_BehindGlass", jarRect);
            cardHolderRect.anchorMin = cardHolderRect.anchorMax = cardHolderRect.pivot = new Vector2(0.5f, 0.5f);
            cardHolderRect.anchoredPosition = new Vector2(0f, 6f);
            cardHolderRect.sizeDelta = new Vector2(132f, 165f);

            jarOffspringIcons[i] = cardHolderRect.gameObject.AddComponent<Image>();
            jarOffspringIcons[i].preserveAspect = true;
            if (spBreedingEgg != null) jarOffspringIcons[i].sprite = spBreedingEgg;
            jarOffspringIcons[i].gameObject.SetActive(false);

            // ─── Layer 2 (FRONT GLASS): Jar Chamber Glass + Rim + Specular Reflections ───
            // Rendered ON TOP of the creature card so the card visibly sits inside the chamber
            RectTransform glassRect = EconomyHUD.CreateRect("JarGlassForeground", jarRect);
            EconomyHUD.Stretch(glassRect);
            Image glassImg = glassRect.gameObject.AddComponent<Image>();
            if (spJarForeground != null)
            {
                glassImg.sprite = spJarForeground;
                glassImg.preserveAspect = true;
            }
            glassImg.raycastTarget = false; // Never block UI clicks

            // ─── Layer 3 (INTERACTION & CONTROLS ON TOP OF GLASS) ─────────────
            // Empty state node: Button "Tap to breed" centered inside the enlarged glass bulb
            RectTransform emptyNode = EconomyHUD.CreateRect("EmptyNode", jarRect);
            EconomyHUD.Stretch(emptyNode);
            jarEmptyNodes[i] = emptyNode.gameObject;

            RectTransform tapBtnRect = EconomyHUD.CreateRect("Btn_TapToBreed", emptyNode);
            tapBtnRect.anchorMin = tapBtnRect.anchorMax = tapBtnRect.pivot = new Vector2(0.5f, 0.5f);
            tapBtnRect.anchoredPosition = new Vector2(0f, -4f);
            tapBtnRect.sizeDelta = new Vector2(102f, 84f);

            jarTapButtons[i] = tapBtnRect.gameObject.AddComponent<Button>();

            if (spBtnTapToBreed != null)
            {
                Image tapImg = tapBtnRect.gameObject.AddComponent<Image>();
                tapImg.sprite = spBtnTapToBreed;
                tapImg.preserveAspect = true;
                jarTapButtons[i].targetGraphic = tapImg;
            }
            else
            {
                // Procedural fallback with exact 1:1 circle
                RectTransform circleRect = EconomyHUD.CreateRect("CircleNode", tapBtnRect);
                circleRect.anchorMin = circleRect.anchorMax = circleRect.pivot = new Vector2(0.5f, 0.5f);
                circleRect.anchoredPosition = new Vector2(0f, 14f);
                circleRect.sizeDelta = new Vector2(56f, 56f);
                Image circleImg = circleRect.gameObject.AddComponent<Image>();
                circleImg.sprite = LumiWorldUITheme.GetCapsuleSprite(56);
                circleImg.color = new Color(0.35f, 0.30f, 0.27f, 1f);

                TextMeshProUGUI plusText = EconomyHUD.CreateText("PlusGlyph", circleRect, 30f, new Color(0.95f, 0.91f, 0.85f, 1f), TextAlignmentOptions.Center);
                plusText.rectTransform.anchorMin = plusText.rectTransform.anchorMax = plusText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                plusText.rectTransform.anchoredPosition = new Vector2(0f, 2f);
                plusText.rectTransform.sizeDelta = new Vector2(36f, 36f);
                plusText.fontStyle = FontStyles.Bold;
                plusText.text = "+";

                TextMeshProUGUI tapLbl = EconomyHUD.CreateText("TapLabel", tapBtnRect, 13f, new Color(0.28f, 0.22f, 0.18f, 1f), TextAlignmentOptions.Center);
                tapLbl.rectTransform.anchorMin = tapLbl.rectTransform.anchorMax = tapLbl.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                tapLbl.rectTransform.anchoredPosition = new Vector2(0f, -24f);
                tapLbl.rectTransform.sizeDelta = new Vector2(110f, 24f);
                tapLbl.text = "<b>Tap to breed</b>";

                jarTapButtons[i].targetGraphic = circleImg;
            }

            AddButtonFeedback(jarTapButtons[i]);
            jarTapButtons[i].onClick.AddListener(() => OnTapChamberEmpty(chamberIdx));

            // Busy state node: Controls placed ON TOP of glass so nothing is ever obscured!
            RectTransform busyNode = EconomyHUD.CreateRect("BusyNode", jarRect);
            EconomyHUD.Stretch(busyNode);
            jarBusyNodes[i] = busyNode.gameObject;
            busyNode.gameObject.SetActive(false);

            // Clickable area to open chamber progress or claim
            RectTransform busyBtnRect = EconomyHUD.CreateRect("Btn_BusyClick", busyNode);
            busyBtnRect.anchorMin = busyBtnRect.anchorMax = busyBtnRect.pivot = new Vector2(0.5f, 0.5f);
            busyBtnRect.anchoredPosition = new Vector2(0f, -2f);
            busyBtnRect.sizeDelta = new Vector2(160f, 160f);
            jarBusyButtons[i] = busyBtnRect.gameObject.AddComponent<Button>();
            jarBusyButtons[i].transition = Selectable.Transition.None;
            Image busyHitImg = busyBtnRect.gameObject.AddComponent<Image>();
            busyHitImg.color = Color.clear; // Invisible raycast target
            AddButtonFeedback(jarBusyButtons[i]);
            jarBusyButtons[i].onClick.AddListener(() => OnTapChamberBusy(chamberIdx));

            // Mini progress bar in lower liquid area (Y = -54f)
            RectTransform pBarRect = EconomyHUD.CreateRect("MiniBar", busyNode);
            pBarRect.anchorMin = pBarRect.anchorMax = pBarRect.pivot = new Vector2(0.5f, 0.5f);
            pBarRect.anchoredPosition = new Vector2(0f, -54f);
            pBarRect.sizeDelta = new Vector2(104f, 10f);

            Image pBarBg = pBarRect.gameObject.AddComponent<Image>();
            pBarBg.color = new Color(0.2f, 0.2f, 0.2f, 0.75f);

            RectTransform fillRect = EconomyHUD.CreateRect("Fill", pBarRect);
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(1f, 1f);
            fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
            Image fillImg = fillRect.gameObject.AddComponent<Image>();
            fillImg.color = GreenSuccess;

            Slider sld = pBarRect.gameObject.AddComponent<Slider>();
            sld.fillRect = fillRect;
            sld.minValue = 0f;
            sld.maxValue = 1f;
            sld.value = 0.5f;
            jarProgressSliders[i] = sld;

            // Time label below bar (Y = -68f)
            jarTimeLabels[i] = EconomyHUD.CreateText("TimeLbl", busyNode, 11f, Color.white, TextAlignmentOptions.Center);
            jarTimeLabels[i].rectTransform.anchorMin = jarTimeLabels[i].rectTransform.anchorMax = jarTimeLabels[i].rectTransform.pivot = new Vector2(0.5f, 0.5f);
            jarTimeLabels[i].rectTransform.anchoredPosition = new Vector2(0f, -68f);
            jarTimeLabels[i].rectTransform.sizeDelta = new Vector2(120f, 16f);
            jarTimeLabels[i].text = "<b>02h 15m</b>";

            // Speed Up button: Placed above top rim of jar at Y = +130f (clean floating gap, does not touch jar or panel top)
            RectTransform shelfSpeedUpRect = EconomyHUD.CreateRect("Btn_ShelfSpeedUp", busyNode);
            shelfSpeedUpRect.anchorMin = shelfSpeedUpRect.anchorMax = shelfSpeedUpRect.pivot = new Vector2(0.5f, 0.5f);
            shelfSpeedUpRect.anchoredPosition = new Vector2(0f, 130f);
            shelfSpeedUpRect.sizeDelta = new Vector2(112f, 28f);

            jarSpeedUpButtons[i] = shelfSpeedUpRect.gameObject.AddComponent<Button>();
            Image shelfSpeedUpBg = shelfSpeedUpRect.gameObject.AddComponent<Image>();
            shelfSpeedUpBg.sprite = LumiWorldUITheme.GetCapsuleSprite(28);
            shelfSpeedUpBg.type = Image.Type.Sliced;
            shelfSpeedUpBg.color = new Color(0.85f, 0.45f, 0.15f, 1f);

            TextMeshProUGUI shelfSpeedUpLbl = EconomyHUD.CreateText("Lbl", shelfSpeedUpRect, 12f, Color.white, TextAlignmentOptions.Center);
            EconomyHUD.Stretch(shelfSpeedUpLbl.rectTransform);
            shelfSpeedUpLbl.text = "<b>Speed Up</b>";

            AddButtonFeedback(jarSpeedUpButtons[i]);
            jarSpeedUpButtons[i].onClick.AddListener(() =>
            {
                activeChamberIndex = chamberIdx;
                OnSpeedUpClicked();
            });

            // Hatch Guide Instruction Text ("Tap egg to hatch!"): Placed BELOW jar pedestal at Y = -122f onto tabletop, bold black
            RectTransform guideRect = EconomyHUD.CreateRect("HatchGuideNode", busyNode);
            guideRect.anchorMin = guideRect.anchorMax = guideRect.pivot = new Vector2(0.5f, 0.5f);
            guideRect.anchoredPosition = new Vector2(0f, -122f);
            guideRect.sizeDelta = new Vector2(170f, 26f);

            jarHatchGuideTexts[i] = EconomyHUD.CreateText("HatchGuideLbl", guideRect, 13f, Color.black, TextAlignmentOptions.Center);
            EconomyHUD.Stretch(jarHatchGuideTexts[i].rectTransform);
            jarHatchGuideTexts[i].fontStyle = FontStyles.Bold;
            jarHatchGuideTexts[i].text = "<b>Tap egg to hatch!</b>";

            Button guideBtn = guideRect.gameObject.AddComponent<Button>();
            guideBtn.transition = Selectable.Transition.None;
            guideBtn.onClick.AddListener(() =>
            {
                activeChamberIndex = chamberIdx;
                TriggerHatchSequence(chamberIdx, fromProgressView: false);
            });
            jarHatchGuideTexts[i].gameObject.SetActive(false);

            // Locked chamber overlay (Tower Level gate)
            RectTransform lockedNode = EconomyHUD.CreateRect("LockedNode", jarRect);
            EconomyHUD.Stretch(lockedNode);
            jarLockedNodes[i] = lockedNode.gameObject;

            RectTransform lockBadgeRect = EconomyHUD.CreateRect("LockBadge", lockedNode);
            lockBadgeRect.anchorMin = lockBadgeRect.anchorMax = lockBadgeRect.pivot = new Vector2(0.5f, 0.5f);
            lockBadgeRect.anchoredPosition = new Vector2(0f, 10f);
            lockBadgeRect.sizeDelta = new Vector2(46f, 46f);
            Image lockCircleImg = lockBadgeRect.gameObject.AddComponent<Image>();
            lockCircleImg.sprite = LumiWorldUITheme.GetCapsuleSprite(46);
            lockCircleImg.color = new Color(0.24f, 0.21f, 0.18f, 0.85f);
            lockCircleImg.raycastTarget = false;

            RectTransform lockIconRect = EconomyHUD.CreateRect("LockIcon", lockBadgeRect);
            lockIconRect.anchorMin = lockIconRect.anchorMax = lockIconRect.pivot = new Vector2(0.5f, 0.5f);
            lockIconRect.sizeDelta = new Vector2(22f, 22f);
            Image lockGlyph = lockIconRect.gameObject.AddComponent<Image>();
            lockGlyph.sprite = LumiWorldUITheme.Glyph("Lock");
            lockGlyph.preserveAspect = true;
            lockGlyph.color = Color.white;
            lockGlyph.raycastTarget = false;

            jarLockedTexts[i] = EconomyHUD.CreateText("LockLabel", lockedNode, 12.5f, new Color(0.22f, 0.18f, 0.15f, 1f), TextAlignmentOptions.Center);
            jarLockedTexts[i].rectTransform.anchorMin = jarLockedTexts[i].rectTransform.anchorMax = jarLockedTexts[i].rectTransform.pivot = new Vector2(0.5f, 0.5f);
            jarLockedTexts[i].rectTransform.anchoredPosition = new Vector2(0f, -34f);
            jarLockedTexts[i].rectTransform.sizeDelta = new Vector2(150f, 38f);
            jarLockedTexts[i].fontStyle = FontStyles.Bold;
            jarLockedTexts[i].text = $"Unlocks at\nTower Lv. {BuildingRules.GetRequiredLevelForBreedingChamber(i)}";

            int unlockGemCost = BreedingManager.GetChamberUnlockGemCost(i);
            if (unlockGemCost > 0)
            {
                RectTransform unlockBtnRect = EconomyHUD.CreateRect("Btn_UnlockChamberGems", lockedNode);
                unlockBtnRect.anchorMin = unlockBtnRect.anchorMax = unlockBtnRect.pivot = new Vector2(0.5f, 0.5f);
                unlockBtnRect.anchoredPosition = new Vector2(0f, -74f);
                unlockBtnRect.sizeDelta = new Vector2(128f, 30f);

                jarUnlockGemButtons[i] = unlockBtnRect.gameObject.AddComponent<Button>();
                Image unlockBg = unlockBtnRect.gameObject.AddComponent<Image>();
                unlockBg.sprite = LumiWorldUITheme.GetCapsuleSprite(30);
                unlockBg.type = Image.Type.Sliced;
                unlockBg.color = new Color(0.46f, 0.22f, 0.76f, 1f);

                RectTransform gemIcRt = EconomyHUD.CreateRect("GemIcon", unlockBtnRect);
                gemIcRt.anchorMin = gemIcRt.anchorMax = gemIcRt.pivot = new Vector2(0f, 0.5f);
                gemIcRt.anchoredPosition = new Vector2(10f, 0f);
                gemIcRt.sizeDelta = new Vector2(16f, 16f);
                Image gemIcImg = gemIcRt.gameObject.AddComponent<Image>();
                gemIcImg.sprite = GemTopupUI.GemSprite ?? GetOrCreateGemIcon();
                gemIcImg.preserveAspect = true;
                gemIcImg.raycastTarget = false;

                TextMeshProUGUI unlockLbl = EconomyHUD.CreateText("Lbl", unlockBtnRect, 11.5f, Color.white, TextAlignmentOptions.Center);
                EconomyHUD.Stretch(unlockLbl.rectTransform);
                unlockLbl.margin = new Vector4(16f, 0f, 4f, 0f);
                unlockLbl.text = $"<b>Unlock {unlockGemCost}</b>";

                AddButtonFeedback(jarUnlockGemButtons[i]);
                jarUnlockGemButtons[i].onClick.AddListener(() => OnUnlockChamberWithGems(chamberIdx));
            }

            lockedNode.gameObject.SetActive(false);
        }
    }

    private void BuildTowerHeaderBar(RectTransform parent)
    {
        RectTransform barRect = EconomyHUD.CreateRect("TowerHeaderBar", parent);
        barRect.anchorMin = barRect.anchorMax = barRect.pivot = new Vector2(0.5f, 0.5f);
        barRect.anchoredPosition = new Vector2(0f, 205f);
        barRect.sizeDelta = new Vector2(826f, 38f);
        towerHeaderBar = barRect.gameObject;

        // Center Level Pill (dead-centered above middle chamber)
        var statusSurface = LumiWorldUITheme.CreateVectorSurface(
            barRect, "TowerStatusPill", LumiWorldUITheme.Slot, LumiWorldUITheme.Edge,
            radius: 19f, borderThickness: 1.4f, shadowDepth: 2f, shadowAlpha: 0.14f, fullCapsule: true, raycastTarget: false);
        RectTransform statusRt = statusSurface.rectTransform;
        statusRt.anchorMin = new Vector2(0.5f, 0.5f);
        statusRt.anchorMax = new Vector2(0.5f, 0.5f);
        statusRt.pivot = new Vector2(0.5f, 0.5f);
        statusRt.anchoredPosition = Vector2.zero;
        statusRt.sizeDelta = new Vector2(180f, 38f);

        towerLevelStatusText = EconomyHUD.CreateText("Label", statusRt, 14f, TextDark, TextAlignmentOptions.Center);
        EconomyHUD.Stretch(towerLevelStatusText.rectTransform);
        towerLevelStatusText.rectTransform.offsetMin = new Vector2(14f, 0f);
        towerLevelStatusText.rectTransform.offsetMax = new Vector2(-14f, 0f);
        towerLevelStatusText.fontStyle = FontStyles.Bold;
        towerLevelStatusText.text = "Tower Lv. 1 / 5";

        Button upgBtn = LumiWorldUITheme.CreateVectorPillButton(
            barRect, "Btn_TowerUpgrade", "Upgrade Lv. 2", null, primary: true, fontSize: 13.5f,
            onClick: OpenTowerUpgradeModal, out btnTowerUpgradeBg, out _, out btnTowerUpgradeText, radius: 19f, fullCapsule: true);
        btnTowerUpgrade = upgBtn;
        upgBtn.gameObject.AddComponent<DialogButtonJuice>();
        RectTransform upgRt = upgBtn.GetComponent<RectTransform>();
        upgRt.anchorMin = new Vector2(1f, 0.5f);
        upgRt.anchorMax = new Vector2(1f, 0.5f);
        upgRt.pivot = new Vector2(1f, 0.5f);
        upgRt.anchoredPosition = Vector2.zero;
        upgRt.sizeDelta = new Vector2(184f, 38f);
    }

    private void BuildTowerUpgradeModal(RectTransform winRect)
    {
        RectTransform overlayRect = EconomyHUD.CreateRect("TowerUpgradeOverlay", winRect);
        EconomyHUD.Stretch(overlayRect);
        towerUpgradeModal = overlayRect.gameObject;

        Image dim = overlayRect.gameObject.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.52f);
        Button dimBtn = overlayRect.gameObject.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.onClick.AddListener(CloseTowerUpgradeModal);

        var cardSurface = LumiWorldUITheme.CreateVectorSurface(
            overlayRect, "TowerUpgradeCard", LumiWorldUITheme.Window, LumiWorldUITheme.Edge,
            radius: 24f, borderThickness: 1.8f, shadowDepth: 12f, shadowAlpha: 0.28f, fullCapsule: false, raycastTarget: true);
        RectTransform cardRect = cardSurface.rectTransform;
        upgradeModalCardRect = cardRect;
        cardRect.anchorMin = cardRect.anchorMax = cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(468f, 434f);

        TextMeshProUGUI title = LumiWorldUITheme.CreateLabel(cardRect, "Title", "Upgrade Breeding Tower", 21f, LumiWorldUITheme.Text, headingFont: true);
        title.rectTransform.anchorMin = title.rectTransform.anchorMax = title.rectTransform.pivot = new Vector2(0.5f, 1f);
        title.rectTransform.anchoredPosition = new Vector2(0f, -20f);
        title.rectTransform.sizeDelta = new Vector2(420f, 30f);

        // Subtitle row: Lv. X [Vector Arrow] Lv. Y
        GameObject subRowObj = new GameObject("SubtitleRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        subRowObj.transform.SetParent(cardRect, false);
        RectTransform subRowRt = subRowObj.GetComponent<RectTransform>();
        subRowRt.anchorMin = subRowRt.anchorMax = subRowRt.pivot = new Vector2(0.5f, 1f);
        subRowRt.anchoredPosition = new Vector2(0f, -52f);
        subRowRt.sizeDelta = new Vector2(420f, 24f);
        var subHlg = subRowObj.GetComponent<HorizontalLayoutGroup>();
        subHlg.spacing = 8f;
        subHlg.childAlignment = TextAnchor.MiddleCenter;
        subHlg.childControlWidth = true;
        subHlg.childControlHeight = false;
        subHlg.childForceExpandWidth = false;

        upgradeModalFromLevelText = LumiWorldUITheme.CreateLabel(subRowRt, "FromLv", "Lv. 1", 15.5f, LumiWorldUITheme.Text, headingFont: true);
        upgradeModalFromLevelText.rectTransform.sizeDelta = new Vector2(48f, 24f);
        upgradeModalFromLevelText.alignment = TextAlignmentOptions.Center;

        GameObject subArrowObj = new GameObject("Arrow", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        subArrowObj.transform.SetParent(subRowRt, false);
        subArrowObj.GetComponent<RectTransform>().sizeDelta = new Vector2(18f, 16f);
        var subArrowLe = subArrowObj.GetComponent<LayoutElement>();
        subArrowLe.minWidth = 18f;
        subArrowLe.preferredWidth = 18f;
        subArrowLe.minHeight = 16f;
        subArrowLe.preferredHeight = 16f;
        Image subArrowImg = subArrowObj.GetComponent<Image>();
        subArrowImg.sprite = LumiWorldUITheme.GetRightArrowSprite();
        subArrowImg.color = LumiWorldUITheme.Success;
        subArrowImg.preserveAspect = true;
        subArrowImg.raycastTarget = false;

        upgradeModalToLevelText = LumiWorldUITheme.CreateLabel(subRowRt, "ToLv", "Lv. 2", 15.5f, LumiWorldUITheme.Success, headingFont: true);
        upgradeModalToLevelText.rectTransform.sizeDelta = new Vector2(48f, 24f);
        upgradeModalToLevelText.alignment = TextAlignmentOptions.Center;

        // Benefits box with real vector arrows between old & new values
        var perksBox = LumiWorldUITheme.CreateVectorSurface(
            cardRect, "PerksBox", LumiWorldUITheme.Surface, LumiWorldUITheme.Edge,
            radius: 14f, borderThickness: 1.2f, shadowDepth: 0f, shadowAlpha: 0f, fullCapsule: false, raycastTarget: false);
        perksBox.rectTransform.anchorMin = perksBox.rectTransform.anchorMax = perksBox.rectTransform.pivot = new Vector2(0.5f, 1f);
        perksBox.rectTransform.anchoredPosition = new Vector2(0f, -84f);
        perksBox.rectTransform.sizeDelta = new Vector2(420f, 84f);

        GameObject perksColObj = new GameObject("PerksList", typeof(RectTransform), typeof(VerticalLayoutGroup));
        perksColObj.transform.SetParent(perksBox.transform, false);
        RectTransform perksColRt = perksColObj.GetComponent<RectTransform>();
        EconomyHUD.Stretch(perksColRt);
        perksColRt.offsetMin = new Vector2(18f, 12f);
        perksColRt.offsetMax = new Vector2(-18f, -12f);
        var perksVlg = perksColObj.GetComponent<VerticalLayoutGroup>();
        perksVlg.spacing = 8f;
        perksVlg.childAlignment = TextAnchor.MiddleLeft;
        perksVlg.childControlWidth = true;
        perksVlg.childControlHeight = false;
        perksVlg.childForceExpandWidth = true;
        perksVlg.childForceExpandHeight = false;

        BuildUpgradePerkRow(perksColRt, "ChambersRow", out upgradeModalChambersBeforeText, out upgradeModalChambersArrowImg, out upgradeModalChambersAfterText);
        BuildUpgradePerkRow(perksColRt, "DurationRow", out upgradeModalSpeedBeforeText, out upgradeModalSpeedArrowImg, out upgradeModalSpeedAfterText);

        // Materials label + time
        TextMeshProUGUI reqHdr = LumiWorldUITheme.CreateLabel(
            cardRect, "ReqHeader", "Required Resources", 13.5f, LumiWorldUITheme.Muted, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        reqHdr.rectTransform.anchorMin = reqHdr.rectTransform.anchorMax = reqHdr.rectTransform.pivot = new Vector2(0f, 1f);
        reqHdr.rectTransform.anchoredPosition = new Vector2(24f, -180f);
        reqHdr.rectTransform.sizeDelta = new Vector2(210f, 22f);

        upgradeModalTimeText = LumiWorldUITheme.CreateLabel(
            cardRect, "BuildTime", "Time: 45s", 13.5f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineRight);
        upgradeModalTimeText.rectTransform.anchorMin = upgradeModalTimeText.rectTransform.anchorMax = upgradeModalTimeText.rectTransform.pivot = new Vector2(1f, 1f);
        upgradeModalTimeText.rectTransform.anchoredPosition = new Vector2(-24f, -180f);
        upgradeModalTimeText.rectTransform.sizeDelta = new Vector2(180f, 22f);

        // Cost container (resized dynamically in RefreshTowerUpgradeModal so rows never overflow!)
        var costBox = LumiWorldUITheme.CreateVectorSurface(
            cardRect, "CostBox", LumiWorldUITheme.Inset, LumiWorldUITheme.Edge,
            radius: 14f, borderThickness: 1f, shadowDepth: 0f, shadowAlpha: 0f, fullCapsule: false, raycastTarget: false);
        upgradeModalCostBoxRect = costBox.rectTransform;
        upgradeModalCostBoxRect.anchorMin = upgradeModalCostBoxRect.anchorMax = upgradeModalCostBoxRect.pivot = new Vector2(0.5f, 1f);
        upgradeModalCostBoxRect.anchoredPosition = new Vector2(0f, -208f);
        upgradeModalCostBoxRect.sizeDelta = new Vector2(420f, 128f);

        GameObject listGo = new GameObject("CostList", typeof(RectTransform), typeof(VerticalLayoutGroup));
        listGo.transform.SetParent(costBox.transform, false);
        upgradeModalCostList = listGo.GetComponent<RectTransform>();
        EconomyHUD.Stretch(upgradeModalCostList);
        upgradeModalCostList.offsetMin = new Vector2(16f, 10f);
        upgradeModalCostList.offsetMax = new Vector2(-16f, -10f);
        var vlg = listGo.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 6f;
        vlg.childAlignment = TextAnchor.UpperLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        upgradeModalErrorText = LumiWorldUITheme.CreateLabel(
            cardRect, "ErrorLabel", "", 12.5f, LumiWorldUITheme.Error, headingFont: true, align: TextAlignmentOptions.Center);
        upgradeModalErrorText.rectTransform.anchorMin = upgradeModalErrorText.rectTransform.anchorMax = upgradeModalErrorText.rectTransform.pivot = new Vector2(0.5f, 0f);
        upgradeModalErrorText.rectTransform.anchoredPosition = new Vector2(0f, 66f);
        upgradeModalErrorText.rectTransform.sizeDelta = new Vector2(420f, 20f);

        Button cancelBtn = LumiWorldUITheme.CreateVectorPillButton(
            cardRect, "Btn_Cancel", "Cancel", null, primary: false, fontSize: 14.5f,
            onClick: CloseTowerUpgradeModal, out _, out _, out _, radius: 19f, fullCapsule: true);
        cancelBtn.gameObject.AddComponent<DialogButtonJuice>();
        RectTransform cbRt = cancelBtn.GetComponent<RectTransform>();
        cbRt.anchorMin = cbRt.anchorMax = cbRt.pivot = new Vector2(0f, 0f);
        cbRt.anchoredPosition = new Vector2(24f, 20f);
        cbRt.sizeDelta = new Vector2(192f, 40f);

        btnConfirmTowerUpgrade = LumiWorldUITheme.CreateVectorPillButton(
            cardRect, "Btn_Confirm", "Start Upgrade", null, primary: true, fontSize: 14.5f,
            onClick: OnConfirmTowerUpgradeClicked, out btnConfirmTowerUpgradeBg, out _, out btnConfirmTowerUpgradeText, radius: 19f, fullCapsule: true);
        btnConfirmTowerUpgrade.gameObject.AddComponent<DialogButtonJuice>();
        RectTransform okRt = btnConfirmTowerUpgrade.GetComponent<RectTransform>();
        okRt.anchorMin = okRt.anchorMax = okRt.pivot = new Vector2(1f, 0f);
        okRt.anchoredPosition = new Vector2(-24f, 20f);
        okRt.sizeDelta = new Vector2(216f, 40f);

        towerUpgradeModal.SetActive(false);
    }

    // ─────────────────────── View 1: Breeding Setup ──────────────────────────
    private void BuildSetupView(RectTransform parent)
    {
        RectTransform root = EconomyHUD.CreateRect("View_Setup", parent);
        EconomyHUD.Stretch(root);
        viewSetup = root.gameObject;
        viewSetup.SetActive(false);

        setupBgImage = root.gameObject.AddComponent<Image>();
        if (spSetupPanel != null)
        {
            setupBgImage.sprite = spSetupPanel;
            setupBgImage.preserveAspect = true;
        }

        // Back button at top left (-395, 205)
        RectTransform backRect = EconomyHUD.CreateRect("Btn_Back", root);
        backRect.anchorMin = backRect.anchorMax = backRect.pivot = new Vector2(0.5f, 0.5f);
        backRect.anchoredPosition = new Vector2(-395f, 205f);
        backRect.sizeDelta = new Vector2(82f, 34f);
        btnBackSetup = backRect.gameObject.AddComponent<Button>();
        Image backImg = backRect.gameObject.AddComponent<Image>();
        if (spBtnBack != null)
        {
            backImg.sprite = spBtnBack;
            backImg.preserveAspect = true;
        }
        AddButtonFeedback(btnBackSetup);
        btnBackSetup.onClick.AddListener(() => ShowView(0));

        // Close button 'X' aligned to outer top-right corner (+436, +240)
        RectTransform closeRect = EconomyHUD.CreateRect("Btn_Close", root);
        closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = new Vector2(0.5f, 0.5f);
        closeRect.anchoredPosition = new Vector2(436f, 240f);
        closeRect.sizeDelta = new Vector2(40f, 40f);
        btnCloseSetup = closeRect.gameObject.AddComponent<Button>();
        Image closeImg = closeRect.gameObject.AddComponent<Image>();
        if (spBtnCloseX != null)
        {
            closeImg.sprite = spBtnCloseX;
            closeImg.preserveAspect = true;
        }
        AddButtonFeedback(btnCloseSetup);
        btnCloseSetup.onClick.AddListener(Close);

        // ─── LEFT COLUMN: "Select Creatures" (Avatar Tiles) ─────────────────
        RectTransform leftCol = EconomyHUD.CreateRect("LeftCol_SelectCreatures", root);
        leftCol.anchorMin = leftCol.anchorMax = leftCol.pivot = new Vector2(0.5f, 0.5f);
        leftCol.anchoredPosition = new Vector2(-215f, -22f);
        leftCol.sizeDelta = new Vector2(370f, 350f);

        // Scrollable view for creature avatar tiles (Strictly masked inside white card)
        GameObject scrollGo = new GameObject("ScrollRect", typeof(RectTransform), typeof(ScrollRect), typeof(Image), typeof(RectMask2D));
        scrollGo.transform.SetParent(leftCol, false);
        Image scrollBg = scrollGo.GetComponent<Image>();
        scrollBg.color = Color.clear;
        scrollBg.raycastTarget = true;

        RectTransform scrollRect = scrollGo.GetComponent<RectTransform>();
        EconomyHUD.Stretch(scrollRect);
        scrollRect.offsetMin = new Vector2(8f, 10f);
        scrollRect.offsetMax = new Vector2(-8f, -44f);

        ScrollRect sr = scrollGo.GetComponent<ScrollRect>();
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 25f;

        RectTransform content = EconomyHUD.CreateRect("GridContent", scrollRect);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0f, 300f);
        sr.content = content;
        sr.viewport = scrollRect;
        creatureGridContent = content;

        GridLayoutGroup glg = content.gameObject.AddComponent<GridLayoutGroup>();
        glg.cellSize = new Vector2(78f, 88f);
        glg.spacing = new Vector2(8f, 8f);
        glg.padding = new RectOffset(6, 6, 6, 6);
        glg.childAlignment = TextAnchor.UpperCenter;

        ContentSizeFitter csf = content.gameObject.AddComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        emptyCreaturesLabel = EconomyHUD.CreateText("EmptyCreaturesHint", leftCol, 13.5f, TextMuted, TextAlignmentOptions.Center);
        emptyCreaturesLabel.rectTransform.anchorMin = emptyCreaturesLabel.rectTransform.anchorMax = emptyCreaturesLabel.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        emptyCreaturesLabel.rectTransform.anchoredPosition = new Vector2(0f, -14f);
        emptyCreaturesLabel.rectTransform.sizeDelta = new Vector2(310f, 70f);
        emptyCreaturesLabel.text = "No parent creature cards in hand.\nBuy or collect base creatures to breed!";
        emptyCreaturesLabel.raycastTarget = false;
        emptyCreaturesLabel.gameObject.SetActive(false);

        // ─── RIGHT COLUMN: "Breeding Setup" ──────────────────────────────────
        RectTransform rightCol = EconomyHUD.CreateRect("RightCol_BreedingSetup", root);
        rightCol.anchorMin = rightCol.anchorMax = rightCol.pivot = new Vector2(0.5f, 0.5f);
        rightCol.anchoredPosition = new Vector2(215f, -22f);
        rightCol.sizeDelta = new Vector2(370f, 350f);

        // Info / Help button '?' placed at top right corner of Breeding Setup card (X = 148f, Y = 160f to align with title)
        RectTransform infoBtnRect = EconomyHUD.CreateRect("Btn_InfoHelp", rightCol);
        infoBtnRect.anchorMin = infoBtnRect.anchorMax = infoBtnRect.pivot = new Vector2(0.5f, 0.5f);
        infoBtnRect.anchoredPosition = new Vector2(148f, 160f);
        infoBtnRect.sizeDelta = new Vector2(28f, 28f);

        btnInfoHelp = infoBtnRect.gameObject.AddComponent<Button>();
        Image infoImg = infoBtnRect.gameObject.AddComponent<Image>();
        if (spBtnInfoHelp != null)
        {
            infoImg.sprite = spBtnInfoHelp;
            infoImg.preserveAspect = true;
        }
        else
        {
            infoImg.sprite = LumiWorldUITheme.GetCapsuleSprite(28);
            infoImg.color = new Color(0.92f, 0.90f, 0.86f, 1f);
            TextMeshProUGUI qLbl = EconomyHUD.CreateText("Q", infoBtnRect, 18f, new Color(0.28f, 0.24f, 0.22f, 1f), TextAlignmentOptions.Center);
            EconomyHUD.Stretch(qLbl.rectTransform);
            qLbl.text = "<b>?</b>";
        }
        AddButtonFeedback(btnInfoHelp);
        btnInfoHelp.onClick.AddListener(ToggleInfoNotice);

        // Parent A & B Avatar Slots (Y = +92, DNA icon is on background panel already)
        RectTransform parentSlotsRow = EconomyHUD.CreateRect("ParentSlotsRow", rightCol);
        parentSlotsRow.anchorMin = parentSlotsRow.anchorMax = parentSlotsRow.pivot = new Vector2(0.5f, 0.5f);
        parentSlotsRow.anchoredPosition = new Vector2(0f, 92f);
        parentSlotsRow.sizeDelta = new Vector2(330f, 96f);

        // Parent A slot tile (Shifted left to X = -102 to avoid covering center DNA icon)
        RectTransform slotARect = EconomyHUD.CreateRect("SlotA", parentSlotsRow);
        slotARect.anchorMin = slotARect.anchorMax = slotARect.pivot = new Vector2(0.5f, 0.5f);
        slotARect.anchoredPosition = new Vector2(-102f, 0f);
        slotARect.sizeDelta = new Vector2(84f, 90f);

        Image slotABg = slotARect.gameObject.AddComponent<Image>();
        slotABg.sprite = EconomyHUD.RoundedSprite;
        slotABg.type = Image.Type.Sliced;
        slotABg.color = Color.white;
        slotParentABtn = slotARect.gameObject.AddComponent<Button>();
        AddButtonFeedback(slotParentABtn);
        slotParentABtn.onClick.AddListener(() => UnselectParent(true));

        RectTransform slotAImgRect = EconomyHUD.CreateRect("Avatar", slotARect);
        slotAImgRect.anchorMin = slotAImgRect.anchorMax = slotAImgRect.pivot = new Vector2(0.5f, 1f);
        slotAImgRect.anchoredPosition = new Vector2(0f, -6f);
        slotAImgRect.sizeDelta = new Vector2(56f, 56f);
        slotParentAImg = slotAImgRect.gameObject.AddComponent<Image>();
        slotParentAImg.preserveAspect = true;
        slotParentAImg.color = Color.clear;

        slotParentANameLbl = EconomyHUD.CreateText("Name", slotARect, 11.5f, TextDark, TextAlignmentOptions.Center);
        slotParentANameLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
        slotParentANameLbl.rectTransform.anchorMax = new Vector2(1f, 0f);
        slotParentANameLbl.rectTransform.pivot = new Vector2(0.5f, 0f);
        slotParentANameLbl.rectTransform.anchoredPosition = new Vector2(0f, 6f);
        slotParentANameLbl.rectTransform.sizeDelta = new Vector2(0f, 20f);
        slotParentANameLbl.text = "";

        slotParentALbl = EconomyHUD.CreateText("+", slotARect, 24f, TextMuted, TextAlignmentOptions.Center);
        EconomyHUD.Stretch(slotParentALbl.rectTransform);

        // Parent B slot tile (Shifted right to X = +102 to avoid covering center DNA icon)
        RectTransform slotBRect = EconomyHUD.CreateRect("SlotB", parentSlotsRow);
        slotBRect.anchorMin = slotBRect.anchorMax = slotBRect.pivot = new Vector2(0.5f, 0.5f);
        slotBRect.anchoredPosition = new Vector2(102f, 0f);
        slotBRect.sizeDelta = new Vector2(84f, 90f);

        Image slotBBg = slotBRect.gameObject.AddComponent<Image>();
        slotBBg.sprite = EconomyHUD.RoundedSprite;
        slotBBg.type = Image.Type.Sliced;
        slotBBg.color = Color.white;
        slotParentBBtn = slotBRect.gameObject.AddComponent<Button>();
        AddButtonFeedback(slotParentBBtn);
        slotParentBBtn.onClick.AddListener(() => UnselectParent(false));

        RectTransform slotBImgRect = EconomyHUD.CreateRect("Avatar", slotBRect);
        slotBImgRect.anchorMin = slotBImgRect.anchorMax = slotBImgRect.pivot = new Vector2(0.5f, 1f);
        slotBImgRect.anchoredPosition = new Vector2(0f, -6f);
        slotBImgRect.sizeDelta = new Vector2(56f, 56f);
        slotParentBImg = slotBImgRect.gameObject.AddComponent<Image>();
        slotParentBImg.preserveAspect = true;
        slotParentBImg.color = Color.clear;

        slotParentBNameLbl = EconomyHUD.CreateText("Name", slotBRect, 11.5f, TextDark, TextAlignmentOptions.Center);
        slotParentBNameLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
        slotParentBNameLbl.rectTransform.anchorMax = new Vector2(1f, 0f);
        slotParentBNameLbl.rectTransform.pivot = new Vector2(0.5f, 0f);
        slotParentBNameLbl.rectTransform.anchoredPosition = new Vector2(0f, 6f);
        slotParentBNameLbl.rectTransform.sizeDelta = new Vector2(0f, 20f);
        slotParentBNameLbl.text = "";

        slotParentBLbl = EconomyHUD.CreateText("+", slotBRect, 24f, TextMuted, TextAlignmentOptions.Center);
        EconomyHUD.Stretch(slotParentBLbl.rectTransform);

        // Catalyst Selector Strip (None / Silver Essence / Golden Essence)
        RectTransform catalystRow = EconomyHUD.CreateRect("CatalystStrip", rightCol);
        catalystRow.anchorMin = catalystRow.anchorMax = catalystRow.pivot = new Vector2(0.5f, 0.5f);
        catalystRow.anchoredPosition = new Vector2(0f, -2f);
        catalystRow.sizeDelta = new Vector2(316f, 34f);

        CreateCatalystPill(catalystRow, "Btn_CatalystNone", new Vector2(-106f, 0f), 84f, "None",
            () => SelectCatalyst(BreedingCatalystType.None), out btnCatalystNone, out bgCatalystNone, out _);
        CreateCatalystPill(catalystRow, "Btn_CatalystSilver", new Vector2(-4f, 0f), 108f, "Silver (0)",
            () => SelectCatalyst(BreedingCatalystType.Silver), out btnCatalystSilver, out bgCatalystSilver, out lblCatalystSilver);
        CreateCatalystPill(catalystRow, "Btn_CatalystGold", new Vector2(106f, 0f), 108f, "Gold (0)",
            () => SelectCatalyst(BreedingCatalystType.Gold), out btnCatalystGold, out bgCatalystGold, out lblCatalystGold);

        // Dynamic Stat Values aligned directly onto pre-printed panel lines (NO extra white box!)
        // All three values right-align at StatValueRight, so longer text grows left into the empty space
        // between label and value instead of spilling past the panel's right border.
        // 1. Success Rate value
        valSuccessRateText = EconomyHUD.CreateText("Val_Success", rightCol, 13f, GreenSuccess, TextAlignmentOptions.MidlineRight);
        valSuccessRateText.rectTransform.anchorMin = valSuccessRateText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        valSuccessRateText.rectTransform.pivot = new Vector2(1f, 0.5f);
        valSuccessRateText.rectTransform.anchoredPosition = new Vector2(StatValueRight, -51f);
        valSuccessRateText.rectTransform.sizeDelta = new Vector2(StatValueWidth, 24f);
        FitStatValue(valSuccessRateText, 9f, 13f);
        valSuccessRateText.text = "";

        // 2. Duration value (Line 2 at Y = -86f)
        valDurationText = EconomyHUD.CreateText("Val_Duration", rightCol, 14f, TextDark, TextAlignmentOptions.MidlineRight);
        valDurationText.rectTransform.anchorMin = valDurationText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        valDurationText.rectTransform.pivot = new Vector2(1f, 0.5f);
        valDurationText.rectTransform.anchoredPosition = new Vector2(StatValueRight, -86f);
        valDurationText.rectTransform.sizeDelta = new Vector2(StatValueWidth, 24f);
        FitStatValue(valDurationText, 9f, 14f);
        valDurationText.text = "";

        // 3. Cost value with Official Coin Sprite (Y = -115f; the coin is placed just left of the number)
        coinIconObj = new GameObject("CoinIcon", typeof(RectTransform), typeof(Image));
        coinIconObj.transform.SetParent(rightCol, false);
        RectTransform coinIconRt = coinIconObj.GetComponent<RectTransform>();
        coinIconRt.anchorMin = coinIconRt.anchorMax = new Vector2(0.5f, 0.5f);
        coinIconRt.pivot = new Vector2(1f, 0.5f);
        coinIconRt.anchoredPosition = new Vector2(StatValueRight - 24f, -115f);
        coinIconRt.sizeDelta = new Vector2(20f, 20f);
        Image coinIconImg = coinIconObj.GetComponent<Image>();
        coinIconImg.sprite = EconomyHUD.CoinSprite;
        coinIconImg.preserveAspect = true;
        coinIconObj.SetActive(false);

        valCostText = EconomyHUD.CreateText("Val_Cost", rightCol, 15f, GoldColor, TextAlignmentOptions.MidlineRight);
        valCostText.rectTransform.anchorMin = valCostText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        valCostText.rectTransform.pivot = new Vector2(1f, 0.5f);
        valCostText.rectTransform.anchoredPosition = new Vector2(StatValueRight, -115f);
        valCostText.rectTransform.sizeDelta = new Vector2(StatValueWidth, 24f);
        FitStatValue(valCostText, 9f, 15f);
        valCostText.text = "";

        // Button "Confirm Breed" placed right below Cost line inside the panel
        RectTransform confirmRect = EconomyHUD.CreateRect("Btn_ConfirmBreed", rightCol);
        confirmRect.anchorMin = confirmRect.anchorMax = confirmRect.pivot = new Vector2(0.5f, 0.5f);
        confirmRect.anchoredPosition = new Vector2(0f, -165f);
        confirmRect.sizeDelta = new Vector2(230f, 40f);

        confirmBtnCanvasGroup = confirmRect.gameObject.AddComponent<CanvasGroup>();
        btnConfirmBreed = confirmRect.gameObject.AddComponent<Button>();
        Image confirmImg = confirmRect.gameObject.AddComponent<Image>();
        if (spBtnConfirmBreed != null)
        {
            confirmImg.sprite = spBtnConfirmBreed;
            confirmImg.preserveAspect = true;
        }
        AddButtonFeedback(btnConfirmBreed);
        btnConfirmBreed.onClick.AddListener(OnConfirmBreedClicked);

        // Fullscreen click-catcher to dismiss notice when tapping anywhere
        GameObject noticeBackdrop = new GameObject("InfoNoticeBackdrop", typeof(RectTransform), typeof(Image), typeof(Button));
        noticeBackdrop.transform.SetParent(root, false);
        RectTransform nbRect = noticeBackdrop.GetComponent<RectTransform>();
        EconomyHUD.Stretch(nbRect);
        Image nbImg = noticeBackdrop.GetComponent<Image>();
        nbImg.color = Color.clear;
        Button nbBtn = noticeBackdrop.GetComponent<Button>();
        nbBtn.transition = Selectable.Transition.None;
        nbBtn.onClick.AddListener(() => ShowInfoNotice(false));
        infoNoticeBackdrop = noticeBackdrop;
        infoNoticeBackdrop.SetActive(false);

        // 1-line Notice Bubble: Sleek floating toast anchored at top-right of setup view
        infoNoticeObj = new GameObject("InfoNoticeBubble", typeof(RectTransform), typeof(Image), typeof(Button));
        infoNoticeObj.transform.SetParent(root, false);
        RectTransform noticeRect = infoNoticeObj.GetComponent<RectTransform>();
        noticeRect.anchorMin = noticeRect.anchorMax = noticeRect.pivot = new Vector2(0.5f, 0.5f);
        noticeRect.anchoredPosition = new Vector2(215f, 96f);
        noticeRect.sizeDelta = new Vector2(340f, 40f);

        Image noticeBg = infoNoticeObj.GetComponent<Image>();
        noticeBg.sprite = LumiWorldUITheme.GetCapsuleSprite(20);
        noticeBg.type = Image.Type.Sliced;
        noticeBg.color = new Color(0.16f, 0.14f, 0.12f, 0.96f);

        Button noticeBtn = infoNoticeObj.GetComponent<Button>();
        noticeBtn.transition = Selectable.Transition.None;
        noticeBtn.onClick.AddListener(() => ShowInfoNotice(false));

        infoNoticeText = EconomyHUD.CreateText("NoticeText", noticeRect, 11.5f, Color.white, TextAlignmentOptions.Center);
        EconomyHUD.Stretch(infoNoticeText.rectTransform);
        infoNoticeText.margin = new Vector4(12f, 2f, 12f, 2f);
        infoNoticeText.text = "<color=#A3E635><b>96%</b> Common</color>  •  <color=#70C7FF><b>2%</b> Epic</color>  •  <color=#FFD700><b>2%</b> Legendary</color>";

        infoNoticeObj.SetActive(false);
    }

    private void CreateCatalystPill(
        RectTransform parent, string name, Vector2 pos, float width, string text,
        Action onClick, out Button button, out Image bg, out TextMeshProUGUI label)
    {
        RectTransform rt = EconomyHUD.CreateRect(name, parent);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(width, 28f);

        bg = rt.gameObject.AddComponent<Image>();
        bg.sprite = LumiWorldUITheme.GetCapsuleSprite(28);
        bg.type = Image.Type.Sliced;
        bg.color = new Color(0.90f, 0.87f, 0.82f, 1f);

        button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = bg;
        AddButtonFeedback(button);
        if (onClick != null) button.onClick.AddListener(() => onClick());

        label = EconomyHUD.CreateText("Lbl", rt, 11f, TextDark, TextAlignmentOptions.Center);
        EconomyHUD.Stretch(label.rectTransform);
        label.text = $"<b>{text}</b>";
    }

    private void SelectCatalyst(BreedingCatalystType catalyst)
    {
        if (catalyst != BreedingCatalystType.None && activeRecipe != null && !activeRecipe.HasMultiTierOffspring)
        {
            selectedCatalyst = BreedingCatalystType.None;
            return;
        }
        if (catalyst != BreedingCatalystType.None && BreedingManager.GetOwnedCatalystCount(catalyst) <= 0)
        {
            string name = catalyst == BreedingCatalystType.Gold ? "Golden Essence" : "Silver Essence";
            GameDialogUI.ShowNotice($"You don't have any {name} cards yet. Buy them in the Card Shop (Special tab)!");
            return;
        }
        selectedCatalyst = catalyst;
        RefreshSetupView();
    }

    // ─────────────────────── View 2: Breeding in Progress ────────────────────
    private void BuildProgressView(RectTransform parent)
    {
        RectTransform root = EconomyHUD.CreateRect("View_Progress", parent);
        EconomyHUD.Stretch(root);
        viewProgress = root.gameObject;
        viewProgress.SetActive(false);

        progressBgImage = root.gameObject.AddComponent<Image>();
        if (spProgressPanel != null)
        {
            progressBgImage.sprite = spProgressPanel;
            progressBgImage.preserveAspect = true;
        }

        // Back button at top left (-395, 205)
        RectTransform backRect = EconomyHUD.CreateRect("Btn_Back", root);
        backRect.anchorMin = backRect.anchorMax = backRect.pivot = new Vector2(0.5f, 0.5f);
        backRect.anchoredPosition = new Vector2(-395f, 205f);
        backRect.sizeDelta = new Vector2(82f, 34f);
        btnBackProgress = backRect.gameObject.AddComponent<Button>();
        Image backImg = backRect.gameObject.AddComponent<Image>();
        if (spBtnBack != null)
        {
            backImg.sprite = spBtnBack;
            backImg.preserveAspect = true;
        }
        AddButtonFeedback(btnBackProgress);
        btnBackProgress.onClick.AddListener(() => ShowView(0));

        // Close button 'X' aligned to outer top-right corner (+436, +240)
        RectTransform closeRect = EconomyHUD.CreateRect("Btn_Close", root);
        closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = new Vector2(0.5f, 0.5f);
        closeRect.anchoredPosition = new Vector2(436f, 240f);
        closeRect.sizeDelta = new Vector2(40f, 40f);
        btnCloseProgress = closeRect.gameObject.AddComponent<Button>();
        Image closeImg = closeRect.gameObject.AddComponent<Image>();
        if (spBtnCloseX != null)
        {
            closeImg.sprite = spBtnCloseX;
            closeImg.preserveAspect = true;
        }
        AddButtonFeedback(btnCloseProgress);
        btnCloseProgress.onClick.AddListener(Close);

        // ─── Layer 1 (BEHIND GLASS): Breeding Egg Floating Inside Dome (Sized 3/4 of dome: 178 x 218) ───
        RectTransform cardRect = EconomyHUD.CreateRect("BreedingEgg_Floating", root);
        cardRect.anchorMin = cardRect.anchorMax = cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.anchoredPosition = new Vector2(0f, 44f);
        cardRect.sizeDelta = new Vector2(178f, 218f);
        cardFloatingRect = cardRect;

        progressCardImage = cardRect.gameObject.AddComponent<Image>();
        if (spBreedingEgg != null)
        {
            progressCardImage.sprite = spBreedingEgg;
            progressCardImage.preserveAspect = true;
        }

        // Egg click button so players can tap the egg directly when ready to hatch
        Button eggTapBtn = cardRect.gameObject.AddComponent<Button>();
        eggTapBtn.transition = Selectable.Transition.None;
        eggTapBtn.onClick.AddListener(OnTapProgressEgg);

        // ─── Layer 2 (FRONT GLASS): Bell Dome + Sparkles + Liquid Pool + Reflections ───
        // Shifted DOWN to Y = 36f so it never encroaches or touches the top border
        RectTransform domeRect = EconomyHUD.CreateRect("IncubatorDomeForeground", root);
        domeRect.anchorMin = domeRect.anchorMax = domeRect.pivot = new Vector2(0.5f, 0.5f);
        domeRect.anchoredPosition = new Vector2(0f, 36f);
        domeRect.sizeDelta = new Vector2(245f, 255f);
        Image domeImg = domeRect.gameObject.AddComponent<Image>();
        if (spIncubatorDome != null)
        {
            domeImg.sprite = spIncubatorDome;
            domeImg.preserveAspect = true;
        }
        domeImg.raycastTarget = false; // Never block UI clicks

        // Progress Bar Below Cylinder (Y = -92)
        RectTransform pBarRect = EconomyHUD.CreateRect("ProgressBar", root);
        pBarRect.anchorMin = pBarRect.anchorMax = pBarRect.pivot = new Vector2(0.5f, 0.5f);
        pBarRect.anchoredPosition = new Vector2(0f, -92f);
        pBarRect.sizeDelta = new Vector2(360f, 20f);

        Image pBarBg = pBarRect.gameObject.AddComponent<Image>();
        pBarBg.color = new Color(0.25f, 0.22f, 0.18f, 0.85f);

        RectTransform fillRect = EconomyHUD.CreateRect("Fill", pBarRect);
        fillRect.anchorMin = new Vector2(0f, 0f);
        fillRect.anchorMax = new Vector2(1f, 1f);
        fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
        Image fillImg = fillRect.gameObject.AddComponent<Image>();
        fillImg.color = GreenSuccess;

        progressSlider = pBarRect.gameObject.AddComponent<Slider>();
        progressSlider.fillRect = fillRect;
        progressSlider.minValue = 0f;
        progressSlider.maxValue = 1f;
        progressSlider.value = 0.45f;

        // Progress percentage text centered on bar
        progressPercentText = EconomyHUD.CreateText("PercentText", pBarRect, 12f, Color.white, TextAlignmentOptions.Center);
        EconomyHUD.Stretch(progressPercentText.rectTransform);
        progressPercentText.text = "45%";
        progressPercentText.fontStyle = FontStyles.Bold;

        // Remaining Time Text (Y = -118)
        progressTimeRemainingText = EconomyHUD.CreateText("RemainingTime", root, 14f, TextDark, TextAlignmentOptions.Center);
        progressTimeRemainingText.rectTransform.anchorMin = progressTimeRemainingText.rectTransform.anchorMax = progressTimeRemainingText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        progressTimeRemainingText.rectTransform.anchoredPosition = new Vector2(0f, -118f);
        progressTimeRemainingText.rectTransform.sizeDelta = new Vector2(360f, 24f);
        progressTimeRemainingText.text = "Remaining Time: 01h 14m 20s";

        // Button "Speed Up" (Centered at X = 0, Y = -165 - Cancel button is removed)
        RectTransform speedUpRect = EconomyHUD.CreateRect("Btn_SpeedUp", root);
        speedUpRect.anchorMin = speedUpRect.anchorMax = speedUpRect.pivot = new Vector2(0.5f, 0.5f);
        speedUpRect.anchoredPosition = new Vector2(0f, -165f);
        speedUpRect.sizeDelta = new Vector2(150f, 44f);
        btnSpeedUp = speedUpRect.gameObject.AddComponent<Button>();
        Image speedUpImg = speedUpRect.gameObject.AddComponent<Image>();
        if (spBtnSpeedUp != null)
        {
            speedUpImg.sprite = spBtnSpeedUp;
            speedUpImg.preserveAspect = true;
        }
        AddButtonFeedback(btnSpeedUp);
        btnSpeedUp.onClick.AddListener(OnSpeedUpClicked);

        // Hatch Guide Instruction Text ("Tap egg to hatch!"): Placed at Y = -165f when ready, bold black
        RectTransform progressGuideRect = EconomyHUD.CreateRect("HatchGuideNode", root);
        progressGuideRect.anchorMin = progressGuideRect.anchorMax = progressGuideRect.pivot = new Vector2(0.5f, 0.5f);
        progressGuideRect.anchoredPosition = new Vector2(0f, -165f);
        progressGuideRect.sizeDelta = new Vector2(240f, 44f);

        progressHatchGuideText = EconomyHUD.CreateText("HatchGuideLbl", progressGuideRect, 16f, Color.black, TextAlignmentOptions.Center);
        EconomyHUD.Stretch(progressHatchGuideText.rectTransform);
        progressHatchGuideText.fontStyle = FontStyles.Bold;
        progressHatchGuideText.text = "<b>Tap egg to hatch!</b>";

        Button progressGuideBtn = progressGuideRect.gameObject.AddComponent<Button>();
        progressGuideBtn.transition = Selectable.Transition.None;
        progressGuideBtn.onClick.AddListener(OnTapProgressEgg);
        progressHatchGuideText.gameObject.SetActive(false);
    }

    // ─────────────────────── Speed Up Options Dialog ──────────────────────────
    private static Sprite videoAdIconSprite;
    private static Sprite gemIconSprite;

    private static Sprite GetOrCreateVideoIcon()
    {
        if (videoAdIconSprite != null) return videoAdIconSprite;
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        Color[] px = new Color[size * size];

        Color screenColor = new Color(0.12f, 0.48f, 0.90f, 1f);
        Color playColor = Color.white;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float fx = x + 0.5f;
                float fy = y + 0.5f;

                float dx = Mathf.Max(Mathf.Abs(fx - 32f) - 15f, 0f);
                float dy = Mathf.Max(Mathf.Abs(fy - 32f) - 10f, 0f);
                float distBox = Mathf.Sqrt(dx * dx + dy * dy);
                float alphaBox = Mathf.Clamp01(8f - distBox);

                float triAlpha = 0f;
                if (fx >= 24f && fx <= 43f)
                {
                    float t = (43f - fx) / 19f;
                    float halfH = 11f * t;
                    float distY = halfH - Mathf.Abs(fy - 32f);
                    float distX = Mathf.Min(fx - 24f, 43f - fx);
                    triAlpha = Mathf.Clamp01(Mathf.Min(distX, distY) + 0.5f);
                }

                if (triAlpha > 0f)
                {
                    px[y * size + x] = Color.Lerp(screenColor, playColor, triAlpha);
                    px[y * size + x].a = alphaBox;
                }
                else
                {
                    px[y * size + x] = new Color(screenColor.r, screenColor.g, screenColor.b, alphaBox * screenColor.a);
                }
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        videoAdIconSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        return videoAdIconSprite;
    }

    private static Sprite GetOrCreateGemIcon()
    {
        if (gemIconSprite != null) return gemIconSprite;
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        Color top = new Color(0.85f, 0.78f, 1f, 1f), bottom = new Color(0.45f, 0.2f, 0.9f, 1f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - size / 2f) / (size * 0.42f);
                float dy = (y + 0.5f - size * 0.62f) / (y >= size * 0.62f ? size * 0.34f : size * 0.6f);
                float d = dx + Mathf.Abs(dy);
                float alpha = Mathf.Clamp01((1f - d) * size * 0.2f);
                Color c = Color.Lerp(bottom, top, (float)y / size);
                if (x < size / 2) c = Color.Lerp(c, Color.white, 0.12f);
                c.a = alpha;
                texture.SetPixel(x, y, c);
            }
        }
        texture.Apply();
        gemIconSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        return gemIconSprite;
    }

    private void BuildSpeedUpDialog(RectTransform parent)
    {
        RectTransform root = EconomyHUD.CreateRect("SpeedUpDialog", parent);
        EconomyHUD.Stretch(root);
        speedUpDialog = root.gameObject;

        Image bgDim = root.gameObject.AddComponent<Image>();
        bgDim.color = new Color(0.02f, 0.05f, 0.10f, 0.78f);

        RectTransform box = EconomyHUD.CreateRect("Box", root);
        box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
        box.sizeDelta = new Vector2(590f, 316f);
        box.anchoredPosition = Vector2.zero;

        Image boxBg = box.gameObject.AddComponent<Image>();
        boxBg.sprite = EconomyHUD.RoundedSprite;
        boxBg.type = Image.Type.Sliced;
        boxBg.color = new Color(0.97f, 0.96f, 0.94f, 1f);
        LumiWorldUITheme.AddSoftElevation(box.gameObject, 4f, 0.22f);

        // Header Title
        TextMeshProUGUI title = EconomyHUD.CreateText("Title", box, 20f, TextDark, TextAlignmentOptions.Center);
        title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        title.rectTransform.pivot = new Vector2(0.5f, 1f);
        title.rectTransform.anchoredPosition = new Vector2(0f, -20f);
        title.rectTransform.sizeDelta = new Vector2(480f, 26f);
        title.text = "<b>SPEED UP INCUBATION</b>";

        // Subtitle
        TextMeshProUGUI sub = EconomyHUD.CreateText("Sub", box, 13.5f, new Color(0.42f, 0.38f, 0.34f, 1f), TextAlignmentOptions.Center);
        sub.rectTransform.anchorMin = sub.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        sub.rectTransform.pivot = new Vector2(0.5f, 1f);
        sub.rectTransform.anchoredPosition = new Vector2(0f, -46f);
        sub.rectTransform.sizeDelta = new Vector2(480f, 22f);
        sub.text = "Choose an option to accelerate breeding progress:";

        // Close 'X' Button at top-right
        RectTransform closeBtnRect = EconomyHUD.CreateRect("Btn_Close", box);
        closeBtnRect.anchorMin = closeBtnRect.anchorMax = closeBtnRect.pivot = new Vector2(1f, 1f);
        closeBtnRect.anchoredPosition = new Vector2(-16f, -16f);
        closeBtnRect.sizeDelta = new Vector2(28f, 28f);
        btnSpeedUpClose = closeBtnRect.gameObject.AddComponent<Button>();
        Image closeImg = closeBtnRect.gameObject.AddComponent<Image>();
        closeImg.sprite = EconomyHUD.CircleSprite;
        closeImg.color = new Color(0.88f, 0.85f, 0.80f, 1f);
        TextMeshProUGUI closeLbl = EconomyHUD.CreateText("Lbl", closeBtnRect, 13f, TextDark, TextAlignmentOptions.Center);
        EconomyHUD.Stretch(closeLbl.rectTransform);
        closeLbl.text = "<b>X</b>";
        AddButtonFeedback(btnSpeedUpClose);
        btnSpeedUpClose.onClick.AddListener(() => speedUpDialog.SetActive(false));

        // 3 Cards: Coins (-186), Watch Ad (0), Gems (186)
        // ── Card 1: 300 Coins ──
        BuildSpeedUpCard(box, new Vector2(-186f, -14f),
            cardBgKey: "SpeedUp_Coins",
            cardBgFill: new Color(0.96f, 0.94f, 0.90f, 1f),
            cardBorder: new Color(0.86f, 0.80f, 0.70f, 1f),
            badgeText: "COINS",
            badgeBg: new Color(0.98f, 0.92f, 0.80f, 1f),
            badgeColor: new Color(0.65f, 0.45f, 0.05f, 1f),
            icon: EconomyHUD.CoinSprite,
            titleText: "300 Coins",
            titleColor: new Color(0.22f, 0.17f, 0.12f, 1f),
            subText: null,
            btnLabel: "Use Coins",
            btnColor: new Color(0.20f, 0.65f, 0.35f, 1f),
            onClick: OnSpeedUpWithCoins,
            cardButton: out btnSpeedUpCoins);

        // ── Card 2: Watch Ad ──
        BuildSpeedUpCard(box, new Vector2(0f, -14f),
            cardBgKey: "SpeedUp_Ad",
            cardBgFill: new Color(0.92f, 0.95f, 0.99f, 1f),
            cardBorder: new Color(0.72f, 0.83f, 0.96f, 1f),
            badgeText: "FREE AD",
            badgeBg: new Color(0.82f, 0.93f, 0.85f, 1f),
            badgeColor: new Color(0.12f, 0.48f, 0.20f, 1f),
            icon: GetOrCreateVideoIcon(),
            titleText: "Watch Ad",
            titleColor: new Color(0.10f, 0.38f, 0.75f, 1f),
            subText: "20s • Free",
            btnLabel: "Watch (20s)",
            btnColor: new Color(0.15f, 0.48f, 0.90f, 1f),
            onClick: OnSpeedUpWithAd,
            cardButton: out btnSpeedUpAd);

        // ── Card 3: Dynamic Gems (1 Gem / 3 min, min 5 Gems) ──
        BuildSpeedUpCard(box, new Vector2(186f, -14f),
            cardBgKey: "SpeedUp_Gems",
            cardBgFill: new Color(0.96f, 0.93f, 0.99f, 1f),
            cardBorder: new Color(0.85f, 0.74f, 0.95f, 1f),
            badgeText: "INSTANT",
            badgeBg: new Color(0.93f, 0.86f, 0.98f, 1f),
            badgeColor: new Color(0.45f, 0.15f, 0.70f, 1f),
            icon: GemTopupUI.GemSprite ?? GetOrCreateGemIcon(),
            titleText: "5 Gems",
            titleColor: new Color(0.45f, 0.15f, 0.70f, 1f),
            subText: "1 Gem / 3 min • Instant",
            btnLabel: "Finish Now",
            btnColor: new Color(0.50f, 0.22f, 0.82f, 1f),
            onClick: OnSpeedUpWithGems,
            cardButton: out btnSpeedUpGems,
            titleLabel: out speedUpGemsTitleText,
            subLabel: out speedUpGemsSubText);

        speedUpDialog.SetActive(false);
    }

    private void BuildSpeedUpCard(RectTransform parent, Vector2 anchoredPos,
        string cardBgKey, Color cardBgFill, Color cardBorder,
        string badgeText, Color badgeBg, Color badgeColor,
        Sprite icon, string titleText, Color titleColor, string subText,
        string btnLabel, Color btnColor, Action onClick, out Button cardButton)
    {
        BuildSpeedUpCard(parent, anchoredPos, cardBgKey, cardBgFill, cardBorder, badgeText, badgeBg, badgeColor,
            icon, titleText, titleColor, subText, btnLabel, btnColor, onClick, out cardButton, out _, out _);
    }

    private void BuildSpeedUpCard(RectTransform parent, Vector2 anchoredPos,
        string cardBgKey, Color cardBgFill, Color cardBorder,
        string badgeText, Color badgeBg, Color badgeColor,
        Sprite icon, string titleText, Color titleColor, string subText,
        string btnLabel, Color btnColor, Action onClick, out Button cardButton,
        out TextMeshProUGUI titleLabel, out TextMeshProUGUI subLabel)
    {
        RectTransform card = EconomyHUD.CreateRect("Card", parent);
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
        card.anchoredPosition = anchoredPos;
        card.sizeDelta = new Vector2(168f, 180f);

        Image cardImg = card.gameObject.AddComponent<Image>();
        cardImg.sprite = LumiWorldUITheme.GetBorderedSurfaceSprite(cardBgKey, cardBgFill, cardBorder, 18, 1.2f);
        cardImg.type = Image.Type.Sliced;
        LumiWorldUITheme.AddSoftElevation(card.gameObject, 2f, 0.12f);

        // Top Badge
        RectTransform badgeRect = EconomyHUD.CreateRect("Badge", card);
        badgeRect.anchorMin = badgeRect.anchorMax = badgeRect.pivot = new Vector2(0.5f, 1f);
        badgeRect.anchoredPosition = new Vector2(0f, -8f);
        badgeRect.sizeDelta = new Vector2(72f, 18f);
        Image badgeImg = badgeRect.gameObject.AddComponent<Image>();
        badgeImg.sprite = LumiWorldUITheme.GetCapsuleSprite(18);
        badgeImg.type = Image.Type.Sliced;
        badgeImg.color = badgeBg;
        TextMeshProUGUI badgeLbl = EconomyHUD.CreateText("Lbl", badgeRect, 10f, badgeColor, TextAlignmentOptions.Center);
        EconomyHUD.Stretch(badgeLbl.rectTransform);
        badgeLbl.text = $"<b>{badgeText}</b>";

        // Center Icon
        if (icon != null)
        {
            RectTransform iconRect = EconomyHUD.CreateRect("Icon", card);
            iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = new Vector2(0f, 26f);
            iconRect.sizeDelta = new Vector2(38f, 38f);
            Image ic = iconRect.gameObject.AddComponent<Image>();
            ic.sprite = icon;
            ic.preserveAspect = true;
            ic.raycastTarget = false;
        }

        // Title
        bool hasSub = !string.IsNullOrEmpty(subText);
        TextMeshProUGUI title = EconomyHUD.CreateText("Title", card, 15.5f, titleColor, TextAlignmentOptions.Center);
        title.rectTransform.anchorMin = title.rectTransform.anchorMax = title.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        title.rectTransform.anchoredPosition = new Vector2(0f, hasSub ? -6f : -14f);
        title.rectTransform.sizeDelta = new Vector2(160f, 22f);
        title.text = $"<b>{titleText}</b>";
        titleLabel = title;

        // Subtext
        TextMeshProUGUI sub = EconomyHUD.CreateText("Sub", card, 11f, new Color(0.48f, 0.44f, 0.40f, 1f), TextAlignmentOptions.Center);
        sub.rectTransform.anchorMin = sub.rectTransform.anchorMax = sub.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        sub.rectTransform.anchoredPosition = new Vector2(0f, -26f);
        sub.rectTransform.sizeDelta = new Vector2(160f, 18f);
        subLabel = sub;
        if (hasSub)
        {
            sub.text = subText;
        }
        else
        {
            sub.gameObject.SetActive(false);
        }

        // Button
        RectTransform btnRect = EconomyHUD.CreateRect("Btn", card);
        btnRect.anchorMin = btnRect.anchorMax = btnRect.pivot = new Vector2(0.5f, 0.5f);
        btnRect.anchoredPosition = new Vector2(0f, -60f);
        btnRect.sizeDelta = new Vector2(142f, 34f);
        cardButton = btnRect.gameObject.AddComponent<Button>();
        Image btnImg = btnRect.gameObject.AddComponent<Image>();
        btnImg.sprite = LumiWorldUITheme.GetCapsuleSprite(34);
        btnImg.type = Image.Type.Sliced;
        btnImg.color = btnColor;
        TextMeshProUGUI btnLbl = EconomyHUD.CreateText("Lbl", btnRect, 13.5f, Color.white, TextAlignmentOptions.Center);
        EconomyHUD.Stretch(btnLbl.rectTransform);
        btnLbl.text = $"<b>{btnLabel}</b>";
        AddButtonFeedback(cardButton);
        if (onClick != null) cardButton.onClick.AddListener(() => onClick());
    }

    // ─────────────────────── Rewarded Video Ad Overlay ────────────────────────
    private void BuildAdOverlay(RectTransform parent)
    {
        RectTransform root = EconomyHUD.CreateRect("RewardedAdOverlay", parent);
        EconomyHUD.Stretch(root);
        adOverlay = root.gameObject;

        Image bgDim = root.gameObject.AddComponent<Image>();
        bgDim.color = new Color(0.02f, 0.04f, 0.08f, 0.95f);

        RectTransform box = EconomyHUD.CreateRect("TheaterBox", root);
        box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
        box.sizeDelta = new Vector2(720f, 464f);
        box.anchoredPosition = Vector2.zero;

        Image boxBg = box.gameObject.AddComponent<Image>();
        boxBg.sprite = EconomyHUD.RoundedSprite;
        boxBg.type = Image.Type.Sliced;
        boxBg.color = new Color(0.08f, 0.10f, 0.16f, 1f);
        LumiWorldUITheme.AddSoftElevation(box.gameObject, 5f, 0.35f);

        // Top Bar: [AD badge] [Sponsored text] ... [Timer] [Skip button] [Close 'X']
        // AD badge
        RectTransform adTagRect = EconomyHUD.CreateRect("Tag_AD", box);
        adTagRect.anchorMin = adTagRect.anchorMax = new Vector2(0f, 1f);
        adTagRect.pivot = new Vector2(0f, 1f);
        adTagRect.anchoredPosition = new Vector2(16f, -14f);
        adTagRect.sizeDelta = new Vector2(34f, 20f);
        Image adTagImg = adTagRect.gameObject.AddComponent<Image>();
        adTagImg.sprite = LumiWorldUITheme.GetCapsuleSprite(20);
        adTagImg.type = Image.Type.Sliced;
        adTagImg.color = new Color(0.95f, 0.60f, 0.05f, 1f);
        TextMeshProUGUI adTagLbl = EconomyHUD.CreateText("Lbl", adTagRect, 10f, Color.white, TextAlignmentOptions.Center);
        EconomyHUD.Stretch(adTagLbl.rectTransform);
        adTagLbl.text = "<b>AD</b>";

        // Sponsored Title
        TextMeshProUGUI sponLbl = EconomyHUD.CreateText("Sponsored", box, 12.5f, new Color(0.65f, 0.72f, 0.85f, 1f), TextAlignmentOptions.Left);
        sponLbl.rectTransform.anchorMin = sponLbl.rectTransform.anchorMax = new Vector2(0f, 1f);
        sponLbl.rectTransform.pivot = new Vector2(0f, 1f);
        sponLbl.rectTransform.anchoredPosition = new Vector2(56f, -15f);
        sponLbl.rectTransform.sizeDelta = new Vector2(200f, 20f);
        sponLbl.text = "<b>LumiWorld Spotlight</b>";

        // Countdown Timer Text
        adTimerText = EconomyHUD.CreateText("Timer", box, 13.5f, new Color(1f, 0.82f, 0.20f, 1f), TextAlignmentOptions.Right);
        adTimerText.rectTransform.anchorMin = adTimerText.rectTransform.anchorMax = new Vector2(1f, 1f);
        adTimerText.rectTransform.pivot = new Vector2(1f, 1f);
        adTimerText.rectTransform.anchoredPosition = new Vector2(-170f, -15f);
        adTimerText.rectTransform.sizeDelta = new Vector2(140f, 20f);
        adTimerText.text = "Reward in: <b>20s</b>";

        // Skip Button (Top Right)
        RectTransform skipBtnRect = EconomyHUD.CreateRect("Btn_Skip", box);
        skipBtnRect.anchorMin = skipBtnRect.anchorMax = new Vector2(1f, 1f);
        skipBtnRect.pivot = new Vector2(1f, 1f);
        skipBtnRect.anchoredPosition = new Vector2(-46f, -11f);
        skipBtnRect.sizeDelta = new Vector2(116f, 28f);
        btnAdSkip = skipBtnRect.gameObject.AddComponent<Button>();
        adSkipBg = skipBtnRect.gameObject.AddComponent<Image>();
        adSkipBg.sprite = LumiWorldUITheme.GetCapsuleSprite(28);
        adSkipBg.type = Image.Type.Sliced;
        adSkipBg.color = new Color(0.25f, 0.28f, 0.35f, 1f);
        btnAdSkip.interactable = false;
        adSkipLabel = EconomyHUD.CreateText("Lbl", skipBtnRect, 12f, Color.white, TextAlignmentOptions.Center);
        EconomyHUD.Stretch(adSkipLabel.rectTransform);
        adSkipLabel.text = "<b>Skip Ad >></b>";
        AddButtonFeedback(btnAdSkip);
        btnAdSkip.onClick.AddListener(OnAdCompleted);
        btnAdSkip.gameObject.SetActive(false);

        // Early Close 'X' Button
        RectTransform closeEarlyRect = EconomyHUD.CreateRect("Btn_CloseEarly", box);
        closeEarlyRect.anchorMin = closeEarlyRect.anchorMax = closeEarlyRect.pivot = new Vector2(1f, 1f);
        closeEarlyRect.anchoredPosition = new Vector2(-14f, -13f);
        closeEarlyRect.sizeDelta = new Vector2(24f, 24f);
        btnAdCloseEarly = closeEarlyRect.gameObject.AddComponent<Button>();
        Image closeEarlyImg = closeEarlyRect.gameObject.AddComponent<Image>();
        closeEarlyImg.sprite = EconomyHUD.CircleSprite;
        closeEarlyImg.color = new Color(0.20f, 0.24f, 0.32f, 1f);
        TextMeshProUGUI closeEarlyLbl = EconomyHUD.CreateText("Lbl", closeEarlyRect, 12f, Color.white, TextAlignmentOptions.Center);
        EconomyHUD.Stretch(closeEarlyLbl.rectTransform);
        closeEarlyLbl.text = "<b>X</b>";
        AddButtonFeedback(btnAdCloseEarly);
        btnAdCloseEarly.onClick.AddListener(OnAdCancelled);

        // Video Screen Monitor Box (16:9 widescreen viewport)
        RectTransform monitor = EconomyHUD.CreateRect("Monitor", box);
        monitor.anchorMin = monitor.anchorMax = monitor.pivot = new Vector2(0.5f, 0.5f);
        monitor.anchoredPosition = new Vector2(0f, -6f);
        monitor.sizeDelta = new Vector2(672f, 378f);
        Image monBg = monitor.gameObject.AddComponent<Image>();
        monBg.sprite = EconomyHUD.RoundedSprite;
        monBg.type = Image.Type.Sliced;
        monBg.color = new Color(0.04f, 0.06f, 0.10f, 1f);

        // Unity VideoPlayer output surface
        RectTransform videoSurfRect = EconomyHUD.CreateRect("VideoSurface", monitor);
        EconomyHUD.Stretch(videoSurfRect);
        adVideoSurface = videoSurfRect.gameObject.AddComponent<RawImage>();
        adVideoSurface.color = Color.white;
        adVideoSurface.raycastTarget = false;
        videoSurfRect.gameObject.SetActive(false);

        // Fallback / Web Ad Waiting UI container (no square avatar)
        RectTransform fallbackRect = EconomyHUD.CreateRect("FallbackContent", monitor);
        EconomyHUD.Stretch(fallbackRect);
        adFallbackContent = fallbackRect.gameObject;
        adCreatureSpotlight = null;

        // Headline
        adFallbackHeadline = EconomyHUD.CreateText("Headline", fallbackRect, 20f, new Color(0.98f, 0.84f, 0.32f, 1f), TextAlignmentOptions.Center);
        adFallbackHeadline.rectTransform.anchorMin = adFallbackHeadline.rectTransform.anchorMax = adFallbackHeadline.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        adFallbackHeadline.rectTransform.anchoredPosition = new Vector2(0f, 22f);
        adFallbackHeadline.rectTransform.sizeDelta = new Vector2(580f, 30f);
        adFallbackHeadline.text = "<b>WAITING FOR SPONSOR AD</b>";

        // Subheadline
        adFallbackSubhead = EconomyHUD.CreateText("Subhead", fallbackRect, 13.5f, new Color(0.88f, 0.94f, 0.98f, 1f), TextAlignmentOptions.Center);
        adFallbackSubhead.rectTransform.anchorMin = adFallbackSubhead.rectTransform.anchorMax = adFallbackSubhead.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        adFallbackSubhead.rectTransform.anchoredPosition = new Vector2(0f, -12f);
        adFallbackSubhead.rectTransform.sizeDelta = new Vector2(580f, 40f);
        adFallbackSubhead.text = "Click <b>\"Mở trang quảng cáo (20s)\"</b> in your browser and wait until the timer completes.";

        // Features / status hint
        adFallbackFeatures = EconomyHUD.CreateText("Features", fallbackRect, 12f, new Color(0.45f, 0.88f, 0.80f, 1f), TextAlignmentOptions.Center);
        adFallbackFeatures.rectTransform.anchorMin = adFallbackFeatures.rectTransform.anchorMax = adFallbackFeatures.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        adFallbackFeatures.rectTransform.anchoredPosition = new Vector2(0f, -54f);
        adFallbackFeatures.rectTransform.sizeDelta = new Vector2(580f, 24f);
        adFallbackFeatures.text = "Reward unlocks automatically as soon as the web page finishes 20s.";

        // Playback Progress Bar (Horizontal line at bottom of monitor, rendered above VideoSurface)
        RectTransform barTrack = EconomyHUD.CreateRect("BarTrack", monitor);
        barTrack.anchorMin = barTrack.anchorMax = new Vector2(0.5f, 0f);
        barTrack.pivot = new Vector2(0.5f, 0f);
        barTrack.anchoredPosition = new Vector2(0f, 4f);
        barTrack.sizeDelta = new Vector2(660f, 6f);
        Image barTrackImg = barTrack.gameObject.AddComponent<Image>();
        barTrackImg.color = new Color(0.18f, 0.22f, 0.30f, 1f);

        RectTransform barFill = EconomyHUD.CreateRect("BarFill", barTrack);
        EconomyHUD.Stretch(barFill);
        adProgressBar = barFill.gameObject.AddComponent<Image>();
        adProgressBar.color = new Color(0.25f, 0.65f, 1.0f, 1f);
        adProgressBar.type = Image.Type.Filled;
        adProgressBar.fillMethod = Image.FillMethod.Horizontal;
        adProgressBar.fillOrigin = 0;
        adProgressBar.fillAmount = 0f;

        // Bottom Footer
        adFooterText = EconomyHUD.CreateText("Footer", box, 11.5f, new Color(0.55f, 0.62f, 0.72f, 1f), TextAlignmentOptions.Center);
        adFooterText.rectTransform.anchorMin = adFooterText.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        adFooterText.rectTransform.pivot = new Vector2(0.5f, 0f);
        adFooterText.rectTransform.anchoredPosition = new Vector2(0f, 10f);
        adFooterText.rectTransform.sizeDelta = new Vector2(660f, 20f);
        adFooterText.text = "<i>Finish the 20s sponsor ad in your browser to accelerate incubation!</i>";

        // Spotlight VideoPlayer + AudioSource (hidden driver inside adOverlay)
        GameObject vpGo = new GameObject("SpotlightVideoPlayer", typeof(AudioSource), typeof(VideoPlayer));
        vpGo.transform.SetParent(root, false);

        adVideoAudioSource = vpGo.GetComponent<AudioSource>();
        adVideoAudioSource.playOnAwake = false;
        adVideoAudioSource.loop = false;
        adVideoAudioSource.spatialBlend = 0f;

        adVideoPlayer = vpGo.GetComponent<VideoPlayer>();
        adVideoPlayer.playOnAwake = false;
        adVideoPlayer.isLooping = false;
        adVideoPlayer.renderMode = VideoRenderMode.RenderTexture;
        adVideoPlayer.aspectRatio = VideoAspectRatio.FitInside;
        adVideoPlayer.source = VideoSource.Url;
        adVideoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
        adVideoPlayer.controlledAudioTrackCount = 1;
        adVideoPlayer.EnableAudioTrack(0, true);
        adVideoPlayer.SetTargetAudioSource(0, adVideoAudioSource);
        adVideoPlayer.errorReceived += OnAdVideoError;

        adOverlay.SetActive(false);
    }

    // ─────────────────────── Congrats Popup Modal ────────────────────────────
    private void BuildCongratsPopup(RectTransform parent)
    {
        RectTransform root = EconomyHUD.CreateRect("CongratsPopup", parent);
        EconomyHUD.Stretch(root);
        congratsPopup = root.gameObject;

        Image bgDim = root.gameObject.AddComponent<Image>();
        bgDim.color = new Color(0.02f, 0.05f, 0.10f, 0.85f);

        RectTransform box = EconomyHUD.CreateRect("Box", root);
        box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
        box.sizeDelta = new Vector2(460f, 490f);
        box.anchoredPosition = Vector2.zero;

        Image boxBg = box.gameObject.AddComponent<Image>();
        boxBg.sprite = EconomyHUD.RoundedSprite;
        boxBg.type = Image.Type.Sliced;
        boxBg.color = new Color(0.97f, 0.96f, 0.94f, 1f);

        // Header Title
        congratsTitle = EconomyHUD.CreateText("Title", box, 22f, GoldColor, TextAlignmentOptions.Center);
        congratsTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
        congratsTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
        congratsTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
        congratsTitle.rectTransform.anchoredPosition = new Vector2(0f, -18f);
        congratsTitle.rectTransform.sizeDelta = new Vector2(420f, 30f);
        congratsTitle.text = "<b>CONGRATULATIONS!</b>";

        // Rarity Badge (e.g. LEGENDARY CREATURE • EPIC CREATURE • COMMON CREATURE)
        congratsRarityBadge = EconomyHUD.CreateText("RarityBadge", box, 12f, GoldColor, TextAlignmentOptions.Center);
        congratsRarityBadge.rectTransform.anchorMin = new Vector2(0f, 1f);
        congratsRarityBadge.rectTransform.anchorMax = new Vector2(1f, 1f);
        congratsRarityBadge.rectTransform.pivot = new Vector2(0.5f, 1f);
        congratsRarityBadge.rectTransform.anchoredPosition = new Vector2(0f, -48f);
        congratsRarityBadge.rectTransform.sizeDelta = new Vector2(420f, 20f);
        congratsRarityBadge.text = "";

        // Subtitle message
        congratsSub = EconomyHUD.CreateText("Sub", box, 14.5f, TextDark, TextAlignmentOptions.Center);
        congratsSub.rectTransform.anchorMin = new Vector2(0f, 1f);
        congratsSub.rectTransform.anchorMax = new Vector2(1f, 1f);
        congratsSub.rectTransform.pivot = new Vector2(0.5f, 1f);
        congratsSub.rectTransform.anchoredPosition = new Vector2(0f, -70f);
        congratsSub.rectTransform.sizeDelta = new Vector2(420f, 24f);
        congratsSub.text = "You have received a new creature card!";

        // Large Creature Card Display in Middle
        RectTransform cardRect = EconomyHUD.CreateRect("OffspringCard", box);
        cardRect.anchorMin = cardRect.anchorMax = cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.anchoredPosition = new Vector2(0f, 25f);
        cardRect.sizeDelta = new Vector2(160f, 240f);
        congratsCardImage = cardRect.gameObject.AddComponent<Image>();
        congratsCardImage.preserveAspect = true;

        // Button "Reroll (60 Gems)" — 1-time reroll before claiming
        RectTransform rerollBtnRect = EconomyHUD.CreateRect("Btn_Reroll", box);
        rerollBtnRect.anchorMin = rerollBtnRect.anchorMax = rerollBtnRect.pivot = new Vector2(0.5f, 0.5f);
        rerollBtnRect.anchoredPosition = new Vector2(-106f, -185f);
        rerollBtnRect.sizeDelta = new Vector2(188f, 46f);

        btnRerollCongrats = rerollBtnRect.gameObject.AddComponent<Button>();
        Image rerollImg = rerollBtnRect.gameObject.AddComponent<Image>();
        rerollImg.sprite = LumiWorldUITheme.GetCapsuleSprite(46);
        rerollImg.type = Image.Type.Sliced;
        rerollImg.color = new Color(0.46f, 0.22f, 0.76f, 1f);

        RectTransform rerollGemRt = EconomyHUD.CreateRect("GemIcon", rerollBtnRect);
        rerollGemRt.anchorMin = rerollGemRt.anchorMax = rerollGemRt.pivot = new Vector2(0f, 0.5f);
        rerollGemRt.anchoredPosition = new Vector2(14f, 0f);
        rerollGemRt.sizeDelta = new Vector2(20f, 20f);
        Image rerollGemImg = rerollGemRt.gameObject.AddComponent<Image>();
        rerollGemImg.sprite = GemTopupUI.GemSprite ?? GetOrCreateGemIcon();
        rerollGemImg.preserveAspect = true;
        rerollGemImg.raycastTarget = false;

        rerollCongratsLabel = EconomyHUD.CreateText("RerollLbl", rerollBtnRect, 14.5f, Color.white, TextAlignmentOptions.Center);
        EconomyHUD.Stretch(rerollCongratsLabel.rectTransform);
        rerollCongratsLabel.margin = new Vector4(22f, 0f, 6f, 0f);
        rerollCongratsLabel.text = $"<b>Reroll  {BreedingManager.RerollEggGemCost}</b>";
        AddButtonFeedback(btnRerollCongrats);
        btnRerollCongrats.onClick.AddListener(OnRerollCongratsClicked);

        // Button "Claim Card"
        RectTransform claimBtnRect = EconomyHUD.CreateRect("Btn_Claim", box);
        claimBtnRect.anchorMin = claimBtnRect.anchorMax = claimBtnRect.pivot = new Vector2(0.5f, 0.5f);
        claimBtnRect.anchoredPosition = new Vector2(106f, -185f);
        claimBtnRect.sizeDelta = new Vector2(188f, 46f);

        btnClaimCongrats = claimBtnRect.gameObject.AddComponent<Button>();
        Image claimImg = claimBtnRect.gameObject.AddComponent<Image>();
        claimImg.sprite = LumiWorldUITheme.GetCapsuleSprite(46);
        claimImg.type = Image.Type.Sliced;
        claimImg.color = new Color(0.20f, 0.68f, 0.35f, 1f);
        TextMeshProUGUI claimLbl = EconomyHUD.CreateText("ClaimLbl", claimBtnRect, 15.5f, Color.white, TextAlignmentOptions.Center);
        EconomyHUD.Stretch(claimLbl.rectTransform);
        claimLbl.text = "<b>Claim Card</b>";
        AddButtonFeedback(btnClaimCongrats);
        btnClaimCongrats.onClick.AddListener(OnClaimCongratsClicked);

        congratsPopup.SetActive(false);
    }

    // ─── Shelf Refresh ───────────────────────────────────────────────────────
    private void RefreshShelfView()
    {
        RefreshTowerHeader();

        var mgr = BreedingManager.Instance;
        if (mgr == null) return;

        var towerCluster = ResolveFocusedTowerCluster();
        bool isInitialTowerBuild = towerCluster != null && towerCluster.IsInitialConstruction;
        bool isTowerUnderConst = towerCluster != null && towerCluster.IsUnderConstruction;

        for (int i = 0; i < 3; i++)
        {
            var ch = mgr.GetChamber(i);
            bool chamberUnlocked = !isTowerUnderConst && mgr.IsChamberUnlocked(i);
            bool isBusy = ch != null && ch.IsBusy;
            bool isReady = ch != null && ch.IsReady;

            if (isBusy || isReady)
            {
                if (jarLockedNodes[i] != null) jarLockedNodes[i].SetActive(false);
                if (jarEmptyNodes[i] != null) jarEmptyNodes[i].SetActive(false);
                if (jarBusyNodes[i] != null)  jarBusyNodes[i].SetActive(true);

                if (jarOffspringIcons[i] != null)
                {
                    jarOffspringIcons[i].gameObject.SetActive(true);
                    jarOffspringIcons[i].sprite = spBreedingEgg;
                }

                if (jarProgressSliders[i] != null)
                {
                    jarProgressSliders[i].value = ch.progress;
                }

                if (jarTimeLabels[i] != null)
                {
                    if (isTowerUnderConst)
                        jarTimeLabels[i].text = isReady ? "<color=black><b>READY (LOCKED)</b></color>" : ch.FormatTimeRemaining();
                    else
                        jarTimeLabels[i].text = isReady ? "<color=black><b>HATCH READY!</b></color>" : ch.FormatTimeRemaining();
                }

                if (jarBusyButtons[i] != null)
                {
                    jarBusyButtons[i].interactable = !isTowerUnderConst;
                }

                if (jarSpeedUpButtons[i] != null)
                {
                    jarSpeedUpButtons[i].gameObject.SetActive(!isTowerUnderConst && isBusy && !isReady);
                }

                if (jarHatchGuideTexts[i] != null)
                {
                    jarHatchGuideTexts[i].gameObject.SetActive(!isTowerUnderConst && isReady);
                }
            }
            else if (!chamberUnlocked)
            {
                if (jarEmptyNodes[i] != null) jarEmptyNodes[i].SetActive(false);
                if (jarBusyNodes[i] != null)  jarBusyNodes[i].SetActive(false);
                if (jarOffspringIcons[i] != null) jarOffspringIcons[i].gameObject.SetActive(false);
                if (jarSpeedUpButtons[i] != null) jarSpeedUpButtons[i].gameObject.SetActive(false);
                if (jarHatchGuideTexts[i] != null) jarHatchGuideTexts[i].gameObject.SetActive(false);
                if (jarLockedNodes[i] != null) jarLockedNodes[i].SetActive(true);
                if (jarLockedTexts[i] != null)
                {
                    if (isInitialTowerBuild)
                        jarLockedTexts[i].text = "Building Tower\nPlease wait...";
                    else if (isTowerUnderConst)
                        jarLockedTexts[i].text = $"Upgrading Lv.{towerCluster.TargetLevel}\nLocked until ready";
                    else
                        jarLockedTexts[i].text = $"Unlocks at\nTower Lv. {BuildingRules.GetRequiredLevelForBreedingChamber(i)}";
                }
                if (jarUnlockGemButtons[i] != null)
                {
                    jarUnlockGemButtons[i].gameObject.SetActive(!isTowerUnderConst && BreedingManager.GetChamberUnlockGemCost(i) > 0);
                }
            }
            else
            {
                if (jarLockedNodes[i] != null) jarLockedNodes[i].SetActive(false);
                if (jarEmptyNodes[i] != null) jarEmptyNodes[i].SetActive(true);
                if (jarBusyNodes[i] != null)  jarBusyNodes[i].SetActive(false);
                if (jarOffspringIcons[i] != null) jarOffspringIcons[i].gameObject.SetActive(false);
                if (jarSpeedUpButtons[i] != null) jarSpeedUpButtons[i].gameObject.SetActive(false);
                if (jarHatchGuideTexts[i] != null) jarHatchGuideTexts[i].gameObject.SetActive(false);
            }
        }
    }

    private void OnUnlockChamberWithGems(int chamberIndex)
    {
        if (IsFocusedTowerUnderConstruction())
        {
            ShowTowerUpgradeLockedNotice();
            return;
        }
        var mgr = BreedingManager.Instance;
        if (mgr == null || mgr.IsChamberUnlocked(chamberIndex)) return;

        int cost = BreedingManager.GetChamberUnlockGemCost(chamberIndex);
        if (cost <= 0) return;

        if (!GemWallet.CanAfford(cost))
        {
            var topup = FindAnyObjectByType<GemTopupUI>();
            if (topup != null) topup.Open();
            else GameDialogUI.ShowNotice($"Not enough Gems! Need {cost} Gems to unlock Chamber {chamberIndex + 1}.");
            return;
        }

        if (jarUnlockGemButtons[chamberIndex] != null) jarUnlockGemButtons[chamberIndex].interactable = false;
        mgr.UnlockChamberWithGems(chamberIndex, (ok, err) =>
        {
            if (jarUnlockGemButtons[chamberIndex] != null) jarUnlockGemButtons[chamberIndex].interactable = true;
            if (!ok)
            {
                GameDialogUI.ShowNotice(string.IsNullOrEmpty(err) ? $"Could not unlock Chamber {chamberIndex + 1}." : err);
                return;
            }
            GameAudioManager.Instance?.PlayPlace();
            GameDialogUI.ShowNotice($"Chamber {chamberIndex + 1} permanently unlocked!");
            RefreshShelfView();
        });
    }

    private void RefreshShelfTimers()
    {
        RefreshTowerHeader();

        var mgr = BreedingManager.Instance;
        if (mgr == null) return;
        bool isTowerUnderConst = IsFocusedTowerUnderConstruction();

        for (int i = 0; i < 3; i++)
        {
            var ch = mgr.GetChamber(i);
            if (ch == null || ch.IsEmpty) continue;

            if (jarProgressSliders[i] != null) jarProgressSliders[i].value = ch.progress;
            if (jarTimeLabels[i] != null)
            {
                if (isTowerUnderConst)
                    jarTimeLabels[i].text = ch.IsReady ? "<color=black><b>READY (LOCKED)</b></color>" : ch.FormatTimeRemaining();
                else
                    jarTimeLabels[i].text = ch.IsReady ? "<color=black><b>HATCH READY!</b></color>" : ch.FormatTimeRemaining();
            }
            if (jarBusyButtons[i] != null)
            {
                jarBusyButtons[i].interactable = !isTowerUnderConst;
            }
            if (jarSpeedUpButtons[i] != null)
            {
                jarSpeedUpButtons[i].gameObject.SetActive(!isTowerUnderConst && ch.IsBusy && !ch.IsReady);
            }
            if (jarHatchGuideTexts[i] != null)
            {
                jarHatchGuideTexts[i].gameObject.SetActive(!isTowerUnderConst && ch.IsReady);
            }
        }
    }

    private SettlementClusterManager.BuildingClusterInfo ResolveFocusedTowerCluster()
    {
        var scm = SettlementClusterManager.Instance;
        if (scm == null) return null;

        if (focusedTowerHex.HasValue)
        {
            var focused = scm.GetClusterInfo(focusedTowerHex.Value);
            if (focused != null && focused.FunctionKind == BuildingFunctionKind.Breeding)
                return focused;
        }

        var towers = scm.GetBreedingTowerClusters();
        SettlementClusterManager.BuildingClusterInfo best = null;
        for (int i = 0; i < towers.Count; i++)
        {
            var t = towers[i];
            if (t == null) continue;
            if (best == null || t.Level > best.Level)
                best = t;
        }
        return best;
    }

    private void RefreshTowerHeader()
    {
        if (towerHeaderBar == null) return;
        var tower = ResolveFocusedTowerCluster();
        if (tower == null)
        {
            towerHeaderBar.SetActive(false);
            return;
        }
        towerHeaderBar.SetActive(true);

        var bcr = BuildingConstructionRuntime.HasInstance ? BuildingConstructionRuntime.Instance : null;
        bool underConst = tower.IsUnderConstruction;
        float remSec = underConst && bcr != null ? bcr.GetRemainingSeconds(tower.ClusterKey) : 0f;

        if (tower.IsInitialConstruction)
        {
            if (towerLevelStatusText != null)
                towerLevelStatusText.text = $"Building  ·  {BuildingRules.FormatDurationCompact(remSec)}";
            if (btnTowerUpgrade != null) btnTowerUpgrade.interactable = false;
            if (btnTowerUpgradeBg != null) btnTowerUpgradeBg.FillColor = new Color(0.75f, 0.56f, 0.22f, 1f);
            if (btnTowerUpgradeText != null) btnTowerUpgradeText.text = $"Building · {BuildingRules.FormatDurationCompact(remSec)}";
            return;
        }

        int lv = Mathf.Max(1, tower.Level);
        int maxLv = Mathf.Max(1, tower.MaxLevel);

        if (towerLevelStatusText != null)
        {
            towerLevelStatusText.text = $"Tower Lv. {lv} / {maxLv}";
        }

        if (btnTowerUpgrade != null)
        {
            if (underConst)
            {
                btnTowerUpgrade.interactable = false;
                if (btnTowerUpgradeBg != null) btnTowerUpgradeBg.FillColor = new Color(0.78f, 0.56f, 0.20f, 1f);
                if (btnTowerUpgradeText != null) btnTowerUpgradeText.text = $"Upgrading · {BuildingRules.FormatDurationCompact(remSec)}";
            }
            else if (lv >= maxLv)
            {
                btnTowerUpgrade.interactable = false;
                if (btnTowerUpgradeBg != null) btnTowerUpgradeBg.FillColor = LumiWorldUITheme.Success;
                if (btnTowerUpgradeText != null) btnTowerUpgradeText.text = "Max Level";
            }
            else
            {
                btnTowerUpgrade.interactable = true;
                if (btnTowerUpgradeBg != null) btnTowerUpgradeBg.FillColor = LumiWorldUITheme.Primary;
                if (btnTowerUpgradeText != null) btnTowerUpgradeText.text = $"Upgrade Lv. {lv + 1}";
            }
        }
    }

    private void OpenTowerUpgradeModal()
    {
        if (towerUpgradeModal == null) return;
        RefreshTowerUpgradeModal();
        towerUpgradeModal.SetActive(true);
        towerUpgradeModal.transform.SetAsLastSibling();
        GameAudioManager.Instance?.PlayClick();
    }

    private void CloseTowerUpgradeModal()
    {
        if (towerUpgradeModal != null && towerUpgradeModal.activeSelf)
        {
            towerUpgradeModal.SetActive(false);
            GameAudioManager.Instance?.PlayClick();
        }
    }

    private void RefreshTowerUpgradeModal()
    {
        if (towerUpgradeModal == null) return;
        var tower = ResolveFocusedTowerCluster();
        if (tower == null || tower.Level >= tower.MaxLevel || tower.IsUnderConstruction)
        {
            towerUpgradeModal.SetActive(false);
            return;
        }

        int curLv = Mathf.Max(1, tower.Level);
        int nextLv = curLv + 1;
        int curSlots = BuildingRules.GetUnlockedBreedingChambers(curLv);
        int nextSlots = BuildingRules.GetUnlockedBreedingChambers(nextLv);
        int curSpeed = BuildingRules.GetBreedingSpeedBonusPercent(curLv);
        int nextSpeed = BuildingRules.GetBreedingSpeedBonusPercent(nextLv);

        if (upgradeModalFromLevelText != null)
            upgradeModalFromLevelText.text = $"Lv. {curLv}";
        if (upgradeModalToLevelText != null)
            upgradeModalToLevelText.text = $"Lv. {nextLv}";

        bool gainsChamber = nextSlots > curSlots;
        if (upgradeModalChambersBeforeText != null)
            upgradeModalChambersBeforeText.text = gainsChamber
                ? $"• Chambers:  {curSlots}/3"
                : $"• Chambers:  {nextSlots}/3 unlocked";
        if (upgradeModalChambersArrowImg != null)
            upgradeModalChambersArrowImg.gameObject.SetActive(gainsChamber);
        if (upgradeModalChambersAfterText != null)
        {
            upgradeModalChambersAfterText.gameObject.SetActive(gainsChamber);
            if (gainsChamber)
                upgradeModalChambersAfterText.text = $"{nextSlots}/3 (+1 Chamber)";
        }

        if (upgradeModalSpeedBeforeText != null)
            upgradeModalSpeedBeforeText.text = $"• Breeding Duration:  -{curSpeed}%";
        if (upgradeModalSpeedArrowImg != null)
            upgradeModalSpeedArrowImg.gameObject.SetActive(true);
        if (upgradeModalSpeedAfterText != null)
        {
            upgradeModalSpeedAfterText.gameObject.SetActive(true);
            upgradeModalSpeedAfterText.text = $"-{nextSpeed}%";
        }

        BuildingUpgradeRequirement req = BuildingRules.GetConstructionRequirement(tower.BuildingTypeId, nextLv, tower.MaxLevel);
        if (upgradeModalTimeText != null)
            upgradeModalTimeText.text = $"Build Time: {BuildingRules.FormatDurationCompact(req.DurationSeconds)}";

        int rowCount = 0;
        if (upgradeModalCostList != null)
        {
            EconomyHUD.ClearChildren(upgradeModalCostList);
            if (req.Coins > 0)
            {
                int haveCoins = CurrencyWallet.Instance != null ? CurrencyWallet.Instance.Balance : 0;
                AddUpgradeCostRow(EconomyHUD.CoinSprite, "Coins", haveCoins, req.Coins);
                rowCount++;
            }
            for (int i = 0; i < req.Resources.Count; i++)
            {
                var stack = req.Resources[i];
                var res = ResourceCatalog.Find(stack.resourceId);
                string resName = res != null && !string.IsNullOrEmpty(res.resourceName) ? res.resourceName : stack.resourceId;
                int have = ResourceInventory.Instance != null ? ResourceInventory.Instance.GetAmount(stack.resourceId) : 0;
                AddUpgradeCostRow(res != null ? res.icon : null, resName, have, stack.amount);
                rowCount++;
            }
        }

        // Fit CostBox & Modal Card tightly around actual row count so rows never overflow the grey panel
        float costBoxH = Mathf.Max(56f, rowCount * 24f + Mathf.Max(0, rowCount - 1) * 6f + 22f);
        if (upgradeModalCostBoxRect != null)
            upgradeModalCostBoxRect.sizeDelta = new Vector2(420f, costBoxH);
        if (upgradeModalCardRect != null)
            upgradeModalCardRect.sizeDelta = new Vector2(468f, 306f + costBoxH);

        bool canAfford = BuildingRules.CanAffordRequirement(req, 0, out string failReason);
        if (upgradeModalErrorText != null)
            upgradeModalErrorText.text = canAfford ? string.Empty : failReason;

        if (btnConfirmTowerUpgrade != null)
            btnConfirmTowerUpgrade.interactable = canAfford;
        if (btnConfirmTowerUpgradeBg != null)
            btnConfirmTowerUpgradeBg.FillColor = canAfford ? LumiWorldUITheme.Primary : new Color(0.62f, 0.59f, 0.55f, 1f);
        if (btnConfirmTowerUpgradeText != null)
            btnConfirmTowerUpgradeText.text = canAfford ? $"Start Lv. {nextLv}" : "Insufficient";
    }

    private static void BuildUpgradePerkRow(
        RectTransform parent,
        string rowName,
        out TextMeshProUGUI beforeText,
        out Image arrowImg,
        out TextMeshProUGUI afterText)
    {
        GameObject rowObj = new GameObject(rowName, typeof(RectTransform), typeof(HorizontalLayoutGroup));
        rowObj.transform.SetParent(parent, false);
        RectTransform rt = rowObj.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(0f, 24f);

        var hlg = rowObj.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 8f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        beforeText = LumiWorldUITheme.CreateLabel(rt, "Before", "", 14f, LumiWorldUITheme.Text, headingFont: false, align: TextAlignmentOptions.MidlineLeft);
        beforeText.rectTransform.sizeDelta = new Vector2(120f, 24f);

        GameObject arrowObj = new GameObject("Arrow", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        arrowObj.transform.SetParent(rt, false);
        arrowObj.GetComponent<RectTransform>().sizeDelta = new Vector2(16f, 14f);
        var le = arrowObj.GetComponent<LayoutElement>();
        le.minWidth = 16f;
        le.preferredWidth = 16f;
        le.minHeight = 14f;
        le.preferredHeight = 14f;
        arrowImg = arrowObj.GetComponent<Image>();
        arrowImg.sprite = LumiWorldUITheme.GetRightArrowSprite();
        arrowImg.color = new Color(0.12f, 0.49f, 0.20f, 1f);
        arrowImg.preserveAspect = true;
        arrowImg.raycastTarget = false;

        afterText = LumiWorldUITheme.CreateLabel(rt, "After", "", 14f, new Color(0.12f, 0.49f, 0.20f, 1f), headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        afterText.rectTransform.sizeDelta = new Vector2(120f, 24f);
    }

    private void AddUpgradeCostRow(Sprite icon, string label, int have, int need)
    {
        bool ok = have >= need;
        GameObject rowObj = new GameObject("CostRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        rowObj.transform.SetParent(upgradeModalCostList, false);
        RectTransform rRt = rowObj.GetComponent<RectTransform>();
        rRt.sizeDelta = new Vector2(0f, 24f);

        var hlg = rowObj.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 10f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;

        GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        icObj.transform.SetParent(rRt, false);
        icObj.GetComponent<RectTransform>().sizeDelta = new Vector2(18f, 18f);
        Image ic = icObj.GetComponent<Image>();
        ic.sprite = icon;
        ic.preserveAspect = true;
        ic.color = icon != null ? Color.white : Color.clear;

        var nameLbl = LumiWorldUITheme.CreateLabel(rRt, "Name", label, 13.5f, LumiWorldUITheme.Text, headingFont: false, align: TextAlignmentOptions.MidlineLeft);
        nameLbl.rectTransform.sizeDelta = new Vector2(216f, 24f);

        var amtLbl = LumiWorldUITheme.CreateLabel(
            rRt, "Amount", $"{have} / {need}", 13.5f,
            ok ? LumiWorldUITheme.Success : LumiWorldUITheme.Error,
            headingFont: true, align: TextAlignmentOptions.MidlineRight);
        amtLbl.rectTransform.sizeDelta = new Vector2(142f, 24f);
    }

    private void OnConfirmTowerUpgradeClicked()
    {
        var tower = ResolveFocusedTowerCluster();
        if (tower == null || tower.Hexes.Count == 0 || SettlementClusterManager.Instance == null) return;

        if (!SettlementClusterManager.Instance.TryDirectUpgrade(tower.Hexes[0], out string reason))
        {
            if (upgradeModalErrorText != null && !string.IsNullOrEmpty(reason))
                upgradeModalErrorText.text = reason;
            RefreshTowerUpgradeModal();
            return;
        }

        CloseTowerUpgradeModal();
        RefreshShelfView();
    }

    private void OnTapChamberEmpty(int chamberIndex)
    {
        if (IsFocusedTowerUnderConstruction())
        {
            ShowTowerUpgradeLockedNotice();
            return;
        }
        activeChamberIndex = chamberIndex;
        selectedParentA = null;
        selectedParentB = null;
        activeRecipe = null;
        ShowView(1);
    }

    private void OnTapChamberBusy(int chamberIndex)
    {
        if (IsFocusedTowerUnderConstruction())
        {
            ShowTowerUpgradeLockedNotice();
            return;
        }
        activeChamberIndex = chamberIndex;
        var ch = BreedingManager.Instance?.GetChamber(chamberIndex);
        if (ch != null && ch.IsReady)
        {
            TriggerHatchSequence(chamberIndex, fromProgressView: false);
        }
        else
        {
            ShowView(2);
        }
    }

    private static CardData LoadOffspringCardBuildSafe(string resourceName, params string[] fallbackKeys)
    {
        if (!string.IsNullOrEmpty(resourceName))
        {
            CardData direct = Resources.Load<CardData>($"Cards/{resourceName}");
            if (direct == null && resourceName.Equals("Petaluff", StringComparison.OrdinalIgnoreCase))
            {
                direct = Resources.Load<CardData>("Cards/Caterpillar");
            }
            if (direct != null)
            {
                BreedingManager.EnsureCardFullyConfigured(direct);
                return direct;
            }
        }

        CardData resolved = BreedingManager.ResolveCardSafe(resourceName, fallbackKeys);
        if (resolved != null)
        {
            BreedingManager.EnsureCardFullyConfigured(resolved);
            return resolved;
        }

        return null;
    }

    public static BreedingRecipe GetRecipeDirect(CardData a, CardData b)
    {
        if (a == null || b == null) return null;
        string nameA = GetCreatureDisplayName(a);
        string nameB = GetCreatureDisplayName(b);
        if (string.IsNullOrEmpty(nameA) || string.IsNullOrEmpty(nameB)) return null;

        // Công thức lấy từ bảng chung BreedingManager.CanonicalRecipes để Creation Lab và BreedingManager không lệch nhau.
        BreedingManager.HybridRecipeSpec spec = BreedingManager.FindCanonicalRecipe(nameA, nameB);
        if (spec == null) return null;

        // Load REAL serialized CardData assets from Resources/Cards/ so cardImage & prefabToPlace work in standalone builds!
        return BreedingManager.CreateRecipeFromSpec(spec, a, b,
            res => LoadOffspringCardBuildSafe(res, res.ToLowerInvariant(), $"creature_{res.ToLowerInvariant()}"));
    }

    // ─── Setup View Refresh & Creature Selection ─────────────────────────────
    private void RefreshSetupView()
    {
        // 1. Refresh Slot A & Slot B display with CREATURE AVATARS
        if (selectedParentA != null)
        {
            slotParentAImg.sprite = GetCreatureAvatar(selectedParentA);
            slotParentAImg.color = Color.white;
            if (slotParentANameLbl != null) slotParentANameLbl.text = $"<b>{GetCreatureDisplayName(selectedParentA)}</b>";
            slotParentALbl.gameObject.SetActive(false);
        }
        else
        {
            slotParentAImg.sprite = null;
            slotParentAImg.color = Color.clear;
            if (slotParentANameLbl != null) slotParentANameLbl.text = "";
            slotParentALbl.gameObject.SetActive(true);
        }

        if (selectedParentB != null)
        {
            slotParentBImg.sprite = GetCreatureAvatar(selectedParentB);
            slotParentBImg.color = Color.white;
            if (slotParentBNameLbl != null) slotParentBNameLbl.text = $"<b>{GetCreatureDisplayName(selectedParentB)}</b>";
            slotParentBLbl.gameObject.SetActive(false);
        }
        else
        {
            slotParentBImg.sprite = null;
            slotParentBImg.color = Color.clear;
            if (slotParentBNameLbl != null) slotParentBNameLbl.text = "";
            slotParentBLbl.gameObject.SetActive(true);
        }

        // 2. Check recipe parameters & catalyst eligibility
        activeRecipe = (selectedParentA != null && selectedParentB != null)
            ? GetRecipeDirect(selectedParentA, selectedParentB)
            : null;

        bool hasValidPair = (selectedParentA != null && selectedParentB != null && activeRecipe != null);
        bool catalystsAllowed = activeRecipe == null || activeRecipe.HasMultiTierOffspring;

        int silverOwned = BreedingManager.GetOwnedCatalystCount(BreedingCatalystType.Silver);
        int goldOwned = BreedingManager.GetOwnedCatalystCount(BreedingCatalystType.Gold);
        if (!catalystsAllowed ||
            (selectedCatalyst == BreedingCatalystType.Silver && silverOwned <= 0) ||
            (selectedCatalyst == BreedingCatalystType.Gold && goldOwned <= 0))
        {
            selectedCatalyst = BreedingCatalystType.None;
        }
        RefreshCatalystStripUI(silverOwned, goldOwned, catalystsAllowed);

        if (hasValidPair)
        {
            float mult = BreedingManager.Instance != null ? BreedingManager.Instance.GetDurationMultiplier() : 1f;
            int speedPct = BreedingManager.Instance != null ? BreedingManager.Instance.GetSpeedBonusPercent() : 0;
            float scaledSec = activeRecipe.incubationSeconds * mult;
            string durStr = BuildingRules.FormatDurationCompact(scaledSec);
            if (speedPct > 0) durStr += $" (-{speedPct}%)";

            if (valSuccessRateText != null) valSuccessRateText.text = activeRecipe.GetSuccessRateSummary(selectedCatalyst);
            if (valDurationText != null)    valDurationText.text = $"<b>{durStr}</b>";
            if (valCostText != null)        valCostText.text = $"<b>{activeRecipe.feeCoins}</b>";
            if (coinIconObj != null)
            {
                coinIconObj.SetActive(true);
                if (valCostText != null)
                    ((RectTransform)coinIconObj.transform).anchoredPosition =
                        new Vector2(StatValueRight - valCostText.GetPreferredValues(valCostText.text).x - 4f, -115f);
            }
        }
        else
        {
            // When no pair selected, do NOT display any numbers/fee info
            if (valSuccessRateText != null) valSuccessRateText.text = "";
            if (valDurationText != null)    valDurationText.text = "";
            if (valCostText != null)        valCostText.text = "";
            if (coinIconObj != null)        coinIconObj.SetActive(false);
        }

        UpdateInfoNoticeRates();

        // Confirm button enabled only if both parents selected
        bool canConfirm = hasValidPair;
        if (btnConfirmBreed != null) btnConfirmBreed.interactable = canConfirm;
        if (confirmBtnCanvasGroup != null) confirmBtnCanvasGroup.alpha = canConfirm ? 1f : 0.45f;

        // 3. Populate creature cards in Left Column (Only owned creatures!)
        PopulateCreatureSelectionList();
    }

    private void PopulateCreatureSelectionList()
    {
        if (creatureGridContent == null) return;

        // Clear old list items
        foreach (var item in creatureSelectCards)
        {
            if (item != null && item.gameObject != null)
            {
                item.gameObject.SetActive(false);
                Destroy(item.gameObject);
            }
        }
        creatureSelectCards.Clear();

        // Get all unique creature cards currently held in player's hand
        List<CardData> ownedCreatures = GetOwnedCreatureCards();
        if (emptyCreaturesLabel != null)
        {
            emptyCreaturesLabel.gameObject.SetActive(ownedCreatures.Count == 0);
        }
        string selA_Canon = GetCreatureDisplayName(selectedParentA);
        string selB_Canon = GetCreatureDisplayName(selectedParentB);

        foreach (var card in ownedCreatures)
        {
            if (card == null) continue;

            try
            {
                string cardCanon = GetCreatureDisplayName(card);
                bool isSelectedA = !string.IsNullOrEmpty(selA_Canon) && cardCanon.Equals(selA_Canon, StringComparison.OrdinalIgnoreCase);
                bool isSelectedB = !string.IsNullOrEmpty(selB_Canon) && cardCanon.Equals(selB_Canon, StringComparison.OrdinalIgnoreCase);
                bool isSelected = isSelectedA || isSelectedB;
                bool isDimmed = false;

                if (selectedParentA == null && selectedParentB == null)
                {
                    isDimmed = !HasValidBreedingRecipe(card);
                }
                else if (selectedParentA != null && selectedParentB == null)
                {
                    if (isSelectedA) isDimmed = false;
                    else isDimmed = !AreBreedingPartners(selectedParentA, card);
                }
                else if (selectedParentB != null && selectedParentA == null)
                {
                    if (isSelectedB) isDimmed = false;
                    else isDimmed = !AreBreedingPartners(selectedParentB, card);
                }
                else
                {
                    // Both parents selected
                    isDimmed = !isSelected;
                }

                var item = CreateCreatureAvatarTile(creatureGridContent, card, isSelected, isDimmed);
                creatureSelectCards.Add(item);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CreationLabUI] Error creating avatar tile for {card?.cardName}: {ex.Message}");
            }
        }

        // Force layout rebuild so tiles immediately layout properly in the grid
        Canvas.ForceUpdateCanvases();
        if (creatureGridContent != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(creatureGridContent);
        }
    }

    public static bool IsOffspringOrHybrid(CardData card)
    {
        if (card == null) return false;
        string combined = $"{card.cardID} {card.cardName} {card.name}".ToLowerInvariant();
        // 12 thú lai hiện tại, cộng 7 thú lai cũ (save chưa đổi) để chúng không bị coi là bố mẹ lai được
        return BreedingManager.IsNewHybridKey(combined) || ObsoleteHybridMigration.ContainsObsoleteHybridName(combined);
    }

    public static bool IsKnownBreedingParent(CardData card)
    {
        if (card == null) return false;
        if (IsOffspringOrHybrid(card)) return false;

        string id = (card.cardID ?? "").ToLowerInvariant();
        string name = (card.cardName ?? "").ToLowerInvariant();
        string an = (card.name ?? "").ToLowerInvariant();

        // Fox (Cáo lửa) is a wild creature without any breeding recipe - strictly reject!
        if (id == "creature_fox" || name == "fox" || an == "fox" || id.Contains("cáo") || name.Contains("cáo"))
        {
            if (!id.Contains("fernkin") && !id.Contains("grassfox") && !name.Contains("fernkin"))
                return false;
        }

        // Cow is a farm animal, not Highland Cow (Heathorn)
        if (id == "creature_cow" || name == "cow" || an == "cow")
            return false;

        // Dragonfly, Crab, Grasshopper, Pufferfish are non-breeding wild creatures
        if (id.Contains("dragonfly") || name.Contains("dragonfly") || an.Contains("dragonfly") ||
            id.Contains("mossycrab") || name.Contains("mossycrab") || an.Contains("mossycrab") ||
            id.Contains("grasshopper") || name.Contains("grasshopper") || an.Contains("grasshopper") ||
            id.Contains("pufferfish") || name.Contains("pufferfish") || an.Contains("pufferfish"))
            return false;

        // The 12 valid breeding parents across the 6 pairs
        if (id.Contains("dandrift") || name.Contains("dandrift") || an.Contains("dandrift") || id.Contains("flowerdog") || name.Contains("flowerdog")) return true;
        if (id.Contains("heathorn") || name.Contains("heathorn") || an.Contains("heathorn") || id.Contains("highlandcow") || name.Contains("highlandcow")) return true;
        if (id.Contains("galume") || name.Contains("galume") || an.Contains("galume") || id.Contains("peacock") || name.Contains("peacock")) return true;
        if (id.Contains("spriglide") || name.Contains("spriglide") || an.Contains("spriglide") || id.Contains("flyingsquirrel") || name.Contains("squirrel")) return true;
        if (id.Contains("fernkin") || name.Contains("fernkin") || an.Contains("fernkin") || id.Contains("grassfox") || name.Contains("grassfox")) return true;
        if (id.Contains("pebbara") || name.Contains("pebbara") || an.Contains("pebbara") || id.Contains("capybara") || name.Contains("capybara")) return true;
        if (id.Contains("lotelle") || name.Contains("lotelle") || an.Contains("lotelle") || id.Contains("swan") || name.Contains("swan") || id.Contains("lotusswan")) return true;
        if (id.Contains("rivlet") || name.Contains("rivlet") || an.Contains("rivlet") || id.Contains("mudskipper") || name.Contains("mudskipper") || id.Contains("otter")) return true;
        if (id.Contains("puddleaf") || name.Contains("puddleaf") || an.Contains("puddleaf") || id.Contains("blossomfrog") || name.Contains("blossomfrog") || (id.Contains("frog") && !id.Contains("raincroak") && !id.Contains("reedle"))) return true;
        if (id.Contains("heliko") || name.Contains("heliko") || an.Contains("heliko") || id.Contains("parrot") || name.Contains("parrot")) return true;
        if (id.Contains("bramblet") || name.Contains("bramblet") || an.Contains("bramblet") || id.Contains("deer") || name.Contains("deer")) return true;
        if (id.Contains("petaluff") || name.Contains("petaluff") || an.Contains("petaluff") || id.Contains("caterpillar") || name.Contains("caterpillar")) return true;

        return false;
    }

    public static bool AreBreedingPartners(CardData a, CardData b)
    {
        if (a == null || b == null) return false;

        string nameA = GetCreatureDisplayName(a);
        string nameB = GetCreatureDisplayName(b);
        if (string.IsNullOrEmpty(nameA) || string.IsNullOrEmpty(nameB)) return false;

        return BreedingManager.FindCanonicalRecipe(nameA, nameB) != null;
    }

    public static bool HasValidBreedingRecipe(CardData card)
    {
        if (card == null) return false;
        if (IsOffspringOrHybrid(card)) return false;

        string id = (card.cardID ?? "").ToLowerInvariant();
        string name = (card.cardName ?? "").ToLowerInvariant();
        string assetName = (card.name ?? "").ToLowerInvariant();

        // Fox (Cáo lửa) is a wild creature without any breeding recipe - strictly reject!
        if (id == "creature_fox" || name == "fox" || assetName == "fox" || id.Contains("cáo") || name.Contains("cáo"))
        {
            if (!id.Contains("fernkin") && !id.Contains("grassfox") && !name.Contains("fernkin"))
                return false;
        }

        // Cow is a farm animal, not Highland Cow (Heathorn)
        if (id == "creature_cow" || name == "cow" || assetName == "cow")
            return false;

        // Dragonfly, Crab, Grasshopper, Pufferfish are non-breeding wild creatures
        if (id.Contains("dragonfly") || name.Contains("dragonfly") || assetName.Contains("dragonfly") ||
            id.Contains("mossycrab") || name.Contains("mossycrab") || assetName.Contains("mossycrab") ||
            id.Contains("grasshopper") || name.Contains("grasshopper") || assetName.Contains("grasshopper") ||
            id.Contains("pufferfish") || name.Contains("pufferfish") || assetName.Contains("pufferfish"))
            return false;

        return IsKnownBreedingParent(card);
    }

    private List<CardData> GetOwnedCreatureCards()
    {
        var result = new List<CardData>();
        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void TryAddCard(CardData c)
        {
            if (c == null) return;
            if (!HasValidBreedingRecipe(c)) return;
            string canon = GetCreatureDisplayName(c);
            if (!string.IsNullOrEmpty(canon) && seenKeys.Add(canon))
            {
                result.Add(c);
            }
        }

        bool hasLiveHand = CardDeskController.Instance != null;

        // Source 1: Check CardDeskController held cards (exact cards currently in player's hand)
        if (hasLiveHand)
        {
            try
            {
                var held = CardDeskController.Instance.GetHeldCards();
                if (held != null)
                {
                    foreach (var pair in held)
                    {
                        if (pair.Key != null && pair.Value > 0)
                        {
                            TryAddCard(pair.Key);
                        }
                    }
                }
            }
            catch { }
        }

        // Source 2: Search CardUI components in the hand tray with Count > 0
        try
        {
            var cardUIs = FindObjectsByType<CardUI>(FindObjectsInactive.Include);
            if (cardUIs != null && cardUIs.Length > 0)
            {
                foreach (var cui in cardUIs)
                {
                    if (cui == null || cui.CardData == null || cui.Count <= 0) continue;
                    TryAddCard(cui.CardData);
                }
            }
        }
        catch { }

        // Fallback only when CardDeskController is not yet initialized in scene
        if (!hasLiveHand)
        {
            try
            {
                var handCreatures = HandCards.Creatures();
                if (handCreatures != null)
                {
                    foreach (var pair in handCreatures)
                    {
                        if (pair.Key != null && pair.Value > 0)
                        {
                            TryAddCard(pair.Key);
                        }
                    }
                }
            }
            catch { }

            try
            {
                if (EconomySaveSystem.Instance != null && EconomySaveSystem.Instance.SavedHand != null)
                {
                    CardCatalog catalog = WorldSaveSystem.Instance != null ? WorldSaveSystem.Instance.Cards : Resources.Load<CardCatalog>("CardCatalog");
                    foreach (var stack in EconomySaveSystem.Instance.SavedHand)
                    {
                        if (stack == null || stack.count <= 0 || string.IsNullOrEmpty(stack.cardId)) continue;
                        CardData c = catalog != null ? catalog.Find(stack.cardId) : null;
                        if (c == null) c = BreedingManager.ResolveCardSafe(stack.cardId, stack.cardId);
                        TryAddCard(c);
                    }
                }
            }
            catch { }
        }

        // Sort canonical species by pairs so partners are displayed side by side
        var order = new List<string> {
            "Bramblet", "Petaluff", "Dandrift", "Heathorn",
            "Galume", "Spriglide", "Fernkin", "Pebbara",
            "Lotelle", "Rivlet", "Puddleaf", "Heliko"
        };
        result.Sort((a, b) => {
            int idxA = order.IndexOf(GetCreatureDisplayName(a));
            int idxB = order.IndexOf(GetCreatureDisplayName(b));
            if (idxA < 0) idxA = 999;
            if (idxB < 0) idxB = 999;
            int cmp = idxA.CompareTo(idxB);
            return cmp != 0 ? cmp : string.Compare(a.cardName, b.cardName, StringComparison.OrdinalIgnoreCase);
        });

        return result;
    }

    private CreatureSelectCardItem CreateCreatureAvatarTile(RectTransform parent, CardData card, bool isSelected, bool isDimmed)
    {
        GameObject itemGo = new GameObject($"Tile_{card.cardName}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CanvasGroup));
        itemGo.transform.SetParent(parent, false);
        RectTransform rect = itemGo.GetComponent<RectTransform>();
        rect.localScale = Vector3.one;
        rect.localPosition = Vector3.zero;
        rect.sizeDelta = new Vector2(78f, 88f);

        Image bg = itemGo.GetComponent<Image>();
        Sprite roundSp = EconomyHUD.RoundedSprite ?? LumiWorldUITheme.GetCapsuleSprite(16);
        bg.sprite = roundSp;
        bg.type = (roundSp != null && roundSp.border != Vector4.zero) ? Image.Type.Sliced : Image.Type.Simple;
        bg.color = isSelected ? new Color(0.85f, 0.96f, 0.85f, 1f) : new Color(0.96f, 0.95f, 0.92f, 1f);

        CanvasGroup cg = itemGo.GetComponent<CanvasGroup>();
        cg.alpha = isDimmed ? 0.35f : 1f;

        Button btn = itemGo.GetComponent<Button>();
        btn.interactable = !isDimmed || isSelected;
        AddButtonFeedback(btn);
        btn.onClick.AddListener(() => OnClickCreatureCardItem(card));

        // Highlight border
        if (isSelected)
        {
            Outline outline = itemGo.AddComponent<Outline>();
            outline.effectColor = GreenSuccess;
            outline.effectDistance = new Vector2(2.5f, 2.5f);
        }

        // Chibi Creature Avatar (from Portraits folder)
        RectTransform avtRect = EconomyHUD.CreateRect("Avatar", rect);
        avtRect.anchorMin = avtRect.anchorMax = avtRect.pivot = new Vector2(0.5f, 1f);
        avtRect.anchoredPosition = new Vector2(0f, -4f);
        avtRect.sizeDelta = new Vector2(50f, 50f);
        Image avtImg = avtRect.gameObject.AddComponent<Image>();
        Sprite avtSprite = GetCreatureAvatar(card) ?? card.cardImage;
        avtImg.sprite = avtSprite;
        avtImg.preserveAspect = true;
        avtImg.color = avtSprite != null ? Color.white : Color.clear;

        // Name text below avatar
        TextMeshProUGUI nameLbl = EconomyHUD.CreateText("Name", rect, 10f, TextDark, TextAlignmentOptions.Center);
        nameLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
        nameLbl.rectTransform.anchorMax = new Vector2(1f, 0f);
        nameLbl.rectTransform.pivot = new Vector2(0.5f, 0f);
        nameLbl.rectTransform.anchoredPosition = new Vector2(0f, 4f);
        nameLbl.rectTransform.sizeDelta = new Vector2(0f, 20f);
        nameLbl.text = $"<b>{GetCreatureDisplayName(card)}</b>";

        var widget = itemGo.AddComponent<CreatureSelectCardItem>();
        widget.cardData = card;
        return widget;
    }

    public static string GetCreatureDisplayName(CardData card)
    {
        if (card == null) return "";
        string id = (card.cardID ?? "").ToLowerInvariant();
        string nm = (card.cardName ?? "").ToLowerInvariant();
        string an = (card.name ?? "").ToLowerInvariant();

        // 12 Hybrids (Starter + Wet)
        if (id.Contains("florawisp") || nm.Contains("florawisp") || an.Contains("florawisp")) return "Florawisp";
        if (id.Contains("breezehorn") || nm.Contains("breezehorn") || an.Contains("breezehorn")) return "Breezehorn";
        if (id.Contains("silenepuff") || nm.Contains("silenepuff") || an.Contains("silenepuff")) return "Silenepuff";
        if (id.Contains("prismagale") || nm.Contains("prismagale") || an.Contains("prismagale")) return "Prismagale";
        if (id.Contains("pinepang") || nm.Contains("pinepang") || an.Contains("pinepang")) return "Pinepang";
        if (id.Contains("sylvaegis") || nm.Contains("sylvaegis") || an.Contains("sylvaegis")) return "Sylvaegis";
        if (id.Contains("rilljay") || nm.Contains("rilljay") || an.Contains("rilljay")) return "Rilljay";
        if (id.Contains("karstshell") || nm.Contains("karstshell") || an.Contains("karstshell")) return "Karstshell";
        if (id.Contains("koipetal") || nm.Contains("koipetal") || an.Contains("koipetal")) return "Koipetal";
        if (id.Contains("seraphin") || nm.Contains("seraphin") || an.Contains("seraphin")) return "Seraphin";
        if (id.Contains("quetzalcroak") || nm.Contains("quetzalcroak") || an.Contains("quetzalcroak")) return "Quetzalcroak";
        if (id.Contains("tropiflora") || nm.Contains("tropiflora") || an.Contains("tropiflora")) return "Tropiflora";

        // Base Species (English Canonical Game Names)
        if (id.Contains("bramblet") || nm.Contains("bramblet") || an.Contains("bramblet") || nm.Contains("nai") || an.Contains("deer") || id.Contains("deer")) return "Bramblet";
        if (id.Contains("petaluff") || nm.Contains("petaluff") || an.Contains("petaluff") || nm.Contains("sâu") || nm.Contains("sau") || an.Contains("caterpillar") || id.Contains("caterpillar")) return "Petaluff";
        if (id.Contains("lotelle") || nm.Contains("lotelle") || an.Contains("lotelle") || nm.Contains("thiên nga") || nm.Contains("thien nga") || an.Contains("swan") || id.Contains("swan")) return "Lotelle";
        if (id.Contains("rivlet") || nm.Contains("rivlet") || an.Contains("rivlet") || id.Contains("otter") || nm.Contains("rái cá") || nm.Contains("rai ca") || an.Contains("otter")) return "Rivlet";
        if (id.Contains("reedle") || nm.Contains("reedle") || an.Contains("reedle") || id.Contains("mudskipper") || nm.Contains("thòi lòi") || nm.Contains("thoi loi") || an.Contains("mudskipper")) return "Reedle";
        if (id.Contains("puddleaf") || nm.Contains("puddleaf") || an.Contains("puddleaf") || id.Contains("blossomfrog") || id.Contains("frog") || nm.Contains("ếch") || nm.Contains("ech") || an.Contains("frog")) return "Puddleaf";
        if (id.Contains("heathorn") || nm.Contains("heathorn") || an.Contains("heathorn") || nm.Contains("bò lông") || nm.Contains("bo long") || an.Contains("highland") || id.Contains("highland") || id.Contains("cow_1") || (id.Contains("cow") && !id.Contains("croak"))) return "Heathorn";
        if (id.Contains("spriglide") || nm.Contains("spriglide") || an.Contains("spriglide") || nm.Contains("sóc") || nm.Contains("soc") || an.Contains("squirrel") || id.Contains("squirrel")) return "Spriglide";
        if (id.Contains("galume") || nm.Contains("galume") || an.Contains("galume") || nm.Contains("công") || nm.Contains("cong") || an.Contains("peacock") || id.Contains("peacock")) return "Galume";
        if (id.Contains("dandrift") || nm.Contains("dandrift") || an.Contains("dandrift") || id.Contains("flowerdog") || nm.Contains("chó hoa") || nm.Contains("cho hoa") || an.Contains("flowerdog")) return "Dandrift";
        if (id.Contains("pebbara") || nm.Contains("pebbara") || an.Contains("pebbara") || id.Contains("capybara") || nm.Contains("capybara") || an.Contains("capybara")) return "Pebbara";
        if (id.Contains("craggle") || nm.Contains("craggle") || an.Contains("craggle") || id.Contains("crab") || an.Contains("crab")) return "Craggle";
        if (id.Contains("iriwing") || nm.Contains("iriwing") || an.Contains("iriwing") || nm.Contains("chuồn") || nm.Contains("chuon") || an.Contains("dragonfly") || id.Contains("dragonfly")) return "Iriwing";
        if (id.Contains("frondle") || nm.Contains("frondle") || an.Contains("frondle") || id.Contains("grasshopper") || nm.Contains("châu chấu") || nm.Contains("chau chau") || an.Contains("grasshopper")) return "Frondle";
        if (id.Contains("fernkin") || nm.Contains("fernkin") || an.Contains("fernkin") || id.Contains("grassfox") || an.Contains("grassfox")) return "Fernkin";
        if (id.Contains("heliko") || nm.Contains("heliko") || an.Contains("heliko") || id.Contains("parrot") || nm.Contains("vẹt") || an.Contains("parrot")) return "Heliko";

        return card.cardName ?? card.name;
    }

    private void OnClickCreatureCardItem(CardData card)
    {
        if (card == null) return;
        string cardName = GetCreatureDisplayName(card);
        string aName = GetCreatureDisplayName(selectedParentA);
        string bName = GetCreatureDisplayName(selectedParentB);

        // If clicking currently selected Parent A -> deselect A
        if (!string.IsNullOrEmpty(aName) && cardName.Equals(aName, StringComparison.OrdinalIgnoreCase))
        {
            selectedParentA = null;
        }
        // If clicking currently selected Parent B -> deselect B
        else if (!string.IsNullOrEmpty(bName) && cardName.Equals(bName, StringComparison.OrdinalIgnoreCase))
        {
            selectedParentB = null;
        }
        else
        {
            // Neither selected yet
            if (selectedParentA == null && selectedParentB == null)
            {
                selectedParentA = card;
            }
            else if (selectedParentA != null && selectedParentB == null)
            {
                // If partner of A, assign to B; otherwise replace A
                if (AreBreedingPartners(selectedParentA, card))
                {
                    selectedParentB = card;
                }
                else
                {
                    selectedParentA = card;
                }
            }
            else if (selectedParentB != null && selectedParentA == null)
            {
                // If partner of B, assign to A; otherwise replace B
                if (AreBreedingPartners(selectedParentB, card))
                {
                    selectedParentA = card;
                }
                else
                {
                    selectedParentB = card;
                }
            }
            else
            {
                // Both are already filled: if clicking another creature, start fresh with A = card
                selectedParentA = card;
                selectedParentB = null;
            }
        }

        RefreshSetupView();
    }

    private void UnselectParent(bool isParentA)
    {
        if (isParentA) selectedParentA = null;
        else selectedParentB = null;
        RefreshSetupView();
    }

    private void ToggleInfoNotice()
    {
        if (infoNoticeObj == null)
        {
            GameDialogUI.ShowNotice("98% chance for Common creature, 1.5% for Epic, 0.5% for Legendary.", title: "Breeding Rates");
            return;
        }
        bool willShow = !infoNoticeObj.activeSelf;
        ShowInfoNotice(willShow);
    }

    private void ShowInfoNotice(bool show)
    {
        if (infoNoticeCoroutine != null)
        {
            StopCoroutine(infoNoticeCoroutine);
            infoNoticeCoroutine = null;
        }

        if (infoNoticeBackdrop != null)
        {
            infoNoticeBackdrop.SetActive(show);
        }

        if (infoNoticeObj != null)
        {
            infoNoticeObj.SetActive(show);
            if (show)
            {
                GameAudioManager.Instance?.PlayClick();
                infoNoticeCoroutine = StartCoroutine(AutoDismissInfoNotice(5f));
            }
        }
    }

    private IEnumerator AutoDismissInfoNotice(float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        if (infoNoticeObj != null && infoNoticeObj.activeSelf)
        {
            infoNoticeObj.SetActive(false);
        }
        if (infoNoticeBackdrop != null && infoNoticeBackdrop.activeSelf)
        {
            infoNoticeBackdrop.SetActive(false);
        }
        infoNoticeCoroutine = null;
    }

    private void RefreshCatalystStripUI(int silverOwned, int goldOwned, bool catalystsAllowed)
    {
        if (lblCatalystSilver != null) lblCatalystSilver.text = $"<b>Silver ({silverOwned})</b>";
        if (lblCatalystGold != null) lblCatalystGold.text = $"<b>Gold ({goldOwned})</b>";

        Color inactiveBg = new Color(0.90f, 0.87f, 0.82f, 1f);
        Color lockedBg = new Color(0.86f, 0.84f, 0.80f, 0.45f);
        Color activeNone = new Color(0.74f, 0.85f, 0.72f, 1f);
        Color activeSilver = new Color(0.75f, 0.88f, 0.98f, 1f);
        Color activeGold = new Color(0.98f, 0.88f, 0.56f, 1f);
        Color lockedText = new Color(TextDark.r, TextDark.g, TextDark.b, 0.38f);

        if (btnCatalystSilver != null) btnCatalystSilver.interactable = catalystsAllowed;
        if (btnCatalystGold != null) btnCatalystGold.interactable = catalystsAllowed;

        if (bgCatalystNone != null) bgCatalystNone.color = selectedCatalyst == BreedingCatalystType.None ? activeNone : inactiveBg;
        if (bgCatalystSilver != null)
            bgCatalystSilver.color = !catalystsAllowed ? lockedBg : (selectedCatalyst == BreedingCatalystType.Silver ? activeSilver : inactiveBg);
        if (bgCatalystGold != null)
            bgCatalystGold.color = !catalystsAllowed ? lockedBg : (selectedCatalyst == BreedingCatalystType.Gold ? activeGold : inactiveBg);

        if (lblCatalystSilver != null) lblCatalystSilver.color = catalystsAllowed ? TextDark : lockedText;
        if (lblCatalystGold != null) lblCatalystGold.color = catalystsAllowed ? TextDark : lockedText;
    }

    private void UpdateInfoNoticeRates()
    {
        if (infoNoticeText == null) return;
        if (activeRecipe != null && !activeRecipe.HasMultiTierOffspring)
        {
            string goodName = activeRecipe.offspring != null ? GetCreatureDisplayName(activeRecipe.offspring) : "offspring";
            infoNoticeText.text = $"<color=#A3E635><b>100%</b> {goodName}</color>  •  Catalysts disabled (single outcome)";
            return;
        }
        if (selectedCatalyst == BreedingCatalystType.Silver)
            infoNoticeText.text = "<color=#A3E635><b>92%</b> Common</color>  •  <color=#70C7FF><b>6%</b> Epic (×3)</color>  •  <color=#FFD700><b>2%</b> Legendary</color>";
        else if (selectedCatalyst == BreedingCatalystType.Gold)
            infoNoticeText.text = "<color=#A3E635><b>88%</b> Common</color>  •  <color=#70C7FF><b>6%</b> Epic (×3)</color>  •  <color=#FFD700><b>6%</b> Legendary (×3)</color>";
        else
            infoNoticeText.text = "<color=#A3E635><b>96%</b> Common</color>  •  <color=#70C7FF><b>2%</b> Epic</color>  •  <color=#FFD700><b>2%</b> Legendary</color>";
    }

    public static bool TryConfirmBreed(
        BreedingManager manager,
        CurrencyWallet wallet,
        int chamberIndex,
        CardData parentA,
        CardData parentB,
        BreedingRecipe recipe,
        out string notice)
    {
        return TryConfirmBreed(manager, wallet, chamberIndex, parentA, parentB, recipe, BreedingCatalystType.None, out notice);
    }

    public static bool TryConfirmBreed(
        BreedingManager manager,
        CurrencyWallet wallet,
        int chamberIndex,
        CardData parentA,
        CardData parentB,
        BreedingRecipe recipe,
        BreedingCatalystType catalyst,
        out string notice)
    {
        notice = null;
        if (parentA == null || parentB == null) return false;

        int fee = recipe != null ? recipe.feeCoins : 50;
        if (wallet != null && !wallet.CanAfford(fee))
        {
            notice = $"Not enough coins! You need {fee} Coins to start breeding.";
            return false;
        }

        // Start breeding first (G-05-6: charge fee only after StartBreeding succeeds)
        bool started = manager != null && manager.StartBreeding(chamberIndex, parentA, parentB, recipe, catalyst);
        if (!started)
        {
            return false;
        }

        if (wallet != null)
        {
            wallet.TrySpend(fee, CoinReason.PlacementFee);
        }
        return true;
    }

    private void OnConfirmBreedClicked()
    {
        if (IsFocusedTowerUnderConstruction())
        {
            ShowTowerUpgradeLockedNotice();
            return;
        }
        if (selectedParentA == null || selectedParentB == null) return;

        var rec = activeRecipe ?? GetRecipeDirect(selectedParentA, selectedParentB);
        bool started = TryConfirmBreed(
            BreedingManager.Instance,
            CurrencyWallet.Instance,
            activeChamberIndex,
            selectedParentA,
            selectedParentB,
            rec,
            selectedCatalyst,
            out string notice);

        if (!string.IsNullOrEmpty(notice))
        {
            GameDialogUI.ShowNotice(notice);
        }
        if (!started)
        {
            return;
        }

        // Reset selected parent & catalyst variables only after breeding succeeds
        selectedParentA = null;
        selectedParentB = null;
        selectedCatalyst = BreedingCatalystType.None;
        ShowView(2); // Go to In-Progress view
    }

    private void ConsumeCardFromHand(CardData card)
    {
        if (card == null) return;
        var desk = CardDeskController.Instance;
        var cardUIs = FindObjectsByType<CardUI>(FindObjectsInactive.Include);

        bool removed = false;
        if (cardUIs != null)
        {
            foreach (var cui in cardUIs)
            {
                if (cui == null || cui.CardData == null || cui.Count <= 0) continue;
                bool isMatch = (cui.CardData == card)
                    || (!string.IsNullOrEmpty(card.cardID) && string.Equals(cui.CardData.cardID, card.cardID, StringComparison.OrdinalIgnoreCase))
                    || (!string.IsNullOrEmpty(card.cardName) && string.Equals(cui.CardData.cardName, card.cardName, StringComparison.OrdinalIgnoreCase))
                    || (IsDeer(card) && IsDeer(cui.CardData))
                    || (IsCaterpillar(card) && IsCaterpillar(cui.CardData));

                if (isMatch)
                {
                    if (desk != null)
                    {
                        desk.RemoveCard(cui.gameObject);
                    }
                    else
                    {
                        if (cui.Count > 1) cui.SetCount(cui.Count - 1);
                        else Destroy(cui.gameObject);
                    }
                    removed = true;
                    break;
                }
            }
        }

        if (!removed && desk != null)
        {
            if (!string.IsNullOrEmpty(card.cardID) && desk.TakeCardsWithoutSaving(card.cardID, 1)) return;
            desk.TakeCardsWithoutSaving(card.name, 1);
        }
    }

    // ─────────────────────── View 2: Progress Refresh ────────────────────────
    private void RefreshProgressView()
    {
        var ch = BreedingManager.Instance?.GetChamber(activeChamberIndex);
        if (ch == null || ch.IsEmpty)
        {
            ShowView(0);
            return;
        }

        if (progressCardImage != null)
        {
            progressCardImage.sprite = spBreedingEgg;
        }

        if (progressSlider != null)
        {
            progressSlider.value = ch.progress;
        }

        if (progressPercentText != null)
        {
            int pct = Mathf.Clamp(Mathf.RoundToInt(ch.progress * 100f), 0, 100);
            progressPercentText.text = $"{pct}%";
        }

        if (progressTimeRemainingText != null)
        {
            if (ch.IsReady)
            {
                progressTimeRemainingText.text = "<color=black><b>Incubation Complete! Tap egg to hatch!</b></color>";
            }
            else
            {
                progressTimeRemainingText.text = $"Remaining Time: <b>{ch.FormatTimeRemaining()}</b>";
            }
        }

        if (btnSpeedUp != null)
        {
            btnSpeedUp.gameObject.SetActive(ch.IsBusy && !ch.IsReady);
        }

        if (progressHatchGuideText != null)
        {
            progressHatchGuideText.gameObject.SetActive(ch.IsReady);
        }
    }

    private void OnTapProgressEgg()
    {
        var ch = BreedingManager.Instance?.GetChamber(activeChamberIndex);
        if (ch != null && ch.IsReady)
        {
            TriggerHatchSequence(activeChamberIndex, fromProgressView: true);
        }
    }

    private int GetCurrentSpeedUpGemCost()
    {
        var ch = BreedingManager.Instance?.GetChamber(activeChamberIndex);
        float remaining = ch != null ? ch.RemainingSeconds : 0f;
        return BreedingManager.GetDynamicSpeedUpGemCost(remaining);
    }

    private void OnSpeedUpClicked()
    {
        if (IsFocusedTowerUnderConstruction())
        {
            ShowTowerUpgradeLockedNotice();
            return;
        }
        if (speedUpDialog != null)
        {
            int gemCost = GetCurrentSpeedUpGemCost();
            if (speedUpGemsTitleText != null) speedUpGemsTitleText.text = $"<b>{gemCost} Gems</b>";
            if (speedUpGemsSubText != null)
            {
                speedUpGemsSubText.gameObject.SetActive(true);
                speedUpGemsSubText.text = "1 Gem / 3 min • Instant";
            }
            speedUpDialog.SetActive(true);
            speedUpDialog.transform.SetAsLastSibling();
        }
    }

    private void OnSpeedUpWithCoins()
    {
        if (IsFocusedTowerUnderConstruction())
        {
            if (speedUpDialog != null) speedUpDialog.SetActive(false);
            ShowTowerUpgradeLockedNotice();
            return;
        }
        const int speedUpCost = 300;
        var wallet = CurrencyWallet.Instance;
        if (wallet == null || !wallet.CanAfford(speedUpCost) || !wallet.TrySpend(speedUpCost, CoinReason.PlacementFee))
        {
            GameDialogUI.ShowNotice($"Not enough coins! Need {speedUpCost} Coins to speed up.");
            return;
        }

        if (speedUpDialog != null) speedUpDialog.SetActive(false);
        ApplySpeedUpBoost("300 Coins");
    }

    private bool gemSpeedUpInFlight;

    public static string BuildSpeedUpIdempotencyScope(int chamberIndex, BreedingChamberState chamber)
    {
        if (chamber == null) return $"speedup:{chamberIndex}";
        string a = chamber.parentA != null ? chamber.parentA.cardID : "none";
        string b = chamber.parentB != null ? chamber.parentB.cardID : "none";
        string r = chamber.recipe != null ? chamber.recipe.name : "none";
        int total = Mathf.RoundToInt(chamber.totalSeconds);
        return $"speedup:{chamberIndex}:{a}:{b}:{r}:{total}";
    }

    private void OnSpeedUpWithGems()
    {
        if (gemSpeedUpInFlight) return;
        if (IsFocusedTowerUnderConstruction())
        {
            if (speedUpDialog != null) speedUpDialog.SetActive(false);
            ShowTowerUpgradeLockedNotice();
            return;
        }
        int targetChamberIndex = activeChamberIndex;
        var mgr = BreedingManager.Instance;
        var targetChamber = mgr?.GetChamber(targetChamberIndex);
        if (targetChamber == null || !targetChamber.IsBusy) return;

        int gemCost = BreedingManager.GetDynamicSpeedUpGemCost(targetChamber.RemainingSeconds);
        if (!GemWallet.CanAfford(gemCost))
        {
            var topup = FindAnyObjectByType<GemTopupUI>();
            if (topup != null) topup.Open();
            else GameDialogUI.ShowNotice($"Not enough gems! Need {gemCost} Gems to finish immediately.");
            return;
        }

        string spendScope = BuildSpeedUpIdempotencyScope(targetChamberIndex, targetChamber);
        GameDialogUI.ShowConfirm(
            $"Finish Chamber {targetChamberIndex + 1} immediately for {gemCost} Gems?",
            onConfirm: () => ExecuteSpeedUpWithGems(targetChamberIndex, targetChamber, gemCost, spendScope),
            onCancel: null,
            title: "Confirm Instant Hatch",
            confirmText: $"Spend {gemCost} Gems",
            cancelText: "Cancel");
    }

    private void ExecuteSpeedUpWithGems(int targetChamberIndex, BreedingChamberState targetChamber, int gemCost, string spendScope)
    {
        if (gemSpeedUpInFlight) return;
        if (targetChamber == null || !targetChamber.IsBusy)
        {
            GameDialogUI.ShowNotice($"Chamber {targetChamberIndex + 1} is no longer incubating.");
            return;
        }

        gemSpeedUpInFlight = true;
        if (btnSpeedUpGems != null) btnSpeedUpGems.interactable = false;

        // Server trừ Gem (lý do "lab_speedup", tái sử dụng Idempotency-Key theo scope nếu mất phản hồi).
        // Luôn hoàn tất đúng targetChamberIndex đã xác nhận, kể cả khi người chơi chuyển sang xem chamber khác.
        GemWallet.Spend(gemCost, "lab_speedup", (ok, message) =>
        {
            gemSpeedUpInFlight = false;
            if (btnSpeedUpGems != null) btnSpeedUpGems.interactable = true;

            if (!ok)
            {
                GameDialogUI.ShowNotice(string.IsNullOrEmpty(message) ? $"Not enough gems! Need {gemCost} Gems to finish immediately." : message);
                return;
            }
            if (speedUpDialog != null && activeChamberIndex == targetChamberIndex)
                speedUpDialog.SetActive(false);

            var currentMgr = BreedingManager.Instance;
            if (currentMgr != null)
                currentMgr.CompleteChamberByGemSpeedUp(targetChamberIndex);
            else
                targetChamber.SpeedUp(targetChamber.totalSeconds);

            GameDialogUI.ShowNotice($"Chamber {targetChamberIndex + 1} Instant Hatch Ready! (-{gemCost} Gems)");
            if (currentViewMode == 0) RefreshShelfView();
            else if (activeChamberIndex == targetChamberIndex) RefreshProgressView();
            else RefreshShelfView();
        }, spendScope);
    }

    private string PickRandomSpotlightVideoPath()
    {
        string root = Application.streamingAssetsPath;
        if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return null;

        var available = new List<string>(SpotlightVideoPool.Length);
        for (int i = 0; i < SpotlightVideoPool.Length; i++)
        {
            string fullPath = Path.Combine(root, SpotlightVideoPool[i]);
            if (File.Exists(fullPath))
            {
                available.Add(fullPath);
            }
        }

        if (available.Count == 0) return null;
        if (available.Count == 1)
        {
            lastPlayedSpotlightVideo = available[0];
            return available[0];
        }

        // Avoid repeating the exact same video back-to-back
        var candidates = new List<string>(available.Count);
        for (int i = 0; i < available.Count; i++)
        {
            if (!string.Equals(available[i], lastPlayedSpotlightVideo, StringComparison.OrdinalIgnoreCase))
            {
                candidates.Add(available[i]);
            }
        }
        if (candidates.Count == 0) candidates = available;

        string picked = candidates[UnityEngine.Random.Range(0, candidates.Count)];
        lastPlayedSpotlightVideo = picked;
        return picked;
    }

    private void OnSpeedUpWithAd()
    {
        if (speedUpDialog != null) speedUpDialog.SetActive(false);
        if (IsFocusedTowerUnderConstruction())
        {
            ShowTowerUpgradeLockedNotice();
            return;
        }

        if (adClaiming || adCancelChecking) return;
        if (adRoutine != null) StopCoroutine(adRoutine);
        // Vé cũ còn đang chờ (đóng cửa sổ khi đang xem dở): xem tiếp vé đó cho buồng đã xin, không xin vé mới
        // (xin vé mới làm vé đang xem dở hết hạn)
        if (parkedAdTicketId != null)
        {
            adRoutine = StartCoroutine(ResumeParkedAdTicket(openPage: true));
            return;
        }
        adRoutine = StartCoroutine(RequestAdTicketRoutine());
    }

    // Vé web đã mở nhưng người chơi đóng cửa sổ chờ trước khi server báo Completed.
    // Static để còn giữ khi đổi scene; vé hết hạn trên server sau ads.ticketMinutes.
    private static string parkedAdTicketId, parkedAdWatchUrl;
    private static int parkedAdChamber = -1;
    private bool adPollNow;

    private static void ParkAdTicket(string ticketId, string watchUrl, int chamberIndex)
    {
        parkedAdTicketId = ticketId;
        parkedAdWatchUrl = watchUrl;
        parkedAdChamber = chamberIndex;
    }

    private static void ClearParkedAdTicket()
    {
        parkedAdTicketId = parkedAdWatchUrl = null;
        parkedAdChamber = -1;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused || !isActiveAndEnabled) return;
        // Quay lại từ trình duyệt: hỏi vé ngay, không chờ hết nhịp hỏi vòng
        if (adTicketId != null && !adTicketCompleted) adPollNow = true;
        else if (adTicketId == null && parkedAdTicketId != null && adRoutine == null && !adClaiming)
            adRoutine = StartCoroutine(ResumeParkedAdTicket(openPage: false));
    }

    /// <summary>Hỏi lại vé đã cất: Completed thì nhận thưởng cho đúng buồng đã xin vé, còn hạn thì xem tiếp, hết hạn thì bỏ.</summary>
    private IEnumerator ResumeParkedAdTicket(bool openPage)
    {
        string ticketId = parkedAdTicketId, watchUrl = parkedAdWatchUrl;
        int chamberIndex = parkedAdChamber;
        AdTicketStatus status = null;
        ApiError failure = null;
        yield return ApiClient.Get<AdTicketStatus>(
            "/api/v1/ads/tickets/" + ticketId, true, s => status = s, e => failure = e);
        adRoutine = null;
        if (this == null || ticketId != parkedAdTicketId || adTicketId != null) yield break;

        if (status == null && failure != null && (failure.IsNetworkError || failure.StatusCode == 429 || failure.StatusCode >= 500))
        {
            if (openPage) GameDialogUI.ShowNotice(DescribeAdError(failure), title: "Speed Up");
            yield break;
        }
        ClearParkedAdTicket();
        if (status == null || (status.status != "Completed" && status.status != "Issued" && status.status != "Started"))
        {
            // Hết hạn, đã nhận hoặc không còn: xin vé mới nếu người chơi vừa bấm xem quảng cáo
            if (openPage) adRoutine = StartCoroutine(RequestAdTicketRoutine());
            yield break;
        }

        bool completed = status.status == "Completed";
        if (!completed && !openPage && (window == null || !window.activeInHierarchy))
        {
            ParkAdTicket(ticketId, watchUrl, chamberIndex);
            yield break;
        }
        adTicketId = ticketId;
        adTicketChamberIndex = chamberIndex;
        adTicketWatchUrl = watchUrl;
        adTicketCompleted = completed;
        if (adTicketCompleted)
        {
            yield return ClaimAdTicketRoutine();
            yield break;
        }
        if (openPage && !string.IsNullOrEmpty(watchUrl)) Application.OpenURL(watchUrl);
        StartAdSequence(playLocalVideo: false);
    }

    // ─────────────── Quảng cáo có thưởng: vé do server cấp (POST /api/v1/ads/tickets) ───────────────

    [Serializable] private class AdTicketRequest { public string purpose; public string contextId; }
    [Serializable] private class AdTicketResponse { public string ticketId; public string watchUrl; public string expiresAt; public int remainingToday; public int watchSeconds; }
    [Serializable] private class AdTicketStatus { public string ticketId; public string status; public string expiresAt; }
    [Serializable] private class AdClaimRequest { }

    /// <summary>
    /// Xin vé rồi mở trang xem quảng cáo trên website của server. Không có vé (mất mạng, hết lượt, quảng cáo tắt)
    /// thì không có thưởng: báo lỗi, hoặc khi mất mạng chỉ chiếu video giới thiệu có sẵn để xem, không tăng tốc.
    /// </summary>
    private IEnumerator RequestAdTicketRoutine()
    {
        ForgetAdTicket();
        int chamberIndex = activeChamberIndex;

        AdTicketResponse ticket = null;
        ApiError failure = null;
        yield return ApiClient.Post<AdTicketRequest, AdTicketResponse>(
            "/api/v1/ads/tickets",
            new AdTicketRequest { purpose = AdPurpose, contextId = "chamber-" + chamberIndex },
            true,
            response => ticket = response,
            error => failure = error);

        adRoutine = null;
        if (this == null) yield break;

        if (ticket == null || string.IsNullOrEmpty(ticket.ticketId) || string.IsNullOrEmpty(ticket.watchUrl))
        {
            failure ??= ApiError.Transport("Empty reply from the server.");
            Debug.LogWarning("[CreationLabUI] Ad ticket refused: " + failure);

            if (failure.IsNetworkError)
            {
                // Không có server xác nhận: chỉ chiếu video giới thiệu để xem, không có phần thưởng
                StartAdSequence(playLocalVideo: true);
                yield break;
            }

            GameDialogUI.ShowNotice(DescribeAdError(failure), title: AdErrorTitle(failure));
            yield break;
        }

        adTicketId = ticket.ticketId;
        adTicketCompleted = false;
        adTicketChamberIndex = chamberIndex;

        // Trang /xem-quang-cao/ mở trên website chính (cùng backend với API game); vé nằm sau dấu # của watchUrl
        adTicketWatchUrl = ApiClient.WebUrl + ticket.watchUrl;
        Application.OpenURL(adTicketWatchUrl);
        StartAdSequence(playLocalVideo: false);
    }

    private static string AdErrorTitle(ApiError error) => error.Code switch
    {
        "AD_DAILY_LIMIT" => "Daily Limit Reached",
        "ADS_DISABLED" => "Ads Unavailable",
        _ => "Speed Up"
    };

    private static string DescribeAdError(ApiError error)
    {
        switch (error.Code)
        {
            case "AD_DAILY_LIMIT": return "You've used all your rewarded ads for today. Come back tomorrow!";
            case "ADS_DISABLED": return "Rewarded ads are turned off right now. Please try again later.";
            case "AD_TICKET_EXPIRED": return "This ad expired before it was finished. Please watch a new one.";
            case "AD_TICKET_USED": return "This ad reward has already been claimed.";
            case "AD_NOT_STARTED":
            case "AD_NOT_FINISHED": return "Finish the ad countdown in your browser first.";
        }
        if (error.StatusCode == 401) return "Please log in again to watch rewarded ads.";
        if (error.StatusCode == 429) return "Too many requests. Wait a minute, then try again.";
        if (error.IsNetworkError) return "Could not reach the server. Check your connection and try again.";
        return "Something went wrong with the ad. Please try again.";
    }

    /// <summary>Bỏ vé đang chờ (đóng overlay, hủy, rời màn hình). Vé bỏ dở tự hết hạn trên server.</summary>
    private void ForgetAdTicket()
    {
        adTicketId = null;
        adTicketWatchUrl = null;
        adTicketCompleted = false;
        adClaiming = false;
        adTicketChamberIndex = -1;
    }

    /// <summary>Hỏi server trạng thái vé mỗi vài giây tới khi Completed, hoặc vé hết hạn / không còn dùng được.</summary>
    private IEnumerator WaitForAdTicketCompleted(Action<string> onFinished)
    {
        string ticketId = adTicketId;
        while (ticketId != null && ticketId == adTicketId)
        {
            AdTicketStatus status = null;
            ApiError failure = null;
            yield return ApiClient.Get<AdTicketStatus>(
                "/api/v1/ads/tickets/" + ticketId, true, s => status = s, e => failure = e);

            if (this == null || ticketId != adTicketId) yield break;

            if (status != null)
            {
                if (status.status == "Completed") { onFinished("Completed"); yield break; }
                if (status.status == "Expired" || status.status == "Claimed") { onFinished(status.status); yield break; }
            }
            else if (failure != null && !failure.IsNetworkError && failure.StatusCode != 429 && failure.StatusCode < 500)
            {
                // 404 / 401: vé không còn dùng được; lỗi mạng tạm thời thì hỏi lại
                onFinished("Expired");
                yield break;
            }

            // Lấy lại focus (OnApplicationFocus) thì hỏi ngay, không chờ hết nhịp
            float nextPoll = Time.realtimeSinceStartup + AdPollSeconds;
            while (!adPollNow && Time.realtimeSinceStartup < nextPoll) yield return null;
            adPollNow = false;
        }
    }

    /// <summary>Nhận thưởng: chỉ tăng tốc khi server đổi vé sang Claimed (POST .../claim trả OK).</summary>
    private IEnumerator ClaimAdTicketRoutine()
    {
        if (adClaiming || adTicketId == null) yield break;
        adClaiming = true;
        if (btnAdSkip != null) btnAdSkip.interactable = false;
        if (adSkipLabel != null) adSkipLabel.text = "<b>Claiming…</b>";

        string ticketId = adTicketId;
        int chamberIndex = adTicketChamberIndex;
        bool claimed = false;
        ApiError failure = null;
        yield return ApiClient.Post<AdClaimRequest, AdTicketStatus>(
            "/api/v1/ads/tickets/" + ticketId + "/claim", new AdClaimRequest(), true,
            _ => claimed = true, e => failure = e);

        if (this == null) yield break;
        adClaiming = false;

        if (!claimed && failure != null && (failure.IsNetworkError || failure.StatusCode == 429 || failure.StatusCode >= 500))
        {
            // Lỗi mạng: giữ vé, cho bấm Claim lại; nút Claim không hiện (panel đóng) thì cất vé, lần focus sau nhận tiếp
            if (adOverlay == null || !adOverlay.activeInHierarchy)
            {
                ParkAdTicket(ticketId, adTicketWatchUrl, chamberIndex);
                ForgetAdTicket();
                yield break;
            }
            if (btnAdSkip != null) btnAdSkip.interactable = true;
            if (adSkipLabel != null) adSkipLabel.text = "<b>Claim Reward</b>";
            GameDialogUI.ShowNotice(DescribeAdError(failure), title: "Speed Up");
            yield break;
        }

        ForgetAdTicket();
        StopSpotlightVideo();
        if (adOverlay != null) adOverlay.SetActive(false);

        if (claimed)
        {
            ApplySpeedUpBoost("Rewarded Ad", chamberIndex);
        }
        else
        {
            GameDialogUI.ShowNotice(DescribeAdError(failure), title: "Speed Up");
        }
    }

    private void StartAdSequence(bool playLocalVideo)
    {
        if (adOverlay == null) return;
        adOverlay.SetActive(true);
        adOverlay.transform.SetAsLastSibling();

        if (adRoutine != null) StopCoroutine(adRoutine);
        adRoutine = StartCoroutine(AdWatchRoutine(playLocalVideo));
    }

    private void OnAdVideoError(VideoPlayer source, string message)
    {
        adVideoFailed = true;
        Debug.LogWarning("[CreationLabUI] Spotlight video error: " + message);
    }

    private bool TryPrepareSpotlightVideo()
    {
        if (adVideoPlayer == null || adVideoSurface == null) return false;

        string videoPath = PickRandomSpotlightVideoPath();
        if (string.IsNullOrEmpty(videoPath) || !File.Exists(videoPath)) return false;

        if (adVideoRenderTexture == null)
        {
            adVideoRenderTexture = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32);
            adVideoRenderTexture.Create();
        }
        adVideoPlayer.targetTexture = adVideoRenderTexture;
        adVideoSurface.texture = adVideoRenderTexture;

        float targetVol = 0.85f;
        var audio = GameAudioManager.Instance;
        if (audio != null)
        {
            targetVol = audio.IsMuted ? 0f : Mathf.Clamp01(audio.MasterVolume * Mathf.Max(0.25f, audio.BGMVolume));
        }

        if (adVideoAudioSource != null)
        {
            adVideoAudioSource.Stop();
            adVideoAudioSource.mute = (targetVol <= 0.001f);
            adVideoAudioSource.volume = targetVol;
            adVideoAudioSource.spatialBlend = 0f;
        }

        GameAudioManager.Instance?.SetBgmPaused(true);

        adVideoFailed = false;
        adVideoPlayer.Stop();
        adVideoPlayer.source = VideoSource.Url;
        adVideoPlayer.url = new Uri(videoPath).AbsoluteUri;
        // CRITICAL for Unity VideoPlayer with URL source: must set controlledAudioTrackCount = 1
        // and bind target AudioSource BEFORE Prepare(), otherwise audio track 0 is silent!
        adVideoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
        adVideoPlayer.controlledAudioTrackCount = 1;
        adVideoPlayer.EnableAudioTrack(0, true);
        adVideoPlayer.SetTargetAudioSource(0, adVideoAudioSource);
        adVideoSurface.gameObject.SetActive(true);
        if (adFallbackContent != null) adFallbackContent.SetActive(false);
        adVideoPlayer.Prepare();
        return true;
    }

    private void StopSpotlightVideo()
    {
        if (adVideoPlayer != null && (adVideoPlayer.isPlaying || adVideoPlayer.isPrepared))
        {
            adVideoPlayer.Stop();
        }

        if (adVideoRenderTexture != null)
        {
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = adVideoRenderTexture;
            GL.Clear(true, true, Color.black);
            RenderTexture.active = prev;
        }

        if (adVideoSurface != null) adVideoSurface.gameObject.SetActive(false);
        if (adFallbackContent != null) adFallbackContent.SetActive(true);

        GameAudioManager.Instance?.SetBgmPaused(false);
    }

    private IEnumerator AdWatchRoutine(bool playLocalVideo)
    {
        // Reset UI: hide Skip button completely until full 20s elapsed
        if (btnAdSkip != null)
        {
            btnAdSkip.interactable = false;
            btnAdSkip.gameObject.SetActive(false);
        }
        if (adSkipBg != null) adSkipBg.color = new Color(0.25f, 0.28f, 0.35f, 1f);
        if (adSkipLabel != null) adSkipLabel.text = "<b>Skip Ad >></b>";
        if (adProgressBar != null) adProgressBar.fillAmount = 0f;

        // Random spotlight creature avatar
        string[] featuredCreatures = new string[] { "Avatar_Florawisp", "Avatar_Breezehorn", "Avatar_Prismagale", "Avatar_Karstshell", "Avatar_Seraphin", "Avatar_Tropiflora" };
        string chosen = featuredCreatures[UnityEngine.Random.Range(0, featuredCreatures.Length)];
        if (adCreatureSpotlight != null)
        {
            Sprite sp = LoadSpriteSafe("CreatureAvatars/" + chosen) ??
                        LoadSpriteSafe("UI_Breeding/Cards/florawisp_card");
            if (sp != null)
            {
                adCreatureSpotlight.sprite = sp;
                adCreatureSpotlight.color = Color.white;
            }
            else
            {
                adCreatureSpotlight.color = Color.clear;
            }
        }

        bool usingVideo = playLocalVideo && TryPrepareSpotlightVideo();
        if (usingVideo)
        {
            float prepWait = 0f;
            while (!adVideoPlayer.isPrepared && !adVideoFailed && prepWait < 3.0f)
            {
                prepWait += Time.unscaledDeltaTime;
                yield return null;
            }

            if (adVideoPlayer.isPrepared && !adVideoFailed)
            {
                adVideoPlayer.Play();
            }
            else
            {
                StopSpotlightVideo();
                usingVideo = false;
            }
        }
        else
        {
            StopSpotlightVideo();
            if (adFallbackContent != null) adFallbackContent.SetActive(true);
        }

        // Chế độ Web Ad (playLocalVideo == false): KHÔNG đếm giờ trong game!
        // Chỉ mở khóa nhận thưởng khi server báo vé Completed (trang /xem-quang-cao/ đã bấm xem và chờ đủ thời gian).
        if (!playLocalVideo)
        {
            if (adTimerText != null) adTimerText.gameObject.SetActive(false);
            if (adProgressBar != null && adProgressBar.transform.parent != null)
                adProgressBar.transform.parent.gameObject.SetActive(false);

            if (adFallbackHeadline != null) adFallbackHeadline.text = "<b>WAITING FOR SPONSOR AD</b>";
            // Tên nút phải khớp trang /xem-quang-cao/ (watch-ad.js): "Xem quảng cáo ↗" hoặc "Chỉ chờ"
            if (adFallbackSubhead != null) adFallbackSubhead.text = "On the page that opened in your browser, click <b>\"Xem quảng cáo\"</b> (or <b>\"Chỉ chờ\"</b>) and keep it open until the countdown finishes.";
            if (adFallbackFeatures != null) adFallbackFeatures.text = "The reward unlocks once the server confirms the ad was watched.";
            if (adFooterText != null) adFooterText.text = "<i>Complete the sponsor countdown in your browser to claim your speed up!</i>";

            string outcome = null;
            yield return WaitForAdTicketCompleted(result => outcome = result);

            if (outcome != "Completed")
            {
                // Vé hết hạn hoặc không còn dùng được: không có thưởng, chỉ cho đóng
                ForgetAdTicket();
                if (adFallbackHeadline != null) adFallbackHeadline.text = "<b>AD EXPIRED</b>";
                if (adFallbackSubhead != null) adFallbackSubhead.text = "This ad link is no longer valid. Close this window and watch a new ad.";
                if (adFallbackFeatures != null) adFallbackFeatures.text = "";
                adRoutine = null;
                yield break;
            }

            adTicketCompleted = true;

            if (adFallbackHeadline != null) adFallbackHeadline.text = "<b><color=#4ADE80>AD COMPLETED!</color></b>";
            if (adFallbackSubhead != null) adFallbackSubhead.text = "Your sponsor ad was verified. Click <b>Claim Reward</b> to accelerate incubation!";
            if (adFallbackFeatures != null) adFallbackFeatures.text = "";

            if (adTimerText != null)
            {
                adTimerText.gameObject.SetActive(true);
                adTimerText.text = "<b><color=#4ADE80>Reward Ready!</color></b>";
            }
            if (btnAdSkip != null)
            {
                btnAdSkip.gameObject.SetActive(true);
                btnAdSkip.interactable = true;
                if (adSkipBg != null) adSkipBg.color = new Color(0.18f, 0.75f, 0.32f, 1f);
            }
            if (adSkipLabel != null) adSkipLabel.text = "<b>Claim Reward</b>";

            adRoutine = null;
            yield break;
        }

        // Chế độ Offline (không nối được server): chỉ chiếu video giới thiệu để xem, KHÔNG có phần thưởng,
        // vì phần thưởng chỉ được trao khi server xác nhận vé
        if (adTimerText != null) adTimerText.gameObject.SetActive(true);
        if (adProgressBar != null && adProgressBar.transform.parent != null)
            adProgressBar.transform.parent.gameObject.SetActive(true);
        if (adFooterText != null) adFooterText.text = "<i>Offline preview: connect to the server to earn a speed up from ads.</i>";

        float totalSeconds = (usingVideo && adVideoPlayer.length > 5.0)
            ? Mathf.Min(AdRequiredWatchSeconds, (float)adVideoPlayer.length)
            : AdRequiredWatchSeconds;
        float elapsed = 0f;

        while (elapsed < totalSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            float remaining = Mathf.Max(0f, totalSeconds - elapsed);
            int remSec = Mathf.CeilToInt(remaining);

            if (adTimerText != null)
                adTimerText.text = $"Preview: <b>{remSec}s</b>";

            if (adProgressBar != null)
                adProgressBar.fillAmount = Mathf.Clamp01(elapsed / totalSeconds);

            yield return null;
        }

        // Xem xong bản offline: chỉ cho đóng, không có thưởng
        if (adTimerText != null)
            adTimerText.text = "<b>Preview finished</b>";

        if (btnAdSkip != null)
        {
            btnAdSkip.gameObject.SetActive(true);
            btnAdSkip.interactable = true;
        }

        if (adSkipLabel != null)
            adSkipLabel.text = "<b>Close</b>";

        if (adProgressBar != null)
            adProgressBar.fillAmount = 1f;

        adRoutine = null;
    }

    private void OnAdCompleted()
    {
        // Vé đã được server xác nhận: nhận thưởng qua server, claim OK mới tăng tốc
        if (adTicketId != null && adTicketCompleted)
        {
            StartCoroutine(ClaimAdTicketRoutine());
            return;
        }

        // Bản xem offline (không có vé): chỉ đóng, không thưởng
        ForgetAdTicket();
        if (adRoutine != null)
        {
            StopCoroutine(adRoutine);
            adRoutine = null;
        }
        StopSpotlightVideo();
        if (adOverlay != null) adOverlay.SetActive(false);
    }

    private void OnAdCancelled()
    {
        if (adClaiming) return;

        // Đã xem xong và server xác nhận: đóng cũng tính là nhận thưởng
        if (adTicketId != null && adTicketCompleted)
        {
            OnAdCompleted();
            return;
        }

        if (adRoutine != null)
        {
            StopCoroutine(adRoutine);
            adRoutine = null;
        }

        // Vé web chưa thấy Completed: lần hỏi vòng kế tiếp có thể chưa tới (2,5 giây) dù trang web đã xem xong.
        // Hỏi server lần cuối trước khi bỏ vé, để người chơi bấm X ngay khi quay lại game vẫn nhận được thưởng.
        if (adTicketId != null)
        {
            if (!adCancelChecking) StartCoroutine(CancelAdTicketRoutine());
            return;
        }

        CloseAdOverlay(false);
    }

    private bool adCancelChecking;

    private IEnumerator CancelAdTicketRoutine()
    {
        adCancelChecking = true;
        if (btnAdCloseEarly != null) btnAdCloseEarly.interactable = false;
        string ticketId = adTicketId;
        AdTicketStatus status = null;
        yield return ApiClient.Get<AdTicketStatus>(
            "/api/v1/ads/tickets/" + ticketId, true, s => status = s, _ => { });
        adCancelChecking = false;
        if (this == null) yield break;
        if (btnAdCloseEarly != null) btnAdCloseEarly.interactable = true;
        if (ticketId != adTicketId) yield break;

        if (status != null && status.status == "Completed")
        {
            adTicketCompleted = true;
            yield return ClaimAdTicketRoutine();
            yield break;
        }

        // Còn hạn (hoặc chưa hỏi được vì mất mạng): cất vé lại, xem xong trên web rồi quay lại game vẫn nhận được
        bool stillOpen = status == null || status.status == "Issued" || status.status == "Started";
        if (stillOpen) ParkAdTicket(adTicketId, adTicketWatchUrl, adTicketChamberIndex);
        CloseAdOverlay(stillOpen);
    }

    private void CloseAdOverlay(bool parked)
    {
        ForgetAdTicket();
        StopSpotlightVideo();
        if (adOverlay != null) adOverlay.SetActive(false);
        if (parked)
            GameDialogUI.ShowNotice("Ad paused. Finish the countdown in your browser, then come back: the speed up is claimed automatically.");
    }

    private void ApplySpeedUpBoost(string sourceLabel, int chamberIndex = -1)
    {
        // chamberIndex: buồng đã xin vé quảng cáo (người chơi có thể đã chuyển sang buồng khác lúc chờ)
        var ch = BreedingManager.Instance?.GetChamber(chamberIndex >= 0 ? chamberIndex : activeChamberIndex);
        if (ch == null || !ch.IsBusy) return;

        // Random roll boost: 30%, 50%, 70%, 100%
        float[] boosts = new float[] { 0.30f, 0.50f, 0.70f, 1.00f };
        float roll = boosts[UnityEngine.Random.Range(0, boosts.Length)];
        int boostPct = Mathf.RoundToInt(roll * 100f);

        ch.progress = Mathf.Min(1f, ch.progress + roll);
        ch.elapsedSeconds = ch.progress * ch.totalSeconds;
        if (ch.progress >= 1f)
        {
            ch.status = BreedingChamberState.Status.Done;
        }

        GameDialogUI.ShowNotice($"Speed Up ({sourceLabel})! +{boostPct}% Incubation Progress!");
        if (currentViewMode == 0) RefreshShelfView();
        else RefreshProgressView();
    }

    // ─────────────────────── Completion & Congrats ───────────────────────────
    private void OnChamberStateChanged(int chamberIndex)
    {
        if (!IsOpen) return;
        if (currentViewMode == 0) RefreshShelfView();
        else if (currentViewMode == 2 && chamberIndex == activeChamberIndex) RefreshProgressView();
    }

    private void OnBreedingComplete(int chamberIndex, CardData offspring)
    {
        if (!IsOpen) return;
        if (currentViewMode == 0) RefreshShelfView();
        else if (currentViewMode == 2 && chamberIndex == activeChamberIndex) RefreshProgressView();
    }

    public void TriggerHatchSequence(int chamberIndex, bool fromProgressView)
    {
        if (IsFocusedTowerUnderConstruction())
        {
            ShowTowerUpgradeLockedNotice();
            return;
        }
        if (isHatching) return;
        if (congratsPopup != null && congratsPopup.activeSelf) return;

        var ch = BreedingManager.Instance?.GetChamber(chamberIndex);
        if (ch == null || !ch.IsReady) return;

        StartCoroutine(HatchEggSequence(chamberIndex, fromProgressView));
    }

    private IEnumerator HatchEggSequence(int chamberIndex, bool fromProgressView)
    {
        isHatching = true;
        GameAudioManager.Instance?.PlayClick();

        RectTransform targetEggRt = null;
        if (fromProgressView && cardFloatingRect != null)
        {
            targetEggRt = cardFloatingRect;
        }
        else if (!fromProgressView && jarOffspringIcons[chamberIndex] != null)
        {
            targetEggRt = jarOffspringIcons[chamberIndex].rectTransform;
        }

        Vector3 origScale = targetEggRt != null ? targetEggRt.localScale : Vector3.one;
        Vector2 origPos = targetEggRt != null ? targetEggRt.anchoredPosition : Vector2.zero;

        // 1. Violent shaking & swelling for ~0.85s (Egg rocks heavily and expands)
        float duration = 0.85f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = elapsed / duration;
            if (targetEggRt != null)
            {
                float shakeRot = Mathf.Sin(elapsed * 45f) * (8f + progress * 16f);
                float shakeX = Mathf.Sin(elapsed * 55f) * (1.5f + progress * 3f);
                float scaleGrow = 1f + progress * 0.32f;

                targetEggRt.localRotation = Quaternion.Euler(0f, 0f, shakeRot);
                targetEggRt.anchoredPosition = origPos + new Vector2(shakeX, 0f);
                targetEggRt.localScale = origScale * scaleGrow;
            }
            yield return null;
        }

        // Reset egg pose
        if (targetEggRt != null)
        {
            targetEggRt.localRotation = Quaternion.identity;
            targetEggRt.anchoredPosition = origPos;
            targetEggRt.localScale = origScale;
        }

        // 2. Burst Flash ("Bùm!") & Sound
        GameAudioManager.Instance?.PlayPlace();

        if (flashOverlay != null)
        {
            flashOverlay.gameObject.SetActive(true);
            float flashDur = 0.28f;
            float fElapsed = 0f;
            while (fElapsed < flashDur)
            {
                fElapsed += Time.unscaledDeltaTime;
                float a = 1f - (fElapsed / flashDur);
                flashOverlay.color = new Color(1f, 0.98f, 0.85f, a * 0.90f);
                yield return null;
            }
            flashOverlay.gameObject.SetActive(false);
        }

        // 3. Peek hatched offspring first so player can optionally Reroll once (60 Gems) before claiming!
        CardData offspring = BreedingManager.Instance?.PeekOffspring(chamberIndex);
        if (offspring == null)
        {
            isHatching = false;
            yield break;
        }

        pendingClaimChamberIndex = chamberIndex;
        pendingClaimOffspring = offspring;

        // 4. Show Congratulations Modal with Silver/Gold Rarity Frame + optional Reroll button
        ShowCongratsPopup(offspring);

        isHatching = false;
    }

    private void ShowCongratsPopup(CardData offspring)
    {
        if (congratsPopup == null) return;

        string creatureName = offspring != null ? GetCreatureDisplayName(offspring) : "Hybrid";
        CardRarity rarity = offspring != null ? offspring.rarity : CardRarity.Common;

        if (congratsTitle != null)
        {
            switch (rarity)
            {
                case CardRarity.Legend:
                    congratsTitle.text = "<b><color=#D99B00>LEGENDARY DISCOVERY!</color></b>";
                    break;
                case CardRarity.Epic:
                    congratsTitle.text = "<b><color=#0284C7>EPIC DISCOVERY!</color></b>";
                    break;
                default:
                    congratsTitle.text = "<b><color=#16A34A>CONGRATULATIONS!</color></b>";
                    break;
            }
        }

        if (congratsRarityBadge != null)
        {
            switch (rarity)
            {
                case CardRarity.Legend:
                    congratsRarityBadge.text = "<b><color=#D99B00>LEGENDARY CREATURE (GOLD FRAME)</color></b>";
                    break;
                case CardRarity.Epic:
                    congratsRarityBadge.text = "<b><color=#0284C7>EPIC CREATURE (SILVER FRAME)</color></b>";
                    break;
                default:
                    congratsRarityBadge.text = "<b><color=#16A34A>GOOD HYBRID CREATURE</color></b>";
                    break;
            }
        }

        if (congratsSub != null)
        {
            congratsSub.text = $"You hatched a new creature: <b>{creatureName}</b>!";
        }

        // Guarantee all metadata, sprite, and animated 3D prefab are bound
        BreedingManager.EnsureCardFullyConfigured(offspring);

        if (congratsCardImage != null && offspring != null)
        {
            congratsCardImage.color = Color.white;
            congratsCardImage.sprite = offspring.cardImage ?? GetCreatureAvatar(offspring);
            CardRarityFrameUtility.ApplyCardOverlays(
                congratsCardImage.rectTransform,
                offspring,
                ref congratsRarityOverlay,
                ref congratsDummyRaise,
                ref congratsDummyLower);
        }

        bool canReroll = BreedingManager.Instance != null && BreedingManager.Instance.CanRerollChamber(pendingClaimChamberIndex);
        if (btnRerollCongrats != null)
        {
            btnRerollCongrats.gameObject.SetActive(canReroll);
            btnRerollCongrats.interactable = !rerollingCongrats;
        }
        if (btnClaimCongrats != null)
        {
            var claimRt = btnClaimCongrats.GetComponent<RectTransform>();
            if (claimRt != null)
            {
                claimRt.anchoredPosition = canReroll ? new Vector2(106f, -185f) : new Vector2(0f, -185f);
                claimRt.sizeDelta = canReroll ? new Vector2(188f, 46f) : new Vector2(240f, 48f);
            }
        }

        congratsPopup.SetActive(true);
        congratsPopup.transform.SetAsLastSibling();
        GameAudioManager.Instance?.PlayPlace();
    }

    private void OnRerollCongratsClicked()
    {
        if (rerollingCongrats || pendingClaimChamberIndex < 0 || BreedingManager.Instance == null) return;
        if (!BreedingManager.Instance.CanRerollChamber(pendingClaimChamberIndex)) return;

        if (!GemWallet.CanAfford(BreedingManager.RerollEggGemCost))
        {
            var topup = FindAnyObjectByType<GemTopupUI>();
            if (topup != null) topup.Open();
            else GameDialogUI.ShowNotice($"Not enough Gems! Need {BreedingManager.RerollEggGemCost} Gems to reroll.");
            return;
        }

        rerollingCongrats = true;
        if (btnRerollCongrats != null) btnRerollCongrats.interactable = false;
        if (rerollCongratsLabel != null) rerollCongratsLabel.text = "<b>Rerolling...</b>";

        BreedingManager.Instance.RerollOffspringWithGems(pendingClaimChamberIndex, (ok, newOffspring, err) =>
        {
            rerollingCongrats = false;
            if (rerollCongratsLabel != null) rerollCongratsLabel.text = $"<b>Reroll  {BreedingManager.RerollEggGemCost}</b>";
            if (!ok)
            {
                if (btnRerollCongrats != null) btnRerollCongrats.interactable = true;
                GameDialogUI.ShowNotice(string.IsNullOrEmpty(err) ? "Could not reroll this egg." : err);
                return;
            }

            pendingClaimOffspring = newOffspring;
            ShowCongratsPopup(newOffspring);
        });
    }

    private void OnClaimCongratsClicked()
    {
        if (pendingClaimChamberIndex >= 0 && BreedingManager.Instance != null)
        {
            var claimed = BreedingManager.Instance.ClaimOffspring(pendingClaimChamberIndex);
            if (claimed != null)
            {
                GameAudioManager.Instance?.PlaySuccessReward();
            }
        }
        pendingClaimChamberIndex = -1;
        pendingClaimOffspring = null;

        if (congratsPopup != null) congratsPopup.SetActive(false);
        ShowView(0); // Return to Overview Shelf
    }

    // ─── Helpers ─────────────────────────────────────────────────────────────
    public static Sprite GetCreatureAvatar(CardData card)
    {
        if (card == null) return null;
        string canonicalName = GetCreatureDisplayName(card);

        // 1. Transparent Chibi Creature Detail Art (LumiWorld standard, transparent body cutout, NO diamond frames!)
        Sprite detailArt = LumiWorldUITheme.CreatureDetailArt(canonicalName);
        if (detailArt != null) return detailArt;

        string id = (card.cardID ?? "").ToLowerInvariant();
        string name = (card.cardName ?? "").ToLowerInvariant();
        string assetName = (card.name ?? "").ToLowerInvariant();

        // 2. Hybrid Creatures (12 Starter + Wet Hybrids)
        if (id.Contains("florawisp") || name.Contains("florawisp") || assetName.Contains("florawisp"))
            return LoadSpriteSafe("CreatureAvatars/Avatar_Florawisp") ?? LoadSpriteSafe("UI_Breeding/Cards/florawisp_card");
        if (id.Contains("breezehorn") || name.Contains("breezehorn") || assetName.Contains("breezehorn"))
            return LoadSpriteSafe("CreatureAvatars/Avatar_Breezehorn") ?? LoadSpriteSafe("UI_Breeding/Cards/breezehorn_card");
        if (id.Contains("silenepuff") || name.Contains("silenepuff") || assetName.Contains("silenepuff"))
            return LoadSpriteSafe("CreatureAvatars/Avatar_Silenepuff") ?? LoadSpriteSafe("UI_Breeding/Cards/silenepuff_card");
        if (id.Contains("prismagale") || name.Contains("prismagale") || assetName.Contains("prismagale"))
            return LoadSpriteSafe("CreatureAvatars/Avatar_Prismagale") ?? LoadSpriteSafe("UI_Breeding/Cards/prismagale_card");
        if (id.Contains("pinepang") || name.Contains("pinepang") || assetName.Contains("pinepang"))
            return LoadSpriteSafe("CreatureAvatars/Avatar_Pinepang") ?? LoadSpriteSafe("UI_Breeding/Cards/pinepang_card");
        if (id.Contains("sylvaegis") || name.Contains("sylvaegis") || assetName.Contains("sylvaegis"))
            return LoadSpriteSafe("CreatureAvatars/Avatar_Sylvaegis") ?? LoadSpriteSafe("UI_Breeding/Cards/sylvaegis_card");
        if (id.Contains("rilljay") || name.Contains("rilljay") || assetName.Contains("rilljay"))
            return LoadSpriteSafe("CreatureAvatars/Avatar_Rilljay") ?? LoadSpriteSafe("UI_Breeding/Cards/rilljay_card");
        if (id.Contains("karstshell") || name.Contains("karstshell") || assetName.Contains("karstshell"))
            return LoadSpriteSafe("CreatureAvatars/Avatar_Karstshell") ?? LoadSpriteSafe("UI_Breeding/Cards/karstshell_card");
        if (id.Contains("koipetal") || name.Contains("koipetal") || assetName.Contains("koipetal"))
            return LoadSpriteSafe("CreatureAvatars/Avatar_Koipetal") ?? LoadSpriteSafe("UI_Breeding/Cards/koipetal_card");
        if (id.Contains("seraphin") || name.Contains("seraphin") || assetName.Contains("seraphin"))
            return LoadSpriteSafe("CreatureAvatars/Avatar_Seraphin") ?? LoadSpriteSafe("UI_Breeding/Cards/seraphin_card");
        if (id.Contains("quetzalcroak") || name.Contains("quetzalcroak") || assetName.Contains("quetzalcroak"))
            return LoadSpriteSafe("CreatureAvatars/Avatar_Quetzalcroak") ?? LoadSpriteSafe("UI_Breeding/Cards/quetzalcroak_card");
        if (id.Contains("tropiflora") || name.Contains("tropiflora") || assetName.Contains("tropiflora"))
            return LoadSpriteSafe("CreatureAvatars/Avatar_Tropiflora") ?? LoadSpriteSafe("UI_Breeding/Cards/tropiflora_card");

        // 3. Direct name match in CreatureAvatars folder
        Sprite directAvatar = LoadSpriteSafe($"CreatureAvatars/Avatar_{card.name}")
                           ?? LoadSpriteSafe($"CreatureAvatars/Avatar_{canonicalName}")
                           ?? LoadSpriteSafe($"CreatureAvatars/{canonicalName}");
        if (directAvatar != null) return directAvatar;

        // 4. Starter Parent Creatures fallbacks
        if (id.Contains("bramblet") || id.Contains("deer") || name.Contains("nai") || assetName.Contains("deer"))
            return LoadSpriteSafe("CreatureAvatars/02_Bramblet") ?? LumiWorldUITheme.CreatureDetailArt("Bramblet");
        if (id.Contains("petaluff") || id.Contains("caterpillar") || name.Contains("sâu") || name.Contains("sau") || assetName.Contains("caterpillar"))
            return LoadSpriteSafe("CreatureAvatars/04_Petaluff") ?? LumiWorldUITheme.CreatureDetailArt("Petaluff");
        if (id.Contains("pebbara") || id.Contains("capybara") || name.Contains("capybara") || assetName.Contains("pebbara"))
            return LoadSpriteSafe("CreatureAvatars/13_Pebbara") ?? LoadSpriteSafe("CreatureAvatars/06_Capybara") ?? LumiWorldUITheme.CreatureDetailArt("Pebbara");
        if (id.Contains("lotelle") || id.Contains("swan") || name.Contains("thiên nga") || assetName.Contains("lotelle"))
            return LoadSpriteSafe("CreatureAvatars/10_Lotelle") ?? LumiWorldUITheme.CreatureDetailArt("Lotelle");
        if (id.Contains("rivlet") || id.Contains("mudskipper") || name.Contains("cá thòi lòi") || assetName.Contains("rivlet"))
            return LoadSpriteSafe("CreatureAvatars/12_Rivlet") ?? LoadSpriteSafe("CreatureAvatars/07_Mudskipper") ?? LumiWorldUITheme.CreatureDetailArt("Rivlet");
        if (id.Contains("puddleaf") || name.Contains("puddleaf") || assetName.Contains("puddleaf") || id.Contains("blossomfrog") || canonicalName == "Puddleaf")
            return LoadSpriteSafe("CreatureAvatars/15_Puddleaf") ?? LoadSpriteSafe("CreatureAvatars/Puddleaf") ?? LumiWorldUITheme.CreatureDetailArt("Puddleaf");
        if (id.Contains("heliko") || name.Contains("heliko") || assetName.Contains("heliko") || id.Contains("parrot") || canonicalName == "Heliko")
            return LoadSpriteSafe("CreatureAvatars/16_Heliko") ?? LoadSpriteSafe("CreatureAvatars/Heliko") ?? LumiWorldUITheme.CreatureDetailArt("Heliko");
        if ((id.Contains("reedle") || (id.Contains("frog") && !id.Contains("blossomfrog") && !id.Contains("puddleaf")) || name.Contains("ếch") || assetName.Contains("reedle")) && !id.Contains("blossomfrog") && !name.Contains("puddleaf") && canonicalName != "Puddleaf")
            return LoadSpriteSafe("CreatureAvatars/08_Reedle") ?? LumiWorldUITheme.CreatureDetailArt("Reedle");
        if (id.Contains("heathorn") || id.Contains("highland") || id.Contains("cow") || name.Contains("bò lông") || assetName.Contains("heathorn"))
            return LoadSpriteSafe("CreatureAvatars/07_Heathorn") ?? LoadSpriteSafe("CreatureAvatars/12_HighlandCow") ?? LumiWorldUITheme.CreatureDetailArt("Heathorn");
        if (id.Contains("spriglide") || id.Contains("squirrel") || name.Contains("sóc bay") || assetName.Contains("spriglide"))
            return LoadSpriteSafe("CreatureAvatars/01_Spriglide") ?? LumiWorldUITheme.CreatureDetailArt("Spriglide");
        if (id.Contains("galume") || id.Contains("peacock") || name.Contains("công") || assetName.Contains("galume"))
            return LoadSpriteSafe("CreatureAvatars/06_Galume") ?? LoadSpriteSafe("CreatureAvatars/14_Peacock") ?? LumiWorldUITheme.CreatureDetailArt("Galume");
        if (id.Contains("frondle") || name.Contains("frondle"))
            return LoadSpriteSafe("CreatureAvatars/03_Frondle") ?? LumiWorldUITheme.CreatureDetailArt("Frondle");
        if (id.Contains("dandrift") || name.Contains("dandrift") || id.Contains("flowerdog"))
            return LoadSpriteSafe("CreatureAvatars/05_Dandrift") ?? LumiWorldUITheme.CreatureDetailArt("Dandrift");
        if (id.Contains("craggle") || name.Contains("craggle"))
            return LoadSpriteSafe("CreatureAvatars/09_Craggle") ?? LumiWorldUITheme.CreatureDetailArt("Craggle");
        if (id.Contains("dragonfly") || id.Contains("iriwing") || name.Contains("chuồn") || name.Contains("chuon"))
            return LoadSpriteSafe("CreatureAvatars/11_Iriwing") ?? LumiWorldUITheme.CreatureDetailArt("Iriwing");

        // 5. Fallback to Card Artwork Image
        if (card.cardImage != null) return card.cardImage;

        return null;
    }

    public static bool IsDeer(CardData card)
    {
        if (card == null) return false;
        string id = (card.cardID ?? "").ToLowerInvariant();
        string name = (card.cardName ?? "").ToLowerInvariant();
        string assetNm = (card.name ?? "").ToLowerInvariant();
        return id.Contains("deer") || id.Contains("bramblet") || name.Contains("nai") || name.Contains("bramblet")
            || assetNm.Contains("deer");
    }

    public static bool IsCaterpillar(CardData card)
    {
        if (card == null) return false;
        string id = (card.cardID ?? "").ToLowerInvariant();
        string name = (card.cardName ?? "").ToLowerInvariant();
        string assetNm = (card.name ?? "").ToLowerInvariant();
        return id.Contains("caterpillar") || id.Contains("petaluff") || name.Contains("sâu") || name.Contains("sau") || name.Contains("petaluff")
            || assetNm.Contains("caterpillar");
    }

    public static void AddButtonFeedback(Button btn)
    {
        if (btn == null || btn.gameObject == null) return;
        if (btn.GetComponent<UIButtonPressFeedback>() == null)
        {
            btn.gameObject.AddComponent<UIButtonPressFeedback>();
        }
    }

    public static string GetEnglishCreatureName(CardData card)
    {
        if (card == null) return "—";
        return GetCreatureDisplayName(card);
    }

    public static string ToEnglishCreatureName(string name, string id = null)
    {
        string n = (name ?? "").Trim();
        string i = (id ?? "").ToLowerInvariant();

        if (n.Equals("Bò Lông Dài", StringComparison.OrdinalIgnoreCase) || n.Equals("Bo Long Dai", StringComparison.OrdinalIgnoreCase) || i.Contains("highlandcow") || i.Contains("heathorn"))
            return "Heathorn";

        if (n.Equals("Chim Công", StringComparison.OrdinalIgnoreCase) || n.Equals("Chim Cong", StringComparison.OrdinalIgnoreCase) || n.Equals("Công", StringComparison.OrdinalIgnoreCase) || i.Contains("peacock") || i.Contains("galume"))
            return "Galume";

        if (n.Equals("Sóc Bay", StringComparison.OrdinalIgnoreCase) || n.Equals("Soc Bay", StringComparison.OrdinalIgnoreCase) || i.Contains("flyingsquirrel") || i.Contains("squirrel") || i.Contains("spriglide"))
            return "Spriglide";

        if (n.Equals("Chó Hoa", StringComparison.OrdinalIgnoreCase) || n.Equals("Cho Hoa", StringComparison.OrdinalIgnoreCase) || i.Contains("flowerdog") || i.Contains("dandrift"))
            return "Dandrift";

        if (n.Equals("Capybara", StringComparison.OrdinalIgnoreCase) || i.Contains("capybara") || i.Contains("pebbara"))
            return "Pebbara";

        if (n.Equals("Nai Rừng", StringComparison.OrdinalIgnoreCase) || n.Equals("Nai", StringComparison.OrdinalIgnoreCase) || i.Contains("deer") || i.Contains("bramblet") || n.Equals("Bramblet", StringComparison.OrdinalIgnoreCase))
            return "Bramblet";

        if (n.Equals("Sâu Bướm", StringComparison.OrdinalIgnoreCase) || n.Equals("Sâu", StringComparison.OrdinalIgnoreCase) || i.Contains("caterpillar") || i.Contains("petaluff") || n.Equals("Petaluff", StringComparison.OrdinalIgnoreCase))
            return "Petaluff";

        if (n.Equals("Chuồn Chuồn", StringComparison.OrdinalIgnoreCase) || i.Contains("dragonfly") || i.Contains("iriwing"))
            return "Iriwing";

        if (n.Equals("Puddleaf", StringComparison.OrdinalIgnoreCase) || n.Equals("Ếch Hoa", StringComparison.OrdinalIgnoreCase) || n.Equals("Ech Hoa", StringComparison.OrdinalIgnoreCase) || i.Contains("blossomfrog") || i.Contains("puddleaf"))
            return "Puddleaf";

        if (n.Equals("Heliko", StringComparison.OrdinalIgnoreCase) || i.Contains("heliko") || i.Contains("parrot"))
            return "Heliko";

        if (n.Equals("Reedle", StringComparison.OrdinalIgnoreCase) || n.Equals("Ếch Cỏ", StringComparison.OrdinalIgnoreCase) || n.Equals("Ech Co", StringComparison.OrdinalIgnoreCase) || i.Contains("reedle") || (i.Contains("frog") && !i.Contains("blossomfrog") && !i.Contains("puddleaf")))
            return "Reedle";

        if (n.Equals("Thiên Nga", StringComparison.OrdinalIgnoreCase) || n.Equals("Thien Nga", StringComparison.OrdinalIgnoreCase) || i.Contains("swan") || i.Contains("lotelle"))
            return "Lotelle";

        if (n.Equals("Cá Thòi Lòi", StringComparison.OrdinalIgnoreCase) || n.Equals("Ca Thoi Loi", StringComparison.OrdinalIgnoreCase) || i.Contains("mudskipper") || i.Contains("rivlet"))
            return "Rivlet";

        if (n.Equals("Cá Nóc", StringComparison.OrdinalIgnoreCase) || n.Equals("Ca Noc", StringComparison.OrdinalIgnoreCase) || i.Contains("canoc") || i.Contains("puffer") || i.Contains("craggle"))
            return "Craggle";

        if (n.Equals("Châu Chấu", StringComparison.OrdinalIgnoreCase) || n.Equals("Chau Chau", StringComparison.OrdinalIgnoreCase) || i.Contains("grasshopper") || i.Contains("frondle"))
            return "Frondle";

        if (!string.IsNullOrEmpty(name)) return name;
        if (!string.IsNullOrEmpty(id)) return id;
        return "Unknown";
    }

    public static Sprite LoadSpriteSafe(string path)
    {
        Sprite s = Resources.Load<Sprite>(path);
        if (s != null) return s;
        Texture2D t = Resources.Load<Texture2D>(path);
        if (t != null)
        {
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
        }

#if UNITY_EDITOR
        string clean = path.Replace("\\", "/");
        if (!clean.StartsWith("Assets/"))
        {
            string p1 = "Assets/" + clean + ".png";
            s = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(p1);
            if (s != null) return s;

            string p2 = "Assets/AVT_ANM/" + System.IO.Path.GetFileName(clean) + ".png";
            s = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(p2);
            if (s != null) return s;

            string p4 = "Assets/Project/Resources/" + clean + ".png";
            s = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(p4);
            if (s != null) return s;
        }
        else
        {
            s = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(clean.EndsWith(".png") ? clean : clean + ".png");
            if (s != null) return s;
        }
#endif
        return null;
    }
}

/// <summary>
/// Provides instant tactile scale squeeze & game click sound for every button.
/// </summary>
public class UIButtonPressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    private Vector3 originalScale;
    private bool isPressed = false;

    private void Awake()
    {
        originalScale = transform.localScale;
        if (originalScale == Vector3.zero) originalScale = Vector3.one;
    }

    private void OnEnable()
    {
        transform.localScale = originalScale;
        isPressed = false;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        isPressed = true;
        transform.localScale = originalScale * 0.92f;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (isPressed)
        {
            isPressed = false;
            transform.localScale = originalScale;
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        GameAudioManager.Instance?.PlayClick();
    }
}

/// <summary>
/// Small helper component attached to each creature avatar tile in the selection grid.
/// </summary>
public class CreatureSelectCardItem : MonoBehaviour
{
    public CardData cardData;
}
