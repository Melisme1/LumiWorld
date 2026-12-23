using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using LumiWorld.Acs.Islands;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Phase 5C — 4-Island Creature Illness Runtime Coordinator (partial of ResourceProductionRuntime).
    /// Orchestrates:
    ///  - Island-unlock progression gates: Heat Fever after Island 3 ("desert"), Frost Cold after Island 4 ("frost")
    ///  - Severe Frost Cold on Island 4 (Chill Aura + FrostGale/Blizzard/Hailstorm) vs Normal Cold on Starter Rain/Cyclone
    ///  - Patient-Zero random selection + gradual biome contagion (never all creatures at once)
    ///  - Legend creature individual immunity + Sylvaegis 1-biome disease ward aura
    ///  - World Visiting / Visitor-sent obstacle exclusion (2A) + Pause/Offline safety
    ///  - Atomic Warehouse medicine deduction + WorldSave/EconomySave persistence + 0.5x sick anim slowdown
    /// </summary>
    public sealed partial class ResourceProductionRuntime
    {
        private const string WetIslandId = "wet";
        private const string DesertIslandId = "desert";
        private const string FrostIslandId = "frost";
        private const string SolumbraIslandId = "solumbra";

        private CreatureIllnessService illnessService;
        private CreatureMedicineRules cachedMedicineRules;
        private string illnessFingerprint;
        private readonly System.Random illnessRng = new System.Random();
        private readonly Dictionary<string, HabitatIllnessExposure> habitatExposures =
            new Dictionary<string, HabitatIllnessExposure>(StringComparer.Ordinal);
        private readonly Dictionary<string, float> spontaneousCheckTimers =
            new Dictionary<string, float>(StringComparer.Ordinal);
        private readonly List<IllnessGroupSnapshot> illnessGroupBuffer = new List<IllnessGroupSnapshot>(16);
        private readonly List<CreatureIllnessEvent> illnessEventBuffer = new List<CreatureIllnessEvent>(8);
        private readonly HashSet<string> slowedSickIndividualIds = new HashSet<string>(StringComparer.Ordinal);
        private DisasterRuntimeManager subscribedRainDisasters;
        private float nextSickVisualSyncTime;

        private struct HabitatIllnessExposure
        {
            public CreatureIllnessKind Kind;
            public CreatureIllnessSeverity Severity;
            public float Seconds;
        }

        public CreatureIllnessSettings IllnessSettings => creatureIllness;
        public event Action<CreatureIllnessEvent> CreatureIllnessChanged;

        // ------------------------------------------------------------------
        // Island Unlock Progression Gates (Confirmed 2026-12-21)
        // ------------------------------------------------------------------

        public static bool IsWetDampIllnessUnlocked()
        {
            var islands = IslandRuntimeManager.Instance;
            return islands != null && islands.IsUnlocked(WetIslandId);
        }

        public static bool IsHeatFeverUnlocked()
        {
            var islands = IslandRuntimeManager.Instance;
            return islands != null && islands.IsUnlocked(DesertIslandId);
        }

        public static bool IsFrostColdUnlocked()
        {
            var islands = IslandRuntimeManager.Instance;
            return islands != null && islands.IsUnlocked(FrostIslandId);
        }

        /// <summary>
        /// Cổng chung của cả hệ thống bệnh: chỉ sau khi mở đảo 4 (Frostveil) thú mới có thể bị bệnh hoặc lây bệnh.
        /// Trước đây bệnh ẩm tự phát ở đảo Starter/Wet không kiểm tra đảo nào, nên tài khoản mới cũng bị bệnh.
        /// Muốn đổi mốc mở bệnh thì chỉ cần sửa hàm này.
        /// </summary>
        public static bool IsIllnessUnlocked() => IsFrostColdUnlocked();

        // Bệnh do công cụ test tạo ra được giữ lại dù chưa mở đảo 4.
        private bool keepTestIllness;

        /// <summary>Chữa miễn phí các con đã bị bệnh từ trước khi mở đảo 4 (save cũ dính lỗi thiếu cổng).</summary>
        private void HealIllnessBeforeUnlock()
        {
            if (keepTestIllness) return;
            var islands = IslandRuntimeManager.Instance;
            if (islands == null || !islands.IsReady) return; // chưa đọc xong quyền đảo thì chưa kết luận được
            bool anySick = false;
            foreach (var habitat in habitatManager.Habitats)
            {
                if (habitat == null || habitat.residents == null) continue;
                foreach (var resident in habitat.residents)
                {
                    if (resident == null || string.IsNullOrEmpty(resident.individualId)) continue;
                    var view = illnessService.Read(resident.individualId);
                    if (view != null && (view.IsIll || view.IsRecovering)) { anySick = true; break; }
                }
                if (anySick) break;
            }
            if (anySick) TestHealAllIllnesses();
            else habitatExposures.Clear();
        }

        public static bool IsSolumbraIllnessUnlocked()
        {
            var islands = IslandRuntimeManager.Instance;
            return islands != null && islands.IsUnlocked(SolumbraIslandId);
        }

        // ------------------------------------------------------------------
        // Lifecycle Wiring (Called from ResourceProductionRuntime)
        // ------------------------------------------------------------------

        private void InitializeIllnessService(double? initialGameSeconds = null)
        {
            if (creatureIllness == null) creatureIllness = new CreatureIllnessSettings();
            double startSeconds = initialGameSeconds ?? (simulation != null ? simulation.Care.GameSeconds : ProductionSeconds);
            if (illnessService == null)
                illnessService = new CreatureIllnessService(startSeconds);

            cachedMedicineRules = creatureIllness.BuildMedicineRules();
            illnessFingerprint = JsonUtility.ToJson(creatureIllness);

            if (simulation != null)
            {
                simulation.ConfigureExternalStatusGate(
                    CanIndividualProduceIllnessGate,
                    GetNextIllnessRecoveryBoundary,
                    AdvanceIllnessRecoveryTo,
                    GetIllnessRevision);
            }

            ConnectRainIllnessHook();
        }

        private void TeardownIllnessService()
        {
            if (subscribedRainDisasters != null)
            {
                subscribedRainDisasters.RainAppliedOnTile -= HandleRainAppliedOnTile;
                subscribedRainDisasters = null;
            }
            RestoreAllSickAnimationSpeeds();
        }

        private void ConnectRainIllnessHook()
        {
            if (subscribedRainDisasters != null) return;
            if (DisasterRuntimeManager.TryGetActive(out var disasterMgr))
            {
                subscribedRainDisasters = disasterMgr;
                subscribedRainDisasters.RainAppliedOnTile -= HandleRainAppliedOnTile;
                subscribedRainDisasters.RainAppliedOnTile += HandleRainAppliedOnTile;
            }
        }

        private bool CanIndividualProduce(string individualId)
        {
            if (simulation == null) return false;
            return simulation.Care.CanProduce(individualId) && CanIndividualProduceIllnessGate(individualId);
        }

        private bool CanIndividualProduceIllnessGate(string individualId)
        {
            if (illnessService == null || creatureIllness == null || !creatureIllness.enableIllnessSystem)
                return true;
            return illnessService.CanProduce(individualId);
        }

        private double GetNextIllnessRecoveryBoundary()
        {
            if (illnessService == null || creatureIllness == null || !creatureIllness.enableIllnessSystem)
                return double.PositiveInfinity;
            return illnessService.SecondsToNextRecoveryBoundary();
        }

        private void AdvanceIllnessRecoveryTo(double gameSeconds)
        {
            if (illnessService == null) return;
            // Guard against sub-microsecond clock read jitter or re-enable timestamp skew.
            if (gameSeconds < illnessService.GameSeconds) return;
            illnessEventBuffer.Clear();
            illnessService.AdvanceRecoveryTo(gameSeconds, illnessEventBuffer);
            if (illnessEventBuffer.Count > 0)
            {
                HandleIllnessEvents(illnessEventBuffer);
                WorldSaveSystem.MarkDirty();
            }
        }

        private long GetIllnessRevision() => illnessService != null ? illnessService.Revision : 0;

        private void SyncIllnessResidents(IReadOnlyList<HabitatState> habitats)
        {
            if (illnessService == null) InitializeIllnessService();
            if (creatureIllness == null) creatureIllness = new CreatureIllnessSettings();
            cachedMedicineRules = creatureIllness.BuildMedicineRules();
            illnessFingerprint = JsonUtility.ToJson(creatureIllness);

            if (habitats == null) return;
            for (int i = 0; i < habitats.Count; i++)
            {
                HabitatState habitat = habitats[i];
                if (habitat == null || habitat.residents == null) continue;
                for (int r = 0; r < habitat.residents.Count; r++)
                {
                    HabitatResident resident = habitat.residents[r];
                    if (resident == null || string.IsNullOrEmpty(resident.individualId)) continue;
                    bool isLegend = IsLegendImmuneSpecies(resident.speciesId);
                    illnessService.Register(resident.individualId, isPermanentlyImmune: isLegend);
                }
            }
        }

        /// <summary>
        /// Legend creatures are permanently immune to all illnesses and contagion (Confirmed 2026-12-21).
        /// </summary>
        public bool IsLegendImmuneSpecies(string speciesId)
        {
            if (string.IsNullOrWhiteSpace(speciesId)) return false;

            CardRarity fallbackRarity = CardRarity.Common;
            if (habitatManager != null &&
                habitatManager.Catalog != null &&
                habitatManager.Catalog.speciesRegistry != null &&
                habitatManager.Catalog.speciesRegistry.TryGetActiveBySpeciesId(speciesId, out var mapping) &&
                mapping != null && mapping.creatureCard != null)
            {
                fallbackRarity = mapping.creatureCard.rarity;
            }

            return CreatureEnhancementRules.ResolveRarityTier(speciesId, fallbackRarity) == HybridTier.Legendary;
        }

        public bool IsHabitatDiseaseBlocked(string habitatId)
        {
            if (string.IsNullOrEmpty(habitatId)) return false;
            if (!HybridAuraResolver.TryGetActive(out var aura)) return false;
            BiomeHybridAuraSummary summary = aura.GetBiomeSummary(habitatId);
            return summary != null && summary.BlocksDisease;
        }

        // ------------------------------------------------------------------
        // Active Play Time Tick: Exposure, Patient-Zero, Contagion & Spontaneous Risk
        // ------------------------------------------------------------------

        private void TickIllnessRuntime()
        {
            if (illnessService == null || creatureIllness == null || !creatureIllness.enableIllnessSystem)
                return;

            if (Time.unscaledTime >= nextSickVisualSyncTime)
            {
                nextSickVisualSyncTime = Time.unscaledTime + 0.5f;
                SyncSickCreatureAnimationSpeeds();
            }

            // Strictly valid active play time only: ZERO new illness or contagion when paused,
            // visiting another player's island, off main screen, or saving suspended.
            if (WorldLaunch.IsVisit || SaveSync.SavesSuspended) return;
            if (clock == null || clock.IsPaused || Time.timeScale <= 0f) return;
            if (!EconomyHUD.IsPlayerOnMainScreen) return;
            if (habitatManager == null || !habitatManager.isActiveAndEnabled || !habitatManager.IsConfigured) return;

            ConnectRainIllnessHook();

            float dt = Mathf.Min(Time.deltaTime, 0.25f);
            if (dt <= 0f) return;

            var habitats = habitatManager.Habitats;
            if (habitats == null || habitats.Count == 0) return;

            if (!IsIllnessUnlocked())
            {
                HealIllnessBeforeUnlock();
                return;
            }

            long revBefore = illnessService.Revision;
            bool stateChanged = false;

            // 1. Build habitat groups & tick contagion / post-cure immunity timers.
            BuildIllnessGroups(habitats, illnessGroupBuffer);
            illnessEventBuffer.Clear();
            illnessService.AdvanceActivePlayTime(
                dt,
                illnessGroupBuffer,
                creatureIllness.GetProfile,
                NextIllnessRandomInt,
                illnessEventBuffer);

            if (illnessEventBuffer.Count > 0)
            {
                stateChanged = true;
                HandleIllnessEvents(illnessEventBuffer);
            }

            // 2. Evaluate environmental hazard exposure + mild Quality-Rank spontaneous checks per formed biome.
            DisasterRuntimeManager.TryGetActive(out var disasterMgr);
            bool wetUnlocked = IsWetDampIllnessUnlocked();
            bool heatUnlocked = IsHeatFeverUnlocked();
            bool frostUnlocked = IsFrostColdUnlocked();
            bool solumbraUnlocked = IsSolumbraIllnessUnlocked();

            for (int i = 0; i < habitats.Count; i++)
            {
                HabitatState habitat = habitats[i];
                if (habitat == null || !habitat.IsFormedBiome || habitat.residents == null || habitat.residents.Count == 0)
                    continue;

                string habId = habitat.habitatId;
                bool diseaseBlocked = IsHabitatDiseaseBlocked(habId);
                if (diseaseBlocked)
                {
                    habitatExposures.Remove(habId);
                    continue;
                }

                bool habitatHasIll = HabitatHasAnyIllResident(habitat);

                // 2a. Environmental hazard evaluation (skips visitor-sent obstacles).
                EvaluateHabitatHazard(
                    habitat,
                    disasterMgr,
                    wetUnlocked,
                    heatUnlocked,
                    frostUnlocked,
                    solumbraUnlocked,
                    out CreatureIllnessKind hazardKind,
                    out CreatureIllnessSeverity hazardSeverity,
                    out float hazardRate,
                    out bool allTilesWarmthShielded);

                if (hazardKind != CreatureIllnessKind.None && hazardRate > 0f)
                {
                    if (!habitatHasIll)
                    {
                        habitatExposures.TryGetValue(habId, out var exp);
                        if (exp.Kind != hazardKind || exp.Severity != hazardSeverity)
                        {
                            exp.Kind = hazardKind;
                            exp.Severity = hazardSeverity;
                            exp.Seconds = 0f;
                        }

                        exp.Seconds += dt * hazardRate;
                        float threshold = Mathf.Max(5f, creatureIllness.baseHazardExposureThresholdSeconds);
                        if (exp.Seconds >= threshold)
                        {
                            exp.Seconds = 0f;
                            habitatExposures[habId] = exp;
                            if (TryInfectPatientZeroInHabitat(habitat, hazardKind, hazardSeverity, out string patientZeroId))
                            {
                                stateChanged = true;
                                habitatHasIll = true;
                                EmitSingleIllnessEvent(new CreatureIllnessEvent(
                                    CreatureIllnessEventKind.InfectedPatientZero,
                                    habId,
                                    patientZeroId,
                                    hazardKind,
                                    hazardSeverity));
                            }
                        }
                        else
                        {
                            habitatExposures[habId] = exp;
                        }
                    }
                }
                else if (habitatExposures.TryGetValue(habId, out var existingExp))
                {
                    existingExp.Seconds = Mathf.Max(0f, existingExp.Seconds - dt * Mathf.Max(0.1f, creatureIllness.exposureDecayPerSecond));
                    if (existingExp.Seconds <= 0.001f) habitatExposures.Remove(habId);
                    else habitatExposures[habId] = existingExp;
                }

                // 2b. Mild Quality-Rank spontaneous check (only when habitat currently has 0 ill creatures).
                if (creatureIllness.enableSpontaneousRankRisk && !habitatHasIll && creatureIllness.spontaneousBaseChance > 0f)
                {
                    spontaneousCheckTimers.TryGetValue(habId, out float timer);
                    timer += dt;
                    float checkInterval = Mathf.Max(15f, creatureIllness.spontaneousCheckIntervalSeconds);
                    if (timer >= checkInterval)
                    {
                        timer = 0f;
                        if (TryResolveSpontaneousIllnessForIsland(
                                habitat.island,
                                heatUnlocked,
                                frostUnlocked,
                                solumbraUnlocked,
                                allTilesWarmthShielded,
                                out CreatureIllnessKind spontKind,
                                out CreatureIllnessSeverity spontSeverity))
                        {
                            if (TryRollSpontaneousPatientZero(habitat, spontKind, spontSeverity, out string spontId))
                            {
                                stateChanged = true;
                                EmitSingleIllnessEvent(new CreatureIllnessEvent(
                                    CreatureIllnessEventKind.InfectedPatientZero,
                                    habId,
                                    spontId,
                                    spontKind,
                                    spontSeverity));
                            }
                        }
                    }
                    spontaneousCheckTimers[habId] = timer;
                }
            }

            if (stateChanged || illnessService.Revision != revBefore)
            {
                if (simulation != null && simulation.IsRunning)
                {
                    simulation.AdvanceTo(ProductionSeconds);
                    simulation.RefreshRates();
                }
                WorldSaveSystem.MarkDirty();
                PublishState();
                SyncSickCreatureAnimationSpeeds();
            }
        }

        private void HandleRainAppliedOnTile(HexCoordinates hex, DisasterRainStrength strength)
        {
            if (WorldLaunch.IsVisit || SaveSync.SavesSuspended) return;
            if (illnessService == null || creatureIllness == null || !creatureIllness.enableIllnessSystem) return;
            if (!IsFrostColdUnlocked()) return;
            if (habitatManager == null) return;

            HabitatState habitat = habitatManager.FindHabitatByHex(hex);
            if (habitat == null || !habitat.IsFormedBiome || habitat.island != HabitatIsland.Starter)
                return;
            if (habitat.residents == null || habitat.residents.Count == 0) return;
            if (IsHabitatDiseaseBlocked(habitat.habitatId)) return;
            if (HabitatHasAnyIllResident(habitat)) return;

            float burst = Mathf.Max(0f, creatureIllness.starterRainCardExposureBurstSeconds);
            if (strength == DisasterRainStrength.Heavy) burst *= 1.35f;
            if (burst <= 0f) return;

            habitatExposures.TryGetValue(habitat.habitatId, out var exp);
            if (exp.Kind != CreatureIllnessKind.FrostCold || exp.Severity != CreatureIllnessSeverity.Normal)
            {
                exp.Kind = CreatureIllnessKind.FrostCold;
                exp.Severity = CreatureIllnessSeverity.Normal;
                exp.Seconds = 0f;
            }

            exp.Seconds += burst;
            float threshold = Mathf.Max(5f, creatureIllness.baseHazardExposureThresholdSeconds);
            if (exp.Seconds >= threshold)
            {
                exp.Seconds = 0f;
                habitatExposures[habitat.habitatId] = exp;

                if (TryInfectPatientZeroInHabitat(habitat, CreatureIllnessKind.FrostCold, CreatureIllnessSeverity.Normal, out string infectedId))
                {
                    if (simulation != null && simulation.IsRunning)
                    {
                        simulation.AdvanceTo(ProductionSeconds);
                        simulation.RefreshRates();
                    }
                    EmitSingleIllnessEvent(new CreatureIllnessEvent(
                        CreatureIllnessEventKind.InfectedPatientZero,
                        habitat.habitatId,
                        infectedId,
                        CreatureIllnessKind.FrostCold,
                        CreatureIllnessSeverity.Normal));
                    WorldSaveSystem.MarkDirty();
                    PublishState();
                    SyncSickCreatureAnimationSpeeds();
                }
            }
            else
            {
                habitatExposures[habitat.habitatId] = exp;
            }
        }

        private void EvaluateHabitatHazard(
            HabitatState habitat,
            DisasterRuntimeManager disasterMgr,
            bool wetUnlocked,
            bool heatUnlocked,
            bool frostUnlocked,
            bool solumbraUnlocked,
            out CreatureIllnessKind kind,
            out CreatureIllnessSeverity severity,
            out float rateMultiplier,
            out bool allTilesWarmthShielded)
        {
            kind = CreatureIllnessKind.None;
            severity = CreatureIllnessSeverity.Normal;
            rateMultiplier = 0f;
            allTilesWarmthShielded = false;

            if (habitat == null || habitat.members == null || habitat.members.Count == 0 ||
                worldGenerator == null || worldGenerator.MapTiles == null)
                return;

            int validTiles = 0;
            int warmthShieldedTiles = 0;
            bool hasChilledTile = false;
            float maxChillRatio = 0f;
            bool hasFrostGale = false;
            bool hasBlizzard = false;
            bool hasHailstorm = false;
            bool hasHeatwave = false;
            bool hasSandstorm = false;
            bool hasVolcanic = false;
            bool hasRainSquall = false;
            bool hasDampMist = false;
            bool hasCyclone = false;
            bool hasMonsoonTempest = false;
            bool hasFireOrDrought = false;
            bool hasSolarStorm = false;
            bool hasUmbralCorruption = false;

            for (int m = 0; m < habitat.members.Count; m++)
            {
                var member = habitat.members[m];
                if (member == null) continue;
                if (!worldGenerator.MapTiles.TryGetValue(member.hex, out GameObject tile) || tile == null)
                    continue;

                validTiles++;
                var st = tile.GetComponent<TileDisasterState>();
                if (st == null) continue;

                if (st.IsWarmthShielded) warmthShieldedTiles++;
                if (st.IsChilled)
                {
                    hasChilledTile = true;
                    float ratio = disasterMgr != null && disasterMgr.TryGetTileThermalSnapshot(member.hex, out var snap)
                        ? snap.ExposureRatio
                        : Mathf.Clamp01(st.chillExposureSeconds / 60f);
                    if (ratio > maxChillRatio) maxChillRatio = ratio;
                }

                foreach (var pair in st.ActiveDisasters)
                {
                    // Visitor-sent obstacles/disasters NEVER trigger illness exposure (Gate 5 Rule 2A).
                    if (disasterMgr != null &&
                        disasterMgr.TryGetInstance(pair.Value, out DisasterInstance inst) &&
                        inst != null && inst.isFromVisitor)
                    {
                        continue;
                    }

                    switch (pair.Key)
                    {
                        case DisasterKind.FrostGale: hasFrostGale = true; break;
                        case DisasterKind.Blizzard: hasBlizzard = true; break;
                        case DisasterKind.Hailstorm: hasHailstorm = true; break;
                        case DisasterKind.Heatwave: hasHeatwave = true; break;
                        case DisasterKind.Sandstorm: hasSandstorm = true; break;
                        case DisasterKind.VolcanicEruption: hasVolcanic = true; break;
                        case DisasterKind.RainSquall: hasRainSquall = true; break;
                        case DisasterKind.DampMist: hasDampMist = true; break;
                        case DisasterKind.Cyclone: hasCyclone = true; break;
                        case DisasterKind.MonsoonTempest: hasMonsoonTempest = true; break;
                        case DisasterKind.ForestFire:
                        case DisasterKind.Drought: hasFireOrDrought = true; break;
                        case DisasterKind.SolarStorm: hasSolarStorm = true; break;
                        case DisasterKind.UmbralCorruption: hasUmbralCorruption = true; break;
                    }
                }
            }

            allTilesWarmthShielded = validTiles > 0 && warmthShieldedTiles == validTiles;

            switch (habitat.island)
            {
                case HabitatIsland.Frost:
                    if (!frostUnlocked || allTilesWarmthShielded) return;
                    float frostMult = Mathf.Max(1f, creatureIllness.island4SevereColdExposureMultiplier);
                    if (hasHailstorm)
                    {
                        kind = CreatureIllnessKind.FrostCold;
                        severity = CreatureIllnessSeverity.Severe;
                        rateMultiplier = frostMult * 1.5f;
                    }
                    else if (hasBlizzard)
                    {
                        kind = CreatureIllnessKind.FrostCold;
                        severity = CreatureIllnessSeverity.Severe;
                        rateMultiplier = frostMult * 1.25f;
                    }
                    else if (hasFrostGale)
                    {
                        kind = CreatureIllnessKind.FrostCold;
                        severity = CreatureIllnessSeverity.Severe;
                        rateMultiplier = frostMult;
                    }
                    else if (hasChilledTile)
                    {
                        kind = CreatureIllnessKind.FrostCold;
                        severity = CreatureIllnessSeverity.Severe;
                        rateMultiplier = frostMult * Mathf.Clamp(0.65f + maxChillRatio * 0.6f, 0.65f, 1.35f);
                    }
                    break;

                case HabitatIsland.Arid:
                    if (!heatUnlocked) return;
                    if (hasVolcanic)
                    {
                        kind = CreatureIllnessKind.HeatFever;
                        severity = CreatureIllnessSeverity.Normal;
                        rateMultiplier = 1.4f;
                    }
                    else if (hasHeatwave)
                    {
                        kind = CreatureIllnessKind.HeatFever;
                        severity = CreatureIllnessSeverity.Normal;
                        rateMultiplier = 1.2f;
                    }
                    else if (hasSandstorm || hasFireOrDrought)
                    {
                        kind = CreatureIllnessKind.HeatFever;
                        severity = CreatureIllnessSeverity.Normal;
                        rateMultiplier = 1.0f;
                    }
                    break;

                case HabitatIsland.Starter:
                    if (hasRainSquall || hasCyclone)
                    {
                        // Starter RainSquall has ZERO illness risk before Island 2 unlocks;
                        // after Island 2 unlocks -> low GeneralDamp exposure (or Normal FrostCold after Island 4 unlocks).
                        if (wetUnlocked)
                        {
                            kind = frostUnlocked ? CreatureIllnessKind.FrostCold : CreatureIllnessKind.GeneralDamp;
                            severity = CreatureIllnessSeverity.Normal;
                            rateMultiplier = frostUnlocked ? 0.75f : 0.55f;
                        }
                    }
                    else if (heatUnlocked && hasFireOrDrought)
                    {
                        kind = CreatureIllnessKind.HeatFever;
                        severity = CreatureIllnessSeverity.Normal;
                        rateMultiplier = 0.9f;
                    }
                    break;

                case HabitatIsland.Wet:
                    if (hasMonsoonTempest)
                    {
                        kind = CreatureIllnessKind.GeneralDamp;
                        severity = CreatureIllnessSeverity.Normal;
                        rateMultiplier = 1.45f;
                    }
                    else if (hasCyclone)
                    {
                        kind = CreatureIllnessKind.GeneralDamp;
                        severity = CreatureIllnessSeverity.Normal;
                        rateMultiplier = 1.15f;
                    }
                    else if (hasDampMist)
                    {
                        kind = CreatureIllnessKind.GeneralDamp;
                        severity = CreatureIllnessSeverity.Normal;
                        rateMultiplier = 0.75f;
                    }
                    else if (heatUnlocked && hasFireOrDrought)
                    {
                        kind = CreatureIllnessKind.HeatFever;
                        severity = CreatureIllnessSeverity.Normal;
                        rateMultiplier = 0.85f;
                    }
                    break;

                case HabitatIsland.Solumbra:
                    if (!solumbraUnlocked) return;
                    if (hasSolarStorm || hasUmbralCorruption)
                    {
                        kind = CreatureIllnessKind.EclipseSickness;
                        severity = CreatureIllnessSeverity.Severe;
                        rateMultiplier = 1.35f;
                    }
                    break;
            }
        }

        /// <summary>
        /// Returns true if the biome at <paramref name="hex"/> has accumulated GeneralDamp exposure
        /// (used by Rainbow Sunbreak to allow proactively drying a damp biome).
        /// </summary>
        public bool HasHabitatDampExposure(HexCoordinates hex)
        {
            if (habitatManager == null) return false;
            HabitatState habitat = habitatManager.FindHabitatByHex(hex);
            if (habitat == null || string.IsNullOrEmpty(habitat.habitatId)) return false;
            return habitatExposures.TryGetValue(habitat.habitatId, out var exp) &&
                   exp.Kind == CreatureIllnessKind.GeneralDamp &&
                   exp.Seconds > 0.5f;
        }

        /// <summary>
        /// Clears accumulated GeneralDamp exposure on all habitats touching <paramref name="hexes"/>
        /// when Rainbow Sunbreak brightens the biome (does not cure already-sick creatures).
        /// </summary>
        public int ClearHabitatDampExposure(IReadOnlyList<HexCoordinates> hexes)
        {
            if (habitatManager == null || hexes == null || hexes.Count == 0) return 0;
            int cleared = 0;
            var visitedHabitats = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < hexes.Count; i++)
            {
                HabitatState habitat = habitatManager.FindHabitatByHex(hexes[i]);
                if (habitat == null || string.IsNullOrEmpty(habitat.habitatId)) continue;
                if (!visitedHabitats.Add(habitat.habitatId)) continue;
                if (habitatExposures.TryGetValue(habitat.habitatId, out var exp) &&
                    exp.Kind == CreatureIllnessKind.GeneralDamp)
                {
                    habitatExposures.Remove(habitat.habitatId);
                    cleared++;
                }
            }
            return cleared;
        }

        private static bool TryResolveSpontaneousIllnessForIsland(
            HabitatIsland island,
            bool heatUnlocked,
            bool frostUnlocked,
            bool solumbraUnlocked,
            bool allTilesWarmthShielded,
            out CreatureIllnessKind kind,
            out CreatureIllnessSeverity severity)
        {
            kind = CreatureIllnessKind.None;
            severity = CreatureIllnessSeverity.Normal;

            switch (island)
            {
                case HabitatIsland.Starter:
                case HabitatIsland.Wet:
                    kind = CreatureIllnessKind.GeneralDamp;
                    severity = CreatureIllnessSeverity.Normal;
                    return true;
                case HabitatIsland.Arid:
                    if (!heatUnlocked) return false;
                    kind = CreatureIllnessKind.HeatFever;
                    severity = CreatureIllnessSeverity.Normal;
                    return true;
                case HabitatIsland.Frost:
                    if (!frostUnlocked || allTilesWarmthShielded) return false;
                    kind = CreatureIllnessKind.FrostCold;
                    severity = CreatureIllnessSeverity.Severe;
                    return true;
                case HabitatIsland.Solumbra:
                    if (!solumbraUnlocked) return false;
                    kind = CreatureIllnessKind.EclipseSickness;
                    severity = CreatureIllnessSeverity.Normal;
                    return true;
                default:
                    return false;
            }
        }

        private bool TryRollSpontaneousPatientZero(
            HabitatState habitat,
            CreatureIllnessKind kind,
            CreatureIllnessSeverity severity,
            out string infectedId)
        {
            infectedId = null;
            if (habitat == null || habitat.residents == null || habitat.residents.Count == 0) return false;

            var eligible = new List<HabitatResident>(habitat.residents.Count);
            for (int i = 0; i < habitat.residents.Count; i++)
            {
                var r = habitat.residents[i];
                if (r != null && illnessService.IsEligibleForInfection(r.individualId))
                    eligible.Add(r);
            }
            if (eligible.Count == 0) return false;

            HabitatResident candidate = eligible[NextIllnessRandomInt(eligible.Count)];
            float chance = Mathf.Clamp01(
                creatureIllness.spontaneousBaseChance *
                creatureIllness.GetQualityRankSpontaneousMultiplier(candidate.qualityRank));
            if (illnessRng.NextDouble() >= chance) return false;

            var profile = creatureIllness.GetProfile(kind, severity);
            if (!illnessService.TryInfect(candidate.individualId, profile, out _)) return false;

            infectedId = candidate.individualId;
            return true;
        }

        private bool TryInfectPatientZeroInHabitat(
            HabitatState habitat,
            CreatureIllnessKind kind,
            CreatureIllnessSeverity severity,
            out string infectedId)
        {
            infectedId = null;
            if (illnessService == null || creatureIllness == null || habitat == null || habitat.residents == null)
                return false;

            var memberIds = new List<string>(habitat.residents.Count);
            for (int i = 0; i < habitat.residents.Count; i++)
            {
                if (habitat.residents[i] != null && !string.IsNullOrEmpty(habitat.residents[i].individualId))
                    memberIds.Add(habitat.residents[i].individualId);
            }

            var group = new IllnessGroupSnapshot(habitat.habitatId, IsHabitatDiseaseBlocked(habitat.habitatId), memberIds);
            var profile = creatureIllness.GetProfile(kind, severity);
            return illnessService.TryInfectRandomPatientZero(group, profile, NextIllnessRandomInt, out infectedId);
        }

        private bool HabitatHasAnyIllResident(HabitatState habitat)
        {
            if (illnessService == null || habitat == null || habitat.residents == null) return false;
            for (int i = 0; i < habitat.residents.Count; i++)
            {
                var r = habitat.residents[i];
                if (r != null && illnessService.IsIll(r.individualId)) return true;
            }
            return false;
        }

        private void BuildIllnessGroups(IReadOnlyList<HabitatState> habitats, List<IllnessGroupSnapshot> destination)
        {
            destination.Clear();
            if (habitats == null) return;
            for (int i = 0; i < habitats.Count; i++)
            {
                HabitatState h = habitats[i];
                if (h == null || !h.IsFormedBiome || h.residents == null || h.residents.Count == 0) continue;
                var ids = new List<string>(h.residents.Count);
                for (int r = 0; r < h.residents.Count; r++)
                {
                    if (h.residents[r] != null && !string.IsNullOrEmpty(h.residents[r].individualId))
                        ids.Add(h.residents[r].individualId);
                }
                destination.Add(new IllnessGroupSnapshot(h.habitatId, IsHabitatDiseaseBlocked(h.habitatId), ids));
            }
        }

        private int NextIllnessRandomInt(int maxExclusive) => maxExclusive <= 1 ? 0 : illnessRng.Next(maxExclusive);

        private void HandleIllnessEvents(List<CreatureIllnessEvent> events)
        {
            for (int i = 0; i < events.Count; i++)
                EmitSingleIllnessEvent(events[i]);
        }

        private void EmitSingleIllnessEvent(CreatureIllnessEvent evt)
        {
            if (EconomyHUD.IsPlayerOnMainScreen && !WorldLaunch.IsVisit)
            {
                string illnessLabel = CreatureIllnessSettings.GetIllnessDisplayName(evt.IllnessKind, evt.Severity);
                string creatureLabel = ResolveCreatureDisplayName(evt.IndividualId);
                if (evt.EventKind == CreatureIllnessEventKind.InfectedPatientZero)
                {
                    HexPlacementPreviewHUD.ShowFeedbackToast(
                        $"{creatureLabel} caught {illnessLabel}! Cure before it spreads in the biome.");
                }
                else if (evt.EventKind == CreatureIllnessEventKind.ContagionSpread)
                {
                    HexPlacementPreviewHUD.ShowFeedbackToast(
                        $"{illnessLabel} spread to {creatureLabel}!");
                }
                else if (evt.EventKind == CreatureIllnessEventKind.Recovered)
                {
                    HexPlacementPreviewHUD.ShowFeedbackToast(
                        $"{creatureLabel} fully recovered!");
                }
            }

            var listeners = CreatureIllnessChanged;
            if (listeners == null) return;
            foreach (Action<CreatureIllnessEvent> listener in listeners.GetInvocationList())
            {
                try { listener(evt); }
                catch (Exception ex) { Debug.LogException(ex, this); }
            }
        }

        private string ResolveCreatureDisplayName(string individualId)
        {
            if (string.IsNullOrEmpty(individualId)) return "A creature";
            if (CreatureCareManager.HasInstance)
            {
                string custom = CreatureCareManager.Instance.GetCustomName(individualId);
                if (!string.IsNullOrEmpty(custom)) return custom;
            }
            if (habitatManager != null && habitatManager.Habitats != null)
            {
                for (int i = 0; i < habitatManager.Habitats.Count; i++)
                {
                    var h = habitatManager.Habitats[i];
                    if (h == null || h.residents == null) continue;
                    for (int r = 0; r < h.residents.Count; r++)
                    {
                        if (h.residents[r] != null && h.residents[r].individualId == individualId)
                        {
                            SpeciesMappingEntry mapping = null;
                            habitatManager.Catalog?.speciesRegistry?.TryGetActiveBySpeciesId(h.residents[r].speciesId, out mapping);
                            return !string.IsNullOrEmpty(mapping?.displayName) ? mapping.displayName : h.residents[r].speciesId;
                        }
                    }
                }
            }
            return "A creature";
        }

        // ------------------------------------------------------------------
        // Public Query & Atomic Cure API (Used by Biome HUD & Creature HUD)
        // ------------------------------------------------------------------

        public CreatureIllnessView GetIllnessState(string individualId)
        {
            if (illnessService == null || string.IsNullOrEmpty(individualId)) return null;
            return illnessService.Read(individualId);
        }

        public List<CreatureMedicineRule> GetCureMedicinesForCreature(string individualId)
        {
            var view = GetIllnessState(individualId);
            if (view == null || !view.IsIll) return new List<CreatureMedicineRule>();
            if (cachedMedicineRules == null && creatureIllness != null)
                cachedMedicineRules = creatureIllness.BuildMedicineRules();
            return cachedMedicineRules != null
                ? cachedMedicineRules.GetMatchingMedicines(view.Kind)
                : new List<CreatureMedicineRule>();
        }

        /// <summary>
        /// Atomically cures an ill creature using 1 matching medicine from the player's Warehouse.
        /// Deducts Warehouse -> commits recovery/instant cure -> grants F7 Care bonus if applicable ->
        /// persists BOTH WorldSaveSystem and EconomySaveSystem immediately to guarantee save integrity.
        /// </summary>
        public bool TryCureCreature(string habitatId, string individualId, string medicineResourceId, out string feedback)
        {
            feedback = string.Empty;
            if (WorldLaunch.IsVisit)
            {
                feedback = "Cannot cure creatures while visiting another island.";
                return false;
            }
            if (WorldSaveSystem.Instance != null && WorldSaveSystem.Instance.SavesBlocked)
            {
                feedback = "Saving is paused on this island.";
                return false;
            }
            if (!PrepareFoodCommand(out feedback)) return false;
            if (illnessService == null || creatureIllness == null)
            {
                feedback = "Illness system is not active.";
                return false;
            }

            feeding = true;
            try
            {
                SettleFoodCommand();

                HabitatState habitat = !string.IsNullOrEmpty(habitatId)
                    ? habitatManager.FindHabitat(habitatId)
                    : null;
                HabitatResident resident = habitat?.residents?.Find(r => r.individualId == individualId);
                if (resident == null && habitatManager.Habitats != null)
                {
                    for (int i = 0; i < habitatManager.Habitats.Count && resident == null; i++)
                    {
                        var h = habitatManager.Habitats[i];
                        var found = h?.residents?.Find(r => r.individualId == individualId);
                        if (found != null) { habitat = h; resident = found; }
                    }
                }
                if (resident == null)
                {
                    feedback = "Creature is not currently placed in a biome.";
                    return false;
                }

                var view = illnessService.Read(individualId);
                if (view == null || !view.IsIll)
                {
                    feedback = view != null && view.IsRecovering
                        ? $"Already recovering ({Mathf.CeilToInt((float)view.RecoverySecondsRemaining)}s left)."
                        : "Creature is already healthy.";
                    return false;
                }

                if (cachedMedicineRules == null)
                    cachedMedicineRules = creatureIllness.BuildMedicineRules();
                if (!cachedMedicineRules.TryFind(medicineResourceId, out CreatureMedicineRule medicine))
                {
                    feedback = "Unknown medicine item.";
                    return false;
                }
                if (!medicine.CanCure(view.Kind))
                {
                    feedback = $"{medicine.DisplayName} cannot cure {CreatureIllnessSettings.GetIllnessDisplayName(view.Kind, view.Severity)}.";
                    return false;
                }

                ResourceInventory inv = Inventory;
                if (inv == null || inv.GetAmount(medicine.ResourceId) < 1)
                {
                    feedback = $"Out of {medicine.DisplayName} in Warehouse.";
                    return false;
                }

                var cost = new[] { new ResourceStack { resourceId = medicine.ResourceId, amount = 1 } };
                if (!inv.TryRemoveAll(cost))
                {
                    feedback = $"Out of {medicine.DisplayName} in Warehouse.";
                    return false;
                }

                CreatureIllnessProfile profile = creatureIllness.GetProfile(view.Kind, view.Severity);
                bool started;
                bool curedInstantly;
                string cureMessage;
                try
                {
                    started = illnessService.TryStartCure(individualId, medicine, profile, out curedInstantly, out cureMessage);
                }
                catch
                {
                    RollbackMedicineToInventory(inv, medicine.ResourceId);
                    throw;
                }

                if (!started)
                {
                    RollbackMedicineToInventory(inv, medicine.ResourceId);
                    feedback = cureMessage;
                    return false;
                }

                // F7 Aurora Panacea Elixir grants Care Progress bonus atomically alongside the instant cure.
                string careSuffix = string.Empty;
                if (curedInstantly && medicine.CareBonus > 0 && CreatureCareManager.Instance != null)
                {
                    CardRarity cardRarity = CardRarity.Common;
                    if (habitatManager.Catalog?.speciesRegistry != null &&
                        habitatManager.Catalog.speciesRegistry.TryGetActiveBySpeciesId(resident.speciesId, out var mapping) &&
                        mapping?.creatureCard != null)
                    {
                        cardRarity = mapping.creatureCard.rarity;
                    }

                    int careGained = CreatureCareManager.Instance.GrantCareBonus(
                        individualId,
                        resident.speciesId,
                        medicine.CareBonus,
                        cardRarity);
                    if (careGained > 0)
                        careSuffix = $" (+{careGained} Care)";
                }

                simulation.RefreshRates();
                PublishState();
                SyncSickCreatureAnimationSpeeds();

                // Persist BOTH world state (Recovering/Healthy) and economy state (medicine deducted) immediately.
                PersistAfterCollect();

                EmitSingleIllnessEvent(new CreatureIllnessEvent(
                    curedInstantly ? CreatureIllnessEventKind.Recovered : CreatureIllnessEventKind.CureStarted,
                    habitat != null ? habitat.habitatId : string.Empty,
                    individualId,
                    view.Kind,
                    view.Severity));

                feedback = cureMessage + careSuffix;
                return true;
            }
            finally
            {
                feeding = false;
            }
        }

        private void RollbackMedicineToInventory(ResourceInventory inv, string resourceId)
        {
            if (inv == null || string.IsNullOrEmpty(resourceId)) return;
            ResourceData res = ResolveResource(resourceId) ?? LumiWorld.Economy.Crafting.CraftingCatalog.GetResource(resourceId);
            if (res != null) inv.Add(res, 1);
        }

        // ------------------------------------------------------------------
        // Save / Restore Helpers (Called by ResourceProductionRuntime)
        // ------------------------------------------------------------------

        private void PopulateIllnessSaveFields(CreatureSaveRecord record)
        {
            if (record == null || illnessService == null) return;
            CreatureIllnessStateData state = illnessService.ExportState(record.individualId);
            record.illnessStatus = (int)state.Status;
            record.illnessKind = (int)state.Kind;
            record.illnessSeverity = (int)state.Severity;
            record.illnessRecoveryRemaining = state.RecoverySecondsRemaining;
            record.illnessImmunityRemaining = state.ImmunitySecondsRemaining;
            record.illnessContagionRemaining = state.ContagionSecondsRemaining;
        }

        private void RestoreIllnessFromSaveRecord(CreatureSaveRecord record, string speciesId = null)
        {
            if (record == null || string.IsNullOrEmpty(record.individualId)) return;
            if (illnessService == null) InitializeIllnessService();

            bool isLegend = !string.IsNullOrEmpty(speciesId) && IsLegendImmuneSpecies(speciesId);
            var status = Enum.IsDefined(typeof(CreatureIllnessStatus), record.illnessStatus)
                ? (CreatureIllnessStatus)record.illnessStatus
                : CreatureIllnessStatus.Healthy;
            var kind = Enum.IsDefined(typeof(CreatureIllnessKind), record.illnessKind)
                ? (CreatureIllnessKind)record.illnessKind
                : CreatureIllnessKind.None;
            var severity = Enum.IsDefined(typeof(CreatureIllnessSeverity), record.illnessSeverity)
                ? (CreatureIllnessSeverity)record.illnessSeverity
                : CreatureIllnessSeverity.Normal;

            double defaultImmunity = creatureIllness != null ? Math.Max(0d, creatureIllness.postCureImmunitySeconds) : 240d;
            double defaultContagion = creatureIllness != null
                ? creatureIllness.GetProfile(kind == CreatureIllnessKind.None ? CreatureIllnessKind.GeneralDamp : kind, severity).ContagionIntervalSeconds
                : 90d;

            illnessService.RestoreState(
                new CreatureIllnessStateData
                {
                    IndividualId = record.individualId,
                    Status = status,
                    Kind = kind,
                    Severity = severity,
                    RecoverySecondsRemaining = record.illnessRecoveryRemaining,
                    ImmunitySecondsRemaining = record.illnessImmunityRemaining,
                    ContagionSecondsRemaining = record.illnessContagionRemaining
                },
                isPermanentlyImmune: isLegend,
                defaultPostCureImmunitySeconds: defaultImmunity,
                defaultContagionIntervalSeconds: defaultContagion,
                overwriteExisting: true);
        }

        // ------------------------------------------------------------------
        // Runtime Creature Animation Slowdown Cue (Blueprint §8.1 Rule 4)
        // ------------------------------------------------------------------

        private void SyncSickCreatureAnimationSpeeds()
        {
            if (illnessService == null) return;
            float sickSpeed = creatureIllness != null ? Mathf.Clamp(creatureIllness.sickAnimationSpeedMultiplier, 0.2f, 1f) : 0.5f;

            var animals = AnimalMovementAI.GetActiveAnimals();
            if (animals == null || animals.Count == 0)
            {
                slowedSickIndividualIds.Clear();
                return;
            }

            for (int i = 0; i < animals.Count; i++)
            {
                AnimalMovementAI ai = animals[i];
                if (ai == null || ai.anim == null) continue;

                var identity = ai.GetComponent<HabitatPlacementIdentity>() ?? ai.GetComponentInParent<HabitatPlacementIdentity>();
                if (identity == null || string.IsNullOrEmpty(identity.PlacementId)) continue;

                string id = identity.PlacementId;
                bool isSick = illnessService.IsIll(id);
                bool wasSlowed = slowedSickIndividualIds.Contains(id);

                if (isSick && !wasSlowed)
                {
                    ApplyAnimationSpeed(ai.anim, sickSpeed);
                    slowedSickIndividualIds.Add(id);
                }
                else if (!isSick && wasSlowed)
                {
                    ApplyAnimationSpeed(ai.anim, 1f);
                    slowedSickIndividualIds.Remove(id);
                }
                else if (isSick)
                {
                    // Ensure newly cross-faded clips also stay sluggish while ill.
                    ApplyAnimationSpeed(ai.anim, sickSpeed);
                }
            }
        }

        private void RestoreAllSickAnimationSpeeds()
        {
            if (slowedSickIndividualIds.Count == 0) return;
            var animals = AnimalMovementAI.GetActiveAnimals();
            if (animals != null)
            {
                for (int i = 0; i < animals.Count; i++)
                {
                    var ai = animals[i];
                    if (ai == null || ai.anim == null) continue;
                    var identity = ai.GetComponent<HabitatPlacementIdentity>() ?? ai.GetComponentInParent<HabitatPlacementIdentity>();
                    if (identity != null && !string.IsNullOrEmpty(identity.PlacementId) && slowedSickIndividualIds.Contains(identity.PlacementId))
                        ApplyAnimationSpeed(ai.anim, 1f);
                }
            }
            slowedSickIndividualIds.Clear();
        }

        private static void ApplyAnimationSpeed(Animation anim, float speed)
        {
            if (anim == null) return;
            foreach (AnimationState animState in anim)
            {
                if (animState != null && Mathf.Abs(animState.speed - speed) > 0.01f)
                    animState.speed = speed;
            }
        }

        // ------------------------------------------------------------------
        // QA / Play Mode Test Helpers (Used by Island4PlayTestMenu)
        // ------------------------------------------------------------------

        public bool TestInfectRandomResident(
            CreatureIllnessKind kind,
            CreatureIllnessSeverity severity,
            HabitatIsland preferredIsland,
            out string infectedName,
            out string message,
            bool ignoreIslandUnlockGate = false)
        {
            infectedName = string.Empty;
            message = string.Empty;

            if (WorldLaunch.IsVisit || illnessService == null || habitatManager == null || habitatManager.Habitats == null)
            {
                message = "Production runtime or habitats unavailable.";
                return false;
            }

            if (!ignoreIslandUnlockGate && kind == CreatureIllnessKind.HeatFever && !IsHeatFeverUnlocked())
            {
                message = "Heat Fever is locked until Island 3 (Ember Dune) is unlocked.";
                return false;
            }
            if (!ignoreIslandUnlockGate && kind == CreatureIllnessKind.FrostCold && !IsFrostColdUnlocked())
            {
                message = "Frost Cold is locked until Island 4 (Frostveil) is unlocked.";
                return false;
            }
            if (!ignoreIslandUnlockGate && kind == CreatureIllnessKind.EclipseSickness && !IsSolumbraIllnessUnlocked())
            {
                message = "Eclipse Sickness is locked until Island 5 (Solumbra) is unlocked.";
                return false;
            }

            SyncIllnessResidents(habitatManager.Habitats);

            // Try preferred island first, then fall back to any formed habitat.
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < habitatManager.Habitats.Count; i++)
                {
                    var h = habitatManager.Habitats[i];
                    if (h == null || !h.IsFormedBiome || h.residents == null || h.residents.Count == 0) continue;
                    if (pass == 0 && preferredIsland != HabitatIsland.None && h.island != preferredIsland) continue;

                    if (TryInfectPatientZeroInHabitat(h, kind, severity, out string id))
                    {
                        keepTestIllness = true;
                        infectedName = ResolveCreatureDisplayName(id);
                        if (simulation != null && simulation.IsRunning)
                        {
                            simulation.AdvanceTo(ProductionSeconds);
                            simulation.RefreshRates();
                        }
                        EmitSingleIllnessEvent(new CreatureIllnessEvent(
                            CreatureIllnessEventKind.InfectedPatientZero,
                            h.habitatId,
                            id,
                            kind,
                            severity));
                        WorldSaveSystem.MarkDirty();
                        PublishState();
                        SyncSickCreatureAnimationSpeeds();
                        message = $"Infected {infectedName} in {h.affinity} with {CreatureIllnessSettings.GetIllnessDisplayName(kind, severity)}.";
                        return true;
                    }
                }
            }

            message = "No eligible non-Legend healthy resident found (or biome already has an ill creature / Sylvaegis ward).";
            return false;
        }

        public int TestHealAllIllnesses(bool clearImmunity = false)
        {
            if (WorldLaunch.IsVisit || illnessService == null || habitatManager == null || habitatManager.Habitats == null)
                return 0;

            int healed = 0;
            for (int i = 0; i < habitatManager.Habitats.Count; i++)
            {
                var h = habitatManager.Habitats[i];
                if (h == null || h.residents == null) continue;
                for (int r = 0; r < h.residents.Count; r++)
                {
                    var res = h.residents[r];
                    if (res == null || string.IsNullOrEmpty(res.individualId)) continue;
                    var view = illnessService.Read(res.individualId);
                    if (view == null) continue;
                    if (view.IsIll || view.IsRecovering || (clearImmunity && view.ImmunitySecondsRemaining > 0.01))
                    {
                        if (illnessService.ForceHeal(res.individualId, grantImmunitySeconds: 0d))
                            healed++;
                    }
                }
            }

            habitatExposures.Clear();
            if (healed > 0)
            {
                if (simulation != null && simulation.IsRunning)
                {
                    simulation.AdvanceTo(ProductionSeconds);
                    simulation.RefreshRates();
                }
                WorldSaveSystem.MarkDirty();
                PublishState();
                SyncSickCreatureAnimationSpeeds();
            }
            return healed;
        }

        public int TestForceContagionStep()
        {
            if (WorldLaunch.IsVisit || illnessService == null || creatureIllness == null || habitatManager == null)
                return 0;

            BuildIllnessGroups(habitatManager.Habitats, illnessGroupBuffer);
            illnessEventBuffer.Clear();
            double jump = Math.Max(creatureIllness.normalContagionIntervalSeconds,
                Math.Max(creatureIllness.heatFeverContagionIntervalSeconds, creatureIllness.severeFrostContagionIntervalSeconds)) + 1.0;

            illnessService.AdvanceActivePlayTime(
                jump,
                illnessGroupBuffer,
                creatureIllness.GetProfile,
                NextIllnessRandomInt,
                illnessEventBuffer);

            if (illnessEventBuffer.Count > 0)
            {
                HandleIllnessEvents(illnessEventBuffer);
                if (simulation != null && simulation.IsRunning)
                {
                    simulation.AdvanceTo(ProductionSeconds);
                    simulation.RefreshRates();
                }
                WorldSaveSystem.MarkDirty();
                PublishState();
                SyncSickCreatureAnimationSpeeds();
            }

            return illnessEventBuffer.Count;
        }

        public string BuildIllnessDiagnosticSummary()
        {
            var sb = new StringBuilder();
            sb.Append($"[IllnessStatus] HeatUnlocked={IsHeatFeverUnlocked()} | FrostUnlocked={IsFrostColdUnlocked()}");
            if (habitatManager == null || habitatManager.Habitats == null) return sb.ToString();

            int total = 0, ill = 0, recovering = 0, immune = 0, legend = 0;
            for (int i = 0; i < habitatManager.Habitats.Count; i++)
            {
                var h = habitatManager.Habitats[i];
                if (h == null || h.residents == null) continue;
                for (int r = 0; r < h.residents.Count; r++)
                {
                    var res = h.residents[r];
                    if (res == null) continue;
                    total++;
                    var v = GetIllnessState(res.individualId);
                    if (v == null) continue;
                    if (v.IsPermanentlyImmune) legend++;
                    else if (v.IsIll)
                    {
                        ill++;
                        sb.Append($"\n  - ILL: {ResolveCreatureDisplayName(res.individualId)} ({h.affinity}) -> " +
                                  $"{CreatureIllnessSettings.GetIllnessDisplayName(v.Kind, v.Severity)} | SpreadIn={v.ContagionSecondsRemaining:0.0}s");
                    }
                    else if (v.IsRecovering)
                    {
                        recovering++;
                        sb.Append($"\n  - RECOVERING: {ResolveCreatureDisplayName(res.individualId)} ({h.affinity}) -> {v.RecoverySecondsRemaining:0.0}s");
                    }
                    else if (v.ImmunitySecondsRemaining > 0.1)
                    {
                        immune++;
                    }
                }
            }
            sb.Append($"\n  Totals: Residents={total} | Ill={ill} | Recovering={recovering} | TempImmune={immune} | LegendImmune={legend}");
            return sb.ToString();
        }
    }
}
