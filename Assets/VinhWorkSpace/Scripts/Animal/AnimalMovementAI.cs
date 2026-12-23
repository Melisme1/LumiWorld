using System;
using System.Collections;
using System.Collections.Generic;
using LumiWorld.Acs;
using LumiWorld.Acs.TimeSystem;
using UnityEngine;
using Random = UnityEngine.Random;

public enum AnimalWaterCapability
{
    LandOnly = 0,
    Amphibious = 1,
    AquaticOnly = 2
}

/// <summary>
/// AI điều khiển hành vi động vật tự nhiên trong LumiWorld:
/// - Tự động nhận diện các animation di chuyển (Walk, Run, Swim, Fly...) và tĩnh (Idle, Ăn, Ngồi...)
/// - Đồng bộ chuẩn xác giữa di chuyển thực tế và Animation (Không bao giờ bị chạy tại chỗ / treadmill)
/// - Tự động xoay người mượt mà (Smooth Rotation) về hướng di chuyển, giữ dáng Idle khi đang quay tại chỗ
/// - Tự động dừng và chuyển sang Idle khi bị con thú khác chắn đường hoặc chạm ranh giới ô
/// - Chỉ đi lang thang trong phạm vi các ô lục giác CÙNG HABITAT (Rừng, Đồng cỏ...)
/// - Giữ thú luôn nằm an toàn trong ô (Soft Boundary Guard): không bị rơi ra ngoài viền, không giật hình
/// - Tự động bám theo độ cao bề mặt đất (Surface Y) của từng ô lục giác
/// - Cơ chế chống đè lấn liên tục (Always-Active Overlap Resolution) chạy mỗi frame
/// - Né tránh chướng ngại vật dạng lách sang bên (Tangential / Lateral Steering)
/// - Tránh chọn trùng điểm đến (Destination Conflict Avoidance)
/// - Hoàn toàn không dùng Physics Collider / Rigidbody -> Siêu nhẹ về hiệu năng
/// </summary>
[RequireComponent(typeof(Animation))]
public class AnimalMovementAI : MonoBehaviour
{
    [Header("Movement Speeds")]
    [Tooltip("Tốc độ đi bộ bình thường (mét/giây)")]
    [SerializeField] private float walkSpeed = 0.5f;

    [Tooltip("Tốc độ chạy nhanh (mét/giây)")]
    [SerializeField] private float runSpeed = 1.0f;

    [Tooltip("Tốc độ bơi (dành cho cá, thiên nga, rái cá...)")]
    [SerializeField] private float swimSpeed = 0.6f;

    [Tooltip("Tốc độ bay / lượn (dành cho chim, chuồn chuồn, bướm...)")]
    [SerializeField] private float flySpeed = 0.9f;

    [Header("Locomotion Type & Flight Settings")]
    [Tooltip("Kiểu vận động của con thú: Ground (Đi bộ) hoặc Flying (Bay lượn)")]
    [SerializeField] private AnimalLocomotionType locomotionType = AnimalLocomotionType.Ground;

    [Tooltip("Tự động nhận diện kiểu bay nếu model có clip Fly / Glide / Flap (mặc định tắt để tôn trọng cấu hình loài)")]
    [SerializeField] private bool autoDetectFlying = false;

    [Tooltip("Độ cao bay trên không so với mặt đất (mét)")]
    [SerializeField] private float flightAltitude = 1.35f;

    [Tooltip("Tần số nhịp đập cánh / dập dềnh bồng bềnh (Hz)")]
    [SerializeField] private float flightBobbingFrequency = 3.2f;

    [Tooltip("Biên độ nhấp nhô bồng bềnh theo phương thẳng đứng (mét)")]
    [SerializeField] private float flightBobbingAmplitude = 0.08f;

    [Tooltip("Góc nghiêng cánh tối đa khi bo cua (độ Roll)")]
    [SerializeField] private float maxBankAngle = 22f;

    [Tooltip("Tốc độ nghiêng cánh (độ/giây)")]
    [SerializeField] private float bankSpeed = 6.0f;

    [Tooltip("Tỉ lệ % hạ cánh đậu nghỉ trên mặt đất sau mỗi chuyến bay")]
    [Range(0f, 1f)]
    [SerializeField] private float landChance = 0.45f;

    [Tooltip("Tốc độ chuyển đổi độ cao bay (mét/giây)")]
    [SerializeField] private float altitudeSmoothSpeed = 2.8f;

    [Header("Solumbra Day/Night Sleep Settings (Island 5)")]
    [Tooltip("Độ cao khi vào pha ngủ Dormant (0m chạm đất cho Ground/Faeluna/Bakudrift; 0.20–0.35m cho low-hover flyers)")]
    [SerializeField] private float sleepAltitude = 0f;

    [Tooltip("Biên độ nhấp nhô siêu dịu khi low-hover ngủ (tự động về 0 nếu sleepAltitude <= 0.01m)")]
    [SerializeField] private float sleepBobbingAmplitude = 0.015f;

    [Header("Rotation Settings")]
    [Tooltip("Tốc độ xoay hướng (độ/giây). Càng lớn quay càng nhanh.")]
    [SerializeField] private float rotationSpeed = 160f;

    [Tooltip("Nếu bật: Con thú sẽ quay đầu về hướng đi trước khi bắt đầu bước chân (trông rất tự nhiên)")]
    [SerializeField] private bool turnBeforeWalking = true;

    [Tooltip("Góc lệch tối đa (độ) cho phép thú bắt đầu bước đi khi đang quay")]
    [SerializeField] private float turnThresholdAngle = 60f;

    [Header("Elevation & Offset")]
    [Tooltip("Độ cao nâng Y để chân chạm mặt cỏ (Bù trừ pivot nằm giữa bụng của model 3D)")]
    [SerializeField] private float yOffset = 0.35f;

    [Tooltip("Tự động tính yOffset dựa trên kích thước thực tế của SkinnedMeshRenderer (mặc định tắt để tôn trọng cấu hình loài)")]
    [SerializeField] private bool autoDetectYOffset = false;

    [Header("Wander Settings")]
    [Tooltip("Tỉ lệ % thú chọn đi lại trong CHÍNH Ô HIỆN TẠI thay vì bước sang ô láng giềng (0.5 = 50%)")]
    [Range(0f, 1f)]
    [SerializeField] private float stayInCurrentHexChance = 0.50f;

    [Tooltip("Bán kính tối đa thú có thể đi quanh tâm ô lục giác (mét). Nên để 0.40m - 0.50m để cách xa mép ô an toàn.")]
    [Range(0.2f, 0.65f)]
    [SerializeField] private float maxWanderRadius = 0.45f;

    [Tooltip("Bán kính lấy mẫu vị trí bơi bên trong ô (mét).")]
    [SerializeField] private float safeHexRadius = 0.78f;

    [Tooltip("Thời gian nghỉ tối thiểu giữa các hành động (giây)")]
    [SerializeField] private float minIdleTime = 1.4f;

    [Tooltip("Thời gian nghỉ tối đa giữa các hành động (giây)")]
    [SerializeField] private float maxIdleTime = 3.0f;

    [Tooltip("Tỉ lệ % thú thỉnh thoảng xoay đầu ngẫu nhiên ngắm cảnh khi đang đứng yên")]
    [Range(0f, 1f)]
    [SerializeField] private float idleTurnChance = 0.30f;

    [Tooltip("Nếu bật: Thú ưu tiên dạo chơi ở nửa trước của ô (hướng về phía Camera) để tránh bị tán cây che khuất")]
    [SerializeField] private bool preferCameraFacingGlade = true;

    [Header("Collision & Overlap Avoidance (Không dùng Collider)")]
    [Tooltip("Bán kính vùng đệm cá nhân của con thú (mét). Khi 2 con chạm vào vùng này sẽ tự động đẩy nhau ra.")]
    [SerializeField] private float personalRadius = 0.22f;

    [Tooltip("Lực né dạt sang bên khi có con thú khác chắn đường")]
    [SerializeField] private float avoidanceWeight = 1.4f;

    [Tooltip("Tốc độ đẩy tách nhau khi bị đè lấn")]
    [SerializeField] private float separationSpeed = 2.2f;

    // Bán kính tiếp xúc vật lý của cơ thể con thú đối với chướng ngại vật tĩnh
    public const float PropObstacleBodyRadius = AnimalObstacleScanner.PropObstacleBodyRadius;

    // Danh sách tĩnh quản lý tất cả các con thú đang hoạt động trong Scene (siêu nhẹ, không tốn CPU)
    private static readonly List<AnimalMovementAI> ActiveAnimals = new List<AnimalMovementAI>();

    /// <summary>
    /// Cấu trúc lưu trữ thông số chướng ngại vật thực tế trên ô (thân cây, gốc cây nhỏ, tảng đá, khúc gỗ...)
    /// </summary>
    public struct TileObstacle
    {
        public Vector3 worldPos;     // Tọa độ gốc trên mặt phẳng thế giới (X, Z)
        public float radius;         // Bán kính cản va chạm (mét)
        public string name;          // Tên prop phục vụ debug / Gizmos
        public Transform transform;  // Tham chiếu để kiểm tra đối tượng còn tồn tại
    }

    // Danh sách tái sử dụng nội bộ để tránh cấp phát bộ nhớ (Zero GC Alloc)
    internal readonly List<TileObstacle> tempNearbyObstacles = new List<TileObstacle>();

    // Component nội bộ
    internal Animation anim;
    internal HexWorldGenerator worldGen;
    internal HexCoordinates homeHex;
    internal HexCoordinates currentHex;
    internal bool isMoving = false;
    private FarmAnimalAI farmAI;
    internal Vector3 lastTargetDestination = Vector3.zero;

    // Trạng thái bay lượn & độ cao
    internal bool isAirborne = false;
    internal float currentAltitudeOffset = 0.35f;
    internal float targetAltitudeOffset = 0.35f;
    internal float currentBankAngle = 0f;
    internal float currentWorldY = 0f;

    // Năng lực nước / lưỡng cư (tự nhận diện từ clip thực có trên model: Walk + Swim => Amphibious)
    internal AnimalWaterCapability waterCapability = AnimalWaterCapability.LandOnly;
    internal bool isInWater = false;
    internal float waterStateChangedTime = -10f;
    internal string currentAnimationClip = string.Empty;

    internal const float EnterWaterDepth = 0.12f;
    internal const float ExitWaterDepth = 0.05f;
    internal const float LandMaxWaterDepth = 0.08f;
    internal const float WaterStateHoldSeconds = 0.45f;
    internal const float SwimSinkOffset = 0.045f;

    // Cờ bảo vệ ngăn Start() tự ý ghi đè khi đã được cấu hình từ SpeciesData / Code
    private bool isLocomotionExplicitlyConfigured = false;
    private bool isYOffsetExplicitlyConfigured = false;

    // Danh sách phân loại animation
    internal readonly List<string> moveClips = new List<string>();
    internal readonly List<string> idleClips = new List<string>();
    internal string sleepClip = string.Empty;
    internal bool isDormantSleeping = false;
    private GlobalDayNightRuntime subscribedDayNight;

    public static List<AnimalMovementAI> GetActiveAnimals() => ActiveAnimals;
    public bool IsMoving => isMoving;
    public bool IsInWater => isInWater;
    public bool IsDormantSleeping => isDormantSleeping;
    public float SleepAltitude => sleepAltitude;
    public float SleepBobbingAmplitude => sleepAltitude > 0.01f ? sleepBobbingAmplitude : 0f;
    public bool HasSleepClip => !string.IsNullOrEmpty(sleepClip);
    public AnimalWaterCapability WaterCapability => waterCapability;
    public float YOffset => yOffset;
    public AnimalLocomotionType LocomotionType => locomotionType;
    public bool IsAirborne => isAirborne;
    public float FlightAltitude => flightAltitude;
    public FarmAnimalAI FarmAI => farmAI;
    public float PersonalRadius => personalRadius;
    public float GetPersonalRadius() => personalRadius;
    public float WalkSpeed => walkSpeed;
    public float RunSpeed => runSpeed;
    public float SwimSpeed => swimSpeed;
    public float FlySpeed => flySpeed;
    public float SeparationSpeed => separationSpeed;
    public float AltitudeSmoothSpeed => altitudeSmoothSpeed;
    public float FlightBobbingFrequency => flightBobbingFrequency;
    public float FlightBobbingAmplitude => flightBobbingAmplitude;
    public float MaxBankAngle => maxBankAngle;
    public float BankSpeed => bankSpeed;
    public float SafeHexRadius => safeHexRadius;
    public float MaxWanderRadius => maxWanderRadius;
    public float StayInCurrentHexChance => stayInCurrentHexChance;
    public bool PreferCameraFacingGlade => preferCameraFacingGlade;
    public bool TurnBeforeWalking => turnBeforeWalking;
    public float TurnThresholdAngle => turnThresholdAngle;
    public float RotationSpeed => rotationSpeed;
    public float AvoidanceWeight => avoidanceWeight;
    public float MinIdleTime => minIdleTime;
    public float MaxIdleTime => maxIdleTime;
    public float IdleTurnChance => idleTurnChance;
    public float LandChance => landChance;

    /// <summary>
    /// Xóa cache khi có ô lục giác bị thay đổi hoặc biến đổi địa hình
    /// </summary>
    public static void InvalidateObstacleCache(HexCoordinates hex)
    {
        AnimalObstacleScanner.InvalidateObstacleCache(hex);
    }

    /// <summary>
    /// Xóa toàn bộ cache chướng ngại vật (ví dụ khi sinh đảo mới)
    /// </summary>
    public static void ClearAllObstacleCaches()
    {
        AnimalObstacleScanner.ClearAllObstacleCaches();
    }

    /// <summary>
    /// Lấy danh sách chướng ngại vật trong phạm vi xung quanh tọa độ kiểm tra
    /// </summary>
    public void GetNearbyObstacles(Vector3 center, float searchRadius, List<TileObstacle> results)
    {
        AnimalObstacleScanner.GetNearbyObstacles(worldGen, center, searchRadius, results);
    }

    /// <summary>
    /// Cho phép script bên ngoài (như FarmAnimalAI) yêu cầu dừng ngay các hành vi dạo chơi/bước đi
    /// </summary>
    public void InterruptWandering()
    {
        isMoving = false;
    }

    public HexCoordinates CurrentHex => currentHex;

    public bool IsOnHex(HexCoordinates hex)
    {
        return HexMetrics.WorldToHex(transform.position) == hex;
    }

    private PlacedCard residence;
    private Vector3? pendingFleeTarget;
    private float pendingFleeSpeed;
    private IReadOnlyList<HabitatState> habitatSnapshot;
    private HabitatState cachedHabitat;
    private HexCoordinates cachedHome;
    private HexCoordinates cachedCurrent;
    private HexCoordinates ResidenceHex => residence != null ? residence.placedHex : homeHex;
    internal bool HasPendingFlee => pendingFleeTarget.HasValue;

    /// <summary>
    /// Cho thú chạy nhanh/lánh sang ô Biome an toàn (dùng khi người chơi ướm hoặc đặt Building lên ô thú đang đứng).
    /// </summary>
    public void FleeToSafeHex(HexCoordinates safeHex, GameObject safeTileObj, bool isUrgent)
    {
        if (safeTileObj == null || !CanMoveToHex(safeHex)) return;
        Vector3 target = HexMetrics.HexToWorldPosition(safeHex, transform.position.y);
        if (!IsPointTraversable(target)) target = FindNearestTraversablePoint(target, safeHex);
        if (HexMetrics.WorldToHex(target) != safeHex || !IsPointTraversable(target)) return;
        pendingFleeTarget = target;
        pendingFleeSpeed = Mathf.Max(0.4f, runSpeed) * (isUrgent ? 1.85f : 1.15f);
        InterruptWandering();
    }

    internal bool TryConsumeFlee(out Vector3 target, out float speed)
    {
        target = pendingFleeTarget.GetValueOrDefault();
        speed = pendingFleeSpeed;
        bool pending = pendingFleeTarget.HasValue;
        pendingFleeTarget = null;
        return pending && IsPointTraversable(target);
    }

    /// <summary>
    /// Cập nhật tốc độ di chuyển từ AnimalIndividual (hệ thống phẩm cấp / tính cách)
    /// </summary>
    public void SetSpeeds(float walk, float run)
    {
        this.walkSpeed = Mathf.Max(0.1f, walk);
        this.runSpeed = Mathf.Max(0.2f, run);
    }

    /// <summary>
    /// Thiết lập kiểu di chuyển (Đi bộ, Bay lượn) và độ cao bay từ AnimalIndividual / AnimalSpeciesData
    /// </summary>
    public void SetLocomotion(AnimalLocomotionType type, float altitude)
    {
        if (type == AnimalLocomotionType.Flying && !HasFlapAnimation())
        {
            type = AnimalLocomotionType.Ground;
        }

        this.locomotionType = type;
        this.autoDetectFlying = false;
        this.isLocomotionExplicitlyConfigured = true;

        if (locomotionType == AnimalLocomotionType.Flying)
        {
            if (altitude > 0.1f)
            {
                this.flightAltitude = altitude;
            }
            this.isAirborne = true;
            this.targetAltitudeOffset = this.flightAltitude;
            this.currentAltitudeOffset = this.flightAltitude;
            PlayStationaryAnimation();
        }
        else
        {
            this.isAirborne = false;
            this.targetAltitudeOffset = this.yOffset;
            this.currentAltitudeOffset = this.yOffset;
            PlayStationaryAnimation();
        }
    }

    /// <summary>
    /// Gán độ cao Y offset tiếp xúc mặt đất thủ công (cho phép ép buộc 0)
    /// </summary>
    public void SetYOffset(float offset, bool disableAutoDetect = true)
    {
        this.yOffset = offset;
        if (disableAutoDetect)
        {
            this.autoDetectYOffset = false;
        }
        this.isYOffsetExplicitlyConfigured = true;

        if (locomotionType != AnimalLocomotionType.Flying)
        {
            this.targetAltitudeOffset = offset;
            this.currentAltitudeOffset = offset;
        }
    }

    private void OnEnable()
    {
        if (!ActiveAnimals.Contains(this))
        {
            ActiveAnimals.Add(this);
        }
        SubscribeDayNightPhase();
    }

    private void OnDisable()
    {
        ActiveAnimals.Remove(this);
        UnsubscribeDayNightPhase();
    }

    private void SubscribeDayNightPhase()
    {
        if (!Application.isPlaying) return;
        var dayNight = GlobalDayNightRuntime.Instance;
        if (dayNight == null || subscribedDayNight == dayNight) return;
        UnsubscribeDayNightPhase();
        subscribedDayNight = dayNight;
        subscribedDayNight.PhaseChanged += HandleGlobalPhaseChanged;
    }

    private void UnsubscribeDayNightPhase()
    {
        if (subscribedDayNight != null)
        {
            subscribedDayNight.PhaseChanged -= HandleGlobalPhaseChanged;
            subscribedDayNight = null;
        }
    }

    private void HandleGlobalPhaseChanged(DayNightPhase previous, DayNightPhase current, bool manual)
    {
        if (ShouldBeDormantSleeping())
        {
            InterruptWandering();
        }
    }

    /// <summary>
    /// Cấu hình độ cao & biên độ nhấp nhô khi sinh vật Island 5 bước vào pha ngủ Dormant.
    /// </summary>
    public void SetSleepAltitude(float altitude, float bobAmplitude = -1f)
    {
        sleepAltitude = Mathf.Max(0f, altitude);
        if (bobAmplitude >= 0f)
        {
            sleepBobbingAmplitude = bobAmplitude;
        }
        else
        {
            sleepBobbingAmplitude = sleepAltitude > 0.01f ? 0.015f : 0f;
        }
    }

    /// <summary>
    /// Kiểm tra sinh vật có đang nằm trong cụm Biome Island 5 (Solumbra) ở trạng thái trái buổi (Dormant/Sleep) hay không.
    /// Đảm bảo trả về false 100% cho Đảo 1–4.
    /// </summary>
    public bool ShouldBeDormantSleeping()
    {
        var dayNight = subscribedDayNight != null ? subscribedDayNight : GlobalDayNightRuntime.Instance;
        if (dayNight == null) return false;

        BiomeAffinity affinity = BiomeAffinity.None;
        HabitatState hab = GetMyHabitat();
        if (hab != null && hab.affinity != BiomeAffinity.None)
        {
            affinity = hab.affinity;
        }
        else if (worldGen != null && worldGen.MapTiles != null &&
                 worldGen.MapTiles.TryGetValue(ResidenceHex, out GameObject tileObj) && tileObj != null)
        {
            PlacedCard natCard = HexBiomeClusterConnector.GetHabitatCardOnTile(tileObj);
            if (natCard != null && natCard.cardData != null && HabitatRuntimeManager.TryGetActive(out var mgr) && mgr.Catalog != null)
            {
                if (mgr.Catalog.TryGetHabitat(natCard.cardData.EffectiveCardId, out var def) && def != null)
                    affinity = def.affinity;
            }
        }

        if (HabitatDataRules.GetIsland(affinity) != HabitatIsland.Solumbra)
            return false;

        return !HabitatDataRules.IsBiomeActiveForPhase(affinity, dayNight.IsNight);
    }

    internal void PlaySleepAnimation(float fadeLength = 0.35f)
    {
        if (anim == null) return;
        if (string.IsNullOrEmpty(sleepClip))
            sleepClip = AnimalAnimationClassifier.GetSleepClip(anim);

        if (!string.IsNullOrEmpty(sleepClip) && anim.GetClip(sleepClip) != null)
        {
            AnimationState st = anim[sleepClip];
            if (st != null) st.wrapMode = WrapMode.Loop;
            if (!string.Equals(currentAnimationClip, sleepClip, StringComparison.Ordinal) || !anim.IsPlaying(sleepClip))
            {
                anim.CrossFade(sleepClip, fadeLength);
                currentAnimationClip = sleepClip;
            }
            return;
        }

        PlayStationaryAnimation();
    }

    private void Awake()
    {
        EnsureValidCreatureMaterials(gameObject);
        anim = GetComponent<Animation>();
        if (anim == null || anim.GetClipCount() == 0)
        {
            var childAnim = GetComponentInChildren<Animation>(true);
            if (childAnim != null)
            {
                anim = childAnim;
            }
        }
        if (anim != null)
        {
            anim.cullingType = AnimationCullingType.BasedOnRenderers;
        }
        else
        {
            Debug.LogWarning($"[AnimalMovementAI] Không tìm thấy component Animation trên {gameObject.name}");
        }

        var animator = GetComponentInChildren<Animator>(true);
        if (animator != null)
        {
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        }

        farmAI = GetComponent<FarmAnimalAI>();

        bool aquaticFlock = locomotionType == AnimalLocomotionType.Swimming && GetComponent<FlockCompanionAnimator>() != null;
        personalRadius = Mathf.Clamp(personalRadius, 0.15f, aquaticFlock ? 0.42f : 0.22f);
        separationSpeed = Mathf.Clamp(separationSpeed, 1.2f, 2.0f);
        rotationSpeed = Mathf.Clamp(rotationSpeed, 130f, 180f);
        turnThresholdAngle = Mathf.Max(turnThresholdAngle, 55f);
        minIdleTime = Mathf.Clamp(minIdleTime, 1.2f, 2.0f);
        maxIdleTime = Mathf.Clamp(maxIdleTime, 2.2f, 3.5f);
        if (minIdleTime > maxIdleTime) minIdleTime = maxIdleTime * 0.6f;
    }

    private void Start()
    {
        worldGen = FindAnyObjectByType<HexWorldGenerator>();

        if (autoDetectYOffset && !isYOffsetExplicitlyConfigured)
        {
            ComputeAutoYOffset();
        }

        // Phân loại các animation clip có sẵn trong model
        AnimalAnimationClassifier.ClassifyAvailableAnimations(
            anim, moveClips, idleClips,
            ref locomotionType, ref isAirborne, ref targetAltitudeOffset, ref currentAltitudeOffset,
            yOffset, flightAltitude, autoDetectFlying);

        sleepClip = AnimalAnimationClassifier.GetSleepClip(anim);
        SubscribeDayNightPhase();

        // Fallback: Nếu model có animation nhưng tên không khớp quy chuẩn regex, vẫn nạp vào idleClips để luôn luôn chạy animation
        if (anim != null && idleClips.Count == 0 && moveClips.Count == 0)
        {
            if (anim.clip != null)
            {
                idleClips.Add(anim.clip.name);
            }
            else
            {
                foreach (AnimationState state in anim)
                {
                    if (state != null && state.clip != null)
                    {
                        idleClips.Add(state.clip.name);
                        break;
                    }
                }
            }
        }

        if (locomotionType == AnimalLocomotionType.Flying && !HasFlapAnimation())
        {
            locomotionType = AnimalLocomotionType.Ground;
        }
        // Tự động xác định năng lực nước / lưỡng cư dựa trên clip thực tế của model
        bool hasWalk = AnimalAnimationClassifier.HasGroundWalk(moveClips);
        bool hasSwim = AnimalAnimationClassifier.HasSwimAnimation(moveClips);
        if (locomotionType == AnimalLocomotionType.Flying)
        {
            waterCapability = AnimalWaterCapability.LandOnly;
        }
        else if (hasWalk && hasSwim)
        {
            waterCapability = AnimalWaterCapability.Amphibious;
        }
        else if (hasSwim)
        {
            waterCapability = AnimalWaterCapability.AquaticOnly;
        }
        else
        {
            waterCapability = AnimalWaterCapability.LandOnly;
        }

        if (locomotionType == AnimalLocomotionType.Flying)
        {
            isAirborne = true;
            targetAltitudeOffset = flightAltitude;
            currentAltitudeOffset = flightAltitude;
            maxWanderRadius = Mathf.Clamp(maxWanderRadius, 0.40f, 0.60f);

            string flyClip = AnimalAnimationClassifier.GetFlightClip(moveClips, preferHover: true);
            if (anim != null && !string.IsNullOrEmpty(flyClip) && anim.GetClip(flyClip) != null)
            {
                anim.Play(flyClip);
                currentAnimationClip = flyClip;
            }
        }
        else
        {
            isAirborne = false;
            targetAltitudeOffset = yOffset;
            currentAltitudeOffset = yOffset;
            maxWanderRadius = Mathf.Clamp(maxWanderRadius, 0.45f, 0.65f);

            string groundIdle = AnimalAnimationClassifier.GetGroundIdleClip(idleClips, moveClips);
            if (anim != null && !string.IsNullOrEmpty(groundIdle) && anim.GetClip(groundIdle) != null)
            {
                anim.Play(groundIdle);
                currentAnimationClip = groundIdle;
            }
        }

        PlacedCard pc = GetComponentInParent<PlacedCard>();
        if (pc != null && pc.CardType == CardType.Creature) residence = pc;
        if (residence != null)
        {
            currentHex = residence.placedHex;
        }
        else
        {
            currentHex = HexMetrics.WorldToHex(transform.position);
            if (worldGen != null && worldGen.MapTiles != null && !worldGen.MapTiles.ContainsKey(currentHex))
            {
                float bestDistSqr = float.MaxValue;
                HexCoordinates bestHex = currentHex;
                foreach (var kvp in worldGen.MapTiles)
                {
                    if (kvp.Value == null) continue;
                    Vector3 tilePos = kvp.Value.transform.position;
                    float dx = tilePos.x - transform.position.x;
                    float dz = tilePos.z - transform.position.z;
                    float dSqr = dx * dx + dz * dz;
                    if (dSqr < bestDistSqr)
                    {
                        bestDistSqr = dSqr;
                        bestHex = kvp.Key;
                    }
                }
                currentHex = bestHex;
            }
        }
        homeHex = currentHex;

        Vector3 clampedPos = transform.position;
        if (!IsPointTraversable(clampedPos))
        {
            clampedPos = FindNearestTraversablePoint(clampedPos);
        }
        UpdateWaterStateAt(clampedPos, forceImmediate: true);
        currentWorldY = ComputeTargetWorldYAt(clampedPos);
        transform.position = new Vector3(clampedPos.x, currentWorldY, clampedPos.z);
        UpdateCurrentHex();

        AnimalLocomotionRunner.SeparateInitialPosition(this);

        PlayStationaryAnimation();
        StartCoroutine(AnimalLocomotionRunner.BehaviorLoopRoutine(this));
    }

    internal void PlayMoveAnimation(string clipName, float fadeLength = 0.22f)
    {
        if (anim == null || string.IsNullOrEmpty(clipName)) return;
        if (anim.GetClip(clipName) == null) return;
        if (string.Equals(currentAnimationClip, clipName, StringComparison.Ordinal) && anim.IsPlaying(clipName)) return;
        anim.CrossFade(clipName, fadeLength);
        currentAnimationClip = clipName;
    }

    internal void PlayStationaryAnimation()
    {
        if (anim == null) return;

        string targetClip;
        if (locomotionType == AnimalLocomotionType.Flying && isAirborne)
        {
            targetClip = AnimalAnimationClassifier.GetFlightClip(moveClips, preferHover: true);
        }
        else if (isInWater)
        {
            targetClip = AnimalAnimationClassifier.GetWaterIdleClip(idleClips, moveClips);
        }
        else
        {
            targetClip = AnimalAnimationClassifier.GetGroundIdleClip(idleClips, moveClips);
        }

        if (!string.IsNullOrEmpty(targetClip) && anim.GetClip(targetClip) != null)
        {
            if (string.Equals(currentAnimationClip, targetClip, StringComparison.Ordinal) && anim.IsPlaying(targetClip))
                return;
            anim.CrossFade(targetClip, 0.28f);
            currentAnimationClip = targetClip;
        }
    }

    internal void PlayIdleAnimation()
    {
        PlayStationaryAnimation();
    }

    internal void StopMoveAnimation(string activeMoveClip = null)
    {
        if (anim == null) return;

        // Smoothly CrossFade into hover/idle/water-idle clip instead of hard-zeroing move weights
        string targetClip;
        if (locomotionType == AnimalLocomotionType.Flying && isAirborne)
        {
            targetClip = AnimalAnimationClassifier.GetFlightClip(moveClips, preferHover: true);
        }
        else if (isInWater)
        {
            targetClip = AnimalAnimationClassifier.GetWaterIdleClip(idleClips, moveClips);
        }
        else
        {
            targetClip = AnimalAnimationClassifier.GetGroundIdleClip(idleClips, moveClips);
        }

        if (!string.IsNullOrEmpty(targetClip) && anim.GetClip(targetClip) != null)
        {
            if (!string.Equals(currentAnimationClip, targetClip, StringComparison.Ordinal) || !anim.IsPlaying(targetClip))
            {
                anim.CrossFade(targetClip, 0.26f);
                currentAnimationClip = targetClip;
            }
            return;
        }

        PlayStationaryAnimation();
    }

    internal string PickMoveClip(bool isLongDistance = false)
    {
        if (moveClips.Count == 0) return "";

        if (locomotionType == AnimalLocomotionType.Flying)
        {
            if (isAirborne)
            {
                return AnimalAnimationClassifier.GetFlightClip(moveClips, preferHover: false);
            }
            return AnimalAnimationClassifier.GetGroundMoveClip(moveClips, idleClips, isLongDistance);
        }

        if (isInWater)
        {
            string swimClip = AnimalAnimationClassifier.GetSwimClip(moveClips);
            if (!string.IsNullOrEmpty(swimClip)) return swimClip;
        }

        return AnimalAnimationClassifier.GetGroundMoveClip(moveClips, idleClips, isLongDistance);
    }

    private void LateUpdate()
    {
        if (farmAI != null && farmAI.currentState != AnimalState.WanderRandom) return;
        AnimalLocomotionRunner.ResolveOverlaps(this);
    }

    public Vector3 ClampToValidHabitat(Vector3 candidatePos, Vector3 fallbackPos)
    {
        return AnimalLocomotionRunner.ClampToValidHabitat(this, candidatePos, fallbackPos);
    }

    public float GetSurfaceYAt(Vector3 worldPos)
    {
        return AnimalLocomotionRunner.GetSurfaceYAt(this, worldPos);
    }

    public Vector3 PickDestination()
    {
        return AnimalLocomotionRunner.PickDestination(this);
    }

    public void UpdateElevationAndBanking(Vector3 flatPos, Vector3 moveDir)
    {
        AnimalLocomotionRunner.UpdateElevationAndBanking(this, flatPos, moveDir);
    }

    internal void UpdateCurrentHexFromPosition()
    {
        UpdateCurrentHex();
    }

    public HabitatState GetMyHabitat()
    {
        if (!HabitatRuntimeManager.TryGetActive(out var habitatMgr)) return null;
        HexCoordinates anchor = ResidenceHex;
        if (habitatSnapshot != habitatMgr.Habitats || cachedHome != anchor ||
            (residence == null && cachedCurrent != currentHex))
        {
            habitatSnapshot = habitatMgr.Habitats;
            cachedHome = anchor;
            cachedCurrent = currentHex;
            cachedHabitat = habitatMgr.FindHabitatByHex(anchor);
            if (cachedHabitat == null && residence == null && currentHex != anchor)
                cachedHabitat = habitatMgr.FindHabitatByHex(currentHex);
        }
        return cachedHabitat;
    }

    public void GetRoamableHexes(List<HexCoordinates> results)
    {
        results.Clear();
        var hab = GetMyHabitat();
        if (hab != null && (hab.IsFormedBiome || residence != null) && hab.members != null && hab.members.Count > 0)
        {
            for (int i = 0; i < hab.members.Count; i++)
            {
                if (hab.members[i] != null && CanMoveToHex(hab.members[i].hex)) results.Add(hab.members[i].hex);
            }
            return;
        }

        results.Add(residence != null ? ResidenceHex : currentHex);
        if (residence != null) return;
        for (int dir = 0; dir < 6; dir++)
        {
            HexCoordinates nHex = currentHex.GetNeighbor(dir);
            if (CanMoveToHex(nHex)) results.Add(nHex);
        }
    }

    public BiomeSurface GetBiomeSurfaceAt(Vector3 worldPos)
    {
        if (worldGen == null || worldGen.MapTiles == null) return null;
        HexCoordinates hex = HexMetrics.WorldToHex(worldPos);
        if (worldGen.MapTiles.TryGetValue(hex, out GameObject tileObj) && tileObj != null)
        {
            var s = tileObj.GetComponent<HexTileInfo>()?.biomeSurface;
            if (s != null) return s;
        }
        if (worldGen.MapTiles.TryGetValue(currentHex, out GameObject curObj) && curObj != null)
        {
            var s = curObj.GetComponent<HexTileInfo>()?.biomeSurface;
            if (s != null) return s;
        }
        HexCoordinates anchor = ResidenceHex;
        if (anchor != currentHex && worldGen.MapTiles.TryGetValue(anchor, out GameObject homeObj) && homeObj != null)
        {
            var s = homeObj.GetComponent<HexTileInfo>()?.biomeSurface;
            if (s != null) return s;
        }
        return null;
    }

    public bool TrySampleWaterAt(Vector3 worldPos, out float groundY, out float waterY, out float waterDepth)
    {
        groundY = 0f;
        waterY = 0f;
        waterDepth = 0f;
        var surface = GetBiomeSurfaceAt(worldPos);
        if (surface == null) return false;
        return surface.TrySampleSurface(worldPos, out groundY, out waterY, out _, out waterDepth);
    }

    public bool IsPointTraversable(Vector3 worldPos)
    {
        HexCoordinates hex = HexMetrics.WorldToHex(worldPos);
        if (!CanMoveToHex(hex) || AnimalLocomotionRunner.GetBoundaryClearance(this, worldPos, out _) < BoundaryMargin)
            return false;

        if (locomotionType == AnimalLocomotionType.Flying && isAirborne)
            return true;

        if (waterCapability == AnimalWaterCapability.Amphibious)
            return true;

        var surface = GetBiomeSurfaceAt(worldPos);
        bool requiresWater = locomotionType == AnimalLocomotionType.Swimming && waterCapability == AnimalWaterCapability.AquaticOnly;
        if (surface == null || !surface.HasWaterSurface)
            return !requiresWater;

        if (!surface.TrySampleSurface(worldPos, out _, out _, out bool hasWater, out float waterDepth))
            return !requiresWater;

        if (waterCapability == AnimalWaterCapability.LandOnly)
        {
            return !hasWater || waterDepth <= LandMaxWaterDepth;
        }

        // AquaticOnly: stay in water whenever the biome has water
        return hasWater && waterDepth >= 0.06f;
    }

    public bool UpdateWaterStateAt(Vector3 worldPos, bool forceImmediate = false)
    {
        if (locomotionType == AnimalLocomotionType.Flying && isAirborne)
        {
            bool changed = isInWater;
            isInWater = false;
            return changed;
        }

        if (waterCapability == AnimalWaterCapability.LandOnly)
        {
            bool changed = isInWater;
            isInWater = false;
            return changed;
        }

        bool sampled = TrySampleWaterAt(worldPos, out _, out _, out float waterDepth);
        if (!sampled)
        {
            if (isInWater)
            {
                isInWater = false;
                waterStateChangedTime = Time.time;
                return true;
            }
            return false;
        }

        if (waterCapability == AnimalWaterCapability.AquaticOnly)
        {
            bool nextAquatic = waterDepth >= 0.04f;
            if (nextAquatic != isInWater)
            {
                isInWater = nextAquatic;
                waterStateChangedTime = Time.time;
                return true;
            }
            return false;
        }

        // Amphibious (Lotelle, Rivlet): smooth depth hysteresis + minimum hold time to prevent shoreline flicker
        if (!forceImmediate && (Time.time - waterStateChangedTime) < WaterStateHoldSeconds)
            return false;

        if (!isInWater && waterDepth >= EnterWaterDepth)
        {
            isInWater = true;
            waterStateChangedTime = Time.time;
            return true;
        }

        if (isInWater && waterDepth <= ExitWaterDepth)
        {
            isInWater = false;
            waterStateChangedTime = Time.time;
            return true;
        }

        return false;
    }

    public float ComputeTargetWorldYAt(Vector3 flatPos)
    {
        if (locomotionType == AnimalLocomotionType.Flying && (isAirborne || isDormantSleeping))
        {
            return GetSurfaceYAt(flatPos) + currentAltitudeOffset;
        }

        if (TrySampleWaterAt(flatPos, out float groundY, out float waterY, out float waterDepth))
        {
            if (isInWater && waterDepth > 0.02f)
            {
                return waterY + yOffset - SwimSinkOffset;
            }
            return groundY + yOffset;
        }

        return GetSurfaceYAt(flatPos) + currentAltitudeOffset;
    }

    public Vector3 FindNearestTraversablePoint(Vector3 originPos, HexCoordinates? requiredHex = null)
    {
        List<HexCoordinates> hexes = new List<HexCoordinates>();
        GetRoamableHexes(hexes);

        Vector3 best = originPos;
        float bestDistSqr = float.MaxValue;
        bool found = false;

        for (int h = 0; h < hexes.Count; h++)
        {
            if (requiredHex.HasValue && hexes[h] != requiredHex.Value) continue;
            Vector3 center = HexMetrics.HexToWorldPosition(hexes[h], originPos.y);
            // Sample center + 2 concentric rings across each biome hex
            for (int ring = 0; ring < 3; ring++)
            {
                int samples = ring == 0 ? 1 : (ring == 1 ? 6 : 12);
                float r = ring == 0 ? 0f : (ring == 1 ? 0.36f : 0.68f);
                for (int s = 0; s < samples; s++)
                {
                    float a = (s * (360f / samples)) * Mathf.Deg2Rad;
                    Vector3 cand = new Vector3(center.x + Mathf.Cos(a) * r, originPos.y, center.z + Mathf.Sin(a) * r);
                    if (!IsPointTraversable(cand)) continue;
                    float dSqr = (cand - originPos).sqrMagnitude;
                    if (dSqr < bestDistSqr)
                    {
                        bestDistSqr = dSqr;
                        best = cand;
                        found = true;
                    }
                }
            }
        }

        return found ? best : originPos;
    }

    public bool CanMoveToHex(HexCoordinates hex)
    {
        if (worldGen == null || worldGen.MapTiles == null) return hex == currentHex;
        if (!worldGen.MapTiles.TryGetValue(hex, out GameObject tileObj) || tileObj == null) return false;

        // Authoritative path: use the creature's formed HabitatState (works identically for all 3/6/10 Starter & Wet biomes)
        var myHabitat = GetMyHabitat();
        if (myHabitat != null && (myHabitat.IsFormedBiome || residence != null))
        {
            return myHabitat.ContainsHex(hex);
        }

        if (residence != null) return hex == ResidenceHex;

        if (hex == currentHex) return true;

        CardData curHabitat = GetCurrentHabitat();
        if (curHabitat == null) return false;

        PlacedCard nCard = HexBiomeClusterConnector.GetHabitatCardOnTile(tileObj);
        if (nCard != null && nCard.cardData != null)
        {
            if (!HexBiomeClusterConnector.AreNatureCardsMatching(curHabitat, nCard.cardData) &&
                !HexBiomeClusterConnector.AreHabitatsMatching(curHabitat, nCard.cardData))
                return false;

            if (worldGen.MapTiles.TryGetValue(currentHex, out GameObject curTileObj) && curTileObj != null)
            {
                PlacedCard curCard = HexBiomeClusterConnector.GetHabitatCardOnTile(curTileObj);
                if (curCard != null && curCard.clusterId > 0 && nCard.clusterId > 0 && curCard.clusterId != nCard.clusterId)
                {
                    return false;
                }
            }

            return true;
        }

        return false;
    }

    internal float BoundaryMargin => Mathf.Clamp(personalRadius * 0.42f, 0.06f, 0.16f);

    private CardData GetCurrentHabitat()
    {
        if (worldGen == null || worldGen.MapTiles == null) return null;
        if (worldGen.MapTiles.TryGetValue(currentHex, out GameObject curTileObj) && curTileObj != null)
        {
            PlacedCard curCard = HexBiomeClusterConnector.GetHabitatCardOnTile(curTileObj);
            if (curCard != null) return curCard.cardData;
        }
        return null;
    }

    private void UpdateCurrentHex()
    {
        HexCoordinates hex = HexMetrics.WorldToHex(transform.position);
        if (hex != currentHex && CanMoveToHex(hex))
        {
            currentHex = hex;
        }
    }

    public bool HasFlapAnimation()
    {
        if (anim == null) anim = GetComponentInChildren<Animation>();
        return AnimalAnimationClassifier.HasFlapAnimation(anim);
    }

    private void ComputeAutoYOffset()
    {
        SkinnedMeshRenderer smr = GetComponentInChildren<SkinnedMeshRenderer>();
        if (smr != null && smr.sharedMesh != null)
        {
            float localMinY = smr.sharedMesh.bounds.min.y;
            float worldMinY = localMinY * transform.localScale.y;
            if (worldMinY < -0.05f)
            {
                yOffset = Mathf.Abs(worldMinY);
            }
        }
        else
        {
            yOffset = transform.localScale.y * 1.0f;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = (locomotionType == AnimalLocomotionType.Flying) ? Color.cyan : Color.green;
        Vector3 center = transform.position;
        center.y = currentWorldY - currentAltitudeOffset;
        Gizmos.DrawWireSphere(center, maxWanderRadius);

        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, personalRadius);

        Gizmos.color = new Color(1f, 0.25f, 0.15f, 0.85f);
        List<TileObstacle> debugObs = new List<TileObstacle>();
        GetNearbyObstacles(transform.position, 1.8f, debugObs);
        for (int i = 0; i < debugObs.Count; i++)
        {
            TileObstacle obs = debugObs[i];
            Vector3 obsCenter = obs.worldPos;
            obsCenter.y = transform.position.y;
            Gizmos.DrawWireSphere(obsCenter, obs.radius);
            Gizmos.DrawWireSphere(obsCenter, obs.radius + PropObstacleBodyRadius);
        }

        if (locomotionType == AnimalLocomotionType.Flying)
        {
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.4f);
            Gizmos.DrawWireCube(new Vector3(center.x, center.y + flightAltitude, center.z), new Vector3(maxWanderRadius * 2f, 0.15f, maxWanderRadius * 2f));
        }

        if (lastTargetDestination != Vector3.zero)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawLine(transform.position, lastTargetDestination);
            Gizmos.DrawWireSphere(lastTargetDestination, 0.08f);
        }
    }

    /// <summary>
    /// Đảm bảo tất cả Material và Shader trên mô hình linh thú luôn hợp lệ trong URP,
    /// tránh lỗi shader hỏng hoặc Built-in Standard shader gây tím / hồng (Magenta #FF00FF).
    /// </summary>
    public static void EnsureValidCreatureMaterials(GameObject go)
    {
        if (go == null) return;

        var renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0) return;

        Shader urpLitShader = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLitShader == null) urpLitShader = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (urpLitShader == null) urpLitShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (urpLitShader == null) urpLitShader = Shader.Find("Sprites/Default");

        foreach (var rend in renderers)
        {
            if (rend == null) continue;

            var sharedMats = rend.sharedMaterials;
            bool modified = false;

            for (int i = 0; i < sharedMats.Length; i++)
            {
                Material m = sharedMats[i];
                if (m == null) continue;

                bool isBroken = m.shader == null 
                    || !m.shader.isSupported 
                    || m.shader.name == "Hidden/InternalErrorShader" 
                    || m.shader.name == "Standard"
                    || m.shader.name.StartsWith("Legacy Shaders/");

                if (isBroken && urpLitShader != null)
                {
                    Texture tex = m.mainTexture;
                    if (tex == null && m.HasProperty("_BaseMap")) tex = m.GetTexture("_BaseMap");
                    if (tex == null && m.HasProperty("_MainTex")) tex = m.GetTexture("_MainTex");

                    Color baseCol = Color.white;
                    if (m.HasProperty("_BaseColor")) baseCol = m.GetColor("_BaseColor");
                    else if (m.HasProperty("_Color")) baseCol = m.GetColor("_Color");
                    if (baseCol.a <= 0.01f) baseCol = Color.white;

                    Material fixedMat = new Material(urpLitShader);
                    fixedMat.name = $"{m.name}_URP_Fixed";
                    if (tex != null)
                    {
                        if (fixedMat.HasProperty("_BaseMap")) fixedMat.SetTexture("_BaseMap", tex);
                        if (fixedMat.HasProperty("_MainTex")) fixedMat.SetTexture("_MainTex", tex);
                        fixedMat.mainTexture = tex;
                    }
                    if (fixedMat.HasProperty("_BaseColor")) fixedMat.SetColor("_BaseColor", baseCol);
                    if (fixedMat.HasProperty("_Color")) fixedMat.SetColor("_Color", baseCol);

                    sharedMats[i] = fixedMat;
                    modified = true;
                }
            }

            if (modified)
            {
                rend.sharedMaterials = sharedMats;
            }
        }
    }
}
