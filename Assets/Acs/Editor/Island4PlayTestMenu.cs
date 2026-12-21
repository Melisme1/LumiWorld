using System.Collections.Generic;
using LumiWorld.Acs;
using LumiWorld.Acs.Islands;
using UnityEditor;
using UnityEngine;

internal static class Island4PlayTestMenu
{
    private const string IslandId = "frost";
    private const string DiscoverPath = "LumiWorld/Island 4/Discover or Focus Frostveil";
    private const string SupplyPath = "LumiWorld/Island 4/Grant Frostveil Test Cards (All 4 Biomes + 8 Creatures + Warmth)";
    private const string SpawnIcePath = "LumiWorld/Island 4/Spawn Growing Ice Block on Frostveil";
    private const string ClearIcePath = "LumiWorld/Island 4/Clear All Frostveil Ice Blocks & Chill";
    private const string LogThermalPath = "LumiWorld/Island 4/Log Frostveil Chill & Thermal Status";
    private const string SpawnFrostGalePath = "LumiWorld/Island 4/Disasters/Spawn Frost Gale (Tier 1)";
    private const string SpawnBlizzardPath = "LumiWorld/Island 4/Disasters/Spawn Blizzard (Tier 2)";
    private const string SpawnHailstormPath = "LumiWorld/Island 4/Disasters/Spawn Hailstorm (Tier 3)";
    private const string PreviewFrostGaleOverlayPath = "LumiWorld/Island 4/Preview Overlay/Mode 3 - Frost Gale";
    private const string PreviewBlizzardOverlayPath = "LumiWorld/Island 4/Preview Overlay/Mode 4 - Blizzard";
    private const string PreviewHailstormOverlayPath = "LumiWorld/Island 4/Preview Overlay/Mode 5 - Hailstorm";
    private const string InfectFrostSeverePath = "LumiWorld/Island 4/Illness (Phase 5C)/Infect Random Resident (Severe Frost Cold - Island 4)";
    private const string InfectStarterColdPath = "LumiWorld/Island 4/Illness (Phase 5C)/Infect Random Resident (Normal Cold - Starter)";
    private const string InfectHeatFeverPath = "LumiWorld/Island 4/Illness (Phase 5C)/Infect Random Resident (Heat Fever - Island 3)";
    private const string InfectGeneralDampPath = "LumiWorld/Island 4/Illness (Phase 5C)/Infect Random Resident (Damp Chill - Starter or Wet)";
    private const string ForceContagionPath = "LumiWorld/Island 4/Illness (Phase 5C)/Force 1 Biome Contagion Tick";
    private const string GrantMedicinesPath = "LumiWorld/Island 4/Illness (Phase 5C)/Grant All Test Medicines (x5 each)";
    private const string LogIllnessStatusPath = "LumiWorld/Island 4/Illness (Phase 5C)/Log 4-Island Illness Status";

    private static readonly string[] TestCardPaths =
    {
        "Assets/Data/Cards/Crystalglade.asset",
        "Assets/Data/Cards/Frostspire.asset",
        "Assets/Data/Cards/Driftfloe.asset",
        "Assets/Data/Cards/Aurorafield.asset",
        "Assets/Data/Cards/ThermalWarmth.asset",
        "Assets/Data/Cards/Creature/Rimechime.asset",
        "Assets/Data/Cards/Creature/Glacistalk.asset",
        "Assets/Data/Cards/Creature/Narvelis.asset",
        "Assets/Data/Cards/Creature/Laprism.asset",
        "Assets/Data/Cards/Creature/Yukiveil.asset",
        "Assets/Data/Cards/Creature/Smilofrost.asset",
        "Assets/Data/Cards/Creature/Auroradon.asset",
        "Assets/Data/Cards/Creature/Cresselune.asset"
    };

    [MenuItem(DiscoverPath, true)]
    [MenuItem(SupplyPath, true)]
    [MenuItem(SpawnIcePath, true)]
    [MenuItem(ClearIcePath, true)]
    [MenuItem(LogThermalPath, true)]
    [MenuItem(SpawnFrostGalePath, true)]
    [MenuItem(SpawnBlizzardPath, true)]
    [MenuItem(SpawnHailstormPath, true)]
    [MenuItem(PreviewFrostGaleOverlayPath, true)]
    [MenuItem(PreviewBlizzardOverlayPath, true)]
    [MenuItem(PreviewHailstormOverlayPath, true)]
    [MenuItem(InfectFrostSeverePath, true)]
    [MenuItem(InfectStarterColdPath, true)]
    [MenuItem(InfectHeatFeverPath, true)]
    [MenuItem(InfectGeneralDampPath, true)]
    [MenuItem(ForceContagionPath, true)]
    [MenuItem(GrantMedicinesPath, true)]
    [MenuItem(LogIllnessStatusPath, true)]
    private static bool CanTest() => EditorApplication.isPlaying && !SaveSlot.IsAccount && !WorldLaunch.IsVisit && IslandRuntimeManager.Instance != null;

    [MenuItem(DiscoverPath)]
    private static void Discover()
    {
        if (!CanTest()) return;
        var islands = IslandRuntimeManager.Instance;
        if (islands.Stage(IslandId) == IslandAccessStage.Hidden) islands.DiscoverForEditor(IslandId);
        else islands.FocusIsland(IslandId);
    }

    [MenuItem(SupplyPath)]
    private static void GiveCards()
    {
        if (!CanTest()) return;
        var hand = CardDeskController.Instance;
        if (hand == null || !hand.HandReady) return;

        int granted = 0;
        foreach (string path in TestCardPaths)
        {
            CardData card = AssetDatabase.LoadAssetAtPath<CardData>(path);
            if (card == null) continue;
            int qty = card.cardType == CardType.Creature ? 2 : 10;
            hand.AddCardsWithoutSaving(card, qty);
            if (card.cardType == CardType.Creature)
                EconomySaveSystem.Instance?.MarkCreatureDiscovered(card.EffectiveCardId);
            granted++;
        }

        EconomySaveSystem.Instance?.MarkDirty();
        Debug.Log($"[Island4PlayTest] Granted {granted} Frostveil test card types into hand.");
    }

    [MenuItem(SpawnIcePath)]
    private static void SpawnIceBlock()
    {
        if (!CanTest()) return;
        if (!DisasterRuntimeManager.TryGetActive(out var disaster))
        {
            Debug.LogWarning("[Island4PlayTest] DisasterRuntimeManager is not active.");
            return;
        }
        disaster.TestSpawnFrostIceBlock();
    }

    [MenuItem(ClearIcePath)]
    private static void ClearIceBlocks()
    {
        if (!CanTest()) return;
        if (!DisasterRuntimeManager.TryGetActive(out var disaster))
        {
            Debug.LogWarning("[Island4PlayTest] DisasterRuntimeManager is not active.");
            return;
        }
        disaster.TestClearFrostIceBlocks();
    }

    [MenuItem(LogThermalPath)]
    private static void LogThermalStatus()
    {
        if (!CanTest()) return;
        if (!DisasterRuntimeManager.TryGetActive(out var disaster))
        {
            Debug.LogWarning("[Island4PlayTest] DisasterRuntimeManager is not active.");
            return;
        }

        var iceBlocks = new List<HexCoordinates>();
        var chilledTiles = new List<GameObject>();
        var shieldedTiles = new List<GameObject>();
        disaster.FillActiveFrostIceBlocks(iceBlocks);
        disaster.FillChilledTiles(chilledTiles);
        disaster.FillWarmthShieldedTiles(shieldedTiles);

        int maxCap = disaster.Balance != null ? disaster.Balance.frostIceMaxActiveBlocks : 6;
        Debug.Log(
            $"[Island4PlayTest] Frostveil Thermal Status | IceBlocks={iceBlocks.Count}/{maxCap} | " +
            $"ChilledTiles={chilledTiles.Count} | WarmthShieldedTiles={shieldedTiles.Count} | " +
            $"NextAutoSpawnIn={disaster.NextFrostIceSpawnInSeconds:0.0}s");
    }

    [MenuItem(SpawnFrostGalePath)]
    private static void SpawnFrostGale()
    {
        if (CanTest() && DisasterRuntimeManager.TryGetActive(out var d)) d.TestSpawnFrostGale();
    }

    [MenuItem(SpawnBlizzardPath)]
    private static void SpawnBlizzard()
    {
        if (CanTest() && DisasterRuntimeManager.TryGetActive(out var d)) d.TestSpawnBlizzard();
    }

    [MenuItem(SpawnHailstormPath)]
    private static void SpawnHailstorm()
    {
        if (CanTest() && DisasterRuntimeManager.TryGetActive(out var d)) d.TestSpawnHailstorm();
    }

    [MenuItem(PreviewFrostGaleOverlayPath)]
    private static void PreviewFrostGaleOverlay() =>
        IslandAtmosphericEdgeOverlayUI.TryPreviewOverlay(DisasterKind.FrostGale);

    [MenuItem(PreviewBlizzardOverlayPath)]
    private static void PreviewBlizzardOverlay() =>
        IslandAtmosphericEdgeOverlayUI.TryPreviewOverlay(DisasterKind.Blizzard);

    [MenuItem(PreviewHailstormOverlayPath)]
    private static void PreviewHailstormOverlay() =>
        IslandAtmosphericEdgeOverlayUI.TryPreviewOverlay(DisasterKind.Hailstorm);

    [MenuItem(InfectFrostSeverePath)]
    private static void InfectFrostSevere() =>
        RunTestInfect(CreatureIllnessKind.FrostCold, CreatureIllnessSeverity.Severe, HabitatIsland.Frost);

    [MenuItem(InfectStarterColdPath)]
    private static void InfectStarterCold() =>
        RunTestInfect(CreatureIllnessKind.FrostCold, CreatureIllnessSeverity.Normal, HabitatIsland.Starter);

    [MenuItem(InfectHeatFeverPath)]
    private static void InfectHeatFever() =>
        RunTestInfect(CreatureIllnessKind.HeatFever, CreatureIllnessSeverity.Normal, HabitatIsland.Arid);

    [MenuItem(InfectGeneralDampPath)]
    private static void InfectGeneralDamp() =>
        RunTestInfect(CreatureIllnessKind.GeneralDamp, CreatureIllnessSeverity.Normal, HabitatIsland.Starter);

    private static void RunTestInfect(CreatureIllnessKind kind, CreatureIllnessSeverity severity, HabitatIsland island)
    {
        if (!CanTest()) return;
        var runtime = ResourceProductionRuntime.Instance;
        if (runtime == null) { Debug.LogWarning("[Island4PlayTest] ResourceProductionRuntime not active."); return; }
        bool ok = runtime.TestInfectRandomResident(kind, severity, island, out _, out string msg);
        if (ok) Debug.Log($"[Island4PlayTest] {msg}");
        else Debug.LogWarning($"[Island4PlayTest] {msg}");
    }

    [MenuItem(ForceContagionPath)]
    private static void ForceContagion()
    {
        if (!CanTest()) return;
        var runtime = ResourceProductionRuntime.Instance;
        if (runtime == null) { Debug.LogWarning("[Island4PlayTest] ResourceProductionRuntime not active."); return; }
        int spreadCount = runtime.TestForceContagionStep();
        Debug.Log($"[Island4PlayTest] Forced contagion step: {spreadCount} resident(s) newly infected.");
    }

    [MenuItem(GrantMedicinesPath)]
    private static void GrantAllMedicines()
    {
        if (!CanTest()) return;
        var inv = ResourceInventory.Instance;
        if (inv == null) { Debug.LogWarning("[Island4PlayTest] ResourceInventory not active."); return; }

        string[] medIds =
        {
            CreatureIllnessSettings.HerbalFlowerPowderId,
            CreatureIllnessSettings.ForestHerbalSyrupId,
            CreatureIllnessSettings.LotusMintTeaId,
            CreatureIllnessSettings.SylvanElixirId,
            CreatureIllnessSettings.SaffronCactusElixirId,
            CreatureIllnessSettings.DesertMyrrhIncenseId,
            CreatureIllnessSettings.HearthBellWarmingTonicId,
            CreatureIllnessSettings.AuroraPanaceaElixirId
        };

        int addedTypes = 0;
        foreach (string id in medIds)
        {
            ResourceData res = ResourceCatalog.Find(id) ?? LumiWorld.Economy.Crafting.CraftingCatalog.GetResource(id);
            if (res == null) continue;
            if (inv.Add(res, 5) > 0) addedTypes++;
        }
        EconomySaveSystem.Instance?.SaveNow();
        Debug.Log($"[Island4PlayTest] Granted +5 each of {addedTypes}/{medIds.Length} Herbal medicines into Warehouse.");
    }

    [MenuItem(LogIllnessStatusPath)]
    private static void LogIllnessStatus()
    {
        if (!CanTest()) return;
        var runtime = ResourceProductionRuntime.Instance;
        if (runtime == null) { Debug.LogWarning("[Island4PlayTest] ResourceProductionRuntime not active."); return; }
        Debug.Log(runtime.BuildIllnessDiagnosticSummary());
    }
}
