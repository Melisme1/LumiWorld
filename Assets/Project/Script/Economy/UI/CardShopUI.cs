using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using LumiWorld.Acs;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// P-09 Card Shop — LumiWorld UI Production Pack:
/// - Tabs: Nature (G-11), Creatures (G-12), and Special (G-14, shown when special cards exist in catalog).
/// - Nature cards display their shared Island Origin glyph (I-01 Starter plain / I-02 Rainy marsh);
///   clicking the island glyph reveals the island name popover without purchasing the card.
/// - Single selection uses crisp #403F3C border (no checkmark).
/// - Right inspector shows card preview, owned count, Buy price, Placement fee (without "when placing later"),
///   quantity stepper, total cost, and "[G-25] Buy card".
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class CardShopUI : MonoBehaviour
{
    private enum ShopTab
    {
        Nature,
        Creatures,
        Buildings,
        Special
    }

    private enum ShopSortMode
    {
        Default = 0,
        PriceAsc = 1,
        PriceDesc = 2,
        UnownedFirst = 3,
        RarityDesc = 4
    }

    private enum PaymentCurrency
    {
        Coins = 0,
        Gems = 1
    }

    private static readonly Color GemAccentColor = new Color(0.49f, 0.23f, 0.93f, 1f);
    private static readonly Color GemAccentBorder = new Color(0.36f, 0.14f, 0.72f, 1f);

    private const float PanelWidth = 880f;
    private const float PanelHeight = 560f;
    private const float GridAreaWidth = 556f;
    private const float GridTopNoFilter = 102f;
    private const float GridHeightNoFilter = 434f;
    private const float FilterBarTop = 98f;
    private const float GridBottomY = 536f;
    private const float TileWidth = 168f;
    private const float TileHeight = 132f;
    private const float TileGap = 12f;
    private const int Columns = 3;

    private enum RegionFilterKind
    {
        All = 0,
        Biome = 1,
        Building = 2,
        Island = 3,
        SpecialGroup = 4,
        CreatureIsland = 5   // mọi thú sống được ở ít nhất một biome của đảo
    }

    private readonly struct RegionFilterOption : IEquatable<RegionFilterOption>
    {
        public readonly RegionFilterKind kind;
        public readonly BiomeAffinity biome;
        public readonly string key;
        public readonly string label;

        public RegionFilterOption(RegionFilterKind kind, BiomeAffinity biome, string label, string key = "")
        {
            this.kind = kind;
            this.biome = biome;
            this.label = label;
            this.key = key ?? string.Empty;
        }

        public bool Equals(RegionFilterOption other) =>
            kind == other.kind && biome == other.biome && string.Equals(key, other.key, StringComparison.OrdinalIgnoreCase);
        public override bool Equals(object obj) => obj is RegionFilterOption other && Equals(other);
        public override int GetHashCode() => (((int)kind * 397) ^ (int)biome) ^ StringComparer.OrdinalIgnoreCase.GetHashCode(key ?? string.Empty);
    }

    private sealed class ShopCardRegionInfo
    {
        public string islandName;
        public BiomeAffinity primaryBiome;
        public BiomeAffinity secondaryBiome;
        public BiomeAffinity tertiaryBiome;
        public bool isBuilding;
        public string badgeLabel;
        public Color badgeColor;

        public bool HasBiome(BiomeAffinity affinity)
        {
            return affinity != BiomeAffinity.None &&
                   (primaryBiome == affinity || secondaryBiome == affinity || tertiaryBiome == affinity);
        }

        public int BiomeMatchPriority(BiomeAffinity affinity)
        {
            if (affinity == BiomeAffinity.None) return 0;
            if (primaryBiome == affinity) return 0;
            if (secondaryBiome == affinity) return 1;
            if (tertiaryBiome == affinity) return 2;
            return 3;
        }
    }

    [Header("Legacy / Scene References")]
    [SerializeField] private Vector2 buttonCorner = new Vector2(-20f, -128f);
    [SerializeField] private Vector2 buttonSize = new Vector2(170f, 44f);

    private class TileView
    {
        public CardData card;
        public RectTransform rect;
        public RoundedCapsuleGraphic selectionBorder;
        public Image rarityFrameOverlay;
        public Image raiseArrow;
        public Image lowerArrow;
        public TextMeshProUGUI nameText;
        public Image coinPriceIcon;
        public TextMeshProUGUI coinPriceText;
        public Image gemPriceIcon;
        public TextMeshProUGUI gemPriceText;
        public RectTransform floatLayer;
        public Coroutine punch;
    }

    private class FilterChipView
    {
        public RegionFilterOption option;
        public Button button;
        public RoundedCapsuleGraphic bg;
        public TextMeshProUGUI label;
    }

    /// <summary>Tab Creatures: một thanh dropdown cho mỗi đảo, bên trong là các biome của đảo đó.</summary>
    private class IslandDropdownView
    {
        public HabitatIsland island;
        public string islandLabel;
        public readonly List<BiomeAffinity> biomes = new List<BiomeAffinity>();
        public RectTransform rect;
        public Button button;
        public RoundedCapsuleGraphic bg;
        public TextMeshProUGUI label;
        public Image chevron;
    }

    private class TabView
    {
        public ShopTab tab;
        public Button button;
        public Image bg;
        public Image icon;
        public TextMeshProUGUI label;
        public Shadow shadow;
    }

    private CurrencyWallet wallet;
    private RectTransform openButton;
    private GameObject window;
    private RectTransform stageRect;
    private RectTransform panel;

    private readonly List<TabView> tabViews = new List<TabView>();
    private readonly List<FilterChipView> filterChips = new List<FilterChipView>();
    private readonly List<IslandDropdownView> islandDropdowns = new List<IslandDropdownView>();
    private IslandDropdownView openDropdown;
    private GameObject dropdownLayer;
    private readonly List<TileView> allTiles = new List<TileView>();
    private readonly List<TileView> visibleTiles = new List<TileView>();
    private readonly Dictionary<CardData, ShopCardRegionInfo> regionInfoCache = new Dictionary<CardData, ShopCardRegionInfo>();

    private RectTransform filterBarRect;
    private float activeFilterBarHeight;
    private RectTransform gridWellRect;
    private RectTransform gridContent;
    private TextMeshProUGUI emptyGridLabel;

    // Right detail inspector
    private RectTransform detailArtBoxRect;
    private Image detailArt;
    private Image detailRarityFrame;
    private Image detailRaiseArrow;
    private Image detailLowerArrow;
    private Image detailFallbackBg;
    private TextMeshProUGUI detailFallbackInitials;
    private TextMeshProUGUI detailTitle;
    private TextMeshProUGUI detailOwned;
    private Button detailIslandPillBtn;
    private RoundedCapsuleGraphic detailIslandPillBg;
    private TextMeshProUGUI detailIslandLabel;
    private Button detailSecondaryPillBtn;
    private RoundedCapsuleGraphic detailSecondaryPillBg;
    private TextMeshProUGUI detailSecondaryLabel;
    private TextMeshProUGUI detailBuyPriceValue;
    private Image detailBuyPriceIcon;
    private TextMeshProUGUI detailFeeValue;
    private TMP_InputField qtyInput;
    private Button minusBtn;
    private Button plusBtn;
    private Button coinCurrencyBtn;
    private RoundedCapsuleGraphic coinCurrencyBg;
    private TextMeshProUGUI coinCurrencyLabel;
    private Button gemCurrencyBtn;
    private RoundedCapsuleGraphic gemCurrencyBg;
    private TextMeshProUGUI gemCurrencyLabel;
    private Image totalCurrencyIcon;
    private TextMeshProUGUI totalPriceText;
    private Button buyButton;
    private Image buyBtnBg;
    private Image buyBtnIcon;
    private TextMeshProUGUI buyBtnLabel;

    // Island origin popover when clicking region badge
    private GameObject islandPopover;
    private RectTransform islandPopoverCard;
    private Image islandPopoverGlyph;
    private TextMeshProUGUI islandPopoverTitle;
    private TextMeshProUGUI islandPopoverSub;

    private ShopTab activeTab = ShopTab.Nature;
    private RegionFilterOption activeFilter = new RegionFilterOption(RegionFilterKind.All, BiomeAffinity.None, "All");
    private ShopSortMode activeSortMode = ShopSortMode.Default;
    private Button sortButton;
    private RoundedCapsuleGraphic sortButtonBg;
    private TextMeshProUGUI sortButtonLabel;
    private PaymentCurrency selectedCurrency = PaymentCurrency.Coins;
    private bool pendingGemPurchase;
    private CardData selectedCard;
    private int selectedQuantity = 1;
    private float panelScale = 1f;
    private int lastScreenW;
    private int lastScreenH;
    private float lastLossyScale;
    private Coroutine popRoutine;

    public bool IsOpen => window != null && window.activeSelf;

    private void Start()
    {
        wallet = CurrencyWallet.Instance;
        BuildOpenButton();
        BuildWindow();

        if (wallet != null)
        {
            wallet.OnBalanceChanged += HandleBalanceChanged;
        }
        GemWallet.Changed += HandleGemsChanged;
    }

    private void LateUpdate()
    {
        if (!IsOpen) return;
        SyncStageScale();
    }

    private void OnDisable()
    {
        pendingGemPurchase = false;
        if (panel != null) panel.localScale = Vector3.one;
        foreach (TileView tile in allTiles)
        {
            tile.punch = null;
            if (tile.rect != null) tile.rect.localScale = Vector3.one;
            EconomyHUD.ClearChildren(tile.floatLayer);
        }
    }

    private void OnDestroy()
    {
        if (wallet != null)
        {
            wallet.OnBalanceChanged -= HandleBalanceChanged;
        }
        GemWallet.Changed -= HandleGemsChanged;
    }

    public void Open()
    {
        if (window == null || IsOpen) return;
        pendingGemPurchase = false;
        transform.SetAsLastSibling();
        window.SetActive(true);
        EconomyHUD.BringWindowToFront(window);
        SyncStageScale(force: true);
        HideIslandPopover();
        regionInfoCache.Clear();
        GemWallet.Refresh();
        SelectTab(activeTab);

        if (popRoutine != null) StopCoroutine(popRoutine);
        popRoutine = StartCoroutine(PopIn());
    }

    public void OpenNatureTab() => OpenTab(ShopTab.Nature);
    public void OpenCreaturesTab() => OpenTab(ShopTab.Creatures);
    public void OpenSpecialCard(string cardKey = null) => OpenTab(ShopTab.Special, cardKey);

    private void OpenTab(ShopTab tab, string selectCardKey = null)
    {
        activeTab = tab;
        if (IsOpen) SelectTab(tab);
        else Open();

        if (!string.IsNullOrEmpty(selectCardKey))
        {
            foreach (TileView tile in visibleTiles)
            {
                if (tile?.card == null) continue;
                string id = tile.card.cardID ?? string.Empty;
                string nm = tile.card.cardName ?? string.Empty;
                if (id.IndexOf(selectCardKey, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    nm.IndexOf(selectCardKey, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    SelectCard(tile.card);
                    break;
                }
            }
        }
    }

    public void Close()
    {
        if (!IsOpen) return;
        HideIslandPopover();
        CloseIslandDropdown();
        window.SetActive(false);
        EconomyHUD.MarkWindowClosed();
    }

    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    private IEnumerator PopIn()
    {
        const float duration = 0.14f;
        float time = 0f;
        while (time < duration)
        {
            time += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(time / duration);
            float scale = Mathf.Lerp(0.93f, 1f, 1f - (1f - t) * (1f - t));
            if (panel != null) panel.localScale = new Vector3(scale, scale, 1f);
            yield return null;
        }
        if (panel != null) panel.localScale = Vector3.one;
        popRoutine = null;
    }

    private void SyncStageScale(bool force = false)
    {
        if (stageRect == null) return;
        float parentScale = transform.lossyScale.x;
        if (!force && lastScreenW == Screen.width && lastScreenH == Screen.height && Mathf.Approximately(lastLossyScale, parentScale))
            return;

        lastScreenW = Screen.width;
        lastScreenH = Screen.height;
        lastLossyScale = parentScale;

        panelScale = LumiWorldUITheme.ComputeFitScale(this, out Vector2 stageSize);
        stageRect.anchorMin = stageRect.anchorMax = stageRect.pivot = Vector2.zero;
        stageRect.anchoredPosition = Vector2.zero;
        stageRect.sizeDelta = stageSize;
        stageRect.localScale = Vector3.one * panelScale;
    }

    private void HandleBalanceChanged(int balance, int delta, CoinReason reason)
    {
        if (!IsOpen || !isActiveAndEnabled) return;
        Refresh();
    }

    private void HandleGemsChanged(long balance, long gained)
    {
        if (!IsOpen || !isActiveAndEnabled) return;
        Refresh();
    }

    private void SelectCurrency(PaymentCurrency currency)
    {
        if (selectedCard != null && CardShop.IsGemCard(selectedCard) && currency == PaymentCurrency.Coins)
            return;
        if (selectedCurrency == currency) return;
        selectedCurrency = currency;
        Refresh();
    }

    private void SelectTab(ShopTab nextTab)
    {
        activeTab = nextTab;
        HideIslandPopover();

        foreach (var tv in tabViews)
        {
            bool active = tv.tab == activeTab;
            LumiWorldUITheme.SetSubTabActive(tv.bg, tv.icon, tv.label, tv.shadow, active);
        }

        RebuildFilterChipsForActiveTab();
        ApplyRegionFilter(new RegionFilterOption(RegionFilterKind.All, BiomeAffinity.None, "All"));
    }

    private void ApplyRegionFilter(RegionFilterOption nextFilter)
    {
        activeFilter = nextFilter;
        HideIslandPopover();
        CloseIslandDropdown();

        foreach (FilterChipView chip in filterChips)
        {
            bool selected = chip.option.Equals(activeFilter);
            chip.bg.ConfigurePill(
                selected ? LumiWorldUITheme.Primary : LumiWorldUITheme.Slot,
                selected ? LumiWorldUITheme.Primary : LumiWorldUITheme.Edge,
                radius: 12f,
                fullCapsule: true,
                borderWidth: 1.2f,
                shadowAlpha: 0f,
                shadowDepth: 0f,
                shadowBlur: 0f);
            chip.label.color = selected ? Color.white : LumiWorldUITheme.Text;
            chip.label.fontStyle = selected ? FontStyles.Bold : FontStyles.Normal;
        }

        bool showFilter = filterBarRect != null && filterBarRect.gameObject.activeSelf && activeFilterBarHeight > 0f;
        if (gridWellRect != null)
        {
            float top = showFilter ? (FilterBarTop + activeFilterBarHeight + 6f) : GridTopNoFilter;
            float height = showFilter ? Mathf.Max(220f, GridBottomY - top) : GridHeightNoFilter;
            LumiWorldUITheme.PlaceTopLeft(gridWellRect, 24f, top, GridAreaWidth, height);
        }

        var matched = new List<TileView>();
        foreach (TileView tile in allTiles)
        {
            bool match = ClassifyShopCard(tile.card) == activeTab && CardShop.IsAvailable(tile.card) && MatchesRegionFilter(tile.card, activeFilter);
            tile.rect.gameObject.SetActive(match);
            if (match) matched.Add(tile);
        }

        if (activeSortMode != ShopSortMode.Default)
        {
            Dictionary<string, int> handCounts = activeSortMode == ShopSortMode.UnownedFirst ? CardShop.CountHand() : null;
            matched.Sort((a, b) => CompareTilesBySortMode(a.card, b.card, activeSortMode, handCounts));
        }
        else if (activeFilter.kind == RegionFilterKind.Biome && activeFilter.biome != BiomeAffinity.None)
        {
            matched.Sort((a, b) =>
            {
                int pa = GetRegionInfo(a.card).BiomeMatchPriority(activeFilter.biome);
                int pb = GetRegionInfo(b.card).BiomeMatchPriority(activeFilter.biome);
                int cmp = pa.CompareTo(pb);
                return cmp != 0 ? cmp : string.Compare(CardShop.CardName(a.card), CardShop.CardName(b.card), StringComparison.OrdinalIgnoreCase);
            });
        }

        float contentW = gridContent != null && gridContent.rect.width > 100f ? gridContent.rect.width : (GridAreaWidth - 8f);
        float totalTilesW = Columns * TileWidth + (Columns - 1) * TileGap;
        float startX = Mathf.Max(6f, (contentW - totalTilesW) * 0.5f);
        float startY = 10f;

        visibleTiles.Clear();
        for (int idx = 0; idx < matched.Count; idx++)
        {
            TileView tile = matched[idx];
            int col = idx % Columns;
            int row = idx / Columns;
            tile.rect.anchoredPosition = new Vector2(
                startX + col * (TileWidth + TileGap) + TileWidth * 0.5f,
                -(startY + row * (TileHeight + TileGap) + TileHeight * 0.5f));
            visibleTiles.Add(tile);
        }

        int totalRows = Mathf.Max(1, (visibleTiles.Count + Columns - 1) / Columns);
        float contentH = visibleTiles.Count > 0 ? startY * 2f + totalRows * TileHeight + (totalRows - 1) * TileGap : 200f;
        gridContent.sizeDelta = new Vector2(0f, contentH);
        gridContent.anchoredPosition = Vector2.zero;

        if (emptyGridLabel != null)
        {
            emptyGridLabel.gameObject.SetActive(visibleTiles.Count == 0);
        }

        if (selectedCard == null || !visibleTiles.Exists(t => t.card == selectedCard))
        {
            selectedCard = visibleTiles.Count > 0 ? visibleTiles[0].card : null;
            selectedQuantity = 1;
            if (qtyInput != null) qtyInput.SetTextWithoutNotify("1");
        }

        Refresh();
    }

    private void SelectCard(CardData card)
    {
        if (card == null) return;
        HideIslandPopover();
        selectedCard = card;
        selectedQuantity = 1;
        if (qtyInput != null) qtyInput.SetTextWithoutNotify("1");
        Refresh();
    }

    private void Refresh()
    {
        if (!IsOpen) return;

        Dictionary<string, int> hand = CardShop.CountHand();
        int coinBalance = wallet != null ? wallet.Balance : 0;
        long gemBalance = GemWallet.Balance;

        foreach (TileView tile in visibleTiles)
        {
            bool isSelected = tile.card == selectedCard;
            if (tile.selectionBorder != null) tile.selectionBorder.enabled = isSelected;

            bool isGemCard = CardShop.IsGemCard(tile.card);
            if (tile.coinPriceIcon != null) tile.coinPriceIcon.gameObject.SetActive(!isGemCard);
            if (tile.coinPriceText != null) tile.coinPriceText.gameObject.SetActive(!isGemCard);

            if (!isGemCard)
            {
                int coinPrice = CardShop.GetPrice(tile.card);
                int minCoinReq = CardShop.GetRequiredCoins(tile.card, 1);
                if (tile.coinPriceIcon != null) tile.coinPriceIcon.sprite = EconomyHUD.CoinSprite;
                if (tile.coinPriceText != null)
                {
                    tile.coinPriceText.text = FormatNumber(coinPrice);
                    tile.coinPriceText.color = coinBalance >= minCoinReq ? LumiWorldUITheme.Text : LumiWorldUITheme.Error;
                }
            }

            int gemPrice = CardShop.GetGemPrice(tile.card);
            int minGemReq = CardShop.GetRequiredGems(tile.card, 1);
            if (tile.gemPriceIcon != null) tile.gemPriceIcon.sprite = GemTopupUI.GemSprite;
            if (tile.gemPriceText != null)
            {
                tile.gemPriceText.text = FormatNumber(gemPrice);
                bool gemOffline = gemBalance < 0;
                tile.gemPriceText.color = (gemOffline || gemBalance >= minGemReq) ? GemAccentBorder : LumiWorldUITheme.Error;
            }
        }

        UpdateCurrencyToggleStyles();
        RefreshInspector(hand);
    }

    private void UpdateCurrencyToggleStyles()
    {
        bool gemOnlyCard = selectedCard != null && CardShop.IsGemCard(selectedCard);
        bool useGems = gemOnlyCard || selectedCurrency == PaymentCurrency.Gems;
        if (coinCurrencyBtn != null) coinCurrencyBtn.interactable = !gemOnlyCard;
        if (coinCurrencyBg != null && coinCurrencyLabel != null)
        {
            coinCurrencyBg.ConfigurePill(
                !useGems ? LumiWorldUITheme.Primary : LumiWorldUITheme.Slot,
                !useGems ? LumiWorldUITheme.Primary : LumiWorldUITheme.Edge,
                radius: 14f, fullCapsule: true, borderWidth: !useGems ? 1.5f : 1.3f, shadowAlpha: 0f, shadowDepth: 0f, shadowBlur: 0f);
            coinCurrencyLabel.color = !useGems ? Color.white : (gemOnlyCard ? LumiWorldUITheme.Muted : LumiWorldUITheme.Text);
            coinCurrencyLabel.fontStyle = !useGems ? FontStyles.Bold : FontStyles.Normal;
        }
        if (gemCurrencyBg != null && gemCurrencyLabel != null)
        {
            gemCurrencyBg.ConfigurePill(
                useGems ? GemAccentColor : LumiWorldUITheme.Slot,
                useGems ? GemAccentBorder : LumiWorldUITheme.Edge,
                radius: 14f, fullCapsule: true, borderWidth: useGems ? 1.5f : 1.3f, shadowAlpha: 0f, shadowDepth: 0f, shadowBlur: 0f);
            gemCurrencyLabel.color = useGems ? Color.white : LumiWorldUITheme.Text;
            gemCurrencyLabel.fontStyle = useGems ? FontStyles.Bold : FontStyles.Normal;
        }
    }

    private void RefreshInspector(Dictionary<string, int> hand)
    {
        if (selectedCard == null)
        {
            detailTitle.text = "No card selected";
            detailOwned.text = "";
            detailBuyPriceValue.text = "-";
            detailFeeValue.text = "-";
            totalPriceText.text = "-";
            if (detailRarityFrame != null) detailRarityFrame.enabled = false;
            if (detailRaiseArrow != null) detailRaiseArrow.enabled = false;
            if (detailLowerArrow != null) detailLowerArrow.enabled = false;
            if (detailIslandPillBtn != null) detailIslandPillBtn.gameObject.SetActive(false);
            if (detailSecondaryPillBtn != null) detailSecondaryPillBtn.gameObject.SetActive(false);
            buyButton.interactable = false;
            buyBtnBg.color = new Color(0.62f, 0.59f, 0.55f, 1f);
            buyBtnLabel.text = "Buy card";
            return;
        }

        if (selectedCard.cardImage != null)
        {
            detailArt.sprite = selectedCard.cardImage;
            detailArt.enabled = true;
            detailFallbackBg.enabled = false;
            detailFallbackInitials.gameObject.SetActive(false);
            CardRarityFrameUtility.ApplyCardOverlays(
                detailArtBoxRect != null ? detailArtBoxRect : detailArt.rectTransform,
                detailArt.rectTransform,
                selectedCard,
                ref detailRarityFrame,
                ref detailRaiseArrow,
                ref detailLowerArrow);
        }
        else
        {
            detailArt.enabled = false;
            if (detailRarityFrame != null) detailRarityFrame.enabled = false;
            if (detailRaiseArrow != null) detailRaiseArrow.enabled = false;
            if (detailLowerArrow != null) detailLowerArrow.enabled = false;
            detailFallbackBg.enabled = true;
            detailFallbackBg.color = TypeColor(selectedCard.cardType);
            detailFallbackInitials.gameObject.SetActive(true);
            detailFallbackInitials.text = Initials(CardShop.CardName(selectedCard));
        }

        detailTitle.text = CardShop.CardName(selectedCard);
        hand.TryGetValue(CardShop.CardKey(selectedCard), out int owned);
        detailOwned.text = "Owned " + FormatNumber(owned);

        ShopCardRegionInfo regionInfo = GetRegionInfo(selectedCard);
        if (detailIslandPillBtn != null)
        {
            bool showPill = !string.IsNullOrEmpty(regionInfo.badgeLabel);
            detailIslandPillBtn.gameObject.SetActive(showPill);
            if (showPill)
            {
                string primaryText = regionInfo.primaryBiome != BiomeAffinity.None
                    ? FormatBiomeName(regionInfo.primaryBiome)
                    : regionInfo.badgeLabel;
                ApplyInspectorPillStyle(detailIslandPillBg, detailIslandLabel, primaryText, regionInfo.badgeColor, 114f, 58f, 24f);
            }
        }
        if (detailSecondaryPillBtn != null)
        {
            bool showSecondary = regionInfo.secondaryBiome != BiomeAffinity.None;
            detailSecondaryPillBtn.gameObject.SetActive(showSecondary);
            if (showSecondary)
            {
                Color secColor = GetBiomeBadgeColor(regionInfo.secondaryBiome);
                ApplyInspectorPillStyle(detailSecondaryPillBg, detailSecondaryLabel, FormatSecondaryBadgeText(regionInfo), secColor, 114f, 86f, 22f);
            }
        }

        bool gemOnlyCard = CardShop.IsGemCard(selectedCard);
        bool useGems = gemOnlyCard || selectedCurrency == PaymentCurrency.Gems;
        int fee = Mathf.Max(0, selectedCard.placementFee);
        bool cappedOnePerIsland = selectedCard.onePerIsland && CardShop.GetRemainingPerIslandShopAllowance(selectedCard) < selectedQuantity;

        if (detailFeeValue != null && detailFeeValue.transform.parent != null)
            detailFeeValue.transform.parent.gameObject.SetActive(!gemOnlyCard);
        detailFeeValue.text = FormatNumber(fee) + " coins";

        if (useGems)
        {
            int unitGems = CardShop.GetGemPrice(selectedCard);
            int totalGems = CardShop.GetRequiredGems(selectedCard, selectedQuantity);
            bool gemsOffline = GemWallet.Balance < 0;
            bool affordable = GemWallet.CanAfford(totalGems);
            bool canBuy = !pendingGemPurchase && CardShop.CanBuyWithGems(selectedCard, selectedQuantity);

            if (detailBuyPriceIcon != null) detailBuyPriceIcon.sprite = GemTopupUI.GemSprite;
            if (totalCurrencyIcon != null) totalCurrencyIcon.sprite = GemTopupUI.GemSprite;

            detailBuyPriceValue.text = FormatNumber(unitGems) + " gems";
            totalPriceText.text = FormatNumber(totalGems) + " gems";
            totalPriceText.color = (gemsOffline || affordable) ? LumiWorldUITheme.Text : LumiWorldUITheme.Error;

            bool undiscoveredCreature = selectedCard.cardType == CardType.Creature && !CardShop.HasEverOwnedCreature(selectedCard);
            buyButton.interactable = canBuy;
            buyBtnBg.color = canBuy ? GemAccentColor : LumiWorldUITheme.Disabled;
            buyBtnIcon.color = canBuy ? Color.white : LumiWorldUITheme.Text;
            buyBtnLabel.color = canBuy ? Color.white : LumiWorldUITheme.Text;
            buyBtnLabel.text = pendingGemPurchase
                ? "Buying..."
                : (undiscoveredCreature
                    ? "Discover first"
                    : (cappedOnePerIsland
                        ? "1 per island"
                        : (affordable
                            ? "Buy with Gems"
                            : (gemsOffline ? "Gems offline" : "Need " + FormatNumber(totalGems)))));
        }
        else
        {
            int unitPrice = CardShop.GetPrice(selectedCard);
            int totalCost = CardShop.GetRequiredCoins(selectedCard, selectedQuantity);
            int required = totalCost;
            bool affordable = wallet != null && wallet.CanAfford(required);
            bool canBuy = CardShop.CanBuy(selectedCard, selectedQuantity);

            if (detailBuyPriceIcon != null) detailBuyPriceIcon.sprite = EconomyHUD.CoinSprite;
            if (totalCurrencyIcon != null) totalCurrencyIcon.sprite = EconomyHUD.CoinSprite;

            detailBuyPriceValue.text = FormatNumber(unitPrice) + " coins";
            totalPriceText.text = FormatNumber(totalCost) + " coins";
            totalPriceText.color = affordable ? LumiWorldUITheme.Text : LumiWorldUITheme.Error;

            bool undiscoveredCreature = selectedCard.cardType == CardType.Creature && !CardShop.HasEverOwnedCreature(selectedCard);
            buyButton.interactable = canBuy;
            buyBtnBg.color = canBuy ? LumiWorldUITheme.Primary : LumiWorldUITheme.Disabled;
            buyBtnIcon.color = canBuy ? Color.white : LumiWorldUITheme.Text;
            buyBtnLabel.color = canBuy ? Color.white : LumiWorldUITheme.Text;
            buyBtnLabel.text = undiscoveredCreature
                ? "Discover first"
                : (cappedOnePerIsland ? "1 per island" : (affordable ? "Buy card" : "Need " + FormatNumber(required)));
        }
    }

    private void ShowIslandPopover(CardData card, RectTransform anchor)
    {
        if (islandPopover == null || card == null || anchor == null) return;
        ShopCardRegionInfo info = GetRegionInfo(card);
        islandPopoverGlyph.sprite = LumiWorldUITheme.IslandGlyph(info.islandName);
        islandPopoverTitle.text = info.primaryBiome != BiomeAffinity.None
            ? $"{FormatBiomeName(info.primaryBiome)} ({info.islandName})"
            : info.islandName;
        if (ClassifyShopCard(card) == ShopTab.Creatures && info.secondaryBiome != BiomeAffinity.None)
        {
            islandPopoverSub.text = "Also fits: " + FormatSecondaryBadgeText(info);
        }
        else
        {
            islandPopoverSub.text = info.isBuilding ? "Island settlement" : "Island origin";
        }

        islandPopover.SetActive(true);
        islandPopover.transform.SetAsLastSibling();

        Vector3 worldPos = anchor.TransformPoint(new Vector3(anchor.rect.width * 0.5f, anchor.rect.height + 6f, 0f));
        Vector2 localPoint = panel.InverseTransformPoint(worldPos);
        float halfW = panel.rect.width * 0.5f;
        float halfH = panel.rect.height * 0.5f;
        localPoint.x = Mathf.Clamp(localPoint.x, -halfW + 96f, halfW - 96f);
        localPoint.y = Mathf.Clamp(localPoint.y, -halfH + 40f, halfH - 54f);
        islandPopoverCard.anchoredPosition = localPoint;
    }

    private void HideIslandPopover()
    {
        if (islandPopover != null && islandPopover.activeSelf)
        {
            islandPopover.SetActive(false);
        }
    }

    private void OnBuyClicked()
    {
        if (selectedCard == null || pendingGemPurchase) return;
        CardData cardToBuy = selectedCard;
        int qty = Mathf.Clamp(selectedQuantity, 1, 99);
        bool isGemOnly = CardShop.IsGemCard(cardToBuy);
        string cardName = CardShop.CardName(cardToBuy);

        if (isGemOnly || selectedCurrency == PaymentCurrency.Gems)
        {
            int unitGems = CardShop.GetGemPrice(cardToBuy);
            int totalGems = unitGems * qty;
            string gemQuestion = qty == 1
                ? $"Buy 1× {cardName} for {totalGems} Gems?"
                : $"Buy {qty}× {cardName} for {totalGems} Gems ({unitGems} each)?";

            GameDialogUI.ShowConfirm(gemQuestion, () =>
            {
                pendingGemPurchase = true;
                Refresh();
                CardShop.TryBuyWithGems(cardToBuy, qty, (ok, message) =>
                {
                    pendingGemPurchase = false;
                    if (!ok)
                    {
                        GameDialogUI.ShowNotice(string.IsNullOrEmpty(message) ? "Not enough Gems to buy this card!" : message);
                        Refresh();
                        return;
                    }
                    PlayPurchaseFeedback(cardToBuy, qty);
                    Refresh();
                });
            }, title: "BUY WITH GEMS");
            return;
        }

        int unitPrice = CardShop.GetPrice(cardToBuy);
        int totalPrice = unitPrice * qty;
        string question = qty == 1
            ? $"Buy 1× {cardName} for {totalPrice} Coins?"
            : $"Buy {qty}× {cardName} for {totalPrice} Coins ({unitPrice} each)?";

        GameDialogUI.ShowConfirm(question, () =>
        {
            if (!CardShop.TryBuy(cardToBuy, qty))
            {
                GameDialogUI.ShowNotice("Not enough Coins to buy this card!");
                return;
            }

            PlayPurchaseFeedback(cardToBuy, qty);
            Refresh();
        }, title: "BUY CARD");
    }

    private void PlayPurchaseFeedback(CardData cardToBuy, int qty)
    {
        TileView tile = visibleTiles.Find(t => t.card == cardToBuy);
        if (tile == null) return;

        Punch(ref tile.punch, tile.rect, 1.05f);
        string floatTxt = qty == 1 ? "+1 card" : $"+{qty} cards";
        StartCoroutine(EconomyHUD.FloatText(tile.floatLayer, floatTxt, LumiWorldUITheme.Success, 20f,
            new Vector2(0f, 16f), new Vector2(0f, 54f), 1f));
    }

    private void Punch(ref Coroutine routine, Transform target, float peak)
    {
        if (target == null || !isActiveAndEnabled) return;
        if (routine != null) StopCoroutine(routine);
        target.localScale = Vector3.one;
        routine = StartCoroutine(EconomyHUD.Punch(target, peak, 0.22f));
    }

    private void BuildOpenButton()
    {
        // Legacy hidden anchor kept only for CollapsibleHUDToolbar cleanup compatibility
        openButton = EconomyHUD.CreateRect("ShopButton", transform);
        openButton.anchorMin = new Vector2(1f, 1f);
        openButton.anchorMax = new Vector2(1f, 1f);
        openButton.pivot = new Vector2(0.5f, 0.5f);
        openButton.sizeDelta = buttonSize;
        openButton.anchoredPosition = buttonCorner - buttonSize * 0.5f;
        var cg = openButton.gameObject.AddComponent<CanvasGroup>();
        cg.alpha = 0f;
        cg.blocksRaycasts = false;
        cg.interactable = false;
    }

    private void BuildWindow()
    {
        RectTransform windowRect = EconomyHUD.CreateRect("Window", transform);
        LumiWorldUITheme.Stretch(windowRect);
        window = windowRect.gameObject;
        EconomyHUD.RegisterWindow(window, Close);

        // Backdrop
        GameObject bdObj = new GameObject("Backdrop", typeof(RectTransform), typeof(Image), typeof(Button));
        bdObj.transform.SetParent(windowRect, false);
        LumiWorldUITheme.Stretch(bdObj.GetComponent<RectTransform>());
        bdObj.GetComponent<Image>().color = LumiWorldUITheme.Backdrop;
        Button bdBtn = bdObj.GetComponent<Button>();
        bdBtn.transition = Selectable.Transition.None;
        bdBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        bdBtn.onClick.AddListener(Close);

        // Responsive FitScale stage (matches P-00 / P-01 / P-05)
        GameObject stageObj = new GameObject("FitStage", typeof(RectTransform));
        stageObj.transform.SetParent(windowRect, false);
        stageRect = stageObj.GetComponent<RectTransform>();
        SyncStageScale(force: true);

        // Main Window
        Image panelImg = LumiWorldUITheme.CreateRoundedSurface(
            stageRect,
            "Panel",
            LumiWorldUITheme.Window,
            LumiWorldUITheme.Edge,
            24,
            1.5f,
            6f,
            0.22f,
            raycastTarget: true);
        panel = panelImg.rectTransform;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(PanelWidth, PanelHeight);
        panel.anchoredPosition = Vector2.zero;

        // Header (No LumiWorld logo)
        GameObject hdrIconObj = new GameObject("HeaderIcon", typeof(RectTransform), typeof(Image));
        hdrIconObj.transform.SetParent(panel, false);
        LumiWorldUITheme.PlaceTopLeft(hdrIconObj.GetComponent<RectTransform>(), 24f, 18f, 24f, 24f);
        Image hdrIcon = hdrIconObj.GetComponent<Image>();
        hdrIcon.sprite = LumiWorldUITheme.Glyph("G-03");
        hdrIcon.color = LumiWorldUITheme.Text;
        hdrIcon.preserveAspect = true;
        hdrIcon.raycastTarget = false;

        TextMeshProUGUI titleTmp = LumiWorldUITheme.CreateLabel(panel, "Title", "Card Shop", 20f, LumiWorldUITheme.Text, true);
        LumiWorldUITheme.PlaceTopLeft(titleTmp.rectTransform, 56f, 13f, 260f, 34f);

        LumiWorldUITheme.CreateCloseButton(panel, 22f, 14f, Close, 34f);

        // Category Sub-Tabs (Nature | Creatures | Buildings | Special)
        IReadOnlyList<CardData> catalogCards = CardShop.Cards;
        bool hasBuildings = false;
        bool hasSpecial = false;
        foreach (CardData c in catalogCards)
        {
            ShopTab t = ClassifyShopCard(c);
            if (t == ShopTab.Buildings) hasBuildings = true;
            else if (t == ShopTab.Special) hasSpecial = true;
        }

        BuildTabs(hasBuildings, hasSpecial);
        BuildSortButton();
        BuildFilterBar();
        BuildLeftGrid(catalogCards);
        BuildRightInspector();
        BuildIslandPopover();

        window.SetActive(false);
    }

    private void BuildFilterBar()
    {
        GameObject barObj = new GameObject("RegionFilterBar", typeof(RectTransform));
        barObj.transform.SetParent(panel, false);
        filterBarRect = barObj.GetComponent<RectTransform>();
        LumiWorldUITheme.PlaceTopLeft(filterBarRect, 24f, FilterBarTop, GridAreaWidth, 26f);
    }

    private void BuildTabs(bool includeBuildings, bool includeSpecial)
    {
        var defs = new List<(ShopTab tab, string label, string glyph, float w)>
        {
            (ShopTab.Nature, "Nature", "G-11", 100f),
            (ShopTab.Creatures, "Creatures", "G-12", 114f)
        };
        if (includeBuildings)
        {
            defs.Add((ShopTab.Buildings, "Buildings", "G-13", 108f));
        }
        if (includeSpecial)
        {
            defs.Add((ShopTab.Special, "Special", "G-14", 98f));
        }

        float curX = 24f;
        tabViews.Clear();
        foreach (var d in defs)
        {
            ShopTab captured = d.tab;
            Button btn = LumiWorldUITheme.CreateSubTabButton(
                panel,
                "Tab_" + d.label,
                d.label,
                d.glyph,
                12.5f,
                () => SelectTab(captured),
                out Image bg,
                out Image ic,
                out TextMeshProUGUI lbl,
                out Shadow sh);
            LumiWorldUITheme.PlaceTopLeft((RectTransform)btn.transform, curX, 60f, d.w, 32f);
            curX += d.w + 6f;

            tabViews.Add(new TabView { tab = d.tab, button = btn, bg = bg, icon = ic, label = lbl, shadow = sh });
        }
    }

    private void BuildSortButton()
    {
        sortButtonBg = LumiWorldUITheme.CreateVectorSurface(
            panel,
            "SortButton",
            LumiWorldUITheme.Slot,
            LumiWorldUITheme.Edge,
            radius: 16f,
            borderThickness: 1.2f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: true,
            raycastTarget: true);
        LumiWorldUITheme.PlaceTopLeft(sortButtonBg.rectTransform, 24f + GridAreaWidth - 112f, 60f, 112f, 32f);

        sortButtonLabel = LumiWorldUITheme.CreateLabel(
            sortButtonBg.rectTransform,
            "Label",
            GetSortButtonText(activeSortMode),
            11f,
            LumiWorldUITheme.Text,
            true,
            TextAlignmentOptions.Center);
        LumiWorldUITheme.Stretch(sortButtonLabel.rectTransform, 6f);

        sortButton = sortButtonBg.gameObject.AddComponent<Button>();
        sortButton.targetGraphic = sortButtonBg;
        LumiWorldUITheme.ApplyButtonDisabledNeutral(sortButton);
        sortButton.onClick.AddListener(CycleSortMode);
    }

    private void CycleSortMode()
    {
        int next = ((int)activeSortMode + 1) % 5;
        activeSortMode = (ShopSortMode)next;
        if (sortButtonLabel != null)
            sortButtonLabel.text = GetSortButtonText(activeSortMode);
        if (sortButtonBg != null)
        {
            bool active = activeSortMode != ShopSortMode.Default;
            sortButtonBg.ConfigurePill(
                active ? LumiWorldUITheme.Primary : LumiWorldUITheme.Slot,
                active ? LumiWorldUITheme.Primary : LumiWorldUITheme.Edge,
                radius: 16f,
                fullCapsule: true,
                borderWidth: 1.2f,
                shadowAlpha: 0f,
                shadowDepth: 0f,
                shadowBlur: 0f);
            if (sortButtonLabel != null)
                sortButtonLabel.color = active ? Color.white : LumiWorldUITheme.Text;
        }
        ApplyRegionFilter(activeFilter);
    }

    private static string GetSortButtonText(ShopSortMode mode)
    {
        return mode switch
        {
            ShopSortMode.PriceAsc => "Sort: Price ↑",
            ShopSortMode.PriceDesc => "Sort: Price ↓",
            ShopSortMode.UnownedFirst => "Sort: Unowned",
            ShopSortMode.RarityDesc => "Sort: Rarity",
            _ => "Sort: Default"
        };
    }

    private int CompareTilesBySortMode(CardData a, CardData b, ShopSortMode mode, Dictionary<string, int> handCounts)
    {
        int cmp = 0;
        switch (mode)
        {
            case ShopSortMode.PriceAsc:
                cmp = ResolveSortPrice(a).CompareTo(ResolveSortPrice(b));
                break;
            case ShopSortMode.PriceDesc:
                cmp = ResolveSortPrice(b).CompareTo(ResolveSortPrice(a));
                break;
            case ShopSortMode.UnownedFirst:
                int oa = 0, ob = 0;
                if (handCounts != null)
                {
                    if (a != null) handCounts.TryGetValue(CardShop.CardKey(a), out oa);
                    if (b != null) handCounts.TryGetValue(CardShop.CardKey(b), out ob);
                }
                bool ua = oa == 0;
                bool ub = ob == 0;
                cmp = ub.CompareTo(ua);
                if (cmp == 0) cmp = oa.CompareTo(ob);
                break;
            case ShopSortMode.RarityDesc:
                cmp = ((int)(b != null ? b.rarity : CardRarity.Common)).CompareTo((int)(a != null ? a.rarity : CardRarity.Common));
                break;
        }
        return cmp != 0 ? cmp : string.Compare(CardShop.CardName(a), CardShop.CardName(b), StringComparison.OrdinalIgnoreCase);
    }

    private static int ResolveSortPrice(CardData card)
    {
        if (card == null) return 0;
        if (CardShop.IsGemCard(card)) return CardShop.GetGemPrice(card) * 10;
        return CardShop.GetPrice(card);
    }

    private void BuildLeftGrid(IReadOnlyList<CardData> catalogCards)
    {
        Image wellImg = LumiWorldUITheme.CreateRoundedSurface(
            panel,
            "GridWell",
            LumiWorldUITheme.Well,
            new Color(0.84f, 0.80f, 0.75f, 1f),
            18,
            1.2f,
            0f,
            0f,
            raycastTarget: true);
        gridWellRect = wellImg.rectTransform;
        LumiWorldUITheme.PlaceTopLeft(gridWellRect, 24f, GridTopNoFilter, GridAreaWidth, GridHeightNoFilter);

        GameObject scrollObj = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
        scrollObj.transform.SetParent(wellImg.transform, false);
        RectTransform scrollRt = scrollObj.GetComponent<RectTransform>();
        LumiWorldUITheme.Stretch(scrollRt, 4f);
        ScrollRect scroll = scrollObj.GetComponent<ScrollRect>();

        GameObject vpObj = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
        vpObj.transform.SetParent(scrollRt, false);
        RectTransform vpRt = vpObj.GetComponent<RectTransform>();
        LumiWorldUITheme.Stretch(vpRt);
        vpObj.GetComponent<Image>().color = Color.clear;

        GameObject contentObj = new GameObject("Content", typeof(RectTransform));
        contentObj.transform.SetParent(vpRt, false);
        gridContent = contentObj.GetComponent<RectTransform>();
        gridContent.anchorMin = new Vector2(0f, 1f);
        gridContent.anchorMax = new Vector2(1f, 1f);
        gridContent.pivot = new Vector2(0.5f, 1f);
        gridContent.anchoredPosition = Vector2.zero;
        gridContent.sizeDelta = new Vector2(0f, 300f);

        scroll.viewport = vpRt;
        scroll.content = gridContent;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 18f;

        emptyGridLabel = LumiWorldUITheme.CreateLabel(vpRt, "Empty", "No cards in this category yet.", 15f, LumiWorldUITheme.Muted, false, TextAlignmentOptions.Center);
        LumiWorldUITheme.Stretch(emptyGridLabel.rectTransform);
        emptyGridLabel.gameObject.SetActive(false);

        allTiles.Clear();
        for (int i = 0; i < catalogCards.Count; i++)
        {
            CardData c = catalogCards[i];
            if (c == null) continue;
            allTiles.Add(CreateTile(gridContent, c));
        }
    }

    private TileView CreateTile(RectTransform parent, CardData card)
    {
        TileView tile = new TileView { card = card };

        Image bgImg = LumiWorldUITheme.CreateRoundedSurface(
            parent,
            "Tile_" + card.name,
            LumiWorldUITheme.Slot,
            new Color(0.88f, 0.85f, 0.80f, 1f),
            15,
            1.2f,
            2.5f,
            0.13f,
            raycastTarget: true);
        tile.rect = bgImg.rectTransform;
        tile.rect.anchorMin = tile.rect.anchorMax = new Vector2(0f, 1f);
        tile.rect.pivot = new Vector2(0.5f, 0.5f);
        tile.rect.sizeDelta = new Vector2(TileWidth, TileHeight);

        Button cardBtn = bgImg.gameObject.AddComponent<Button>();
        cardBtn.targetGraphic = bgImg;
        LumiWorldUITheme.ApplyButtonDisabledNeutral(cardBtn);
        cardBtn.onClick.AddListener(() => SelectCard(card));

        // Left vertical Card Art (exact 2:3 74 x 111 inside 174 x 132 tile so overlays fit edge-to-edge)
        GameObject artObj = new GameObject("Art", typeof(RectTransform));
        artObj.transform.SetParent(tile.rect, false);
        RectTransform artRt = artObj.GetComponent<RectTransform>();
        LumiWorldUITheme.PlaceTopLeft(artRt, 11f, 10.5f, 74f, 111f);
        if (card.cardImage != null)
        {
            GameObject maskObj = new GameObject("ArtMask", typeof(RectTransform), typeof(Image), typeof(Mask));
            maskObj.transform.SetParent(artRt, false);
            RectTransform maskRt = maskObj.GetComponent<RectTransform>();
            LumiWorldUITheme.Stretch(maskRt);
            maskRt.offsetMin = new Vector2(1f, 1f);
            maskRt.offsetMax = new Vector2(-1f, -1f);
            Image maskImg = maskObj.GetComponent<Image>();
            maskImg.sprite = CardRarityFrameUtility.GetRoundedMaskSprite(6);
            maskImg.type = Image.Type.Sliced;
            maskImg.color = Color.white;
            maskImg.raycastTarget = false;
            maskObj.GetComponent<Mask>().showMaskGraphic = false;

            GameObject imgObj = new GameObject("ArtImage", typeof(RectTransform), typeof(Image));
            imgObj.transform.SetParent(maskRt, false);
            LumiWorldUITheme.Stretch(imgObj.GetComponent<RectTransform>());
            Image artImg = imgObj.GetComponent<Image>();
            artImg.raycastTarget = false;
            artImg.sprite = card.cardImage;
            artImg.preserveAspect = false;

            CardRarityFrameUtility.ApplyCardOverlays(
                artRt,
                artImg.rectTransform,
                card,
                ref tile.rarityFrameOverlay,
                ref tile.raiseArrow,
                ref tile.lowerArrow);
        }
        else
        {
            Image artImg = artObj.AddComponent<Image>();
            artImg.raycastTarget = false;
            artImg.sprite = LumiWorldUITheme.SurfaceSprite;
            artImg.type = Image.Type.Sliced;
            artImg.color = TypeColor(card.cardType);
            TextMeshProUGUI initTmp = LumiWorldUITheme.CreateLabel(artObj.transform, "Init", Initials(CardShop.CardName(card)), 22f, Color.white, true, TextAlignmentOptions.Center);
            LumiWorldUITheme.Stretch(initTmp.rectTransform);
        }

        // Right Column inside Tile (Name + Both Coins & Gems Prices)
        float infoX = 91f;
        float infoW = TileWidth - infoX - 6f;

        tile.nameText = LumiWorldUITheme.CreateLabel(
            tile.rect,
            "CardName",
            CardShop.CardName(card),
            12.5f,
            LumiWorldUITheme.Text,
            true,
            TextAlignmentOptions.TopLeft,
            wrap: true);
        tile.nameText.enableAutoSizing = true;
        tile.nameText.fontSizeMin = 10f;
        tile.nameText.fontSizeMax = 12.5f;
        LumiWorldUITheme.PlaceTopLeft(tile.nameText.rectTransform, infoX, 14f, infoW, 48f);

        // Coin Price Row
        GameObject coinObj = new GameObject("Coin", typeof(RectTransform), typeof(Image));
        coinObj.transform.SetParent(tile.rect, false);
        LumiWorldUITheme.PlaceTopLeft(coinObj.GetComponent<RectTransform>(), infoX, 74f, 15f, 15f);
        tile.coinPriceIcon = coinObj.GetComponent<Image>();
        tile.coinPriceIcon.sprite = EconomyHUD.CoinSprite;
        tile.coinPriceIcon.preserveAspect = true;
        tile.coinPriceIcon.raycastTarget = false;

        tile.coinPriceText = LumiWorldUITheme.CreateLabel(tile.rect, "CoinPrice", FormatNumber(CardShop.GetPrice(card)), 12.5f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(tile.coinPriceText.rectTransform, infoX + 19f, 71f, infoW - 19f, 20f);

        // Gem Price Row
        GameObject gemObj = new GameObject("Gem", typeof(RectTransform), typeof(Image));
        gemObj.transform.SetParent(tile.rect, false);
        LumiWorldUITheme.PlaceTopLeft(gemObj.GetComponent<RectTransform>(), infoX, 99f, 15f, 15f);
        tile.gemPriceIcon = gemObj.GetComponent<Image>();
        tile.gemPriceIcon.sprite = GemTopupUI.GemSprite;
        tile.gemPriceIcon.preserveAspect = true;
        tile.gemPriceIcon.raycastTarget = false;

        tile.gemPriceText = LumiWorldUITheme.CreateLabel(tile.rect, "GemPrice", FormatNumber(CardShop.GetGemPrice(card)), 12.5f, GemAccentBorder, true, TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(tile.gemPriceText.rectTransform, infoX + 19f, 96f, infoW - 19f, 20f);

        tile.selectionBorder = LumiWorldUITheme.CreateVectorOutline(tile.rect, 15f, 2.5f);
        tile.selectionBorder.enabled = false;

        tile.floatLayer = EconomyHUD.CreateRect("Floating", tile.rect);
        LumiWorldUITheme.Stretch(tile.floatLayer);

        return tile;
    }

    private void BuildRightInspector()
    {
        Image inspImg = LumiWorldUITheme.CreateRoundedSurface(
            panel,
            "DetailInspector",
            LumiWorldUITheme.Surface,
            new Color(0.87f, 0.84f, 0.79f, 1f),
            20,
            1.4f,
            4f,
            0.16f,
            raycastTarget: true);
        RectTransform inspRt = inspImg.rectTransform;
        LumiWorldUITheme.PlaceTopLeft(inspRt, 594f, 60f, 262f, 476f);

        // Card Art Box (exact 2:3 80 x 120)
        GameObject artBox = new GameObject("PreviewArt", typeof(RectTransform), typeof(Image));
        artBox.transform.SetParent(inspRt, false);
        detailArtBoxRect = artBox.GetComponent<RectTransform>();
        LumiWorldUITheme.PlaceTopLeft(detailArtBoxRect, 20f, 16f, 80f, 120f);
        detailFallbackBg = artBox.GetComponent<Image>();
        detailFallbackBg.sprite = LumiWorldUITheme.SurfaceSprite;
        detailFallbackBg.type = Image.Type.Sliced;
        detailFallbackBg.raycastTarget = false;
        detailFallbackInitials = LumiWorldUITheme.CreateLabel(artBox.transform, "Init", "", 24f, Color.white, true, TextAlignmentOptions.Center);
        LumiWorldUITheme.Stretch(detailFallbackInitials.rectTransform);

        GameObject detailMaskObj = new GameObject("ArtMask", typeof(RectTransform), typeof(Image), typeof(Mask));
        detailMaskObj.transform.SetParent(detailArtBoxRect, false);
        RectTransform detailMaskRt = detailMaskObj.GetComponent<RectTransform>();
        LumiWorldUITheme.Stretch(detailMaskRt);
        detailMaskRt.offsetMin = new Vector2(1f, 1f);
        detailMaskRt.offsetMax = new Vector2(-1f, -1f);
        Image detailMaskImg = detailMaskObj.GetComponent<Image>();
        detailMaskImg.sprite = CardRarityFrameUtility.GetRoundedMaskSprite(6);
        detailMaskImg.type = Image.Type.Sliced;
        detailMaskImg.color = Color.white;
        detailMaskImg.raycastTarget = false;
        detailMaskObj.GetComponent<Mask>().showMaskGraphic = false;

        GameObject imgObj = new GameObject("Sprite", typeof(RectTransform), typeof(Image));
        imgObj.transform.SetParent(detailMaskRt, false);
        LumiWorldUITheme.Stretch(imgObj.GetComponent<RectTransform>());
        detailArt = imgObj.GetComponent<Image>();
        detailArt.preserveAspect = false;
        detailArt.raycastTarget = false;
        CardRarityFrameUtility.EnsureOverlayChildren(
            detailArtBoxRect,
            detailArt.rectTransform,
            ref detailRarityFrame,
            ref detailRaiseArrow,
            ref detailLowerArrow);

        detailTitle = LumiWorldUITheme.CreateLabel(inspRt, "Title", "Leafwood", 18.5f, LumiWorldUITheme.Text, true, TextAlignmentOptions.TopLeft, wrap: true);
        detailTitle.enableAutoSizing = true;
        detailTitle.fontSizeMin = 13f;
        detailTitle.fontSizeMax = 19f;
        LumiWorldUITheme.PlaceTopLeft(detailTitle.rectTransform, 114f, 16f, 134f, 38f);

        // Primary Biome / Island Pill (above Owned)
        detailIslandPillBtn = CreateInspectorBiomePill(
            inspRt,
            "DetailIslandPill",
            114f,
            58f,
            134f,
            24f,
            out detailIslandPillBg,
            out detailIslandLabel);

        // Secondary Biome Pill (shown on dual/tri-biome creatures)
        detailSecondaryPillBtn = CreateInspectorBiomePill(
            inspRt,
            "DetailSecondaryPill",
            114f,
            86f,
            134f,
            22f,
            out detailSecondaryPillBg,
            out detailSecondaryLabel);
        detailSecondaryPillBtn.gameObject.SetActive(false);

        detailOwned = LumiWorldUITheme.CreateLabel(inspRt, "Owned", "Owned 0", 12.5f, LumiWorldUITheme.Muted, true, TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(detailOwned.rectTransform, 114f, 118f, 134f, 18f);

        // Divider
        GameObject div = new GameObject("Divider", typeof(RectTransform), typeof(Image));
        div.transform.SetParent(inspRt, false);
        LumiWorldUITheme.PlaceTopLeft(div.GetComponent<RectTransform>(), 16f, 150f, 230f, 1.5f);
        div.GetComponent<Image>().color = LumiWorldUITheme.Edge;

        // Price Breakdown Rows (No "when placing later")
        detailBuyPriceValue = BuildDetailCostRow(inspRt, 164f, "Buy price", "G-26", out detailBuyPriceIcon);
        detailFeeValue = BuildDetailCostRow(inspRt, 206f, "Placement fee", "G-34", out _);

        // Quantity Stepper
        float stepY = 256f;
        LumiWorldUITheme.CreatePillButton(inspRt, "MinusBtn", "", "Minus", false, 14f, () => StepQuantity(-1), out Image mBg, out _, out _, 14);
        LumiWorldUITheme.PlaceTopLeft((RectTransform)mBg.transform, 42f, stepY, 36f, 34f);
        minusBtn = mBg.GetComponent<Button>();

        Image qtyBoxImg = LumiWorldUITheme.CreateRoundedSurface(inspRt, "QtyBox", LumiWorldUITheme.Slot, LumiWorldUITheme.Edge, 12, 1.2f, 0f, 0f, true);
        LumiWorldUITheme.PlaceTopLeft(qtyBoxImg.rectTransform, 86f, stepY, 90f, 34f);
        TextMeshProUGUI qtyText = LumiWorldUITheme.CreateLabel(qtyBoxImg.transform, "QtyText", "1", 15f, LumiWorldUITheme.Text, true, TextAlignmentOptions.Center);
        LumiWorldUITheme.Stretch(qtyText.rectTransform);
        qtyInput = qtyBoxImg.gameObject.AddComponent<TMP_InputField>();
        qtyInput.targetGraphic = qtyBoxImg;
        qtyInput.textComponent = qtyText;
        qtyInput.contentType = TMP_InputField.ContentType.IntegerNumber;
        qtyInput.characterLimit = 2;
        qtyInput.lineType = TMP_InputField.LineType.SingleLine;
        qtyInput.SetTextWithoutNotify("1");
        qtyInput.onValueChanged.AddListener(v =>
        {
            if (int.TryParse(v, out int parsed))
            {
                selectedQuantity = Mathf.Clamp(parsed, 1, 99);
                Refresh();
            }
        });
        qtyInput.onEndEdit.AddListener(v =>
        {
            selectedQuantity = int.TryParse(v, out int parsed) ? Mathf.Clamp(parsed, 1, 99) : 1;
            qtyInput.SetTextWithoutNotify(selectedQuantity.ToString(CultureInfo.InvariantCulture));
            Refresh();
        });

        LumiWorldUITheme.CreatePillButton(inspRt, "PlusBtn", "", "Plus", false, 14f, () => StepQuantity(1), out Image pBg, out _, out _, 14);
        LumiWorldUITheme.PlaceTopLeft((RectTransform)pBg.transform, 184f, stepY, 36f, 34f);
        plusBtn = pBg.GetComponent<Button>();

        // Currency Selector (Coins | Gems)
        float curY = 304f;
        coinCurrencyBtn = BuildCurrencyChip(
            inspRt, "PayCoinsBtn", "Coins", EconomyHUD.CoinSprite, 16f, curY, 111f,
            () => SelectCurrency(PaymentCurrency.Coins), out coinCurrencyBg, out coinCurrencyLabel);
        gemCurrencyBtn = BuildCurrencyChip(
            inspRt, "PayGemsBtn", "Gems", GemTopupUI.GemSprite, 135f, curY, 111f,
            () => SelectCurrency(PaymentCurrency.Gems), out gemCurrencyBg, out gemCurrencyLabel);

        // Total Row
        TextMeshProUGUI totalLbl = LumiWorldUITheme.CreateLabel(inspRt, "TotalLabel", "Total", 14.5f, LumiWorldUITheme.Muted, false, TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(totalLbl.rectTransform, 18f, 352f, 80f, 28f);

        GameObject totCoinObj = new GameObject("TotalCoin", typeof(RectTransform), typeof(Image));
        totCoinObj.transform.SetParent(inspRt, false);
        LumiWorldUITheme.PlaceTopLeft(totCoinObj.GetComponent<RectTransform>(), 106f, 356f, 20f, 20f);
        totalCurrencyIcon = totCoinObj.GetComponent<Image>();
        totalCurrencyIcon.sprite = EconomyHUD.CoinSprite;
        totalCurrencyIcon.preserveAspect = true;
        totalCurrencyIcon.raycastTarget = false;

        totalPriceText = LumiWorldUITheme.CreateLabel(inspRt, "TotalValue", "50 coins", 16f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineRight);
        LumiWorldUITheme.PlaceTopLeft(totalPriceText.rectTransform, 130f, 352f, 114f, 28f);

        // Primary Buy CTA
        buyButton = LumiWorldUITheme.CreatePillButton(
            inspRt,
            "BuyCardBtn",
            "Buy card",
            "G-25",
            true,
            15f,
            OnBuyClicked,
            out buyBtnBg,
            out buyBtnIcon,
            out buyBtnLabel,
            18);
        LumiWorldUITheme.PlaceTopLeft((RectTransform)buyButton.transform, 16f, 412f, 230f, 46f);
    }

    private Button BuildCurrencyChip(
        RectTransform parent,
        string name,
        string title,
        Sprite iconSprite,
        float x,
        float y,
        float w,
        UnityEngine.Events.UnityAction onClick,
        out RoundedCapsuleGraphic bg,
        out TextMeshProUGUI label)
    {
        bg = LumiWorldUITheme.CreateVectorSurface(
            parent, name, LumiWorldUITheme.Slot, LumiWorldUITheme.Edge,
            radius: 14f, borderThickness: 1.2f, shadowDepth: 0f, shadowAlpha: 0f, fullCapsule: true, raycastTarget: true);
        RectTransform rt = bg.rectTransform;
        LumiWorldUITheme.PlaceTopLeft(rt, x, y, w, 30f);

        GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        icObj.transform.SetParent(rt, false);
        LumiWorldUITheme.PlaceTopLeft(icObj.GetComponent<RectTransform>(), 14f, 7f, 16f, 16f);
        Image icImg = icObj.GetComponent<Image>();
        icImg.sprite = iconSprite;
        icImg.preserveAspect = true;
        icImg.raycastTarget = false;

        label = LumiWorldUITheme.CreateLabel(rt, "Label", title, 12.5f, LumiWorldUITheme.Text, false, TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(label.rectTransform, 36f, 2f, w - 44f, 26f);

        Button btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        LumiWorldUITheme.ApplyButtonDisabledNeutral(btn);
        btn.onClick.AddListener(onClick);
        return btn;
    }

    private TextMeshProUGUI BuildDetailCostRow(RectTransform parent, float y, string title, string glyphId, out Image currencyIcon)
    {
        Image rowBg = LumiWorldUITheme.CreateRoundedSurface(parent, "Cost_" + title, LumiWorldUITheme.Window, LumiWorldUITheme.Edge, 11, 1.2f, 0f, 0f);
        RectTransform rt = rowBg.rectTransform;
        LumiWorldUITheme.PlaceTopLeft(rt, 16f, y, 230f, 34f);

        GameObject icObj = new GameObject("Glyph", typeof(RectTransform), typeof(Image));
        icObj.transform.SetParent(rt, false);
        LumiWorldUITheme.PlaceTopLeft(icObj.GetComponent<RectTransform>(), 10f, 9f, 16f, 16f);
        Image icImg = icObj.GetComponent<Image>();
        icImg.sprite = LumiWorldUITheme.Glyph(glyphId);
        icImg.color = LumiWorldUITheme.Muted;
        icImg.preserveAspect = true;
        icImg.raycastTarget = false;

        TextMeshProUGUI lbl = LumiWorldUITheme.CreateLabel(rt, "Label", title, 12.5f, LumiWorldUITheme.Muted, false, TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(lbl.rectTransform, 32f, 5f, 98f, 24f);

        GameObject coinObj = new GameObject("Coin", typeof(RectTransform), typeof(Image));
        coinObj.transform.SetParent(rt, false);
        LumiWorldUITheme.PlaceTopLeft(coinObj.GetComponent<RectTransform>(), 134f, 9f, 16f, 16f);
        currencyIcon = coinObj.GetComponent<Image>();
        currencyIcon.sprite = EconomyHUD.CoinSprite;
        currencyIcon.preserveAspect = true;
        currencyIcon.raycastTarget = false;

        TextMeshProUGUI val = LumiWorldUITheme.CreateLabel(rt, "Value", "50 coins", 12.5f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineRight);
        LumiWorldUITheme.PlaceTopLeft(val.rectTransform, 152f, 5f, 68f, 24f);
        return val;
    }

    private void BuildIslandPopover()
    {
        islandPopover = new GameObject("IslandPopover", typeof(RectTransform), typeof(Image), typeof(Button));
        islandPopover.transform.SetParent(panel, false);
        LumiWorldUITheme.Stretch(islandPopover.GetComponent<RectTransform>());
        islandPopover.GetComponent<Image>().color = Color.clear;
        Button dismiss = islandPopover.GetComponent<Button>();
        dismiss.transition = Selectable.Transition.None;
        dismiss.onClick.AddListener(HideIslandPopover);

        Image cardImg = LumiWorldUITheme.CreateRoundedSurface(
            islandPopover.transform,
            "PopoverCard",
            LumiWorldUITheme.Slot,
            LumiWorldUITheme.Edge,
            14,
            1.5f,
            4f,
            0.22f,
            raycastTarget: true);
        islandPopoverCard = cardImg.rectTransform;
        islandPopoverCard.anchorMin = islandPopoverCard.anchorMax = new Vector2(0.5f, 0.5f);
        islandPopoverCard.pivot = new Vector2(0.5f, 0f);
        islandPopoverCard.sizeDelta = new Vector2(182f, 54f);

        GameObject icObj = new GameObject("IslandGlyph", typeof(RectTransform), typeof(Image));
        icObj.transform.SetParent(islandPopoverCard, false);
        LumiWorldUITheme.PlaceTopLeft(icObj.GetComponent<RectTransform>(), 12f, 13f, 28f, 28f);
        islandPopoverGlyph = icObj.GetComponent<Image>();
        islandPopoverGlyph.color = LumiWorldUITheme.Text;
        islandPopoverGlyph.preserveAspect = true;
        islandPopoverGlyph.raycastTarget = false;

        islandPopoverTitle = LumiWorldUITheme.CreateLabel(islandPopoverCard, "IslandName", "Starter plain", 13.5f, LumiWorldUITheme.Text, true, TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(islandPopoverTitle.rectTransform, 48f, 8f, 124f, 22f);

        islandPopoverSub = LumiWorldUITheme.CreateLabel(islandPopoverCard, "Sub", "Island origin", 10.5f, LumiWorldUITheme.Muted, false, TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(islandPopoverSub.rectTransform, 48f, 28f, 124f, 18f);

        islandPopover.SetActive(false);
    }

    private void StepQuantity(int delta)
    {
        selectedQuantity = Mathf.Clamp(selectedQuantity + delta, 1, 99);
        if (qtyInput != null) qtyInput.SetTextWithoutNotify(selectedQuantity.ToString(CultureInfo.InvariantCulture));
        Refresh();
    }

    private Button CreateInspectorBiomePill(
        RectTransform parent,
        string name,
        float x,
        float y,
        float w,
        float h,
        out RoundedCapsuleGraphic bg,
        out TextMeshProUGUI label)
    {
        bg = LumiWorldUITheme.CreateVectorSurface(
            parent,
            name,
            LumiWorldUITheme.Window,
            LumiWorldUITheme.Edge,
            radius: h * 0.5f,
            borderThickness: 1f,
            shadowDepth: 0f,
            shadowAlpha: 0f,
            fullCapsule: true,
            raycastTarget: true);
        RectTransform rt = bg.rectTransform;
        LumiWorldUITheme.PlaceTopLeft(rt, x, y, w, h);

        label = LumiWorldUITheme.CreateLabel(rt, "Text", "Starter plain", 10.5f, LumiWorldUITheme.Text, true, TextAlignmentOptions.Center);
        label.enableAutoSizing = true;
        label.fontSizeMin = 8.5f;
        label.fontSizeMax = 10.5f;
        LumiWorldUITheme.Stretch(label.rectTransform, 6f);

        Button btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        LumiWorldUITheme.ApplyButtonDisabledNeutral(btn);
        btn.onClick.AddListener(() => ShowIslandPopover(selectedCard, rt));
        return btn;
    }

    private static void ApplyInspectorPillStyle(
        RoundedCapsuleGraphic pillBg,
        TextMeshProUGUI pillLabel,
        string text,
        Color fillColor,
        float x,
        float y,
        float h)
    {
        if (pillLabel != null) pillLabel.text = text;
        if (pillBg == null) return;

        float textW = pillLabel != null ? pillLabel.GetPreferredValues(text).x : 0f;
        float pillW = Mathf.Clamp(Mathf.Ceil(textW) + 22f, 56f, 134f);
        LumiWorldUITheme.PlaceTopLeft(pillBg.rectTransform, x, y, pillW, h);
        pillBg.ConfigurePill(
            fillColor,
            GetBadgeBorderColor(fillColor),
            radius: h * 0.5f,
            fullCapsule: true,
            borderWidth: 1f,
            shadowAlpha: 0f,
            shadowDepth: 0f,
            shadowBlur: 0f);
    }

    private static string FormatSecondaryBadgeText(ShopCardRegionInfo info)
    {
        if (info == null || info.secondaryBiome == BiomeAffinity.None) return string.Empty;
        return info.tertiaryBiome != BiomeAffinity.None
            ? $"{FormatBiomeName(info.secondaryBiome)}, {FormatBiomeName(info.tertiaryBiome)}"
            : FormatBiomeName(info.secondaryBiome);
    }

    private static Color GetBadgeBorderColor(Color fill)
    {
        return new Color(fill.r * 0.78f, fill.g * 0.78f, fill.b * 0.78f, 1f);
    }

    private void RebuildFilterChipsForActiveTab()
    {
        if (filterBarRect == null) return;
        CloseIslandDropdown();
        EconomyHUD.ClearChildren(filterBarRect);
        filterChips.Clear();
        islandDropdowns.Clear();

        var options = new List<RegionFilterOption>();

        if (activeTab == ShopTab.Nature)
        {
            // Tab Nature: lọc theo Đảo (gọn hơn nhiều so với 1 chip cho mỗi thẻ biome)
            var islands = new List<(string key, string label)>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (TileView tile in allTiles)
            {
                if (tile == null || tile.card == null) continue;
                if (ClassifyShopCard(tile.card) != ShopTab.Nature || !CardShop.IsAvailable(tile.card)) continue;
                string islandKey = ResolveNormalizedIslandKey(tile.card);
                if (seen.Add(islandKey))
                    islands.Add((islandKey, FormatShortIslandLabel(islandKey)));
            }
            if (islands.Count > 1)
            {
                options.Add(new RegionFilterOption(RegionFilterKind.All, BiomeAffinity.None, "All"));
                islands.Sort((a, b) => GetIslandOrder(a.key).CompareTo(GetIslandOrder(b.key)));
                foreach (var isl in islands)
                    options.Add(new RegionFilterOption(RegionFilterKind.Island, BiomeAffinity.None, isl.label, isl.key));
            }
        }
        else if (activeTab == ShopTab.Creatures)
        {
            // Tab Creatures: 5 thanh dropdown theo đảo, chọn biome bên trong
            BuildIslandDropdowns();
            return;
        }
        else if (activeTab == ShopTab.Special)
        {
            // Tab Special: phân 3 nhóm công dụng rõ ràng (Terraform / Weather / Catalyst)
            var groups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (TileView tile in allTiles)
            {
                if (tile == null || tile.card == null) continue;
                if (ClassifyShopCard(tile.card) != ShopTab.Special || !CardShop.IsAvailable(tile.card)) continue;
                groups.Add(ResolveSpecialGroupKey(tile.card));
            }
            if (groups.Count > 1)
            {
                options.Add(new RegionFilterOption(RegionFilterKind.All, BiomeAffinity.None, "All"));
                if (groups.Contains("terraform")) options.Add(new RegionFilterOption(RegionFilterKind.SpecialGroup, BiomeAffinity.None, "Terraform", "terraform"));
                if (groups.Contains("weather")) options.Add(new RegionFilterOption(RegionFilterKind.SpecialGroup, BiomeAffinity.None, "Weather / Cure", "weather"));
                if (groups.Contains("catalyst")) options.Add(new RegionFilterOption(RegionFilterKind.SpecialGroup, BiomeAffinity.None, "Catalyst", "catalyst"));
            }
        }

        if (options.Count == 0)
        {
            activeFilterBarHeight = 0f;
            filterBarRect.gameObject.SetActive(false);
            return;
        }

        filterBarRect.gameObject.SetActive(true);

        const float chipH = 22f;
        const float gapX = 4f;
        const float gapY = 4f;
        float curX = 0f;
        float curY = 0f;

        foreach (RegionFilterOption opt in options)
        {
            RoundedCapsuleGraphic chipBg = LumiWorldUITheme.CreateVectorSurface(
                filterBarRect,
                "Filter_" + opt.label,
                LumiWorldUITheme.Slot,
                LumiWorldUITheme.Edge,
                radius: chipH * 0.5f,
                borderThickness: 1.2f,
                shadowDepth: 0f,
                shadowAlpha: 0f,
                fullCapsule: true,
                raycastTarget: true);
            RectTransform chipRt = chipBg.rectTransform;

            TextMeshProUGUI chipLbl = LumiWorldUITheme.CreateLabel(
                chipRt,
                "Label",
                opt.label,
                10f,
                LumiWorldUITheme.Text,
                false,
                TextAlignmentOptions.Center);
            LumiWorldUITheme.Stretch(chipLbl.rectTransform, 2f);

            float prefW = chipLbl.GetPreferredValues(opt.label).x;
            float w = Mathf.Max(38f, Mathf.Ceil(prefW) + 16f);
            if (curX > 0f && curX + w > GridAreaWidth)
            {
                curX = 0f;
                curY += chipH + gapY;
            }
            LumiWorldUITheme.PlaceTopLeft(chipRt, curX, curY, w, chipH);

            Button chipBtn = chipBg.gameObject.AddComponent<Button>();
            chipBtn.targetGraphic = chipBg;
            LumiWorldUITheme.ApplyButtonDisabledNeutral(chipBtn);
            RegionFilterOption captured = opt;
            chipBtn.onClick.AddListener(() => ApplyRegionFilter(captured));

            filterChips.Add(new FilterChipView { option = opt, button = chipBtn, bg = chipBg, label = chipLbl });
            curX += w + gapX;
        }

        activeFilterBarHeight = curY + chipH;
        LumiWorldUITheme.PlaceTopLeft(filterBarRect, 24f, FilterBarTop, GridAreaWidth, activeFilterBarHeight);
    }

    // =========================================================
    // TAB CREATURES: DROPDOWN THEO ĐẢO
    // =========================================================

    private static readonly (HabitatIsland island, string label)[] DropdownIslands =
    {
        (HabitatIsland.Starter, "Starter"),
        (HabitatIsland.Wet, "Wet Island"),
        (HabitatIsland.Arid, "Ember Dune"),
        (HabitatIsland.Frost, "Frostveil"),
        (HabitatIsland.Solumbra, "Solumbra")
    };

    private static bool IsBiomeOnIsland(BiomeAffinity biome, string islandKey) =>
        biome != BiomeAffinity.None &&
        string.Equals(HabitatDataRules.GetIsland(biome).ToString(), islandKey, StringComparison.OrdinalIgnoreCase);

    /// <summary>"MothhavenDay" -> "Mothhaven Day".</summary>
    private static string FormatBiomeMenuName(BiomeAffinity biome) =>
        System.Text.RegularExpressions.Regex.Replace(FormatBiomeName(biome), "(?<=[a-z])(?=[A-Z])", " ");

    private void BuildIslandDropdowns()
    {
        const float barH = 28f;
        const float gap = 6f;
        float w = (GridAreaWidth - gap * (DropdownIslands.Length - 1)) / DropdownIslands.Length;

        // Chỉ liệt kê biome đang có thú mua được
        var biomes = new HashSet<BiomeAffinity>();
        foreach (TileView tile in allTiles)
        {
            if (tile == null || tile.card == null) continue;
            if (ClassifyShopCard(tile.card) != ShopTab.Creatures || !CardShop.IsAvailable(tile.card)) continue;
            ShopCardRegionInfo info = GetRegionInfo(tile.card);
            biomes.Add(info.primaryBiome);
            biomes.Add(info.secondaryBiome);
            biomes.Add(info.tertiaryBiome);
        }
        biomes.Remove(BiomeAffinity.None);

        filterBarRect.gameObject.SetActive(true);
        for (int i = 0; i < DropdownIslands.Length; i++)
        {
            var view = new IslandDropdownView { island = DropdownIslands[i].island, islandLabel = DropdownIslands[i].label };
            foreach (BiomeAffinity biome in biomes)
                if (HabitatDataRules.GetIsland(biome) == view.island) view.biomes.Add(biome);
            view.biomes.Sort((x, y) => ((int)x).CompareTo((int)y));

            view.bg = LumiWorldUITheme.CreateVectorSurface(
                filterBarRect, "Dropdown_" + view.island, LumiWorldUITheme.Slot, LumiWorldUITheme.Edge,
                radius: barH * 0.5f, borderThickness: 1.2f, shadowDepth: 0f, shadowAlpha: 0f,
                fullCapsule: true, raycastTarget: true);
            view.rect = view.bg.rectTransform;
            LumiWorldUITheme.PlaceTopLeft(view.rect, i * (w + gap), 0f, w, barH);

            view.label = LumiWorldUITheme.CreateLabel(
                view.rect, "Label", view.islandLabel, 11.5f, LumiWorldUITheme.Text, false, TextAlignmentOptions.MidlineLeft);
            view.label.rectTransform.anchorMin = Vector2.zero;
            view.label.rectTransform.anchorMax = Vector2.one;
            view.label.rectTransform.offsetMin = new Vector2(12f, 0f);
            view.label.rectTransform.offsetMax = new Vector2(-24f, 0f);
            view.label.textWrappingMode = TextWrappingModes.NoWrap;
            view.label.enableAutoSizing = true;
            view.label.fontSizeMin = 8.5f;
            view.label.fontSizeMax = 11.5f;

            RectTransform chevronRt = EconomyHUD.CreateRect("Chevron", view.rect);
            chevronRt.anchorMin = chevronRt.anchorMax = new Vector2(1f, 0.5f);
            chevronRt.pivot = new Vector2(1f, 0.5f);
            chevronRt.anchoredPosition = new Vector2(-10f, 0f);
            chevronRt.sizeDelta = new Vector2(10f, 10f);
            view.chevron = chevronRt.gameObject.AddComponent<Image>();
            view.chevron.preserveAspect = true;
            view.chevron.raycastTarget = false;

            view.button = view.bg.gameObject.AddComponent<Button>();
            view.button.targetGraphic = view.bg;
            LumiWorldUITheme.ApplyButtonDisabledNeutral(view.button);
            view.button.interactable = view.biomes.Count > 0;   // đảo chưa mở: chưa có thú nào để lọc
            IslandDropdownView captured = view;
            view.button.onClick.AddListener(() => ToggleIslandDropdown(captured));
            islandDropdowns.Add(view);
        }

        activeFilterBarHeight = barH;
        LumiWorldUITheme.PlaceTopLeft(filterBarRect, 24f, FilterBarTop, GridAreaWidth, barH);
        RefreshIslandDropdowns();
    }

    /// <summary>Thanh của đảo đang lọc được tô đậm và ghi tên biome đã chọn.</summary>
    private void RefreshIslandDropdowns()
    {
        foreach (IslandDropdownView view in islandDropdowns)
        {
            if (view.bg == null) continue;
            bool byBiome = activeFilter.kind == RegionFilterKind.Biome && view.biomes.Contains(activeFilter.biome);
            bool selected = byBiome || (activeFilter.kind == RegionFilterKind.CreatureIsland &&
                string.Equals(activeFilter.key, view.island.ToString(), StringComparison.OrdinalIgnoreCase));
            Color fill = selected ? LumiWorldUITheme.Primary : LumiWorldUITheme.Slot;
            view.bg.ConfigurePill(fill, selected ? fill : LumiWorldUITheme.Edge, radius: 14f, fullCapsule: true,
                borderWidth: 1.2f, shadowAlpha: 0f, shadowDepth: 0f, shadowBlur: 0f);
            Color ink = selected ? Color.white : LumiWorldUITheme.Text;
            if (!view.button.interactable) ink = LumiWorldUITheme.Muted;
            view.label.text = byBiome ? FormatBiomeMenuName(activeFilter.biome) : view.islandLabel;
            view.label.color = ink;
            view.label.fontStyle = selected ? FontStyles.Bold : FontStyles.Normal;
            view.chevron.sprite = LumiWorldUITheme.Glyph(view == openDropdown ? "ChevronUp" : "ChevronDown");
            view.chevron.enabled = view.chevron.sprite != null;
            view.chevron.color = ink;
        }
    }

    private void ToggleIslandDropdown(IslandDropdownView view)
    {
        bool reopen = openDropdown != view;
        CloseIslandDropdown();
        if (!reopen || view.biomes.Count == 0) return;
        openDropdown = view;

        // Lớp trong suốt phủ cả bảng: bấm ra ngoài thì đóng danh sách
        RectTransform layer = EconomyHUD.CreateRect("IslandDropdownLayer", panel);
        LumiWorldUITheme.Stretch(layer);
        layer.SetAsLastSibling();
        dropdownLayer = layer.gameObject;
        Image catcher = dropdownLayer.AddComponent<Image>();
        catcher.color = Color.clear;
        Button catcherBtn = dropdownLayer.AddComponent<Button>();
        catcherBtn.transition = Selectable.Transition.None;
        catcherBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        catcherBtn.onClick.AddListener(CloseIslandDropdown);

        var options = new List<RegionFilterOption>
        {
            new RegionFilterOption(RegionFilterKind.All, BiomeAffinity.None, "All islands"),
            new RegionFilterOption(RegionFilterKind.CreatureIsland, BiomeAffinity.None, "All " + view.islandLabel, view.island.ToString())
        };
        foreach (BiomeAffinity biome in view.biomes)
            options.Add(new RegionFilterOption(RegionFilterKind.Biome, biome, FormatBiomeMenuName(biome)));

        const float itemH = 28f;
        const float itemGap = 2f;
        const float pad = 6f;
        const float listW = 150f;
        float listH = pad * 2f + options.Count * itemH + (options.Count - 1) * itemGap;
        float x = Mathf.Min(24f + view.rect.anchoredPosition.x - view.rect.pivot.x * view.rect.sizeDelta.x, 24f + GridAreaWidth - listW);
        Image list = LumiWorldUITheme.CreateRoundedSurface(
            layer, "List", LumiWorldUITheme.Slot, LumiWorldUITheme.Edge, 12, 1.2f, 4f, 0.2f, raycastTarget: true);
        LumiWorldUITheme.PlaceTopLeft(list.rectTransform, x, FilterBarTop + activeFilterBarHeight + 4f, listW, listH);

        for (int i = 0; i < options.Count; i++)
        {
            RegionFilterOption option = options[i];
            bool selected = option.Equals(activeFilter);
            Color fill = selected ? LumiWorldUITheme.Primary : LumiWorldUITheme.Slot;
            RoundedCapsuleGraphic item = LumiWorldUITheme.CreateVectorSurface(
                list.rectTransform, "Option_" + option.label, fill, fill,
                radius: 9f, borderThickness: 0f, shadowDepth: 0f, shadowAlpha: 0f,
                fullCapsule: false, raycastTarget: true);
            LumiWorldUITheme.PlaceTopLeft(item.rectTransform, pad, pad + i * (itemH + itemGap), listW - pad * 2f, itemH);
            TextMeshProUGUI text = LumiWorldUITheme.CreateLabel(
                item.rectTransform, "Label", option.label, 11.5f, selected ? Color.white : LumiWorldUITheme.Text,
                false, TextAlignmentOptions.MidlineLeft);
            LumiWorldUITheme.StretchHorizontal(text.rectTransform, 10f);
            text.margin = Vector4.zero;
            text.textWrappingMode = TextWrappingModes.NoWrap;

            Button itemBtn = item.gameObject.AddComponent<Button>();
            itemBtn.targetGraphic = item;
            ColorBlock colors = itemBtn.colors;
            colors.highlightedColor = new Color(0.92f, 0.90f, 0.86f, 1f);
            colors.pressedColor = new Color(0.86f, 0.83f, 0.78f, 1f);
            colors.selectedColor = Color.white;
            itemBtn.colors = colors;
            itemBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            itemBtn.onClick.AddListener(() => ApplyRegionFilter(option));
        }
        RefreshIslandDropdowns();
    }

    private void CloseIslandDropdown()
    {
        openDropdown = null;
        if (dropdownLayer != null)
        {
            dropdownLayer.SetActive(false);
            Destroy(dropdownLayer);
            dropdownLayer = null;
        }
        RefreshIslandDropdowns();
    }

    private bool MatchesRegionFilter(CardData card, RegionFilterOption filter)
    {
        if (filter.kind == RegionFilterKind.All) return true;
        if (filter.kind == RegionFilterKind.Island)
            return string.Equals(ResolveNormalizedIslandKey(card), filter.key, StringComparison.OrdinalIgnoreCase);
        if (filter.kind == RegionFilterKind.SpecialGroup)
            return string.Equals(ResolveSpecialGroupKey(card), filter.key, StringComparison.OrdinalIgnoreCase);
        ShopCardRegionInfo info = GetRegionInfo(card);
        if (filter.kind == RegionFilterKind.Building) return info.isBuilding;
        if (filter.kind == RegionFilterKind.CreatureIsland)
            return IsBiomeOnIsland(info.primaryBiome, filter.key) || IsBiomeOnIsland(info.secondaryBiome, filter.key) ||
                   IsBiomeOnIsland(info.tertiaryBiome, filter.key);
        return info.HasBiome(filter.biome);
    }

    private static string ResolveNormalizedIslandKey(CardData card)
    {
        string raw = card != null ? (card.islandId ?? string.Empty).Trim().ToLowerInvariant() : string.Empty;
        if (raw.Contains("wet")) return "wet";
        if (raw.Contains("desert") || raw.Contains("ember")) return "desert";
        if (raw.Contains("frost")) return "frost";
        if (raw.Contains("solumbra")) return "solumbra";
        return "starter";
    }

    private static string FormatShortIslandLabel(string key)
    {
        return key switch
        {
            "wet" => "Wet Island",
            "desert" => "Ember Dune",
            "frost" => "Frostveil",
            "solumbra" => "Solumbra",
            _ => "Starter"
        };
    }

    private static int GetIslandOrder(string key)
    {
        return key switch
        {
            "starter" => 0,
            "wet" => 1,
            "desert" => 2,
            "frost" => 3,
            "solumbra" => 4,
            _ => 9
        };
    }

    private static string ResolveSpecialGroupKey(CardData card)
    {
        if (card == null) return "terraform";
        if (card.IsBreedingCatalyst()) return "catalyst";
        if (card.IsRainCard() || card.IsWindSweep() || card.IsThermalWarmth() || card.IsDivineRevival())
            return "weather";
        return "terraform";
    }

    private ShopCardRegionInfo GetRegionInfo(CardData card)
    {
        if (card == null) return new ShopCardRegionInfo { islandName = "Starter plain", badgeLabel = string.Empty };
        if (regionInfoCache.TryGetValue(card, out ShopCardRegionInfo cached)) return cached;

        ResourceProductionCatalog catalog = ResolveProductionCatalog();
        ShopTab tab = ClassifyShopCard(card);
        var info = new ShopCardRegionInfo
        {
            islandName = ResolveCardIslandName(card),
            badgeColor = LumiWorldUITheme.Window
        };

        if (tab == ShopTab.Creatures)
        {
            SpeciesMappingEntry entry = FindSpeciesEntry(catalog, card);
            if (entry != null)
            {
                info.primaryBiome = entry.primaryAffinity;
                info.secondaryBiome = entry.secondaryAffinity;
                info.tertiaryBiome = entry.tertiaryAffinity;
                HabitatIsland island = HabitatDataRules.GetIsland(entry.primaryAffinity);
                if (island != HabitatIsland.None) info.islandName = FormatIslandDisplayName(island);

                info.badgeLabel = FormatBiomeName(entry.primaryAffinity);
                info.badgeColor = GetBiomeBadgeColor(entry.primaryAffinity);
            }
            else
            {
                info.badgeLabel = info.islandName;
            }
        }
        else if (tab == ShopTab.Buildings)
        {
            info.isBuilding = true;
            info.badgeLabel = card.sharedAcrossUnlockedIslands ? "All islands" : info.islandName;
            info.badgeColor = LumiWorldUITheme.Window;
        }
        else if (tab == ShopTab.Nature)
        {
            if (card.IsSettlementCard())
            {
                info.isBuilding = true;
                info.badgeLabel = card.sharedAcrossUnlockedIslands ? "All islands" : info.islandName;
                info.badgeColor = LumiWorldUITheme.Window;
            }
            else if (catalog != null && catalog.TryGetHabitat(card.cardID, out NatureHabitatDefinition habitat))
            {
                info.primaryBiome = habitat.affinity;
                if (habitat.island != HabitatIsland.None) info.islandName = FormatIslandDisplayName(habitat.island);
                info.badgeLabel = FormatBiomeName(habitat.affinity);
                info.badgeColor = GetBiomeBadgeColor(habitat.affinity);
            }
            else
            {
                info.badgeLabel = info.islandName;
            }
        }
        else
        {
            // Special cards (Rain, River, Restore, Terraform): show island tag only when locked to a specific island (e.g. Pouring Rain on Rainy marsh)
            bool specificWet = string.Equals(card.islandId, "wet", StringComparison.OrdinalIgnoreCase)
                               && !card.sharedAcrossUnlockedIslands && !card.IsSharedRainCard();
            if (card.IsWindSweep())
            {
                info.islandName = info.badgeLabel = "Ember Dune";
            }
            else if (card.IsThermalWarmth())
            {
                info.islandName = info.badgeLabel = "Frostveil";
            }
            else if (card.IsPouringRainCard())
            {
                info.islandName = "Wet & Ember Dune";
                info.badgeLabel = "Wet & Ember Dune";
                info.badgeColor = LumiWorldUITheme.Window;
            }
            else if (card.IsRainbowSunbreak())
            {
                info.islandName = "Starter & Wet";
                info.badgeLabel = "Starter & Wet";
                info.badgeColor = LumiWorldUITheme.Window;
            }
            else if (specificWet)
            {
                info.islandName = "Rainy marsh";
                info.badgeLabel = "Rainy marsh";
                info.badgeColor = LumiWorldUITheme.Window;
            }
            else
            {
                info.badgeLabel = string.Empty;
            }
        }

        regionInfoCache[card] = info;
        return info;
    }

    private static string ResolveCardIslandName(CardData card)
    {
        if (card == null) return "Starter plain";
        if (card.sharedAcrossUnlockedIslands) return "All islands";
        if (string.Equals(card.islandId, "frost", StringComparison.OrdinalIgnoreCase)) return "Frostveil";
        if (card.islandId == "desert") return "Ember Dune";
        if (string.Equals(card.islandId, "wet", StringComparison.OrdinalIgnoreCase)) return "Rainy marsh";
        return LumiWorldUITheme.GetCardOriginIslandName(card);
    }

    private static ResourceProductionCatalog ResolveProductionCatalog()
    {
        if (HabitatRuntimeManager.TryGetActive(out HabitatRuntimeManager hm) && hm.Catalog != null)
            return hm.Catalog;
        ResourceProductionCatalog[] loaded = Resources.FindObjectsOfTypeAll<ResourceProductionCatalog>();
        return loaded != null && loaded.Length > 0 ? loaded[0] : null;
    }

    private static SpeciesMappingEntry FindSpeciesEntry(ResourceProductionCatalog catalog, CardData card)
    {
        if (catalog == null || catalog.speciesRegistry == null || card == null) return null;
        string speciesId = card.animalSpeciesData != null ? card.animalSpeciesData.speciesID : null;
        if (!string.IsNullOrEmpty(speciesId) && catalog.speciesRegistry.TryGetActiveBySpeciesId(speciesId, out SpeciesMappingEntry activeEntry))
            return activeEntry;

        if (catalog.speciesRegistry.entries != null)
        {
            foreach (SpeciesMappingEntry candidate in catalog.speciesRegistry.entries)
            {
                if (candidate == null) continue;
                if (candidate.creatureCard == card) return candidate;
                if (!string.IsNullOrEmpty(card.cardName) && string.Equals(candidate.displayName, card.cardName, StringComparison.OrdinalIgnoreCase))
                    return candidate;
            }
        }
        return null;
    }

    private static string FormatBiomeName(BiomeAffinity affinity)
    {
        return affinity == BiomeAffinity.None ? string.Empty : affinity.ToString();
    }

    private static string FormatIslandDisplayName(HabitatIsland island)
    {
        switch (island)
        {
            case HabitatIsland.Starter: return "Starter plain";
            case HabitatIsland.Wet: return "Rainy marsh";
            case HabitatIsland.Arid: return "Ember Dune";
            case HabitatIsland.Frost: return "Frostveil";
            case HabitatIsland.Solumbra: return "Solumbra";
            default: return "Starter plain";
        }
    }

    private static Color GetBiomeBadgeColor(BiomeAffinity affinity)
    {
        switch (affinity)
        {
            case BiomeAffinity.Leafwood: return new Color(0.84f, 0.92f, 0.82f, 1f);
            case BiomeAffinity.Bloomfield: return new Color(0.95f, 0.86f, 0.89f, 1f);
            case BiomeAffinity.Windheath: return new Color(0.83f, 0.91f, 0.92f, 1f);
            case BiomeAffinity.Reedmarsh: return new Color(0.83f, 0.90f, 0.86f, 1f);
            case BiomeAffinity.Lilywater: return new Color(0.82f, 0.90f, 0.96f, 1f);
            case BiomeAffinity.Streamstone: return new Color(0.87f, 0.88f, 0.92f, 1f);
            case BiomeAffinity.Rainleaf: return new Color(0.81f, 0.92f, 0.87f, 1f);
            case BiomeAffinity.Sundunes: return new Color(0.96f, 0.89f, 0.78f, 1f);
            case BiomeAffinity.Savannah: return new Color(0.95f, 0.87f, 0.76f, 1f);
            case BiomeAffinity.Oasis: return new Color(0.79f, 0.93f, 0.92f, 1f);
            case BiomeAffinity.Ember: return new Color(0.95f, 0.83f, 0.80f, 1f);
            case BiomeAffinity.Crystalglade: return new Color(0.80f, 0.90f, 0.96f, 1f);
            case BiomeAffinity.Frostspire: return new Color(0.84f, 0.89f, 0.94f, 1f);
            case BiomeAffinity.Driftfloe: return new Color(0.80f, 0.94f, 0.98f, 1f);
            case BiomeAffinity.Aurorafield: return new Color(0.91f, 0.86f, 0.98f, 1f);
            case BiomeAffinity.EdenDay: return new Color(0.97f, 0.86f, 0.86f, 1f);
            case BiomeAffinity.EdenNight: return new Color(0.86f, 0.84f, 0.95f, 1f);
            case BiomeAffinity.MothhavenDay: return new Color(0.93f, 0.92f, 0.80f, 1f);
            case BiomeAffinity.MothhavenNight: return new Color(0.80f, 0.93f, 0.95f, 1f);
            case BiomeAffinity.StarwellDay: return new Color(0.80f, 0.94f, 0.90f, 1f);
            case BiomeAffinity.StarwellNight: return new Color(0.84f, 0.85f, 0.97f, 1f);
            default: return LumiWorldUITheme.Window;
        }
    }

    private static ShopTab ClassifyShopCard(CardData card)
    {
        if (card == null) return ShopTab.Nature;
        if (card.cardType == CardType.Creature || card.animalSpeciesData != null) return ShopTab.Creatures;
        if (card.cardType == CardType.Building || card.IsSettlementCard()) return ShopTab.Buildings;
        if (card.IsRestoreCard() || card.IsRiverCard() || card.IsTileTransformCard() || card.cardType == CardType.Special ||
            card.IsBreedingCatalyst() || card.IsWindSweep() || card.IsThermalWarmth() || card.IsDivineRevival() ||
            string.Equals(card.cardID, "Rain", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(card.cardID, "River", StringComparison.OrdinalIgnoreCase))
        {
            return ShopTab.Special;
        }
        return ShopTab.Nature;
    }

    private Color TypeColor(CardType type)
    {
        switch (type)
        {
            case CardType.Creature: return new Color(0.78f, 0.56f, 0.34f, 1f);
            case CardType.Terrain: return LumiWorldUITheme.Success;
            case CardType.Building: return new Color(0.45f, 0.54f, 0.66f, 1f);
            default: return new Color(0.55f, 0.48f, 0.72f, 1f);
        }
    }

    private static string Initials(string name)
    {
        string initials = string.Empty;
        foreach (string word in name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            initials += char.ToUpperInvariant(word[0]);
            if (initials.Length == 2) break;
        }
        return initials.Length > 0 ? initials : "?";
    }

    private static string FormatNumber(int value)
    {
        return value.ToString("#,0", CultureInfo.InvariantCulture);
    }
}
