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
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (_instance != null) return;
        var go = new GameObject("GemWallet");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<GemWallet>();
    }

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
        if (wallet.syncingRewards || !AuthSession.IsLoggedIn || WorldLaunch.IsVisit) return;
        wallet.StartCoroutine(wallet.SyncRewardsRoutine());
    }

    private IEnumerator SyncRewardsRoutine()
    {
        EconomySaveSystem save = EconomySaveSystem.Instance;
        EconomySaveData progress = save != null ? save.Progress : null;
        if (progress == null) yield break;

        syncingRewards = true;
        string account = AuthSession.PlayerId;
        var pending = progress.claimedAchievementIds.FindAll(id => !progress.gemRewardedAchievementIds.Contains(id));
        long gained = 0;
        long latest = -1;

        foreach (string id in pending)
        {
            AchievementGemResponse result = null;
            ApiError error = null;
            yield return ApiClient.Post<EmptyRequest, AchievementGemResponse>(
                "/api/v1/gems/rewards/achievements/" + UnityEngine.Networking.UnityWebRequest.EscapeURL(id),
                new EmptyRequest(), true, r => result = r, e => error = e);
            if (AuthSession.PlayerId != account) break;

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

        if (pending.Count > 0 && AuthSession.PlayerId == account) save.SaveNow();
        syncingRewards = false;
        if (latest >= 0 && AuthSession.PlayerId == account) Set(latest, gained);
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
        string account = AuthSession.PlayerId;
        GemMeResponse me = null;
        yield return ApiClient.Get<GemMeResponse>("/api/v1/gems/me", true, r => me = r, _ => { });
        refreshing = false;

        // Đổi tài khoản giữa chừng thì bỏ kết quả của tài khoản cũ
        if (me == null || AuthSession.PlayerId != account) yield break;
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

    private const string LocalGemPrefKey = "LocalPlayerGems";

    /// <summary>Kiểm tra số dư Gem thực tế có đủ không (tuyệt đối không tự cấp gem ảo).</summary>
    public static bool CanAfford(long amount)
    {
        if (amount <= 0) return true;
        if (Balance >= 0)
        {
            return Balance >= amount;
        }
        // Khi offline / chưa sync server, kiểm tra số dư gem local đã lưu (mặc định = 0)
        long local = PlayerPrefs.GetInt(LocalGemPrefKey, 0);
        return local >= amount;
    }

    /// <summary>Trừ Gem nếu đủ và cập nhật số dư. Không đủ thì trả về false.</summary>
    public static bool TrySpend(long amount)
    {
        if (!CanAfford(amount)) return false;
        if (Balance >= 0)
        {
            Set(Balance - amount, -amount);
        }
        else
        {
            long local = PlayerPrefs.GetInt(LocalGemPrefKey, 0);
            local -= amount;
            PlayerPrefs.SetInt(LocalGemPrefKey, (int)local);
            PlayerPrefs.Save();
            Changed?.Invoke(local, -amount);
        }
        return true;
    }
}
