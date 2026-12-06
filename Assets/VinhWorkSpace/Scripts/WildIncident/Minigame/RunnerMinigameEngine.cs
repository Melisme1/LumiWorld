using System;
using System.Collections.Generic;

public enum RunnerEnvironmentMode
{
    Ground = 0, // Trên cạn: chạy nhảy vượt chướng ngại vật (Google Dino)
    Sky = 1     // Trên trời: bay lượn né mây giông / chướng ngại vật trên không
}

public enum RunnerObstacleKind
{
    Rock = 0,
    ThornBush = 1,
    FallenLog = 2,
    StormCloud = 3,
    HighBranch = 4
}

public class RunnerObstacleState
{
    public int Id;
    public RunnerObstacleKind Kind;
    public float X;
    public float Y;
    public float Width;
    public float Height;
    public bool Passed;
}

/// <summary>
/// Lõi tính toán thuần C# cho Minigame Chạy / Bay Vượt Chướng Ngại Vật (ObstacleRunner):
/// - Tách biệt theo môi trường (Trên cạn / Trên trời).
/// - Thanh tiến trình đếm theo thời gian (0 -> 100%) kèm tốc độ tăng dần về cuối.
/// - Khoảng cách sinh chướng ngại vật tính theo quãng đường để luôn có khoảng trống hợp lý.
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

    // Vật lý Trên Trời (Sky) — bay lượn mượt, dễ kiểm soát độ cao hơn khi qua khe hẹp
    private const float SkyThrustAccel = 1900f;
    private const float SkyGravity = -980f;
    private const float SkyMaxUpVelocity = 400f;
    private const float SkyMaxDownVelocity = -390f;
    private const float SkySpeedFactor = 0.80f;

    // Tốc độ cuộn và đường cong tăng tốc theo thời gian (1.0x -> 2.75x cho Ground, dịu hơn 20% cho Sky)
    private const float BaseScrollSpeed = 500f;
    private const float MaxSpeedBonus = 1.75f;

    private readonly Random random = new Random();
    private readonly List<RunnerObstacleState> obstacles = new List<RunnerObstacleState>();

    public RunnerEnvironmentMode Mode { get; private set; } = RunnerEnvironmentMode.Ground;
    public float Duration { get; private set; } = 22f;
    public float Elapsed { get; private set; } = 0f;
    public float Progress => Duration > 0f ? Math.Min(1f, Math.Max(0f, Elapsed / Duration)) : 1f;
    public float SpeedMultiplier
    {
        get
        {
            float p = Progress;
            float curve = 0.80f * p + 0.20f * p * p;
            return 1f + MaxSpeedBonus * curve;
        }
    }
    public float CurrentScrollSpeed => BaseScrollSpeed * SpeedMultiplier * (Mode == RunnerEnvironmentMode.Sky ? SkySpeedFactor : 1f);

    public int MaxLives { get; private set; } = 3;
    public int Lives { get; private set; } = 3;
    public float InvulnerableTimer { get; private set; } = 0f;
    public bool IsInvulnerable => InvulnerableTimer > 0f;
    public bool IsFinished { get; private set; } = false;

    public float PlayerY { get; private set; } = 0f;
    public float VelocityY { get; private set; } = 0f;
    public bool IsGrounded => Mode == RunnerEnvironmentMode.Ground && PlayerY <= 0.01f;
    public bool IsHoldingThrust { get; private set; } = false;

    public int ObstaclesCleared { get; private set; } = 0;
    public IReadOnlyList<RunnerObstacleState> Obstacles => obstacles;

    private int nextObstacleId = 1;
    private float distanceUntilNextSpawn = 300f;
    private float jumpBufferTimer = 0f;
    private bool lastGroundWasOverhead = false;
    private int lastSkyGapCenterY = 145;

    public event Action OnPlayerJumped;
    public event Action OnPlayerLanded;
    public event Action<RunnerObstacleState> OnObstacleSpawned;
    public event Action<int> OnObstacleDespawned;
    public event Action<int> OnLivesChanged;
    public event Action<float, float> OnProgressChanged; // (progress 0..1, speedMult)
    public event Action<bool, string> OnSessionFinished;

    public void Initialize(RunnerEnvironmentMode mode, float duration = 18f, int maxLives = 3)
    {
        Mode = mode;
        Duration = duration > 1f ? duration : 18f;
        MaxLives = maxLives > 0 ? maxLives : 3;
        Lives = MaxLives;
        Elapsed = 0f;
        InvulnerableTimer = 0f;
        IsFinished = false;
        ObstaclesCleared = 0;
        obstacles.Clear();
        nextObstacleId = 1;

        if (Mode == RunnerEnvironmentMode.Ground)
        {
            PlayerY = 0f;
            VelocityY = 0f;
        }
        else
        {
            PlayerY = (TrackHeight - PlayerSize) * 0.48f;
            VelocityY = 0f;
        }

        IsHoldingThrust = false;
        jumpBufferTimer = 0f;
        lastGroundWasOverhead = false;
        lastSkyGapCenterY = (int)(TrackHeight * 0.5f);
        distanceUntilNextSpawn = 280f;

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
                jumpBufferTimer = 0.14f; // Cho phép bấm nhảy sớm nhẹ trước khi chạm đất
                TryJump();
            }
            else
            {
                // Tạo cảm giác phản hồi tức thì nhưng không vọt quá gắt khi nhấp nhanh
                if (VelocityY < 130f) VelocityY = 130f;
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
            VelocityY = Math.Min(SkyMaxUpVelocity, Math.Max(VelocityY + 210f, 230f));
            OnPlayerJumped?.Invoke();
        }
    }

    public void Tick(float deltaTime)
    {
        if (IsFinished || deltaTime <= 0f) return;

        // Giới hạn dt để tránh nhảy frame làm xuyên hitbox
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

        OnProgressChanged?.Invoke(Progress, SpeedMultiplier);

        if (Elapsed >= Duration)
        {
            Finish(true, "Victory! You kept pace and tamed the wild creature!");
        }
    }

    private void UpdatePlayerPhysics(float dt)
    {
        if (Mode == RunnerEnvironmentMode.Ground)
        {
            bool wasAirborne = PlayerY > 0.01f;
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
            else if (PlayerY > TrackHeight - PlayerSize)
            {
                PlayerY = TrackHeight - PlayerSize;
                if (VelocityY > 0f) VelocityY = 0f;
            }
        }
        else
        {
            float accel = IsHoldingThrust ? SkyThrustAccel : SkyGravity;
            VelocityY += accel * dt;
            if (VelocityY > SkyMaxUpVelocity) VelocityY = SkyMaxUpVelocity;
            if (VelocityY < SkyMaxDownVelocity) VelocityY = SkyMaxDownVelocity;

            PlayerY += VelocityY * dt;
            float maxY = TrackHeight - PlayerSize - 8f;
            if (PlayerY < 8f)
            {
                PlayerY = 8f;
                if (VelocityY < 0f) VelocityY = 0f;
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
        float moveDist = CurrentScrollSpeed * dt;

        // 1. Di chuyển chướng ngại vật & kiểm tra va chạm
        for (int i = obstacles.Count - 1; i >= 0; i--)
        {
            RunnerObstacleState obs = obstacles[i];
            obs.X -= moveDist;

            if (!obs.Passed && obs.X + obs.Width < PlayerX)
            {
                obs.Passed = true;
                ObstaclesCleared++;
            }

            if (!IsInvulnerable && CheckCollision(obs))
            {
                Lives = Math.Max(0, Lives - 1);
                InvulnerableTimer = 0.60f;
                OnLivesChanged?.Invoke(Lives);

                if (Lives <= 0)
                {
                    Finish(false, "Too many hits! The wild creature escaped!");
                    return;
                }
            }

            if (obs.X + obs.Width < -60f)
            {
                int id = obs.Id;
                obstacles.RemoveAt(i);
                OnObstacleDespawned?.Invoke(id);
            }
        }

        // 2. Sinh chướng ngại vật mới theo quãng đường nhảy thực tế và siết mạnh khoảng trống theo tiến trình
        distanceUntilNextSpawn -= moveDist;
        if (distanceUntilNextSpawn <= 0f && Elapsed < Duration - 1.0f)
        {
            SpawnObstacle();
            float p = Progress;
            float minGap;
            if (Mode == RunnerEnvironmentMode.Ground)
            {
                float jumpAirTime = (2f * GroundJumpVelocity) / (-GroundGravity); // ~0.558s
                bool comboDouble = !lastGroundWasOverhead && p >= 0.28f && random.NextDouble() < (0.28f + 0.14f * p);
                float reactionSlack = comboDouble
                    ? (0.10f + (0.04f - 0.10f) * p)
                    : (0.20f + (0.05f - 0.20f) * p);
                minGap = CurrentScrollSpeed * (jumpAirTime + reactionSlack);
                float gapSpread = comboDouble ? 36f : (110f + (38f - 110f) * p);
                distanceUntilNextSpawn = minGap + (float)random.NextDouble() * gapSpread;
            }
            else
            {
                float airGapSec = 0.96f + (0.68f - 0.96f) * p;
                minGap = CurrentScrollSpeed * airGapSec;
                float gapSpread = 140f + (60f - 140f) * p;
                distanceUntilNextSpawn = minGap + (float)random.NextDouble() * gapSpread;
            }
        }
    }

    private void SpawnObstacle()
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
                // Chướng ngại vật lơ lửng tầm nhảy: chạy sát đất lọt dưới an toàn, nhảy bừa sẽ đụng!
                bool useCloud = random.Next(0, 2) == 0;
                obs.Kind = useCloud ? RunnerObstacleKind.StormCloud : RunnerObstacleKind.HighBranch;
                obs.Width = 82f;
                obs.Height = 64f;
                // StormCloud vẽ phần mây từ 0.20h trở lên; đặt Y thấp hơn nhẹ để mép dưới nhìn & va chạm khớp nhau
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
        }
        else
        {
            // Sky Mode: Đan xen cổng đôi khe vừa phải & chướng ngại đơn, đổi độ cao mượt vừa tầm bay
            bool spawnPairedGate = p >= 0.14f && random.NextDouble() < (0.45f + 0.20f * p);
            if (spawnPairedGate)
            {
                float gapHeight = 134f + (110f - 134f) * p;
                int minCenter = (int)(36f + gapHeight * 0.5f);
                int maxCenter = (int)(TrackHeight - 36f - gapHeight * 0.5f);

                // Giữ bước chuyển độ cao trong khoảng ±68px để người chơi luôn lượn kịp, nhưng không đứng yên một hàng
                int bandMin = Math.Max(minCenter, lastSkyGapCenterY - 68);
                int bandMax = Math.Min(maxCenter, lastSkyGapCenterY + 68);
                int gapCenterY = bandMax > bandMin ? random.Next(bandMin, bandMax + 1) : (minCenter + maxCenter) / 2;
                if (Math.Abs(gapCenterY - lastSkyGapCenterY) < 22 && maxCenter - minCenter > 50)
                {
                    gapCenterY = lastSkyGapCenterY > (minCenter + maxCenter) / 2
                        ? Math.Max(minCenter, lastSkyGapCenterY - 42)
                        : Math.Min(maxCenter, lastSkyGapCenterY + 42);
                }
                lastSkyGapCenterY = gapCenterY;

                float bottomHeight = Math.Max(34f, gapCenterY - gapHeight * 0.5f);
                float topY = gapCenterY + gapHeight * 0.5f;
                float topHeight = Math.Max(34f, TrackHeight - topY);

                RunnerObstacleState bottomObs = new RunnerObstacleState
                {
                    Id = nextObstacleId++,
                    Kind = RunnerObstacleKind.StormCloud,
                    X = TrackWidth + 30f,
                    Y = 0f,
                    Width = 76f,
                    Height = bottomHeight
                };
                RunnerObstacleState topObs = new RunnerObstacleState
                {
                    Id = nextObstacleId++,
                    Kind = RunnerObstacleKind.HighBranch,
                    X = TrackWidth + 30f,
                    Y = topY,
                    Width = 70f,
                    Height = topHeight
                };

                obstacles.Add(bottomObs);
                OnObstacleSpawned?.Invoke(bottomObs);
                obstacles.Add(topObs);
                OnObstacleSpawned?.Invoke(topObs);
            }
            else
            {
                bool midLane = p >= 0.15f && random.NextDouble() < 0.45f;
                RunnerObstacleState obs = new RunnerObstacleState
                {
                    Id = nextObstacleId++,
                    X = TrackWidth + 30f
                };

                if (midLane)
                {
                    obs.Kind = RunnerObstacleKind.StormCloud;
                    obs.Width = 94f;
                    obs.Height = 82f;
                    obs.Y = random.Next(94, 122);
                }
                else
                {
                    bool topBand = random.Next(0, 2) == 0;
                    obs.Kind = topBand ? RunnerObstacleKind.HighBranch : RunnerObstacleKind.StormCloud;
                    obs.Width = topBand ? 72f : 86f;
                    obs.Height = topBand ? 108f : 94f;
                    obs.Y = topBand ? TrackHeight - obs.Height - random.Next(4, 24) : random.Next(6, 36);
                }

                obstacles.Add(obs);
                OnObstacleSpawned?.Invoke(obs);
            }
        }
    }

    private bool CheckCollision(RunnerObstacleState obs)
    {
        // Token người chơi là hình tròn (PearlOrb) nên kiểm tra va chạm dạng Hình Tròn vs Khung Hình Thực Tế từng loại chướng ngại vật,
        // loại bỏ phần viền alpha rỗng của sprite (ví dụ đỉnh đá 26% trống, đáy mây 20% trống, phần rỗng 2 bên thân cành cây).
        float cx = PlayerX + PlayerSize * 0.5f;
        float cy = PlayerY + PlayerSize * 0.5f;
        float radius = PlayerSize * 0.37f;

        switch (obs.Kind)
        {
            case RunnerObstacleKind.Rock:
                // CreateMossyRockSprite: ny <= 0.74h, nx <= 0.45w (chừa bo tròn trên đỉnh)
                return CircleIntersectsBox(cx, cy, radius,
                    obs.X + obs.Width * 0.14f,
                    obs.X + obs.Width * 0.86f,
                    obs.Y + obs.Height * 0.02f,
                    obs.Y + obs.Height * 0.68f);

            case RunnerObstacleKind.ThornBush:
                // CreateFlowerBushSprite: cụm tán cao tới 0.78h ở giữa, hai bên thấp hơn
                return CircleIntersectsBox(cx, cy, radius,
                    obs.X + obs.Width * 0.16f,
                    obs.X + obs.Width * 0.84f,
                    obs.Y + obs.Height * 0.04f,
                    obs.Y + obs.Height * 0.70f);

            case RunnerObstacleKind.FallenLog:
                // CreateMossyLogSprite: thân gỗ y <= 0.78h
                return CircleIntersectsBox(cx, cy, radius,
                    obs.X + obs.Width * 0.08f,
                    obs.X + obs.Width * 0.92f,
                    obs.Y + obs.Height * 0.04f,
                    obs.Y + obs.Height * 0.74f);

            case RunnerObstacleKind.StormCloud:
                // CreateStormCloudSprite: đáy y < 0.20h hoàn toàn trong suốt, đỉnh tới ~0.92h
                return CircleIntersectsBox(cx, cy, radius,
                    obs.X + obs.Width * 0.14f,
                    obs.X + obs.Width * 0.86f,
                    obs.Y + obs.Height * 0.22f,
                    obs.Y + obs.Height * 0.86f);

            case RunnerObstacleKind.HighBranch:
                // CreateBranchSprite: phần lá tròn bên dưới (0.18..0.82w, 0.05..0.55h) + thân cây hẹp bên trên (0.38..0.62w, 0.25..1.00h)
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
