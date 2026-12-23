using System.Text;
using LumiWorld.Acs;
using LumiWorld.Acs.Islands;
using UnityEditor;
using UnityEngine;

internal static class Island12WeatherPlayTestMenu
{
    private const string Root = "LumiWorld/Island 1 & 2 Weather/";
    private const string FocusStarterPath = Root + "Focus Starter Island";
    private const string FocusWetPath = Root + "Discover or Focus Wet Island";
    private const string GrantCardsPath = Root + "Grant Weather Test Cards (Rain + Pouring Rain + Rainbow Sunbreak + Revival)";

    private const string SpawnRainSquallPath = Root + "Starter (Island 1)/Spawn Rain Squall (Tier 1)";
    private const string SpawnDroughtPath = Root + "Starter (Island 1)/Spawn Drought (Tier 2)";
    private const string SpawnForestFirePath = Root + "Starter (Island 1)/Spawn Forest Fire (Tier 3)";

    private const string SpawnDampMistPath = Root + "Wet (Island 2)/Spawn Damp Mist (Tier 1)";
    private const string SpawnCyclonePath = Root + "Wet (Island 2)/Spawn Cyclone (Tier 2)";
    private const string SpawnMonsoonTempestPath = Root + "Wet (Island 2)/Spawn Monsoon Tempest (Tier 3)";

    private const string ClearAllPath = Root + "Clear All Active Disasters";
    private const string LogStatusPath = Root + "Log Active Disasters & Island 1-2 Status";

    private static readonly string[] TestCardPaths =
    {
        "Assets/Data/Cards/Rain.asset",
        "Assets/Data/Cards/PouringRain.asset",
        "Assets/Data/Cards/RainbowSunbreak.asset",
        "Assets/Data/Cards/DivineRevival.asset"
    };

    [MenuItem(FocusStarterPath, true)]
    [MenuItem(FocusWetPath, true)]
    [MenuItem(GrantCardsPath, true)]
    [MenuItem(SpawnRainSquallPath, true)]
    [MenuItem(SpawnDroughtPath, true)]
    [MenuItem(SpawnForestFirePath, true)]
    [MenuItem(SpawnDampMistPath, true)]
    [MenuItem(SpawnCyclonePath, true)]
    [MenuItem(SpawnMonsoonTempestPath, true)]
    [MenuItem(ClearAllPath, true)]
    [MenuItem(LogStatusPath, true)]
    private static bool CanTest() =>
        EditorApplication.isPlaying && !SaveSlot.IsAccount && !WorldLaunch.IsVisit && IslandRuntimeManager.Instance != null;

    [MenuItem(FocusStarterPath, priority = 10)]
    private static void FocusStarter()
    {
        if (!CanTest()) return;
        IslandRuntimeManager.Instance.FocusIsland("starter");
    }

    [MenuItem(FocusWetPath, priority = 11)]
    private static void FocusOrDiscoverWet()
    {
        if (!CanTest()) return;
        var islands = IslandRuntimeManager.Instance;
        if (islands.Stage("wet") == IslandAccessStage.Hidden) islands.DiscoverForEditor("wet");
        else islands.FocusIsland("wet");
    }

    [MenuItem(GrantCardsPath, priority = 12)]
    private static void GrantWeatherCards()
    {
        if (!CanTest()) return;
        var hand = CardDeskController.Instance;
        if (hand == null || !hand.HandReady)
        {
            Debug.LogWarning("[Island12WeatherQA] CardDeskController is not ready.");
            return;
        }

        int granted = 0;
        foreach (string path in TestCardPaths)
        {
            CardData card = AssetDatabase.LoadAssetAtPath<CardData>(path);
            if (card == null) continue;
            hand.AddCardsWithoutSaving(card, 10);
            granted++;
        }

        EconomySaveSystem.Instance?.MarkDirty();
        Debug.Log($"[Island12WeatherQA] Granted x10 each of {granted}/{TestCardPaths.Length} weather test cards into hand.");
    }

    [MenuItem(SpawnRainSquallPath, priority = 20)]
    private static void SpawnRainSquall()
    {
        if (CanTest() && DisasterRuntimeManager.TryGetActive(out var d)) d.TestSpawnRainSquall();
    }

    [MenuItem(SpawnDroughtPath, priority = 21)]
    private static void SpawnDrought()
    {
        if (CanTest() && DisasterRuntimeManager.TryGetActive(out var d)) d.TestSpawnDrought();
    }

    [MenuItem(SpawnForestFirePath, priority = 22)]
    private static void SpawnForestFire()
    {
        if (CanTest() && DisasterRuntimeManager.TryGetActive(out var d)) d.TestSpawnForestFire();
    }

    [MenuItem(SpawnDampMistPath, priority = 30)]
    private static void SpawnDampMist()
    {
        if (CanTest() && DisasterRuntimeManager.TryGetActive(out var d)) d.TestSpawnDampMist();
    }

    [MenuItem(SpawnCyclonePath, priority = 31)]
    private static void SpawnCyclone()
    {
        if (CanTest() && DisasterRuntimeManager.TryGetActive(out var d)) d.TestSpawnCyclone();
    }

    [MenuItem(SpawnMonsoonTempestPath, priority = 32)]
    private static void SpawnMonsoonTempest()
    {
        if (CanTest() && DisasterRuntimeManager.TryGetActive(out var d)) d.TestSpawnMonsoonTempest();
    }

    [MenuItem(ClearAllPath, priority = 50)]
    private static void ClearAll()
    {
        if (CanTest() && DisasterRuntimeManager.TryGetActive(out var d)) d.TestClearAll();
    }

    [MenuItem(LogStatusPath, priority = 51)]
    private static void LogStatus()
    {
        if (!CanTest() || !DisasterRuntimeManager.TryGetActive(out var d))
        {
            Debug.LogWarning("[Island12WeatherQA] DisasterRuntimeManager is not active.");
            return;
        }

        var islands = IslandRuntimeManager.Instance;
        bool wetUnlocked = islands != null && islands.IsUnlocked("wet");
        bool desertUnlocked = islands != null && islands.IsUnlocked("desert");
        bool frostUnlocked = islands != null && islands.IsUnlocked("frost");
        var fireRule = d.Balance != null ? d.Balance.GetRule(DisasterKind.ForestFire) : null;
        float fireEffWeight = d.Balance != null ? d.Balance.ResolveEffectiveWeight(fireRule, desertUnlocked) : 0f;

        var sb = new StringBuilder();
        sb.Append($"[Island12WeatherQA] ActiveIsland={islands?.ActiveIslandId} | Unlocked(wet={wetUnlocked}, desert={desertUnlocked}, frost={frostUnlocked})");
        sb.Append($" | ForestFireEffWeight={fireEffWeight:0.00} | ActiveDisasters={d.ActiveDisasters.Count}");
        for (int i = 0; i < d.ActiveDisasters.Count; i++)
        {
            var inst = d.ActiveDisasters[i];
            if (inst == null) continue;
            sb.Append($"\n  - {inst.instanceId} ({DisasterCatalog.DisplayName(inst.kind)}) origin={inst.origin} remaining={inst.remainingSeconds:0.0}s visitor={inst.isFromVisitor}");
        }
        Debug.Log(sb.ToString());
    }
}
