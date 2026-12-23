using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Cửa hàng thẻ: mua thẻ bằng Coins, thẻ mua xong vào thẳng bài trên tay (giống thẻ thưởng).
/// Sở hữu thẻ và đặt thẻ là hai khoản riêng (Capstone 1 FR-2.4): shopPrice trả một lần lúc mua,
/// placementFee trả mỗi lần đặt thẻ lên bản đồ.
/// Danh sách thẻ lấy từ các asset ShopCatalog trong thư mục Resources (Assets/Data/Resources/Shop).
/// </summary>
public static class CardShop
{
    private static List<CardData> cards;
    private static Dictionary<string, int> testPrices;

    public static bool IsAvailable(CardData card)
    {
        if (card == null || WorldLaunch.IsVisit) return false;
        var islands = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
        if (card.sharedAcrossUnlockedIslands)
        {
            return true;
        }
        if (card.IsSharedRainCard())
        {
            if (islands == null || islands.Catalog == null || islands.Catalog.islands == null)
                return true;

            for (int i = 0; i < islands.Catalog.islands.Count; i++)
            {
                var island = islands.Catalog.islands[i];
                if (island != null && island.allowsRain && islands.IsUnlocked(island.id))
                    return true;
            }
            return false;
        }
        string islandId = string.IsNullOrEmpty(card.islandId) ? "starter" : card.islandId;
        return islandId == "starter" || (islands != null && islands.IsUnlocked(islandId));
    }

    public static int GetUnlockedIslandCount()
    {
        var islands = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
        if (islands == null || islands.Catalog == null || islands.Catalog.islands == null || islands.Catalog.islands.Count == 0)
            return 1;

        int count = 0;
        for (int i = 0; i < islands.Catalog.islands.Count; i++)
        {
            var island = islands.Catalog.islands[i];
            if (island == null) continue;
            if (island.id == "starter" || islands.IsUnlocked(island.id))
                count++;
        }
        return Mathf.Max(1, count);
    }

    public static int GetRemainingPerIslandShopAllowance(CardData card)
    {
        if (card == null || !card.onePerIsland) return int.MaxValue;
        int unlocked = GetUnlockedIslandCount();
        int held = CardDeskController.Instance != null ? CardDeskController.Instance.GetHeldCount(card.cardID) : 0;
        int built = card.IsSettlementCard() && SettlementClusterManager.Instance != null
            ? SettlementClusterManager.Instance.CountBuildingClustersOfType(card.GetBuildingTypeId())
            : 0;
        return Mathf.Max(0, unlocked - held - built);
    }

    /// <summary>
    /// Các thẻ đang bán (đã có giá), xếp theo loại thẻ rồi tới tên giống bài trên tay.
    /// </summary>
    public static IReadOnlyList<CardData> Cards
    {
        get
        {
            if (cards == null) Load();
            return cards;
        }
    }

    public const int CoinsPerGemRate = 6;
    public const float CoinEscalatingStepRate = 0.15f;
    public const float GemEscalatingStepRate = 0.25f;
    public const float MaxCoinPriceMultiplier = 2f;
    public const float MaxGemPriceMultiplier = 2.5f;
    public const int DefaultEpicGemPrice = 50;
    public const int DefaultLegendGemPrice = 110;

    public static bool IsGemCard(CardData card)
    {
        if (card == null) return false;
        if (card.gemPrice > 0) return true;
        return card.cardType == CardType.Creature && card.rarity != CardRarity.Common;
    }

    private static int GetPurchaseCount(CardData card)
    {
        if (card == null || EconomySaveSystem.Instance == null) return 0;
        return EconomySaveSystem.Instance.GetShopPurchaseCount(card.EffectiveCardId);
    }

    private static int GetBaseCoinPrice(CardData card)
    {
        if (card == null) return 0;
        if (cards == null) Load();
        if (IsGemCard(card)) return 0;
        return testPrices.TryGetValue(CardKey(card), out int temporaryPrice)
            ? temporaryPrice
            : Mathf.Max(0, card.shopPrice);
    }

    private static int GetBaseGemPrice(CardData card)
    {
        if (card == null) return 0;
        if (card.gemPrice > 0) return card.gemPrice;
        if (card.cardType == CardType.Creature)
        {
            if (card.rarity == CardRarity.Legend) return DefaultLegendGemPrice;
            if (card.rarity == CardRarity.Epic) return DefaultEpicGemPrice;
        }
        if (card.shopGemPrice > 0) return card.shopGemPrice;
        int coinPrice = GetBaseCoinPrice(card);
        return coinPrice > 0 ? Mathf.Max(1, Mathf.CeilToInt(coinPrice / (float)CoinsPerGemRate)) : 0;
    }

    private static int ScaleEscalatingPrice(int basePrice, int purchaseIndex, float stepRate, float maxMultiplier)
    {
        if (basePrice <= 0) return 0;
        float mult = Mathf.Min(maxMultiplier, 1f + stepRate * Mathf.Max(0, purchaseIndex));
        return Mathf.Max(1, Mathf.RoundToInt(basePrice * mult));
    }

    public static int GetPrice(CardData card)
    {
        if (card == null || IsGemCard(card)) return 0;
        return ScaleEscalatingPrice(GetBaseCoinPrice(card), GetPurchaseCount(card), CoinEscalatingStepRate, MaxCoinPriceMultiplier);
    }

    public static int GetGemPrice(CardData card)
    {
        if (card == null) return 0;
        return ScaleEscalatingPrice(GetBaseGemPrice(card), GetPurchaseCount(card), GemEscalatingStepRate, MaxGemPriceMultiplier);
    }

    /// <summary>
    /// Số Coins cần để mua thẻ (lũy tiến +15%/lần, trần 2x).
    /// </summary>
    public static int GetRequiredCoins(CardData card, int quantity = 1)
    {
        quantity = Mathf.Max(1, quantity);
        if (card == null || IsGemCard(card)) return 0;
        int basePrice = GetBaseCoinPrice(card);
        if (basePrice <= 0) return 0;
        int start = GetPurchaseCount(card);
        int total = 0;
        for (int i = 0; i < quantity; i++)
            total += ScaleEscalatingPrice(basePrice, start + i, CoinEscalatingStepRate, MaxCoinPriceMultiplier);
        return total;
    }

    /// <summary>
    /// Số Gems cần để mua thẻ (lũy tiến +25%/lần, trần 2.5x).
    /// </summary>
    public static int GetRequiredGems(CardData card, int quantity = 1)
    {
        quantity = Mathf.Max(1, quantity);
        if (card == null) return 0;
        int baseGems = GetBaseGemPrice(card);
        if (baseGems <= 0) return 0;
        int start = GetPurchaseCount(card);
        int total = 0;
        for (int i = 0; i < quantity; i++)
            total += ScaleEscalatingPrice(baseGems, start + i, GemEscalatingStepRate, MaxGemPriceMultiplier);
        return total;
    }

    public static bool HasEverOwnedCreature(CardData card)
    {
        if (card == null || card.cardType != CardType.Creature) return true;
        if (card.unlockInShopByDefault) return true;
        string id = card.EffectiveCardId;
        if (string.IsNullOrEmpty(id)) return false;

        if (EconomySaveSystem.Instance != null && EconomySaveSystem.Instance.IsCreatureDiscovered(id))
            return true;

        if (CardDeskController.Instance != null && CardDeskController.Instance.GetHeldCount(id) > 0)
            return true;

        // Chống soft-lock mọi đảo (Starter / Wet / Ember Dune / Frost): thú Basic Common tự mở mua trong Shop
        // ngay khi người chơi đã dựng được ít nhất 1 biome >= 3 hex đúng môi trường sống chính (primaryAffinity).
        // Thú Hybrid / Epic / Legend vẫn khóa "Discover first" (mở qua lai tạo hoặc Gacha Capstone).
        if (card.rarity == CardRarity.Common &&
            !BreedingManager.IsNewHybridKey(id) &&
            card.animalSpeciesData != null &&
            LumiWorld.Acs.HabitatRuntimeManager.TryGetActive(out var habMgr) &&
            habMgr.Catalog != null &&
            habMgr.Catalog.speciesRegistry != null &&
            habMgr.Catalog.speciesRegistry.TryGetActiveBySpeciesId(card.animalSpeciesData.speciesID, out var speciesEntry) &&
            speciesEntry != null &&
            speciesEntry.primaryAffinity != LumiWorld.Acs.BiomeAffinity.None)
        {
            foreach (var h in habMgr.Habitats)
            {
                if (h != null && h.affinity == speciesEntry.primaryAffinity && h.HexCount >= 3)
                    return true;
            }
        }

        return false;
    }

    private static bool CanPurchaseCardBase(CardData card, int quantity)
    {
        if (!IsAvailable(card) || CardDeskController.Instance == null)
            return false;
        if (card.cardType == CardType.Creature && !HasEverOwnedCreature(card))
            return false;
        if (card.reusable && !(quantity == 1 && CardDeskController.Instance.GetHeldCount(card.cardID) == 0))
            return false;
        if (card.onePerIsland && quantity > GetRemainingPerIslandShopAllowance(card))
            return false;
        return true;
    }

    /// <summary>
    /// Mua được khi thẻ có giá Coins, màn chơi có bài trên tay và đủ Coins trả giá mua thẻ.
    /// </summary>
    public static bool CanBuy(CardData card, int quantity = 1)
    {
        return !IsGemCard(card) &&
               CanPurchaseCardBase(card, quantity) &&
               GetPrice(card) > 0 &&
               CurrencyWallet.Instance.CanAfford(GetRequiredCoins(card, quantity));
    }

    /// <summary>
    /// Mua được bằng Gems khi đủ điều kiện sở hữu và số dư Gem đủ trả.
    /// </summary>
    public static bool CanBuyWithGems(CardData card, int quantity = 1)
    {
        return CanPurchaseCardBase(card, quantity) &&
               GetGemPrice(card) > 0 &&
               GemWallet.CanAfford(GetRequiredGems(card, quantity));
    }

    /// <summary>
    /// Mua thẻ chỉ bán bằng Gem (trừ Gem qua server trước khi cộng thẻ vào tay).
    /// </summary>
    public static void BuyWithGems(CardData card, int quantity, Action<bool, string> onDone)
    {
        quantity = Mathf.Max(1, quantity);
        if (!IsGemCard(card) || !CanBuyWithGems(card, quantity))
        {
            onDone?.Invoke(false, "Not enough Gems to buy this card!");
            return;
        }

        CardDeskController hand = CardDeskController.Instance;
        if (hand == null)
        {
            onDone?.Invoke(false, "Hand is not ready yet.");
            return;
        }

        int totalGems = GetRequiredGems(card, quantity);
        string reason = card.IsBreedingCatalyst() ? "lab_catalyst" : "shop_gem_card";
        GemWallet.Spend(totalGems, reason, (ok, message) =>
        {
            if (!ok)
            {
                onDone?.Invoke(false, string.IsNullOrEmpty(message) ? "Not enough Gems to buy this card!" : message);
                return;
            }
            for (int i = 0; i < quantity; i++)
            {
                hand.AddRewardCard(card);
            }
            EconomySaveSystem.Instance?.RecordShopPurchase(card.EffectiveCardId, quantity);
            Debug.Log($"<color=#A78BFA>💎 [LumiWorld Cửa hàng] Đã mua {quantity} lá {CardName(card)}, tổng {totalGems} Gems.</color>");
            onDone?.Invoke(true, string.Empty);
        });
    }

    /// <summary>
    /// Mua thẻ theo số lượng: trừ tổng giá thẻ rồi thêm thẻ vào bài trên tay. Không đủ Coins thì không làm gì và trả về false.
    /// </summary>
    public static bool TryBuy(CardData card, int quantity = 1)
    {
        quantity = Mathf.Max(1, quantity);
        if (!CanBuy(card, quantity)) return false;
        int totalCost = GetRequiredCoins(card, quantity);
        if (totalCost <= 0) return false;

        CardDeskController hand = CardDeskController.Instance;
        if (hand == null)
        {
            Debug.LogWarning("[LumiWorld Cửa hàng] Màn này chưa có bài trên tay (CardDeskController) nên chưa mua được thẻ.");
            return false;
        }

        CurrencyWallet wallet = CurrencyWallet.Instance;
        if (!wallet.CanAfford(totalCost) || !wallet.TrySpend(totalCost, CoinReason.CardPurchase)) return false;

        for (int i = 0; i < quantity; i++)
        {
            hand.AddRewardCard(card);
        }
        EconomySaveSystem.Instance?.RecordShopPurchase(card.EffectiveCardId, quantity);
        Debug.Log($"<color=#A78BFA>🛒 [LumiWorld Cửa hàng] Đã mua {quantity} lá {CardName(card)}, tổng {totalCost} Coins.</color>");
        return true;
    }

    /// <summary>
    /// Mua thẻ bằng Gem (trừ Gem qua server trước rồi mới thêm thẻ vào tay).
    /// </summary>
    public static void TryBuyWithGems(CardData card, int quantity, Action<bool, string> onComplete)
    {
        quantity = Mathf.Max(1, quantity);
        if (!CanPurchaseCardBase(card, quantity))
        {
            onComplete?.Invoke(false, "This card cannot be purchased right now.");
            return;
        }

        int totalGems = GetRequiredGems(card, quantity);
        if (totalGems <= 0)
        {
            onComplete?.Invoke(false, "Gem price is not configured for this card.");
            return;
        }

        if (!GemWallet.CanAfford(totalGems))
        {
            string msg = GemWallet.Balance < 0
                ? "Gems are not loaded yet. Check your connection."
                : $"Not enough Gems! Need {totalGems} Gems.";
            onComplete?.Invoke(false, msg);
            return;
        }

        string reason = card.IsBreedingCatalyst() ? "lab_catalyst" : "card_shop_purchase";
        GemWallet.Spend(totalGems, reason, (ok, message) =>
        {
            if (!ok)
            {
                onComplete?.Invoke(false, string.IsNullOrEmpty(message) ? "Not enough Gems to buy this card!" : message);
                return;
            }

            CardDeskController hand = CardDeskController.Instance;
            if (hand == null)
            {
                Debug.LogWarning("[LumiWorld Cửa hàng] Màn này chưa có bài trên tay (CardDeskController) sau khi trừ Gem.");
                onComplete?.Invoke(false, "Hand is unavailable.");
                return;
            }

            for (int i = 0; i < quantity; i++)
            {
                hand.AddRewardCard(card);
            }
            EconomySaveSystem.Instance?.RecordShopPurchase(card.EffectiveCardId, quantity);
            Debug.Log($"<color=#A78BFA>💎 [LumiWorld Cửa hàng] Đã mua {quantity} lá {CardName(card)}, tổng {totalGems} Gems.</color>");
            onComplete?.Invoke(true, null);
        });
    }

    /// <summary>
    /// Số lá của từng loại thẻ đang có trên tay, theo CardKey. Bài cùng loại được gộp thành một chồng có số lượng.
    /// </summary>
    public static Dictionary<string, int> CountHand()
    {
        Dictionary<string, int> counts = new Dictionary<string, int>();
        var hand = CardDeskController.Instance;
        if (hand == null) return counts;
        foreach (var slot in hand.GetHeldCards())
        {
            counts[CardKey(slot.Key)] = slot.Value;
        }
        return counts;
    }

    /// <summary>
    /// Khóa gộp bài giống CardDeskController: ưu tiên cardID, trống thì dùng tên thẻ.
    /// </summary>
    public static string CardKey(CardData card)
    {
        if (card == null) return string.Empty;
        if (!string.IsNullOrEmpty(card.cardID)) return card.cardID;
        return card.cardName ?? string.Empty;
    }

    public static string CardName(CardData card)
    {
        if (card == null) return string.Empty;
        string raw = !string.IsNullOrEmpty(card.cardName) ? card.cardName : (!string.IsNullOrEmpty(card.cardID) ? card.cardID : card.name);
        return TranslateToEnglish(raw, card.name);
    }

    public static string TranslateToEnglish(string name, string fallbackAsset = "")
    {
        if (string.IsNullOrEmpty(name)) return fallbackAsset ?? string.Empty;
        string key = name.Trim().ToLowerInvariant();

        if (key.Contains("bò lông dài") || key.Contains("bolongdai") || key.Contains("highland")) return "Highland Cow";
        if (key.Contains("chim công") || key.Contains("chimcong") || key.Contains("peacock")) return "Peacock";
        if (key.Contains("châu chấu") || key.Contains("chauchau") || key.Contains("grasshopper")) return "Grasshopper";
        if (key.Contains("chó hoa") || key.Contains("chohoa") || key.Contains("flowerdog")) return "Flower Dog";
        if (key.Contains("nai rừng") || key.Contains("nai") || key.Contains("deer")) return "Forest Deer";
        if (key.Contains("sâu bướm") || key.Contains("saubuom") || key.Contains("caterpillar")) return "Caterpillar";
        if (key.Contains("sóc bay") || key.Contains("socbay") || key.Contains("flyingsquirrel")) return "Flying Squirrel";
        if (key.Contains("bò cỏ") || key.Contains("bo") || key.Contains("cow")) return "Meadow Cow";
        if (key.Contains("chuồn chuồn") || key.Contains("chuonchuon") || key.Contains("dragonfly")) return "Dragonfly";
        if (key.Contains("rái cá") || key.Contains("raica") || key.Contains("otter")) return "River Otter";
        if (key.Contains("ếch hoa") || key.Contains("echhoa") || key.Contains("blossomfrog")) return "Blossom Frog";
        if (key.Contains("cáo cỏ") || key.Contains("caoco") || key.Contains("grassfox")) return "Grass Fox";
        if (key.Contains("cáo đỏ") || key.Contains("cao") || key.Contains("fox")) return "Red Fox";
        if (key.Contains("cá nóc") || key.Contains("canoc") || key.Contains("puffer")) return "Pufferfish";
        if (key.Contains("vẹt 7 màu") || key.Contains("chimvet") || key.Contains("parrot")) return "Rainbow Parrot";
        if (key.Contains("thiên nga") || key.Contains("thiennga") || key.Contains("lotusswan") || key.Contains("lotelle") || key.Contains("swan")) return "Lotelle";
        if (key.Contains("echduoica") || key.Contains("mudskipper") || key.Contains("reedle")) return "Reedle";
        if (key.Contains("cua rêu") || key.Contains("cuareu") || key.Contains("mossycrab") || key.Contains("craggle")) return "Craggle";
        if (key.Contains("capybara")) return "Pebbara";
        if (key.Contains("rainleaf")) return "Rainleaf";
        if (key.Contains("mưa") || key == "rain") return "Rain";
        if (key.Contains("cháy rừng") || key.Contains("hoa hoan") || key.Contains("forest fire")) return "Forest Fire";
        if (key.Contains("lốc xoáy") || key.Contains("loc xoay") || key.Contains("cyclone")) return "Cyclone";
        if (key.Contains("hạn hán") || key.Contains("han han") || key.Contains("drought")) return "Drought";
        if (key.Contains("đất cằn") || key.Contains("dat can") || key.Contains("barren")) return "Barren Land";
        if (key.Contains("chướng ngại") || key.Contains("chuong ngai") || key.Contains("obstacle")) return "Obstacle";
        if (key.Contains("leafwood")) return "Leafwood";
        if (key.Contains("bloomfield")) return "Bloomfield";
        if (key.Contains("windheath")) return "Windheath";
        if (key.Contains("reedmarsh")) return "Reedmarsh";
        if (key.Contains("lilywater")) return "Lilywater";
        if (key.Contains("streamstone")) return "Streamstone";
        if (key.Contains("làng trung cổ") || key.Contains("lang trung co") || key.Contains("medieval") || key.Contains("granary")) return BuildingRules.GranaryPostDisplayName;
        if (key.Contains("breeding_tower") || key.Contains("breeding tower") || key.Contains("arcane tower")) return BuildingRules.BreedingTowerDisplayName;
        if (key.Contains("đồng cỏ") || key.Contains("dong co")) return "Meadows";

        return name;
    }

    // Khi tắt Domain Reload lúc vào Play Mode, biến static không tự xóa: nạp lại danh sách mỗi lần chạy
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        cards = null;
        testPrices = null;
    }

    private static void Load()
    {
        cards = new List<CardData>();
        testPrices = new Dictionary<string, int>();
        HashSet<string> seenKeys = new HashSet<string>();
        List<string> unpriced = new List<string>();

        foreach (ShopCatalog catalog in Resources.LoadAll<ShopCatalog>(string.Empty))
        {
            List<CardData> offeredCards = catalog.useTestCardList ? catalog.testCards : catalog.cards;
            if (offeredCards == null) continue;

            foreach (CardData card in offeredCards)
            {
                if (card == null || !seenKeys.Add(CardKey(card))) continue;

                int price = card.gemPrice > 0 ? card.gemPrice : Mathf.Max(0, card.shopPrice);
                if (price <= 0 && catalog.useTestCardList)
                {
                    price = Mathf.Max(1, catalog.unpricedTestCardPrice);
                    testPrices[CardKey(card)] = price;
                }
                if (price <= 0)
                {
                    unpriced.Add(CardName(card));
                    continue;
                }
                cards.Add(card);
            }
        }

        cards.Sort(CompareCards);

        if (unpriced.Count > 0)
        {
            Debug.LogWarning($"[LumiWorld Cửa hàng] Thẻ chưa có giá (shopPrice = 0) nên chưa bán: {string.Join(", ", unpriced)}.");
        }

        if (cards.Count == 0)
        {
            Debug.LogWarning("[LumiWorld Cửa hàng] Chưa có thẻ nào để bán. Thêm thẻ vào ShopCatalog trong Assets/Data/Resources/Shop.");
        }
    }

    // Cùng thứ tự với bài trên tay: loại thẻ, rồi tên, rồi cardID
    private static int CompareCards(CardData left, CardData right)
    {
        int typeComparison = left.cardType.CompareTo(right.cardType);
        if (typeComparison != 0) return typeComparison;

        int nameComparison = string.Compare(left.cardName, right.cardName, StringComparison.OrdinalIgnoreCase);
        if (nameComparison != 0) return nameComparison;

        return string.Compare(left.cardID, right.cardID, StringComparison.OrdinalIgnoreCase);
    }
}
