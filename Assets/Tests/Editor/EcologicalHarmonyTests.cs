using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using LumiWorld.Acs;
using LumiWorld.Acs.Islands;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using T = LumiWorld.Acs.EcologicalTemperament;
using static LumiWorld.Acs.EcologicalHarmonyRules;

namespace LumiWorld.Tests.Editor
{
    public class EcologicalHarmonyTests
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private static ResourceProductionCatalog Catalog => AssetDatabase.LoadAssetAtPath<ResourceProductionCatalog>(
            "Assets/Acs/Data/Definitions/ResourceProductionCatalog.asset");
        private static CardData Card(string key) => Catalog.speciesRegistry.entries.Single(e => e.gddKey == key).creatureCard;

        [TestCase(T.Passive, "sparkrunner gildscarab mesamoth pyrosable prismfin vapormel cinderlotl ashplume")]
        [TestCase(T.Aggressive, "agavethorn ambersting sunquill floradiloph miraray miragelynx calderoise pyrohawk")]
        [TestCase(T.Neutral, "spriglide bramblet frondle petaluff dandrift galume heathorn lotelle craggle reedle iriwing rivlet pebbara fernkin puddleaf heliko " +
            "florawisp breezehorn silenepuff prismagale pinepang sylvaegis rilljay karstshell koipetal seraphin quetzalcroak tropiflora")]
        public void SerializedRosterMatchesSpeciesAndCard(T expected, string roster)
        {
            var catalog = Catalog;
            var keys = roster.Split(' ');
            Assert.That(keys.Distinct().Count(), Is.EqualTo(expected == T.Neutral ? 28 : 8));
            foreach (string key in keys)
            {
                var entry = catalog.speciesRegistry.entries.Single(e => e.gddKey == key);
                Assert.That(entry.ecologicalTemperament, Is.EqualTo(expected), key);
                Assert.That(entry.species.ecologicalTemperament, Is.EqualTo(expected), key);
                Assert.That(ResolveTemperament(entry.SpeciesId, catalog), Is.EqualTo(expected), key);
                Assert.That(ResolveTemperament(entry.creatureCard, catalog), Is.EqualTo(expected), key);
                if (expected == T.Neutral) continue;
                Assert.That(entry.creatureCard.animalSpeciesData, Is.SameAs(entry.species));
                Assert.That(AssetDatabase.GetAssetPath(entry.species),
                    Is.EqualTo($"Assets/Data/Species/{entry.displayName}Species.asset"));
            }
        }

        [Test]
        public void RegistryFallbackDoesNotOverrideAnExplicitNeutralOrCreateUnknownSpecies()
        {
            var catalog = ScriptableObject.CreateInstance<ResourceProductionCatalog>();
            var registry = ScriptableObject.CreateInstance<SpeciesMappingRegistry>();
            var species = ScriptableObject.CreateInstance<AnimalSpeciesData>();
            var card = ScriptableObject.CreateInstance<CardData>();
            try
            {
                catalog.speciesRegistry = registry;
                card.cardID = "creature_future";
                var entry = new SpeciesMappingEntry { gddKey = "future", creatureCard = card, ecologicalTemperament = T.Passive };
                registry.entries.Add(entry);
                Assert.That(ResolveTemperament("FUTURE", catalog), Is.EqualTo(T.Passive));
                Assert.That(ResolveTemperament(card, catalog), Is.EqualTo(T.Passive));
                entry.species = species;
                Assert.That(ResolveTemperament("future", catalog), Is.EqualTo(T.Neutral));
                species.ecologicalTemperament = T.Aggressive;
                Assert.That(ResolveTemperament(card, catalog), Is.EqualTo(T.Aggressive));
                Assert.That(ResolveTemperament("pinepang", catalog), Is.EqualTo(T.Neutral));
                Assert.That(registry.entries.Count, Is.EqualTo(1));
                Assert.That(ResolveTemperament((CardData)null), Is.EqualTo(T.Neutral));
                Assert.That(ResolveTemperament("unknown"), Is.EqualTo(T.Neutral));
            }
            finally
            {
                Object.DestroyImmediate(card);
                Object.DestroyImmediate(species);
                Object.DestroyImmediate(registry);
                Object.DestroyImmediate(catalog);
            }
        }

        private static T Resolve(string id) => id == "p" ? T.Passive : id == "a" ? T.Aggressive : T.Neutral;
        private static HabitatState Habitat(string ids) => new HabitatState
        {
            habitatId = "biome",
            residents = ids.Select(c => new HabitatResident { speciesId = c.ToString() }).ToList()
        };

        [TestCase("", 0, 0, false, T.Neutral)]
        [TestCase("nn", 0, 0, false, T.Neutral)]
        [TestCase("pp", 2, 0, false, T.Passive)]
        [TestCase("aa", 0, 2, false, T.Aggressive)]
        [TestCase("np", 1, 0, false, T.Passive)]
        [TestCase("na", 0, 1, false, T.Aggressive)]
        [TestCase("pa", 1, 1, true, T.Neutral)]
        [TestCase("pnpa", 2, 1, true, T.Passive)]
        [TestCase("anpa", 1, 2, true, T.Aggressive)]
        public void EvaluationAndAllIncomingTemperaments(string ids, int passive, int aggressive, bool discord, T dominant)
        {
            var habitat = Habitat(ids);
            var result = EvaluateHabitat(habitat, Resolve);
            Assert.That(result.isDiscord, Is.EqualTo(discord));
            Assert.That(result.passiveCount, Is.EqualTo(passive));
            Assert.That(result.aggressiveCount, Is.EqualTo(aggressive));
            Assert.That(result.dominantTemperament, Is.EqualTo(dominant));
            CheckIncoming(T.Neutral, false);
            CheckIncoming(T.Passive, ids.Contains("a"));
            CheckIncoming(T.Aggressive, ids.Contains("p"));

            void CheckIncoming(T incoming, bool warn)
            {
                Assert.That(WouldPlacementCauseDiscord(habitat, incoming, Resolve, out var message), Is.EqualTo(warn));
                Assert.That(message, Is.EqualTo(warn ? "Conflict: mixes Passive & Aggressive (0% yield)" : string.Empty));
            }
        }

        [Test]
        public void ProductionStopsAndResumesAtResidencyBoundaryWithoutLosingSlotsOrCarry()
        {
            var root = new GameObject("Test habitat");
            try
            {
                var manager = root.AddComponent<HabitatRuntimeManager>();
                var runtime = root.AddComponent<ResourceProductionRuntime>();
                typeof(HabitatRuntimeManager).GetField("catalog", Private).SetValue(manager, Catalog);
                typeof(ResourceProductionRuntime).GetField("habitatManager", Private).SetValue(runtime, manager);
                var apply = typeof(ResourceProductionRuntime).GetMethod("ApplyDisasterProductivity", Private);
                var fingerprint = typeof(ResourceProductionRuntime).GetMethod("BuildDisasterFingerprint", Private);
                var habitat = Habitat("");
                habitat.residents.Add(new HabitatResident { speciesId = "sparkrunner" });
                habitat.EnsureSlots();
                var slot = habitat.GetSlot(ResourceTier.Tier1, 0);
                slot.selectedResourceId = "chosen";
                typeof(HabitatRuntimeManager).GetField("habitats", Private).SetValue(manager, new List<HabitatState> { habitat });
                var ledger = new ProductionLedger();
                void Sync(double now)
                {
                    ledger.Synchronize(manager.Habitats, h =>
                    {
                        var rates = new List<ProductionSlotRate> {
                            new ProductionSlotRate { resourceId = slot.selectedResourceId, unitsPerMinute = 3, bufferCap = 100 },
                            new ProductionSlotRate { resourceId = "other", unitsPerMinute = 5, bufferCap = 100 }
                        };
                        return (List<ProductionSlotRate>)apply.Invoke(runtime, new object[] { h, rates });
                    }, now);
                }

                Sync(0);
                var before = (string)fingerprint.Invoke(runtime, null);
                Assert.That(before, Does.Not.Contain("D=1;"));
                habitat.residents.Add(new HabitatResident { speciesId = "ambersting" });
                Sync(30);
                Assert.That((string)fingerprint.Invoke(runtime, null), Does.Contain("D=1;"));
                var state = ledger.Find(habitat.habitatId);
                Assert.That(state.rates.Count, Is.EqualTo(2));
                foreach (var rate in state.rates)
                {
                    Assert.That(rate.unitsPerMinute, Is.Zero);
                    Assert.That(rate.reason, Is.EqualTo("Ecological Discord: separate Passive & Aggressive creatures (0%)."));
                }
                ledger.Settle(90);
                ledger.AccrueOffline(3600, 90);
                Assert.That(state.FindBuffer("chosen").amount, Is.EqualTo(1));
                Assert.That(state.FindBuffer("chosen").fractionalCarry, Is.EqualTo(0.5));
                habitat.residents.RemoveAt(1);
                Sync(90);
                Assert.That(fingerprint.Invoke(runtime, null), Is.EqualTo(before));
                Assert.That(slot.selectedResourceId, Is.EqualTo("chosen"));
                Assert.That(state.rates[0].unitsPerMinute, Is.EqualTo(3));
                ledger.Settle(120);
                ledger.AccrueOffline(60, 120);
                Assert.That(state.FindBuffer("chosen").amount, Is.EqualTo(6));
                Assert.That(state.FindBuffer("other").amount, Is.EqualTo(10));
            }
            finally { Object.DestroyImmediate(root); }
        }

        private sealed class TestAccess : IIslandAccessStore
        {
            public bool unlocked;
            public IslandAccessStage Read(string id) => id == "desert" && unlocked
                ? IslandAccessStage.Unlocked : IslandAccessStage.Hidden;
            public bool TryDiscover(string id) => false;
            public IslandUnlockResult TryPurchase(string id, int coins) => IslandUnlockResult.NotDiscovered;
        }

        [TestCase("sparkrunner", "Safe with Passive only")]
        [TestCase("ambersting", "Safe with Aggressive only")]
        [TestCase("bramblet", "Safe with any creature")]
        public void DeckAndStaticCopyRespectVisibilityAndHover(string key, string hint)
        {
            var previous = IslandRuntimeManager.Instance;
            var root = new GameObject("Test deck", typeof(RectTransform), typeof(Canvas));
            try
            {
                var islands = root.AddComponent<IslandRuntimeManager>();
                var store = new TestAccess();
                typeof(IslandRuntimeManager).GetField("access", Private).SetValue(islands, new IslandAccessService(store));
                typeof(IslandRuntimeManager).GetProperty("Instance").SetValue(null, islands);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefab/Card/card.prefab");
                var ui = Object.Instantiate(prefab, root.transform).GetComponent<CardUI>();
                var card = Card(key);
                ui.Setup(card);
                if (key == "bramblet")
                {
                    ui.OnPointerEnter(null);
                    Assert.That(ui.transform.Find("TemperamentBadge"), Is.Null);
                    Assert.That(ui.transform.Find("TemperamentBubble"), Is.Null);
                    ui.OnPointerExit(null);
                    store.unlocked = true;
                    typeof(IslandRuntimeManager).GetMethod("OnAccessChanged", Private).Invoke(islands,
                        new object[] { "desert", IslandAccessStage.Unlocked });
                }

                var badge = (RectTransform)ui.transform.Find("TemperamentBadge");
                Assert.That(badge.gameObject.activeSelf, Is.True);
                Assert.That(badge.anchoredPosition, Is.EqualTo(new Vector2(11, 11)));
                Assert.That(badge.sizeDelta, Is.EqualTo(new Vector2(26, 26)));
                Assert.That(badge.anchorMin, Is.EqualTo(Vector2.zero));
                Assert.That(badge.anchorMax, Is.EqualTo(Vector2.zero));
                Assert.That(badge.pivot, Is.EqualTo(Vector2.zero));
                var sprite = badge.GetComponent<Image>().sprite;
                Assert.That(sprite.name, Is.EqualTo(ResolveTemperament(card).ToString()));
                Assert.That(badge.GetComponent<Image>().raycastTarget, Is.False);
                ui.Refresh();
                Assert.That(badge.GetComponent<Image>().sprite, Is.SameAs(sprite));
                ui.OnPointerEnter(null);
                var bubble = (RectTransform)ui.transform.Find("TemperamentBubble");
                Assert.That(bubble.gameObject.activeSelf, Is.True);
                Assert.That(bubble.anchorMin, Is.EqualTo(new Vector2(0.5f, 1f)));
                Assert.That(bubble.GetSiblingIndex(), Is.EqualTo(ui.transform.childCount - 1));
                Assert.That(bubble.GetComponentInChildren<TMP_Text>().text, Is.EqualTo(hint));
                Assert.That(bubble.GetComponentsInChildren<Graphic>().Any(g => g.raycastTarget), Is.False);
                ui.OnPointerExit(null);
                Assert.That(bubble.gameObject.activeSelf, Is.False);
                ui.OnPointerEnter(null);
                // EditMode does not dispatch MonoBehaviour lifecycle events on this prefab.
                typeof(CardUI).GetMethod("OnDisable", Private).Invoke(ui, null);
                Assert.That(bubble.gameObject.activeSelf, Is.False);
                typeof(CardUI).GetMethod("OnEnable", Private).Invoke(ui, null);
                typeof(CardDrag).GetProperty("IsDragging").SetValue(ui.GetComponent<CardDrag>(), true);
                ui.OnPointerEnter(null);
                Assert.That(bubble.gameObject.activeSelf, Is.False);

                var copy = CardUI.CreateVisualCopy(root.transform, card);
                Assert.That(copy.Find("TemperamentBadge"), Is.Null);
                Assert.That(copy.Find("TemperamentBubble"), Is.Null);
                ui.Setup(null);
                Assert.That(badge.gameObject.activeSelf, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(root);
                typeof(IslandRuntimeManager).GetProperty("Instance").SetValue(null, previous);
            }
        }

        [Test]
        public void RebindingToTerrainOrOptingOutHidesBothOverlays()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefab/Card/card.prefab");
            var ui = Object.Instantiate(prefab).GetComponent<CardUI>();
            try
            {
                var card = Card("ambersting");
                ui.Setup(card);
                ui.OnPointerEnter(null);
                var badge = ui.transform.Find("TemperamentBadge").gameObject;
                var bubble = ui.transform.Find("TemperamentBubble").gameObject;
                ui.Setup(Catalog.habitats.First(h => h != null).natureCard);
                Assert.That(badge.activeSelf || bubble.activeSelf, Is.False);
                ui.Setup(card);
                Assert.That(badge.activeSelf && bubble.activeSelf, Is.True);
                typeof(CardUI).GetField("showTemperamentBadge", Private).SetValue(ui, false);
                ui.Refresh();
                Assert.That(badge.activeSelf || bubble.activeSelf, Is.False);
            }
            finally { Object.DestroyImmediate(ui.gameObject); }
        }

        [Test]
        public void PlacementPreviewWarningClearsAndNeverOverridesInvalidPlacement()
        {
            var root = new GameObject("Preview", typeof(RectTransform), typeof(Canvas));
            try
            {
                var hud = root.AddComponent<HexPlacementPreviewHUD>();
                typeof(HexPlacementPreviewHUD).GetMethod("BuildHUD", Private).Invoke(hud, null);
                var note = root.transform.Find("P04_PlacementTooltipPill/InlineError").GetComponent<TMP_Text>();
                var card = Card("ambersting");
                hud.UpdatePlacementPreview(card, default, true, "", 1, 0, true, PlacementWarning);
                Assert.That(note.text, Is.EqualTo("! Conflict: mixes Passive & Aggressive (0% yield)"));
                var warningColor = note.color;
                hud.UpdatePlacementPreview(card, default, false, "Blocked", 1, 0, true, PlacementWarning);
                Assert.That(note.text, Is.EqualTo("Blocked"));
                Assert.That(note.color, Is.Not.EqualTo(warningColor));
                hud.UpdatePlacementPreview(card, default, true, "", 1, 0, true);
                Assert.That(note.gameObject.activeSelf, Is.False);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void WildPackAndDiscordUseOneAlertRow()
        {
            var root = new GameObject("P05", typeof(RectTransform));
            try
            {
                var panel = root.AddComponent<HabitatCreaturePanelUI>();
                var type = typeof(HabitatCreaturePanelUI);
                type.GetField("panelListRect", Private).SetValue(panel, root.transform);
                var wild = new GameObject("WildPackAlertBanner", typeof(RectTransform)).transform;
                wild.SetParent(root.transform);
                var discord = new GameObject("HarmonyDiscordBanner", typeof(RectTransform)).transform;
                discord.SetParent(root.transform);
                type.GetField("wildPackAlertRect", Private).SetValue(panel, wild);
                type.GetField("harmonyDiscordRect", Private).SetValue(panel, discord);
                float Layout(bool occupied, bool conflict)
                {
                    type.GetMethod("UpdatePanel1DynamicLayout", Private).Invoke(panel, new object[] { 2, occupied, conflict, false, 0f, false });
                    Assert.That(wild.gameObject.activeSelf, Is.EqualTo(occupied));
                    Assert.That(discord.gameObject.activeSelf, Is.EqualTo(conflict && !occupied));
                    return ((RectTransform)root.transform).sizeDelta.y;
                }
                float normal = Layout(false, false);
                float alert = Layout(false, true);
                Assert.That(alert, Is.GreaterThan(normal));
                Assert.That(Layout(true, true), Is.EqualTo(alert));
                Assert.That(Layout(true, false), Is.EqualTo(alert));
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
