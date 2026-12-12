using LumiWorld.Acs.Islands;
using UnityEditor;
using UnityEngine;

internal static class Island3PlayTestMenu
{
    private const string IslandId = "desert";
    private const string DiscoverPath = "LumiWorld/Island 3/Discover or Focus (QA profile)";
    private const string SupplyPath = "LumiWorld/Island 3/Grant Test Cards (QA profile)";

    [MenuItem(DiscoverPath, true)]
    [MenuItem(SupplyPath, true)]
    private static bool CanTest() => EditorApplication.isPlaying && Application.productName == "Island3QA" &&
        !SaveSlot.IsAccount && !WorldLaunch.IsVisit && IslandRuntimeManager.Instance != null;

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
        var island = IslandRuntimeManager.Instance.Catalog.Find(IslandId);
        if (island == null || CardDeskController.Instance?.HandReady != true) return;
        foreach (var card in island.startingNature) CardDeskController.Instance.AddCardsWithoutSaving(card, 10);
        foreach (var card in island.startingTools) CardDeskController.Instance.AddCardsWithoutSaving(card, card.IsTerraformTool() ? 1 : 12);
        EconomySaveSystem.Instance?.MarkDirty();
    }
}
