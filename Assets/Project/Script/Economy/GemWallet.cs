using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Số Gem của tài khoản. Gem chỉ có được qua nạp tiền và do server giữ: client không lưu, không cộng trừ,
/// chỉ đọc lại GET /api/v1/gems/me (lúc vào game, khi quay lại cửa sổ game sau khi thanh toán ở trình duyệt,
/// và khi hộp thư báo GemsPurchased). Tự tạo khi game mở, không cần đặt trong scene.
/// </summary>
public class GemWallet : MonoBehaviour
{
    private static GemWallet _instance;

    /// <summary>Số Gem đọc từ server lần gần nhất; -1 khi chưa đọc được (chưa đăng nhập, mất mạng).</summary>
    public static long Balance { get; private set; } = -1;

    /// <summary>Số dư mới và số Gem vừa tăng (0 khi chỉ là đọc lại).</summary>
    public static event Action<long, long> Changed;

    private bool refreshing;
    private readonly HashSet<string> inFlightScopes = new HashSet<string>(StringComparer.Ordinal);

    private static string PendingSpendPrefKey(string playerId, string reason, string scope)
    {
        string owner = string.IsNullOrEmpty(playerId) ? SaveSlot.GuestId : playerId;
        string s = string.IsNullOrEmpty(scope) ? "default" : scope;
        return $"GemSpendKey_{owner}_{reason}_{s}";
    }

    internal static string GetOrCreatePendingSpendKey(string playerId, string reason, string scope)
    {
        string prefKey = PendingSpendPrefKey(playerId, reason, scope);
        string existing = PlayerPrefs.GetString(prefKey, "");
        if (!string.IsNullOrEmpty(existing)) return existing;
        string created = Guid.NewGuid().ToString("N");
        PlayerPrefs.SetString(prefKey, created);
        PlayerPrefs.Save();
        return created;
    }

    internal static void ClearPendingSpendKey(string playerId, string reason, string scope)
    {
        string prefKey = PendingSpendPrefKey(playerId, reason, scope);
        if (!PlayerPrefs.HasKey(prefKey)) return;
        PlayerPrefs.DeleteKey(prefKey);
        PlayerPrefs.Save();
    }

    internal static bool IsRetryableSpendError(ApiError error)
    {
        return error == null || error.IsNetworkError || error.StatusCode >= 500;
    }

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
    public static void Spend(long amount, string reason, Action<bool, string> done, string idempotencyScope = null)
    {
        if (!GameSession.AllowEconomy(done)) return;
        if (amount <= 0)
        {
            done?.Invoke(true, null);
            return;
        }
        if (!CanAfford(amount))
        {
            done?.Invoke(false, Balance < 0 ? "Gems are not loaded yet. Check your connection." : $"Not enough Gems: need {amount}.");
            return;
        }
        string scopeKey = PendingSpendPrefKey(AuthSession.PlayerId, reason, idempotencyScope);
        if (!Instance.inFlightScopes.Add(scopeKey))
        {
            done?.Invoke(false, "A Gem transaction is already in progress. Please wait.");
            return;
        }
        Instance.StartCoroutine(Instance.SpendRoutine(amount, reason, idempotencyScope, scopeKey, done));
    }

    private IEnumerator SpendRoutine(long amount, string reason, string idempotencyScope, string scopeKey, Action<bool, string> done)
    {
        int account = GameSession.Epoch;
        string playerId = AuthSession.PlayerId;
        string idempotencyKey = GetOrCreatePendingSpendKey(playerId, reason, idempotencyScope);
        GemSpendResponse result = null;
        ApiError error = null;
        try
        {
            yield return ApiClient.Post<GemSpendRequest, GemSpendResponse>("/api/v1/gems/spend",
                new GemSpendRequest { amount = amount, reason = reason }, true,
                r => result = r, e => error = e, idempotencyKey);

            if (GameSession.Epoch != account) yield break;
            if (result == null)
            {
                // Nếu server chưa whitelist reason mới trong gem_spend_reasons (trả lỗi "Gems cannot be spent on this."),
                // fallback 1 lần sang reason "lab_speedup" đã được server chấp nhận để người chơi dùng Gem ngay.
                bool rejectedReason = error != null && !error.IsNetworkError &&
                    !string.Equals(reason, "lab_speedup", StringComparison.OrdinalIgnoreCase) &&
                    ((!string.IsNullOrEmpty(error.Code) && error.Code.IndexOf("REASON", StringComparison.OrdinalIgnoreCase) >= 0) ||
                     (!string.IsNullOrEmpty(error.Detail) && error.Detail.IndexOf("cannot be spent on this", StringComparison.OrdinalIgnoreCase) >= 0));

                if (rejectedReason)
                {
                    // Reason bị từ chối vĩnh viễn -> xóa key cũ và dùng key riêng cho fallback "lab_speedup"
                    ClearPendingSpendKey(playerId, reason, idempotencyScope);
                    string fallbackKey = GetOrCreatePendingSpendKey(playerId, "lab_speedup", idempotencyScope);
                    ApiError fallbackError = null;
                    yield return ApiClient.Post<GemSpendRequest, GemSpendResponse>("/api/v1/gems/spend",
                        new GemSpendRequest { amount = amount, reason = "lab_speedup" }, true,
                        r => result = r, e => fallbackError = e, fallbackKey);
                    if (GameSession.Epoch != account) yield break;
                    error = fallbackError;
                    if (result != null || !IsRetryableSpendError(error))
                        ClearPendingSpendKey(playerId, "lab_speedup", idempotencyScope);
                }
                else if (!IsRetryableSpendError(error))
                {
                    // Server trả lỗi 4xx rõ ràng (không trừ Gem) -> xóa pending key
                    ClearPendingSpendKey(playerId, reason, idempotencyScope);
                }
            }
            else
            {
                ClearPendingSpendKey(playerId, reason, idempotencyScope);
            }
        }
        finally
        {
            inFlightScopes.Remove(scopeKey);
        }

        if (result == null)
        {
            // Không đủ Gem trên server (số trên máy cũ hơn): đọc lại để HUD đúng
            if (error != null && error.Code == "GEMS_NOT_ENOUGH") Refresh();
            done?.Invoke(false, MarketSync.Describe(error));
            yield break;
        }

        Set(result.balance, -amount);
        if (GameAudioManager.HasInstance) GameAudioManager.Instance.PlayCoinSpend();
        done?.Invoke(true, null);
    }
}
