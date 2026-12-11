using System;
using System.Collections.Generic;
using LumiWorld.Acs;
using LumiWorld.Economy.Crafting;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Compact Top-Left Active Quest / Next-Step Tracker pinned below CollapsibleHUDToolbar:
/// - Track 1 (Starter Island Progression): 16 guided milestones from 3-hex biome, assign & collect,
///   Crafting food, feeding/Rank Up, 3 biomes & 6-hex T2, Granary Post (Auto Feed), River (+20%),
///   Breeding Tower & Hybrid breeding, up to 10-hex & 50 Harmony.
/// - Track 2 (Contextual + Order Tracker): Surfaces urgent blockers (Wild Alpha, unassigned biome slot,
///   crafted items ready to claim, hungry creature without Auto Feed, Ready order) or closest order.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class NextStepQuestHUD : MonoBehaviour
{
    private const string DeliveredOrdersProgressId = "NQ_ORDERS_DELIVERED";
    private const string CollectedOnceFlagId = "NQ_FLAG_COLLECTED";
    private const string CraftedOnceFlagId = "NQ_FLAG_CRAFTED";
    private const string CaredOnceFlagId = "NQ_FLAG_CARED";
    private const string BredHybridOnceFlagId = "NQ_FLAG_BRED_HYBRID";

    private const float PanelWidth = 352f;
    private const float CollapsedWidth = 178f;
    private const float HeaderHeight = 34f;
    private const float RowHeight = 56f;
    private const float RowGap = 8f;
    private const float PanelPad = 10f;
    private const float TopY = 80f;
    private const float LeftX = 20f;

    private enum QuestNavTarget
    {
        None = 0,
        ShopNature = 1,
        ShopCreatures = 2,
        ShopGranary = 3,
        ShopRiver = 4,
        ShopBreedingTower = 5,
        Orders = 6,
        Achievements = 7,
        HabitatPanel = 8,
        Crafting = 9,
        CreationLab = 10,
        WildAlpha = 11
    }

    private sealed class QuestItem
    {
        public string id;
        public string title;
        public int current;
        public int target;
        public int rewardCoins;
        public bool rewardNatureCard;
        public bool isClaimable;
        public bool isCompleted;
        public QuestNavTarget navTarget;
        public string targetHabitatId;
        public string overrideStatusLabel;
    }

    private sealed class QuestRowView
    {
        public RectTransform root;
        public RoundedCapsuleGraphic bg;
        public Button rowButton;
        public TextMeshProUGUI titleText;
        public RectTransform progressFill;
        public Button claimButton;
        public RoundedCapsuleGraphic claimBg;
        public TextMeshProUGUI claimLabel;
        public RectTransform rewardBadgeRect;
        public Image rewardCoinIcon;
        public TextMeshProUGUI rewardText;
        public RectTransform floatLayer;
        public QuestItem boundItem;
    }

    private struct GuidedStepDef
    {
        public string id;
        public string title;
        public int target;
        public int rewardCoins;
        public bool rewardNatureCard;
        public QuestNavTarget navTarget;
    }

    private static readonly GuidedStepDef[] EcosystemSteps =
    {
        new GuidedStepDef { id = "NQ_HABITAT_3",        title = "Form a 3-hex biome",            target = 3,  rewardCoins = 20, rewardNatureCard = false, navTarget = QuestNavTarget.ShopNature },
        new GuidedStepDef { id = "NQ_CREATURE_1",       title = "Place 1 creature",              target = 1,  rewardCoins = 0,  rewardNatureCard = true,  navTarget = QuestNavTarget.ShopCreatures },
        new GuidedStepDef { id = "NQ_ASSIGN_RESOURCE",  title = "Assign a resource slot",        target = 1,  rewardCoins = 15, rewardNatureCard = false, navTarget = QuestNavTarget.HabitatPanel },
        new GuidedStepDef { id = "NQ_COLLECT_1",        title = "Collect resources to storage",  target = 1,  rewardCoins = 15, rewardNatureCard = false, navTarget = QuestNavTarget.HabitatPanel },
        new GuidedStepDef { id = "NQ_BIOME_2",          title = "Build 2 distinct biomes",       target = 2,  rewardCoins = 0,  rewardNatureCard = true,  navTarget = QuestNavTarget.ShopNature },
        new GuidedStepDef { id = "NQ_CREATURE_3",       title = "Place 3 creatures",             target = 3,  rewardCoins = 25, rewardNatureCard = false, navTarget = QuestNavTarget.ShopCreatures },
        new GuidedStepDef { id = "NQ_BIOME_3",          title = "Build all 3 starter biomes",    target = 3,  rewardCoins = 30, rewardNatureCard = false, navTarget = QuestNavTarget.ShopNature },
        new GuidedStepDef { id = "NQ_CRAFT_1",          title = "Craft a food or item",          target = 1,  rewardCoins = 20, rewardNatureCard = false, navTarget = QuestNavTarget.Crafting },
        new GuidedStepDef { id = "NQ_CARE_1",           title = "Feed or Rank Up a creature",    target = 1,  rewardCoins = 20, rewardNatureCard = false, navTarget = QuestNavTarget.HabitatPanel },
        new GuidedStepDef { id = "NQ_HABITAT_6",        title = "Expand a biome to 6 hex",       target = 6,  rewardCoins = 25, rewardNatureCard = false, navTarget = QuestNavTarget.ShopNature },
        new GuidedStepDef { id = "NQ_BUILD_GRANARY",    title = "Build Granary Post (AutoFeed)", target = 1,  rewardCoins = 30, rewardNatureCard = false, navTarget = QuestNavTarget.ShopGranary },
        new GuidedStepDef { id = "NQ_BUILD_RIVER",      title = "Place a River (+20% boost)",    target = 1,  rewardCoins = 30, rewardNatureCard = false, navTarget = QuestNavTarget.ShopRiver },
        new GuidedStepDef { id = "NQ_BUILD_BREEDING",   title = "Build Breeding Tower",          target = 1,  rewardCoins = 35, rewardNatureCard = false, navTarget = QuestNavTarget.ShopBreedingTower },
        new GuidedStepDef { id = "NQ_BREED_HYBRID",     title = "Breed 1 Hybrid creature",       target = 1,  rewardCoins = 35, rewardNatureCard = false, navTarget = QuestNavTarget.CreationLab },
        new GuidedStepDef { id = "NQ_HABITAT_10",       title = "Expand a biome to 10 hex",      target = 10, rewardCoins = 35, rewardNatureCard = false, navTarget = QuestNavTarget.ShopNature },
        new GuidedStepDef { id = "NQ_SCORE_50",         title = "Reach 50 Harmony score",        target = 50, rewardCoins = 40, rewardNatureCard = false, navTarget = QuestNavTarget.Achievements }
    };

    private static readonly GuidedStepDef[] OrderSteps =
    {
        new GuidedStepDef { id = "NQ_ORDER_1", title = "Complete 1st order",  target = 1, rewardCoins = 20, navTarget = QuestNavTarget.Orders },
        new GuidedStepDef { id = "NQ_ORDER_3", title = "Complete 3 orders",   target = 3, rewardCoins = 25, navTarget = QuestNavTarget.Orders },
        new GuidedStepDef { id = "NQ_ORDER_5", title = "Complete 5 orders",   target = 5, rewardCoins = 30, navTarget = QuestNavTarget.Orders }
    };

    private RectTransform panelRect;
    private RoundedCapsuleGraphic panelBg;
    private Image headerChevron;
    private GameObject collapsedDot;
    private RectTransform rowsContainer;
    private readonly List<QuestRowView> rowViews = new List<QuestRowView>();
    private readonly List<QuestItem> activeQuests = new List<QuestItem>();

    private bool isExpanded = true;
    private float nextRefreshTime;
    private HabitatRuntimeManager subscribedHabitatMgr;
    private OrderBoardSystem subscribedOrderBoard;
    private ResourceInventory subscribedInventory;
    private ScoreManager subscribedScoreMgr;
    private CurrencyWallet subscribedWallet;
    private AchievementManager subscribedAchMgr;
    private CraftingQueueSystem subscribedCrafting;
    private CreatureCareManager subscribedCareMgr;
    private FeatureUnlockRuntime subscribedUnlockMgr;
    private BreedingManager subscribedBreedingMgr;
    private WildPackIncidentManager subscribedWildMgr;
    private ResourceProductionRuntime subscribedProduction;

    private void Start()
    {
        if (WorldLaunch.IsVisit || VisitSession.Active)
        {
            gameObject.SetActive(false);
            return;
        }

        BuildUI();
        EnsureEventSubscriptions();
        RefreshQuests();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextRefreshTime) return;
        nextRefreshTime = Time.unscaledTime + 0.8f;
        EnsureEventSubscriptions();
        RefreshQuests();
    }

    private void OnDestroy()
    {
        if (subscribedHabitatMgr != null) subscribedHabitatMgr.HabitatsChanged -= OnSourceChanged;
        if (subscribedOrderBoard != null) subscribedOrderBoard.OnBoardChanged -= OnSourceChanged;
        if (subscribedInventory != null) subscribedInventory.OnInventoryChanged -= OnInventoryChanged;
        if (subscribedScoreMgr != null) subscribedScoreMgr.OnScoreChanged -= OnScoreChanged;
        if (subscribedWallet != null) subscribedWallet.OnBalanceChanged -= OnBalanceChanged;
        if (subscribedAchMgr != null) subscribedAchMgr.OnAchievementsUpdated -= OnSourceChanged;
        if (subscribedCrafting != null)
        {
            subscribedCrafting.OnJobStarted -= OnCraftJobStarted;
            subscribedCrafting.OnQueueChanged -= OnSourceChanged;
        }
        if (subscribedCareMgr != null)
        {
            subscribedCareMgr.OnCareProgressChanged -= OnCareProgressChanged;
            subscribedCareMgr.OnRankUpgraded -= OnRankUpgraded;
        }
        if (subscribedUnlockMgr != null) subscribedUnlockMgr.OnFeatureLocksChanged -= OnSourceChanged;
        if (subscribedBreedingMgr != null) subscribedBreedingMgr.OnBreedingComplete -= OnBreedingComplete;
        if (subscribedWildMgr != null)
        {
            subscribedWildMgr.OnIncidentSpawned -= OnWildIncidentChanged;
            subscribedWildMgr.OnIncidentResolved -= OnWildIncidentResolved;
        }
        if (subscribedProduction != null)
        {
            subscribedProduction.ResourcesCollected -= OnResourcesCollected;
            subscribedProduction.ResidentsChanged -= OnSourceChanged;
        }
    }

    private void EnsureEventSubscriptions()
    {
        if (subscribedHabitatMgr == null && HabitatRuntimeManager.TryGetActive(out HabitatRuntimeManager hm))
        {
            subscribedHabitatMgr = hm;
            subscribedHabitatMgr.HabitatsChanged += OnSourceChanged;
        }
        if (subscribedOrderBoard == null && OrderBoardSystem.HasInstance)
        {
            subscribedOrderBoard = OrderBoardSystem.Instance;
            subscribedOrderBoard.OnBoardChanged += OnSourceChanged;
        }
        if (subscribedInventory == null && ResourceInventory.HasInstance)
        {
            subscribedInventory = ResourceInventory.Instance;
            subscribedInventory.OnInventoryChanged += OnInventoryChanged;
        }
        if (subscribedScoreMgr == null && ScoreManager.Instance != null)
        {
            subscribedScoreMgr = ScoreManager.Instance;
            subscribedScoreMgr.OnScoreChanged += OnScoreChanged;
        }
        if (subscribedWallet == null && CurrencyWallet.HasInstance)
        {
            subscribedWallet = CurrencyWallet.Instance;
            subscribedWallet.OnBalanceChanged += OnBalanceChanged;
        }
        if (subscribedAchMgr == null && AchievementManager.HasInstance)
        {
            subscribedAchMgr = AchievementManager.Instance;
            subscribedAchMgr.OnAchievementsUpdated += OnSourceChanged;
        }
        if (subscribedCrafting == null)
        {
            var cqs = FindAnyObjectByType<CraftingQueueSystem>();
            if (cqs != null)
            {
                subscribedCrafting = cqs;
                subscribedCrafting.OnJobStarted += OnCraftJobStarted;
                subscribedCrafting.OnQueueChanged += OnSourceChanged;
            }
        }
        if (subscribedCareMgr == null && CreatureCareManager.HasInstance)
        {
            subscribedCareMgr = CreatureCareManager.Instance;
            subscribedCareMgr.OnCareProgressChanged += OnCareProgressChanged;
            subscribedCareMgr.OnRankUpgraded += OnRankUpgraded;
        }
        if (subscribedUnlockMgr == null && FeatureUnlockRuntime.HasInstance)
        {
            subscribedUnlockMgr = FeatureUnlockRuntime.Instance;
            subscribedUnlockMgr.OnFeatureLocksChanged += OnSourceChanged;
        }
        if (subscribedBreedingMgr == null && BreedingManager.Instance != null)
        {
            subscribedBreedingMgr = BreedingManager.Instance;
            subscribedBreedingMgr.OnBreedingComplete += OnBreedingComplete;
        }
        if (subscribedWildMgr == null)
        {
            var wm = FindAnyObjectByType<WildPackIncidentManager>();
            if (wm != null)
            {
                subscribedWildMgr = wm;
                subscribedWildMgr.OnIncidentSpawned += OnWildIncidentChanged;
                subscribedWildMgr.OnIncidentResolved += OnWildIncidentResolved;
            }
        }
        if (subscribedProduction == null)
        {
            var prod = FindAnyObjectByType<ResourceProductionRuntime>();
            if (prod != null)
            {
                subscribedProduction = prod;
                subscribedProduction.ResourcesCollected += OnResourcesCollected;
                subscribedProduction.ResidentsChanged += OnSourceChanged;
            }
        }
    }

    private void OnSourceChanged() => RefreshQuests();
    private void OnScoreChanged(int _) => RefreshQuests();
    private void OnInventoryChanged(string _id, int _amount, int _delta) => RefreshQuests();
    private void OnCraftJobStarted(ActiveCraftingJob _) { SetProgressFlag(CraftedOnceFlagId); RefreshQuests(); }
    private void OnCareProgressChanged(string _id, int _val) { SetProgressFlag(CaredOnceFlagId); RefreshQuests(); }
    private void OnRankUpgraded(string _id, CreatureQualityRank _rank) { SetProgressFlag(CaredOnceFlagId); RefreshQuests(); }
    private void OnBreedingComplete(int _chamber, CardData _offspring) { SetProgressFlag(BredHybridOnceFlagId); RefreshQuests(); }
    private void OnWildIncidentChanged(WildPackIncident _) => RefreshQuests();
    private void OnWildIncidentResolved(WildPackIncident _inc, bool _rewarded) => RefreshQuests();

    private void OnResourcesCollected(ResourceCollectionReceipt receipt)
    {
        if (receipt != null && receipt.TotalTransferred > 0) SetProgressFlag(CollectedOnceFlagId);
        RefreshQuests();
    }

    private void OnBalanceChanged(int balance, int delta, CoinReason reason)
    {
        if (reason == CoinReason.OrderReward && delta > 0)
        {
            IncrementDeliveredOrderCount();
        }
        RefreshQuests();
    }

    private void BuildUI()
    {
        panelBg = LumiWorldUITheme.CreateVectorSurface(
            transform,
            "NextStepPanel",
            new Color(0.937f, 0.918f, 0.886f, 0.97f),
            new Color(0.835f, 0.808f, 0.765f, 1f),
            radius: 15f,
            borderThickness: 1.3f,
            shadowDepth: 3.5f,
            shadowAlpha: 0.16f,
            fullCapsule: false,
            raycastTarget: true);
        panelRect = panelBg.rectTransform;
        LumiWorldUITheme.PlaceTopLeft(panelRect, LeftX, TopY, PanelWidth, HeaderHeight + PanelPad * 2f);

        // Header button (toggles collapse) — stretches horizontally with panelRect so right-aligned dot & chevron stay inside when collapsed
        GameObject hdrObj = new GameObject("Header", typeof(RectTransform), typeof(Image), typeof(Button));
        hdrObj.transform.SetParent(panelRect, false);
        RectTransform hdrRt = (RectTransform)hdrObj.transform;
        hdrRt.anchorMin = new Vector2(0f, 1f);
        hdrRt.anchorMax = new Vector2(1f, 1f);
        hdrRt.pivot = new Vector2(0.5f, 1f);
        hdrRt.anchoredPosition = Vector2.zero;
        hdrRt.sizeDelta = new Vector2(0f, HeaderHeight + 2f);
        hdrObj.GetComponent<Image>().color = Color.clear;
        Button hdrBtn = hdrObj.GetComponent<Button>();
        hdrBtn.transition = Selectable.Transition.None;
        hdrBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        hdrBtn.onClick.AddListener(ToggleExpanded);

        GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        icObj.transform.SetParent(hdrRt, false);
        RectTransform icRt = (RectTransform)icObj.transform;
        icRt.anchorMin = icRt.anchorMax = new Vector2(0f, 0.5f);
        icRt.pivot = new Vector2(0f, 0.5f);
        icRt.anchoredPosition = new Vector2(13f, 0f);
        icRt.sizeDelta = new Vector2(17f, 17f);
        Image icImg = icObj.GetComponent<Image>();
        icImg.sprite = LumiWorldUITheme.Glyph("G-04");
        icImg.color = LumiWorldUITheme.Text;
        icImg.preserveAspect = true;
        icImg.raycastTarget = false;

        TextMeshProUGUI hdrTitle = LumiWorldUITheme.CreateLabel(hdrRt, "Title", "Next Steps", 14f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineLeft);
        RectTransform hdrTitleRt = hdrTitle.rectTransform;
        hdrTitleRt.anchorMin = hdrTitleRt.anchorMax = new Vector2(0f, 0.5f);
        hdrTitleRt.pivot = new Vector2(0f, 0.5f);
        hdrTitleRt.anchoredPosition = new Vector2(36f, -1.5f);
        hdrTitleRt.sizeDelta = new Vector2(92f, 24f);

        collapsedDot = new GameObject("ReadyDot", typeof(RectTransform), typeof(RoundedCapsuleGraphic));
        collapsedDot.transform.SetParent(hdrRt, false);
        RectTransform dotRt = (RectTransform)collapsedDot.transform;
        dotRt.anchorMin = dotRt.anchorMax = new Vector2(1f, 0.5f);
        dotRt.pivot = new Vector2(1f, 0.5f);
        dotRt.anchoredPosition = new Vector2(-32f, 0f);
        dotRt.sizeDelta = new Vector2(9f, 9f);
        var dotGraphic = collapsedDot.GetComponent<RoundedCapsuleGraphic>();
        dotGraphic.ConfigurePill(LumiWorldUITheme.Success, Color.clear, 4.5f, fullCapsule: true, borderWidth: 0f, shadowAlpha: 0f);
        dotGraphic.raycastTarget = false;
        collapsedDot.SetActive(false);

        GameObject chevObj = new GameObject("Chevron", typeof(RectTransform), typeof(Image));
        chevObj.transform.SetParent(hdrRt, false);
        RectTransform chevRt = (RectTransform)chevObj.transform;
        chevRt.anchorMin = chevRt.anchorMax = new Vector2(1f, 0.5f);
        chevRt.pivot = new Vector2(1f, 0.5f);
        chevRt.anchoredPosition = new Vector2(-12f, 0f);
        chevRt.sizeDelta = new Vector2(12f, 12f);
        headerChevron = chevObj.GetComponent<Image>();
        headerChevron.sprite = LumiWorldUITheme.Glyph("ChevronUp");
        headerChevron.color = LumiWorldUITheme.Muted;
        headerChevron.preserveAspect = true;
        headerChevron.raycastTarget = false;

        rowsContainer = EconomyHUD.CreateRect("Rows", panelRect);
        rowsContainer.anchorMin = new Vector2(0f, 1f);
        rowsContainer.anchorMax = new Vector2(1f, 1f);
        rowsContainer.pivot = new Vector2(0.5f, 1f);
        rowsContainer.anchoredPosition = new Vector2(0f, -HeaderHeight);
        rowsContainer.sizeDelta = new Vector2(0f, 100f);

        for (int i = 0; i < 2; i++)
        {
            rowViews.Add(CreateRowView(i));
        }
    }

    private QuestRowView CreateRowView(int index)
    {
        float y = index * (RowHeight + RowGap);
        float rowW = PanelWidth - PanelPad * 2f;

        RoundedCapsuleGraphic bg = LumiWorldUITheme.CreateVectorSurface(
            rowsContainer,
            "QuestRow_" + index,
            LumiWorldUITheme.Slot,
            new Color(0.875f, 0.848f, 0.805f, 1f),
            radius: 11f,
            borderThickness: 1f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: false,
            raycastTarget: true);
        RectTransform rt = bg.rectTransform;
        LumiWorldUITheme.PlaceTopLeft(rt, PanelPad, y, rowW, RowHeight);

        Button rowBtn = rt.gameObject.AddComponent<Button>();
        rowBtn.targetGraphic = bg;
        LumiWorldUITheme.ApplyButtonDisabledNeutral(rowBtn);

        TextMeshProUGUI titleTxt = LumiWorldUITheme.CreateLabel(rt, "Title", "", 12.5f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineLeft, wrap: true);
        titleTxt.enableAutoSizing = true;
        titleTxt.fontSizeMin = 10.5f;
        titleTxt.fontSizeMax = 13f;
        LumiWorldUITheme.PlaceTopLeft(titleTxt.rectTransform, 12f, 6f, rowW - 114f, 34f);

        // Progress bar track + fill at bottom of row
        RoundedCapsuleGraphic track = LumiWorldUITheme.CreateVectorSurface(
            rt,
            "Track",
            new Color(0.88f, 0.85f, 0.81f, 1f),
            Color.clear,
            radius: 2.5f,
            borderThickness: 0f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: true,
            raycastTarget: false);
        RectTransform trackRt = track.rectTransform;
        LumiWorldUITheme.PlaceTopLeft(trackRt, 12f, RowHeight - 11f, rowW - 24f, 5f);

        RoundedCapsuleGraphic fill = LumiWorldUITheme.CreateVectorSurface(
            trackRt,
            "Fill",
            LumiWorldUITheme.Success,
            Color.clear,
            radius: 2.5f,
            borderThickness: 0f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: true,
            raycastTarget: false);
        RectTransform fillRt = fill.rectTransform;
        fillRt.anchorMin = new Vector2(0f, 0f);
        fillRt.anchorMax = new Vector2(0f, 1f);
        fillRt.pivot = new Vector2(0f, 0.5f);
        fillRt.offsetMin = Vector2.zero;
        fillRt.offsetMax = Vector2.zero;

        // Claim Button (shown when claimable)
        RoundedCapsuleGraphic claimBg = LumiWorldUITheme.CreateVectorSurface(
            rt,
            "ClaimBtn",
            LumiWorldUITheme.Success,
            Color.clear,
            radius: 14f,
            borderThickness: 0f,
            shadowDepth: 1.5f,
            shadowAlpha: 0.14f,
            fullCapsule: true,
            raycastTarget: true);
        RectTransform claimRt = claimBg.rectTransform;
        LumiWorldUITheme.PlaceTopLeft(claimRt, rowW - 96f, 9f, 88f, 28f);
        TextMeshProUGUI claimLbl = LumiWorldUITheme.CreateLabel(claimRt, "Text", "Claim", 11.5f, Color.white, true, TextAlignmentOptions.Center);
        claimLbl.enableAutoSizing = true;
        claimLbl.fontSizeMin = 9.5f;
        claimLbl.fontSizeMax = 11.5f;
        LumiWorldUITheme.Stretch(claimLbl.rectTransform, 6f);
        Button claimBtn = claimBg.gameObject.AddComponent<Button>();
        claimBtn.targetGraphic = claimBg;
        LumiWorldUITheme.ApplyButtonDisabledNeutral(claimBtn);

        // Reward pill (shown while in progress)
        RectTransform rewardRt = EconomyHUD.CreateRect("RewardPill", rt);
        LumiWorldUITheme.PlaceTopLeft(rewardRt, rowW - 96f, 9f, 88f, 28f);
        GameObject coinObj = new GameObject("Coin", typeof(RectTransform), typeof(Image));
        coinObj.transform.SetParent(rewardRt, false);
        LumiWorldUITheme.PlaceTopLeft((RectTransform)coinObj.transform, 16f, 6f, 16f, 16f);
        Image coinImg = coinObj.GetComponent<Image>();
        coinImg.sprite = EconomyHUD.CoinSprite;
        coinImg.preserveAspect = true;
        coinImg.raycastTarget = false;

        TextMeshProUGUI rewTxt = LumiWorldUITheme.CreateLabel(rewardRt, "Reward", "+20", 12f, LumiWorldUITheme.Muted, true, TextAlignmentOptions.MidlineRight);
        LumiWorldUITheme.PlaceTopLeft(rewTxt.rectTransform, 34f, 2f, 48f, 24f);

        RectTransform floatLayer = EconomyHUD.CreateRect("Float", rt);
        LumiWorldUITheme.Stretch(floatLayer);

        var view = new QuestRowView
        {
            root = rt,
            bg = bg,
            rowButton = rowBtn,
            titleText = titleTxt,
            progressFill = fillRt,
            claimButton = claimBtn,
            claimBg = claimBg,
            claimLabel = claimLbl,
            rewardBadgeRect = rewardRt,
            rewardCoinIcon = coinImg,
            rewardText = rewTxt,
            floatLayer = floatLayer
        };

        rowBtn.onClick.AddListener(() => OnRowClicked(view));
        claimBtn.onClick.AddListener(() => OnClaimClicked(view));
        return view;
    }

    private void ToggleExpanded()
    {
        isExpanded = !isExpanded;
        GameAudioManager.Instance?.PlayClick();
        ApplyLayout();
    }

    private void RefreshQuests()
    {
        activeQuests.Clear();

        QuestItem slotA = EvaluateEcosystemQuest();
        if (slotA != null) activeQuests.Add(slotA);

        QuestItem slotB = EvaluateOrderQuest();
        if (slotB != null) activeQuests.Add(slotB);

        if (activeQuests.Count < 2)
        {
            QuestItem ach = EvaluateReadyAchievementQuest();
            if (ach != null) activeQuests.Add(ach);
        }

        for (int i = 0; i < rowViews.Count; i++)
        {
            QuestRowView view = rowViews[i];
            if (i >= activeQuests.Count)
            {
                view.boundItem = null;
                view.root.gameObject.SetActive(false);
                continue;
            }

            QuestItem item = activeQuests[i];
            view.boundItem = item;
            view.root.gameObject.SetActive(true);

            string progressSuffix = !string.IsNullOrEmpty(item.overrideStatusLabel)
                ? $" ({item.overrideStatusLabel})"
                : $" ({Mathf.Min(item.current, item.target)}/{item.target})";
            view.titleText.text = item.title + progressSuffix;

            float ratio = item.target > 0 ? Mathf.Clamp01((float)item.current / item.target) : 0f;
            view.progressFill.anchorMax = new Vector2(ratio, 1f);

            bool showClaim = item.isClaimable;
            view.claimButton.gameObject.SetActive(showClaim);
            bool hasReward = !showClaim && (item.rewardCoins > 0 || item.rewardNatureCard);
            view.rewardBadgeRect.gameObject.SetActive(hasReward);

            if (showClaim)
            {
                view.claimLabel.text = item.rewardNatureCard ? "Claim +1" : $"Claim +{item.rewardCoins}";
            }
            else if (hasReward)
            {
                view.rewardCoinIcon.gameObject.SetActive(!item.rewardNatureCard && item.rewardCoins > 0);
                if (item.rewardNatureCard)
                {
                    LumiWorldUITheme.PlaceTopLeft(view.rewardText.rectTransform, 0f, 2f, 84f, 24f);
                    view.rewardText.text = "+1 Card";
                }
                else
                {
                    LumiWorldUITheme.PlaceTopLeft(view.rewardText.rectTransform, 34f, 2f, 48f, 24f);
                    view.rewardText.text = "+" + item.rewardCoins;
                }
            }
        }

        ApplyLayout();
    }

    private void ApplyLayout()
    {
        if (panelRect == null || panelBg == null) return;

        bool anyClaimable = activeQuests.Exists(q => q.isClaimable);
        if (collapsedDot != null) collapsedDot.SetActive(!isExpanded && anyClaimable);

        if (activeQuests.Count == 0)
        {
            panelRect.gameObject.SetActive(false);
            return;
        }
        panelRect.gameObject.SetActive(true);

        if (headerChevron != null)
        {
            headerChevron.sprite = LumiWorldUITheme.Glyph(isExpanded ? "ChevronUp" : "ChevronDown");
        }

        if (rowsContainer != null) rowsContainer.gameObject.SetActive(isExpanded);

        if (isExpanded)
        {
            int count = Mathf.Min(activeQuests.Count, rowViews.Count);
            float rowsH = count * RowHeight + Mathf.Max(0, count - 1) * RowGap;
            float totalH = HeaderHeight + rowsH + PanelPad;
            LumiWorldUITheme.PlaceTopLeft(panelRect, LeftX, TopY, PanelWidth, totalH);
            panelBg.ConfigurePill(
                new Color(0.937f, 0.918f, 0.886f, 0.97f),
                new Color(0.835f, 0.808f, 0.765f, 1f),
                radius: 15f,
                fullCapsule: false,
                borderWidth: 1.3f,
                shadowAlpha: 0.16f,
                shadowDepth: 3.5f,
                shadowBlur: 6f);
        }
        else
        {
            LumiWorldUITheme.PlaceTopLeft(panelRect, LeftX, TopY, CollapsedWidth, HeaderHeight + 2f);
            panelBg.ConfigurePill(
                new Color(0.937f, 0.918f, 0.886f, 0.97f),
                new Color(0.835f, 0.808f, 0.765f, 1f),
                radius: (HeaderHeight + 2f) * 0.5f,
                fullCapsule: true,
                borderWidth: 1.3f,
                shadowAlpha: 0.16f,
                shadowDepth: 3.5f,
                shadowBlur: 6f);
        }
    }

    private QuestItem EvaluateEcosystemQuest()
    {
        CollectWorldMetrics(out WorldMetrics m);

        foreach (GuidedStepDef step in EcosystemSteps)
        {
            if (IsQuestClaimed(step.id)) continue;

            int progress;
            switch (step.id)
            {
                case "NQ_HABITAT_3":
                case "NQ_HABITAT_6":
                case "NQ_HABITAT_10":
                    progress = m.maxClusterHex;
                    break;
                case "NQ_CREATURE_1":
                case "NQ_CREATURE_3":
                    progress = m.totalResidents;
                    break;
                case "NQ_ASSIGN_RESOURCE":
                    progress = m.assignedUnlockedSlots > 0 ? 1 : 0;
                    break;
                case "NQ_COLLECT_1":
                    progress = m.hasCollected ? 1 : 0;
                    break;
                case "NQ_BIOME_2":
                case "NQ_BIOME_3":
                    progress = m.distinctBiomes;
                    break;
                case "NQ_CRAFT_1":
                    progress = m.hasCrafted ? 1 : 0;
                    break;
                case "NQ_CARE_1":
                    progress = m.hasCaredOrRanked ? 1 : 0;
                    break;
                case "NQ_BUILD_GRANARY":
                    progress = m.hasGranary ? 1 : 0;
                    break;
                case "NQ_BUILD_RIVER":
                    progress = m.hasRiver ? 1 : 0;
                    break;
                case "NQ_BUILD_BREEDING":
                    progress = m.hasBreedingTower ? 1 : 0;
                    break;
                case "NQ_BREED_HYBRID":
                    progress = m.hasHybrid ? 1 : 0;
                    break;
                default:
                    progress = m.score;
                    break;
            }

            bool done = progress >= step.target;
            string habId = null;
            if (!done && step.navTarget == QuestNavTarget.HabitatPanel)
            {
                HabitatState targetHab = step.id == "NQ_ASSIGN_RESOURCE"
                    ? FindIdleHabitatNeedingAssignment(requireZeroAssigned: false)
                    : FindTargetHabitatForCollectOrCare(step.id == "NQ_CARE_1");
                habId = targetHab != null ? targetHab.habitatId : null;
            }

            return new QuestItem
            {
                id = step.id,
                title = step.title,
                current = Mathf.Min(progress, step.target),
                target = step.target,
                rewardCoins = step.rewardCoins,
                rewardNatureCard = step.rewardNatureCard,
                isClaimable = done,
                isCompleted = done,
                navTarget = step.navTarget,
                targetHabitatId = habId
            };
        }

        return null;
    }

    private QuestItem EvaluateOrderQuest()
    {
        int delivered = GetDeliveredOrderCount();
        ActiveOrder bestOrder = FindClosestActiveOrder(out string bestTitle, out int orderHave, out int orderNeed, out bool orderReady);
        QuestItem contextualBlocker = !orderReady ? EvaluateContextualReminder() : null;

        foreach (GuidedStepDef step in OrderSteps)
        {
            if (IsQuestClaimed(step.id)) continue;

            bool done = delivered >= step.target;
            if (done)
            {
                return new QuestItem
                {
                    id = step.id,
                    title = step.title,
                    current = step.target,
                    target = step.target,
                    rewardCoins = step.rewardCoins,
                    isClaimable = true,
                    isCompleted = true,
                    navTarget = QuestNavTarget.Orders
                };
            }

            if (contextualBlocker != null) return contextualBlocker;

            if (bestOrder != null)
            {
                return new QuestItem
                {
                    id = step.id,
                    title = bestTitle,
                    current = orderReady ? 1 : orderHave,
                    target = orderReady ? 1 : Mathf.Max(1, orderNeed),
                    rewardCoins = step.rewardCoins,
                    isClaimable = false,
                    isCompleted = false,
                    navTarget = QuestNavTarget.Orders,
                    overrideStatusLabel = orderReady ? "Ready" : null
                };
            }

            return new QuestItem
            {
                id = step.id,
                title = step.title,
                current = delivered,
                target = step.target,
                rewardCoins = step.rewardCoins,
                isClaimable = false,
                isCompleted = false,
                navTarget = QuestNavTarget.Orders
            };
        }

        if (contextualBlocker != null) return contextualBlocker;

        // After all guided order steps are claimed, keep showing the live order progress without extra bonus coins
        if (bestOrder != null)
        {
            return new QuestItem
            {
                id = "NQ_ORDER_LIVE",
                title = bestTitle,
                current = orderReady ? 1 : orderHave,
                target = orderReady ? 1 : Mathf.Max(1, orderNeed),
                rewardCoins = 0,
                isClaimable = false,
                isCompleted = orderReady,
                navTarget = QuestNavTarget.Orders,
                overrideStatusLabel = orderReady ? "Ready" : null
            };
        }

        return null;
    }

    private QuestItem EvaluateContextualReminder()
    {
        // 1. Wild Pack đang chiếm cụm
        if (subscribedWildMgr == null) subscribedWildMgr = FindAnyObjectByType<WildPackIncidentManager>();
        if (subscribedWildMgr != null && subscribedWildMgr.ActiveIncidents != null && subscribedWildMgr.ActiveIncidents.Count > 0)
        {
            WildPackIncident inc = subscribedWildMgr.ActiveIncidents[0];
            if (inc != null && inc.IsActive)
            {
                string biome = inc.HostCluster != null ? inc.HostCluster.BiomeName : "biome";
                return new QuestItem
                {
                    id = "NQ_CTX_WILD",
                    title = $"Calm Wild Alpha on {biome}",
                    current = 0,
                    target = 1,
                    navTarget = QuestNavTarget.WildAlpha,
                    overrideStatusLabel = "Locate"
                };
            }
        }

        // 2. Cụm đã có thú nhưng chưa assign bất kỳ slot nào
        if (IsQuestClaimed("NQ_ASSIGN_RESOURCE"))
        {
            HabitatState idleHabitat = FindIdleHabitatNeedingAssignment(requireZeroAssigned: true);
            if (idleHabitat != null)
            {
                return new QuestItem
                {
                    id = "NQ_IDLE_ASSIGN",
                    title = $"Assign {idleHabitat.affinity} resource",
                    current = 0,
                    target = 1,
                    navTarget = QuestNavTarget.HabitatPanel,
                    targetHabitatId = idleHabitat.habitatId,
                    overrideStatusLabel = "Tap"
                };
            }
        }

        // 3. Có món Crafting hoàn thành đang chờ nhận
        if (subscribedCrafting == null) subscribedCrafting = FindAnyObjectByType<CraftingQueueSystem>();
        if (subscribedCrafting != null && subscribedCrafting.GetCompletedCount() > 0)
        {
            return new QuestItem
            {
                id = "NQ_CTX_CRAFT_CLAIM",
                title = "Claim crafted item",
                current = 1,
                target = 1,
                isCompleted = true,
                navTarget = QuestNavTarget.Crafting,
                overrideStatusLabel = "Ready"
            };
        }

        // 4. Có thú đang đói trong khi chưa mở Auto Feeding
        bool hasAutoFeed = FeatureUnlockRuntime.HasInstance && FeatureUnlockRuntime.Instance.IsUnlocked(GameFeatureId.AutoFeeding);
        if (!hasAutoFeed)
        {
            HabitatState hungryHab = FindHungryHabitat(out string hungrySpeciesName);
            if (hungryHab != null)
            {
                return new QuestItem
                {
                    id = "NQ_CTX_HUNGRY",
                    title = $"Feed hungry {hungrySpeciesName}",
                    current = 0,
                    target = 1,
                    navTarget = QuestNavTarget.HabitatPanel,
                    targetHabitatId = hungryHab.habitatId,
                    overrideStatusLabel = "Tap"
                };
            }
        }

        return null;
    }

    private static QuestItem EvaluateReadyAchievementQuest()
    {
        if (!AchievementManager.HasInstance) return null;
        foreach (AchievementGoal goal in AchievementManager.Instance.Achievements)
        {
            if (goal != null && goal.IsCompleted && !goal.isClaimed)
            {
                return new QuestItem
                {
                    id = "NQ_ACH_READY",
                    title = "Claim achievement reward",
                    current = 1,
                    target = 1,
                    rewardCoins = 0,
                    isClaimable = false,
                    isCompleted = true,
                    navTarget = QuestNavTarget.Achievements,
                    overrideStatusLabel = "Ready"
                };
            }
        }
        return null;
    }

    private struct WorldMetrics
    {
        public int maxClusterHex;
        public int totalResidents;
        public int distinctBiomes;
        public int assignedUnlockedSlots;
        public int score;
        public bool hasCollected;
        public bool hasCrafted;
        public bool hasCaredOrRanked;
        public bool hasGranary;
        public bool hasRiver;
        public bool hasBreedingTower;
        public bool hasHybrid;
    }

    private void CollectWorldMetrics(out WorldMetrics m)
    {
        m = default;
        var biomeSet = new HashSet<BiomeAffinity>();

        if (HabitatRuntimeManager.TryGetActive(out HabitatRuntimeManager hm) && hm.Habitats != null)
        {
            foreach (HabitatState h in hm.Habitats)
            {
                if (h == null || h.island != HabitatIsland.Starter) continue;
                int count = h.HexCount;
                if (count > m.maxClusterHex) m.maxClusterHex = count;
                if (h.IsFormedBiome && h.affinity != BiomeAffinity.None)
                {
                    biomeSet.Add(h.affinity);
                    m.assignedUnlockedSlots += CountAssignedUnlockedSlots(h);
                }
                if (h.residents != null)
                {
                    m.totalResidents += h.residents.Count;
                    foreach (HabitatResident res in h.residents)
                    {
                        if (res == null) continue;
                        if (res.qualityRank >= CreatureQualityRank.RankII) m.hasCaredOrRanked = true;
                        if (CreatureCareManager.HasInstance && CreatureCareManager.Instance.GetCareProgress(res.individualId) > 0)
                            m.hasCaredOrRanked = true;
                        if (HybridCreatureTraitService.IsHybrid(res.speciesId)) m.hasHybrid = true;
                    }
                }
            }
        }

        m.distinctBiomes = biomeSet.Count;
        m.score = ScoreManager.Instance != null ? ScoreManager.Instance.CurrentScore : 0;

        m.hasCollected = HasProgressFlag(CollectedOnceFlagId) || HasAnyWarehouseStock();
        if (!m.hasCollected && AchievementManager.HasInstance)
        {
            foreach (var g in AchievementManager.Instance.Achievements)
            {
                if (g != null && g.id == "ACH_HARVEST_10" && g.currentCount > 0) { m.hasCollected = true; break; }
            }
        }

        if (subscribedCrafting == null) subscribedCrafting = FindAnyObjectByType<CraftingQueueSystem>();
        m.hasCrafted = HasProgressFlag(CraftedOnceFlagId)
            || (subscribedCrafting != null && subscribedCrafting.ActiveJobs != null && subscribedCrafting.ActiveJobs.Count > 0)
            || HasAnyCraftedStock();

        if (!m.hasCaredOrRanked) m.hasCaredOrRanked = HasProgressFlag(CaredOnceFlagId);

        if (FeatureUnlockRuntime.HasInstance)
        {
            m.hasGranary = FeatureUnlockRuntime.Instance.IsUnlocked(GameFeatureId.AutoFeeding);
            m.hasBreedingTower = FeatureUnlockRuntime.Instance.IsUnlocked(GameFeatureId.CreationLab);
        }

        var riverMgr = FindAnyObjectByType<RiverNetworkManager>();
        m.hasRiver = riverMgr != null && riverMgr.RiverMap != null && riverMgr.RiverMap.Count > 0;

        if (!m.hasHybrid)
        {
            m.hasHybrid = HasProgressFlag(BredHybridOnceFlagId) || HasHybridCardInHand();
        }
    }

    private static string[] cachedCraftedIds;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticCache()
    {
        cachedCraftedIds = null;
    }

    private static bool HasAnyWarehouseStock()
    {
        if (!ResourceInventory.HasInstance) return false;
        foreach (ResourceData r in ResourceCatalog.All)
        {
            if (r != null && ResourceInventory.Instance.GetAmount(r.resourceID) > 0) return true;
        }
        return false;
    }

    private static bool HasAnyCraftedStock()
    {
        if (!ResourceInventory.HasInstance) return false;
        if (cachedCraftedIds == null)
        {
            var ids = new List<string>();
            foreach (CraftingRecipeData recipe in Resources.LoadAll<CraftingRecipeData>(string.Empty))
            {
                if (recipe?.outputResource != null && !string.IsNullOrEmpty(recipe.outputResource.resourceID))
                {
                    ids.Add(recipe.outputResource.resourceID);
                }
            }
            cachedCraftedIds = ids.ToArray();
        }
        for (int i = 0; i < cachedCraftedIds.Length; i++)
        {
            if (ResourceInventory.Instance.GetAmount(cachedCraftedIds[i]) > 0) return true;
        }
        return false;
    }

    private static bool HasHybridCardInHand()
    {
        if (CardDeskController.Instance == null) return false;
        foreach (CardData c in CardShop.Cards)
        {
            if (c != null && c.cardType == CardType.Creature && c.animalSpeciesData != null &&
                HybridCreatureTraitService.IsHybrid(c.animalSpeciesData.speciesID) &&
                CardDeskController.Instance.GetHeldCount(c.cardID) > 0)
            {
                return true;
            }
        }
        return false;
    }

    private HabitatState FindTargetHabitatForCollectOrCare(bool preferHungryOrRankI)
    {
        if (preferHungryOrRankI)
        {
            HabitatState hungry = FindHungryHabitat(out _);
            if (hungry != null) return hungry;
        }
        else
        {
            if (subscribedProduction == null) subscribedProduction = FindAnyObjectByType<ResourceProductionRuntime>();
            if (subscribedProduction != null && subscribedProduction.States != null &&
                HabitatRuntimeManager.TryGetActive(out HabitatRuntimeManager hmReady))
            {
                foreach (var st in subscribedProduction.States)
                {
                    if (st?.buffers == null) continue;
                    bool hasReady = false;
                    for (int i = 0; i < st.buffers.Count; i++)
                    {
                        if (st.buffers[i] != null && st.buffers[i].amount > 0) { hasReady = true; break; }
                    }
                    if (!hasReady) continue;
                    HabitatState hab = hmReady.FindHabitat(st.habitatId);
                    if (hab != null && hab.IsFormedBiome) return hab;
                }
            }
        }

        if (HabitatRuntimeManager.TryGetActive(out HabitatRuntimeManager hm) && hm.Habitats != null)
        {
            foreach (HabitatState h in hm.Habitats)
            {
                if (h != null && h.IsFormedBiome && h.residents != null && h.residents.Count > 0) return h;
            }
        }
        return null;
    }

    private HabitatState FindHungryHabitat(out string speciesLabel)
    {
        speciesLabel = "creature";
        if (!HabitatRuntimeManager.TryGetActive(out HabitatRuntimeManager hm) || hm.Habitats == null) return null;
        if (subscribedProduction == null) subscribedProduction = FindAnyObjectByType<ResourceProductionRuntime>();
        if (subscribedProduction == null) return null;

        foreach (HabitatState h in hm.Habitats)
        {
            if (h == null || !h.IsFormedBiome || h.residents == null) continue;
            foreach (HabitatResident res in h.residents)
            {
                if (res == null) continue;
                CreatureCareView care = subscribedProduction.GetCareState(res.individualId);
                if (care != null && care.Status == CreatureHungerStatus.Hungry)
                {
                    SpeciesMappingEntry entry = null;
                    hm.Catalog?.speciesRegistry?.TryGetActiveBySpeciesId(res.speciesId, out entry);
                    speciesLabel = entry != null && !string.IsNullOrEmpty(entry.displayName) ? entry.displayName : "creature";
                    return h;
                }
            }
        }
        return null;
    }

    private static int CountAssignedUnlockedSlots(HabitatState h)
    {
        if (h == null || !h.IsFormedBiome) return 0;
        int assigned = 0;
        for (int t = 0; t < 2; t++)
        {
            ResourceTier tier = t == 0 ? ResourceTier.Tier1 : ResourceTier.Tier2;
            int unlocked = HabitatEligibilityService.GetSlotCount(h.HexCount, tier);
            for (int idx = 0; idx < unlocked; idx++)
            {
                HabitatResourceSlot slot = h.GetSlot(tier, idx);
                if (slot != null && !string.IsNullOrEmpty(slot.selectedResourceId)) assigned++;
            }
        }
        return assigned;
    }

    private static bool HasAssignableEmptySlot(HabitatState h, ResourceProductionCatalog catalog)
    {
        if (h == null || !h.IsFormedBiome || catalog == null || catalog.resources == null) return false;
        for (int t = 0; t < 2; t++)
        {
            ResourceTier tier = t == 0 ? ResourceTier.Tier1 : ResourceTier.Tier2;
            int unlocked = HabitatEligibilityService.GetSlotCount(h.HexCount, tier);
            for (int idx = 0; idx < unlocked; idx++)
            {
                HabitatResourceSlot slot = h.GetSlot(tier, idx);
                if (slot != null && !string.IsNullOrEmpty(slot.selectedResourceId)) continue;
                foreach (ResourceProductionDefinition def in catalog.resources)
                {
                    if (def == null || def.tier != tier) continue;
                    if (HabitatEligibilityService.EvaluateSelection(h, tier, idx, def.ResourceId, catalog).IsEligible)
                    {
                        return true;
                    }
                }
            }
        }
        return false;
    }

    private static HabitatState FindIdleHabitatNeedingAssignment(bool requireZeroAssigned)
    {
        if (!HabitatRuntimeManager.TryGetActive(out HabitatRuntimeManager hm) || hm.Habitats == null) return null;
        foreach (HabitatState h in hm.Habitats)
        {
            if (h == null || !h.IsFormedBiome || h.residents == null || h.residents.Count == 0) continue;
            if (requireZeroAssigned && CountAssignedUnlockedSlots(h) > 0) continue;
            if (HasAssignableEmptySlot(h, hm.Catalog)) return h;
        }
        return null;
    }

    private static HabitatState FindTargetHabitatForAssign(string habitatId)
    {
        if (!HabitatRuntimeManager.TryGetActive(out HabitatRuntimeManager hm) || hm.Habitats == null) return null;
        if (!string.IsNullOrEmpty(habitatId))
        {
            HabitatState exact = hm.FindHabitat(habitatId);
            if (exact != null && exact.IsFormedBiome) return exact;
        }

        HabitatState idle = FindIdleHabitatNeedingAssignment(requireZeroAssigned: false);
        if (idle != null) return idle;

        foreach (HabitatState h in hm.Habitats)
        {
            if (h != null && h.IsFormedBiome && h.residents != null && h.residents.Count > 0) return h;
        }
        foreach (HabitatState h in hm.Habitats)
        {
            if (h != null && h.IsFormedBiome) return h;
        }
        return null;
    }

    private static ActiveOrder FindClosestActiveOrder(out string label, out int have, out int need, out bool ready)
    {
        label = string.Empty;
        have = 0;
        need = 1;
        ready = false;

        if (!OrderBoardSystem.HasInstance) return null;
        OrderBoardSystem board = OrderBoardSystem.Instance;
        ResourceInventory inv = ResourceInventory.HasInstance ? ResourceInventory.Instance : null;

        ActiveOrder best = null;
        float bestRatio = -1f;

        for (int slot = 0; slot < board.SlotCount; slot++)
        {
            ActiveOrder order = board.GetOrder(slot);
            if (order == null || order.requirements == null || order.requirements.Count == 0) continue;

            if (board.CanFulfill(slot))
            {
                OrderTemplate tpl = board.FindTemplate(order.templateId);
                string customer = tpl != null ? tpl.customerName : "Customer";
                label = "Deliver to " + customer;
                have = 1;
                need = 1;
                ready = true;
                return order;
            }

            int totalNeed = 0;
            int totalHave = 0;
            ResourceStack primaryMissing = order.requirements[0];
            int minRatioHave = 0;
            int minRatioNeed = 1;
            float lowestItemRatio = float.MaxValue;

            foreach (ResourceStack req in order.requirements)
            {
                if (req == null || req.amount <= 0) continue;
                int owned = inv != null ? inv.GetAmount(req.resourceId) : 0;
                totalNeed += req.amount;
                totalHave += Mathf.Min(owned, req.amount);

                float itemRatio = (float)Mathf.Min(owned, req.amount) / req.amount;
                if (itemRatio < lowestItemRatio)
                {
                    lowestItemRatio = itemRatio;
                    primaryMissing = req;
                    minRatioHave = Mathf.Min(owned, req.amount);
                    minRatioNeed = req.amount;
                }
            }

            float ratio = totalNeed > 0 ? (float)totalHave / totalNeed : 0f;
            if (best == null || ratio > bestRatio)
            {
                best = order;
                bestRatio = ratio;
                OrderTemplate tpl = board.FindTemplate(order.templateId);
                string customer = tpl != null ? tpl.customerName : "Order";
                ResourceData res = primaryMissing != null ? ResourceCatalog.Find(primaryMissing.resourceId) : null;
                string resName = res != null ? res.resourceName : "Resources";
                label = $"{customer}: {resName}";
                have = minRatioHave;
                need = minRatioNeed;
            }
        }

        return best;
    }

    private void OnClaimClicked(QuestRowView view)
    {
        QuestItem item = view.boundItem;
        if (item == null || !item.isClaimable || IsQuestClaimed(item.id)) return;

        MarkQuestClaimed(item.id);
        GameAudioManager.Instance?.PlayClick();

        string floatMsg = string.Empty;
        if (item.rewardNatureCard)
        {
            CardData natureCard = FindStarterNatureRewardCard();
            if (natureCard != null && CardDeskController.Instance != null)
            {
                CardDeskController.Instance.AddRewardCard(natureCard);
                floatMsg = "+1 " + CardShop.CardName(natureCard);
            }
            else if (CurrencyWallet.HasInstance)
            {
                CurrencyWallet.Instance.Add(25, CoinReason.Milestone);
                floatMsg = "+25 Coins";
            }
        }
        else if (item.rewardCoins > 0 && CurrencyWallet.HasInstance)
        {
            CurrencyWallet.Instance.Add(item.rewardCoins, CoinReason.Milestone);
            floatMsg = $"+{item.rewardCoins} Coins";
        }

        if (!string.IsNullOrEmpty(floatMsg) && view.floatLayer != null && isActiveAndEnabled)
        {
            StartCoroutine(EconomyHUD.FloatText(view.floatLayer, floatMsg, LumiWorldUITheme.Success, 14f,
                new Vector2(0f, 8f), new Vector2(0f, 36f), 0.9f));
        }

        EconomySaveSystem.Instance?.SaveNow();
        RefreshQuests();
    }

    private static void OnRowClicked(QuestRowView view)
    {
        QuestItem item = view.boundItem;
        if (item == null) return;
        if (item.isClaimable) return;

        GameAudioManager.Instance?.PlayClick();
        switch (item.navTarget)
        {
            case QuestNavTarget.Orders:
                FindAnyObjectByType<OrderBoardUI>()?.Open();
                break;
            case QuestNavTarget.ShopNature:
                FindAnyObjectByType<CardShopUI>()?.OpenNatureTab();
                break;
            case QuestNavTarget.ShopCreatures:
                FindAnyObjectByType<CardShopUI>()?.OpenCreaturesTab();
                break;
            case QuestNavTarget.ShopGranary:
                FindAnyObjectByType<CardShopUI>()?.OpenSpecialCard("Medieval_Village");
                break;
            case QuestNavTarget.ShopRiver:
                FindAnyObjectByType<CardShopUI>()?.OpenSpecialCard("River");
                break;
            case QuestNavTarget.ShopBreedingTower:
                FindAnyObjectByType<CardShopUI>()?.OpenSpecialCard("Breeding_Tower");
                break;
            case QuestNavTarget.Crafting:
                FindAnyObjectByType<CraftingUI>()?.Open();
                break;
            case QuestNavTarget.CreationLab:
                FindAnyObjectByType<CreationLabUI>()?.Open();
                break;
            case QuestNavTarget.WildAlpha:
            {
                var wm = FindAnyObjectByType<WildPackIncidentManager>();
                if (wm != null && wm.ActiveIncidents != null && wm.ActiveIncidents.Count > 0)
                {
                    var inc = wm.ActiveIncidents[0];
                    Vector3 pos = inc.AlphaObject != null
                        ? inc.AlphaObject.transform.position
                        : (inc.HostCluster != null ? inc.HostCluster.CenterPosition : Vector3.zero);
                    wm.FocusCameraOnAlpha(pos);
                }
                break;
            }
            case QuestNavTarget.Achievements:
                FindAnyObjectByType<AchievementUI>()?.OpenWindow();
                break;
            case QuestNavTarget.HabitatPanel:
            {
                HabitatState target = FindTargetHabitatForAssign(item.targetHabitatId);
                if (target != null && HabitatCreaturePanelUI.Instance != null)
                {
                    HabitatCreaturePanelUI.Instance.OpenForHabitat(target);
                }
                break;
            }
        }
    }

    private static CardData FindStarterNatureRewardCard()
    {
        var formedBiomes = new HashSet<BiomeAffinity>();
        if (HabitatRuntimeManager.TryGetActive(out HabitatRuntimeManager hm) && hm.Habitats != null)
        {
            foreach (HabitatState h in hm.Habitats)
            {
                if (h != null && h.IsFormedBiome && h.affinity != BiomeAffinity.None)
                {
                    formedBiomes.Add(h.affinity);
                }
            }
        }

        // Prioritize the starter biome card the player has not yet formed into a 3-hex cluster
        // (Bloomfield / Windheath first so early game encourages all 3 starter biomes instead of only Leafwood)
        var candidates = new List<CardData>();
        foreach (CardData c in CardShop.Cards)
        {
            if (c != null && c.cardType == CardType.Terrain && !c.IsSettlementCard() &&
                string.Equals(string.IsNullOrEmpty(c.islandId) ? "starter" : c.islandId, "starter", StringComparison.OrdinalIgnoreCase))
            {
                candidates.Add(c);
            }
        }
        if (candidates.Count == 0) return null;

        string[] priorityOrder = { "bloomfield", "windheath", "leafwood" };
        foreach (string biomeKey in priorityOrder)
        {
            foreach (CardData c in candidates)
            {
                string id = c.cardID ?? c.cardName ?? string.Empty;
                if (id.IndexOf(biomeKey, StringComparison.OrdinalIgnoreCase) < 0) continue;

                BiomeAffinity aff = biomeKey == "bloomfield"
                    ? BiomeAffinity.Bloomfield
                    : biomeKey == "windheath" ? BiomeAffinity.Windheath : BiomeAffinity.Leafwood;
                if (!formedBiomes.Contains(aff))
                {
                    return c;
                }
            }
        }

        return candidates[UnityEngine.Random.Range(0, candidates.Count)];
    }

    private static bool IsQuestClaimed(string questId)
    {
        if (string.IsNullOrEmpty(questId) || !EconomySaveSystem.HasInstance) return false;
        EconomySaveData progress = EconomySaveSystem.Instance.Progress;
        return progress != null && progress.claimedMilestoneIds != null && progress.claimedMilestoneIds.Contains(questId);
    }

    private static void MarkQuestClaimed(string questId)
    {
        if (string.IsNullOrEmpty(questId)) return;
        EconomySaveData progress = EconomySaveSystem.Instance?.Progress;
        if (progress == null) return;
        if (progress.claimedMilestoneIds == null) progress.claimedMilestoneIds = new List<string>();
        if (!progress.claimedMilestoneIds.Contains(questId))
        {
            progress.claimedMilestoneIds.Add(questId);
            EconomySaveSystem.Instance.MarkDirty();
        }
    }

    private static bool HasProgressFlag(string flagId)
    {
        EconomySaveData progress = EconomySaveSystem.HasInstance ? EconomySaveSystem.Instance.Progress : null;
        AchievementProgressRecord record = progress?.achievementProgress?.Find(r => r != null && r.id == flagId);
        return record != null && record.count > 0;
    }

    private static void SetProgressFlag(string flagId)
    {
        EconomySaveData progress = EconomySaveSystem.Instance?.Progress;
        if (progress == null) return;
        if (progress.achievementProgress == null) progress.achievementProgress = new List<AchievementProgressRecord>();
        AchievementProgressRecord record = progress.achievementProgress.Find(r => r != null && r.id == flagId);
        if (record == null)
        {
            progress.achievementProgress.Add(new AchievementProgressRecord { id = flagId, count = 1 });
            EconomySaveSystem.Instance.MarkDirty();
        }
        else if (record.count <= 0)
        {
            record.count = 1;
            EconomySaveSystem.Instance.MarkDirty();
        }
    }

    private static int GetDeliveredOrderCount()
    {
        EconomySaveData progress = EconomySaveSystem.HasInstance ? EconomySaveSystem.Instance.Progress : null;
        AchievementProgressRecord record = progress?.achievementProgress?.Find(r => r != null && r.id == DeliveredOrdersProgressId);
        return record != null ? record.count : 0;
    }

    private static void IncrementDeliveredOrderCount()
    {
        EconomySaveData progress = EconomySaveSystem.Instance?.Progress;
        if (progress == null) return;
        if (progress.achievementProgress == null) progress.achievementProgress = new List<AchievementProgressRecord>();
        AchievementProgressRecord record = progress.achievementProgress.Find(r => r != null && r.id == DeliveredOrdersProgressId);
        if (record == null)
        {
            record = new AchievementProgressRecord { id = DeliveredOrdersProgressId, count = 0 };
            progress.achievementProgress.Add(record);
        }
        record.count++;
        EconomySaveSystem.Instance.MarkDirty();
    }
}
