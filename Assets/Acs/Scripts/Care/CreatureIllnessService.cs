using System;
using System.Collections.Generic;
using LumiWorld.Acs.TimeSystem;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Individual health lifecycle state. Stored as integer in save files; never renumber shipped values.
    /// </summary>
    public enum CreatureIllnessStatus
    {
        Healthy = 0,
        Ill = 1,
        Recovering = 2
    }

    /// <summary>
    /// High-level illness category for medicine matching and progression gating.
    /// Stored as integer in save files; never renumber shipped values.
    /// </summary>
    public enum CreatureIllnessKind
    {
        None = 0,
        GeneralDamp = 1,
        HeatFever = 2,
        FrostCold = 3,
        EclipseSickness = 4
    }

    /// <summary>
    /// Severity tier for an active illness (e.g., FrostCold is Normal on Starter and Severe on Frostveil).
    /// Stored as integer in save files; never renumber shipped values.
    /// </summary>
    public enum CreatureIllnessSeverity
    {
        Normal = 0,
        Severe = 1
    }

    public enum CreatureIllnessEventKind
    {
        InfectedPatientZero = 0,
        ContagionSpread = 1,
        CureStarted = 2,
        Recovered = 3
    }

    public readonly struct CreatureIllnessEvent
    {
        public readonly CreatureIllnessEventKind EventKind;
        public readonly string HabitatId;
        public readonly string IndividualId;
        public readonly string SourceIndividualId;
        public readonly CreatureIllnessKind IllnessKind;
        public readonly CreatureIllnessSeverity Severity;

        public CreatureIllnessEvent(
            CreatureIllnessEventKind eventKind,
            string habitatId,
            string individualId,
            CreatureIllnessKind illnessKind,
            CreatureIllnessSeverity severity,
            string sourceIndividualId = null)
        {
            EventKind = eventKind;
            HabitatId = habitatId ?? string.Empty;
            IndividualId = individualId ?? string.Empty;
            SourceIndividualId = sourceIndividualId ?? string.Empty;
            IllnessKind = illnessKind;
            Severity = severity;
        }
    }

    /// <summary>
    /// Read-only snapshot of an individual creature's illness/recovery/immunity state.
    /// </summary>
    public sealed class CreatureIllnessView
    {
        public string IndividualId { get; internal set; }
        public CreatureIllnessStatus Status { get; internal set; }
        public CreatureIllnessKind Kind { get; internal set; }
        public CreatureIllnessSeverity Severity { get; internal set; }
        public bool IsPermanentlyImmune { get; internal set; }
        public double RecoverySecondsRemaining { get; internal set; }
        public double RecoveryDurationSeconds { get; internal set; }
        public double ImmunitySecondsRemaining { get; internal set; }
        public double ContagionSecondsRemaining { get; internal set; }
        public bool IsIll => Status == CreatureIllnessStatus.Ill;
        public bool IsRecovering => Status == CreatureIllnessStatus.Recovering;
        public bool IsImmune => IsPermanentlyImmune || ImmunitySecondsRemaining > 1e-6;
        public bool CanProduce => Status == CreatureIllnessStatus.Healthy;
    }

    /// <summary>
    /// Plain C# DTO for save/restore and recall transfer. All zero values represent a Healthy creature
    /// so legacy save files deserialize cleanly without migration.
    /// </summary>
    public struct CreatureIllnessStateData
    {
        public string IndividualId;
        public CreatureIllnessStatus Status;
        public CreatureIllnessKind Kind;
        public CreatureIllnessSeverity Severity;
        public double RecoverySecondsRemaining;
        public double ImmunitySecondsRemaining;
        public double ContagionSecondsRemaining;
    }

    /// <summary>
    /// Data-driven timing and contagion profile for a (Kind, Severity) illness pair.
    /// </summary>
    public readonly struct CreatureIllnessProfile
    {
        public readonly CreatureIllnessKind Kind;
        public readonly CreatureIllnessSeverity Severity;
        public readonly double RecoverySeconds;
        public readonly double ContagionIntervalSeconds;
        public readonly double ImmunitySeconds;

        public CreatureIllnessProfile(
            CreatureIllnessKind kind,
            CreatureIllnessSeverity severity,
            double recoverySeconds,
            double contagionIntervalSeconds,
            double immunitySeconds)
        {
            Kind = kind;
            Severity = severity;
            RecoverySeconds = Math.Max(0.1, recoverySeconds);
            ContagionIntervalSeconds = Math.Max(1.0, contagionIntervalSeconds);
            ImmunitySeconds = Math.Max(0.0, immunitySeconds);
        }
    }

    /// <summary>
    /// Data-driven medicine cure rule. Contains no Unity references or hard-coded game scene logic.
    /// </summary>
    public sealed class CreatureMedicineRule
    {
        public string ResourceId { get; }
        public string DisplayName { get; }
        public bool IsInstantCure { get; }
        public int CareBonus { get; }
        public double BonusImmunitySeconds { get; }
        private readonly HashSet<CreatureIllnessKind> curableKinds;

        public CreatureMedicineRule(
            string resourceId,
            string displayName,
            IEnumerable<CreatureIllnessKind> curableKinds,
            bool isInstantCure = false,
            int careBonus = 0,
            double bonusImmunitySeconds = 0d)
        {
            if (string.IsNullOrWhiteSpace(resourceId))
                throw new ArgumentException("Medicine resource ID is required.", nameof(resourceId));

            ResourceId = resourceId.Trim();
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? ResourceId : displayName.Trim();
            IsInstantCure = isInstantCure;
            CareBonus = Math.Max(0, careBonus);
            BonusImmunitySeconds = Math.Max(0d, bonusImmunitySeconds);
            this.curableKinds = new HashSet<CreatureIllnessKind>();
            if (curableKinds != null)
            {
                foreach (var kind in curableKinds)
                {
                    if (kind != CreatureIllnessKind.None)
                        this.curableKinds.Add(kind);
                }
            }
        }

        public bool CanCure(CreatureIllnessKind kind)
        {
            return kind != CreatureIllnessKind.None && curableKinds.Contains(kind);
        }
    }

    public sealed class CreatureMedicineRules
    {
        private readonly List<CreatureMedicineRule> all = new List<CreatureMedicineRule>();
        private readonly Dictionary<string, CreatureMedicineRule> byId =
            new Dictionary<string, CreatureMedicineRule>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<CreatureMedicineRule> All => all;

        public CreatureMedicineRules(IEnumerable<CreatureMedicineRule> medicines)
        {
            if (medicines == null) return;
            foreach (var med in medicines)
            {
                if (med == null || string.IsNullOrWhiteSpace(med.ResourceId)) continue;
                if (byId.ContainsKey(med.ResourceId)) continue;
                all.Add(med);
                byId.Add(med.ResourceId, med);
            }
        }

        public bool TryFind(string resourceId, out CreatureMedicineRule rule)
        {
            rule = null;
            if (string.IsNullOrWhiteSpace(resourceId)) return false;
            return byId.TryGetValue(resourceId.Trim(), out rule);
        }

        public List<CreatureMedicineRule> GetMatchingMedicines(CreatureIllnessKind kind)
        {
            var matches = new List<CreatureMedicineRule>();
            if (kind == CreatureIllnessKind.None) return matches;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].CanCure(kind))
                    matches.Add(all[i]);
            }
            return matches;
        }
    }

    /// <summary>
    /// Habitat membership group passed into contagion and patient-zero selection.
    /// Pure C# value object with zero Unity or HabitatState dependency.
    /// </summary>
    public readonly struct IllnessGroupSnapshot
    {
        public readonly string GroupId;
        public readonly bool IsDiseaseBlocked;
        public readonly IReadOnlyList<string> MemberIds;

        public IllnessGroupSnapshot(string groupId, bool isDiseaseBlocked, IReadOnlyList<string> memberIds)
        {
            GroupId = groupId ?? string.Empty;
            IsDiseaseBlocked = isDiseaseBlocked;
            MemberIds = memberIds ?? Array.Empty<string>();
        }
    }

    /// <summary>
    /// Pure C# reusable illness, recovery, immunity and biome contagion core.
    /// Completely independent of CreatureCareService (Hunger), UI, UnityEngine, island names,
    /// medicine inventory, and save storage.
    /// </summary>
    public sealed class CreatureIllnessService
    {
        private const double BoundaryTolerance = 1e-9;

        private sealed class Timeline : ITimeSource
        {
            public double MonotonicSeconds { get; set; }
            public double UtcSeconds => 0;
        }

        private sealed class Individual
        {
            public string id;
            public bool permanentlyImmune;
            public CreatureIllnessStatus status;
            public CreatureIllnessKind kind;
            public CreatureIllnessSeverity severity;
            public double recoveryDuration;
            public double pendingImmunityOnRecovery;
            public double immunityRemaining;
            public double contagionRemaining;
        }

        private readonly Timeline timeline;
        private readonly TimerService timers;
        private readonly Dictionary<string, Individual> individuals =
            new Dictionary<string, Individual>(StringComparer.Ordinal);

        public double GameSeconds => timeline.MonotonicSeconds;
        public long Revision { get; private set; }

        public CreatureIllnessService(double initialGameSeconds)
        {
            ValidateTime(initialGameSeconds);
            timeline = new Timeline { MonotonicSeconds = initialGameSeconds };
            timers = new TimerService(new GameClock(timeline));
        }

        private static string RecoveryTimerId(string id) => "ill_rec:" + id;

        public void Register(string id, bool isPermanentlyImmune = false)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("Individual ID is required.", nameof(id));

            if (!individuals.TryGetValue(id, out var state))
            {
                state = new Individual
                {
                    id = id,
                    permanentlyImmune = isPermanentlyImmune,
                    status = CreatureIllnessStatus.Healthy,
                    kind = CreatureIllnessKind.None,
                    severity = CreatureIllnessSeverity.Normal
                };
                individuals.Add(id, state);
                Revision++;
                return;
            }

            if (state.permanentlyImmune != isPermanentlyImmune)
            {
                state.permanentlyImmune = isPermanentlyImmune;
                if (isPermanentlyImmune && state.status != CreatureIllnessStatus.Healthy)
                {
                    ForceHealthyInternal(state, grantImmunitySeconds: 0d);
                }
                Revision++;
            }
        }

        /// <summary>
        /// Restores saved illness state for an individual (used by WorldSave load and CreatureRecall).
        /// Always safe for legacy saves where all fields default to 0 (Healthy).
        /// Legend/permanently immune individuals are always forced Healthy.
        /// </summary>
        public void RestoreState(
            CreatureIllnessStateData data,
            bool isPermanentlyImmune,
            double defaultPostCureImmunitySeconds = 240d,
            double defaultContagionIntervalSeconds = 90d,
            bool overwriteExisting = false)
        {
            if (string.IsNullOrWhiteSpace(data.IndividualId)) return;
            if (!overwriteExisting && individuals.ContainsKey(data.IndividualId))
            {
                if (isPermanentlyImmune)
                    Register(data.IndividualId, isPermanentlyImmune: true);
                return;
            }

            if (!individuals.TryGetValue(data.IndividualId, out var state))
            {
                state = new Individual { id = data.IndividualId };
                individuals.Add(data.IndividualId, state);
            }

            timers.Cancel(RecoveryTimerId(state.id));
            state.permanentlyImmune = isPermanentlyImmune;
            state.status = CreatureIllnessStatus.Healthy;
            state.kind = CreatureIllnessKind.None;
            state.severity = CreatureIllnessSeverity.Normal;
            state.recoveryDuration = 0d;
            state.pendingImmunityOnRecovery = Math.Max(0d, defaultPostCureImmunitySeconds);
            state.immunityRemaining = SanitizeNonNegative(data.ImmunitySecondsRemaining);
            state.contagionRemaining = 0d;

            if (isPermanentlyImmune)
            {
                state.immunityRemaining = 0d;
                Revision++;
                return;
            }

            CreatureIllnessKind kind = Enum.IsDefined(typeof(CreatureIllnessKind), data.Kind)
                ? data.Kind
                : CreatureIllnessKind.None;
            CreatureIllnessSeverity severity = Enum.IsDefined(typeof(CreatureIllnessSeverity), data.Severity)
                ? data.Severity
                : CreatureIllnessSeverity.Normal;

            if (data.Status == CreatureIllnessStatus.Ill && kind != CreatureIllnessKind.None)
            {
                state.status = CreatureIllnessStatus.Ill;
                state.kind = kind;
                state.severity = severity;
                double savedContagion = SanitizeNonNegative(data.ContagionSecondsRemaining);
                state.contagionRemaining = savedContagion > 1e-4
                    ? savedContagion
                    : Math.Max(1.0, defaultContagionIntervalSeconds);
                state.immunityRemaining = 0d;
            }
            else if (data.Status == CreatureIllnessStatus.Recovering && kind != CreatureIllnessKind.None)
            {
                double rem = SanitizeNonNegative(data.RecoverySecondsRemaining);
                if (rem <= BoundaryTolerance)
                {
                    // Recovery already finished right before save.
                    state.status = CreatureIllnessStatus.Healthy;
                    state.kind = CreatureIllnessKind.None;
                    state.severity = CreatureIllnessSeverity.Normal;
                    if (state.immunityRemaining <= 1e-4)
                        state.immunityRemaining = Math.Max(0d, defaultPostCureImmunitySeconds);
                }
                else
                {
                    state.status = CreatureIllnessStatus.Recovering;
                    state.kind = kind;
                    state.severity = severity;
                    state.recoveryDuration = rem;
                    state.pendingImmunityOnRecovery = Math.Max(0d, defaultPostCureImmunitySeconds);
                    timers.StartCountdown(RecoveryTimerId(state.id), rem, OfflineTimerPolicy.Advance);
                }
            }

            Revision++;
        }

        public CreatureIllnessStateData ExportState(string id)
        {
            if (string.IsNullOrEmpty(id) || !individuals.TryGetValue(id, out var state))
            {
                return new CreatureIllnessStateData
                {
                    IndividualId = id ?? string.Empty,
                    Status = CreatureIllnessStatus.Healthy,
                    Kind = CreatureIllnessKind.None,
                    Severity = CreatureIllnessSeverity.Normal
                };
            }

            return new CreatureIllnessStateData
            {
                IndividualId = state.id,
                Status = state.status,
                Kind = state.kind,
                Severity = state.severity,
                RecoverySecondsRemaining = state.status == CreatureIllnessStatus.Recovering
                    ? Math.Max(0d, timers.RemainingSeconds(RecoveryTimerId(state.id)))
                    : 0d,
                ImmunitySecondsRemaining = Math.Max(0d, state.immunityRemaining),
                ContagionSecondsRemaining = state.status == CreatureIllnessStatus.Ill
                    ? Math.Max(0d, state.contagionRemaining)
                    : 0d
            };
        }

        /// <summary>
        /// Unknown/unregistered IDs default to true so newly spawning residents aren't erroneously halted
        /// before their first registration sync.
        /// </summary>
        public bool CanProduce(string id)
        {
            if (string.IsNullOrEmpty(id) || !individuals.TryGetValue(id, out var state))
                return true;
            return state.status == CreatureIllnessStatus.Healthy;
        }

        public bool IsIll(string id) =>
            !string.IsNullOrEmpty(id) &&
            individuals.TryGetValue(id, out var state) &&
            state.status == CreatureIllnessStatus.Ill;

        public CreatureIllnessView Read(string id)
        {
            if (string.IsNullOrEmpty(id) || !individuals.TryGetValue(id, out var state))
                return null;

            return new CreatureIllnessView
            {
                IndividualId = state.id,
                Status = state.status,
                Kind = state.kind,
                Severity = state.severity,
                IsPermanentlyImmune = state.permanentlyImmune,
                RecoverySecondsRemaining = state.status == CreatureIllnessStatus.Recovering
                    ? Math.Max(0d, timers.RemainingSeconds(RecoveryTimerId(state.id)))
                    : 0d,
                RecoveryDurationSeconds = state.status == CreatureIllnessStatus.Recovering
                    ? state.recoveryDuration
                    : 0d,
                ImmunitySecondsRemaining = Math.Max(0d, state.immunityRemaining),
                ContagionSecondsRemaining = state.status == CreatureIllnessStatus.Ill
                    ? Math.Max(0d, state.contagionRemaining)
                    : 0d
            };
        }

        public bool IsEligibleForInfection(string id)
        {
            if (string.IsNullOrEmpty(id) || !individuals.TryGetValue(id, out var state))
                return false;
            return !state.permanentlyImmune &&
                   state.status == CreatureIllnessStatus.Healthy &&
                   state.immunityRemaining <= BoundaryTolerance;
        }

        /// <summary>
        /// Infects a specific individual if eligible (Healthy, non-Legend, and not in Immunity grace period).
        /// </summary>
        public bool TryInfect(
            string id,
            CreatureIllnessProfile profile,
            out string reason)
        {
            if (profile.Kind == CreatureIllnessKind.None)
            {
                reason = "Invalid illness kind.";
                return false;
            }
            if (string.IsNullOrEmpty(id) || !individuals.TryGetValue(id, out var state))
            {
                reason = "Creature is not registered.";
                return false;
            }
            if (state.permanentlyImmune)
            {
                reason = "Legend creature is immune to illness.";
                return false;
            }
            if (state.status != CreatureIllnessStatus.Healthy)
            {
                reason = state.status == CreatureIllnessStatus.Ill
                    ? "Creature is already ill."
                    : "Creature is currently recovering.";
                return false;
            }
            if (state.immunityRemaining > BoundaryTolerance)
            {
                reason = "Creature has post-cure immunity.";
                return false;
            }

            timers.Cancel(RecoveryTimerId(state.id));
            state.status = CreatureIllnessStatus.Ill;
            state.kind = profile.Kind;
            state.severity = profile.Severity;
            state.recoveryDuration = 0d;
            state.contagionRemaining = profile.ContagionIntervalSeconds;
            Revision++;
            reason = string.Empty;
            return true;
        }

        /// <summary>
        /// Patient-Zero infection: infects at most ONE random eligible non-Legend, non-immune resident
        /// in a habitat group. By default refuses to mass-infect a group that already has an ill resident
        /// (ongoing spread happens gradually via biome contagion instead).
        /// </summary>
        public bool TryInfectRandomPatientZero(
            IllnessGroupSnapshot group,
            CreatureIllnessProfile profile,
            Func<int, int> nextRandomInt,
            out string infectedId,
            bool allowIfGroupAlreadyIll = false)
        {
            infectedId = null;
            if (group.IsDiseaseBlocked || group.MemberIds == null || group.MemberIds.Count == 0)
                return false;

            if (!allowIfGroupAlreadyIll)
            {
                for (int i = 0; i < group.MemberIds.Count; i++)
                {
                    if (IsIll(group.MemberIds[i]))
                        return false;
                }
            }

            var eligible = new List<string>(group.MemberIds.Count);
            for (int i = 0; i < group.MemberIds.Count; i++)
            {
                string memberId = group.MemberIds[i];
                if (IsEligibleForInfection(memberId))
                    eligible.Add(memberId);
            }

            if (eligible.Count == 0)
                return false;

            int pick = 0;
            if (eligible.Count > 1 && nextRandomInt != null)
            {
                pick = nextRandomInt(eligible.Count);
                if (pick < 0) pick = 0;
                if (pick >= eligible.Count) pick = eligible.Count - 1;
            }

            string targetId = eligible[pick];
            if (!TryInfect(targetId, profile, out _))
                return false;

            infectedId = targetId;
            return true;
        }

        /// <summary>
        /// Starts curing an ill creature with a validated medicine rule.
        /// Instant medicines (e.g. F7 Aurora Panacea Elixir) heal immediately in 0s and grant Immunity.
        /// Standard medicines move Ill -> Recovering for profile.RecoverySeconds (e.g. 5s normal, 8s severe).
        /// </summary>
        public bool TryStartCure(
            string id,
            CreatureMedicineRule medicine,
            CreatureIllnessProfile profile,
            out bool curedInstantly,
            out string reason)
        {
            curedInstantly = false;
            if (medicine == null)
            {
                reason = "Invalid medicine.";
                return false;
            }
            if (string.IsNullOrEmpty(id) || !individuals.TryGetValue(id, out var state))
            {
                reason = "Creature not found.";
                return false;
            }
            if (state.status == CreatureIllnessStatus.Healthy)
            {
                reason = "Creature is already healthy.";
                return false;
            }
            if (state.status == CreatureIllnessStatus.Recovering)
            {
                reason = "Creature is already recovering.";
                return false;
            }
            if (!medicine.CanCure(state.kind))
            {
                reason = $"{medicine.DisplayName} does not cure this illness.";
                return false;
            }

            double immunitySeconds = profile.ImmunitySeconds + medicine.BonusImmunitySeconds;
            timers.Cancel(RecoveryTimerId(state.id));

            if (medicine.IsInstantCure || profile.RecoverySeconds <= BoundaryTolerance)
            {
                ForceHealthyInternal(state, immunitySeconds);
                curedInstantly = true;
                Revision++;
                reason = $"Cured immediately with {medicine.DisplayName}!";
                return true;
            }

            state.status = CreatureIllnessStatus.Recovering;
            state.recoveryDuration = profile.RecoverySeconds;
            state.pendingImmunityOnRecovery = immunitySeconds;
            state.contagionRemaining = 0d;
            timers.StartCountdown(RecoveryTimerId(state.id), profile.RecoverySeconds, OfflineTimerPolicy.Advance);
            Revision++;
            reason = $"Administered {medicine.DisplayName}. Recovering ({profile.RecoverySeconds:0.#}s)...";
            return true;
        }

        public double SecondsToNextRecoveryBoundary()
        {
            double min = double.PositiveInfinity;
            foreach (var state in individuals.Values)
            {
                if (state.status != CreatureIllnessStatus.Recovering) continue;
                double rem = timers.RemainingSeconds(RecoveryTimerId(state.id));
                if (rem < min) min = rem;
            }
            return min;
        }

        /// <summary>
        /// Advances Recovery countdowns to the exact GameClock timestamp (split-safe with CareProductionSimulation).
        /// Does NOT trigger new infections or contagion (those strictly run in AdvanceActivePlayTime).
        /// </summary>
        public void AdvanceRecoveryTo(double gameSeconds, List<CreatureIllnessEvent> eventsOut = null)
        {
            ValidateTime(gameSeconds);
            // Đồng hồ bệnh có thể đã đi trước đồng hồ chăm sóc (khởi tạo bằng ProductionSeconds, hoặc nạp từ save).
            // Thời điểm cũ hơn thì không có gì để hồi phục thêm: bỏ qua, không ném lỗi làm dừng cả vòng cập nhật biome.
            if (gameSeconds < GameSeconds) return;

            timeline.MonotonicSeconds = gameSeconds;
            timers.Tick();

            foreach (var state in individuals.Values)
            {
                if (state.status != CreatureIllnessStatus.Recovering) continue;
                double remaining = timers.RemainingSeconds(RecoveryTimerId(state.id));
                if (!timers.TryConsumeSignals(RecoveryTimerId(state.id), out _) && remaining > BoundaryTolerance)
                    continue;

                CreatureIllnessKind finishedKind = state.kind;
                CreatureIllnessSeverity finishedSeverity = state.severity;
                double immunity = state.pendingImmunityOnRecovery;
                ForceHealthyInternal(state, immunity);
                Revision++;
                eventsOut?.Add(new CreatureIllnessEvent(
                    CreatureIllnessEventKind.Recovered,
                    string.Empty,
                    state.id,
                    finishedKind,
                    finishedSeverity));
            }
        }

        /// <summary>
        /// Advances post-cure immunity timers and biome contagion ONLY during valid active gameplay time.
        /// Never called when paused, off main screen, offline, or visiting another player's world.
        /// </summary>
        public void AdvanceActivePlayTime(
            double activeDeltaSeconds,
            IReadOnlyList<IllnessGroupSnapshot> groups,
            Func<CreatureIllnessKind, CreatureIllnessSeverity, CreatureIllnessProfile> profileResolver,
            Func<int, int> nextRandomInt,
            List<CreatureIllnessEvent> eventsOut = null)
        {
            if (double.IsNaN(activeDeltaSeconds) || double.IsInfinity(activeDeltaSeconds) || activeDeltaSeconds <= 0d)
                return;

            // 1. Tick post-cure immunity grace periods down during active play.
            foreach (var state in individuals.Values)
            {
                if (state.immunityRemaining > 0d)
                {
                    double next = Math.Max(0d, state.immunityRemaining - activeDeltaSeconds);
                    if (next <= BoundaryTolerance) next = 0d;
                    if (state.immunityRemaining > 0d && next == 0d) Revision++;
                    state.immunityRemaining = next;
                }
            }

            if (groups == null || groups.Count == 0 || profileResolver == null)
                return;

            // 2. Tick contagion timers for sick creatures inside each active formed biome group.
            //    Contagion infects ONE random eligible resident per cycle — never the whole biome at once.
            for (int g = 0; g < groups.Count; g++)
            {
                IllnessGroupSnapshot group = groups[g];
                if (group.IsDiseaseBlocked || group.MemberIds == null || group.MemberIds.Count <= 1)
                    continue;

                // Snapshot current sick sources so a creature infected on this tick doesn't also spread on the same tick.
                List<string> activeSources = null;
                for (int m = 0; m < group.MemberIds.Count; m++)
                {
                    string memberId = group.MemberIds[m];
                    if (IsIll(memberId))
                    {
                        activeSources ??= new List<string>(4);
                        activeSources.Add(memberId);
                    }
                }

                if (activeSources == null) continue;

                for (int s = 0; s < activeSources.Count; s++)
                {
                    string sourceId = activeSources[s];
                    if (!individuals.TryGetValue(sourceId, out var sourceState) ||
                        sourceState.status != CreatureIllnessStatus.Ill)
                        continue;

                    CreatureIllnessProfile profile = profileResolver(sourceState.kind, sourceState.severity);
                    if (sourceState.contagionRemaining <= 0d)
                        sourceState.contagionRemaining = profile.ContagionIntervalSeconds;

                    sourceState.contagionRemaining -= activeDeltaSeconds;
                    if (sourceState.contagionRemaining > BoundaryTolerance)
                        continue;

                    // Attempt to spread to 1 eligible healthy non-Legend neighbor in the same biome.
                    if (TryInfectRandomPatientZero(
                            group,
                            profile,
                            nextRandomInt,
                            out string newlyInfectedId,
                            allowIfGroupAlreadyIll: true))
                    {
                        eventsOut?.Add(new CreatureIllnessEvent(
                            CreatureIllnessEventKind.ContagionSpread,
                            group.GroupId,
                            newlyInfectedId,
                            profile.Kind,
                            profile.Severity,
                            sourceId));
                    }

                    // Reset timer for next cycle regardless of whether anyone else is currently eligible
                    // (e.g. another resident's immunity might expire later).
                    sourceState.contagionRemaining = profile.ContagionIntervalSeconds;
                }
            }
        }

        /// <summary>
        /// Advances already-started Recovery countdowns and Immunity timers across offline elapsed time.
        /// Strictly causes ZERO new infections and ZERO contagion spread while offline.
        /// Returns true if any creature completed recovery during this offline slice.
        /// </summary>
        public bool AdvanceOffline(double offlineSeconds, List<CreatureIllnessEvent> eventsOut = null)
        {
            if (double.IsNaN(offlineSeconds) || double.IsInfinity(offlineSeconds) || offlineSeconds <= 0d)
                return false;

            bool anyRecovered = false;
            foreach (var state in individuals.Values)
            {
                if (state.status == CreatureIllnessStatus.Recovering)
                {
                    double rem = Math.Max(0d, timers.RemainingSeconds(RecoveryTimerId(state.id)));
                    if (offlineSeconds + BoundaryTolerance >= rem)
                    {
                        double excessAfterRecovery = Math.Max(0d, offlineSeconds - rem);
                        double immunityLeft = Math.Max(0d, state.pendingImmunityOnRecovery - excessAfterRecovery);
                        CreatureIllnessKind finishedKind = state.kind;
                        CreatureIllnessSeverity finishedSeverity = state.severity;
                        ForceHealthyInternal(state, immunityLeft);
                        anyRecovered = true;
                        Revision++;
                        eventsOut?.Add(new CreatureIllnessEvent(
                            CreatureIllnessEventKind.Recovered,
                            string.Empty,
                            state.id,
                            finishedKind,
                            finishedSeverity));
                    }
                    else
                    {
                        double newRem = rem - offlineSeconds;
                        timers.Cancel(RecoveryTimerId(state.id));
                        timers.StartCountdown(RecoveryTimerId(state.id), newRem, OfflineTimerPolicy.Advance);
                        state.recoveryDuration = Math.Max(state.recoveryDuration, newRem);
                    }
                }
                else if (state.status == CreatureIllnessStatus.Healthy && state.immunityRemaining > 0d)
                {
                    double nextImmunity = Math.Max(0d, state.immunityRemaining - offlineSeconds);
                    if (nextImmunity <= BoundaryTolerance) nextImmunity = 0d;
                    if (state.immunityRemaining > 0d && nextImmunity == 0d) Revision++;
                    state.immunityRemaining = nextImmunity;
                }
                // Status == Ill: stays Ill with contagion timer completely frozen while offline.
            }

            return anyRecovered;
        }

        /// <summary>
        /// Clears active illness immediately (QA / recovery utility).
        /// </summary>
        public bool ForceHeal(string id, double grantImmunitySeconds = 0d)
        {
            if (string.IsNullOrEmpty(id) || !individuals.TryGetValue(id, out var state))
                return false;
            if (state.status == CreatureIllnessStatus.Healthy && state.immunityRemaining <= 0d && grantImmunitySeconds <= 0d)
                return false;

            ForceHealthyInternal(state, Math.Max(0d, grantImmunitySeconds));
            Revision++;
            return true;
        }

        private void ForceHealthyInternal(Individual state, double grantImmunitySeconds)
        {
            timers.Cancel(RecoveryTimerId(state.id));
            state.status = CreatureIllnessStatus.Healthy;
            state.kind = CreatureIllnessKind.None;
            state.severity = CreatureIllnessSeverity.Normal;
            state.recoveryDuration = 0d;
            state.contagionRemaining = 0d;
            state.immunityRemaining = state.permanentlyImmune ? 0d : Math.Max(0d, grantImmunitySeconds);
        }

        private static double SanitizeNonNegative(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0d) return 0d;
            return value;
        }

        private static void ValidateTime(double value)
        {
            if (value < 0 || double.IsNaN(value) || double.IsInfinity(value))
                throw new ArgumentOutOfRangeException(nameof(value));
        }
    }
}
