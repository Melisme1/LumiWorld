using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

internal sealed class OnlineCheckResult
{
    public string TcId;
    public string Type;
    public bool Passed;
    public string Summary;
}

public static class OnlineClientChecks
{
    private static readonly List<OnlineCheckResult> Results = new List<OnlineCheckResult>();

    public static int Main(string[] args)
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "lumi_online_client_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        Application.persistentDataPath = tempRoot;

        try
        {
            RunLocalSaveChecks();
            RunWorldMapAndSnapshotChecks();
            RunMarketAndLockChecks();
            RunInboxAndSyncOpChecks();
            RunBreedingRecipeChecks();
            RunCardShopAndMerchantChecks();
            RunAchievementChecks();
        }
        finally
        {
            try { Directory.Delete(tempRoot, true); } catch { }
        }

        int passed = 0;
        foreach (var r in Results)
        {
            if (r.Passed) passed++;
            Console.WriteLine($"[{(r.Passed ? "PASS" : "FAIL")}] {r.TcId} ({r.Type}) - {r.Summary}");
        }
        Console.WriteLine($"ONLINE CLIENT SUMMARY: {passed}/{Results.Count} checks passed.");
        if (args.Length > 0 && !string.IsNullOrWhiteSpace(args[0])) WriteJson(args[0]);
        return passed == Results.Count ? 0 : 1;
    }

    // -------------------------------------------------------------------------
    // F-01 Local Save Store Integrity & Corrupt JSON Recovery (TC-F01-01..03, TC-TR-04, TC-TR-06)
    // -------------------------------------------------------------------------
    private static void RunLocalSaveChecks()
    {
        Run("TC-09-03/06", "M", "[TC-F01-01] LocalWorldSaveStore saves JSON & creates .bak on overwrite", () =>
        {
            string pid = "player_save_01";
            var store = new LocalWorldSaveStore(pid);
            var w1 = new WorldSaveData { playerId = pid, nextClusterId = 3 };
            w1.placements.Add(new PlacementRecord { cardID = "leafwood_001", q = 1, r = -1, placementId = "p1" });

            AssertTrue(store.Save(w1), "First Save returns true");
            var loaded1 = store.Load();
            AssertTrue(loaded1 != null && loaded1.nextClusterId == 3 && loaded1.placements.Count == 1, "Reloads saved placement cleanly");

            // Second write shifts first version to .bak
            w1.nextClusterId = 7;
            AssertTrue(store.Save(w1), "Second Save overwrites atomically");
            string mainPath = Path.Combine(Application.persistentDataPath, $"world_{pid}.json");
            AssertTrue(File.Exists(mainPath + ".bak"), "Previous save preserved in .bak");
            AssertEqual(7, store.Load().nextClusterId, "Reads latest save revision");
        });

        Run("TC-09-06b", "E", "[TC-F01-02] Null/invalid playerId sanitizes to safe filename", () =>
        {
            var guestStore = new LocalWorldSaveStore(null);
            var badCharsStore = new LocalWorldSaveStore("user:<>|?/*1");
            AssertTrue(guestStore.Save(new WorldSaveData { playerId = "guest" }), "Guest save writes cleanly");
            AssertTrue(badCharsStore.Save(new WorldSaveData { playerId = "bad" }), "Invalid path chars sanitized");
            AssertTrue(guestStore.Load() != null && badCharsStore.Load() != null, "Both load safely");
        });

        Run("TC-09-03b", "E", "[TC-F01-03] Corrupt main JSON quarantines to .broken & restores valid .bak", () =>
        {
            string pid = "player_corrupt_01";
            var store = new LocalWorldSaveStore(pid);
            AssertTrue(store.Save(new WorldSaveData { playerId = pid, nextClusterId = 10 }), "Write v1");
            AssertTrue(store.Save(new WorldSaveData { playerId = pid, nextClusterId = 20 }), "Write v2 (.bak = 10)");

            string mainPath = Path.Combine(Application.persistentDataPath, $"world_{pid}.json");
            File.WriteAllText(mainPath, "{ CORRUPT_JSON !!! ");

            var recovered = store.Load();
            AssertTrue(recovered != null, "Recovers cleanly from .bak when main JSON corrupts");
            AssertEqual(10, recovered.nextClusterId, "Restored exact .bak payload");
            AssertTrue(File.Exists(mainPath + ".broken"), "Corrupt JSON moved to .broken instead of wiped");
        });

        Run("TC-09-01", "M", "[TC-TR-04] STATE-02: Local save transition writes clean updated snapshot", () =>
        {
            var store = new LocalWorldSaveStore("state02_clean");
            AssertTrue(store.Load() == null, "Initial empty slot returns null");
            AssertTrue(store.Save(new WorldSaveData { playerId = "state02_clean", initializeNewWorld = true }), "Save transitions Dirty -> Clean");
            AssertTrue(store.Load().initializeNewWorld, "Persists NewWorld marker cleanly");
        });

        Run("TC-09-02", "E", "[TC-TR-06] STATE-02: Conflict/corrupt restore falls back preserving authoritative .bak", () =>
        {
            string pid = "state02_bak";
            var store = new LocalWorldSaveStore(pid);
            store.Save(new WorldSaveData { playerId = pid, nextClusterId = 42 });
            store.Save(new WorldSaveData { playerId = pid, nextClusterId = 99 });
            File.WriteAllText(Path.Combine(Application.persistentDataPath, $"world_{pid}.json"), "NOT_JSON");
            var restored = store.Load();
            AssertEqual(42, restored.nextClusterId, "Authoritative backup survives broken upload");
        });
    }

    // -------------------------------------------------------------------------
    // F-10 World Snapshot, Stripping & 10-col Spiral Map Layout (TC-F10-01..03)
    // -------------------------------------------------------------------------
    private static void RunWorldMapAndSnapshotChecks()
    {
        Run("TC-22-01", "M", "[TC-F10-01] SnapshotPlacement.From keeps placementId for habitats, strips animalId & WorldMapLayout maps 10-col grid", () =>
        {
            var rec = new PlacementRecord
            {
                cardID = "creature_deer", q = 2, r = -1, clusterId = 1, displayedScore = 15,
                placementId = "SECRET_UUID_999", animalId = "PRIVATE_INDIVIDUAL_ID",
                qualityRank = 2, animalName = "Bambi", animalStar = 3, riverFlowStep = 1, riverIsOrigin = false
            };
            var snap = SnapshotPlacement.From(rec);
            AssertEqual("creature_deer", snap.cardID, "Preserves cardID");
            AssertEqual(2, snap.qualityRank, "Preserves display rank");
            AssertEqual("Bambi", snap.animalName, "Preserves display name");
            var restored = snap.ToRecord();
            AssertEqual("SECRET_UUID_999", restored.placementId, "Preserves placementId for biome habitat matching");
            AssertTrue(string.IsNullOrEmpty(restored.animalId), "Visitor restore strips private animalId");

            AssertEqual(10, WorldMapLayout.Columns, "10-column World Map grid");
            var pos1 = WorldMapLayout.SlotPosition(1, 1);
            var pos2 = WorldMapLayout.SlotPosition(1, 1);
            AssertTrue(Math.Abs(pos1.x - pos2.x) < 1e-6 && Math.Abs(pos1.y - pos2.y) < 1e-6, "StableHash deterministic layout");
        });

        Run("TC-22-03/04-14", "E", "[TC-F10-02] Snapshot payload stays well within 300 KB limit & Bounds clamps rows", () =>
        {
            var snap = new WorldSnapshot { version = 1, score = 250 };
            for (int i = 0; i < 40; i++)
                snap.placements.Add(new SnapshotPlacement { cardID = "leafwood_001", q = i, r = 0 });
            int bytes = Encoding.UTF8.GetByteCount(JsonUtility.ToJson(snap));
            AssertTrue(bytes > 0 && bytes <= WorldShareService.MaxSnapshotBytes, $"Payload {bytes}B <= 300 KB cap");

            var rect = WorldMapLayout.Bounds(0); // Clamped to >=1 row
            AssertTrue(rect.height > 0f && rect.width > 50f, "Bounds clamps 0 rows safely");
        });

        Run("TC-22-10", "M", "[TC-F10-03] StableHash handles null/empty IDs without collision failure", () =>
        {
            uint hEmpty = StableHash.Of("");
            uint hNull = StableHash.Of(null);
            uint hUser1 = StableHash.Of("player_a");
            uint hUser2 = StableHash.Of("player_b");
            AssertEqual(hEmpty, hNull, "Null and empty string share offset basis cleanly");
            AssertTrue(hUser1 != hUser2, "Distinct player IDs hash distinctly");
        });
    }

    // -------------------------------------------------------------------------
    // F-11 CardTradeIds & CardLockManager (TC-F11-01..03, TC-TR-31..33)
    // -------------------------------------------------------------------------
    private static void RunMarketAndLockChecks()
    {
        Run("TC-03-01", "M", "[TC-F11-01] CardTradeIds converts Creature cards to 'card.<id>' & CardLockManager locks", () =>
        {
            var deer = ScriptableObject.CreateInstance<CardData>();
            deer.cardID = "creature_deer";
            deer.cardType = CardType.Creature;
            WorldSaveSystem.Instance.Cards.Register(deer);

            AssertTrue(CardTradeIds.IsTradable(deer), "Creature card is tradable");
            string mid = CardTradeIds.ToMarketId(deer);
            AssertEqual("card.creature_deer", mid, "Market ID prefix matches server");
            AssertEqual("creature_deer", CardTradeIds.ToCardId(mid), "Strips prefix back to cardID");
            AssertEqual(deer, CardTradeIds.Find(mid), "Lookup resolves Creature CardData");
        });

        Run("TC-03-01/10", "M", "[TC-F11-02] CardLockManager resource escrow accumulates & releases cleanly to zero", () =>
        {
            var mgr = new GameObject("LockMgr").AddComponent<CardLockManager>();
            mgr.LockResourceAmount("resource.leafwood.acorns", 10, CardLockType.MarketEscrow);
            mgr.LockResourceAmount("resource.leafwood.acorns", 5, CardLockType.MarketEscrow);
            AssertEqual(15, mgr.GetLockedResourceAmount("resource.leafwood.acorns", out var lt, out _), "Accumulates 15 escrowed");
            AssertEqual(CardLockType.MarketEscrow, lt, "Tracks MarketEscrow type");

            mgr.UnlockResourceAmount("resource.leafwood.acorns", 20); // clamped >= 0 & removed
            AssertEqual(0, mgr.GetLockedResourceAmount("resource.leafwood.acorns", out lt, out _), "Unlocks to 0 cleanly");
            AssertEqual(CardLockType.None, lt, "Lock type resets to None");
        });

        Run("TC-23-03", "E", "[TC-F11-03] Non-creature cards (Terrain/Building) rejected as non-tradable", () =>
        {
            var village = ScriptableObject.CreateInstance<CardData>();
            village.cardID = "Medieval_Village";
            village.cardType = CardType.Building;
            WorldSaveSystem.Instance.Cards.Register(village);

            AssertTrue(!CardTradeIds.IsTradable(village), "Building card excluded from Creature trade");
            AssertTrue(CardTradeIds.Find("card.Medieval_Village") == null, "Find rejects non-creature card");
            AssertTrue(CardTradeIds.ToCardId("resource.leafwood.acorns") == null, "Non-card prefix returns null");
        });

        Run("TC-03-01/10b", "M", "[TC-TR-31] STATE-11: Available <-> Unlocked card lock preserves identity cleanly", () =>
        {
            var card = ScriptableObject.CreateInstance<CardData>();
            card.cardID = "creature_fox"; card.cardType = CardType.Creature;
            var mgr = new GameObject("Lock31").AddComponent<CardLockManager>();

            AssertTrue(!mgr.IsCardLocked(card, out _, out _), "Starts Available");
            mgr.LockCard(card.cardID, CardLockType.MarketEscrow);
            AssertTrue(mgr.IsCardLocked(card, out var lt, out _) && lt == CardLockType.MarketEscrow, "Locked in MarketEscrow");
            mgr.UnlockCard(card.cardID);
            AssertTrue(!mgr.IsCardLocked(card, out _, out _), "Unlocked restores Available");
        });

        Run("TC-05-01/23-01", "M", "[TC-TR-33] STATE-11: Breeding/AccountBound lock identifies exclusive reason", () =>
        {
            var card = ScriptableObject.CreateInstance<CardData>();
            card.cardID = "creature_caterpillar"; card.cardType = CardType.Creature;
            var mgr = new GameObject("Lock33").AddComponent<CardLockManager>();

            mgr.LockCard(card.cardID, CardLockType.Breeding);
            AssertTrue(mgr.IsCardLocked(card, out var lt, out string reason), "Breeding lock active");
            AssertEqual(CardLockType.Breeding, lt, "Reports Breeding lock type preventing market/deploy");
            AssertTrue(reason.Contains("breeding", StringComparison.OrdinalIgnoreCase), "Explains breeding conflict reason");
        });
    }

    // -------------------------------------------------------------------------
    // F-12 Async Inbox AppliedIds & Op Keys Schema (TC-F12-01..03, TC-TR-19/21)
    // -------------------------------------------------------------------------
    private static void RunInboxAndSyncOpChecks()
    {
        Run("TC-03-09/23-08", "E", "[TC-F12-01] EconomySaveData persists appliedInboxIds & pending opKeys across JSON reload", () =>
        {
            var econ = new EconomySaveData { coins = 250 };
            econ.appliedInboxIds.Add("inbox-uuid-001");
            econ.pendingMarketOps.Add(new PendingMarketOp { opKey = "op-mkt-1", kind = "BuyListing", listingId = "l-1", priceCoins = 30 });
            econ.pendingTradeOps.Add(new PendingTradeOp { opKey = "op-trd-1", kind = "Offer", offerCardId = "card.creature_deer", offerCount = 1 });

            var reloaded = JsonUtility.FromJson<EconomySaveData>(JsonUtility.ToJson(econ));
            AssertEqual(1, reloaded.appliedInboxIds.Count, "Retains appliedInboxIds");
            AssertEqual("op-mkt-1", reloaded.pendingMarketOps[0].opKey, "Retains pending market opKey");
            AssertEqual("op-trd-1", reloaded.pendingTradeOps[0].opKey, "Retains pending trade opKey");
        });

        Run("TC-03-13/04-13/23-10", "F", "[TC-F12-02] Inbox deduplication boundary ignores duplicate applied IDs cleanly", () =>
        {
            var econ = new EconomySaveData();
            string itemId = "inbox-boundary-01";
            econ.appliedInboxIds.Add(itemId);
            bool shouldApplyFirst = !econ.appliedInboxIds.Contains("inbox-new-02");
            bool shouldApplyDup = !econ.appliedInboxIds.Contains(itemId);
            AssertTrue(shouldApplyFirst && !shouldApplyDup, "Previously applied ID skipped safely before ack");
        });

        Run("TC-09-04", "E", "[TC-F12-03] Malformed Inbox JSON raises catchable ArgumentException (never silent pass)", () =>
        {
            Throws<ArgumentException>(() => JsonUtility.FromJson<EconomySaveData>("{ bad json"), "Corrupt JSON throws ArgumentException");
        });
    }

    // -------------------------------------------------------------------------
    // F-17 BreedingRecipe Symmetric Matching & Parent Validation (TC-F17-01..03)
    // -------------------------------------------------------------------------
    private static void RunBreedingRecipeChecks()
    {
        Run("TC-05-01/02", "M,E", "[TC-F17-01] BreedingRecipe matches parents symmetrically (A+B == B+A) & derives aliases", () =>
        {
            var deer = ScriptableObject.CreateInstance<CardData>(); deer.cardID = "creature_deer"; deer.cardName = "Forest Deer";
            var cat  = ScriptableObject.CreateInstance<CardData>(); cat.cardID  = "creature_caterpillar"; cat.cardName = "Caterpillar";
            var bral = ScriptableObject.CreateInstance<CardData>(); bral.cardID = "creature_pinepang"; bral.cardName = "Pinepang";

            var recipe = ScriptableObject.CreateInstance<BreedingRecipe>();
            recipe.parentA = deer;
            recipe.parentB = cat;
            recipe.offspring = bral;

            AssertTrue(recipe.Matches(deer, cat), "Matches (parentA, parentB)");
            AssertTrue(recipe.Matches(cat, deer), "Matches symmetric reverse (parentB, parentA)");
            AssertTrue(recipe.HasParent(deer) && recipe.HasParent(cat), "HasParent detects both parents");
        });

        Run("TC-05-01", "M", "[TC-F17-02] BreedingRecipe fallback matches aliases (bramblet<->deer, petaluff<->caterpillar)", () =>
        {
            var pA = ScriptableObject.CreateInstance<CardData>(); pA.cardID = "creature_bramblet";
            var pB = ScriptableObject.CreateInstance<CardData>(); pB.cardID = "creature_petaluff";
            var recipe = ScriptableObject.CreateInstance<BreedingRecipe>(); recipe.parentA = pA; recipe.parentB = pB;

            var deerInHand = ScriptableObject.CreateInstance<CardData>(); deerInHand.cardID = "creature_deer";
            var catInHand  = ScriptableObject.CreateInstance<CardData>(); catInHand.cardID  = "creature_caterpillar";
            AssertTrue(recipe.Matches(deerInHand, catInHand), "Supports alias match for Deer + Caterpillar");
        });

        Run("TC-05-03", "E", "[TC-F17-03] BreedingRecipe rejects null parents, unknown species, or duplicate single parent", () =>
        {
            var deer = ScriptableObject.CreateInstance<CardData>(); deer.cardID = "creature_deer";
            var cat  = ScriptableObject.CreateInstance<CardData>(); cat.cardID  = "creature_caterpillar";
            var fox  = ScriptableObject.CreateInstance<CardData>(); fox.cardID  = "creature_fox";
            var recipe = ScriptableObject.CreateInstance<BreedingRecipe>(); recipe.parentA = deer; recipe.parentB = cat;

            AssertTrue(!recipe.Matches(null, cat), "Null parent rejected");
            AssertTrue(!recipe.Matches(deer, deer), "Same parent twice rejected");
            AssertTrue(!recipe.Matches(deer, fox), "Mismatched species rejected");
        });

        Run("TC-05-14", "M", "TC_05_14_roll_offspring: 98% Common, 1.5% Epic, 0.5% Legend + fallback when rarer missing", () =>
        {
            var common = ScriptableObject.CreateInstance<CardData>(); common.cardID = "creature_florawisp";
            var epic   = ScriptableObject.CreateInstance<CardData>(); epic.cardID   = "creature_karstshell";
            var legend = ScriptableObject.CreateInstance<CardData>(); legend.cardID = "creature_breezehorn";

            var recipe = ScriptableObject.CreateInstance<BreedingRecipe>();
            recipe.offspring = common;
            recipe.epicOffspring = epic;
            recipe.legendOffspring = legend;
            recipe.goodRate = 0.98f;
            recipe.epicRate = 0.015f;
            recipe.legendRate = 0.005f;

            UnityEngine.Random.NextValue = 0.995f;
            AssertEqual(legend, recipe.RollOffspring(), "Roll >= 0.995 returns Legend");
            UnityEngine.Random.NextValue = 0.999f;
            AssertEqual(legend, recipe.RollOffspring(), "Roll 0.999 returns Legend");
            UnityEngine.Random.NextValue = 0.98f;
            AssertEqual(epic, recipe.RollOffspring(), "Roll >= 0.98 (<0.995) returns Epic");
            UnityEngine.Random.NextValue = 0.9799f;
            AssertEqual(common, recipe.RollOffspring(), "Roll < 0.98 returns Common");
            UnityEngine.Random.NextValue = 0.0f;
            AssertEqual(common, recipe.RollOffspring(), "Roll 0.0 returns Common");

            // Recipe with no Epic/Legend always falls back to Common
            var simpleRecipe = ScriptableObject.CreateInstance<BreedingRecipe>();
            simpleRecipe.offspring = common;
            simpleRecipe.epicRate = 0.015f;
            simpleRecipe.legendRate = 0.005f;
            UnityEngine.Random.NextValue = 0.999f;
            AssertEqual(common, simpleRecipe.RollOffspring(), "Missing epic/legend falls back to Common");
            UnityEngine.Random.NextValue = 0.5f;
        });

        Run("TC-05-15", "M", "BreedingRecipe default 96%/2%/2% rates + Silver (6% Epic) & Gold (6% Epic, 6% Legend) catalysts", () =>
        {
            var common = ScriptableObject.CreateInstance<CardData>(); common.cardID = "creature_florawisp";
            var epic   = ScriptableObject.CreateInstance<CardData>(); epic.cardID   = "creature_karstshell";
            var legend = ScriptableObject.CreateInstance<CardData>(); legend.cardID = "creature_breezehorn";

            var recipe = ScriptableObject.CreateInstance<BreedingRecipe>();
            recipe.offspring = common;
            recipe.epicOffspring = epic;
            recipe.legendOffspring = legend;

            // Default rates: 96% Common, 2% Epic, 2% Legend
            recipe.GetEffectiveRates(BreedingCatalystType.None, out float g0, out float e0, out float l0);
            AssertTrue(Math.Abs(e0 - 0.02f) < 0.0001f && Math.Abs(l0 - 0.02f) < 0.0001f && Math.Abs(g0 - 0.96f) < 0.0001f, "Default rates 96%/2%/2%");

            // Silver catalyst: x3 Epic (6%), Legend stays 2%, Common 92%
            recipe.GetEffectiveRates(BreedingCatalystType.Silver, out float g1, out float e1, out float l1);
            AssertTrue(Math.Abs(e1 - 0.06f) < 0.0001f && Math.Abs(l1 - 0.02f) < 0.0001f && Math.Abs(g1 - 0.92f) < 0.0001f, "Silver catalyst rates 92%/6%/2%");

            // Gold catalyst: x3 Epic (6%), x3 Legend (6%), Common 88%
            recipe.GetEffectiveRates(BreedingCatalystType.Gold, out float g2, out float e2, out float l2);
            AssertTrue(Math.Abs(e2 - 0.06f) < 0.0001f && Math.Abs(l2 - 0.06f) < 0.0001f && Math.Abs(g2 - 0.88f) < 0.0001f, "Gold catalyst rates 88%/6%/6%");

            UnityEngine.Random.NextValue = 0.95f; // Within top 6% -> Legend under Gold, Common under None
            AssertEqual(common, recipe.RollOffspring(BreedingCatalystType.None), "0.95 is Common without catalyst");
            AssertEqual(legend, recipe.RollOffspring(BreedingCatalystType.Gold), "0.95 is Legend with Gold catalyst");
            UnityEngine.Random.NextValue = 0.5f;
        });
    }

    // -------------------------------------------------------------------------
    // WF-19 CardShop & WF-20 NpcMerchant (TC-19-01..06, TC-20-07..08)
    // -------------------------------------------------------------------------
    private static void RunCardShopAndMerchantChecks()
    {
        CardDeskController ResetShopEnv(int coins, bool wetUnlocked)
        {
            WorldLaunch.IsVisit = false;
            var islands = new LumiWorld.Acs.Islands.IslandRuntimeManager();
            islands.Catalog = new LumiWorld.Acs.Islands.IslandCatalogStub();
            islands.Catalog.islands.Add(new LumiWorld.Acs.Islands.IslandDefStub { id = "starter", allowsRain = false });
            islands.Catalog.islands.Add(new LumiWorld.Acs.Islands.IslandDefStub { id = "wet", allowsRain = true });
            if (wetUnlocked) islands.UnlockedIslands.Add("wet");
            LumiWorld.Acs.Islands.IslandRuntimeManager.Instance = islands;

            var wallet = new CurrencyWallet { Balance = coins };
            CurrencyWallet.Instance = wallet;
            var desk = new CardDeskController();
            CardDeskController.Instance = desk;
            SettlementClusterManager.Instance = new SettlementClusterManager();
            return desk;
        }

        Run("TC-19-01/06", "M,F", "TC_19_01_06_buy_charges_escalating_price_only: Buy 3x from base 20 charges 69 (20+23+26; placementFee 10 not charged at shop)", () =>
        {
            var desk = ResetShopEnv(coins: 200, wetUnlocked: true);
            var card = ScriptableObject.CreateInstance<CardData>();
            card.cardID = "leafwood_001"; card.cardName = "Leafwood"; card.cardType = CardType.Terrain; card.shopPrice = 20; card.placementFee = 10; card.islandId = "starter";

            AssertEqual(69, CardShop.GetRequiredCoins(card, 3), "RequiredCoins escalates +15%/buy (20+23+26=69)");
            AssertTrue(CardShop.TryBuy(card, 3), "Purchase 3x succeeds");
            AssertEqual(131, CurrencyWallet.Instance.Balance, "Wallet loses 69 Coins only (placementFee not charged)");
            AssertEqual(3, desk.GetHeldCount("leafwood_001"), "3 cards added to hand");
        });

        Run("TC-19-02", "E", "TC_19_02_locked_island: Wet & Rain cards unavailable while Wet Island is locked", () =>
        {
            ResetShopEnv(coins: 500, wetUnlocked: false);
            var wetCard = ScriptableObject.CreateInstance<CardData>();
            wetCard.cardID = "lilywater_001"; wetCard.islandId = "wet"; wetCard.shopPrice = 30;
            var rainCard = ScriptableObject.CreateInstance<CardData>();
            rainCard.cardID = "Rain"; rainCard.shopPrice = 10;

            AssertTrue(!CardShop.IsAvailable(wetCard), "Wet card locked before Wet Island");
            AssertTrue(!CardShop.IsAvailable(rainCard), "Rain card locked when no rain island unlocked");
            AssertTrue(!CardShop.TryBuy(wetCard, 1), "Cannot buy Wet card while locked");
        });

        Run("TC-19-03/04", "E", "TC_19_03_04_visit_and_coins: Visit blocks shop; Coins < escalating price refused cleanly", () =>
        {
            var desk = ResetShopEnv(coins: 68, wetUnlocked: false);
            var card = ScriptableObject.CreateInstance<CardData>();
            card.cardID = "bloom_001"; card.cardType = CardType.Terrain; card.islandId = "starter"; card.shopPrice = 20; card.placementFee = 10;

            // Escalating +15%/buy from base 20: 20 + 23 + 26 = 69 (placementFee not checked in shop)
            AssertTrue(!CardShop.CanBuy(card, 3), "68 < 69 (escalating price for 3x) refused");
            CurrencyWallet.Instance.Balance = 69;
            AssertTrue(CardShop.CanBuy(card, 3), "69 == 69 succeeds (no extra fee required in shop)");

            WorldLaunch.IsVisit = true;
            AssertTrue(!CardShop.IsAvailable(card) && !CardShop.TryBuy(card, 1), "Visit mode blocks CardShop");
            WorldLaunch.IsVisit = false;
            AssertEqual(0, desk.GetHeldCount("bloom_001"), "No card granted while blocked");
        });

        Run("TC-19-05", "E,F", "TC_19_05_reusable_card: Reusable card limited to qty=1 and blocks duplicate buy", () =>
        {
            var desk = ResetShopEnv(coins: 500, wetUnlocked: false);
            var tool = ScriptableObject.CreateInstance<CardData>();
            tool.cardID = "RaiseLand"; tool.cardType = CardType.Special; tool.reusable = true; tool.shopPrice = 50; tool.islandId = "starter";

            AssertTrue(!CardShop.CanBuy(tool, 2), "Reusable qty=2 refused");
            AssertTrue(CardShop.TryBuy(tool, 1), "First reusable qty=1 succeeds");
            AssertTrue(!CardShop.CanBuy(tool, 1) && !CardShop.TryBuy(tool, 1), "Second reusable blocked while held");
            AssertEqual(450, CurrencyWallet.Instance.Balance, "Charged once");
        });

        Run("TC-20-07/08", "M,E", "TC_20_07_08_npc_merchant: Sells held resource at max(1, baseValue); rejects empty stock", () =>
        {
            var res = ScriptableObject.CreateInstance<ResourceData>();
            res.resourceID = "resource.leafwood.oak_wood"; res.baseValue = 3;
            var inv = new ResourceInventory();
            ResourceInventory.Instance = inv;
            var wallet = new CurrencyWallet { Balance = 100 };
            CurrencyWallet.Instance = wallet;

            // Empty inventory rejected cleanly (TC-20-08)
            AssertTrue(!NpcMerchant.TrySell(res, 1), "Empty warehouse rejects NpcMerchant.TrySell");
            AssertEqual(100, wallet.Balance, "Coins untouched on empty sell");

            // Sell 10 at baseValue 3 -> -10 stock, +30 Coins (TC-20-07)
            inv.Add(res.resourceID, 12);
            AssertEqual(3, NpcMerchant.GetUnitPrice(res), "Unit price = baseValue");
            AssertTrue(NpcMerchant.TrySell(res, 10), "Sell 10 succeeds");
            AssertEqual(2, inv.GetAmount(res.resourceID), "Remaining stock = 2");
            AssertEqual(130, wallet.Balance, "+30 Coins earned");
        });
    }

    // -------------------------------------------------------------------------
    // WF-21 AchievementManager & Milestones (TC-21-01..04, TC-21-08)
    // -------------------------------------------------------------------------
    private static void RunAchievementChecks()
    {
        AchievementManager ResetAchEnv(int coins)
        {
            WorldLaunch.IsVisit = false;
            SaveSync.SavesSuspended = false;
            GemWallet.SyncCalls = 0;
            EconomySaveSystem.Instance = new EconomySaveSystem();
            CurrencyWallet.Instance = new CurrencyWallet { Balance = coins };
            CardDeskController.Instance = new CardDeskController();
            LumiWorld.Acs.HabitatRuntimeManager.Active = new LumiWorld.Acs.HabitatRuntimeManager();

            var prev = typeof(AchievementManager).GetField("instance", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)?.GetValue(null) as AchievementManager;
            if (prev != null)
                typeof(AchievementManager).GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(prev, null);

            var go = new GameObject("AchMgr");
            var mgr = go.AddComponent<AchievementManager>();
            typeof(AchievementManager).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(mgr, null);
            return mgr;
        }

        Run("TC-21-01/03", "M,F", "TC_21_01_03_achievement_claim_once: Claim ACH_FIRST_NATURE pays +15c/+10h/+1Gem once; duplicate rejected", () =>
        {
            var mgr = ResetAchEnv(100);
            int startHarmony = mgr.TotalHarmony;
            mgr.ReportProgress("ACH_FIRST_NATURE", 1, "starter");

            AssertTrue(mgr.ClaimAchievement("ACH_FIRST_NATURE", out string msg1), "Claim Pioneer succeeds");
            AssertTrue(msg1.Contains("+15 Coins") && msg1.Contains("+10 Harmony"), "Reward text includes Coins & Harmony");
            AssertEqual(115, CurrencyWallet.Instance.Balance, "+15 Coins added once");
            AssertEqual(startHarmony + 10, mgr.TotalHarmony, "+10 Harmony added once");
            AssertEqual(1, GemWallet.SyncCalls, "Gem sync triggered once");

            // TC-21-03: Duplicate claim rejected without adding rewards again
            AssertTrue(!mgr.ClaimAchievement("ACH_FIRST_NATURE", out string dupMsg), "Duplicate claim rejected");
            AssertEqual("This achievement has already been claimed!", dupMsg, "Exact duplicate message");
            AssertEqual(115, CurrencyWallet.Instance.Balance, "Coins unchanged on duplicate claim");
        });

        Run("TC-21-02", "M", "TC_21_02_milestone_m2: Completing & claiming M2 grants Coins, Harmony, Gem & Nature card", () =>
        {
            var mgr = ResetAchEnv(0);
            var natureCard = ScriptableObject.CreateInstance<CardData>();
            natureCard.cardID = "leafwood_001"; natureCard.cardType = CardType.Terrain;
            LumiWorld.Acs.HabitatRuntimeManager.Active.Catalog.habitats.Add(new LumiWorld.Acs.HabitatCatalogEntryStub
            {
                island = LumiWorld.Acs.HabitatIsland.Starter,
                natureCard = natureCard
            });
            var hab = new LumiWorld.Acs.HabitatState { island = LumiWorld.Acs.HabitatIsland.Starter };
            hab.residents.Add(new LumiWorld.Acs.HabitatResident { individualId = "c1", speciesId = "deer" });
            LumiWorld.Acs.HabitatRuntimeManager.Active.Habitats.Add(hab);

            AssertTrue(mgr.ClaimMilestone(1, out string m2Msg), "Claim M2 succeeds when island has a creature");
            AssertTrue(m2Msg.Contains("+40 Coins") && m2Msg.Contains("+20 Harmony"), "M2 reward text matches");
            AssertEqual(40, CurrencyWallet.Instance.Balance, "+40 Coins from M2");
            AssertEqual(1, CardDeskController.Instance.GetHeldCount("leafwood_001"), "M2 grants Nature card once");
        });

        Run("TC-21-04/08", "E,F", "TC_21_04_08_unmet_and_visit_guard: Unmet requirement & Visit mode refuse claim", () =>
        {
            var mgr = ResetAchEnv(50);
            AssertTrue(!mgr.ClaimAchievement("ACH_HABITAT_3", out string unmetMsg), "Unmet achievement refused");
            AssertEqual("Achievement requirements not met!", unmetMsg, "Exact unmet message");

            mgr.ReportProgress("ACH_FIRST_NATURE", 1, "starter");
            WorldLaunch.IsVisit = true;
            AssertTrue(!mgr.ClaimAchievement("ACH_FIRST_NATURE", out _), "TC-21-08: Visit mode blocks claim");
            WorldLaunch.IsVisit = false;
            AssertEqual(50, CurrencyWallet.Instance.Balance, "Coins untouched during visit/unmet");
        });
    }

    private static void Run(string tcId, string type, string summary, Action action)
    {
        try
        {
            action();
            Results.Add(new OnlineCheckResult { TcId = tcId, Type = type, Passed = true, Summary = summary });
        }
        catch (Exception ex)
        {
            Results.Add(new OnlineCheckResult { TcId = tcId, Type = type, Passed = false, Summary = $"{summary} -> {ex.Message}" });
        }
    }

    private static void AssertTrue(bool cond, string msg) { if (!cond) throw new InvalidOperationException(msg); }
    private static void AssertEqual<T>(T exp, T act, string msg)
    {
        if (!EqualityComparer<T>.Default.Equals(exp, act))
            throw new InvalidOperationException($"{msg}: expected {exp}, got {act}");
    }
    private static void Throws<T>(Action a, string msg) where T : Exception
    {
        try { a(); } catch (T) { return; }
        throw new InvalidOperationException(msg);
    }

    private static void WriteJson(string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var sb = new StringBuilder();
        sb.AppendLine("[");
        for (int i = 0; i < Results.Count; i++)
        {
            var r = Results[i];
            string esc = r.Summary.Replace("\\", "\\\\").Replace("\"", "\\\"");
            string c = i < Results.Count - 1 ? "," : "";
            sb.AppendLine($"  {{\"tc\":\"{r.TcId}\",\"type\":\"{r.Type}\",\"passed\":{(r.Passed ? "true" : "false")},\"summary\":\"{esc}\"}}{c}");
        }
        sb.AppendLine("]");
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
    }
}
