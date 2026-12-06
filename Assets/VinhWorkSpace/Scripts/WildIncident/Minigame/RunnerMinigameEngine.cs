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
    ZapperBeam = 5, // Thanh tia sét / dây leo năng lượng (ngang, dọc, chéo) — X,Y là TÂM thanh
    SkyMissile = 6  // Mũi tên gió / tên lửa bão bay nhanh sau khi khóa mục tiêu cảnh báo (!)
}

public class RunnerObstacleState
{
    public int Id;
    public RunnerObstacleKind Kind;
    public float X;
    public float Y;
    public float Width;
    public float Height;
    public float AngleDeg;
    public float SpeedOverride;
    public bool Passed;

    public bool UsesCenterPivot => Kind == RunnerObstacleKind.ZapperBeam;
}

public class RunnerMissileWarningState
{
    public int Id;
    public float Y;
    public float Elapsed;
    public float TrackDuration;
    public float LockDuration;
    public bool WasLockedNotified;

    public bool IsLocked => Elapsed >= TrackDuration;
    public float TotalDuration => TrackDuration + LockDuration;
    public float Progress => TotalDuration > 0f ? Math.Min(1f, Elapsed / TotalDuration) : 1f;
}

/// <summary>
/// Lõi tính toán thuần C# cho Minigame Chạy / Jetpack Vượt Chướng Ngại Vật (ObstacleRunner):
/// - Ground Mode: Chạy nhảy kiểu khủng long vượt đá, bụi gai, khúc gỗ và mây thấp.
/// - Sky Mode: Kiểu Jetpack Joyride — tiếp đất chạy trên tầng mây, giữ nút để kích hoạt jetpack bay lên,
///   né các thanh tia sét (ngang/dọc/chéo) và mũi tên bão có biểu tượng cảnh báo khóa mục tiêu (!).
/// </summary>
public class RunnerMinigameEngine
{
    // Kích thước không gian logic (đơn vị px trên viewport UI)
    public const float TrackWidth = 960f;
    public const float TrackHeight = 290f;
    public const float PlayerX = 114f;
    public const float PlayerSize = 68f;

    // Vật lý Trên Cạn (Ground) — nhảy dứt khoát, ít lơ lửng để thử thách phản xạ
    private const float GroundJumpVelocity = 740f;
    private const float GroundGravity = -2650f;
    private const float GroundBaseScrollSpeed = 500f;
    private const float GroundMaxSpeedBonus = 1.75f;

    // Vật lý Jetpack (Sky) — phản hồi mượt, tiếp sàn mây chạy & giữ lực đẩy bay lên như Jetpack Joyride
    private const float JetpackThrustAccel = 1480f;
    private const float JetpackGravity = -1120f;
    private const float JetpackMaxUpVelocity = 340f;
    private const float JetpackMaxDownVelocity = -340f;
    private const float SkyBaseScrollSpeed = 330f;
    private const float SkyMaxSpeedBonus = 0.72f;

    private readonly Random random = new Random();
    private readonly List<RunnerObstacleState> obstacles = new List<RunnerObstacleState>();
    private readonly List<RunnerMissileWarningState> missileWarnings = new List<RunnerMissileWarningState>();

    public RunnerEnvironmentMode Mode { get; private set; } = RunnerEnvironmentMode.Ground;
    public float Duration { get; private set; } = 22f;
    public float Elapsed { get; private set; } = 0f;
    public float Progress => Duration > 0f ? Math.Min(1f, Math.Max(0f, Elapsed / Duration)) : 1f;

    public float SpeedMultiplier
    {
        get
        {
            float p = Progress;
            float curve = 0.75f * p + 0.25f * p * p;
            float maxBonus = Mode == RunnerEnvironmentMode.Sky ? SkyMaxSpeedBonus : GroundMaxSpeedBonus;
            return 1f + maxBonus * curve;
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

    public int ObstaclesCleared { get; private set; } = 0;
    public IReadOnlyList<RunnerObstacleState> Obstacles => obstacles;
    public IReadOnlyList<RunnerMissileWarningState> MissileWarnings => missileWarnings;

    private int nextObstacleId = 1;
    private int nextWarningId = 1;
    private float distanceUntilNextSpawn = 300f;
    private float missileCooldownTimer = 3.6f;
    private float jumpBufferTimer = 0f;
    private bool lastGroundWasOverhead = false;
    private int lastSkyBand = 1; // 0 = low, 1 = mid, 2 = high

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

    public void Initialize(RunnerEnvironmentMode mode, float duration = 22f, int maxLives = 3)
    {
        Mode = mode;
        Duration = duration > 1f ? duration : 22f;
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
        jumpBufferTimer = 0f;
        lastGroundWasOverhead = false;
        lastSkyBand = 1;
        distanceUntilNextSpawn = Mode == RunnerEnvironmentMode.Sky ? 260f : 280f;
        missileCooldownTimer = 4.5f;

        OnLivesChanged?.Invoke(Lives);
        OnProgressChanged?.Invoke(0f, 1f);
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
                jumpBufferTimer = 0.14f;
                TryJump();
            }
            else
            {
                // Cảm giác Jetpack Joyride: bấm giữ sẽ hãm đà rơi nhanh và nâng mượt tức thì
                if (VelocityY < 0f) VelocityY *= 0.45f;
                if (VelocityY < 65f) VelocityY = Math.Max(VelocityY + 110f, 65f);
                OnPlayerJumped?.Invoke();
            }
        }
    }

    public void TryJump()
    {
        if (IsFinished) return;

        if (Mode == RunnerEnvironmentMode.Ground)
        {
            if (IsGrounded)
            {
                VelocityY = GroundJumpVelocity;
                OnPlayerJumped?.Invoke();
            }
        }
        else
        {
            VelocityY = Math.Min(JetpackMaxUpVelocity, Math.Max(VelocityY + 180f, 200f));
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
            VelocityY += GroundGravity * dt;
            PlayerY += VelocityY * dt;

            if (PlayerY <= 0f)
            {
                PlayerY = 0f;
                VelocityY = 0f;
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
            // Jetpack physics: giữ thrust để bay lên, thả để hạ xuống chạy trên sàn mây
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

        // 1. Di chuyển chướng ngại vật & kiểm tra va chạm
        for (int i = obstacles.Count - 1; i >= 0; i--)
        {
            RunnerObstacleState obs = obstacles[i];
            float step = obs.SpeedOverride > 0f ? obs.SpeedOverride * dt : baseMoveDist;
            obs.X -= step;

            float rightEdge = obs.UsesCenterPivot ? obs.X + obs.Width * 0.5f : obs.X + obs.Width;
            if (!obs.Passed && rightEdge < PlayerX)
            {
                obs.Passed = true;
                ObstaclesCleared++;
            }

            if (!IsInvulnerable && CheckCollision(obs))
            {
                Lives = Math.Max(0, Lives - 1);
                InvulnerableTimer = Mode == RunnerEnvironmentMode.Sky ? 0.90f : 0.80f;
                OnLivesChanged?.Invoke(Lives);

                if (Lives <= 0)
                {
                    Finish(false, "Too many hits! The wild creature escaped!");
                    return;
                }
            }

            if (rightEdge < -80f)
            {
                int id = obs.Id;
                obstacles.RemoveAt(i);
                OnObstacleDespawned?.Invoke(id);
            }
        }

        // 2. Sinh chướng ngại vật mới
        distanceUntilNextSpawn -= baseMoveDist;
        float stopBuffer = Mode == RunnerEnvironmentMode.Sky ? 1.4f : 1.0f;
        if (distanceUntilNextSpawn <= 0f && Elapsed < Duration - stopBuffer)
        {
            float extraOffset = SpawnObstacle();
            float p = Progress;
            if (Mode == RunnerEnvironmentMode.Ground)
            {
                float jumpAirTime = (2f * GroundJumpVelocity) / (-GroundGravity); // ~0.558s
                bool comboDouble = !lastGroundWasOverhead && p >= 0.28f && random.NextDouble() < (0.28f + 0.14f * p);
                float reactionSlack = comboDouble
                    ? (0.10f + (0.04f - 0.10f) * p)
                    : (0.20f + (0.05f - 0.20f) * p);
                float minGap = CurrentScrollSpeed * (jumpAirTime + reactionSlack);
                float gapSpread = comboDouble ? 36f : (110f + (38f - 110f) * p);
                distanceUntilNextSpawn = minGap + (float)random.NextDouble() * gapSpread;
            }
            else
            {
                // Jetpack pacing: nhịp điệu thoáng lúc đầu (~1.25s), tăng dần vừa tay (~0.84s) ở cuối
                float airGapSec = 1.26f + (0.84f - 1.26f) * p;
                float minGap = CurrentScrollSpeed * airGapSec;
                float gapSpread = 95f + (45f - 95f) * p;
                distanceUntilNextSpawn = extraOffset + minGap + (float)random.NextDouble() * gapSpread;
            }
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
                // Giai đoạn bám theo độ cao của thú bay để tạo cảm giác Jetpack Joyride
                float targetY = Math.Max(34f, Math.Min(TrackHeight - 34f, PlayerY + PlayerSize * 0.5f));
                float followRate = Math.Min(1f, dt * 7.5f);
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
                missileWarnings.RemoveAt(i);
                OnMissileWarningRemoved?.Invoke(wId);

                RunnerObstacleState missile = new RunnerObstacleState
                {
                    Id = nextObstacleId++,
                    Kind = RunnerObstacleKind.SkyMissile,
                    X = TrackWidth + 24f,
                    Y = launchY - 13f,
                    Width = 68f,
                    Height = 26f,
                    AngleDeg = 0f,
                    SpeedOverride = 680f + 160f * p
                };
                obstacles.Add(missile);
                OnObstacleSpawned?.Invoke(missile);
            }
        }

        // Bắt đầu sinh mũi tên cảnh báo từ 20% tiến trình trở đi, mỗi lần tối đa 1 mũi tên
        if (p < 0.20f || Elapsed >= Duration - 2.3f || missileWarnings.Count > 0) return;

        missileCooldownTimer -= dt;
        if (missileCooldownTimer <= 0f)
        {
            float initialY = Math.Max(34f, Math.Min(TrackHeight - 34f, PlayerY + PlayerSize * 0.5f));
            var warning = new RunnerMissileWarningState
            {
                Id = nextWarningId++,
                Y = initialY,
                Elapsed = 0f,
                TrackDuration = 0.68f,
                LockDuration = 0.48f,
                WasLockedNotified = false
            };
            missileWarnings.Add(warning);
            OnMissileWarningSpawned?.Invoke(warning);

            // Khoảng chờ giữa 2 đợt tên lửa: 3.9s ở đầu -> 2.7s ở cuối
            missileCooldownTimer = 3.9f + (2.7f - 3.9f) * p + (float)random.NextDouble() * 0.7f;
        }
    }

    private float SpawnObstacle()
    {
        float p = Progress;

        if (Mode == RunnerEnvironmentMode.Ground)
        {
            RunnerObstacleState obs = new RunnerObstacleState
            {
                Id = nextObstacleId++,
                X = TrackWidth + 30f
            };

            bool allowOverhead = !lastGroundWasOverhead && p >= 0.22f && random.NextDouble() < (0.24f + 0.10f * p);
            bool allowWideCluster = !allowOverhead && p >= 0.18f && random.NextDouble() < (0.28f + 0.22f * p);

            if (allowOverhead)
            {
                bool useCloud = random.Next(0, 2) == 0;
                obs.Kind = useCloud ? RunnerObstacleKind.StormCloud : RunnerObstacleKind.HighBranch;
                obs.Width = 82f;
                obs.Height = 64f;
                obs.Y = useCloud ? 64f : 74f;
                lastGroundWasOverhead = true;
            }
            else
            {
                lastGroundWasOverhead = false;
                if (allowWideCluster)
                {
                    obs.Kind = RunnerObstacleKind.ThornBush;
                    obs.Width = 114f;
                    obs.Height = 82f;
                    obs.Y = 0f;
                }
                else
                {
                    int variant = random.Next(0, 3);
                    if (variant == 0)
                    {
                        obs.Kind = RunnerObstacleKind.Rock;
                        obs.Width = 58f;
                        obs.Height = 72f;
                        obs.Y = 0f;
                    }
                    else if (variant == 1)
                    {
                        obs.Kind = RunnerObstacleKind.ThornBush;
                        obs.Width = 66f;
                        obs.Height = 86f;
                        obs.Y = 0f;
                    }
                    else
                    {
                        obs.Kind = RunnerObstacleKind.FallenLog;
                        obs.Width = 98f;
                        obs.Height = 60f;
                        obs.Y = 0f;
                    }
                }
            }

            obstacles.Add(obs);
            OnObstacleSpawned?.Invoke(obs);
            return 0f;
        }
        else
        {
            return SpawnJetpackPattern(p);
        }
    }

    private float SpawnJetpackPattern(float p)
    {
        // Đổi tầng độ cao (0 = thấp, 1 = giữa, 2 = cao) để người chơi lượn lên xuống nhịp nhàng
        int band = PickNextSkyBand();
        lastSkyBand = band;

        // Từ 45% trở đi có xác suất sinh cặp thanh so le hình chữ S (rất đặc trưng Jetpack Joyride)
        bool spawnWavePair = p >= 0.45f && random.NextDouble() < (0.24f + 0.14f * p);
        if (spawnWavePair)
        {
            bool firstLow = band == 0 || (band == 1 && random.Next(0, 2) == 0);
            float len = 104f + (float)random.NextDouble() * 14f;
            float staggerX = 285f + (float)random.NextDouble() * 35f;

            SpawnZapperBeam(
                centerX: TrackWidth + 90f,
                centerY: firstLow ? 50f : TrackHeight - 50f,
                length: len,
                angleDeg: firstLow ? 16f : -16f);

            SpawnZapperBeam(
                centerX: TrackWidth + 90f + staggerX,
                centerY: firstLow ? TrackHeight - 52f : 52f,
                length: len,
                angleDeg: firstLow ? -16f : 16f);

            lastSkyBand = firstLow ? 2 : 0;
            return staggerX;
        }

        // Các dạng thanh tia sét đơn: Ngang, Dọc, hoặc Chéo (±34°)
        double roll = random.NextDouble();
        bool allowDiagonal = p >= 0.16f;

        if (allowDiagonal && roll < 0.34)
        {
            // Thanh chéo — luôn đặt nửa trên hoặc nửa dưới để còn khoảng trống lớn lượn qua
            bool upper = band == 2 || (band == 1 && random.Next(0, 2) == 0);
            float len = 114f + (float)random.NextDouble() * 20f;
            float angle = random.Next(0, 2) == 0 ? 34f : -34f;
            float cy = upper ? TrackHeight - 92f : 92f;
            SpawnZapperBeam(TrackWidth + 90f, cy, len, angle);
        }
        else if (roll < 0.66)
        {
            // Thanh dọc (chắn 1 tầng thấp / giữa / cao, luôn chừa khoảng trống thoải mái để lượn qua)
            float len = band == 1
                ? 84f + (float)random.NextDouble() * 18f
                : 98f + (float)random.NextDouble() * 20f;
            float cy;
            if (band == 0) cy = len * 0.5f + 10f;
            else if (band == 2) cy = TrackHeight - len * 0.5f - 10f;
            else cy = TrackHeight * 0.5f + (float)(random.NextDouble() * 24.0 - 12.0);
            SpawnZapperBeam(TrackWidth + 70f, cy, len, 90f);
        }
        else
        {
            // Thanh ngang — chạy dưới (nếu ở trên) hoặc bay vượt (nếu ở dưới/giữa)
            float len = 110f + (float)random.NextDouble() * 28f;
            float cy;
            if (band == 0) cy = 38f + (float)random.NextDouble() * 14f;
            else if (band == 2) cy = TrackHeight - 38f - (float)random.NextDouble() * 14f;
            else cy = TrackHeight * 0.5f + (float)(random.NextDouble() * 26.0 - 13.0);
            SpawnZapperBeam(TrackWidth + 90f, cy, len, 0f);
        }

        return 0f;
    }

    private int PickNextSkyBand()
    {
        // Ưu tiên chuyển tầng khác lần trước để người chơi chủ động dùng jetpack
        int next = random.Next(0, 3);
        if (next == lastSkyBand && random.NextDouble() < 0.72)
        {
            next = (lastSkyBand + 1 + random.Next(0, 2)) % 3;
        }
        return next;
    }

    private void SpawnZapperBeam(float centerX, float centerY, float length, float angleDeg)
    {
        var obs = new RunnerObstacleState
        {
            Id = nextObstacleId++,
            Kind = RunnerObstacleKind.ZapperBeam,
            X = centerX,
            Y = centerY,
            Width = length,
            Height = 26f,
            AngleDeg = angleDeg
        };
        obstacles.Add(obs);
        OnObstacleSpawned?.Invoke(obs);
    }

    private bool CheckCollision(RunnerObstacleState obs)
    {
        float cx = PlayerX + PlayerSize * 0.5f;
        float cy = PlayerY + PlayerSize * 0.5f;
        // Sky Mode (Jetpack) hitbox tròn gọn hơn nhẹ để lượn qua tia sét công bằng
        float radius = PlayerSize * (Mode == RunnerEnvironmentMode.Sky ? 0.32f : 0.37f);

        switch (obs.Kind)
        {
            case RunnerObstacleKind.ZapperBeam:
                return CircleIntersectsSegment(cx, cy, radius, obs);

            case RunnerObstacleKind.SkyMissile:
                return CircleIntersectsBox(cx, cy, radius,
                    obs.X + 8f,
                    obs.X + obs.Width - 10f,
                    obs.Y + 4f,
                    obs.Y + obs.Height - 4f);

            case RunnerObstacleKind.Rock:
                return CircleIntersectsBox(cx, cy, radius,
                    obs.X + obs.Width * 0.14f,
                    obs.X + obs.Width * 0.86f,
                    obs.Y + obs.Height * 0.02f,
                    obs.Y + obs.Height * 0.68f);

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
                           obs.Y + obs.Height * 0.54f)
                    || CircleIntersectsBox(cx, cy, radius,
                           obs.X + obs.Width * 0.39f,
                           obs.X + obs.Width * 0.61f,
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
