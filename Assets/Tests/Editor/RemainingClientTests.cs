using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using LumiWorld.Acs;
using NUnit.Framework;
using UnityEngine;

namespace LumiWorld.Tests.Editor
{
    [TestFixture]
    public class RemainingClientTests
    {
        private readonly List<GameObject> createdObjects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            WorldLaunch.OpenOwn("test_owner");
            foreach (var go in createdObjects)
            {
                if (go != null) UnityEngine.Object.DestroyImmediate(go);
            }
            createdObjects.Clear();
        }

        private GameObject Track(GameObject go)
        {
            createdObjects.Add(go);
            return go;
        }

        // ------------------------------------------------------------------
        // DEF-R-05: Controls help matches actual gestures
        // ------------------------------------------------------------------
        [Test]
        public void DEF_R_05_GameSettingsUI_ControlsMatchActualGestures()
        {
            var field = typeof(GameSettingsUI).GetField("ControlRows", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(field, Is.Not.Null, "GameSettingsUI.ControlRows not found");
            var rows = (string[,])field.GetValue(null);
            Assert.That(rows, Is.Not.Null);

            bool foundHabitatRow = false;
            bool foundFpsRow = false;
            bool foundWheelRotate = false;
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                string label = rows[i, 0];
                string binding = rows[i, 1];
                if (label == "Open a habitat or building")
                {
                    foundHabitatRow = true;
                    Assert.That(binding, Does.Contain("Double-click").IgnoreCase,
                        "MapStructureInfoUI requires double-click to open habitats/buildings");
                }
                if (label == "FPS overlay")
                {
                    foundFpsRow = true;
                    Assert.That(binding, Does.Contain("F3").And.Contain("F4").And.Contain("F5"));
                }
                if (label == "Rotate while placing")
                {
                    foundWheelRotate = binding.IndexOf("wheel", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }

            Assert.That(foundHabitatRow, Is.True);
            Assert.That(foundFpsRow, Is.True);
            Assert.That(foundWheelRotate, Is.True);
        }

        // ------------------------------------------------------------------
        // DEF-R-21: FpsMonitor HUD text localized to English
        // ------------------------------------------------------------------
        [Test]
        public void DEF_R_21_FpsMonitor_HudTextIsLocalizedEnglish()
        {
            string path = Path.Combine(Application.dataPath, "Project/Script/UI/FpsMonitor.cs");
            Assert.That(File.Exists(path), Is.True);
            string code = File.ReadAllText(path);

            int onGuiIdx = code.IndexOf("string text =", code.IndexOf("private void OnGUI()", StringComparison.Ordinal), StringComparison.Ordinal);
            Assert.That(onGuiIdx, Is.GreaterThan(0));
            string onGuiBody = code.Substring(onGuiIdx);

            // Check no Vietnamese HUD strings remain inside OnGUI
            Assert.That(onGuiBody, Does.Not.Contain("s đo"));
            Assert.That(onGuiBody, Does.Not.Contain("giây"));
            Assert.That(onGuiBody, Does.Not.Contain("F3 ẩn"));
            Assert.That(onGuiBody, Does.Not.Contain("đo lại"));
            Assert.That(onGuiBody, Does.Not.Contain("lưu CSV"));
            Assert.That(onGuiBody, Does.Not.Contain("Đã lưu"));

            Assert.That(onGuiBody, Does.Contain("measured"));
            Assert.That(onGuiBody, Does.Contain("F3 toggle"));
            Assert.That(onGuiBody, Does.Contain("Saved"));
        }

        // ------------------------------------------------------------------
        // DEF-R-19: Client-side age >= 13 rule
        // ------------------------------------------------------------------
        [Test]
        public void DEF_R_19_AuthScreen_AgeCheckRejectsUnder13AndAccepts13()
        {
            var isTooYoung = typeof(AuthScreen).GetMethod("IsTooYoung", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(isTooYoung, Is.Not.Null);
            int vnYear = DateTime.UtcNow.AddHours(7).Year;

            Assert.That((bool)isTooYoung.Invoke(null, new object[] { vnYear - 12 }), Is.True, "Age 12 must be rejected");
            Assert.That((bool)isTooYoung.Invoke(null, new object[] { vnYear }), Is.True, "Age 0 must be rejected");
            Assert.That((bool)isTooYoung.Invoke(null, new object[] { vnYear - 13 }), Is.False, "Age 13 must be allowed");
            Assert.That((bool)isTooYoung.Invoke(null, new object[] { vnYear - 25 }), Is.False, "Age 25 must be allowed");
        }

        // ------------------------------------------------------------------
        // DEF-R-03: Client Gem achievement & milestone ID inventory audit
        // ------------------------------------------------------------------
        [Test]
        public void DEF_R_03_AchievementManager_ClientGemRewardsAudit()
        {
            var go = Track(new GameObject("TestAchievementManager"));
            var mgr = go.AddComponent<AchievementManager>();

            var init = typeof(AchievementManager).GetMethod("InitializeIslandChapters", BindingFlags.NonPublic | BindingFlags.Instance);
            var buildDefaults = typeof(AchievementManager).GetMethod("InitializeDefaultAchievements", BindingFlags.NonPublic | BindingFlags.Instance);
            buildDefaults?.Invoke(mgr, null);
            init?.Invoke(mgr, null);

            var allIds = new HashSet<string>(StringComparer.Ordinal);
            var dupes = new List<string>();
            int totalGems = 0;

            foreach (var g in mgr.Achievements)
            {
                Assert.That(g, Is.Not.Null);
                Assert.That(g.id, Is.Not.Null.And.Not.Empty);
                if (!allIds.Add(g.id)) dupes.Add(g.id);
                totalGems += Math.Max(0, g.rewardGems);
            }
            foreach (var m in mgr.Milestones)
            {
                Assert.That(m, Is.Not.Null);
                Assert.That(m.id, Is.Not.Null.And.Not.Empty);
                if (!allIds.Add(m.id)) dupes.Add(m.id);
                totalGems += Math.Max(0, m.rewardGems);
            }

            Assert.That(dupes, Is.Empty, "Duplicate achievement/milestone IDs: " + string.Join(", ", dupes));
            Assert.That(mgr.Achievements.Count, Is.GreaterThanOrEqualTo(5), "Expected achievements across islands");
            TestContext.WriteLine($"[DEF-R-03 Client Audit] achievements={mgr.Achievements.Count}, milestones={mgr.Milestones.Count}, uniqueIds={allIds.Count}, totalClientGems={totalGems}");
            TestContext.WriteLine("[DEF-R-03 Client IDs] " + string.Join(", ", allIds.OrderBy(x => x)));
        }

        // ------------------------------------------------------------------
        // FN-22: CreatureRecall (UTCID01..04)
        // ------------------------------------------------------------------
        [Test]
        public void FN_22_UTCID01_StoredCreatureRecord_PreservesStateFields()
        {
            var data = new EconomySaveData();
            data.hand.Add(new HandCardStack { cardId = "card.fox", count = 1 });
            var rec = new StoredCreatureRecord
            {
                cardId = "card.fox",
                placementId = "place_fox_1",
                qualityRank = (int)CreatureQualityRank.RankIII,
                satiety = 64,
                careProgress = 80,
                customName = "Milo",
                foods = new List<FoodAmountRecord>()
            };
            data.storedCreatures.Add(rec);

            string json = JsonUtility.ToJson(data);
            var restored = JsonUtility.FromJson<EconomySaveData>(json);
            Assert.That(restored.storedCreatures.Count, Is.EqualTo(1));
            var r = restored.storedCreatures[0];
            Assert.That(r.placementId, Is.EqualTo("place_fox_1"));
            Assert.That(r.qualityRank, Is.EqualTo((int)CreatureQualityRank.RankIII));
            Assert.That(r.satiety, Is.EqualTo(64));
            Assert.That(r.careProgress, Is.EqualTo(80));
            Assert.That(r.customName, Is.EqualTo("Milo"));
        }

        [Test]
        public void FN_22_UTCID02_CreatureRecall_BlocksVisitMode()
        {
            WorldLaunch.OpenVisit("other_player");
            bool ok = CreatureRecall.CanRecall("hab_1", "ind_1", out string reason);
            Assert.That(ok, Is.False);
            Assert.That(reason, Does.Contain("visiting").IgnoreCase);
        }

        [Test]
        public void FN_22_UTCID03_CreatureRecall_BlocksWhenDeckNotReady()
        {
            WorldLaunch.OpenOwn("test_owner");
            bool ok = CreatureRecall.CanRecall("hab_1", "ind_1", out string reason);
            Assert.That(ok, Is.False);
            Assert.That(reason, Does.Contain("card deck is not ready").IgnoreCase);

            // Also verify Wild Alpha guard exists verbatim in CreatureRecall source
            string src = File.ReadAllText(Path.Combine(Application.dataPath, "Project/Script/Habitat/CreatureRecall.cs"));
            Assert.That(src, Does.Contain("IsHabitatDisrupted"));
            Assert.That(src, Does.Contain("Calm the Alpha creature before moving residents out of this biome."));
        }

        [Test]
        public void FN_22_UTCID04_TrimStoredCreaturesToHand_DropsOldestExcess()
        {
            var data = new EconomySaveData();
            data.hand.Add(new HandCardStack { cardId = "card.fox", count = 1 });
            data.storedCreatures.Add(new StoredCreatureRecord { cardId = "card.fox", placementId = "p1_oldest" });
            data.storedCreatures.Add(new StoredCreatureRecord { cardId = "card.fox", placementId = "p2_middle" });
            data.storedCreatures.Add(new StoredCreatureRecord { cardId = "card.fox", placementId = "p3_newest" });

            int removed = data.TrimStoredCreaturesToHand();
            Assert.That(removed, Is.EqualTo(2));
            Assert.That(data.storedCreatures.Count, Is.EqualTo(1));
            Assert.That(data.storedCreatures[0].placementId, Is.EqualTo("p3_newest"));
        }

        // ------------------------------------------------------------------
        // FN-24: DisasterRuntimeManager (UTCID01..04)
        // ------------------------------------------------------------------
        [Test]
        public void FN_24_UTCID01_DisasterRuntimeManager_FreezesOfflineTimerAtZero()
        {
            string src = File.ReadAllText(Path.Combine(Application.dataPath, "Project/Script/Disaster/DisasterRuntimeManager.cs"));
            Assert.That(src, Does.Contain("const double offline = 0;"));
            Assert.That(src, Does.Contain("remainingSeconds = Math.Max(0, record.remainingSeconds - offline)"));

            // Also verify DisasterRecord serialization round-trips remainingSeconds intact
            var saveData = new DisasterSaveData { saved = true };
            saveData.active.Add(new DisasterRecord
            {
                instanceId = "ForestFire_0001",
                kind = DisasterKind.ForestFire.ToString(),
                remainingSeconds = 42.5,
                totalSeconds = 60.0
            });
            string json = JsonUtility.ToJson(saveData);
            var restored = JsonUtility.FromJson<DisasterSaveData>(json);
            Assert.That(restored.active.Count, Is.EqualTo(1));
            Assert.That(restored.active[0].remainingSeconds, Is.EqualTo(42.5).Within(0.001));
        }

        [Test]
        public void FN_24_UTCID02_DisasterRuntimeManager_NotReadyKeepsObstacleQueued()
        {
            WorldLaunch.OpenOwn("test_owner");
            var go = Track(new GameObject("TestDisasterMgr"));
            var mgr = go.AddComponent<DisasterRuntimeManager>();

            var payload = new ObstacleInboxPayload { obstacleId = "obs_1", kind = "Obstacle", q = 0, r = 0 };
            bool applied = mgr.ApplyInboxObstacle(payload, "inbox_1", out bool discard);
            Assert.That(applied, Is.False);
            Assert.That(discard, Is.False, "When not ready, obstacle must remain queued (discard=false)");
        }

        [Test]
        public void FN_24_UTCID03_DisasterRuntimeManager_DedupsAppliedIdAndDiscardsBadKind()
        {
            WorldLaunch.OpenOwn("test_owner");
            var go = Track(new GameObject("TestDisasterMgr"));
            var mgr = go.AddComponent<DisasterRuntimeManager>();

            typeof(DisasterRuntimeManager).GetField("runtimeReady", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(mgr, true);
            var appliedSet = (HashSet<string>)typeof(DisasterRuntimeManager)
                .GetField("appliedInboxObstacleIds", BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(mgr);
            appliedSet.Add("obs_dup");

            // Duplicate id returns true without spawning a second obstacle
            bool dupRes = mgr.ApplyInboxObstacle(
                new ObstacleInboxPayload { obstacleId = "obs_dup", kind = "Obstacle", q = 0, r = 0 },
                "inbox_dup", out bool dupDiscard);
            Assert.That(dupRes, Is.True);
            Assert.That(dupDiscard, Is.False);
            Assert.That(mgr.ActiveDisasters.Count, Is.EqualTo(0));

            // Unknown kind returns false with discard=true so inbox does not clog
            bool badRes = mgr.ApplyInboxObstacle(
                new ObstacleInboxPayload { obstacleId = "obs_bad", kind = "MeteorApocalypse", q = 0, r = 0 },
                "inbox_bad", out bool badDiscard);
            Assert.That(badRes, Is.False);
            Assert.That(badDiscard, Is.True);
        }

        [Test]
        public void FN_24_UTCID04_DisasterRuntimeManager_BlocksVisitMode()
        {
            WorldLaunch.OpenVisit("other_player");
            var go = Track(new GameObject("TestDisasterMgr"));
            var mgr = go.AddComponent<DisasterRuntimeManager>();
            typeof(DisasterRuntimeManager).GetField("runtimeReady", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(mgr, true);

            bool applied = mgr.ApplyInboxObstacle(
                new ObstacleInboxPayload { obstacleId = "obs_visit", kind = "Obstacle", q = 0, r = 0 },
                "inbox_visit", out bool discard);
            Assert.That(applied, Is.False);
            Assert.That(discard, Is.False);
            Assert.That(mgr.ActiveDisasters.Count, Is.EqualTo(0));
        }

        // ------------------------------------------------------------------
        // DEF-R-16: Celestial Aurora Dew obtainable under 1-Epic/biome rule
        // ------------------------------------------------------------------
        [Test]
        public void DEF_R_16_CelestialAuroraDew_ObtainableWithAtMostOneEpicInAurorafield()
        {
            var prod = UnityEditor.AssetDatabase.LoadAssetAtPath<ResourceProductionDefinition>(
                "Assets/Acs/Data/Definitions/Production/Production_CelestialAuroraDew.asset");
            var registry = UnityEditor.AssetDatabase.LoadAssetAtPath<SpeciesMappingRegistry>(
                "Assets/Acs/Data/Definitions/SpeciesMappingRegistry.asset");
            Assert.That(prod, Is.Not.Null);
            Assert.That(registry, Is.Not.Null);
            Assert.That(prod.requirements.Count, Is.EqualTo(2));

            int rareCount = 0;
            foreach (var req in prod.requirements)
            {
                var entry = registry.entries.Find(e => e != null && string.Equals(e.gddKey, req.gddSpeciesKey, StringComparison.OrdinalIgnoreCase));
                Assert.That(entry, Is.Not.Null, $"Species '{req.gddSpeciesKey}' missing from registry");
                Assert.That(entry.GetRole(prod.affinity), Is.Not.EqualTo(AffinityRole.None),
                    $"Species '{req.gddSpeciesKey}' must match affinity {prod.affinity}");
                if (entry.creatureCard != null && (int)entry.creatureCard.rarity >= 1)
                    rareCount++;
            }
            Assert.That(rareCount, Is.LessThanOrEqualTo(1),
                "Production_CelestialAuroraDew must not require >1 Epic/Legend creature in one biome");
        }
    }
}
