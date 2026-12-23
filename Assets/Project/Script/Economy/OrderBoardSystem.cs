using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using LumiWorld.Acs.TimeSystem;

/// <summary>
/// Bảng Đơn Hàng: các ô đơn của khách NPC. Người chơi giao tài nguyên trong kho để nhận Coins.
/// - Ô đầu tiên luôn là đơn cơ bản (mẫu có isBaseline) và không bỏ được, nên lúc nào cũng có đơn để làm.
/// - Đơn chỉ yêu cầu loại tài nguyên người chơi làm ra được (có cụm biome đang có thú),
///   hoặc loại kho đã có đủ cho số lượng cao nhất của đơn. Nhờ vậy đơn cơ bản không bao giờ kẹt ở mức không giao được.
/// - Giao đơn: trừ kho và cộng Coins cùng lúc (đủ hết mới trừ), rồi ô đó có ngay đơn mới.
/// - Bỏ đơn: miễn phí, ô trống có đơn mới sau refillSeconds (mặc định 3 phút, tính cả lúc tắt game).
/// - Pause thủ công giữ thời gian chờ; mất focus không dừng timer. Save vẫn dùng deadline ISO cũ.
/// Đơn đang mở và giờ có đơn mới được lưu cùng ví và kho trong EconomySaveData.
/// Mẫu đơn là các asset OrderTemplate trong thư mục Resources (Assets/Data/Resources/Orders).
/// </summary>
public class OrderBoardSystem : MonoBehaviour
{
    private static OrderBoardSystem _instance;
    private static bool _isQuitting = false;

    public static bool HasInstance => _instance != null && !_isQuitting;

    public static OrderBoardSystem Instance
    {
        get
        {
            if (_isQuitting) return null;

            if (_instance == null)
            {
                _instance = FindAnyObjectByType<OrderBoardSystem>();
                if (_instance == null)
                {
                    if (!Application.isPlaying || _isQuitting)
                        return null;

                    GameObject go = new GameObject("OrderBoardSystem");
                    _instance = go.AddComponent<OrderBoardSystem>();
                    DontDestroyOnLoad(go);
                }
            }
            return _instance;
        }
    }

    /// <summary>
    /// Ô của đơn cơ bản: luôn lấy mẫu có isBaseline và không bỏ được.
    /// </summary>
    public const int BaselineSlot = 0;

    /// <summary>Giá Gem mở vĩnh viễn ô đơn hàng thứ 4.</summary>
    public const int UnlockSlot4GemCost = 200;

    [Tooltip("Số ô đơn trên bảng (game_config orderSlots)")]
    [Min(1)]
    [SerializeField] private int slotCount = 3;

    [Tooltip("Ô vừa bị bỏ đơn có đơn mới sau bao nhiêu giây (game_config orderRefillSeconds)")]
    [Min(0f)]
    [SerializeField] private float refillSeconds = 180f;

    private readonly List<OrderTemplate> templates = new List<OrderTemplate>();
    private readonly Dictionary<string, OrderTemplate> templatesById = new Dictionary<string, OrderTemplate>();
    private readonly HashSet<int> slotsWaitingForResources = new HashSet<int>();
    private readonly List<string> recentTemplateIds = new List<string>();
    private readonly HashSet<string> lastOrderResourceIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private const int RecentTemplateHistoryLimit = 4;
    private List<ActiveOrder> orders;
    private List<OrderSlotRefill> refills;
    private GameTimeRuntime timeRuntime;
    private TimerService refillTimers;
    private TimerService pollTimer;
    private EconomySaveSystem saveSystem;

    public bool IsSlot4Unlocked => saveSystem != null && saveSystem.Progress != null && saveSystem.Progress.unlockedOrderSlot4;
    public int SlotCount => IsSlot4Unlocked ? Mathf.Max(slotCount, 4) : slotCount;
    public int MaxSlotCount => Mathf.Max(slotCount, 4);
    public float RefillSeconds => refillSeconds;

    /// <summary>
    /// Bắn ra mỗi khi bảng đổi: có đơn mới, vừa giao đơn hoặc vừa bỏ đơn.
    /// </summary>
    public event Action OnBoardChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        _instance = null;
        _isQuitting = false;
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(this);
            return;
        }

        _instance = this;
        _isQuitting = false;
        DontDestroyOnLoad(gameObject);
        timeRuntime = GameTimeRuntime.Instance;
        refillTimers = new TimerService(timeRuntime.Clock);
        pollTimer = new TimerService(timeRuntime.Clock);
        pollTimer.StartInterval("poll", 1);
        LoadTemplates();

        // Sửa thẳng danh sách trong bản lưu, giống cách ví và kho cập nhật EconomySaveData
        saveSystem = EconomySaveSystem.Instance;
        orders = saveSystem.OpenOrders;
        refills = saveSystem.OrderRefills;
        DropInvalidSavedOrders();
        RestoreRefillTimers();
        saveSystem.PreparingSave += CaptureRefillDeadlines;
        timeRuntime.PauseChanged += HandleGameplayPause;
    }

    private void Start()
    {
        FillEmptySlots();
    }

    private void Update()
    {
        // Mỗi giây xem lại các ô trống: hết giờ chờ, hoặc người chơi vừa làm ra loại tài nguyên mới
        if (timeRuntime.IsPaused) return;
        if (pollTimer.TryConsumeSignals("poll", out _)) FillEmptySlots();
    }

    private void OnApplicationQuit()
    {
        _isQuitting = true;
    }

    private void OnDestroy()
    {
        // Preserve remaining wait when the scene is unloaded during a manual pause.
        if (saveSystem != null)
        {
            CaptureRefillDeadlines();
            saveSystem.MarkDirty();
            saveSystem.PreparingSave -= CaptureRefillDeadlines;
        }
        if (timeRuntime != null) timeRuntime.PauseChanged -= HandleGameplayPause;
        if (_instance == this) _instance = null;
    }

    // =========================================================
    // ĐỌC TRẠNG THÁI BẢNG
    // =========================================================

    /// <summary>
    /// Đơn đang nằm ở ô slot, hoặc null khi ô trống.
    /// </summary>
    public ActiveOrder GetOrder(int slot)
    {
        foreach (ActiveOrder order in orders)
        {
            if (order.slot == slot) return order;
        }
        return null;
    }

    /// <summary>
    /// Mẫu đơn theo templateId (để lấy tên và ảnh khách), hoặc null nếu mẫu đã bị xóa.
    /// </summary>
    public OrderTemplate FindTemplate(string templateId)
    {
        if (string.IsNullOrEmpty(templateId)) return null;
        return templatesById.TryGetValue(templateId, out OrderTemplate template) ? template : null;
    }

    /// <summary>
    /// Kho có đủ hàng cho đơn ở ô slot chưa.
    /// </summary>
    public bool CanFulfill(int slot)
    {
        ActiveOrder order = GetOrder(slot);
        return order != null && ResourceInventory.Instance.HasAll(order.requirements);
    }

    /// <summary>
    /// Số đơn đang đủ hàng để giao ngay.
    /// </summary>
    public int CountFulfillable()
    {
        int count = 0;
        foreach (ActiveOrder order in orders)
        {
            if (ResourceInventory.Instance.HasAll(order.requirements)) count++;
        }
        return count;
    }

    /// <summary>
    /// Thời gian còn lại tới khi ô trống (vừa bị bỏ đơn) có đơn mới, TimeSpan.Zero nếu không phải chờ.
    /// </summary>
    public TimeSpan GetTimeUntilRefill(int slot)
    {
        string id = RefillId(slot);
        return refillTimers != null && refillTimers.Contains(id)
            ? TimeSpan.FromSeconds(refillTimers.Read(id).remainingSeconds) : TimeSpan.Zero;
    }

    /// <summary>
    /// Ô trống đã hết giờ chờ nhưng chưa có mẫu đơn nào hợp với loại tài nguyên người chơi đang làm ra.
    /// </summary>
    public bool IsWaitingForResources(int slot)
    {
        return slotsWaitingForResources.Contains(slot);
    }

    // =========================================================
    // GIAO ĐƠN VÀ BỎ ĐƠN
    // =========================================================

    /// <summary>
    /// Giao đơn ở ô slot: trừ đủ hàng trong kho và cộng thưởng Coins cùng lúc, rồi ô đó có ngay đơn mới.
    /// Thiếu dù chỉ một loại thì không trừ gì và trả về false.
    /// </summary>
    public bool TryFulfill(int slot)
    {
        if (timeRuntime.IsPaused) return false;
        ActiveOrder order = GetOrder(slot);
        if (order == null) return false;

        // Trừ kho và cộng Coins trong cùng một frame, nên chúng luôn được lưu cùng nhau
        if (!ResourceInventory.Instance.TryRemoveAll(order.requirements)) return false;

        // Mục 5: Thưởng thêm Coins từ Bảng Đơn Hàng nếu đảo có nuôi thú lai (Good +5%, Epic +15%, Legendary +30%)
        List<LumiWorld.Acs.HabitatResident> allResidents = null;
        if (LumiWorld.Acs.HabitatRuntimeManager.TryGetActive(out var habitatManager) && habitatManager.Habitats != null)
        {
            allResidents = new List<LumiWorld.Acs.HabitatResident>();
            foreach (var h in habitatManager.Habitats)
            {
                if (h?.residents != null) allResidents.AddRange(h.residents);
            }
        }
        double bonusMult = LumiWorld.Acs.HybridCreatureTraitService.CalculateOrderCoinBonusMultiplier(allResidents);
        int baseReward = order.rewardCoins;
        int totalReward = Mathf.RoundToInt((float)(baseReward * bonusMult));
        int bonusCoins = totalReward - baseReward;

        CurrencyWallet.Instance.Add(totalReward, CoinReason.OrderReward);

        RecordRecentOrder(order);
        orders.Remove(order);
        if (bonusCoins > 0)
        {
            Debug.Log($"<color=#38BDF8>📋 [LumiWorld Đơn hàng] Đã giao {Describe(order)} cho {CustomerName(order)}, nhận {totalReward} Coins (gồm +{bonusCoins} Coins Hybrid Order Bonus).</color>");
        }
        else
        {
            Debug.Log($"<color=#38BDF8>📋 [LumiWorld Đơn hàng] Đã giao {Describe(order)} cho {CustomerName(order)}, nhận {order.rewardCoins} Coins.</color>");
        }

        TryCreateOrder(slot, GetProducingResourceIds());
        NotifyChanged();
        return true;
    }

    /// <summary>
    /// Bỏ đơn ở ô slot (miễn phí). Ô trống có đơn mới sau refillSeconds.
    /// </summary>
    public bool Discard(int slot)
    {
        if (timeRuntime.IsPaused || slot == BaselineSlot) return false;

        ActiveOrder order = GetOrder(slot);
        if (order == null) return false;

        RecordRecentOrder(order);
        orders.Remove(order);
        SetRefillWait(slot);
        Debug.Log($"<color=#38BDF8>📋 [LumiWorld Đơn hàng] Đã bỏ đơn {Describe(order)} của {CustomerName(order)}. Ô {slot + 1} có đơn mới sau {refillSeconds:0} giây.</color>");

        NotifyChanged();
        return true;
    }

    /// <summary>
    /// Mở khóa vĩnh viễn ô đơn hàng thứ 4 bằng 200 Gem.
    /// </summary>
    public void UnlockSlot4WithGems(Action<bool, string> done = null)
    {
        if (IsSlot4Unlocked)
        {
            done?.Invoke(true, null);
            return;
        }
        if (WorldLaunch.IsVisit)
        {
            done?.Invoke(false, "Cannot unlock order slots while visiting another island.");
            return;
        }
        if (!GemWallet.CanAfford(UnlockSlot4GemCost))
        {
            done?.Invoke(false, $"Need {UnlockSlot4GemCost} Gems to unlock the 4th order slot.");
            return;
        }

        GemWallet.Spend(UnlockSlot4GemCost, "order_slot_expand", (ok, err) =>
        {
            if (!ok)
            {
                done?.Invoke(false, string.IsNullOrEmpty(err) ? "Gem payment failed." : err);
                return;
            }

            if (saveSystem == null) saveSystem = EconomySaveSystem.Instance;
            if (saveSystem != null && saveSystem.Progress != null)
            {
                saveSystem.Progress.unlockedOrderSlot4 = true;
                saveSystem.MarkDirty();
                saveSystem.SaveNow();
            }

            FillEmptySlots();
            OnBoardChanged?.Invoke();
            done?.Invoke(true, null);
        });
    }

    // =========================================================
    // SINH ĐƠN MỚI
    // =========================================================

    private void FillEmptySlots()
    {
        // Đảo đang xem của người khác: không sinh đơn hàng theo sản lượng của đảo đó
        if (orders == null || timeRuntime.IsPaused || WorldLaunch.IsVisit) return;

        HashSet<string> producing = null;
        bool changed = false;
        int activeSlots = SlotCount;
        for (int slot = 0; slot < activeSlots; slot++)
        {
            if (GetOrder(slot) != null || GetTimeUntilRefill(slot) > TimeSpan.Zero) continue;

            if (producing == null) producing = GetProducingResourceIds();
            if (TryCreateOrder(slot, producing)) changed = true;
        }

        if (changed) NotifyChanged();
    }

    private bool TryCreateOrder(int slot, HashSet<string> producing)
    {
        OrderTemplate template = PickTemplate(slot, producing);
        if (template == null)
        {
            slotsWaitingForResources.Add(slot);
            return false;
        }

        ActiveOrder order = new ActiveOrder
        {
            orderId = Guid.NewGuid().ToString("N"),
            templateId = template.templateId,
            slot = slot,
            createdAtUtc = UtcDeadline.Format(timeRuntime.Clock.Read().UtcSeconds)
        };

        // Chốt số lượng trong khoảng của mẫu; thưởng = tổng (số lượng × baseValue) × hệ số
        int baseValueTotal = 0;
        foreach (OrderRequirement requirement in template.requirements)
        {
            if (requirement == null || requirement.resource == null) continue;

            int min = Mathf.Max(1, requirement.minAmount);
            int amount = UnityEngine.Random.Range(min, Mathf.Max(min, requirement.maxAmount) + 1);
            AddRequirement(order.requirements, requirement.resource.resourceID, amount);
            baseValueTotal += amount * Mathf.Max(0, requirement.resource.baseValue);
        }

        // Làm tròn .5 lên (Mathf.RoundToInt làm tròn 82,5 thành 82)
        float coinBonusMult = 1f;
        if (LumiWorld.Acs.HybridAuraResolver.TryGetActive(out var orderAura))
        {
            orderAura.GetActiveOrderBonuses(out _, out float starterCoinBonus, out _);
            if (starterCoinBonus > 0f && ContainsStarterOrderResource(template))
            {
                coinBonusMult += starterCoinBonus;
            }
        }
        order.rewardCoins = Mathf.Max(1, Mathf.FloorToInt(baseValueTotal * template.rewardMultiplier * coinBonusMult + 0.5f));
        orders.Add(order);
        refills.RemoveAll(refill => refill.slot == slot);
        refillTimers.Cancel(RefillId(slot));
        slotsWaitingForResources.Remove(slot);

        Debug.Log($"<color=#38BDF8>📋 [LumiWorld Đơn hàng] Ô {slot + 1}: {CustomerName(order)} cần {Describe(order)}, thưởng {order.rewardCoins} Coins.</color>");
        return true;
    }

    private void RecordRecentOrder(ActiveOrder order)
    {
        if (order == null) return;
        if (!string.IsNullOrEmpty(order.templateId))
        {
            recentTemplateIds.Remove(order.templateId);
            recentTemplateIds.Add(order.templateId);
            if (recentTemplateIds.Count > RecentTemplateHistoryLimit)
            {
                recentTemplateIds.RemoveAt(0);
            }
        }
        lastOrderResourceIds.Clear();
        if (order.requirements != null)
        {
            foreach (var req in order.requirements)
            {
                if (req != null && !string.IsNullOrEmpty(req.resourceId))
                    lastOrderResourceIds.Add(req.resourceId);
            }
        }
    }

    private OrderTemplate PickTemplate(int slot, HashSet<string> producing)
    {
        bool isBaselineSlot = slot == BaselineSlot;
        bool requireAllProducing = isBaselineSlot || !HasDoableOrderOnBoard(producing, slot);
        List<OrderTemplate> candidates = new List<OrderTemplate>();
        List<OrderTemplate> notOnBoard = new List<OrderTemplate>();
        HashSet<string> usedBiomes = GetActivePrimaryBiomes(slot);
        HashSet<string> activeResources = GetActiveBoardResources(slot);

        foreach (OrderTemplate template in templates)
        {
            if (isBaselineSlot && !template.isBaseline) continue;
            if (!CanMake(template, producing, requireAllProducing)) continue;

            candidates.Add(template);
            if (!IsOnBoard(template.templateId))
            {
                notOnBoard.Add(template);
            }
        }

        // Nếu Slot 1 không tìm được mẫu isBaseline khớp producing, fallback sang bất kỳ mẫu Easy nào 100% làm được
        if (candidates.Count == 0 && isBaselineSlot)
        {
            foreach (OrderTemplate template in templates)
            {
                if (template.EffectiveDifficulty != OrderDifficulty.Easy) continue;
                if (!CanMake(template, producing, requireAllProducing: true)) continue;
                candidates.Add(template);
                if (!IsOnBoard(template.templateId)) notOnBoard.Add(template);
            }
        }

        // Nếu đã có ít nhất 1 đơn đảm bảo trên bảng, không để Ô 2/3/4 bị lặp lại đúng mẫu đang có trên bảng
        // chỉ vì người chơi mới sản xuất 1 loại tài nguyên: mở rộng sang các mẫu khác cùng đảo đã mở.
        if (!requireAllProducing && notOnBoard.Count == 0 && producing != null && producing.Count > 0)
        {
            foreach (OrderTemplate template in templates)
            {
                if (IsOnBoard(template.templateId)) continue;
                if (!CanMake(template, producing, requireAllProducing: false, allowStretchWithoutReady: true)) continue;
                notOnBoard.Add(template);
                candidates.Add(template);
            }
        }

        List<OrderTemplate> pool = notOnBoard.Count > 0 ? notOnBoard : candidates;
        if (pool.Count == 0) return null;

        float vipWeightBonus = 0f;
        if (!isBaselineSlot && LumiWorld.Acs.HybridAuraResolver.TryGetActive(out var aura))
        {
            aura.GetActiveOrderBonuses(out vipWeightBonus, out _, out _);
        }

        // Bảng tỉ lệ bậc độ khó theo tiến trình Harmony (Ô 1 Baseline luôn là Easy)
        OrderDifficulty targetDifficulty = isBaselineSlot
            ? OrderDifficulty.Easy
            : RollTargetDifficulty(pool, vipWeightBonus);

        List<OrderTemplate> diffPool = pool.FindAll(t => t.EffectiveDifficulty == targetDifficulty);
        if (diffPool.Count > 0)
        {
            pool = diffPool;
        }

        // Chống lặp 2 lớp + đa dạng biome
        float totalWeight = 0f;
        float[] weights = new float[pool.Count];
        for (int i = 0; i < pool.Count; i++)
        {
            OrderTemplate t = pool[i];
            float w = 1f;

            if (recentTemplateIds.Contains(t.templateId))
            {
                w *= 0.1f;
            }

            string biome = GetPrimaryBiome(t);
            if (!string.IsNullOrEmpty(biome) && !usedBiomes.Contains(biome))
            {
                w *= 1.8f;
            }

            if (t.requirements != null)
            {
                foreach (var req in t.requirements)
                {
                    string rid = req?.resource?.resourceID;
                    if (string.IsNullOrEmpty(rid)) continue;
                    if (activeResources.Contains(rid) || lastOrderResourceIds.Contains(rid))
                    {
                        w *= 0.25f;
                    }
                }
            }

            if (t.EffectiveDifficulty == OrderDifficulty.Vip && vipWeightBonus > 0f)
            {
                w *= (1f + vipWeightBonus * 2f);
            }

            weights[i] = Mathf.Max(0.01f, w);
            totalWeight += weights[i];
        }

        float roll = UnityEngine.Random.Range(0f, totalWeight);
        float cursor = 0f;
        for (int i = 0; i < pool.Count; i++)
        {
            cursor += weights[i];
            if (roll <= cursor) return pool[i];
        }

        return pool[pool.Count - 1];
    }

    private static OrderDifficulty RollTargetDifficulty(List<OrderTemplate> availablePool, float vipWeightBonus)
    {
        int score = ScoreManager.Instance != null ? ScoreManager.Instance.CurrentScore : 0;
        float wEasy, wMed, wHard, wVip;
        if (score < 45)
        {
            wEasy = 0.55f; wMed = 0.35f; wHard = 0.10f; wVip = 0f;
        }
        else if (score <= 110)
        {
            wEasy = 0.25f; wMed = 0.45f; wHard = 0.25f; wVip = 0.05f;
        }
        else
        {
            wEasy = 0.15f; wMed = 0.35f; wHard = 0.35f; wVip = 0.15f;
        }

        if (vipWeightBonus > 0f && wVip > 0f)
        {
            wVip *= (1f + vipWeightBonus);
        }

        bool hasEasy = availablePool.Exists(t => t.EffectiveDifficulty == OrderDifficulty.Easy);
        bool hasMed = availablePool.Exists(t => t.EffectiveDifficulty == OrderDifficulty.Medium);
        bool hasHard = availablePool.Exists(t => t.EffectiveDifficulty == OrderDifficulty.Hard);
        bool hasVip = availablePool.Exists(t => t.EffectiveDifficulty == OrderDifficulty.Vip);

        if (!hasEasy) wEasy = 0f;
        if (!hasMed) wMed = 0f;
        if (!hasHard) wHard = 0f;
        if (!hasVip) wVip = 0f;

        float sum = wEasy + wMed + wHard + wVip;
        if (sum <= 0f) return availablePool[0].EffectiveDifficulty;

        float roll = UnityEngine.Random.Range(0f, sum);
        if (roll < wEasy) return OrderDifficulty.Easy;
        roll -= wEasy;
        if (roll < wMed) return OrderDifficulty.Medium;
        roll -= wMed;
        if (roll < wHard) return OrderDifficulty.Hard;
        return OrderDifficulty.Vip;
    }

    private HashSet<string> GetActiveBoardResources(int excludeSlot)
    {
        var res = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (ActiveOrder order in orders)
        {
            if (order == null || order.slot == excludeSlot || order.requirements == null) continue;
            foreach (var req in order.requirements)
            {
                if (req != null && !string.IsNullOrEmpty(req.resourceId))
                    res.Add(req.resourceId);
            }
        }
        return res;
    }

    private static bool ContainsStarterOrderResource(OrderTemplate template)
    {
        if (template == null || template.requirements == null) return false;
        for (int i = 0; i < template.requirements.Count; i++)
        {
            var req = template.requirements[i];
            string id = req?.resource?.resourceID;
            if (string.IsNullOrEmpty(id)) continue;
            string low = id.ToLowerInvariant();
            if (low.Contains("leafwood") || low.Contains("bloomfield") || low.Contains("windheath") ||
                low.Contains("plain.wheat") || low.Contains("gale_blossom_pollen") ||
                low.Contains("sylvan_essence") || low.Contains("prism_feather") ||
                low.Contains("gilded_blossom_tart") || low.Contains("sylvan_elixir") ||
                low.Contains("prismatic_parchment"))
            {
                return true;
            }
        }
        return false;
    }

    private HashSet<string> GetActivePrimaryBiomes(int excludeSlot)
    {
        var biomes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (ActiveOrder order in orders)
        {
            if (order == null || order.slot == excludeSlot) continue;
            string biome = GetPrimaryBiome(FindTemplate(order.templateId));
            if (string.IsNullOrEmpty(biome) && order.requirements != null && order.requirements.Count > 0)
            {
                biome = ExtractResourceBiome(order.requirements[0].resourceId);
            }
            if (!string.IsNullOrEmpty(biome)) biomes.Add(biome);
        }
        return biomes;
    }

    private static string GetPrimaryBiome(OrderTemplate template)
    {
        if (template?.requirements == null) return string.Empty;
        foreach (OrderRequirement req in template.requirements)
        {
            if (req?.resource == null) continue;
            string biome = ExtractResourceBiome(req.resource.resourceID);
            if (!string.IsNullOrEmpty(biome)) return biome;
        }
        return string.Empty;
    }

    private static string ExtractResourceBiome(string resourceId)
    {
        if (string.IsNullOrEmpty(resourceId)) return string.Empty;
        const string prefix = "resource.";
        if (!resourceId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return string.Empty;
        int dot = resourceId.IndexOf('.', prefix.Length);
        return dot > prefix.Length ? resourceId.Substring(prefix.Length, dot - prefix.Length) : string.Empty;
    }

    private bool IsOnBoard(string templateId)
    {
        foreach (ActiveOrder order in orders)
        {
            if (order.templateId == templateId) return true;
        }
        return false;
    }

    /// <summary>
    /// Kiểm tra xem trên bảng (ngoại trừ excludeSlot) đã có ít nhất 1 đơn hàng mà
    /// 100% nguyên liệu đều đang được sản xuất hoặc đã đủ trong kho hay chưa.
    /// </summary>
    private bool HasDoableOrderOnBoard(HashSet<string> producing, int excludeSlot)
    {
        ResourceInventory inventory = ResourceInventory.Instance;
        foreach (ActiveOrder order in orders)
        {
            if (order == null || order.slot == excludeSlot || order.requirements == null || order.requirements.Count == 0)
                continue;

            bool allReady = true;
            foreach (ResourceStack req in order.requirements)
            {
                if (req == null || string.IsNullOrEmpty(req.resourceId)) continue;
                bool inProd = producing != null && producing.Contains(req.resourceId);
                bool inInv = inventory != null && inventory.GetAmount(req.resourceId) >= req.amount;
                if (!inProd && !inInv)
                {
                    allReady = false;
                    break;
                }
            }
            if (allReady) return true;
        }
        return false;
    }

    /// <summary>
    /// Ô đảm bảo (requireAllProducing = true): mọi loại trong đơn phải đang làm ra hoặc đủ trong kho.
    /// Ô mở rộng (requireAllProducing = false): chỉ cần thuộc đảo đã mở và có ít nhất 1 món đang làm ra/có sẵn.
    /// </summary>
    private static bool CanMake(OrderTemplate template, HashSet<string> producing, bool requireAllProducing = true, bool allowStretchWithoutReady = false)
    {
        if (!IsTemplateUnlockedForIslands(template))
        {
            return false;
        }

        if (template.minScoreRequired > 0 && ScoreManager.Instance != null &&
            ScoreManager.Instance.CurrentScore < template.minScoreRequired)
        {
            return false;
        }

        ResourceInventory inventory = ResourceInventory.Instance;
        bool anyReady = false;
        foreach (OrderRequirement requirement in template.requirements)
        {
            if (requirement == null || requirement.resource == null) continue;

            string resourceId = requirement.resource.resourceID;
            bool ready = (producing != null && producing.Contains(resourceId)) ||
                (inventory != null && inventory.GetAmount(resourceId) >= GetMaxAmount(template, resourceId));
            if (ready)
            {
                anyReady = true;
            }
            else if (requireAllProducing)
            {
                return false;
            }
        }
        return requireAllProducing ? anyReady : (anyReady || allowStretchWithoutReady);
    }

    private static bool IsTemplateUnlockedForIslands(OrderTemplate template)
    {
        if (template == null || template.requirements == null) return false;
        var islands = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
        if (islands == null) return true;

        foreach (OrderRequirement requirement in template.requirements)
        {
            if (requirement == null || requirement.resource == null) continue;
            string requiredIsland = GetRequiredIslandForResource(requirement.resource.resourceID);
            if (!string.IsNullOrEmpty(requiredIsland) && requiredIsland != "starter" && !islands.IsUnlocked(requiredIsland))
            {
                return false;
            }
        }
        return true;
    }

    private static string GetRequiredIslandForResource(string resourceId)
    {
        string biome = ExtractResourceBiome(resourceId);
        if (string.IsNullOrEmpty(biome)) return string.Empty;
        switch (biome.ToLowerInvariant())
        {
            case "lilywater":
            case "reedmarsh":
            case "rainleaf":
            case "streamstone":
                return "wet";
            case "ember":
            case "oasis":
            case "savannah":
            case "sundunes":
                return "desert";
            case "leafwood":
            case "bloomfield":
            case "windheath":
                return "starter";
            default:
                return string.Empty;
        }
    }

    private static int GetMaxAmount(OrderTemplate template, string resourceId)
    {
        // Cộng mọi dòng cùng loại, vì lúc tạo đơn chúng được gộp thành một dòng
        int total = 0;
        foreach (OrderRequirement requirement in template.requirements)
        {
            if (requirement == null || requirement.resource == null || requirement.resource.resourceID != resourceId) continue;
            total += Mathf.Max(Mathf.Max(1, requirement.minAmount), requirement.maxAmount);
        }
        return total;
    }

    /// <summary>
    /// Loại tài nguyên người chơi đang làm ra: có cụm biome/habitat đang có thú sản xuất.
    /// </summary>
    private static HashSet<string> GetProducingResourceIds()
    {
        HashSet<string> ids = new HashSet<string>();

        // 1. Hệ thống sản xuất chuẩn GDD (ResourceProductionRuntime)
        var production = UnityEngine.Object.FindAnyObjectByType<LumiWorld.Acs.ResourceProductionRuntime>();
        if (production != null && production.States != null)
        {
            foreach (var state in production.States)
            {
                if (state?.rates == null) continue;
                foreach (var rate in state.rates)
                {
                    if (rate != null && !string.IsNullOrEmpty(rate.resourceId) && rate.unitsPerMinute > 0)
                    {
                        ids.Add(rate.resourceId);
                    }
                }
            }
        }

        // 2. Dự phòng: Kiểm tra HabitatRuntimeManager trực tiếp nếu chưa settle rates
        if (ids.Count == 0 && LumiWorld.Acs.HabitatRuntimeManager.TryGetActive(out var habitatManager) && habitatManager.Habitats != null)
        {
            foreach (var habitat in habitatManager.Habitats)
            {
                if (habitat == null || habitat.residents == null || habitat.residents.Count == 0) continue;
                if (habitat.slots == null) continue;
                foreach (var slot in habitat.slots)
                {
                    if (slot != null && !string.IsNullOrEmpty(slot.selectedResourceId))
                    {
                        ids.Add(slot.selectedResourceId);
                    }
                }
            }
        }

        // 3. Dự phòng: Thú riêng lẻ trên ô đất (tự đọc Terrain PlacedCard trên cùng ô đất)
        if (ids.Count == 0)
        {
            var animals = UnityEngine.Object.FindObjectsByType<AnimalIndividual>(FindObjectsInactive.Exclude);
            if (animals != null)
            {
                foreach (var animal in animals)
                {
                    if (animal == null) continue;
                    Transform tileRoot = animal.transform.parent != null ? animal.transform.parent : animal.transform;
                    foreach (var pc in tileRoot.GetComponentsInChildren<PlacedCard>())
                    {
                        if (pc != null && pc.cardData != null && pc.cardData.cardType == CardType.Terrain &&
                            pc.cardData.producedResource != null && !string.IsNullOrEmpty(pc.cardData.producedResource.resourceID))
                        {
                            ids.Add(pc.cardData.producedResource.resourceID);
                            break;
                        }
                    }
                }
            }
        }

        // 4. Tài nguyên hiếm từ Epic/Legend đang kích hoạt trên đảo
        if (LumiWorld.Acs.HybridAuraResolver.TryGetActive(out var rareAura))
        {
            foreach (string rareId in rareAura.GetActiveRareDropResourceIds())
            {
                if (!string.IsNullOrEmpty(rareId)) ids.Add(rareId);
            }
        }

        return ids;
    }

    private static void AddRequirement(List<ResourceStack> requirements, string resourceId, int amount)
    {
        // Mẫu có hai dòng cùng loại thì gộp lại thành một dòng
        foreach (ResourceStack stack in requirements)
        {
            if (stack.resourceId != resourceId) continue;
            stack.amount += amount;
            return;
        }

        requirements.Add(new ResourceStack { resourceId = resourceId, amount = amount });
    }

    // =========================================================
    // GIỜ CÓ ĐƠN MỚI CỦA Ô TRỐNG
    // =========================================================

    private static string RefillId(int slot) => "order.refill." + slot;

    private void RestoreRefillTimers()
    {
        double utc = timeRuntime.Clock.Read().UtcSeconds;
        foreach (OrderSlotRefill refill in refills)
        {
            double remaining = UtcDeadline.Remaining(refill.refillAtUtc, utc, Mathf.Max(0, refillSeconds));
            refillTimers.StartCountdown(RefillId(refill.slot), remaining);
        }
    }

    private void SetRefillWait(int slot)
    {
        float refillMult = 1f;
        if (LumiWorld.Acs.HybridAuraResolver.TryGetActive(out var aura))
        {
            aura.GetActiveOrderBonuses(out _, out _, out refillMult);
        }
        float effectiveRefillSeconds = Mathf.Max(0f, refillSeconds * refillMult);

        string id = RefillId(slot);
        refillTimers.Cancel(id);
        refillTimers.StartCountdown(id, effectiveRefillSeconds);
        refills.RemoveAll(refill => refill.slot == slot);
        refills.Add(new OrderSlotRefill { slot = slot });
        CaptureRefillDeadlines();
    }

    private void CaptureRefillDeadlines()
    {
        if (refillTimers == null || refills == null) return;
        var snapshot = refillTimers.Capture();
        foreach (var refill in refills)
        {
            var timer = snapshot.timers.Find(t => t.id == RefillId(refill.slot));
            if (timer != null)
                refill.refillAtUtc = UtcDeadline.Format(snapshot.savedAtUtcSeconds + timer.remainingSeconds);
        }
    }

    private void HandleGameplayPause(bool paused)
    {
        CaptureRefillDeadlines();
        saveSystem.MarkDirty();
        OnBoardChanged?.Invoke();
    }

    // =========================================================
    // NẠP MẪU ĐƠN VÀ KIỂM TRA BẢN LƯU
    // =========================================================

    private void LoadTemplates()
    {
        templates.Clear();
        templatesById.Clear();

        foreach (OrderTemplate template in Resources.LoadAll<OrderTemplate>(string.Empty))
        {
            if (string.IsNullOrEmpty(template.templateId))
            {
                Debug.LogWarning($"[LumiWorld Đơn hàng] Mẫu đơn '{template.name}' chưa có templateId nên bị bỏ qua.", template);
                continue;
            }

            if (templatesById.ContainsKey(template.templateId))
            {
                Debug.LogWarning($"[LumiWorld Đơn hàng] Trùng templateId '{template.templateId}': bỏ qua '{template.name}'.", template);
                continue;
            }

            if (template.requirements == null || !template.requirements.Exists(requirement => requirement != null && requirement.resource != null))
            {
                Debug.LogWarning($"[LumiWorld Đơn hàng] Mẫu đơn '{template.name}' chưa có dòng yêu cầu nào có tài nguyên nên bị bỏ qua.", template);
                continue;
            }

            templates.Add(template);
            templatesById[template.templateId] = template;
        }

        templates.Sort((a, b) => string.CompareOrdinal(a.templateId, b.templateId));

        if (templates.Count == 0)
        {
            Debug.LogWarning("[LumiWorld Đơn hàng] Không tìm thấy OrderTemplate nào trong thư mục Resources (Assets/Data/Resources/Orders), bảng sẽ không có đơn.");
        }
        else if (!templates.Exists(template => template.isBaseline))
        {
            Debug.LogWarning("[LumiWorld Đơn hàng] Chưa có mẫu đơn cơ bản (isBaseline), ô đơn đầu tiên sẽ luôn trống.");
        }
    }

    private void DropInvalidSavedOrders()
    {
        // Bỏ đơn hỏng trong bản lưu: ô ngoài phạm vi, hai đơn chung một ô, hoặc cần loại tài nguyên không còn tồn tại
        HashSet<int> usedSlots = new HashSet<int>();
        int activeSlots = SlotCount;
        int removed = orders.RemoveAll(order =>
            order == null
            || order.slot < 0
            || order.slot >= activeSlots
            || order.requirements == null
            || order.requirements.Count == 0
            || order.requirements.Exists(stack => stack == null || ResourceCatalog.Find(stack.resourceId) == null)
            || !usedSlots.Add(order.slot));
        var usedRefillSlots = new HashSet<int>();
        removed += refills.RemoveAll(refill => refill == null || refill.slot < 0 || refill.slot >= activeSlots ||
            usedSlots.Contains(refill.slot) || !usedRefillSlots.Add(refill.slot));

        if (removed > 0)
        {
            Debug.LogWarning($"[LumiWorld Đơn hàng] Bỏ {removed} mục hỏng trong bản lưu Bảng Đơn Hàng.");
            EconomySaveSystem.Instance.MarkDirty();
        }
    }

    private void NotifyChanged()
    {
        EconomySaveSystem.Instance.MarkDirty();
        OnBoardChanged?.Invoke();
    }

    private string CustomerName(ActiveOrder order)
    {
        OrderTemplate template = FindTemplate(order.templateId);
        return template != null ? template.customerName : order.templateId;
    }

    private static string Describe(ActiveOrder order)
    {
        StringBuilder text = new StringBuilder();
        foreach (ResourceStack stack in order.requirements)
        {
            if (text.Length > 0) text.Append(" + ");
            ResourceData resource = ResourceCatalog.Find(stack.resourceId);
            text.Append(stack.amount).Append(' ').Append(resource != null ? resource.resourceName : stack.resourceId);
        }
        return text.ToString();
    }

#if UNITY_EDITOR
    [ContextMenu("Test: có đơn mới ngay cho ô trống")]
    private void DevSkipRefillWait()
    {
        refillTimers.Clear();
        refills.Clear();
        EconomySaveSystem.Instance.MarkDirty();
        FillEmptySlots();
    }

    [ContextMenu("Test: làm mới cả bảng")]
    private void DevRerollBoard()
    {
        refillTimers.Clear();
        orders.Clear();
        refills.Clear();
        NotifyChanged();
        FillEmptySlots();
    }
#endif
}
