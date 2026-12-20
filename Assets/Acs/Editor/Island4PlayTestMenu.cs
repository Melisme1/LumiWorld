using LumiWorld.Acs.Islands;
using UnityEditor;
using UnityEngine;

internal static class Island4PlayTestMenu
{
    private const string IslandId = "frost";
    private const string DiscoverPath = "LumiWorld/Island 4/Discover or Focus Frostveil";
    private const string SupplyPath = "LumiWorld/Island 4/Grant Frostveil Test Cards (All 4 Biomes + 8 Creatures + Warmth)";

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
}
