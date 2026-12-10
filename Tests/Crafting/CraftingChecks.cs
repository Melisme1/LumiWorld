using System;
using System.Collections.Generic;
using LumiWorld.Economy.Crafting;

internal static class CraftingChecks
{
    private static int checks, failed;

    private static void Assert(bool condition, string message)
    {
        checks++;
        if (!condition) throw new Exception(message);
    }

    private static void Equal<T>(T expected, T actual, string message)
    {
        checks++;
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"{message}: expected {expected}, got {actual}");
    }

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            Console.WriteLine("PASS " + name);
        }
        catch (Exception ex)
        {
            failed++;
            Console.WriteLine("FAIL " + name + ": " + ex.Message);
        }
    }

    public static int Main()
    {
        Run("[TC-02-01] All 17 standard recipes registered in CraftingCatalog", TestCatalogRegistration);
        Run("[TC-02-01] Category grouping matches expected counts", TestCategoryCounts);
        Run("[TC-02-01] Tier 1 direct raw material decomposition", TestTier1Decomposition);
        Run("[TC-02-01] Tier 2 intermediate multi-ingredient decomposition", TestTier2Decomposition);
        Run("[TC-02-01] Tier 3 WildBerryNutCake 5-raw-material tree decomposition", TestMasterCakeDecomposition);
        Run("[TC-02-01] Herbal and Paper multi-tier decomposition", TestHerbalAndPaperDecomposition);
        Run("[TC-02-01] Raw breakdown string formatting", TestFormatRawBreakdown);
        Run("[TC-02-01] Recipe and Resource icon resolution from Assets/Acs/Icons", TestRecipeAndResourceIcons);
        Run("[TC-02-01] Warehouse extra items provide 17 entries with custom biomes", TestWarehouseExtraItems);
        Run("[TC-02-04] Queue full blocks start without deducting inputs", TC_02_04_queue_full_no_deduct);
        Run("[TC-02-05] Missing input blocks start without deducting anything", TC_02_05_missing_input_no_deduct);
        Run("[TC-02-06] Craft job completes cleanly when elapsed duration passes", TC_02_06_job_completes_after_duration);
        Run("[TC-02-07] Claim fails with full warehouse then succeeds once space opens", TC_02_07_claim_full_warehouse_then_retry);
        Run("[TC-02-08] Duplicate claim on same completed job adds output once", TC_02_08_duplicate_claim_rejected);

        Console.WriteLine($"\n[Crafting Checks] {checks} assertions; {failed} failed groups.");
        return failed == 0 ? 0 : 1;
    }

    private static void TestRecipeAndResourceIcons()
    {
        CraftingCatalog.ResetCache();
        var all = CraftingCatalog.All;
        Equal(17, all.Count, "Total recipes for icon check");

        foreach (var recipe in all)
        {
            Assert(recipe.GetIcon() != null, $"Recipe '{recipe.recipeID}' must have a valid icon");
            Assert(recipe.outputResource != null, $"Recipe '{recipe.recipeID}' must have an output resource");
            Assert(recipe.outputResource.icon != null, $"Output resource '{recipe.outputResource.resourceID}' must have an icon");

            foreach (var input in recipe.inputs)
            {
                var res = CraftingCatalog.GetResource(input.resourceId);
                Assert(res != null, $"Ingredient resource '{input.resourceId}' must be resolvable");
                Assert(res.icon != null, $"Ingredient resource '{input.resourceId}' must have an icon");
            }
        }
    }

    private static void TestCatalogRegistration()
    {
        CraftingCatalog.ResetCache();
        var all = CraftingCatalog.All;
        Equal(17, all.Count, "Total recipe count");

        // Verify key recipes exist
        Assert(CraftingCatalog.Find("recipe.food.crispy_tender_leaves") != null, "Crispy leaves exists");
        Assert(CraftingCatalog.Find("recipe.food.wild_berry_nut_cake") != null, "Master cake exists");
        Assert(CraftingCatalog.Find("recipe.paper.bark_paper") != null, "Bark paper exists");
        Assert(CraftingCatalog.Find("recipe.refined.wheat_flour") != null, "Wheat flour exists");
    }

    private static void TestCategoryCounts()
    {
        CraftingCatalog.ResetCache();
        var food = CraftingCatalog.GetByCategory(CraftingCategory.Food);
        var refined = CraftingCatalog.GetByCategory(CraftingCategory.Refined);
        var herbal = CraftingCatalog.GetByCategory(CraftingCategory.Herbal);
        var paper = CraftingCatalog.GetByCategory(CraftingCategory.Paper);

        Equal(9, food.Count, "Food recipes count (edible)");
        Equal(3, refined.Count, "Refined intermediate count");
        Equal(2, herbal.Count, "Herbal recipes count");
        Equal(3, paper.Count, "Paper craft recipes count");

        // Check that all food recipes have isEdible = true
        foreach (var r in food)
        {
            Assert(r.isEdible, $"{r.recipeName} should be edible");
        }

        // Check that non-food are not edible
        foreach (var r in refined) Assert(!r.isEdible, $"{r.recipeName} should not be edible");
        foreach (var r in herbal) Assert(!r.isEdible, $"{r.recipeName} should not be edible");
        foreach (var r in paper) Assert(!r.isEdible, $"{r.recipeName} should not be edible");
    }

    private static void TestTier1Decomposition()
    {
        CraftingCatalog.ResetCache();
        var crispyLeaves = CraftingCatalog.Find("recipe.food.crispy_tender_leaves");
        var raw = CraftingCalculator.CalculateRawBreakdown(crispyLeaves);

        Equal(1, raw.Count, "Single raw ingredient");
        Assert(raw.ContainsKey("resource.leafwood.tender_leaves"), "Uses tender leaves");
        Equal(3, raw["resource.leafwood.tender_leaves"], "Needs 3 tender leaves");

        var flour = CraftingCatalog.Find("recipe.refined.wheat_flour");
        var flourRaw = CraftingCalculator.CalculateRawBreakdown(flour);
        Equal(1, flourRaw.Count, "Flour uses single raw ingredient");
        Assert(flourRaw.ContainsKey("resource.bloomfield.wheat"), "Flour uses wheat");
        Equal(3, flourRaw["resource.bloomfield.wheat"], "Needs 3 wheat");
    }

    private static void TestTier2Decomposition()
    {
        CraftingCatalog.ResetCache();

        // 1. Dried wild fruit mix = dried raspberries (2) + dried blueberries (2)
        var fruitMix = CraftingCatalog.Find("recipe.food.dried_wild_fruit_mix");
        var mixRaw = CraftingCalculator.CalculateRawBreakdown(fruitMix);
        Equal(2, mixRaw.Count, "Fruit mix decomposes into 2 raw ingredients");
        Assert(mixRaw.ContainsKey("resource.leafwood.raspberries"), "Needs raspberries");
        Equal(2, mixRaw["resource.leafwood.raspberries"], "2 raspberries");
        Assert(mixRaw.ContainsKey("resource.windheath.mountain_blueberries"), "Needs mountain blueberries");
        Equal(2, mixRaw["resource.windheath.mountain_blueberries"], "2 blueberries");

        // 2. Honey glazed acorns = 2 acorns + 1 nectar essence (from 2 nectar)
        var glazedAcorns = CraftingCatalog.Find("recipe.food.honey_glazed_acorns");
        var glazedRaw = CraftingCalculator.CalculateRawBreakdown(glazedAcorns);
        Equal(2, glazedRaw.Count, "Glazed acorns decomposes into 2 raw ingredients");
        Assert(glazedRaw.ContainsKey("resource.leafwood.acorns"), "Needs raw acorns");
        Equal(2, glazedRaw["resource.leafwood.acorns"], "2 acorns");
        Assert(glazedRaw.ContainsKey("resource.bloomfield.nectar"), "Needs raw nectar from essence");
        Equal(2, glazedRaw["resource.bloomfield.nectar"], "2 nectar");
    }

    private static void TestMasterCakeDecomposition()
    {
        CraftingCatalog.ResetCache();

        // Master Cake = HoneyGlazedAcorns (2 Acorn + 2 Nectar)
        //              + DriedWildFruitMix (2 Raspberries + 2 MountainBlueberries)
        //              + 2 WheatFlour (2 * 3 = 6 Wheat)
        // TOTAL = 5 distinct raw materials across 3 biomes + farm, total 14 items!
        var cake = CraftingCatalog.Find("recipe.food.wild_berry_nut_cake");
        var cakeRaw = CraftingCalculator.CalculateRawBreakdown(cake);

        Equal(5, cakeRaw.Count, "Cake decomposes into exactly 5 raw ingredients");
        Equal(2, cakeRaw["resource.leafwood.acorns"], "2 acorns");
        Equal(2, cakeRaw["resource.bloomfield.nectar"], "2 nectar");
        Equal(2, cakeRaw["resource.leafwood.raspberries"], "2 raspberries");
        Equal(2, cakeRaw["resource.windheath.mountain_blueberries"], "2 blueberries");
        Equal(6, cakeRaw["resource.bloomfield.wheat"], "6 wheat");
    }

    private static void TestHerbalAndPaperDecomposition()
    {
        CraftingCatalog.ResetCache();

        // Herbal syrup = 1 nectar essence (2 nectar) + 2 rosemary + 2 juniper berries
        var syrup = CraftingCatalog.Find("recipe.herbal.forest_syrup");
        var syrupRaw = CraftingCalculator.CalculateRawBreakdown(syrup);
        Equal(3, syrupRaw.Count, "Syrup decomposes into 3 raw ingredients");
        Equal(2, syrupRaw["resource.bloomfield.nectar"], "2 nectar");
        Equal(2, syrupRaw["resource.windheath.rosemary"], "2 rosemary");
        Equal(2, syrupRaw["resource.windheath.juniper_berries"], "2 juniper");

        // Pressed flower paper = 1 bark paper (1 oak wood) + 2 wild daisies
        var pressedPaper = CraftingCatalog.Find("recipe.paper.pressed_flower_paper");
        var paperRaw = CraftingCalculator.CalculateRawBreakdown(pressedPaper);
        Equal(2, paperRaw.Count, "Pressed paper decomposes into 2 raw ingredients");
        Assert(!paperRaw.ContainsKey("resource.leafwood.fallen_bark"), "Bark paper no longer needs fallen bark");
        Equal(1, paperRaw["resource.leafwood.oak_wood"], "1 oak wood");
        Equal(2, paperRaw["resource.bloomfield.wild_daisies"], "2 wild daisies");
    }

    private static void TestFormatRawBreakdown()
    {
        CraftingCatalog.ResetCache();
        var cake = CraftingCatalog.Find("recipe.food.wild_berry_nut_cake");
        string formatted = CraftingCalculator.FormatRawBreakdown(cake);
        Assert(!string.IsNullOrEmpty(formatted), "Formatted breakdown is not empty");
        Assert(formatted.Contains("6"), "Contains 6 wheat");
        Assert(formatted.Contains("2"), "Contains 2 acorns/nectar/berries");

        // Verify resource names resolve to English names
        Equal("Honey-Glazed Acorns", CraftingCatalog.GetResourceName("resource.leafwood.honey_glazed_acorns"), "Honey glazed acorns name");
        Equal("Dried Forest Fruit Mix", CraftingCatalog.GetResourceName("resource.food.dried_wild_berries_mix"), "Fruit mix name");
        Equal("Wheat Flour", CraftingCatalog.GetResourceName("resource.plain.wheat_flour"), "Wheat flour name");
        Equal("Wheat", CraftingCatalog.GetResourceName("resource.bloomfield.wheat"), "Wheat raw name");
        Equal("Fallen Bark", CraftingCatalog.GetResourceName("resource.leafwood.fallen_bark"), "Fallen bark name");

        // Raw breakdown contains 'Wheat' rather than technical id
        Assert(formatted.Contains("Wheat"), $"Formatted breakdown must contain 'Wheat', was: {formatted}");
    }

    private static void TestWarehouseExtraItems()
    {
        CraftingCatalog.ResetCache();
        var items = CraftingCatalog.GetWarehouseExtraItems();
        Equal(25, items.Count, "GetWarehouseExtraItems must have 25 items (2 raw + 23 products)");

        var wheat = items.Find(i => i.id == "resource.bloomfield.wheat");
        Assert(wheat.id != null, "Contains wheat");
        Equal("Wheat", wheat.name, "Wheat name");
        Equal("Bloomfield", wheat.biome, "Wheat biome");
        Equal("Raw", wheat.tier, "Wheat tier");

        var bark = items.Find(i => i.id == "resource.leafwood.fallen_bark");
        Assert(bark.id != null, "Contains fallen bark");
        Equal("Fallen Bark", bark.name, "Bark name");
        Equal("Leafwood", bark.biome, "Bark biome");
        Equal("Raw", bark.tier, "Bark tier");

        int productCount = 0;
        foreach (var item in items)
        {
            if (item.id == "resource.bloomfield.wheat" ||
                item.id == "resource.leafwood.fallen_bark" ||
                item.id.StartsWith("resource.rare.", StringComparison.OrdinalIgnoreCase))
            {
                Assert(!string.IsNullOrEmpty(item.biome), $"Extra/rare {item.id} biome not empty");
                continue;
            }
            if (item.biome == "Workshop")
            {
                Assert(!string.IsNullOrEmpty(item.name), $"Product {item.id} name not empty");
                Assert(!string.IsNullOrEmpty(item.tier), $"Product {item.id} tier not empty");
                productCount++;
            }
        }
        Equal(17, productCount, "17 crafted products have biome 'Workshop'");
    }

    private sealed class FakeTimeSource : LumiWorld.Acs.TimeSystem.ITimeSource
    {
        public double UtcSeconds { get; set; } = 1_800_000_000;
        public double MonotonicSeconds { get; set; }
    }

    private static (CraftingQueueSystem queue, FakeTimeSource src, CraftingRecipeData recipe, ResourceData input) CreateQueueEnv()
    {
        var prev = typeof(CraftingQueueSystem).GetField("_instance", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)?.GetValue(null) as CraftingQueueSystem;
        if (prev != null)
            typeof(CraftingQueueSystem).GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(prev, null);
        EconomySaveSystem.Instance = new EconomySaveSystem();
        WorldLaunch.IsVisit = false;
        SaveSync.SavesSuspended = false;
        ResourceInventory.Instance.Clear();

        var input = UnityEngine.ScriptableObject.CreateInstance<ResourceData>();
        input.resourceID = "resource.leafwood.tender_leaves";
        input.resourceName = "Tender Leaves";
        input.maxStackSize = 999;

        var output = UnityEngine.ScriptableObject.CreateInstance<ResourceData>();
        output.resourceID = "resource.leafwood.tender_leaves_crispy";
        output.resourceName = "Crispy Roasted Leaves";
        output.maxStackSize = 10;

        var recipe = UnityEngine.ScriptableObject.CreateInstance<CraftingRecipeData>();
        recipe.recipeID = "recipe.test.crispy_leaves";
        recipe.recipeName = "Crispy Leaves";
        recipe.category = CraftingCategory.Food;
        recipe.isEdible = true;
        recipe.outputResource = output;
        recipe.outputAmount = 1;
        recipe.craftDurationSeconds = 5f;
        recipe.inputs = new List<ResourceStack> { new ResourceStack { resourceId = input.resourceID, amount = 3 } };

        CraftingCatalog.ResetCache();
        _ = CraftingCatalog.All;
        CraftingCatalog.RegisterRecipe(recipe);

        var src = new FakeTimeSource();
        var clock = new LumiWorld.Acs.TimeSystem.GameClock(src);
        var runtime = LumiWorld.Acs.TimeSystem.GameTimeRuntime.Instance;
        typeof(LumiWorld.Acs.TimeSystem.GameTimeRuntime).GetField("clock", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(runtime, clock);
        typeof(LumiWorld.Acs.TimeSystem.GameTimeRuntime).GetField("timers", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(runtime, new LumiWorld.Acs.TimeSystem.TimerService(clock));

        var queue = CraftingQueueSystem.Instance;
        typeof(CraftingQueueSystem).GetField("timerService", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(queue, new LumiWorld.Acs.TimeSystem.TimerService(clock));
        return (queue, src, recipe, input);
    }

    private static void TC_02_04_queue_full_no_deduct()
    {
        var (queue, _, recipe, input) = CreateQueueEnv();
        ResourceInventory.Instance.Add(input, 30);
        for (int i = 0; i < queue.MaxConcurrentJobs; i++)
            Assert(queue.TryStartCrafting(recipe, 1, out _), $"Start slot {i + 1}");
        int stockBefore = ResourceInventory.Instance.GetAmount(input.resourceID);
        bool seventh = queue.TryStartCrafting(recipe, 1, out string reason);
        Assert(!seventh, "7th job rejected");
        Equal("Crafting queue is full (6/6). Please claim completed items!", reason, "Exact queue-full message");
        Equal(stockBefore, ResourceInventory.Instance.GetAmount(input.resourceID), "Nothing deducted when queue full");
    }

    private static void TC_02_05_missing_input_no_deduct()
    {
        var (queue, _, recipe, input) = CreateQueueEnv();
        ResourceInventory.Instance.Add(input, 2); // needs 3
        bool started = queue.TryStartCrafting(recipe, 1, out string reason);
        Assert(!started, "Missing input rejects craft start");
        Equal("Not enough materials in warehouse.", reason, "Missing input reason");
        Equal(2, ResourceInventory.Instance.GetAmount(input.resourceID), "No input deducted on rejection");
        Equal(0, queue.ActiveJobs.Count, "No job queued");
    }

    private static void TC_02_06_job_completes_after_duration()
    {
        var (queue, src, recipe, input) = CreateQueueEnv();
        ResourceInventory.Instance.Add(input, 6);
        Assert(queue.TryStartCrafting(recipe, 1, out _), "Start craft job");
        Assert(!queue.ActiveJobs[0].isCompleted, "Initially running");
        src.MonotonicSeconds += 5.1;
        src.UtcSeconds += 5.1;
        typeof(CraftingQueueSystem).GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(queue, null);
        Assert(queue.ActiveJobs[0].isCompleted, "Completes after 5s duration");
    }

    private static void TC_02_07_claim_full_warehouse_then_retry()
    {
        var (queue, src, recipe, input) = CreateQueueEnv();
        ResourceInventory.Instance.Add(input, 6);
        Assert(queue.TryStartCrafting(recipe, 1, out _), "Start craft job");
        src.MonotonicSeconds += 6;
        src.UtcSeconds += 6;
        typeof(CraftingQueueSystem).GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(queue, null);
        var job = queue.ActiveJobs[0];

        // Fill output stack completely (maxStackSize = 10)
        ResourceInventory.Instance.Add(recipe.outputResource, 10);
        bool claimedFull = queue.TryClaimJob(job, out string fullReason);
        Assert(!claimedFull, "Claim refused when warehouse full");
        Equal("Warehouse full! Clear space to claim finished goods.", fullReason, "Warehouse full feedback");
        Assert(job.isCompleted && !job.isClaimed, "Job stays Completed");

        // Free 1 slot -> claim succeeds once
        ResourceInventory.Instance.TryRemoveFromAccount(new List<ResourceStack> { new ResourceStack { resourceId = recipe.outputResource.resourceID, amount = 1 } });
        Assert(queue.TryClaimJob(job, out _), "Later claim succeeds when room exists");
        Equal(10, ResourceInventory.Instance.GetAmount(recipe.outputResource.resourceID), "Output added once");
    }

    private static void TC_02_08_duplicate_claim_rejected()
    {
        var (queue, src, recipe, input) = CreateQueueEnv();
        ResourceInventory.Instance.Add(input, 3);
        Assert(queue.TryStartCrafting(recipe, 1, out _), "Start craft job");
        src.MonotonicSeconds += 6;
        src.UtcSeconds += 6;
        typeof(CraftingQueueSystem).GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(queue, null);
        var job = queue.ActiveJobs[0];
        Assert(queue.TryClaimJob(job, out _), "First claim succeeds");
        bool second = queue.TryClaimJob(job, out string reason);
        Assert(!second, "Second claim rejected");
        Equal("Items already claimed.", reason, "Duplicate claim message");
        Equal(1, ResourceInventory.Instance.GetAmount(recipe.outputResource.resourceID), "Output added once only");
    }
}
