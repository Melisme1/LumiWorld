using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LumiWorld.Acs.TimeSystem
{
    [DefaultExecutionOrder(-990), DisallowMultipleComponent]
    public sealed class GlobalDayNightRuntime : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private double dayDurationSeconds = DayNightCycleService.DefaultDurationSeconds;
        [SerializeField, Min(0.01f)] private double nightDurationSeconds = DayNightCycleService.DefaultDurationSeconds;
        [SerializeField, Min(0.01f)] private float transitionDurationSeconds = 1.6f;

        private static GlobalDayNightRuntime instance;
        private GameTimeRuntime time;
        private DayNightCycleService cycle;
        private double blendStart;
        private float blendFrom;
        private bool settingsChanged;

        public static GlobalDayNightRuntime Instance
        {
            get
            {
                if (instance == null && Application.isPlaying)
                {
                    instance = FindAnyObjectByType<GlobalDayNightRuntime>();
                    if (instance == null && GameTimeRuntime.Instance != null)
                        instance = GameTimeRuntime.Instance.gameObject.AddComponent<GlobalDayNightRuntime>();
                }
                return instance;
            }
        }

        public DayNightPhase CurrentPhase => cycle.State.phase;
        public bool IsNight => CurrentPhase == DayNightPhase.Night;
        public double PhaseDurationSeconds => cycle.PhaseDurationSeconds;
        public double RemainingSeconds => cycle.State.remainingSeconds;
        public float PhaseProgress01 => (float)(1d - RemainingSeconds / PhaseDurationSeconds);
        internal double GameSeconds => cycle.LastGameSeconds;
        public float NightBlend { get; private set; }
        public bool IsPaused => time.IsPaused;
        public bool IsVisit => WorldLaunch.IsVisit || SceneManager.GetActiveScene().name == VisitSession.VisitScene;
        public event Action<DayNightPhase, DayNightPhase, bool> PhaseChanged;
        public event Action<float> NightBlendChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap() => _ = Instance;

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(this); return; }
            instance = this;
            time = GameTimeRuntime.Instance;
            if (gameObject != time.gameObject && transform.parent == null) DontDestroyOnLoad(gameObject);
            Configure();
            time.PauseChanging += OnPauseChanging;
            time.PauseChanged += OnPauseChanged;
        }

        private void OnValidate() => settingsChanged = true;

        private void Configure()
        {
            settingsChanged = false;
            var snapshot = cycle?.Capture() ?? default;
            if (cycle != null) cycle.PhaseChanged -= OnPhaseChanged;
            cycle = new DayNightCycleService(time.Clock, dayDurationSeconds, nightDurationSeconds);
            cycle.Restore(snapshot);
            cycle.PhaseChanged += OnPhaseChanged;
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            if (time != null)
            {
                time.PauseChanging -= OnPauseChanging;
                time.PauseChanged -= OnPauseChanged;
            }
            cycle.PhaseChanged -= OnPhaseChanged;
            instance = null;
        }

        private void Update()
        {
            if (IsPaused) return;
            if (settingsChanged) Configure();
            Settle();
        }

        private void OnPauseChanging(bool paused) { if (paused) Settle(); }
        // Include the last active fraction between PauseChanging and GameClock.SetPaused.
        private void OnPauseChanged(bool paused) { if (paused) Settle(); }

        private void Settle()
        {
            cycle.Tick();
            float t = (float)((cycle.LastGameSeconds - blendStart) / transitionDurationSeconds);
            SetBlend(Mathf.SmoothStep(blendFrom, IsNight ? 1f : 0f, t));
        }

        private void OnPhaseChanged(DayNightPhase previous, DayNightPhase current, bool manual)
        {
            blendFrom = NightBlend;
            blendStart = cycle.LastGameSeconds;
            PhaseChanged?.Invoke(previous, current, manual);
        }

        private void SetBlend(float value)
        {
            if (NightBlend == value) return;
            NightBlend = value;
            NightBlendChanged?.Invoke(value);
        }

        public DayNightCycleSnapshot Capture() => cycle.Capture();

        public void Restore(DayNightCycleSnapshot snapshot)
        {
            cycle.Restore(snapshot);
            blendStart = cycle.LastGameSeconds;
            blendFrom = IsNight ? 1f : 0f;
            SetBlend(blendFrom);
        }

        private bool CanChange(out string reason)
        {
            if (IsVisit) { reason = "Day/night is read-only when visiting another world."; return false; }
            if (IsPaused) { reason = "Resume gameplay before changing day/night."; return false; }
            reason = string.Empty;
            return true;
        }

        public bool TryManualFlip(out string blockReason)
        {
            if (!CanChange(out blockReason)) return false;
            cycle.ForceFlip();
            return true;
        }

        internal bool TryDebugAdvance(double seconds, out string blockReason)
        {
            if (!CanChange(out blockReason)) return false;
            cycle.AdvanceBySeconds(seconds);
            return true;
        }

        internal bool TryResetDay(out string blockReason)
        {
            if (!CanChange(out blockReason)) return false;
            cycle.ForceFlip(DayNightPhase.Day);
            return true;
        }
    }
}
