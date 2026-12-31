using System;

namespace LumiWorld.Guardians.Core
{
    public enum IslandGuardianPhase
    {
        Awake = 0,
        Sleeping = 1
    }

    /// <summary>
    /// Reusable, engine-independent configuration for any Island Guardian companion
    /// (e.g., Tet 2026 Goat, future Mid-Autumn / Winter / Zodiac guardians).
    /// </summary>
    [Serializable]
    public sealed class IslandGuardianConfig
    {
        public string GuardianId = "guardian.tet2026.goat";
        public string DisplayName = "Goat";
        public string Title = "Celestial Spring Guardian";
        public string ModelResourcePath = "Guardians/Goat_Tet2026_Animated";
        public string PortraitResourcePath = "Guardians/Goat_Portrait";

        /// <summary>Scale multiplier in world units (~2.15f matches 1 full hex tile diameter).</summary>
        public float WorldDiameter = 2.15f;

        /// <summary>Automatic island-wide care sweep interval while Awake (default 1 hour).</summary>
        public double CareIntervalSeconds = 3600.0;

        /// <summary>Rest cooldown after performing an island care sweep or blocking visitor sabotage (default 3 hours).</summary>
        public double SleepDurationSeconds = 10800.0;

        /// <summary>Passive buffs active on the assigned island while Awake.</summary>
        public float ProductionSpeedBonus = 0.15f;
        public float HungerDecayReduction = 0.20f;
        public float BreedingSuccessBonus = 0.05f;
        public bool CanBlockVisitorSabotage = true;
    }

    [Serializable]
    public sealed class IslandGuardianSnapshot
    {
        public int Version = 1;
        public string GuardianId;
        public string AssignedIslandId;
        public IslandGuardianPhase Phase = IslandGuardianPhase.Awake;
        public double NextCareCheckAtUtc;
        public double SleepEndsAtUtc;
    }

    /// <summary>
    /// Pure C# state machine for any Island Guardian (Method A: 1h auto-care check while Awake,
    /// enters 3h Sleep immediately after clearing disasters/hunger OR blocking 1 visitor sabotage card).
    /// Supports real-time & offline progression via UTC timestamps.
    /// </summary>
    public sealed class IslandGuardianStateMachine
    {
        public IslandGuardianConfig Config { get; }
        public string AssignedIslandId { get; private set; }
        public IslandGuardianPhase Phase { get; private set; } = IslandGuardianPhase.Awake;
        public double NextCareCheckAtUtc { get; private set; }
        public double SleepEndsAtUtc { get; private set; }

        public bool IsAwake => Phase == IslandGuardianPhase.Awake;
        public bool IsSleeping => Phase == IslandGuardianPhase.Sleeping;

        public event Action<IslandGuardianStateMachine, IslandGuardianPhase> PhaseChanged;

        public IslandGuardianStateMachine(IslandGuardianConfig config, string assignedIslandId, double nowUtcSeconds)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            AssignedIslandId = assignedIslandId ?? string.Empty;
            Phase = IslandGuardianPhase.Awake;
            NextCareCheckAtUtc = nowUtcSeconds + Math.Max(1.0, Config.CareIntervalSeconds);
            SleepEndsAtUtc = 0.0;
        }

        public void AssignIsland(string islandId, double nowUtcSeconds)
        {
            AssignedIslandId = islandId ?? string.Empty;
            if (IsAwake && NextCareCheckAtUtc <= nowUtcSeconds)
                NextCareCheckAtUtc = nowUtcSeconds + Math.Max(1.0, Config.CareIntervalSeconds);
        }

        public double GetRemainingSleepSeconds(double nowUtcSeconds)
        {
            return IsSleeping ? Math.Max(0.0, SleepEndsAtUtc - nowUtcSeconds) : 0.0;
        }

        public double GetSecondsUntilNextCareCheck(double nowUtcSeconds)
        {
            return IsAwake ? Math.Max(0.0, NextCareCheckAtUtc - nowUtcSeconds) : GetRemainingSleepSeconds(nowUtcSeconds);
        }

        /// <summary>
        /// Advances timers (handles both realtime ticks and offline catch-up).
        /// Returns true if an automatic island care sweep was triggered.
        /// </summary>
        public bool Advance(double nowUtcSeconds, Func<bool> hasIslandNeed, Action performIslandCare)
        {
            if (IsSleeping)
            {
                if (nowUtcSeconds >= SleepEndsAtUtc)
                {
                    SetPhase(IslandGuardianPhase.Awake);
                    NextCareCheckAtUtc = nowUtcSeconds + Math.Max(1.0, Config.CareIntervalSeconds);
                }
                else
                {
                    return false;
                }
            }

            if (IsAwake && nowUtcSeconds >= NextCareCheckAtUtc)
            {
                bool needsCare = hasIslandNeed != null && hasIslandNeed();
                if (needsCare)
                {
                    performIslandCare?.Invoke();
                    EnterSleep(nowUtcSeconds);
                    return true;
                }

                // Island is peaceful & all creatures are full: stay Awake patrolling and schedule next 1h check.
                NextCareCheckAtUtc = nowUtcSeconds + Math.Max(1.0, Config.CareIntervalSeconds);
            }

            return false;
        }

        /// <summary>
        /// Intercepts 1 visitor sabotage disaster card while Awake, then immediately enters 3h Sleep.
        /// </summary>
        public bool TryBlockVisitorSabotage(double nowUtcSeconds)
        {
            if (IsSleeping && nowUtcSeconds >= SleepEndsAtUtc)
            {
                SetPhase(IslandGuardianPhase.Awake);
                NextCareCheckAtUtc = nowUtcSeconds + Math.Max(1.0, Config.CareIntervalSeconds);
            }

            if (!IsAwake || !Config.CanBlockVisitorSabotage)
                return false;

            EnterSleep(nowUtcSeconds);
            return true;
        }

        public void EnterSleep(double nowUtcSeconds)
        {
            SleepEndsAtUtc = nowUtcSeconds + Math.Max(1.0, Config.SleepDurationSeconds);
            NextCareCheckAtUtc = SleepEndsAtUtc + Math.Max(1.0, Config.CareIntervalSeconds);
            SetPhase(IslandGuardianPhase.Sleeping);
        }

        public void ForceWake(double nowUtcSeconds)
        {
            SleepEndsAtUtc = 0.0;
            NextCareCheckAtUtc = nowUtcSeconds + Math.Max(1.0, Config.CareIntervalSeconds);
            SetPhase(IslandGuardianPhase.Awake);
        }

        public IslandGuardianSnapshot CaptureSnapshot()
        {
            return new IslandGuardianSnapshot
            {
                Version = 1,
                GuardianId = Config.GuardianId,
                AssignedIslandId = AssignedIslandId,
                Phase = Phase,
                NextCareCheckAtUtc = NextCareCheckAtUtc,
                SleepEndsAtUtc = SleepEndsAtUtc
            };
        }

        public void RestoreSnapshot(IslandGuardianSnapshot snapshot, double nowUtcSeconds)
        {
            if (snapshot == null) return;
            AssignedIslandId = snapshot.AssignedIslandId ?? AssignedIslandId;
            Phase = snapshot.Phase;
            NextCareCheckAtUtc = snapshot.NextCareCheckAtUtc > 0 ? snapshot.NextCareCheckAtUtc : nowUtcSeconds + Config.CareIntervalSeconds;
            SleepEndsAtUtc = snapshot.SleepEndsAtUtc;
            if (IsSleeping && nowUtcSeconds >= SleepEndsAtUtc)
            {
                Phase = IslandGuardianPhase.Awake;
                NextCareCheckAtUtc = nowUtcSeconds + Config.CareIntervalSeconds;
            }
        }

        private void SetPhase(IslandGuardianPhase next)
        {
            if (Phase == next) return;
            Phase = next;
            PhaseChanged?.Invoke(this, next);
        }
    }
}
