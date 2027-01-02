using System;
using System.Collections.Generic;

// Dữ liệu kinh tế của một người chơi được giữ lại giữa các lần chơi.
//
// Tên trường để camelCase có chủ ý: JsonUtility ánh xạ key JSON theo đúng tên
// trường, và server cũng dùng camelCase. Đổi tên trường sẽ làm hỏng bản lưu cũ
// mà không báo lỗi.

/// <summary>
/// Ví Coins, kho tài nguyên và các đơn hàng đang mở trên Bảng Đơn Hàng.
/// </summary>
[Serializable]
public class EconomySaveData
{
    // Access and its purchase live alongside coins so they are saved together.
    public List<LumiWorld.Acs.Islands.IslandAccessRecord> islandAccess = new List<LumiWorld.Acs.Islands.IslandAccessRecord>();
    // 2: thêm Harmony, cột mốc và thành tựu đã nhận. 3: thêm bài trên tay. 4: thêm hàng chờ chế biến.
    // 5: thêm thú đã đưa về bộ bài (storedCreatures).
    // Bản lưu cũ hơn vẫn đọc được (các trường mới để mặc định).
    public int version = 5;
    public int coins;
    public bool starterKitGranted;
    public List<ResourceStack> resources = new List<ResourceStack>();
    public List<ActiveOrder> openOrders = new List<ActiveOrder>();
    public List<OrderSlotRefill> orderRefills = new List<OrderSlotRefill>();

    // Id các mục hộp thư của server đã áp vào bản lưu này. Mục được áp và ghi file
    // trước khi ack, nên một mục không bao giờ được cộng hai lần.
    public List<string> appliedInboxIds = new List<string>();

    // Mỗi trò chỉ cấp một món chờ tại một thời điểm. Ghi mã cuối cùng cùng Coins/thẻ
    // để có thể tiếp tục nếu game đóng trước khi xóa món đó trong PlayerPrefs.
    public string lastWheelRewardId;
    public string lastRainRewardId;

    // Thao tác chợ đang chờ server xác nhận (đăng bán, mua, hủy). Xem PendingMarketOp.
    public List<PendingMarketOp> pendingMarketOps = new List<PendingMarketOp>();

    // Thao tác đổi thẻ thú đang chờ server (gửi, đồng ý, từ chối, hủy). Xem PendingTradeOp. Bản lưu cũ để trống.
    public List<PendingTradeOp> pendingTradeOps = new List<PendingTradeOp>();

    // Tiến trình của tài khoản (AchievementManager). harmonyInitialized = false ở bản lưu cũ:
    // khi đó dùng Harmony khởi điểm của AchievementManager rồi ghi lại.
    public bool harmonyInitialized;
    public int totalHarmony;
    public bool hasRankedUpAnyCreature;
    // Id cột mốc (M1_...) và thành tựu đã nhận thưởng; đã có trong danh sách thì không bao giờ nhận lại.
    public List<string> claimedMilestoneIds = new List<string>();
    public List<string> claimedAchievementIds = new List<string>();
    public List<AchievementProgressRecord> achievementProgress = new List<AchievementProgressRecord>();
    // Thành tựu server đã trả lời phần thưởng Gem (đã cộng, đã nhận trước đó, hoặc không có Gem). Thành tựu đã nhận mà
    // chưa có ở đây thì GemWallet gửi lại khi có mạng; bản lưu cũ để trống nên thành tựu đã nhận từ trước cũng được cộng bù.
    public List<string> gemRewardedAchievementIds = new List<string>();

    // Bài trên tay (CardDeskController), gộp theo cardID. starterHandGranted = false: chưa từng chia bài khởi đầu
    // (tài khoản mới, New Game hoặc bản lưu cũ), khi đó dùng bộ bài khởi đầu rồi ghi lại.
    public bool starterHandGranted;
    public List<HandCardStack> hand = new List<HandCardStack>();

    // Thú đã đưa từ đảo về bộ bài, giữ nguyên chỉ số và thức ăn để đặt lại sau (CreatureRecall).
    // Mỗi bản ghi gắn với một lá đang có trên tay cùng cardId; số bản ghi không vượt số lá (xem TrimStoredCreaturesToHand).
    public List<StoredCreatureRecord> storedCreatures = new List<StoredCreatureRecord>();

    // Danh sách cardID sinh vật đã từng xuất hiện (trên tay hoặc trên đảo) để giữ trạng thái đã mở khóa trong Collection.
    public List<string> discoveredCreatureIds = new List<string>();

    // Số lần đã mua từng thẻ trong Shop để tính giá lũy tiến chống spam up sao.
    public List<ShopPurchaseCountRecord> shopPurchaseCounts = new List<ShopPurchaseCountRecord>();

    // Hàng chờ chế biến (CraftingQueueSystem). Nguyên liệu đã trừ khỏi kho lúc bắt đầu mẻ,
    // nên mẻ phải nằm cùng file với kho. Mẻ đã nhận thành phẩm bị xóa khỏi danh sách.
    public List<CraftingJobRecord> craftingJobs = new List<CraftingJobRecord>();

    // Mở rộng vĩnh viễn bằng Gem (Nhóm 1): ô ấp 2/3 trong Creation Lab và ô đơn hàng thứ 4 trên Order Board.
    public bool unlockedLabChamber2;
    public bool unlockedLabChamber3;
    public bool unlockedOrderSlot4;

    // Cấu hình Granary Post Auto-Feeding (WF-18 / DEF-18-01) và buồng ấp Creation Lab (WF-05 / DEF-05-02).
    // Lưu trong EconomySaveData để đồng bộ xuyên máy qua SaveSync và reset sạch khi New Game.
    public string autoFeedActiveClusterKey;
    public List<AutoFeedClusterSaveRecord> autoFeedClusters = new List<AutoFeedClusterSaveRecord>();
    public List<BreedingChamberSaveRecord> breedingChambers = new List<BreedingChamberSaveRecord>();

    // ISO 8601 (UTC), chỉ để dễ đọc file khi debug.
    public string savedAtUtc;

    /// <summary>
    /// Lá bài có thể rời tay theo đường khác (chợ, đổi thẻ, lai tạo). Khi số thú đã lưu của một cardId nhiều hơn
    /// số lá còn trên tay thì bỏ bớt bản ghi cũ nhất, để không có con thú nào không còn lá bài đi kèm.
    /// Lá thường (không kèm cá thể) luôn bị tính là đã dùng trước. Trả về số bản ghi đã bỏ.
    /// </summary>
    public int TrimStoredCreaturesToHand()
    {
        if (storedCreatures == null || storedCreatures.Count == 0) return 0;

        var held = new Dictionary<string, int>(StringComparer.Ordinal);
        if (hand != null)
            foreach (HandCardStack stack in hand)
                if (stack != null && !string.IsNullOrEmpty(stack.cardId))
                    held[stack.cardId] = (held.TryGetValue(stack.cardId, out int count) ? count : 0) + Math.Max(0, stack.count);

        var kept = new Dictionary<string, int>(StringComparer.Ordinal);
        int removed = 0;
        // Duyệt từ mới nhất về cũ nhất: bản ghi mới được giữ trước
        for (int i = storedCreatures.Count - 1; i >= 0; i--)
        {
            StoredCreatureRecord record = storedCreatures[i];
            string id = record != null ? record.cardId : null;
            int allowed = !string.IsNullOrEmpty(id) && held.TryGetValue(id, out int heldCount) ? heldCount : 0;
            int used = !string.IsNullOrEmpty(id) && kept.TryGetValue(id, out int keptCount) ? keptCount : 0;
            if (string.IsNullOrEmpty(record != null ? record.placementId : null) || used >= allowed)
            {
                storedCreatures.RemoveAt(i);
                removed++;
                continue;
            }
            kept[id] = used + 1;
        }
        return removed;
    }
}

/// <summary>
/// Một con thú đã đưa về bộ bài. Các trường ở đây đủ để dựng lại đúng cá thể đó khi đặt lá bài xuống lần sau:
/// placementId giữ nguyên nên độ no, ngăn thức ăn, điểm chăm sóc và tên đặt (đều theo id này) đi theo con thú.
/// </summary>
[Serializable]
public class StoredCreatureRecord
{
    public string cardId;
    public string placementId;
    public int qualityRank;      // LumiWorld.Acs.CreatureQualityRank
    public string animalId;      // AnimalIndividual.UniqueID
    public string animalName;
    public int animalStar;
    public int animalTrait;
    public double satiety = 100;
    public int status;           // CreatureHungerStatus
    public int careProgress;
    public string customName;
    public List<FoodAmountRecord> foods = new List<FoodAmountRecord>();
    public string storedAtUtc;   // ISO 8601 UTC, thứ tự lấy ra khi đặt lại
    // Trạng thái bệnh đi theo cá thể khi thu hồi về tay (chống exploit thu hồi để tự khỏi). Bản lưu cũ mặc định 0 = Healthy.
    public int illnessStatus;
    public int illnessKind;
    public int illnessSeverity;
    public double illnessRecoveryRemaining;
    public double illnessImmunityRemaining;
    public double illnessContagionRemaining;
}

/// <summary>
/// Một loại thẻ trên tay kèm số lá, ví dụ Forest x3. cardID tra trong CardCatalog.
/// </summary>
[Serializable]
public class HandCardStack
{
    public string cardId;
    public int count;
}

[Serializable]
public class AchievementProgressRecord
{
    public string id;
    public int count;
}

/// <summary>
/// Một mẻ chế biến chưa nhận. Không lưu giờ của GameClock (đồng hồ này đếm lại từ 0 mỗi lần mở game),
/// chỉ lưu giờ UTC xong mẻ và số giây còn lại lúc ghi (dùng khi đồng hồ máy bị lùi).
/// </summary>
[Serializable]
public class CraftingJobRecord
{
    public string jobId;
    public string recipeId;
    public int quantity;
    public double durationSeconds;
    public string completeAtUtc;      // ISO 8601 UTC
    public double remainingSeconds;
    public bool isCompleted;
}

/// <summary>
/// Một loại tài nguyên kèm số lượng, ví dụ 12 wood.
/// </summary>
[Serializable]
public class ResourceStack
{
    public string resourceId;
    public int amount;
}

/// <summary>
/// Một đơn hàng đang nằm trên Bảng Đơn Hàng (OrderBoardSystem tạo và giao đơn).
/// Số lượng và thưởng được chốt lúc tạo đơn, nên chỉnh mẫu đơn không làm đổi đơn đang mở.
/// </summary>
[Serializable]
public class ActiveOrder
{
    public string orderId;
    public string templateId;
    public int slot;
    public List<ResourceStack> requirements = new List<ResourceStack>();
    public int rewardCoins;
    public string createdAtUtc;
}

/// <summary>
/// Ô đơn đang trống vì người chơi vừa bỏ đơn: tới refillAtUtc (ISO 8601, UTC) thì có đơn mới.
/// Vẫn chạy khi tắt game; OrderBoardSystem cập nhật deadline trước save để loại quãng pause trong phiên.
/// </summary>
[Serializable]
public class OrderSlotRefill
{
    public int slot;
    public string refillAtUtc;
}

/// <summary>
/// Cấu hình tối đa 3 ô thức ăn và budget của một cụm Granary Post (WF-18).
/// </summary>
[Serializable]
public class AutoFeedClusterSaveRecord
{
    public string clusterKey;
    public List<string> foodIds = new List<string>();
    public List<int> budgets = new List<int>();
}

/// <summary>
/// Trạng thái một buồng lai tạo Creation Lab đang ấp hoặc đã nở chờ nhận (WF-05).
/// Lưu kèm giờ hoàn thành UTC để tiếp tục đếm thời gian khi tắt game.
/// </summary>
[Serializable]
public class BreedingChamberSaveRecord
{
    public int chamberIndex;
    public int status;                  // BreedingChamberState.Status (0 Empty, 1 Incubating, 2 Done)
    public string parentACardId;
    public string parentBCardId;
    public string recipeName;
    public string rolledOffspringCardId;
    public int catalystType;            // BreedingCatalystType
    public bool hasRerolled;
    public float totalSeconds;
    public float elapsedSeconds;
    public string completeAtUtc;        // ISO 8601 UTC
}

[Serializable]
public class ShopPurchaseCountRecord
{
    public string cardId;
    public int count;
}
