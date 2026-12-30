using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LumiWorld.Acs;

internal sealed class IllnessCheckResult
{
    public string TcId;
    public string Type;
    public bool Passed;
    public string Summary;
}

public static class IllnessChecks
{
    private static readonly List<IllnessCheckResult> Results = new List<IllnessCheckResult>();

    public static int Main(string[] args)
    {
        var settings = new CreatureIllnessSettings();
        var medicines = settings.BuildMedicineRules();

        Run("FN-45/UTCID01", "B", "Spontaneous illness chance scales cleanly from Rank I (3.0%) to Rank V (0.75%)", () =>
        {
            double rankI = settings.spontaneousBaseChance * settings.GetQualityRankSpontaneousMultiplier(CreatureQualityRank.RankI);
            double rankII = settings.spontaneousBaseChance * settings.GetQualityRankSpontaneousMultiplier(CreatureQualityRank.RankII);
            double rankIII = settings.spontaneousBaseChance * settings.GetQualityRankSpontaneousMultiplier(CreatureQualityRank.RankIII);
            double rankIV = settings.spontaneousBaseChance * settings.GetQualityRankSpontaneousMultiplier(CreatureQualityRank.RankIV);
            double rankV = settings.spontaneousBaseChance * settings.GetQualityRankSpontaneousMultiplier(CreatureQualityRank.RankV);

            AssertNear(0.030, rankI, 1e-6, "Rank I base chance = 3.0%");
            AssertNear(0.0075, rankV, 1e-6, "Rank V chance = 0.75%");
            AssertTrue(rankI > rankII && rankII > rankIII && rankIII > rankIV && rankIV > rankV,
                "Strictly decreasing chance from Rank I to Rank V");
        });

        Run("FN-45/UTCID02", "N", "All 4 Damp Chill herbal remedies cure GeneralDamp (5s recovery -> 240s immunity)", () =>
        {
            string[] dampMeds =
            {
                CreatureIllnessSettings.HerbalFlowerPowderId,
                CreatureIllnessSettings.ForestHerbalSyrupId,
                CreatureIllnessSettings.LotusMintTeaId,
                CreatureIllnessSettings.SylvanElixirId
            };
            var profile = settings.GetProfile(CreatureIllnessKind.GeneralDamp, CreatureIllnessSeverity.Normal);
            AssertNear(5.0, profile.RecoverySeconds, 1e-6, "Normal recovery = 5s");
            AssertNear(240.0, profile.ImmunitySeconds, 1e-6, "Post-cure immunity = 240s");

            for (int i = 0; i < dampMeds.Length; i++)
            {
                var svc = new CreatureIllnessService(0);
                string id = "c_damp_" + i;
                svc.Register(id);
                AssertTrue(svc.TryInfect(id, profile, out _), "Infect " + id);
                AssertTrue(!svc.CanProduce(id), "Sick creature stops producing");
                AssertTrue(medicines.TryFind(dampMeds[i], out var rule), "Find med " + dampMeds[i]);
                AssertTrue(svc.TryStartCure(id, rule, profile, out bool instant, out _), "Start cure with " + dampMeds[i]);
                AssertTrue(!instant, "Standard herbal cure is timed, not instant");
                AssertTrue(svc.Read(id).IsRecovering, "Transitions to Recovering");

                var events = new List<CreatureIllnessEvent>();
                svc.AdvanceRecoveryTo(4.9, events);
                AssertTrue(svc.Read(id).IsRecovering && events.Count == 0, "Still recovering at 4.9s");
                svc.AdvanceRecoveryTo(5.0, events);
                var view = svc.Read(id);
                AssertTrue(view.CanProduce && view.IsImmune, "Healthy & immune at 5.0s");
                AssertNear(240.0, view.ImmunitySecondsRemaining, 1e-4, "Grants 240s immunity");
                AssertEqual(1, events.Count, "Emits Recovered event");
            }
        });

        Run("FN-45/UTCID03", "N", "Heat Fever, Frost Cold (Normal/Severe) & Eclipse Sickness match exact remedies and timings", () =>
        {
            var heatProf = settings.GetProfile(CreatureIllnessKind.HeatFever, CreatureIllnessSeverity.Normal);
            var frostNorm = settings.GetProfile(CreatureIllnessKind.FrostCold, CreatureIllnessSeverity.Normal);
            var frostSev = settings.GetProfile(CreatureIllnessKind.FrostCold, CreatureIllnessSeverity.Severe);
            var eclipseProf = settings.GetProfile(CreatureIllnessKind.EclipseSickness, CreatureIllnessSeverity.Severe);

            AssertNear(75.0, heatProf.ContagionIntervalSeconds, 1e-6, "HeatFever contagion = 75s");
            AssertNear(5.0, frostNorm.RecoverySeconds, 1e-6, "Normal FrostCold recovery = 5s");
            AssertNear(8.0, frostSev.RecoverySeconds, 1e-6, "Severe FrostCold recovery = 8s");
            AssertNear(45.0, frostSev.ContagionIntervalSeconds, 1e-6, "Severe FrostCold contagion = 45s");

            CheckCure(heatProf, CreatureIllnessSettings.SaffronCactusElixirId, 5.0);
            CheckCure(heatProf, CreatureIllnessSettings.DesertMyrrhIncenseId, 5.0);
            CheckCure(frostSev, CreatureIllnessSettings.HearthBellWarmingTonicId, 8.0);
            CheckCure(eclipseProf, CreatureIllnessSettings.LunarMistCalmingDraughtId, 8.0);
            CheckCure(eclipseProf, CreatureIllnessSettings.GoldenDawnVitalityElixirId, 8.0);
        });

        Run("FN-45/UTCID04", "N", "Aurora Panacea Elixir cures all 4 illnesses instantly (0s) with 300s immunity & +35 Care bonus", () =>
        {
            AssertTrue(medicines.TryFind(CreatureIllnessSettings.AuroraPanaceaElixirId, out var panacea), "Find Aurora Panacea");
            AssertTrue(panacea.IsInstantCure, "Panacea is instant cure");
            AssertEqual(35, panacea.CareBonus, "Panacea Care bonus = 35");

            var kinds = new[]
            {
                (CreatureIllnessKind.GeneralDamp, CreatureIllnessSeverity.Normal),
                (CreatureIllnessKind.HeatFever, CreatureIllnessSeverity.Normal),
                (CreatureIllnessKind.FrostCold, CreatureIllnessSeverity.Severe),
                (CreatureIllnessKind.EclipseSickness, CreatureIllnessSeverity.Severe)
            };

            foreach (var (kind, sev) in kinds)
            {
                var svc = new CreatureIllnessService(10);
                svc.Register("p");
                var prof = settings.GetProfile(kind, sev);
                AssertTrue(svc.TryInfect("p", prof, out _), "Infect " + kind);
                AssertTrue(svc.TryStartCure("p", panacea, prof, out bool instant, out _), "Panacea cures " + kind);
                AssertTrue(instant, "Instant cure flag true for " + kind);
                var view = svc.Read("p");
                AssertTrue(view.CanProduce && view.IsImmune, "Healthy & immune immediately after Panacea");
                AssertNear(300.0, view.ImmunitySecondsRemaining, 1e-4, "240s + 60s bonus = 300s immunity");
            }
        });

        Run("FN-45/UTCID05", "A", "Mismatched herbal remedy is rejected with zero state change", () =>
        {
            var svc = new CreatureIllnessService(0);
            svc.Register("c1");
            var heatProf = settings.GetProfile(CreatureIllnessKind.HeatFever, CreatureIllnessSeverity.Normal);
            AssertTrue(svc.TryInfect("c1", heatProf, out _), "Infect HeatFever");

            AssertTrue(medicines.TryFind(CreatureIllnessSettings.HerbalFlowerPowderId, out var wrongMed), "Find Damp med");
            AssertTrue(!svc.TryStartCure("c1", wrongMed, heatProf, out _, out string reason), "Damp med must not cure HeatFever");
            AssertTrue(!string.IsNullOrEmpty(reason), "Explicit refusal reason returned");
            AssertTrue(svc.IsIll("c1"), "Creature remains Ill");

            AssertTrue(medicines.TryFind(CreatureIllnessSettings.HearthBellWarmingTonicId, out var frostMed), "Find Frost med");
            AssertTrue(!svc.TryStartCure("c1", frostMed, heatProf, out _, out _), "Frost med must not cure HeatFever");
            AssertTrue(svc.IsIll("c1"), "Creature still Ill");
        });

        Run("FN-45/UTCID06", "A", "Legend permanent immunity & post-cure immunity block infection; blocked group refuses patient-zero", () =>
        {
            var svc = new CreatureIllnessService(0);
            svc.Register("legend", isPermanentlyImmune: true);
            svc.Register("normal");
            var prof = settings.GetProfile(CreatureIllnessKind.FrostCold, CreatureIllnessSeverity.Severe);

            AssertTrue(!svc.TryInfect("legend", prof, out string legReason), "Legend cannot be infected");
            AssertTrue(legReason.Contains("Legend"), "Reason mentions Legend");

            var blockedGroup = new IllnessGroupSnapshot("hab_warded", isDiseaseBlocked: true, new[] { "normal" });
            AssertTrue(!svc.TryInfectRandomPatientZero(blockedGroup, prof, _ => 0, out _), "Blocked group rejects infection");
            AssertTrue(svc.CanProduce("normal"), "Member stays healthy");

            // Cure -> immune period blocks re-infection
            AssertTrue(svc.TryInfect("normal", prof, out _), "Infect normal");
            AssertTrue(medicines.TryFind(CreatureIllnessSettings.AuroraPanaceaElixirId, out var panacea), "Find Panacea");
            AssertTrue(svc.TryStartCure("normal", panacea, prof, out _, out _), "Instant cure");
            AssertTrue(!svc.TryInfect("normal", prof, out string immReason), "Immune creature cannot be re-infected");
            AssertTrue(immReason.Contains("immunity"), "Reason mentions immunity");
        });

        Run("FN-45/UTCID07", "N", "Contagion spreads to only 1 eligible neighbor per interval (never all residents at once)", () =>
        {
            var svc = new CreatureIllnessService(0);
            svc.Register("a");
            svc.Register("b");
            svc.Register("c");
            var group = new IllnessGroupSnapshot("hab_1", false, new[] { "a", "b", "c" });
            var prof = settings.GetProfile(CreatureIllnessKind.FrostCold, CreatureIllnessSeverity.Severe); // 45s contagion

            AssertTrue(svc.TryInfect("a", prof, out _), "Infect patient zero 'a'");
            var events = new List<CreatureIllnessEvent>();
            svc.AdvanceActivePlayTime(44.9, new[] { group }, settings.GetProfile, _ => 0, events);
            AssertEqual(0, events.Count, "No contagion before 45s");

            svc.AdvanceActivePlayTime(0.2, new[] { group }, settings.GetProfile, _ => 0, events);
            AssertEqual(1, events.Count, "Exactly 1 spread event at 45s");
            AssertEqual(CreatureIllnessEventKind.ContagionSpread, events[0].EventKind, "Event kind is ContagionSpread");
            int illCount = (svc.IsIll("a") ? 1 : 0) + (svc.IsIll("b") ? 1 : 0) + (svc.IsIll("c") ? 1 : 0);
            AssertEqual(2, illCount, "Exactly 2 ill (1 original + 1 newly infected), third still healthy");
        });

        Run("FN-45/UTCID08", "B", "Save/restore round-trip & 3600s offline: recovery completes, contagion frozen (0 new infections)", () =>
        {
            var svc = new CreatureIllnessService(100);
            svc.Register("ill_one");
            svc.Register("healthy_neighbor");
            svc.Register("recovering_one");
            var prof = settings.GetProfile(CreatureIllnessKind.HeatFever, CreatureIllnessSeverity.Normal);

            AssertTrue(svc.TryInfect("ill_one", prof, out _), "Infect ill_one");
            AssertTrue(svc.TryInfect("recovering_one", prof, out _), "Infect recovering_one");
            AssertTrue(medicines.TryFind(CreatureIllnessSettings.SaffronCactusElixirId, out var med), "Find Saffron");
            AssertTrue(svc.TryStartCure("recovering_one", med, prof, out _, out _), "Start cure recovering_one");

            var savedIll = svc.ExportState("ill_one");
            var savedRec = svc.ExportState("recovering_one");

            var restored = new CreatureIllnessService(500);
            restored.RestoreState(savedIll, isPermanentlyImmune: false, overwriteExisting: true);
            restored.RestoreState(savedRec, isPermanentlyImmune: false, overwriteExisting: true);
            restored.Register("healthy_neighbor");

            var events = new List<CreatureIllnessEvent>();
            bool anyRec = restored.AdvanceOffline(3600, events);
            AssertTrue(anyRec, "Recovering creature completes recovery offline");
            AssertTrue(restored.Read("recovering_one").CanProduce, "Recovering creature is healthy after offline");
            AssertTrue(restored.IsIll("ill_one"), "Uncured creature stays Ill (never dies offline)");
            AssertTrue(restored.CanProduce("healthy_neighbor"), "Healthy neighbor NOT infected offline (0 contagion)");
            AssertEqual(1, events.Count, "Only 1 Recovered event emitted offline");
        });

        int passed = 0;
        foreach (var r in Results)
        {
            if (r.Passed) passed++;
            Console.WriteLine($"[{(r.Passed ? "PASS" : "FAIL")}] {r.TcId} ({r.Type}) - {r.Summary}");
        }
        Console.WriteLine($"ILLNESS SUMMARY: {passed}/{Results.Count} checks passed.");
        if (args.Length > 0 && !string.IsNullOrWhiteSpace(args[0])) WriteJson(args[0]);
        return passed == Results.Count ? 0 : 1;
    }

    private static void CheckCure(CreatureIllnessProfile profile, string medId, double expectedSec)
    {
        var settings = new CreatureIllnessSettings();
        var meds = settings.BuildMedicineRules();
        var svc = new CreatureIllnessService(0);
        svc.Register("x");
        AssertTrue(svc.TryInfect("x", profile, out _), "Infect " + profile.Kind);
        AssertTrue(meds.TryFind(medId, out var rule), "Find med " + medId);
        AssertTrue(svc.TryStartCure("x", rule, profile, out bool instant, out _), medId + " cures " + profile.Kind);
        AssertTrue(!instant, medId + " is timed recovery");
        svc.AdvanceRecoveryTo(expectedSec);
        AssertTrue(svc.Read("x").CanProduce, medId + " completes recovery at " + expectedSec + "s");
    }

    private static void Run(string tcId, string type, string summary, Action action)
    {
        try
        {
            action();
            Results.Add(new IllnessCheckResult { TcId = tcId, Type = type, Passed = true, Summary = summary });
        }
        catch (Exception ex)
        {
            Results.Add(new IllnessCheckResult { TcId = tcId, Type = type, Passed = false, Summary = $"{summary} -> {ex.Message}" });
        }
    }

    private static void AssertTrue(bool cond, string msg) { if (!cond) throw new InvalidOperationException(msg); }
    private static void AssertEqual<T>(T exp, T act, string msg)
    {
        if (!EqualityComparer<T>.Default.Equals(exp, act))
            throw new InvalidOperationException($"{msg}: expected {exp}, got {act}");
    }
    private static void AssertNear(double exp, double act, double tol, string msg)
    {
        if (Math.Abs(exp - act) > tol)
            throw new InvalidOperationException($"{msg}: expected {exp}, got {act}");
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
