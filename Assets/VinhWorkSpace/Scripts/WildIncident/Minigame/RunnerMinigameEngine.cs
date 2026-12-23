using System;
using System.Collections.Generic;

public enum RunnerEnvironmentMode
{
    Ground = 0, // Trên cạn: chạy nhảy vượt chướng ngại vật (Google Dino)
    Sky = 1     // Trên trời: Jetpack Joyride — chạy trên sàn mây & giữ để bay jetpack né tia sét + tên lửa cảnh báo
}

public enum RunnerObstacleKind
{
    Rock = 0,
    ThornBush = 1,
    FallenLog = 2,
    StormCloud = 3,
    HighBranch = 4,
    ZapperBeam = 5,     // Thanh tia sét năng lượng (ngang, dọc, chéo, xoay, dao động) — X,Y là TÂM thanh
    SkyMissile = 6,     // Chim ưng gió lao nhanh theo luồng khí sau cảnh báo (!)
    TallSpire = 7,      // Cột đá rêu pha lê cao — buộc nhảy cao dứt khoát
    RollingBoulder = 8, // Đá cuội lăn nhanh về phía người chơi
    HoppingShroom = 9,  // Nấm nảy nhịp nhàng trên mặt đất
    SkySwooper = 10,    // Chim rừng bay ngang tầm thấp (nhảy qua) hoặc tầm cao (chui dưới)
    WindVortex = 11     // Lốc lá gió xoáy tròn giữa không trung (X,Y là TÂM vòng xoáy)
}

public enum RunnerObstacleMotion
{
    None = 0,
    OscillateY = 1, // Dao động hình sin theo phương dọc (Zapper bay lên xuống / Swooper lượn)
    BounceY = 2,    // Nảy nhịp nhàng trên mặt đất (HoppingShroom)
    SpinZ = 3,      // Xoay tròn quanh tâm (Spinning Zapper)
    RollLeft = 4    // Lăn tròn về bên trái (RollingBoulder)
}

public class RunnerObstacleState
{
    public int Id;
    public RunnerObstacleKind Kind;
    public RunnerObstacleMotion Motion;
    public float X;
    public float Y;
    public float BaseY;
    public float Width;
    public float Height;
    public float AngleDeg;
    public float AngularSpeedDeg;
    public float OscillateAmp;
    public float OscillateSpeed;
    public float OscillatePhase;
    public float SpeedOverride;
    public float Age;
    public bool Passed;

    public bool UsesCenterPivot => Kind == RunnerObstacleKind.ZapperBeam || Kind == RunnerObstacleKind.WindVortex;
}

public class RunnerMissileWarningState
{
    public int Id;
    public float Y;
    public float Elapsed;
    public float TrackDuration;
    public float LockDuration;
    public float SpeedMultiplier = 1f;
    public bool WasLockedNotified;

    public bool IsLocked => Elapsed >= TrackDuration;
    public float TotalDuration => TrackDuration + LockDuration;
    public float Progress => TotalDuration > 0f ? Math.Min(1f, Elapsed / TotalDuration) : 1f;
}

/// <summary>
/// Lõi tính toán thuần C# cho Minigame Chạy / Jetpack Vượt Chướng Ngại Vật (ObstacleRunner):
/// - Ground Mode: Chạy nhảy kiểu khủng long với hệ thống chướng ngại vật đa dạng
///   (đá rêu, cột pha lê, bụi gai, khúc gỗ, đá lăn nhanh, nấm nảy, chim sà tầm thấp/cao, mây sét, cành cây).
/// - Sky Mode: Kiểu Jetpack Joyride tốc độ cao & thử thách hơn — tia sét đôi tạo khe hẹp,
///   tia sét dao động, tia sét xoay tròn, dải sóng zig-zag và loạt tên lửa khóa mục tiêu.
/// </summary>
public class RunnerMinigameEngine
{
    // Kích thước không gian logic (đơn vị px trên viewport UI)
    public const float TrackWidth = 960f;
    public const float TrackHeight = 290f;
    public const float PlayerX = 114f;
    public const float PlayerSize = 68f;

    // Vật lý Trên Cạn (Ground) — nhảy dứt khoát, hỗ trợ fast-fall khi giữ phím xuống
    private const float GroundJumpVelocity = 745f;
    private const float GroundGravity = -2650f;
    private const float GroundFastFallMultiplier = 2.15f;
    private const float GroundBaseScrollSpeed = 515f;
    private const float GroundMaxSpeedBonus = 1.78f;

    // Vật lý Jetpack (Sky) — phản hồi bén, cơ động cao để né các mẫu tia sét & tên lửa khó hơn
    private const float JetpackThrustAccel = 1880f;
    private const float JetpackGravity = -1400f;
    private const float JetpackMaxUpVelocity = 415f;
    private const float JetpackMaxDownVelocity = -415f;
    private const float SkyBaseScrollSpeed = 415f;
    private const float SkyMaxSpeedBonus = 1.05f;

    private readonly Random random = new Random();
    private readonly List<RunnerObstacleState> obstacles = new List<RunnerObstacleState>();
    private readonly List<RunnerMissileWarningState> missileWarnings = new List<RunnerMissileWarningState>();

    public RunnerEnvironmentMode Mode { get; private set; } = RunnerEnvironmentMode.Ground;
    public AnimalDifficulty TargetRank { get; private set; } = AnimalDifficulty.Easy;
    public float Duration { get; private set; } = 24f;
    public float Elapsed { get; private set; } = 0f;
    public float Progress => Duration > 0f ? Math.Min(1f, Math.Max(0f, Elapsed / Duration)) : 1f;

    private float RankSpeedScale => TargetRank switch
    {
        AnimalDifficulty.Normal => 1.04f,
        AnimalDifficulty.Hard => 1.08f,
        AnimalDifficulty.Expert => 1.12f,
        AnimalDifficulty.Master => 1.16f,
        _ => 1.00f
    };

    public float SpeedMultiplier
    {
        get
        {
            float p = Progress;
            float curve = 0.72f * p + 0.28f * p * p;
            float maxBonus = Mode == RunnerEnvironmentMode.Sky ? SkyMaxSpeedBonus : GroundMaxSpeedBonus;
            return (1f + maxBonus * curve) * RankSpeedScale;
        }
    }

    public float CurrentScrollSpeed =>
        (Mode == RunnerEnvironmentMode.Sky ? SkyBaseScrollSpeed : GroundBaseScrollSpeed) * SpeedMultiplier;

    public int MaxLives { get; private set; } = 3;
    public int Lives { get; private set; } = 3;
    public float InvulnerableTimer { get; private set; } = 0f;
    public bool IsInvulnerable => InvulnerableTimer > 0f;
    public bool IsFinished { get; private set; } = false;

    public float PlayerY { get; private set; } = 0f;
    public float VelocityY { get; private set; } = 0f;
    public bool IsGrounded => PlayerY <= 0.01f;
    public bool IsHoldingThrust { get; private set; } = false;
    public bool IsFastFalling { get; private set; } = false;

    public int ObstaclesCleared { get; private set; } = 0;
    public IReadOnlyList<RunnerObstacleState> Obstacles => obstacles;
    public IReadOnlyList<RunnerMissileWarningState> MissileWarnings => missileWarnings;

    private int nextObstacleId = 1;
    private int nextWarningId = 1;
    private float distanceUntilNextSpawn = 260f;
    private float missileCooldownTimer = 2.6f;
    private float jumpBufferTimer = 0f;
    private bool lastGroundWasOverhead = false;
    private int lastGroundArchetype = -1;
    private int lastSkyBand = 1; // 0 = low, 1 = mid, 2 = high
    private int lastSkyPattern = -1;

    public event Action OnPlayerJumped;
    public event Action OnPlayerLanded;
    public event Action<RunnerObstacleState> OnObstacleSpawned;
    public event Action<int> OnObstacleDespawned;
    public event Action<RunnerMissileWarningState> OnMissileWarningSpawned;
    public event Action<RunnerMissileWarningState> OnMissileWarningLocked;
    public event Action<int> OnMissileWarningRemoved;
    public event Action<int> OnLivesChanged;
    public event Action<float, float> OnProgressChanged; // (progress 0..1, speedMult)
    public event Action<bool, string> OnSessionFinished;

    public void Initialize(RunnerEnvironmentMode mode, float duration = 24f, int maxLives = 3, AnimalDifficulty rank = AnimalDifficulty.Easy)
    {
        Mode = mode;
        TargetRank = rank;
        Duration = duration > 1f ? duration : 24f;
        MaxLives = maxLives > 0 ? maxLives : 3;
        Lives = MaxLives;
        Elapsed = 0f;
        InvulnerableTimer = 0f;
        IsFinished = false;
        ObstaclesCleared = 0;
        obstacles.Clear();
        missileWarnings.Clear();
        nextObstacleId = 1;
        nextWarningId = 1;

        // Cả 2 chế độ đều bắt đầu trên mặt sàn (cỏ hoặc tầng mây Jetpack)
        PlayerY = 0f;
        VelocityY = 0f;

        IsHoldingThrust = false;
        IsFastFalling = false;
        jumpBufferTimer = 0f;
        lastGroundWasOverhead = false;
        lastGroundArchetype = -1;
        lastSkyBand = 1;
        lastSkyPattern = -1;
        distanceUntilNextSpawn = Mode == RunnerEnvironmentMode.Sky ? 230f : 270f;
        missileCooldownTimer = 2.4f;

        OnLivesChanged?.Invoke(Lives);
        OnProgressChanged?.Invoke(0f, SpeedMultiplier);
    }

    public void SetThrust(bool holding)
    {
        if (IsFinished) return;
        bool wasHolding = IsHoldingThrust;
        IsHoldingThrust = holding;

        if (holding && !wasHolding)
        {
            if (Mode == RunnerEnvironmentMode.Ground)
            {
                jumpBufferTimer = 0.15f;
                TryJump();
            }
            else
            {
                // Cảm giác Jetpack Joyride nhạy bén: hãm đà rơi tức thì và đẩy lên mượt
                if (VelocityY < 0f) VelocityY *= 0.35f;
                if (VelocityY < 95f) VelocityY = Math.Max(VelocityY + 135f, 95f);
                OnPlayerJumped?.Invoke();
            }
        }
    }

    public void SetFastFall(bool fastFall)
    {
        if (IsFinished) return;
        IsFastFalling = fastFall && Mode == RunnerEnvironmentMode.Ground && !IsGrounded;
    }

    public void TryJump()
    {
        if (IsFinished) return;

        if (Mode == RunnerEnvironmentMode.Ground)
        {
            if (IsGrounded)
            {
                VelocityY = GroundJumpVelocity;
                IsFastFalling = false;
                OnPlayerJumped?.Invoke();
            }
        }
        else
        {
            VelocityY = Math.Min(JetpackMaxUpVelocity, Math.Max(VelocityY + 200f, 220f));
            OnPlayerJumped?.Invoke();
        }
    }

    public void Tick(float deltaTime)
    {
        if (IsFinished || deltaTime <= 0f) return;

        float dt = Math.Min(deltaTime, 0.05f);

        Elapsed += dt;
        if (InvulnerableTimer > 0f)
        {
            InvulnerableTimer = Math.Max(0f, InvulnerableTimer - dt);
        }
        if (jumpBufferTimer > 0f)
        {
            jumpBufferTimer = Math.Max(0f, jumpBufferTimer - dt);
        }

        UpdatePlayerPhysics(dt);
        UpdateObstacles(dt);
        if (Mode == RunnerEnvironmentMode.Sky)
        {
            UpdateMissileWarnings(dt);
        }

        OnProgressChanged?.Invoke(Progress, SpeedMultiplier);

        if (Elapsed >= Duration)
        {
            Finish(true, "Victory! You kept pace and tamed the wild creature!");
        }
    }

    private void UpdatePlayerPhysics(float dt)
    {
        bool wasAirborne = PlayerY > 0.01f;
        float maxY = TrackHeight - PlayerSize;

        if (Mode == RunnerEnvironmentMode.Ground)
        {
            float grav = IsFastFalling ? GroundGravity * GroundFastFallMultiplier : GroundGravity;
            VelocityY += grav * dt;
            PlayerY += VelocityY * dt;

            if (PlayerY <= 0f)
            {
                PlayerY = 0f;
                VelocityY = 0f;
                IsFastFalling = false;
                if (wasAirborne)
                {
                    OnPlayerLanded?.Invoke();
                    if (jumpBufferTimer > 0f)
                    {
                        jumpBufferTimer = 0f;
                        TryJump();
                    }
                }
            }
            else if (PlayerY > maxY)
            {
                PlayerY = maxY;
                if (VelocityY > 0f) VelocityY = 0f;
            }
        }
        else
        {
            // Jetpack physics: giữ thrust để bay lên nhanh, thả để rơi xuống chạy trên sàn mây
            float accel = IsHoldingThrust ? JetpackThrustAccel : JetpackGravity;
            VelocityY += accel * dt;
            if (VelocityY > JetpackMaxUpVelocity) VelocityY = JetpackMaxUpVelocity;
            if (VelocityY < JetpackMaxDownVelocity) VelocityY = JetpackMaxDownVelocity;

            PlayerY += VelocityY * dt;

            if (PlayerY <= 0f)
            {
                PlayerY = 0f;
                if (VelocityY < 0f) VelocityY = 0f;
                if (wasAirborne)
                {
                    OnPlayerLanded?.Invoke();
                }
            }
            else if (PlayerY > maxY)
            {
                PlayerY = maxY;
                if (VelocityY > 0f) VelocityY = 0f;
            }
        }
    }

    private void UpdateObstacles(float dt)
    {
        float baseMoveDist = CurrentScrollSpeed * dt;

        // 1. Di chuyển chướng ngại vật, cập nhật chuyển động động & kiểm tra va chạm
        for (int i = obstacles.Count - 1; i >= 0; i--)
        {
            RunnerObstacleState obs = obstacles[i];
            obs.Age += dt;

            float step = obs.SpeedOverride > 0f ? obs.SpeedOverride * dt : baseMoveDist;
            obs.X -= step;

            UpdateObstacleMotion(obs, dt);

            float rightEdge = obs.UsesCenterPivot ? obs.X + obs.Width * 0.5f : obs.X + obs.Width;
            if (!obs.Passed && rightEdge < PlayerX)
            {
                obs.Passed = true;
                ObstaclesCleared++;
            }

            if (!IsInvulnerable && CheckCollision(obs))
            {
                Lives = Math.Max(0, Lives - 1);
                InvulnerableTimer = Mode == RunnerEnvironmentMode.Sky ? 0.72f : 0.78f;
                OnLivesChanged?.Invoke(Lives);

                if (Lives <= 0)
                {
                    Finish(false, "Too many hits! The wild creature escaped!");
                    return;
                }
            }

            if (rightEdge < -100f)
            {
                int id = obs.Id;
                obstacles.RemoveAt(i);
                OnObstacleDespawned?.Invoke(id);
            }
        }

        // 2. Sinh chướng ngại vật mới
        distanceUntilNextSpawn -= baseMoveDist;
        float stopBuffer = Mode == RunnerEnvironmentMode.Sky ? 1.25f : 0.95f;
        if (distanceUntilNextSpawn <= 0f && Elapsed < Duration - stopBuffer)
        {
            float extraOffset = SpawnObstacle();
            float p = Progress;
            if (Mode == RunnerEnvironmentMode.Ground)
            {
                float jumpAirTime = (2f * GroundJumpVelocity) / (-GroundGravity); // ~0.562s
                bool comboDouble = !lastGroundWasOverhead && p >= 0.20f && random.NextDouble() < (0.28f + 0.18f * p);
                float reactionSlack = comboDouble
                    ? (0.11f + (0.04f - 0.11f) * p)
                    : (0.22f + (0.06f - 0.22f) * p);
                float minGap = CurrentScrollSpeed * (jumpAirTime + reactionSlack);
                float gapSpread = comboDouble ? 36f : (105f + (36f - 105f) * p);
                distanceUntilNextSpawn = extraOffset + minGap + (float)random.NextDouble() * gapSpread;
            }
            else
            {
                // Sky Mode pacing: dồn dập & thử thách hơn rõ rệt (1.02s ở đầu -> 0.56s ở cuối)
                float airGapSec = 1.02f + (0.56f - 1.02f) * p;
                float minGap = CurrentScrollSpeed * airGapSec;
                float gapSpread = 78f + (28f - 78f) * p;
                distanceUntilNextSpawn = extraOffset + minGap + (float)random.NextDouble() * gapSpread;
            }
        }
    }

    private static void UpdateObstacleMotion(RunnerObstacleState obs, float dt)
    {
        switch (obs.Motion)
        {
            case RunnerObstacleMotion.OscillateY:
                obs.Y = obs.BaseY + (float)Math.Sin(obs.Age * obs.OscillateSpeed + obs.OscillatePhase) * obs.OscillateAmp;
                break;

            case RunnerObstacleMotion.BounceY:
                obs.Y = obs.BaseY + Math.Abs((float)Math.Sin(obs.Age * obs.OscillateSpeed + obs.OscillatePhase)) * obs.OscillateAmp;
                break;

            case RunnerObstacleMotion.SpinZ:
            case RunnerObstacleMotion.RollLeft:
                obs.AngleDeg = (obs.AngleDeg + obs.AngularSpeedDeg * dt) % 360f;
                break;
        }
    }

    private void UpdateMissileWarnings(float dt)
    {
        float p = Progress;

        // Cập nhật các cảnh báo đang theo dõi / khóa mục tiêu
        for (int i = missileWarnings.Count - 1; i >= 0; i--)
        {
            RunnerMissileWarningState w = missileWarnings[i];
            w.Elapsed += dt;

            if (!w.IsLocked)
            {
                // Bám theo độ cao thú bay nhạy hơn để buộc người chơi đổi quỹ đạo thật sự
                float targetY = Math.Max(30f, Math.Min(TrackHeight - 30f, PlayerY + PlayerSize * 0.5f));
                float followRate = Math.Min(1f, dt * 8.8f);
                w.Y += (targetY - w.Y) * followRate;
            }
            else if (!w.WasLockedNotified)
            {
                w.WasLockedNotified = true;
                OnMissileWarningLocked?.Invoke(w);
            }

            if (w.Elapsed >= w.TotalDuration)
            {
                int wId = w.Id;
                float launchY = w.Y;
                float speedMult = w.SpeedMultiplier;
                missileWarnings.RemoveAt(i);
                OnMissileWarningRemoved?.Invoke(wId);

                RunnerObstacleState missile = new RunnerObstacleState
                {
                    Id = nextObstacleId++,
                    Kind = RunnerObstacleKind.SkyMissile,
                    Motion = RunnerObstacleMotion.None,
                    X = TrackWidth + 24f,
                    Y = launchY - 20f,
                    BaseY = launchY - 20f,
                    Width = 78f,
                    Height = 40f,
                    AngleDeg = 0f,
                    SpeedOverride = (760f + 240f * p) * speedMult * RankSpeedScale
                };
                obstacles.Add(missile);
                OnObstacleSpawned?.Invoke(missile);
            }
        }

        // Bắt đầu sinh tên lửa cảnh báo sớm (từ 10% tiến trình), giữa/cuối có thể bắn loạt 2 quả lệch nhịp
        if (p < 0.10f || Elapsed >= Duration - 1.8f || missileWarnings.Count > 0) return;

        missileCooldownTimer -= dt;
        if (missileCooldownTimer <= 0f)
        {
            float baseY = Math.Max(34f, Math.Min(TrackHeight - 34f, PlayerY + PlayerSize * 0.5f));
            bool doubleSalvo = p >= 0.42f && random.NextDouble() < (0.35f + 0.30f * p);

            var primary = new RunnerMissileWarningState
            {
                Id = nextWarningId++,
                Y = baseY,
                Elapsed = 0f,
                TrackDuration = 0.50f,
                LockDuration = 0.36f,
                SpeedMultiplier = 1f,
                WasLockedNotified = false
            };
            missileWarnings.Add(primary);
            OnMissileWarningSpawned?.Invoke(primary);

            if (doubleSalvo)
            {
                // Tên lửa thứ 2 khóa lệch độ cao ~92px và ra trễ hơn một nhịp ngắn (0.28s) để né 1-2 nhịp rõ ràng
                float offsetDir = baseY > TrackHeight * 0.5f ? -1f : 1f;
                float secondY = Math.Max(32f, Math.Min(TrackHeight - 32f, baseY + offsetDir * 92f));
                var secondary = new RunnerMissileWarningState
                {
                    Id = nextWarningId++,
                    Y = secondY,
                    Elapsed = 0f,
                    TrackDuration = 0.72f,
                    LockDuration = 0.38f,
                    SpeedMultiplier = 1.06f,
                    WasLockedNotified = false
                };
                missileWarnings.Add(secondary);
                OnMissileWarningSpawned?.Invoke(secondary);
            }

            // Khoảng chờ giữa các đợt tên lửa ngắn hơn rõ rệt: 2.85s -> 1.55s
            missileCooldownTimer = 2.85f + (1.55f - 2.85f) * p + (float)random.NextDouble() * 0.45f;
        }
    }

    private float SpawnObstacle()
    {
        float p = Progress;

        if (Mode == RunnerEnvironmentMode.Ground)
        {
            return SpawnGroundPattern(p);
        }
        return SpawnJetpackPattern(p);
    }

    private float SpawnGroundPattern(float p)
    {
        // Chọn dạng chướng ngại vật đa dạng mà vẫn giữ trọn lối chơi nhảy Google Dino:
        // 0: Rock, 1: TallSpire, 2: ThornBush (đơn/kép), 3: FallenLog,
        // 4: RollingBoulder (lăn nhanh), 5: HoppingShroom (nấm nảy),
        // 6: SkySwooper Low (chim bay thấp - nhảy qua), 7: Overhead (Cloud / HighBranch / HighSwooper - chạy dưới)
        bool canOverhead = !lastGroundWasOverhead && p >= 0.16f;

        // Thỉnh thoảng tạo combo "Chạy dưới -> Nhảy" ở giữa/cuối để chống spam nhảy mù
        if (canOverhead && p >= 0.30f && random.NextDouble() < 0.24)
        {
            SpawnOverheadObstacle(p);
            lastGroundWasOverhead = true;
            lastGroundArchetype = 7;

            // Đặt thêm 1 chướng ngại mặt đất đủ xa để người chơi vừa chui qua là nhảy
            float followGap = Math.Max(340f, CurrentScrollSpeed * 0.62f);
            SpawnSingleGroundHazard(TrackWidth + 30f + followGap, p, allowFast: false);
            lastGroundWasOverhead = false;
            return followGap;
        }

        if (canOverhead && random.NextDouble() < (0.24f + 0.08f * p))
        {
            SpawnOverheadObstacle(p);
            lastGroundWasOverhead = true;
            lastGroundArchetype = 7;
            return 0f;
        }

        lastGroundWasOverhead = false;
        return SpawnSingleGroundHazard(TrackWidth + 30f, p, allowFast: p >= 0.14f);
    }

    private void SpawnOverheadObstacle(float p)
    {
        int roll = random.Next(0, 3);
        RunnerObstacleState obs = new RunnerObstacleState
        {
            Id = nextObstacleId++,
            X = TrackWidth + 30f
        };

        if (roll == 0)
        {
            obs.Kind = RunnerObstacleKind.StormCloud;
            obs.Motion = RunnerObstacleMotion.OscillateY;
            obs.Width = 92f;
            obs.Height = 64f;
            obs.BaseY = 82f;
            obs.Y = 82f;
            obs.OscillateAmp = 4f;
            obs.OscillateSpeed = 3.2f;
        }
        else if (roll == 1)
        {
            obs.Kind = RunnerObstacleKind.HighBranch;
            obs.Motion = RunnerObstacleMotion.None;
            obs.Width = 88f;
            obs.Height = 76f;
            obs.BaseY = 84f;
            obs.Y = 84f;
        }
        else
        {
            // Chim / ong gió bay tầm cao (chui dưới an toàn, nhảy lên sẽ trúng!)
            obs.Kind = RunnerObstacleKind.SkySwooper;
            obs.Motion = RunnerObstacleMotion.OscillateY;
            obs.Width = 78f;
            obs.Height = 46f;
            obs.BaseY = 92f;
            obs.Y = 92f;
            obs.OscillateAmp = 5f;
            obs.OscillateSpeed = 6.5f;
            obs.SpeedOverride = CurrentScrollSpeed * 1.12f;
            obs.X += 70f;
        }

        obstacles.Add(obs);
        OnObstacleSpawned?.Invoke(obs);
    }

    private float SpawnSingleGroundHazard(float startX, float p, bool allowFast)
    {
        // Tránh lặp 2 lần liên tiếp cùng một kiểu để cảm giác đa dạng rõ rệt
        int archetype;
        int attempts = 0;
        do
        {
            double r = random.NextDouble();
            if (allowFast && r < 0.16) archetype = 4;            // RollingBoulder
            else if (p >= 0.12f && r < 0.32) archetype = 5;      // HoppingShroom
            else if (p >= 0.18f && r < 0.47) archetype = 6;      // SkySwooper Low
            else if (p >= 0.10f && r < 0.61) archetype = 1;      // TallSpire
            else if (r < 0.75) archetype = 2;                    // ThornBush (single / double)
            else if (r < 0.88) archetype = 3;                    // FallenLog
            else archetype = 0;                                  // Rock
            attempts++;
        }
        while (archetype == lastGroundArchetype && attempts < 4);

        lastGroundArchetype = archetype;

        RunnerObstacleState obs = new RunnerObstacleState
        {
            Id = nextObstacleId++,
            X = startX
        };

        float extraSpawnSpacing = 0f;

        switch (archetype)
        {
            case 0: // Mossy Rock
                obs.Kind = RunnerObstacleKind.Rock;
                obs.Width = 62f;
                obs.Height = 70f;
                obs.Y = 0f;
                break;

            case 1: // Tall Crystal Spire (cao hơn, đòi hỏi nhảy sớm và trọn nhịp)
                obs.Kind = RunnerObstacleKind.TallSpire;
                obs.Width = 54f;
                obs.Height = 92f;
                obs.Y = 0f;
                break;

            case 2: // ThornBush (đơn hoặc cụm rộng)
                bool wide = p >= 0.18f && random.NextDouble() < (0.35f + 0.25f * p);
                obs.Kind = RunnerObstacleKind.ThornBush;
                obs.Width = wide ? 116f : 68f;
                obs.Height = wide ? 78f : 82f;
                obs.Y = 0f;
                break;

            case 3: // FallenLog
                obs.Kind = RunnerObstacleKind.FallenLog;
                obs.Width = 108f;
                obs.Height = 56f;
                obs.Y = 0f;
                break;

            case 4: // RollingBoulder (lăn nhanh hơn tốc độ nền)
                obs.Kind = RunnerObstacleKind.RollingBoulder;
                obs.Motion = RunnerObstacleMotion.RollLeft;
                obs.Width = 60f;
                obs.Height = 60f;
                obs.Y = 0f;
                obs.X += 105f;
                obs.SpeedOverride = CurrentScrollSpeed * 1.24f;
                obs.AngularSpeedDeg = 340f;
                extraSpawnSpacing = 65f;
                break;

            case 5: // HoppingShroom (nấm nảy nhịp nhàng)
                obs.Kind = RunnerObstacleKind.HoppingShroom;
                obs.Motion = RunnerObstacleMotion.BounceY;
                obs.Width = 56f;
                obs.Height = 58f;
                obs.BaseY = 0f;
                obs.Y = 0f;
                obs.OscillateAmp = 42f;
                obs.OscillateSpeed = 4.6f;
                obs.OscillatePhase = (float)(random.NextDouble() * Math.PI);
                break;

            case 6: // SkySwooper Low (bay sà tầm thấp — nhảy qua)
                obs.Kind = RunnerObstacleKind.SkySwooper;
                obs.Motion = RunnerObstacleMotion.OscillateY;
                obs.Width = 76f;
                obs.Height = 46f;
                obs.BaseY = 18f;
                obs.Y = 18f;
                obs.OscillateAmp = 6f;
                obs.OscillateSpeed = 7.0f;
                obs.X += 70f;
                obs.SpeedOverride = CurrentScrollSpeed * 1.14f;
                extraSpawnSpacing = 50f;
                break;
        }

        obs.BaseY = obs.Y;
        obstacles.Add(obs);
        OnObstacleSpawned?.Invoke(obs);
        return extraSpawnSpacing;
    }

    private float SpawnJetpackPattern(float p)
    {
        // Đổi tầng độ cao (0 = thấp, 1 = giữa, 2 = cao) để người chơi lượn tự nhiên qua bầu trời rừng cây
        int band = PickNextSkyBand();
        lastSkyBand = band;

        // 100% chướng ngại thiên nhiên trong Sky Mode (không có thanh laser hay cọc máy móc bay lơ lửng):
        // 0: CanopyGate (tán cây rủ từ trên + chóp đá rêu mọc từ dưới — chừa khe gió >= 122px)
        // 1: StormCloudBank (2-3 cụm mây dông sấm chớp lơ lửng so le các tầng)
        // 2: DriftingSwooper (chim rừng bay lượn sóng theo luồng khí)
        // 3: WindVortex (vòng xoáy lá & gió tự nhiên quay tròn trên không)
        // 4: CanopyOrSpire (cành lá rủ dài từ vòm trời hoặc chóp đá rêu / bụi gai vươn từ tán rừng dưới)
        // 5: MidSkyHazard (mây dông hoặc chim rừng chắn ngang đúng tầm cao hiện tại)
        int pattern = PickSkyPattern(p);
        lastSkyPattern = pattern;

        switch (pattern)
        {
            case 0: // CanopyGate: vòm cành lá rủ từ trên + chóp đá rêu vươn từ tán rừng dưới
            {
                float gapHeight = 134f - 14f * p; // 134px -> 120px
                float gapCenterY = band == 0 ? 78f : (band == 2 ? TrackHeight - 78f : TrackHeight * 0.5f);
                float gapBottom = gapCenterY - gapHeight * 0.5f;
                float gapTop = gapCenterY + gapHeight * 0.5f;
                float spawnX = TrackWidth + 80f;

                if (gapBottom >= 46f)
                {
                    obstacles.Add(new RunnerObstacleState
                    {
                        Id = nextObstacleId++,
                        Kind = random.Next(0, 2) == 0 ? RunnerObstacleKind.TallSpire : RunnerObstacleKind.ThornBush,
                        Motion = RunnerObstacleMotion.None,
                        X = spawnX,
                        Y = 0f,
                        BaseY = 0f,
                        Width = 66f,
                        Height = Math.Min(118f, gapBottom - 4f)
                    });
                    OnObstacleSpawned?.Invoke(obstacles[obstacles.Count - 1]);
                }

                float topSpan = TrackHeight - gapTop;
                if (topSpan >= 46f)
                {
                    float branchH = Math.Min(122f, topSpan - 4f);
                    obstacles.Add(new RunnerObstacleState
                    {
                        Id = nextObstacleId++,
                        Kind = RunnerObstacleKind.HighBranch,
                        Motion = RunnerObstacleMotion.None,
                        X = spawnX - 8f,
                        Y = TrackHeight - branchH,
                        BaseY = TrackHeight - branchH,
                        Width = 96f,
                        Height = branchH
                    });
                    OnObstacleSpawned?.Invoke(obstacles[obstacles.Count - 1]);
                }
                return 34f;
            }

            case 1: // StormCloudBank: 2-3 cụm mây dông sấm chớp lơ lửng so le độ cao
            {
                bool triple = p >= 0.48f && random.NextDouble() < 0.50;
                bool startLow = band == 0 || (band == 1 && random.Next(0, 2) == 0);
                float stepX = 248f - 28f * p;
                float x0 = TrackWidth + 90f;

                SpawnNatureSkyCloud(x0, startLow ? 34f : TrackHeight - 98f, 6f);
                SpawnNatureSkyCloud(x0 + stepX, startLow ? TrackHeight - 98f : 34f, 6f);

                if (triple)
                {
                    SpawnNatureSkyCloud(x0 + stepX * 2f, startLow ? 40f : TrackHeight - 96f, 7f);
                    lastSkyBand = startLow ? 0 : 2;
                    return stepX * 2f;
                }

                lastSkyBand = startLow ? 2 : 0;
                return stepX;
            }

            case 2: // DriftingSwooper: chim rừng lượn theo luồng gió lên xuống
            {
                float amp = 44f + 14f * p;
                var bird = new RunnerObstacleState
                {
                    Id = nextObstacleId++,
                    Kind = RunnerObstacleKind.SkySwooper,
                    Motion = RunnerObstacleMotion.OscillateY,
                    X = TrackWidth + 90f,
                    Y = TrackHeight * 0.5f - 25f,
                    BaseY = TrackHeight * 0.5f - 25f,
                    Width = 84f,
                    Height = 52f,
                    OscillateAmp = amp,
                    OscillateSpeed = 2.6f + 0.8f * p,
                    OscillatePhase = (float)(random.NextDouble() * Math.PI * 2.0),
                    SpeedOverride = CurrentScrollSpeed * (1.10f + 0.06f * p)
                };
                obstacles.Add(bird);
                OnObstacleSpawned?.Invoke(bird);
                return 25f;
            }

            case 3: // WindVortex: vòng xoáy gió & lá rừng xoay tròn tự nhiên
            {
                float size = 74f + 10f * p;
                float cy = band == 1
                    ? TrackHeight * 0.5f
                    : (band == 0 ? 78f : TrackHeight - 78f);
                float spinSpeed = (random.Next(0, 2) == 0 ? 1f : -1f) * (155f + 65f * p);
                var vortex = new RunnerObstacleState
                {
                    Id = nextObstacleId++,
                    Kind = RunnerObstacleKind.WindVortex,
                    Motion = RunnerObstacleMotion.SpinZ,
                    X = TrackWidth + 95f,
                    Y = cy,
                    BaseY = cy,
                    Width = size,
                    Height = size,
                    AngleDeg = (float)(random.NextDouble() * 360.0),
                    AngularSpeedDeg = spinSpeed
                };
                obstacles.Add(vortex);
                OnObstacleSpawned?.Invoke(vortex);
                return 32f;
            }

            case 4: // CanopyOrSpire: vòm cành rủ từ trên hoặc chóp đá rêu / bụi gai vươn từ dưới
            {
                bool hangTop = band == 2 || (band == 1 && random.Next(0, 2) == 0);
                float h = 104f + 22f * p;
                var obs = new RunnerObstacleState
                {
                    Id = nextObstacleId++,
                    Kind = hangTop
                        ? RunnerObstacleKind.HighBranch
                        : (random.Next(0, 2) == 0 ? RunnerObstacleKind.TallSpire : RunnerObstacleKind.ThornBush),
                    Motion = RunnerObstacleMotion.None,
                    X = TrackWidth + 85f,
                    Y = hangTop ? TrackHeight - h : 0f,
                    BaseY = hangTop ? TrackHeight - h : 0f,
                    Width = hangTop ? 98f : 72f,
                    Height = h
                };
                obstacles.Add(obs);
                OnObstacleSpawned?.Invoke(obs);
                return 16f;
            }

            default: // MidSkyHazard: mây dông hoặc chim rừng bay ở đúng tầng độ cao chọn
            {
                bool useCloud = random.NextDouble() < 0.55;
                if (useCloud)
                {
                    float y = band == 0 ? 28f : (band == 2 ? TrackHeight - 92f : TrackHeight * 0.5f - 32f);
                    SpawnNatureSkyCloud(TrackWidth + 90f, y, 5f);
                }
                else
                {
                    float y = band == 0 ? 32f : (band == 2 ? TrackHeight - 82f : TrackHeight * 0.5f - 25f);
                    var bird = new RunnerObstacleState
                    {
                        Id = nextObstacleId++,
                        Kind = RunnerObstacleKind.SkySwooper,
                        Motion = RunnerObstacleMotion.OscillateY,
                        X = TrackWidth + 90f,
                        Y = y,
                        BaseY = y,
                        Width = 82f,
                        Height = 50f,
                        OscillateAmp = 8f,
                        OscillateSpeed = 5.5f,
                        SpeedOverride = CurrentScrollSpeed * 1.12f
                    };
                    obstacles.Add(bird);
                    OnObstacleSpawned?.Invoke(bird);
                }
                return 0f;
            }
        }
    }

    private void SpawnNatureSkyCloud(float x, float y, float amp)
    {
        var cloud = new RunnerObstacleState
        {
            Id = nextObstacleId++,
            Kind = RunnerObstacleKind.StormCloud,
            Motion = RunnerObstacleMotion.OscillateY,
            X = x,
            Y = y,
            BaseY = y,
            Width = 104f,
            Height = 66f,
            OscillateAmp = amp,
            OscillateSpeed = 2.6f,
            OscillatePhase = (float)(random.NextDouble() * Math.PI * 2.0)
        };
        obstacles.Add(cloud);
        OnObstacleSpawned?.Invoke(cloud);
    }

    private int PickSkyPattern(float p)
    {
        // Mở khóa dần các mẫu khó ngay từ đầu đến cuối phiên (nhưng vẫn có Spinning/Gate sớm từ 15-20%)
        int attempts = 0;
        int chosen = 5;
        do
        {
            double r = random.NextDouble();
            if (p >= 0.25f && r < 0.24) chosen = 0;          // GatePair
            else if (p >= 0.28f && r < 0.45) chosen = 1;     // StaggeredWave (2-3)
            else if (p >= 0.14f && r < 0.62) chosen = 2;     // OscillatingZapper
            else if (p >= 0.18f && r < 0.78) chosen = 3;     // SpinningZapper
            else if (p >= 0.10f && r < 0.90) chosen = 4;     // DiagonalSweep
            else chosen = 5;                                 // SingleBeam
            attempts++;
        }
        while (chosen == lastSkyPattern && attempts < 3);

        return chosen;
    }

    private int PickNextSkyBand()
    {
        // Ưu tiên chuyển tầng khác lần trước để người chơi chủ động dùng jetpack
        int next = random.Next(0, 3);
        if (next == lastSkyBand && random.NextDouble() < 0.78)
        {
            next = (lastSkyBand + 1 + random.Next(0, 2)) % 3;
        }
        return next;
    }

    private bool CheckCollision(RunnerObstacleState obs)
    {
        float cx = PlayerX + PlayerSize * 0.5f;
        float cy = PlayerY + PlayerSize * 0.5f;
        // Sky Mode hitbox gọn vừa phải để lượn qua khe hẹp/tia xoay công bằng
        float radius = PlayerSize * (Mode == RunnerEnvironmentMode.Sky ? 0.30f : 0.36f);

        switch (obs.Kind)
        {
            case RunnerObstacleKind.ZapperBeam:
                return CircleIntersectsSegment(cx, cy, radius, obs);

            case RunnerObstacleKind.WindVortex:
            {
                float vR = obs.Width * 0.36f;
                float vdx = cx - obs.X;
                float vdy = cy - obs.Y;
                return (vdx * vdx + vdy * vdy) < ((radius + vR) * (radius + vR));
            }

            case RunnerObstacleKind.SkyMissile:
                return CircleIntersectsBox(cx, cy, radius,
                    obs.X + 8f,
                    obs.X + obs.Width - 10f,
                    obs.Y + 6f,
                    obs.Y + obs.Height - 6f);

            case RunnerObstacleKind.Rock:
                return CircleIntersectsBox(cx, cy, radius,
                    obs.X + obs.Width * 0.14f,
                    obs.X + obs.Width * 0.86f,
                    obs.Y + obs.Height * 0.02f,
                    obs.Y + obs.Height * 0.68f);

            case RunnerObstacleKind.TallSpire:
                return CircleIntersectsBox(cx, cy, radius,
                    obs.X + obs.Width * 0.22f,
                    obs.X + obs.Width * 0.78f,
                    obs.Y + obs.Height * 0.02f,
                    obs.Y + obs.Height * 0.84f);

            case RunnerObstacleKind.RollingBoulder:
                float bCx = obs.X + obs.Width * 0.5f;
                float bCy = obs.Y + obs.Height * 0.46f;
                float bR = obs.Width * 0.38f;
                float bdx = cx - bCx;
                float bdy = cy - bCy;
                return (bdx * bdx + bdy * bdy) < ((radius + bR) * (radius + bR));

            case RunnerObstacleKind.HoppingShroom:
                return CircleIntersectsBox(cx, cy, radius,
                    obs.X + obs.Width * 0.16f,
                    obs.X + obs.Width * 0.84f,
                    obs.Y + obs.Height * 0.08f,
                    obs.Y + obs.Height * 0.78f);

            case RunnerObstacleKind.SkySwooper:
                return CircleIntersectsBox(cx, cy, radius,
                    obs.X + obs.Width * 0.14f,
                    obs.X + obs.Width * 0.86f,
                    obs.Y + obs.Height * 0.16f,
                    obs.Y + obs.Height * 0.84f);

            case RunnerObstacleKind.ThornBush:
                return CircleIntersectsBox(cx, cy, radius,
                    obs.X + obs.Width * 0.16f,
                    obs.X + obs.Width * 0.84f,
                    obs.Y + obs.Height * 0.04f,
                    obs.Y + obs.Height * 0.70f);

            case RunnerObstacleKind.FallenLog:
                return CircleIntersectsBox(cx, cy, radius,
                    obs.X + obs.Width * 0.08f,
                    obs.X + obs.Width * 0.92f,
                    obs.Y + obs.Height * 0.04f,
                    obs.Y + obs.Height * 0.74f);

            case RunnerObstacleKind.StormCloud:
                return CircleIntersectsBox(cx, cy, radius,
                    obs.X + obs.Width * 0.14f,
                    obs.X + obs.Width * 0.86f,
                    obs.Y + obs.Height * 0.22f,
                    obs.Y + obs.Height * 0.86f);

            case RunnerObstacleKind.HighBranch:
                return CircleIntersectsBox(cx, cy, radius,
                           obs.X + obs.Width * 0.20f,
                           obs.X + obs.Width * 0.80f,
                           obs.Y + obs.Height * 0.06f,
                           obs.Y + obs.Height * 0.56f)
                    || CircleIntersectsBox(cx, cy, radius,
                           obs.X + obs.Width * 0.38f,
                           obs.X + obs.Width * 0.62f,
                           obs.Y + obs.Height * 0.25f,
                           obs.Y + obs.Height * 0.98f);

            default:
                return CircleIntersectsBox(cx, cy, radius,
                    obs.X + obs.Width * 0.16f,
                    obs.X + obs.Width * 0.84f,
                    obs.Y + obs.Height * 0.06f,
                    obs.Y + obs.Height * 0.76f);
        }
    }

    private static bool CircleIntersectsSegment(float cx, float cy, float playerRadius, RunnerObstacleState beam)
    {
        float halfSeg = Math.Max(4f, (beam.Width - beam.Height) * 0.5f);
        double rad = beam.AngleDeg * Math.PI / 180.0;
        float ux = (float)Math.Cos(rad);
        float uy = (float)Math.Sin(rad);

        float ax = beam.X - ux * halfSeg;
        float ay = beam.Y - uy * halfSeg;
        float bx = beam.X + ux * halfSeg;
        float by = beam.Y + uy * halfSeg;

        float abx = bx - ax;
        float aby = by - ay;
        float abLenSq = abx * abx + aby * aby;
        float t = abLenSq > 0.0001f
            ? Math.Max(0f, Math.Min(1f, ((cx - ax) * abx + (cy - ay) * aby) / abLenSq))
            : 0f;

        float closestX = ax + abx * t;
        float closestY = ay + aby * t;
        float dx = cx - closestX;
        float dy = cy - closestY;
        float combinedR = playerRadius + beam.Height * 0.32f;
        return (dx * dx + dy * dy) < (combinedR * combinedR);
    }

    private static bool CircleIntersectsBox(float cx, float cy, float radius, float left, float right, float bottom, float top)
    {
        float closestX = Math.Max(left, Math.Min(cx, right));
        float closestY = Math.Max(bottom, Math.Min(cy, top));
        float dx = cx - closestX;
        float dy = cy - closestY;
        return (dx * dx + dy * dy) < (radius * radius);
    }

    private void Finish(bool isSuccess, string message)
    {
        if (IsFinished) return;
        IsFinished = true;
        OnSessionFinished?.Invoke(isSuccess, message);
    }
}
