using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Số Gem của tài khoản. Gem chỉ có được qua nạp tiền và do server giữ: client không lưu, không cộng trừ,
/// chỉ đọc lại GET /api/v1/gems/me (lúc vào game, khi quay lại cửa sổ game sau khi thanh toán ở trình duyệt,
/// và khi hộp thư báo GemsPurchased). Tự tạo khi game mở, không cần đặt trong scene.
/// </summary>
public class GemWallet : MonoBehaviour
{
    /// <summary>Spent = đã trừ; Refused = chắc chắn chưa trừ; Unknown = chưa biết, chỉ được gửi lại bằng khóa cũ.</summary>
    public enum GemSpendOutcome { Spent, Refused, Unknown }

    private static GemWallet _instance;

    /// <summary>Số Gem đọc từ server lần gần nhất; -1 khi chưa đọc được (chưa đăng nhập, mất mạng).</summary>
    public static long Balance { get; private set; } = -1;

    /// <summary>Số dư mới và số Gem vừa tăng (0 khi chỉ là đọc lại).</summary>
    public static event Action<long, long> Changed;

    private bool refreshing;

    public static GemWallet Instance
    {
        get
        {
            if (_instance == null) Create();
            return _instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
        Balance = -1;
        Changed = null;
        AuthSession.AccountChanging -= ForgetBalance;
        AuthSession.AccountChanging += ForgetBalance;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (_instance != null) return;
        var go = new GameObject("GemWallet");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<GemWallet>();
    }

    private static void ForgetBalance() => Balance = -1;
    private bool syncingRewards;

    private void Start()
    {
        Refresh();
        SyncAchievementRewards();
    }

    // Người chơi thanh toán ở trình duyệt rồi quay lại game: đọc lại số Gem (và gửi thưởng thành tựu còn sót)
    private void OnApplicationFocus(bool focused)
    {
        if (!focused) return;
        Refresh();
        SyncAchievementRewards();
    }

    /// <summary>
    /// Gửi phần thưởng Gem của các thành tựu đã nhận mà server chưa trả lời (mặc định 1 Gem mỗi thành tựu).
    /// Server chỉ cộng mỗi thành tựu một lần, nên gửi lại khi mất mạng hay mở lại game đều an toàn; thành tựu nhận từ
    /// trước khi có thưởng Gem cũng được cộng bù. Gọi sau khi nhận thành tựu, lúc vào game và khi quay lại cửa sổ game.
    /// </summary>
    public static void SyncAchievementRewards()
    {
        GemWallet wallet = Instance;
        if (wallet.syncingRewards || !GameSession.Ready || WorldLaunch.IsVisit) return;
        wallet.StartCoroutine(wallet.SyncRewardsRoutine());
    }

    private IEnumerator SyncRewardsRoutine()
    {
        EconomySaveSystem save = EconomySaveSystem.Instance;
        EconomySaveData progress = save != null ? save.Progress : null;
        if (progress == null) yield break;

        syncingRewards = true;
        int account = GameSession.Epoch;
        // Thành tựu và cột mốc đảo (M1..M4, "wet:M..") dùng chung API và danh sách đã cộng (id không trùng nhau)
        var pending = progress.claimedAchievementIds.FindAll(id => !progress.gemRewardedAchievementIds.Contains(id));
        if (progress.claimedMilestoneIds != null)
            foreach (string id in progress.claimedMilestoneIds)
                if (!string.IsNullOrEmpty(id) && !progress.gemRewardedAchievementIds.Contains(id) && !pending.Contains(id))
                    pending.Add(id);
        long gained = 0;
        long latest = -1;

        foreach (string id in pending)
        {
            AchievementGemResponse result = null;
            ApiError error = null;
            yield return ApiClient.Post<EmptyRequest, AchievementGemResponse>(
                "/api/v1/gems/rewards/achievements/" + UnityEngine.Networking.UnityWebRequest.EscapeURL(id),
                new EmptyRequest(), true, r => result = r, e => error = e);
            if (GameSession.Epoch != account) break;

            // Server đã trả lời (cộng, đã nhận trước đó, hoặc thành tựu không có Gem): ghi nhận để không gửi lại.
            // Mất mạng hoặc server lỗi: dừng, lần sau gửi tiếp.
            bool answered = result != null || (error != null && error.Code == "GEM_REWARD_UNKNOWN");
            if (!answered) break;
            if (!progress.gemRewardedAchievementIds.Contains(id)) progress.gemRewardedAchievementIds.Add(id);
            save.MarkDirty();
            if (result != null && result.granted)
            {
                gained += result.gems;
                latest = result.balance;
            }
        }

        if (pending.Count > 0 && GameSession.Epoch == account) save.SaveNow();
        syncingRewards = false;
        if (latest >= 0 && GameSession.Epoch == account) Set(latest, gained);
    }

    /// <summary>Đọc lại số Gem từ server (bỏ qua nếu chưa đăng nhập hoặc đang đọc).</summary>
    public static void Refresh()
    {
        GemWallet wallet = Instance;
        if (wallet.refreshing || !AuthSession.IsLoggedIn) return;
        wallet.StartCoroutine(wallet.RefreshRoutine());
    }

    private IEnumerator RefreshRoutine()
    {
        refreshing = true;
        int account = GameSession.Epoch;
        GemMeResponse me = null;
        yield return ApiClient.Get<GemMeResponse>("/api/v1/gems/me", true, r => me = r, _ => { });
        refreshing = false;

        // Đổi tài khoản giữa chừng thì bỏ kết quả của tài khoản cũ
        if (me == null || GameSession.Epoch != account) yield break;
        // Lần đọc đầu (Balance = -1) chỉ hiện số, không tính là "vừa nhận"
        long gained = Balance >= 0 ? Math.Max(0, me.balance - Balance) : 0;
        Set(me.balance, gained);
    }

    /// <summary>Gọi từ EconomySaveSystem khi áp mục hộp thư GemsPurchased.</summary>
    public static void NotifyPurchased(GemsPurchasedPayload payload)
    {
        if (payload == null) return;
        // Số dư trong mục hộp thư là lúc cộng; đọc lại để chắc đúng số hiện tại
        if (payload.balance > Balance) Set(payload.balance, payload.gems);
        Refresh();
    }

    private static void Set(long balance, long gained)
    {
        Balance = balance;
        Changed?.Invoke(balance, gained);
    }

    /// <summary>
    /// Số Gem đọc từ server lần gần nhất có đủ không (chỉ để làm mờ nút trước khi gọi Spend; server mới là nơi quyết định).
    /// Chưa đọc được số dư (chưa đăng nhập, mất mạng) thì coi như không đủ: Gem không bao giờ có ở máy mà không có trên server.
    /// </summary>
    public static bool CanAfford(long amount) => amount <= 0 || (Balance >= 0 && Balance >= amount);

    /// <summary>
    /// Tiêu Gem: server trừ (POST /api/v1/gems/spend, có Idempotency-Key, không bao giờ âm) rồi mới báo xong.
    /// reason chỉ để ghi sổ (ví dụ "lab_speedup"), không giới hạn lý do hay số Gem mỗi lần. done(true, null) khi đã trừ;
    /// done(false, lý do) khi không đủ Gem, mất mạng hoặc server từ chối (khi đó không trừ gì).
    /// Trước đây trừ trong bộ nhớ nên lần đọc lại kế tiếp (vào game, New Game, quay lại cửa sổ) số Gem quay về như cũ.
    /// </summary>
    public static void Spend(long amount, string reason, Action<bool, string> done) =>
        SpendWithKey(amount, reason, Guid.NewGuid().ToString("N"), false, (outcome, message) => done?.Invoke(outcome == GemSpendOutcome.Spent, message));

    /// <summary>
    /// Tiêu Gem với khóa do nơi gọi giữ, để gửi lại đúng giao dịch cũ khi chưa biết kết quả: server trả lại kết quả
    /// đã lưu của khóa đó, không trừ lần hai. resume = true khi khóa này từng được gửi; khi đó không xét số dư ở máy,
    /// vì server có thể đã trừ rồi. Đổi phiên giữa chừng thì không gọi done, nơi gọi vẫn giữ khóa.
    /// </summary>
    public static void SpendWithKey(long amount, string reason, string key, bool resume, Action<GemSpendOutcome, string> done)
    {
        // Lượt này chưa gửi gì: khóa mới thì chắc chắn chưa trừ, khóa cũ thì vẫn chưa biết
        GemSpendOutcome notSent = resume ? GemSpendOutcome.Unknown : GemSpendOutcome.Refused;
        if (!GameSession.AllowEconomy((_, message) => done?.Invoke(notSent, message))) return;
        if (amount <= 0)
        {
            done?.Invoke(GemSpendOutcome.Spent, null);
            return;
        }
        if (!resume && !CanAfford(amount))
        {
            done?.Invoke(notSent, Balance < 0 ? "Gems are not loaded yet. Check your connection." : $"Not enough Gems: need {amount}.");
            return;
        }
        Instance.StartCoroutine(Instance.SpendRoutine(amount, reason, key, resume, done));
    }

    // Chỉ các lỗi server trả SAU khi đã tra khóa mới chứng tỏ chưa trừ. Mất mạng, 5xx, hết phiên... đều là chưa biết.
    private static bool IsReasonRefusal(ApiError error) =>
        error != null && !error.IsNetworkError &&
        ((!string.IsNullOrEmpty(error.Code) && error.Code.IndexOf("REASON", StringComparison.OrdinalIgnoreCase) >= 0) ||
         (!string.IsNullOrEmpty(error.Detail) && error.Detail.IndexOf("cannot be spent on this", StringComparison.OrdinalIgnoreCase) >= 0));

    private static bool IsRefusal(ApiError error) =>
        error != null && (error.Code == "GEMS_NOT_ENOUGH" || error.Code == "INVALID_AMOUNT" || IsReasonRefusal(error));

    private IEnumerator SpendRoutine(long amount, string reason, string key, bool resume, Action<GemSpendOutcome, string> done)
    {
        int account = GameSession.Epoch;
        GemSpendResponse result = null;
        ApiError error = null;
        yield return ApiClient.Post<GemSpendRequest, GemSpendResponse>("/api/v1/gems/spend",
            new GemSpendRequest { amount = amount, reason = reason }, true,
            r => result = r, e => error = e, key);

        if (GameSession.Epoch != account) yield break;
        if (resume && error != null && error.Code == "GEMS_NOT_ENOUGH")
        {
            // Lần gửi trước có thể vừa trừ xong đúng lúc này nên số dư thiếu: hỏi lại một lần để lấy kết quả đã lưu
            error = null;
            yield return ApiClient.Post<GemSpendRequest, GemSpendResponse>("/api/v1/gems/spend",
                new GemSpendRequest { amount = amount, reason = reason }, true,
                r => result = r, e => error = e, key);
            if (GameSession.Epoch != account) yield break;
        }
        if (result == null)
        {
            // Nếu server chưa whitelist reason mới trong gem_spend_reasons (trả lỗi "Gems cannot be spent on this."),
            // fallback 1 lần sang reason "lab_speedup" đã được server chấp nhận để người chơi dùng Gem ngay.
            bool rejectedReason = !string.Equals(reason, "lab_speedup", StringComparison.OrdinalIgnoreCase) && IsReasonRefusal(error);

            if (rejectedReason)
            {
                ApiError fallbackError = null;
                yield return ApiClient.Post<GemSpendRequest, GemSpendResponse>("/api/v1/gems/spend",
                    new GemSpendRequest { amount = amount, reason = "lab_speedup" }, true,
                    r => result = r, e => fallbackError = e, key + "-fb"); // suy ra cố định từ khóa gốc để gửi lại không trừ hai lần
                if (GameSession.Epoch != account) yield break;
                error = fallbackError;
            }
        }
        if (result == null)
        {
            // Không đủ Gem trên server (số trên máy cũ hơn): đọc lại để HUD đúng
            if (error != null && error.Code == "GEMS_NOT_ENOUGH") Refresh();
            done?.Invoke(IsRefusal(error) ? GemSpendOutcome.Refused : GemSpendOutcome.Unknown, MarketSync.Describe(error));
            yield break;
        }

        // Kết quả gửi lại mang số dư của lúc trừ, có thể đã cũ: đọc lại số hiện tại
        if (resume) Refresh();
        else Set(result.balance, -amount);
        if (GameAudioManager.HasInstance) GameAudioManager.Instance.PlayCoinSpend();
        done?.Invoke(GemSpendOutcome.Spent, null);
    }
}
