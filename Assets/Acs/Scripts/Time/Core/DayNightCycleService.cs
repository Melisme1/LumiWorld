using System;

namespace LumiWorld.Acs.TimeSystem
{
    public enum DayNightPhase { Day = 0, Night = 1 }

    [Serializable]
    public struct DayNightCycleSnapshot
    {
        public DayNightPhase phase;
        public double remainingSeconds;
    }

    // Main-thread cycle. A snapshot is a position in the cycle, never a wall-clock deadline.
    public sealed class DayNightCycleService
    {
        public const double DefaultDurationSeconds = 210d;
        private readonly GameClock clock;
        private readonly double daySeconds, nightSeconds;
        internal double LastGameSeconds { get; private set; }
        internal DayNightCycleSnapshot State => state;
        private DayNightCycleSnapshot state;

        public event Action<DayNightPhase, DayNightPhase, bool> PhaseChanged;
        public double PhaseDurationSeconds => state.phase == DayNightPhase.Night ? nightSeconds : daySeconds;

        public DayNightCycleService(GameClock clock, double dayDurationSeconds = DefaultDurationSeconds,
            double nightDurationSeconds = DefaultDurationSeconds)
        {
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
            daySeconds = TimeNumbers.Positive(dayDurationSeconds, nameof(dayDurationSeconds));
            nightSeconds = TimeNumbers.Positive(nightDurationSeconds, nameof(nightDurationSeconds));
            Restore(default);
        }

        public DayNightCycleSnapshot Read() { Tick(); return state; }
        public DayNightCycleSnapshot Capture() => Read();

        public void Tick()
        {
            double now = clock.Read().GameSeconds;
            double elapsed = now - LastGameSeconds;
            LastGameSeconds = now;
            Advance(elapsed);
        }

        public void AdvanceBySeconds(double seconds)
        {
            TimeNumbers.NonNegative(seconds, nameof(seconds));
            Tick();
            if (!clock.IsPaused) Advance(seconds);
        }

        public void ForceFlip(DayNightPhase? target = null)
        {
            if (target.HasValue && !Valid(target.Value)) throw new ArgumentOutOfRangeException(nameof(target));
            Tick();
            if (!clock.IsPaused) Enter(target ?? Opposite(), true);
        }

        // Restoring does not generate a flip or replay missed phase events.
        public void Restore(DayNightCycleSnapshot snapshot)
        {
            LastGameSeconds = clock.Read().GameSeconds;
            state.phase = Valid(snapshot.phase) ? snapshot.phase : DayNightPhase.Day;
            double left = snapshot.remainingSeconds;
            state.remainingSeconds = Valid(snapshot.phase) && left > 0 && left <= PhaseDurationSeconds
                ? left : PhaseDurationSeconds;
        }

        private static bool Valid(DayNightPhase phase) => phase == DayNightPhase.Day || phase == DayNightPhase.Night;
        private DayNightPhase Opposite() => state.phase == DayNightPhase.Day ? DayNightPhase.Night : DayNightPhase.Day;

        private void Advance(double seconds)
        {
            // Bound catch-up after an extreme gap or a very large debug jump.
            double period = daySeconds + nightSeconds;
            if (seconds > 256 * period) seconds %= period;
            while (seconds >= state.remainingSeconds)
            {
                seconds -= state.remainingSeconds;
                Enter(Opposite(), false);
            }
            state.remainingSeconds -= seconds;
        }

        private void Enter(DayNightPhase phase, bool manual)
        {
            var previous = state.phase;
            state.phase = phase;
            state.remainingSeconds = PhaseDurationSeconds;
            if (previous != phase) PhaseChanged?.Invoke(previous, phase, manual);
        }
    }
}
