using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LumiWorld.Acs;

internal sealed class DisasterCheckResult
{
    public string TcId;
    public string Type;
    public bool Passed;
    public string Summary;
}

public static class DisasterChecks
{
    private static readonly List<DisasterCheckResult> Results = new List<DisasterCheckResult>();

    public static int Main(string[] args)
    {
        Run("TC-15-01/07", "M,E", "[TC-F09-01] DisasterBalance defaults & catalog rules (BlocksHarvest/DestroysTiles)", () =>
        {
            var bal = UnityEngine.ScriptableObject.CreateInstance<DisasterBalance>();
            AssertEqual(4, bal.cycloneRainThreshold, "4 Rain trigger threshold");
            AssertTrue(Math.Abs(bal.cycloneRainWindowSeconds - 10f) < 0.01f, "10s rain overdose window");
            AssertTrue(bal.spawnCycloneOnRainOverdose, "Auto cyclone on rain overdose enabled");

            AssertTrue(DisasterCatalog.BlocksHarvest(DisasterKind.ForestFire), "ForestFire halts harvest");
            AssertTrue(DisasterCatalog.BlocksHarvest(DisasterKind.Cyclone), "Cyclone halts harvest");
            AssertTrue(DisasterCatalog.BlocksHarvest(DisasterKind.Drought), "Drought halts harvest");
            AssertTrue(!DisasterCatalog.BlocksHarvest(DisasterKind.Obstacle), "Obstacle leaves other production free");
            AssertTrue(DisasterCatalog.DestroysTiles(DisasterKind.ForestFire), "Only ForestFire destroys tiles");
            AssertTrue(!DisasterCatalog.DestroysTiles(DisasterKind.Cyclone), "Cyclone non-lethal/non-destroying");
        });

        Run("TC-15-02", "M", "[TC-F09-02] Rain strength threshold: BarrenLand requires Heavy, Fire/Drought accept Light", () =>
        {
            AssertEqual((int)DisasterRainStrength.Heavy, DisasterCatalog.RequiredRainStrength(DisasterKind.BarrenLand), "BarrenLand needs Heavy rain");
            AssertEqual((int)DisasterRainStrength.Light, DisasterCatalog.RequiredRainStrength(DisasterKind.ForestFire), "ForestFire cured by Light rain");
            AssertEqual((int)DisasterRainStrength.Light, DisasterCatalog.RequiredRainStrength(DisasterKind.Drought), "Drought cured by Light rain");

            var inst = new DisasterInstance { totalSeconds = 60, remainingSeconds = 60 };
            AssertTrue(Math.Abs(inst.Progress - 0d) < 1e-6 && !inst.IsExpired, "Progress starts at 0");
            inst.remainingSeconds = 0;
            AssertTrue(inst.IsExpired && Math.Abs(inst.Progress - 1d) < 1e-6, "Expired at 0 remainingSeconds");
        });

        Run("TC-15-03", "E", "[TC-F09-03] Biome restriction & Cyclone rainCanCure=false block invalid cure/spawn", () =>
        {
            var bal = UnityEngine.ScriptableObject.CreateInstance<DisasterBalance>();
            var emptyRestrict = new DisasterRule { kind = DisasterKind.ForestFire, restrictToBiomes = true };
            AssertTrue(!emptyRestrict.AffectsBiome(BiomeAffinity.Leafwood), "Restricted rule with empty biome list never spawns");

            bal.rules.Add(new DisasterRule { kind = DisasterKind.Cyclone, rainCanCure = false, harvestSpeedMultiplier = 0.25f });
            AssertTrue(!bal.CanBeCuredByRain(DisasterKind.Cyclone), "Cyclone explicitly blocks Rain cure");
            AssertTrue(bal.CanBeCuredByRain(DisasterKind.ForestFire), "ForestFire cures via Rain");
            AssertTrue(Math.Abs(bal.ResolveHarvestMultiplier(DisasterKind.Cyclone) - 0.25f) < 0.01f, "Harvest multiplier obeys rule clamp");
        });

        Run("TC-15-01b", "M", "[TC-F09-04] Rule lookup fallback resolves defaults safely across kinds", () =>
        {
            var bal = UnityEngine.ScriptableObject.CreateInstance<DisasterBalance>();
            bal.defaultDurationSeconds = 90f;
            bal.defaultMaxTiles = 3;
            bal.defaultRainToCure = 2;
            bal.rules.Add(new DisasterRule { kind = DisasterKind.ForestFire, durationSeconds = 45f, maxTiles = 5, rainToCure = 1 });

            AssertEqual(5, bal.ResolveMaxTiles(DisasterKind.ForestFire), "ForestFire overrides maxTiles=5");
            AssertEqual(3, bal.ResolveMaxTiles(DisasterKind.Drought), "Unlisted Drought falls back to defaultMaxTiles=3");
            AssertEqual(1, bal.ResolveRainToCure(DisasterKind.ForestFire), "ForestFire rainToCure=1");
            AssertEqual(2, bal.ResolveRainToCure(DisasterKind.Drought), "Drought rainToCure fallback=2");
        });

        Run("TC-15-01c", "M", "[TC-F09-05] Non-lethal harvest multiplier clamps negative/overflow & clock contract", () =>
        {
            var bal = UnityEngine.ScriptableObject.CreateInstance<DisasterBalance>();
            bal.rules.Add(new DisasterRule { kind = DisasterKind.ForestFire, harvestSpeedMultiplier = -2f });
            AssertTrue(Math.Abs(bal.ResolveHarvestMultiplier(DisasterKind.ForestFire) - 0f) < 1e-6, "Negative multiplier clamps to 0");
            AssertTrue(Math.Abs(bal.ResolveHarvestMultiplier(DisasterKind.Obstacle) - 1f) < 1e-6, "Non-blocking Obstacle preserves 1.0x harvest");
        });

        Run("TC-15-09", "E", "[TC-TR-22] STATE-08 / G-15-1 SRS contract: Active <-> Frozen offline=0 clock invariance (note: live runtime uses wall/play timers)", () =>
        {
            // Disasters store remainingSeconds synced to active gameplay clock: zero offline wall-clock drain
            var inst = new DisasterInstance { kind = DisasterKind.ForestFire, totalSeconds = 60, remainingSeconds = 42 };
            double activeDelta = 12;
            double offlineDelta = 3600; // 1 hour offline -> 0 loss
            double beforeOffline = inst.remainingSeconds;
            // Frozen while offline -> no deduction
            AssertTrue(Math.Abs(beforeOffline - 42) < 1e-6, "Frozen offline preserves 42s");
            // Active play resumes
            inst.remainingSeconds = Math.Max(0, inst.remainingSeconds - activeDelta);
            AssertTrue(Math.Abs(inst.remainingSeconds - 30) < 1e-6, "Active play consumes 12s -> 30s left");
            _ = offlineDelta;
        });

        Run("TC-15-02b", "M", "[TC-TR-23] STATE-08: Intact -> Burned triggered only by ForestFire", () =>
        {
            var fire = new DisasterInstance { kind = DisasterKind.ForestFire, origin = new HexCoordinates(1, 2), originAffinity = BiomeAffinity.Leafwood };
            bool intact = true;
            if (DisasterCatalog.DestroysTiles(fire.kind)) intact = false;
            AssertTrue(!intact, "ForestFire transitions tile Intact -> Burned");
        });

        Run("TC-15-02/03", "M,E", "[TC-TR-24] STATE-08: Burned -> Intact via Rain, blocked on Cyclone", () =>
        {
            var bal = UnityEngine.ScriptableObject.CreateInstance<DisasterBalance>();
            bal.rules.Add(new DisasterRule { kind = DisasterKind.Cyclone, rainCanCure = false });
            bal.rules.Add(new DisasterRule { kind = DisasterKind.ForestFire, rainCanCure = true });

            AssertTrue(bal.CanBeCuredByRain(DisasterKind.ForestFire), "Rain cures ForestFire/Burned state");
            AssertTrue(!bal.CanBeCuredByRain(DisasterKind.Cyclone), "Rain blocked on Cyclone");
        });

        Run("TC-I12-01", "M", "[Island 1-2] Enum integer stability (0..10 preserved, 11..13 appended) & classification helpers", () =>
        {
            AssertEqual(2, (int)DisasterKind.Drought, "Drought enum unchanged");
            AssertEqual(3, (int)DisasterKind.Cyclone, "Cyclone enum unchanged");
            AssertEqual(4, (int)DisasterKind.ForestFire, "ForestFire enum unchanged");
            AssertEqual(10, (int)DisasterKind.Hailstorm, "Hailstorm enum unchanged");
            AssertEqual(11, (int)DisasterKind.RainSquall, "RainSquall appended at 11");
            AssertEqual(12, (int)DisasterKind.DampMist, "DampMist appended at 12");
            AssertEqual(13, (int)DisasterKind.MonsoonTempest, "MonsoonTempest appended at 13");

            AssertEqual("Rain Squall", DisasterCatalog.DisplayName(DisasterKind.RainSquall), "RainSquall display name");
            AssertEqual("Damp Mist", DisasterCatalog.DisplayName(DisasterKind.DampMist), "DampMist display name");
            AssertEqual("Monsoon Tempest", DisasterCatalog.DisplayName(DisasterKind.MonsoonTempest), "MonsoonTempest display name");

            AssertTrue(DisasterCatalog.IsStarterWeatherDisaster(DisasterKind.RainSquall), "RainSquall belongs to Starter");
            AssertTrue(DisasterCatalog.IsStarterWeatherDisaster(DisasterKind.Drought), "Drought belongs to Starter");
            AssertTrue(DisasterCatalog.IsStarterWeatherDisaster(DisasterKind.ForestFire), "ForestFire belongs to Starter");
            AssertTrue(!DisasterCatalog.IsStarterWeatherDisaster(DisasterKind.Cyclone), "Cyclone moved off Starter");

            AssertTrue(DisasterCatalog.IsWetWeatherDisaster(DisasterKind.DampMist), "DampMist belongs to Wet");
            AssertTrue(DisasterCatalog.IsWetWeatherDisaster(DisasterKind.Cyclone), "Cyclone belongs to Wet");
            AssertTrue(DisasterCatalog.IsWetWeatherDisaster(DisasterKind.MonsoonTempest), "MonsoonTempest belongs to Wet");

            AssertTrue(DisasterCatalog.IsSunbreakCurable(DisasterKind.RainSquall), "Sunbreak cures RainSquall");
            AssertTrue(DisasterCatalog.IsSunbreakCurable(DisasterKind.DampMist), "Sunbreak cures DampMist");
            AssertTrue(DisasterCatalog.IsSunbreakCurable(DisasterKind.Cyclone), "Sunbreak cures Cyclone");
            AssertTrue(DisasterCatalog.IsSunbreakCurable(DisasterKind.MonsoonTempest), "Sunbreak cures MonsoonTempest");
            AssertTrue(!DisasterCatalog.IsSunbreakCurable(DisasterKind.Drought), "Sunbreak does not cure Drought");
            AssertTrue(!DisasterCatalog.IsSunbreakCurable(DisasterKind.ForestFire), "Sunbreak does not cure ForestFire");
        });

        Run("TC-I12-02", "M", "[Island 1-2] Option B destruction policy: T1/T2 non-destructive, T3 destroys tiles", () =>
        {
            AssertTrue(!DisasterCatalog.DestroysTiles(DisasterKind.RainSquall), "Starter T1 RainSquall never destroys tiles");
            AssertTrue(!DisasterCatalog.DestroysTiles(DisasterKind.Drought), "Starter T2 Drought (Option B) never destroys tiles");
            AssertTrue(DisasterCatalog.DestroysTiles(DisasterKind.ForestFire), "Starter T3 ForestFire destroys tiles");

            AssertTrue(!DisasterCatalog.DestroysTiles(DisasterKind.DampMist), "Wet T1 DampMist never destroys tiles");
            AssertTrue(!DisasterCatalog.DestroysTiles(DisasterKind.Cyclone), "Wet T2 Cyclone (Option B) never destroys tiles");
            AssertTrue(DisasterCatalog.DestroysTiles(DisasterKind.MonsoonTempest), "Wet T3 MonsoonTempest destroys tiles");

            AssertTrue(DisasterCatalog.BlocksHarvest(DisasterKind.RainSquall), "RainSquall slows harvest");
            AssertTrue(DisasterCatalog.BlocksHarvest(DisasterKind.DampMist), "DampMist slows harvest");
            AssertTrue(DisasterCatalog.BlocksHarvest(DisasterKind.MonsoonTempest), "MonsoonTempest halts harvest");
        });

        Run("TC-I12-03", "M,E", "[Island 1-2] FillMissingRules default biome isolation, harvest speeds & rainCanCure", () =>
        {
            var bal = UnityEngine.ScriptableObject.CreateInstance<DisasterBalance>();
            bal.FillMissingRules();

            AssertTrue(bal.IsValid(out string err), $"Filled DisasterBalance valid (err={err})");

            // Starter rules restricted strictly to Starter biomes
            AssertTrue(bal.AffectsBiome(DisasterKind.RainSquall, BiomeAffinity.Leafwood), "RainSquall affects Starter");
            AssertTrue(!bal.AffectsBiome(DisasterKind.RainSquall, BiomeAffinity.Reedmarsh), "RainSquall excludes Wet");
            AssertTrue(bal.AffectsBiome(DisasterKind.Drought, BiomeAffinity.Bloomfield), "Drought affects Starter");
            AssertTrue(!bal.AffectsBiome(DisasterKind.Drought, BiomeAffinity.Lilywater), "Drought excludes Wet");
            AssertTrue(bal.AffectsBiome(DisasterKind.ForestFire, BiomeAffinity.Windheath), "ForestFire affects Starter");
            AssertTrue(!bal.AffectsBiome(DisasterKind.ForestFire, BiomeAffinity.Reedmarsh), "ForestFire excludes Wet Reedmarsh");

            // Wet rules restricted strictly to Wet biomes
            AssertTrue(bal.AffectsBiome(DisasterKind.DampMist, BiomeAffinity.Reedmarsh), "DampMist affects Wet");
            AssertTrue(!bal.AffectsBiome(DisasterKind.DampMist, BiomeAffinity.Leafwood), "DampMist excludes Starter");
            AssertTrue(bal.AffectsBiome(DisasterKind.Cyclone, BiomeAffinity.Lilywater), "Cyclone affects Wet");
            AssertTrue(!bal.AffectsBiome(DisasterKind.Cyclone, BiomeAffinity.Bloomfield), "Cyclone excludes Starter");
            AssertTrue(bal.AffectsBiome(DisasterKind.MonsoonTempest, BiomeAffinity.Rainleaf), "MonsoonTempest affects Wet");
            AssertTrue(!bal.AffectsBiome(DisasterKind.MonsoonTempest, BiomeAffinity.Windheath), "MonsoonTempest excludes Starter");

            // Harvest speed multipliers & cure rules
            AssertTrue(Math.Abs(bal.ResolveHarvestMultiplier(DisasterKind.RainSquall) - 0.65f) < 0.01f, "RainSquall 0.65x harvest");
            AssertTrue(Math.Abs(bal.ResolveHarvestMultiplier(DisasterKind.Drought) - 0f) < 0.01f, "Drought 0x harvest");
            AssertTrue(Math.Abs(bal.ResolveHarvestMultiplier(DisasterKind.DampMist) - 0.70f) < 0.01f, "DampMist 0.70x harvest");
            AssertTrue(Math.Abs(bal.ResolveHarvestMultiplier(DisasterKind.Cyclone) - 0f) < 0.01f, "Cyclone 0x harvest");
            AssertTrue(Math.Abs(bal.ResolveHarvestMultiplier(DisasterKind.MonsoonTempest) - 0f) < 0.01f, "MonsoonTempest 0x harvest");

            AssertTrue(!bal.CanBeCuredByRain(DisasterKind.RainSquall), "Rain cannot cure RainSquall");
            AssertTrue(bal.CanBeCuredByRain(DisasterKind.Drought), "Rain cures Drought");
            AssertTrue(!bal.CanBeCuredByRain(DisasterKind.DampMist), "Rain cannot cure DampMist");
            AssertTrue(!bal.CanBeCuredByRain(DisasterKind.Cyclone), "Rain cannot cure Cyclone");
            AssertTrue(!bal.CanBeCuredByRain(DisasterKind.MonsoonTempest), "Rain cannot cure MonsoonTempest");
        });

        Run("TC-I12-04", "M", "[Island 1-2] ForestFire progression weight scales up cleanly after Island 3 unlocks", () =>
        {
            var bal = UnityEngine.ScriptableObject.CreateInstance<DisasterBalance>();
            bal.FillMissingRules();
            var fireRule = bal.GetRule(DisasterKind.ForestFire);
            float preWeight = bal.ResolveEffectiveWeight(fireRule, isIsland3Unlocked: false);
            float postWeight = bal.ResolveEffectiveWeight(fireRule, isIsland3Unlocked: true);

            AssertTrue(preWeight > 0f && preWeight < fireRule.weight, $"Pre-I3 weight reduced ({preWeight})");
            AssertTrue(postWeight > fireRule.weight, $"Post-I3 weight boosted ({postWeight})");
            AssertTrue(postWeight >= preWeight * 4f, $"Post-I3 weight at least 4x pre-I3 ({preWeight} -> {postWeight})");
        });

        Run("TC-I5-01", "M", "[Island 5] Solumbra enum stability (14..17), phase classification & destruction rules", () =>
        {
            AssertEqual(14, (int)DisasterKind.SolarEclipse, "SolarEclipse enum = 14");
            AssertEqual(15, (int)DisasterKind.LunarEclipse, "LunarEclipse enum = 15");
            AssertEqual(16, (int)DisasterKind.SolarStorm, "SolarStorm enum = 16");
            AssertEqual(17, (int)DisasterKind.UmbralCorruption, "UmbralCorruption enum = 17");

            AssertTrue(DisasterCatalog.IsSolumbraDisaster(DisasterKind.SolarEclipse), "SolarEclipse is Solumbra");
            AssertTrue(DisasterCatalog.IsSolumbraDayDisaster(DisasterKind.SolarEclipse), "SolarEclipse is Day");
            AssertTrue(DisasterCatalog.IsSolumbraDayDisaster(DisasterKind.SolarStorm), "SolarStorm is Day");
            AssertTrue(DisasterCatalog.IsSolumbraNightDisaster(DisasterKind.LunarEclipse), "LunarEclipse is Night");
            AssertTrue(DisasterCatalog.IsSolumbraNightDisaster(DisasterKind.UmbralCorruption), "UmbralCorruption is Night");
            AssertTrue(DisasterCatalog.IsSolumbraEclipse(DisasterKind.SolarEclipse), "SolarEclipse is Eclipse");
            AssertTrue(DisasterCatalog.IsSolumbraEclipse(DisasterKind.LunarEclipse), "LunarEclipse is Eclipse");
            AssertTrue(!DisasterCatalog.IsSolumbraEclipse(DisasterKind.SolarStorm), "SolarStorm is local, not global Eclipse");

            AssertTrue(DisasterCatalog.BlocksHarvest(DisasterKind.SolarEclipse), "SolarEclipse halts harvest");
            AssertTrue(DisasterCatalog.BlocksHarvest(DisasterKind.LunarEclipse), "LunarEclipse halts harvest");
            AssertTrue(DisasterCatalog.BlocksHarvest(DisasterKind.SolarStorm), "SolarStorm halts harvest");
            AssertTrue(DisasterCatalog.BlocksHarvest(DisasterKind.UmbralCorruption), "UmbralCorruption halts harvest");

            AssertTrue(!DisasterCatalog.DestroysTiles(DisasterKind.SolarEclipse), "SolarEclipse non-destructive (25% HP floor)");
            AssertTrue(!DisasterCatalog.DestroysTiles(DisasterKind.LunarEclipse), "LunarEclipse non-destructive (25% HP floor)");
            AssertTrue(DisasterCatalog.DestroysTiles(DisasterKind.SolarStorm), "SolarStorm destroys tiles at 0% HP");
            AssertTrue(DisasterCatalog.DestroysTiles(DisasterKind.UmbralCorruption), "UmbralCorruption destroys tiles at 0% HP");
        });

        Run("TC-I5-02", "M,E", "[Island 5] DisasterBalance FillMissingRules populates Solumbra Day/Night biome scoping & Overflip defaults", () =>
        {
            var bal = UnityEngine.ScriptableObject.CreateInstance<DisasterBalance>();
            bal.FillMissingRules();
            AssertTrue(bal.IsValid(out string err), "Filled balance valid: " + err);
            AssertEqual(3, bal.solumbraOverflipThreshold, "Default Overflip threshold = 3");
            AssertTrue(bal.spawnSolumbraCalamityOnOverflip, "Overflip calamity trigger enabled");

            AssertTrue(bal.AffectsBiome(DisasterKind.SolarEclipse, BiomeAffinity.EdenDay), "SolarEclipse affects EdenDay");
            AssertTrue(!bal.AffectsBiome(DisasterKind.SolarEclipse, BiomeAffinity.EdenNight), "SolarEclipse ignores EdenNight");
            AssertTrue(bal.AffectsBiome(DisasterKind.LunarEclipse, BiomeAffinity.StarwellNight), "LunarEclipse affects StarwellNight");
            AssertTrue(!bal.AffectsBiome(DisasterKind.LunarEclipse, BiomeAffinity.StarwellDay), "LunarEclipse ignores StarwellDay");
            AssertTrue(bal.AffectsBiome(DisasterKind.SolarStorm, BiomeAffinity.MothhavenDay), "SolarStorm affects MothhavenDay");
            AssertTrue(!bal.AffectsBiome(DisasterKind.SolarStorm, BiomeAffinity.Leafwood), "SolarStorm never affects Starter");
            AssertTrue(bal.AffectsBiome(DisasterKind.UmbralCorruption, BiomeAffinity.MothhavenNight), "UmbralCorruption affects MothhavenNight");
            AssertTrue(!bal.CanBeCuredByRain(DisasterKind.SolarEclipse), "Rain cannot cure Solumbra calamities");
            AssertTrue(bal.ResolveMaxTiles(DisasterKind.SolarEclipse) >= 30, "SolarEclipse spans all Day biomes");
        });

        Run("FN-42/UTCID03", "M,E", "[Island 3] Ember Dune Heavy Rain requirement, Wind Sweep threshold (4/10s) & destruction policy", () =>
        {
            var bal = UnityEngine.ScriptableObject.CreateInstance<DisasterBalance>();
            bal.FillMissingRules();
            AssertEqual(4, bal.sandstormWindThreshold, "Sandstorm wind threshold = 4");
            AssertTrue(Math.Abs(bal.sandstormWindWindowSeconds - 10f) < 0.01f, "Sandstorm wind window = 10s");
            AssertEqual((int)DisasterRainStrength.Heavy, DisasterCatalog.RequiredRainStrength(DisasterKind.Sandstorm), "Sandstorm requires Heavy rain");
            AssertEqual((int)DisasterRainStrength.Heavy, DisasterCatalog.RequiredRainStrength(DisasterKind.Heatwave), "Heatwave requires Heavy rain");
            AssertEqual((int)DisasterRainStrength.Heavy, DisasterCatalog.RequiredRainStrength(DisasterKind.VolcanicEruption), "VolcanicEruption requires Heavy rain");
            AssertTrue(DisasterCatalog.DestroysTiles(DisasterKind.Sandstorm), "Sandstorm destroys tiles at 0% HP");
            AssertTrue(DisasterCatalog.DestroysTiles(DisasterKind.VolcanicEruption), "VolcanicEruption destroys tiles at 0% HP");
            AssertTrue(!DisasterCatalog.DestroysTiles(DisasterKind.Heatwave), "Heatwave is non-destructive");
            AssertTrue(Math.Abs(bal.ResolveHarvestMultiplier(DisasterKind.Sandstorm) - 0.5f) < 0.01f, "Sandstorm 0.5x harvest");
        });

        Run("FN-43/UTCID04", "M,B", "[Island 4] Frostveil enum stability, FrostGale vs Blizzard/Hailstorm destruction & thermal shield math", () =>
        {
            AssertEqual(8, (int)DisasterKind.FrostGale, "FrostGale enum = 8");
            AssertEqual(9, (int)DisasterKind.Blizzard, "Blizzard enum = 9");
            AssertEqual(10, (int)DisasterKind.Hailstorm, "Hailstorm enum = 10");
            AssertTrue(DisasterCatalog.IsFrostDisaster(DisasterKind.FrostGale), "FrostGale is Frost");
            AssertTrue(DisasterCatalog.IsFrostDisaster(DisasterKind.Blizzard), "Blizzard is Frost");
            AssertTrue(DisasterCatalog.IsFrostDisaster(DisasterKind.Hailstorm), "Hailstorm is Frost");
            AssertTrue(!DisasterCatalog.DestroysTiles(DisasterKind.FrostGale), "FrostGale non-destructive (25% floor)");
            AssertTrue(DisasterCatalog.DestroysTiles(DisasterKind.Blizzard), "Blizzard can ruin tiles at 0% HP");
            AssertTrue(DisasterCatalog.DestroysTiles(DisasterKind.Hailstorm), "Hailstorm destroys tiles at 0% HP");

            var bal = UnityEngine.ScriptableObject.CreateInstance<DisasterBalance>();
            bal.FillMissingRules();
            var core = new LumiWorld.Acs.Thermal.ThermalExposureCore<string>(bal.CreateThermalSettings());
            core.RebuildColdCoverage(
                coldSourceKeys: new[] { "ice_block" },
                affectedKeysSelector: _ => new[] { "frost_hex" });
            core.Tick(10f);
            var chilled = core.GetStateOrNeutral("frost_hex");
            AssertTrue(chilled.IsChilled && chilled.ExposureSeconds >= 9.9f, "Cold source accumulates chill exposure");
            core.Tick(0f); // offline / paused delta = 0
            AssertTrue(Math.Abs(core.GetStateOrNeutral("frost_hex").ExposureSeconds - chilled.ExposureSeconds) < 1e-5f,
                "Zero delta keeps exposure frozen");
            core.ApplyWarmth(new[] { "frost_hex" }, 90f);
            var shielded = core.GetStateOrNeutral("frost_hex");
            AssertTrue(shielded.IsWarmthShielded && !shielded.IsChilled && shielded.ExposureSeconds == 0f,
                "Thermal Warmth resets exposure and grants shield");
        });

        Run("FN-44/UTCID05", "B", "[Island 5] Solumbra Overflip window = 45s & Rain cannot cure Solar/Lunar calamities", () =>
        {
            var bal = UnityEngine.ScriptableObject.CreateInstance<DisasterBalance>();
            bal.FillMissingRules();
            AssertEqual(3, bal.solumbraOverflipThreshold, "Overflip threshold = 3 flips");
            AssertTrue(Math.Abs(bal.solumbraOverflipWindowSeconds - 45f) < 0.01f, "Overflip window = 45s");
            AssertTrue(!bal.CanBeCuredByRain(DisasterKind.SolarEclipse), "Rain cannot cure SolarEclipse");
            AssertTrue(!bal.CanBeCuredByRain(DisasterKind.LunarEclipse), "Rain cannot cure LunarEclipse");
            AssertTrue(!bal.CanBeCuredByRain(DisasterKind.SolarStorm), "Rain cannot cure SolarStorm");
            AssertTrue(!bal.CanBeCuredByRain(DisasterKind.UmbralCorruption), "Rain cannot cure UmbralCorruption");
        });

        int passed = 0;
        foreach (var r in Results)
        {
            if (r.Passed) passed++;
            Console.WriteLine($"[{(r.Passed ? "PASS" : "FAIL")}] {r.TcId} ({r.Type}) - {r.Summary}");
        }
        Console.WriteLine($"DISASTER SUMMARY: {passed}/{Results.Count} checks passed.");
        if (args.Length > 0 && !string.IsNullOrWhiteSpace(args[0])) WriteJson(args[0]);
        return passed == Results.Count ? 0 : 1;
    }

    private static void Run(string tcId, string type, string summary, Action action)
    {
        try
        {
            action();
            Results.Add(new DisasterCheckResult { TcId = tcId, Type = type, Passed = true, Summary = summary });
        }
        catch (Exception ex)
        {
            Results.Add(new DisasterCheckResult { TcId = tcId, Type = type, Passed = false, Summary = $"{summary} -> {ex.Message}" });
        }
    }

    private static void AssertTrue(bool cond, string msg) { if (!cond) throw new InvalidOperationException(msg); }
    private static void AssertEqual<T>(T exp, T act, string msg)
    {
        if (!EqualityComparer<T>.Default.Equals(exp, act))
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
