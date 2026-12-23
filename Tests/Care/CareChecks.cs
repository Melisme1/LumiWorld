using System;
using System.Collections.Generic;
using LumiWorld.Acs;
using LumiWorld.Acs.TimeSystem;

static class CareChecks
{
    const string Food = "resource.leafwood.raspberries";
    static int checks;
    static void Check(bool value, string message) { if (!value) throw new Exception(message); checks++; }
    static void Near(double expected, double actual, string message)
        => Check(Math.Abs(expected - actual) < 1e-6, message + $" expected {expected}, got {actual}");
    static void Throws(Action action, string message)
    { try { action(); } catch (ArgumentException) { checks++; return; } throw new Exception(message); }
    sealed class Source : ITimeSource
    { public double now; public double MonotonicSeconds => now; public double UtcSeconds => 100000 + now; }

    sealed class World
    {
        public readonly ResourceProductionCatalog catalog = new ResourceProductionCatalog();
        public readonly HabitatState habitat = new HabitatState { habitatId = "h", islandId = "i", natureCardId = "leafwood", affinity = BiomeAffinity.Leafwood, island = HabitatIsland.Starter };
        public readonly ProductionRuntimeSettings settings = new ProductionRuntimeSettings { tier1UnitsPerInterval = 20f, tier1IntervalSeconds = 10f, tier1BufferCap = 10000, tier2BufferCap = 10000 };
        public readonly CareProductionSimulation sim = new CareProductionSimulation(new ProductionLedger(), 0);
        public CreatureCareRules rules = new CreatureCareRules(60, 90, 120, 50, 10);
        public CreatureFoodRules foods = new CreatureFoodRules(new[] { new CreatureFoodRule(Food, 2) }, null);
        public World()
        {
            for (int i = 0; i < 6; i++) habitat.members.Add(new HabitatHexMember { placementId = "tile" + i, hex = new HexCoordinates(i) });
            habitat.EnsureSlots();
            foreach (string species in new[] { "a", "b" }) catalog.speciesRegistry.entries.Add(new SpeciesMappingEntry
            { gddKey = species, species = new AnimalSpeciesData { speciesID = species }, primaryAffinity = BiomeAffinity.Leafwood });
        }
        public void Add(string id, string species = "a", CreatureQualityRank rank = CreatureQualityRank.RankI)
            => habitat.residents.Add(new HabitatResident { individualId = id, speciesId = species, qualityRank = rank, role = AffinityRole.Primary, homeHex = new HexCoordinates(habitat.residents.Count) });
        public void Select(string resource, ResourceTier tier = ResourceTier.Tier1, int index = 0, params string[] species)
        {
            var definition = new ResourceProductionDefinition { resource = new ResourceData { resourceID = resource }, affinity = BiomeAffinity.Leafwood, tier = tier };
            foreach (string key in species.Length == 0 ? new[] { "a" } : species) definition.requirements.Add(new SpeciesProductionRequirement { gddSpeciesKey = key });
            catalog.resources.Add(definition); habitat.GetSlot(tier, index).selectedResourceId = resource;
        }
        public void Sync(double t = 0) => sim.Synchronize(new[] { habitat }, rules,
            h => ProductionRateCalculator.Calculate(h, catalog, settings, sim.Care.CanProduce), t, foods);
        public double Amount(string resource)
        { var b = sim.Ledger.Find("h").FindBuffer(resource); return b == null ? 0 : b.amount + b.fractionalCarry; }
        public void Collect(string resource) { sim.Ledger.Find("h").FindBuffer(resource).amount = 0; }
        public CreatureCareView View(string id = "one") => sim.Care.Read(id);
        public long Stock(string id = Food, string owner = "one") => sim.Food.GetAmount(owner, id);
        public void StockUp(int amount, string id = Food, string owner = "one")
        { Check(sim.Food.TryAdd(owner, id, amount), "Seed pantry"); sim.RefreshActivity(); }
    }
    static World Single(CreatureQualityRank rank = CreatureQualityRank.RankI)
    { var w = new World(); w.Add("one", rank: rank); w.Select("wood"); w.Sync(); return w; }

    static void Main()
    {
        DecayAndEligibility();         // TC-02-10, TC-17-01 (Rank I/II/III production share & decay)
        EatingBoundaries();            // TC-02-01, TC-02-09 (Auto-feed at <=50, full to 100, diet boundaries)
        PreferencesAndScarcity();      // TC-02-09, BR-18 (Favorites, disliked skip, isolated stock)
        TransfersAndTopology();        // TC-02-01, BR-18 (Atomic Warehouse <-> individual compartment)
        IdentityPauseAndConfig();      // TC-02-01, BR-18 (Pause/resume, rebind, Inspector defaults)
        HarvestAndCollection();        // TC-02-02, TC-02-03, BR-17 (Full/partial warehouse harvest transfer)
        CareAndRankUp();               // TC-17-01..08, BR-52 (Care cost, Rank II/III upgrade & save restore)
        Console.WriteLine($"PASS: [TC-02-01..03, TC-02-09..10, TC-17-01..08] {checks} care / satiety / feeding / harvest / rank assertions. Managed stand-ins, not Unity Play Mode.");
    }

    static void DecayAndEligibility()
    {
        foreach (var rank in new[] { CreatureQualityRank.RankI, CreatureQualityRank.RankII, CreatureQualityRank.RankIII })
        {
            var w = Single(rank); double threshold = 30 + 30 * (int)rank;
            w.sim.AdvanceTo(threshold / 2); Near(50, w.View().Satiety, "Linear rank-based decay");
            Check(w.View().CanProduce, "No food: can work below auto-feed threshold");
            w.sim.AdvanceTo(threshold - .01); Check(w.View().CanProduce, "Healthy before empty");
            w.sim.AdvanceTo(500); Check(w.View().Status == CreatureHungerStatus.Hungry, "Hungry at zero");
            Near(0, w.View().Satiety, "Clamped at zero");
            Near(threshold * 2 * w.settings.GetContribution(rank), w.Amount("wood"), "No output beyond hunger");
        }
        var capped = Single(); capped.settings.tier1BufferCap = 100; capped.Sync(); capped.sim.AdvanceTo(200);
        Near(100, capped.Amount("wood"), "Cap respected"); Near(100d/6, capped.View().Satiety, "Decay stops at cap");
        capped.Collect("wood"); capped.sim.AdvanceTo(210);
        Check(!capped.View().CanProduce, "Hungry after ten more seconds"); Near(20, capped.Amount("wood"), "Correct last interval");
        var multi = new World(); multi.Add("one"); multi.Select("wood"); multi.Select("leaves", index: 1); multi.Sync(); multi.sim.AdvanceTo(30);
        Near(50, multi.View().Satiety, "Two slots do not double decay");
        multi.sim.Ledger.Find("h").FindBuffer("wood").amount = 10000; multi.sim.AdvanceTo(60);
        Near(0, multi.View().Satiety, "One accepting slot keeps decay"); Near(60, multi.Amount("leaves"), "Full slot does not reallocate share");
        var combo = new World(); combo.Add("a1"); combo.Add("b1", "b", CreatureQualityRank.RankII);
        combo.Select("wood"); combo.Select("bloom", index: 1, species: new[] { "b" }); combo.Select("combo", ResourceTier.Tier2, 0, "a", "b");
        combo.Sync(); combo.sim.AdvanceTo(80);
        Near(60, combo.Amount("wood"), "Hungry A stops T1"); Near(125, combo.Amount("bloom"), "Healthy B continues");
        Near(5, combo.Amount("combo"), "Required A missing stops combo");
        Check(combo.habitat.GetSlot(ResourceTier.Tier2,0).selectedResourceId == "combo", "Keep selection");
        var replacement = new World(); replacement.Add("a1"); replacement.Add("a2", rank: CreatureQualityRank.RankII);
        replacement.Add("b1", "b", CreatureQualityRank.RankIII); replacement.Select("combo", ResourceTier.Tier2, 0, "a", "b"); replacement.Sync(); replacement.sim.AdvanceTo(70);
        Check(replacement.sim.Ledger.Find("h").FindRate(ResourceTier.Tier2,0).unitsPerMinute > 0, "Same species healthy replacement");
        replacement.catalog.resources[0].requirements[0].minimumCount = 2; replacement.Sync(70);
        Near(0, replacement.sim.Ledger.Find("h").FindRate(ResourceTier.Tier2,0).unitsPerMinute, "Healthy minimumCount");
        var unused = new World(); unused.Add("one"); unused.Sync(); unused.sim.AdvanceTo(500);
        Near(100, unused.View().Satiety, "No selected resource, no decay");
        var locked = Single(); locked.habitat.members.RemoveRange(2,4); locked.Sync(); locked.sim.AdvanceTo(100);
        Near(100, locked.View().Satiety, "Under three hex no decay");
        var disabled = Single(); disabled.settings.productionEnabled = false; disabled.Sync(); disabled.sim.AdvanceTo(100);
        Near(100, disabled.View().Satiety, "Disabled production no decay");
    }

    static void EatingBoundaries()
    {
        var auto = Single(); auto.StockUp(100); auto.sim.AdvanceTo(29.9);
        Check(auto.View().CanProduce, "Before auto threshold still working"); Near(100, auto.Stock(), "Full creature does not eat above threshold");
        auto.sim.AdvanceTo(30); Check(auto.View().Status == CreatureHungerStatus.Healthy, "Instant auto-feed at <=50 keeps Healthy");
        Near(100, auto.View().Satiety, "50->100 refills immediately with 25 units"); Near(75, auto.Stock(), "Consumes exactly 25");
        Near(60, auto.Amount("wood"), "Produces normally up to 30s");
        auto.sim.AdvanceTo(31); Near(62, auto.Amount("wood"), "Continues producing after instant meal");
        var hungry = Single(); hungry.sim.AdvanceTo(60); hungry.StockUp(50);
        Near(100, hungry.View().Satiety, "50 food units refill from zero immediately");
        Check(hungry.View().CanProduce, "Resumes Healthy immediately"); Near(0, hungry.Stock(), "All 50 consumed");
        var partial = Single(); partial.sim.AdvanceTo(60); partial.StockUp(10);
        Near(20, partial.View().Satiety, "Partial food restores 20% satiety immediately");
        Check(partial.View().CanProduce, "Partial feed resumes production immediately without Eating lock");
        partial.StockUp(40);
        Check(partial.View().CanProduce, "Adding remaining food tops up to 100"); Near(100, partial.View().Satiety, "No lost progress");
        var manual = Single(); manual.sim.AdvanceTo(12); manual.StockUp(10);
        Check(manual.View().CanProduce, "Above threshold no auto eating");
        Check(manual.sim.TryFeed("h","one",out _), "Manual early feeding at 80");
        Near(100, manual.View().Satiety, "Manual meal fills immediately to 100");
        Check(!manual.sim.TryFeed("h","one",out _), "Cannot feed full creature");
        Check(!manual.sim.TryFeed("different-habitat","one",out _), "Cannot feed through wrong biome");
        var slow = Single(); slow.StockUp(200); var fast = Single(); fast.StockUp(200);
        slow.sim.AdvanceTo(200);
        for (int i = 1; i <= 4000; i++) fast.sim.AdvanceTo(i / 20d);
        Near(slow.Amount("wood"), fast.Amount("wood"), "Long/partitioned output invariant with repeated meals");
        Near(slow.View().Satiety, fast.View().Satiety, "Long/partitioned satiety invariant");
        Near(slow.Stock(), fast.Stock(), "Long/partitioned consumption invariant");
    }

    static void PreferencesAndScarcity()
    {
        const string favorite = "favorite", other = "other";
        var rules = new CreatureFoodRules(new[] { new CreatureFoodRule(Food,2), new CreatureFoodRule(favorite,2), new CreatureFoodRule(other,20) },
            new[] { new SpeciesDietRule("a", new[] { Food, favorite }, new[] { favorite }, 2) });
        var w = Single(); w.foods = rules; w.Sync(); w.sim.AdvanceTo(60);
        w.sim.Food.TryAdd("one", Food,50); w.sim.Food.TryAdd("one",favorite,25); w.sim.Food.TryAdd("one",other,50); w.sim.RefreshActivity();
        Near(100,w.View().Satiety,"Favorite refills to 100 with 25 units");
        Near(50,w.Stock(),"Ordinary preserved"); Near(0,w.Stock(favorite),"Favorite consumed first"); Near(50,w.Stock(other),"Forbidden item untouched");
        var fallback = Single(); fallback.foods = rules; fallback.Sync(); fallback.sim.AdvanceTo(60);
        fallback.sim.Food.TryAdd("one",favorite,1); fallback.sim.Food.TryAdd("one",Food,48); fallback.sim.RefreshActivity();
        Near(100,fallback.View().Satiety,"Favorite exhaustion falls back to allowed ordinary food"); Check(fallback.View().CanProduce,"Fallback meal complete");
        var wrong = Single(); wrong.foods = rules; wrong.Sync(); wrong.sim.AdvanceTo(60); wrong.StockUp(50,other); wrong.sim.AdvanceTo(100);
        Near(0,wrong.View().Satiety,"Unfit food cannot feed resident"); Near(50,wrong.Stock(other),"No wasted forbidden stock");
        var pair = new World(); pair.Add("first"); pair.Add("second"); pair.Select("wood"); pair.Sync(); pair.sim.AdvanceTo(60);
        pair.StockUp(50, owner: "first");
        Near(100, pair.View("first").Satiety + pair.View("second").Satiety, "Shared stock not duplicated across residents");
        Check(pair.View("first").CanProduce && !pair.View("second").CanProduce, "Only funded creature resumes");
        Near(0,pair.Stock(owner: "first"),"Personal pantry consumed");
        Throws(() => new CreatureFoodRules(new[] { new CreatureFoodRule(Food,2) },
            new[] { new SpeciesDietRule("a",new[] { Food },new[] { other },2) }), "Favorite must be allowed");
    }

    static void TransfersAndTopology()
    {
        var w = Single(); var warehouse = new ResourceInventory(); var food = new ResourceData { resourceID = Food };
        warehouse.Add(food,100);
        bool coherent = false; int observerAfterFailure = 0;
        warehouse.OnInventoryChanged += (id,amount,delta) => coherent = warehouse.GetAmount(Food) + w.Stock() == 100;
        warehouse.OnInventoryChanged += (id,amount,delta) => throw new Exception("view");
        warehouse.OnInventoryChanged += (id,amount,delta) => observerAfterFailure++;
        Check(CreatureFoodTransferService.Deposit(warehouse,w.sim.Food,w.foods,"h","one",Food,50,out _),"Deposit");
        Check(coherent && observerAfterFailure == 1,"Deposit observers see both stores committed, errors isolated");
        Near(50,warehouse.GetAmount(Food),"Warehouse debited"); Near(50,w.Stock(),"Pantry credited");
        Check(!CreatureFoodTransferService.Deposit(warehouse,w.sim.Food,w.foods,"h","one",Food,51,out _),"Reject insufficient deposit atomically");
        Near(50,w.Stock(),"Rejected deposit unchanged");
        Check(!CreatureFoodTransferService.Deposit(warehouse,w.sim.Food,w.foods,"h","one","wood",1,out _),"Reject non-food deposit");
        food.maxStackSize = 60;
        Near(10,CreatureFoodTransferService.Withdraw(warehouse,w.sim.Food,food,"one",50,out _),"Withdraw up to Warehouse cap");
        Near(40,w.Stock(),"Keep unwithdrawn stock"); Near(60,warehouse.GetAmount(Food),"Warehouse cap");
        Check(coherent,"Withdrawal observer sees source already debited");
        Check(!warehouse.TryConsume(Food,1,() => false),"Failed owner commit"); Near(60,warehouse.GetAmount(Food),"Rollback stock");
        try { warehouse.TryConsume(Food,1,() => throw new Exception("commit")); } catch (Exception) { }
        Near(60,warehouse.GetAmount(Food),"Exception rollback");
        var store = new CreatureFoodStore();
        var a = new HabitatState { habitatId="a" };
        var b = new HabitatState { habitatId="b" };
        var one = new HabitatResident { individualId="one" };
        var two = new HabitatResident { individualId="two" };
        a.residents.Add(one); b.residents.Add(two);
        store.Synchronize(new[] { a,b }); store.TryAdd("one",Food,30); store.TryAdd("two",Food,20);
        a.residents.Add(two); b.residents.Clear(); store.Synchronize(new[] { a });
        Near(30,store.GetAmount("one",Food),"Merge preserves first owner");
        Near(20,store.GetAmount("two",Food),"Merge preserves second owner");
        Check(store.IsResident("a","two"),"Merge updates location");
        a.residents.Remove(two); b.residents.Add(two); store.Synchronize(new[] { a,b });
        Near(20,store.GetAmount("two",Food),"Split keeps personal stock");
        Check(!CreatureFoodTransferService.Deposit(warehouse,store,w.foods,"a","two",Food,1,out _),"Reject stale habitat");
        store.Synchronize(Array.Empty<HabitatState>());
        Check(store.Read()[0].IsOrphan,"Absent creature keeps recoverable stock");
        Check(!store.TryAdd("one",Food,1),"Absent owner cannot receive deposits");
        var emptyWarehouse = new ResourceInventory(); food.maxStackSize=100;
        Near(30,CreatureFoodTransferService.Withdraw(emptyWarehouse,store,food,"one",50,out _),"Withdraw absent owner's stock");
        store.Synchronize(new[] { b }); Near(20,store.GetAmount("two",Food),"Rebind retains personal stock");
        a.residents.Add(two);
        Throws(() => store.Synchronize(new[] { a,b }),"Reject duplicate individual IDs");
        Near(20,store.GetAmount("two",Food),"Rejected sync preserves stock");
    }
    static void IdentityPauseAndConfig()
    {
        var w = Single(); w.sim.AdvanceTo(30); w.Sync(30); Near(50,w.View().Satiety,"Refresh preserves satiety");
        w.habitat.residents[0].qualityRank = CreatureQualityRank.RankII; w.Sync(30);
        Near(50,w.View().Satiety,"Rank changes future decay, never current satiety");
        w.sim.AdvanceTo(75); Check(!w.View().CanProduce,"Half of new 90 seconds remains");
        w.habitat.residents[0].qualityRank = CreatureQualityRank.RankIII; w.Sync(75);
        Check(!w.View().CanProduce,"Rank up cannot cure hunger");
        var resident = w.habitat.residents[0]; w.habitat.residents.Clear(); w.Sync(75); w.sim.AdvanceTo(100);
        w.habitat.residents.Add(resident); w.Sync(100); Near(0,w.View().Satiety,"Rebind same ID preserves hunger");
        var source = new Source(); var clock = new GameClock(source); var paused = Single();
        source.now=30; paused.sim.AdvanceTo(clock.Read().GameSeconds); clock.SetPaused(true); paused.sim.AutoFeedingEnabled=false;
        paused.StockUp(50);
        long stock = paused.Stock(); source.now=300; paused.sim.AdvanceTo(clock.Read().GameSeconds);
        Near(50,paused.View().Satiety,"Pause freezes satiety"); Near(stock,paused.Stock(),"Pause consumes no food");
        clock.SetPaused(false); paused.sim.AutoFeedingEnabled=true; paused.sim.RefreshActivity();
        Near(100,paused.View().Satiety,"Resume auto-feeds immediately to 100");
        var stop = Single(); stop.sim.AdvanceTo(60); stop.sim.Stop(60); stop.StockUp(50); stop.sim.AdvanceTo(100);
        Near(0,stop.View().Satiety,"Stopped runtime consumes no food"); Near(50,stop.Stock(),"Stopped stock untouched");
        stop.Sync(100); Near(100,stop.View().Satiety,"Sync resumes pending auto-feed");
        var pausedStart = Single(); pausedStart.sim.AdvanceTo(60); pausedStart.sim.AutoFeedingEnabled=false;
        pausedStart.StockUp(50); pausedStart.Sync(60);
        Check(pausedStart.Stock()==50,"Config/topology sync while paused consumes no food");
        pausedStart.sim.AutoFeedingEnabled=true; pausedStart.sim.RefreshActivity();
        Check(pausedStart.View().Satiety==100 && pausedStart.Stock()==0,"Resume completes pending automatic meal");
        var config = new CreatureCareSettings();
        Check(config.TryGetRules(out var rules,out _) && rules.AutoFeedAtSatiety == 20 && rules.Threshold(CreatureQualityRank.RankI) == 600 && rules.Threshold(CreatureQualityRank.RankV) == 1500 && rules.FoodUnitsPerSecond == 10,"Inspector defaults (Care v2)");
        Check(config.TryGetFoodRules(out var foods,out _),"Seed food config");
        Check(!foods.ContainsFood(Food), "Raw gathered raspberries must not be creature food");
        Near(40,foods.EvaluateFood("bramblet","resource.leafwood.dried_raspberries").SatietyPerUnit,"Crafted T1 favorite gives 20 * 2x = 40 satiety");
        Near(60,foods.EvaluateFood("peacock","resource.food.wild_berry_nut_cake").SatietyPerUnit,"Crafted T3 cake gives 60 satiety");
        config.rankIHungerSeconds = 0; Check(!config.TryGetRules(out _,out _),"Reject invalid rank timing");
        Throws(() => new CreatureCareRules(autoFeedAtSatiety:100),"Threshold must not create infinite feeding");
        Throws(() => new CreatureFoodRule(Food,double.NaN),"Reject invalid nutrition");
    }

    static void HarvestAndCollection()
    {
        var svc = new ResourceCollectionService();
        var wood = new ResourceData { resourceID = "wood", resourceName = "Oak Wood", maxStackSize = 10 };
        var inv = new UnityEngine.GameObject("InvCare").AddComponent<ResourceInventory>();
        var state = new HabitatProductionState
        {
            habitatId = "h1",
            buffers = { new ResourceProductionBuffer { resourceId = "wood", tier = ResourceTier.Tier1, amount = 6 } }
        };

        // TC-02-02: Warehouse already full (10/10) -> buffer unchanged (6)
        inv.RestoreAmounts(new List<ResourceStack> { new ResourceStack { resourceId = "wood", amount = 10 } });
        var fullReceipt = svc.Collect(new[] { state }, inv, id => id == "wood" ? wood : null);
        Check(fullReceipt.Status == ResourceCollectionStatus.InventoryFull, "TC-02-02: Full warehouse status");
        Check(state.buffers[0].amount == 6, "TC-02-02: Buffer kept unchanged at 6");
        Check(inv.GetAmount("wood") == 10, "TC-02-02: Inventory kept at 10");

        // TC-02-03: Room for 4 only (6/10) -> moves 4 and leaves 2 in buffer
        inv.RestoreAmounts(new List<ResourceStack> { new ResourceStack { resourceId = "wood", amount = 6 } });
        var partReceipt = svc.Collect(new[] { state }, inv, id => id == "wood" ? wood : null);
        Check(partReceipt.Status == ResourceCollectionStatus.Partial, "TC-02-03: Partial collection status");
        Check(partReceipt.TotalTransferred == 4 && partReceipt.TotalRemaining == 2, "TC-02-03: Transfers 4, keeps 2");
        Check(state.buffers[0].amount == 2, "TC-02-03: Remainder stays in buffer");
        Check(inv.GetAmount("wood") == 10, "TC-02-03: Warehouse reaches exact cap");
    }

    static void CareAndRankUp()
    {
        WorldLaunch.IsVisit = false;
        var mgr = new UnityEngine.GameObject("CareMgr").AddComponent<CreatureCareManager>();
        var idObj = new HabitatPlacementIdentity { PlacementId = "pet_01", QualityRank = CreatureQualityRank.RankI };
        var animal = new AnimalIndividual { UniqueID = "pet_01", Identity = idObj };

        // TC-17-02: Insufficient coins (<2)
        CurrencyWallet.Instance = new CurrencyWallet { Balance = 1 };
        Check(!mgr.CareCreature("pet_01", out string msgLow) && msgLow == "Not enough Coins to care! Need 2 Coins.", "TC-17-02: Care coin guard");

        // TC-17-01 & TC-17-04: Care x4 (-8 Coins -> Care 100), check Rank Up blocked at 75 first
        CurrencyWallet.Instance = new CurrencyWallet { Balance = 30 };
        for (int i = 0; i < 3; i++) Check(mgr.CareCreature("pet_01", out _), $"Care step {i + 1}");
        Check(mgr.GetCareProgress("pet_01") == 75, "TC-17-04: Care reaches 75");
        Check(!mgr.TryRankUp(animal, idObj, out string msg75) && msg75 == "Not enough Care points! Current: 75/100.", "TC-17-04: Rank Up below 100 blocked");
        Check(mgr.CareCreature("pet_01", out _), "Care step 4 reaches 100");
        Check(CurrencyWallet.Instance.Balance == 22, "TC-17-01: 4x2 = 8 Coins spent for care");

        // TC-17-03: Care at 100 refuses and spends 0
        Check(!mgr.CareCreature("pet_01", out string msgFull) && msgFull == "Care bar is full 100%! Click Rank Up.", "TC-17-03: Full care bar message");
        Check(CurrencyWallet.Instance.Balance == 22, "TC-17-03: No Coins charged at 100 Care");

        // TC-17-01: Rank Up Rank I -> Rank II costs 15 Coins, resets Care to 0
        Check(mgr.TryRankUp(animal, idObj, out _), "TC-17-01: Rank Up to Rank II succeeds");
        Check(idObj.QualityRank == CreatureQualityRank.RankII && mgr.GetCareProgress("pet_01") == 0, "TC-17-01: Rank II & Care=0");
        Check(CurrencyWallet.Instance.Balance == 7, "TC-17-01: -15 Coins charged cleanly");

        // TC-17-06: Rank II -> Rank III costs 30 Coins; 20 Coins fails cleanly
        CurrencyWallet.Instance = new CurrencyWallet { Balance = 100 };
        for (int i = 0; i < 4; i++) Check(mgr.CareCreature("pet_01", out _), "Fill Care for Rank III");
        CurrencyWallet.Instance.Balance = 20;
        Check(!mgr.TryRankUp(animal, idObj, out string msgR3Low) && msgR3Low == "Not enough Coins to rank up! Need 30 Coins.", "TC-17-06: Need 30 Coins for Rank III");

        // Upgrade to Rank V cleanly, then TC-17-05: Rank V rejects further upgrade
        CurrencyWallet.Instance.Balance = 500;
        for (int rankStep = 3; rankStep <= 5; rankStep++)
        {
            if (rankStep > 3)
            {
                for (int i = 0; i < 4; i++) Check(mgr.CareCreature("pet_01", out _), $"Fill Care for Rank {rankStep}");
            }
            Check(mgr.TryRankUp(animal, idObj, out _), $"Rank {rankStep} upgrade succeeds");
        }
        for (int i = 0; i < 4; i++) Check(mgr.CareCreature("pet_01", out _), "Fill Care at Rank V");
        Check(!mgr.TryRankUp(animal, idObj, out string msgMax) && msgMax == "Creature has reached maximum Rank (Rank V)!", "TC-17-05: Rank V cap");

        // TC-17-09/10: Care from crafted food, Herbal Treat, and Card Enhancement (fodder + recalled guard + failure reset)
        var enhId = new HabitatPlacementIdentity { PlacementId = "enh_01", QualityRank = CreatureQualityRank.RankI };
        var enhAnimal = new AnimalIndividual { UniqueID = "enh_01", Identity = enhId, SpeciesData = new AnimalSpeciesData { speciesID = "caterpillar" } };
        Check(mgr.GrantCareFromFeeding("enh_01", "caterpillar", "resource.leafwood.dried_raspberries", CreatureFoodPreference.Favorite, 1) == 18, "Favorite T1 crafted food grants +18 Care");
        Check(mgr.GrantCareFromFeeding("enh_01", "caterpillar", Food, CreatureFoodPreference.Normal, 1) == 0, "Raw gathered food grants 0 Care");
        ResourceInventory.Instance.Add(new ResourceData { resourceID = CreatureEnhancementRules.HerbalFlowerPowderId }, 1);
        ResourceInventory.Instance.Add(new ResourceData { resourceID = CreatureEnhancementRules.WildHerbalSyrupId }, 2);
        ResourceInventory.Instance.Add(new ResourceData { resourceID = "resource.bloomfield.nectar_essence" }, 5);
        Check(mgr.TreatWithHerbal("enh_01", "caterpillar", CreatureEnhancementRules.HerbalFlowerPowderId, out int h1, out _) && h1 == 30, "Herbal Flower Powder grants +30 Care");
        Check(mgr.TreatWithHerbal("enh_01", "caterpillar", CreatureEnhancementRules.WildHerbalSyrupId, out int h2, out _) && h2 == 52, "Forest Herbal Syrup fills to 100");
        var catCard = new CardData { cardID = "creature_caterpillar", cardName = "Petaluff", rarity = CardRarity.Common, animalSpeciesData = enhAnimal.SpeciesData };
        HandCards.Held.Clear();
        HandCards.AddWithoutSaving(catCard, 3);
        EconomySaveSystem.Instance.StoredCreatures["creature_caterpillar"] = 1; // 1 recalled -> 2 fresh left
        Check(CreatureCareManager.GetAvailableFodderCount("creature_caterpillar") == 2, "Recalled creature excluded from fodder count");
        CurrencyWallet.Instance.Balance = 200;
        Check(!mgr.TryEnhanceRank(enhAnimal, enhId, "caterpillar", new[] { catCard, catCard, catCard }, out _, out _, out _), "Refuses consuming recalled creature as fodder");
        Check(mgr.TryEnhanceRank(enhAnimal, enhId, "caterpillar", new[] { catCard }, out bool failWin, out _, out _, rollProvider: () => 0.95) && !failWin, "Forced enhancement failure");
        Check(enhId.QualityRank == CreatureQualityRank.RankI && mgr.GetCareProgress("enh_01") == 0, "Failed enhancement keeps Rank & resets Care to 0");
        Check(mgr.TreatWithHerbal("enh_01", "caterpillar", CreatureEnhancementRules.WildHerbalSyrupId, out _, out _), "Refill Care for Rank II enhancement");
        HandCards.AddWithoutSaving(catCard, 1); // 2 fresh left
        Check(mgr.TryEnhanceRank(enhAnimal, enhId, "caterpillar", new[] { catCard, catCard }, out bool okWin, out var okEval, out _) && okWin && enhId.QualityRank == CreatureQualityRank.RankII, "2 exact fodder cards promote Rank I -> II cleanly");
        Check(okEval.TargetRank == CreatureQualityRank.RankII && mgr.GetCareProgress("enh_01") == 0, "Successful enhancement resets Care to 0");

        // TC-17-07: Visit mode refuses Care & Rank Up
        WorldLaunch.IsVisit = true;
        Check(!mgr.CareCreature("other_pet", out _), "TC-17-07: Visit refuses Care");
        Check(!mgr.TryRankUp(animal, idObj, out _), "TC-17-07: Visit refuses Rank Up");
        WorldLaunch.IsVisit = false;

        // TC-17-08: RestoreCreature persists Rank, Care bar and custom name across save reload
        mgr.RestoreCreature("pet_saved", 75, "Mossy");
        Check(mgr.GetCareProgress("pet_saved") == 75 && mgr.GetCustomName("pet_saved") == "Mossy", "TC-17-08: Restore preserves care & name");
    }
}
