using System;
using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Giữ save trên server khớp với máy (giai đoạn 2, bước 8). Server giữ một save mỗi tài khoản.
/// - Trước khi vào MapBuilding (PullBeforePlay): nếu server có bản khác với bản máy đã đồng bộ lần cuối
///   thì tải về ghi đè file trên máy. Server thắng.
/// - Khi save đổi (QueueUpload): gửi lên sau khi yên tĩnh 10 giây. Lỗi mạng thì thử lại sau 30 giây.
///   Nếu thoát game trước khi gửi, cờ "chưa gửi" còn trong PlayerPrefs và được gửi ở lần mở sau.
/// - Gặp 409 SAVE_CONFLICT (máy khác đã lưu sau): tải bản server về rồi tải lại scene.
/// Tài khoản guest không đồng bộ. Tự tạo khi game mở, không cần đặt trong scene.
/// </summary>
public class SaveSync : MonoBehaviour
{
    private const float DebounceSeconds = 10f;
    private const float RetrySeconds = 30f;
    private const string SavesPath = "/api/v1/saves/me";

    private static SaveSync instance;

    private bool pending;
    private bool uploading;
    private bool resetting;
    private float lastChangeTime;
    private float nextRetryTime;

    /// <summary>
    /// true từ lúc ghi bản server xuống máy (sau 409) cho tới khi scene tải lại xong. Trong lúc này
    /// WorldSaveSystem và EconomySaveSystem không ghi trạng thái cũ còn trong bộ nhớ đè lên file vừa tải về.
    /// </summary>
    public static bool SavesSuspended { get; private set; }

    /// <summary>Whether the signed-in account already has a world, as the Main Menu needs to know.</summary>
    public enum CloudSaveState
    {
        /// <summary>The server could not be asked (offline, timeout, not signed in).</summary>
        Unknown,
        /// <summary>The account has a world on the server or on this computer.</summary>
        Exists,
        /// <summary>A brand-new account: no world anywhere yet.</summary>
        Missing
    }

    /// <summary>
    /// Asks the server whether this account already has a save. A 404 counts as Missing only
    /// when this computer has no local world for the account either, so an island that was
    /// never uploaded is not mistaken for a new account.
    /// </summary>
    public static IEnumerator CheckCloudSave(Action<CloudSaveState> done)
    {
        if (!SaveSlot.IsAccount)
        {
            done?.Invoke(CloudSaveState.Unknown);
            yield break;
        }

        string id = SaveSlot.PlayerId;
        string body = null;
        ApiError error = null;
        yield return ApiClient.GetText(SavesPath, true, text => body = text, err => error = err);

        if (body != null)
            done?.Invoke(CloudSaveState.Exists);
        else if (error != null && error.StatusCode == 404)
            done?.Invoke(HasLocalWorld(id) ? CloudSaveState.Exists : CloudSaveState.Missing);
        else
            done?.Invoke(CloudSaveState.Unknown);
    }

    /// <summary>True when this computer holds a world file for the account.</summary>
    public static bool HasLocalWorld(string playerId) => File.Exists(FilePath("world_", playerId));

    [Serializable]
    private class SaveHeader
    {
        public long revision;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;

        var go = new GameObject("SaveSync");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SaveSync>();
        SceneManager.sceneLoaded += (scene, mode) => SavesSuspended = false;
        AuthSession.AccountChanging -= HandleAccountChanging;
        AuthSession.AccountChanging += HandleAccountChanging;
    }

    /// <summary>
    /// Sắp đổi tài khoản (đăng nhập người khác hoặc Log out), SaveSlot.PlayerId vẫn là tài khoản cũ:
    /// ghi nốt save đang chờ vào file của chính tài khoản đó, bỏ hàng đợi gửi của nó (cờ "chưa gửi"
    /// vẫn nằm trong PlayerPrefs theo id cũ nên lần sau tài khoản đó đăng nhập sẽ gửi tiếp),
    /// rồi hủy mọi dịch vụ giữ dữ liệu theo tài khoản để lần vào đảo kế tiếp nạp đúng tài khoản mới.
    /// </summary>
    private static void HandleAccountChanging()
    {
        if (EconomySaveSystem.HasInstance) EconomySaveSystem.Instance.SaveNow();
        if (WorldSaveSystem.Instance != null) WorldSaveSystem.Instance.SaveNow();
        if (VisitSession.Active) VisitSession.End();

        if (instance != null)
        {
            instance.pending = false;
            instance.nextRetryTime = 0f;
        }
        SavesSuspended = false;

        Debug.Log("[LumiWorld Save] Đổi tài khoản: đã ghi save của tài khoản cũ và bỏ dữ liệu đang chạy.");
        DestroyAccountRuntimeState();
    }

    /// <summary>Đánh dấu save đã đổi. Gọi được từ bất kỳ đâu; chỉ có tác dụng khi đăng nhập bằng tài khoản.</summary>
    public static void QueueUpload()
    {
        if (instance == null || !SaveSlot.IsAccount || SavesSuspended) return;

        instance.pending = true;
        instance.lastChangeTime = Time.unscaledTime;

        // Ghi nhớ còn bản chưa gửi, phòng khi thoát game trước khi kịp gửi
        string key = PendingKey(SaveSlot.PlayerId);
        if (PlayerPrefs.GetInt(key, 0) == 0)
        {
            PlayerPrefs.SetInt(key, 1);
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// Gửi ngay bản save đang chờ (không đợi 10 giây yên tĩnh) và chờ tới khi gửi xong, tối đa timeoutSeconds.
    /// Dùng khi màn hình cần server thấy số mới nhất ngay, ví dụ bảng xếp hạng đọc Harmony từ save trên server.
    /// Không đăng nhập, đang tạm dừng lưu hoặc không có gì chờ gửi thì trả về ngay.
    /// </summary>
    public static IEnumerator FlushPendingUpload(float timeoutSeconds = 8f)
    {
        if (instance == null || !SaveSlot.IsAccount || SavesSuspended) yield break;

        float until = Time.unscaledTime + timeoutSeconds;
        while (instance != null && instance.uploading && Time.unscaledTime < until) yield return null;
        if (instance == null || instance.uploading || instance.resetting || !instance.pending) yield break;

        yield return instance.Upload();
    }

    /// <summary>
    /// Gọi trước khi chuyển sang MapBuilding. Gọi done khi xong, kể cả khi server không trả lời
    /// (khi đó chơi bằng bản trên máy).
    /// </summary>
    public static IEnumerator PullBeforePlay(Action done)
    {
        if (!SaveSlot.IsAccount)
        {
            done?.Invoke();
            yield break;
        }

        string id = SaveSlot.PlayerId;
        string body = null;
        ApiError error = null;

        yield return ApiClient.GetText(SavesPath, true, text => body = text, err => error = err);

        if (body != null)
        {
            // Server ghi đè thì các thay đổi chưa gửi trên máy bị bỏ, đúng quy tắc server thắng.
            // Chặn ghi trước khi ghi file: kinh tế cũ trong bộ nhớ không được ghi đè lên bản vừa tải.
            SavesSuspended = true;
            if (ApplySafely(id, body, false))
            {
                ClearPending(id);
                yield return DropStaleRuntimeState();
            }
            SavesSuspended = false;
        }
        else if (error != null && error.StatusCode == 404)
        {
            Debug.Log("[LumiWorld Save] Server chưa có save của tài khoản này. Sẽ dùng bản trên máy, hoặc sinh đảo mới nếu máy cũng chưa có.");
        }
        else
        {
            Debug.LogWarning($"[LumiWorld Save] Chưa tải được save từ server ({error}). Chơi bằng bản trên máy.");
        }

        // Còn bản chưa gửi từ lần chơi trước thì gửi lại trong game
        if (instance != null && PlayerPrefs.GetInt(PendingKey(id), 0) == 1)
        {
            instance.pending = true;
            instance.lastChangeTime = Time.unscaledTime;
        }

        done?.Invoke();
    }

    /// <summary>
    /// Replace the account's single save with a fresh world/economy pair. An empty world is
    /// intentional: HexWorldGenerator creates the first island when MapBuilding opens.
    /// Do not enter the game if the server cannot accept the replacement, or the next pull
    /// would silently bring the previous world back.
    /// </summary>
    /// <param name="firstWorldOnly">
    /// true: only create a world for an account that has none yet; an existing save is never replaced.
    /// </param>
    public static IEnumerator StartNewGame(Action<bool, string> done, bool firstWorldOnly = false)
    {
        if (instance == null || !SaveSlot.IsAccount)
        {
            done?.Invoke(false, "Please sign in before creating a new world.");
            yield break;
        }

        if (instance.resetting)
        {
            done?.Invoke(false, "New Game is already in progress.");
            yield break;
        }
        instance.resetting = true;
        // A previous save must finish before we read the revision to replace.
        while (instance.uploading) yield return null;
        string id = SaveSlot.PlayerId;
        string current = null;
        ApiError readError = null;
        yield return ApiClient.GetText(SavesPath, true, text => current = text, error => readError = error);
        if (current == null && (readError == null || readError.StatusCode != 404))
        {
            instance.resetting = false;
            done?.Invoke(false, "Could not check your cloud save on the server. Your existing world has been kept.");
            yield break;
        }

        if (firstWorldOnly && (current != null || HasLocalWorld(id)))
        {
            instance.resetting = false;
            done?.Invoke(false, "This account already has a world. Press Continue to keep playing.");
            yield break;
        }

        long revision = 0;
        if (current != null)
        {
            try { revision = JsonUtility.FromJson<SaveHeader>(current).revision; }
            catch (Exception exception)
            {
                Debug.LogError("[LumiWorld Save] Failed to read save revision before New Game: " + exception.Message);
                instance.resetting = false;
                done?.Invoke(false, "Could not read your cloud save from the server. Your existing world has been kept.");
                yield break;
            }
        }

        string world = JsonUtility.ToJson(new WorldSaveData { playerId = id, initializeNewWorld = true });
        string economy = JsonUtility.ToJson(new EconomySaveData());
        string request = "{\"baseRevision\":" + revision.ToString(CultureInfo.InvariantCulture) +
            ",\"world\":" + world + ",\"economy\":" + economy + "}";
        string ack = null;
        ApiError writeError = null;
        yield return ApiClient.PutRaw(SavesPath, request, true, text => ack = text, error => writeError = error);
        if (ack == null)
        {
            Debug.LogWarning("[LumiWorld Save] New Game rejected by server: " + writeError);
            instance.resetting = false;
            done?.Invoke(false, "Could not create a new world on the server. Your existing world has been kept.");
            yield break;
        }

        long newRevision;
        try { newRevision = JsonUtility.FromJson<SaveHeader>(ack).revision; }
        catch (Exception exception)
        {
            Debug.LogError("[LumiWorld Save] Failed to read New Game revision confirmation: " + exception.Message);
            instance.resetting = false;
            done?.Invoke(false, "The server accepted your request, but did not confirm the revision. Please restart the game to sync.");
            yield break;
        }

        SavesSuspended = true;
        instance.pending = false;
        instance.nextRetryTime = 0f;
        try
        {
            // Retain a recoverable copy before replacing either local file.
            string suffix = ".pre-newgame-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
            foreach (string prefix in new[] { "world_", "economy_" })
            {
                string path = FilePath(prefix, id);
                if (File.Exists(path)) File.Copy(path, path + suffix, true);
            }
            WriteAtomic(FilePath("world_", id), world);
            WriteAtomic(FilePath("economy_", id), economy);
            SetLocalRevision(id, newRevision);
            ClearPending(id);
        }
        catch (Exception exception)
        {
            Debug.LogError("[LumiWorld Save] Server reset succeeded but local save write failed: " + exception);
            SavesSuspended = false;
            instance.resetting = false;
            done?.Invoke(false, "The server created your new world, but it could not be saved locally. Please restart the game to sync.");
            yield break;
        }

        // These services survive scene changes and otherwise retain the old economy in memory.
        DestroyAccountRuntimeState();
        instance.resetting = false;
        done?.Invoke(true, null);
    }

    // Các dịch vụ sống xuyên scene giữ dữ liệu theo tài khoản; dùng cho New Game và khi đổi tài khoản
    private static void DestroyAccountRuntimeState()
    {
        if (OrderBoardSystem.HasInstance) Destroy(OrderBoardSystem.Instance.gameObject);
        if (ResourceInventory.HasInstance) Destroy(ResourceInventory.Instance.gameObject);
        if (CurrencyWallet.HasInstance) Destroy(CurrencyWallet.Instance.gameObject);
        if (EconomySaveSystem.HasInstance) Destroy(EconomySaveSystem.Instance.gameObject);
        if (AchievementManager.HasInstance) Destroy(AchievementManager.Instance.gameObject);
        if (CardLockManager.HasInstance) Destroy(CardLockManager.Instance.gameObject);
        if (CreatureCareManager.HasInstance) Destroy(CreatureCareManager.Instance.gameObject);
        LumiWorld.Economy.Crafting.CraftingQueueSystem.DestroyIfExists();
    }

    private void Update()
    {
        if (!pending || uploading || resetting) return;
        if (Time.unscaledTime - lastChangeTime < DebounceSeconds) return;
        if (Time.unscaledTime < nextRetryTime) return;
        if (!AuthSession.IsLoggedIn) return;

        StartCoroutine(Upload());
    }

    private IEnumerator Upload()
    {
        string id = SaveSlot.PlayerId;
        string worldPath = FilePath("world_", id);
        string economyPath = FilePath("economy_", id);
        if (!File.Exists(worldPath) || !File.Exists(economyPath))
        {
            pending = false;
            yield break;
        }

        string world;
        string economy;
        try
        {
            world = File.ReadAllText(worldPath);
            economy = File.ReadAllText(economyPath);
        }
        catch (IOException ex)
        {
            // File đang bị khóa (đang ghi, phần mềm diệt virus...): thử lại sau, không dừng hẳn việc gửi
            nextRetryTime = Time.unscaledTime + RetrySeconds;
            Debug.LogWarning($"[LumiWorld Save] Chưa đọc được file save ({ex.Message}). Sẽ thử lại sau {RetrySeconds} giây.");
            yield break;
        }

        uploading = true;
        pending = false;
        long baseRevision = Math.Max(LocalRevision(id), 0);

        // Gửi nguyên văn hai file. Thay đổi trong lúc gửi sẽ làm pending = true và được gửi ở lượt sau
        string body = "{\"baseRevision\":" + baseRevision + ",\"world\":" + world + ",\"economy\":" + economy + "}";

        string ack = null;
        ApiError error = null;
        yield return ApiClient.PutRaw(SavesPath, body, true, text => ack = text, err => error = err);

        uploading = false;

        if (ack != null)
        {
            SaveHeader result = JsonUtility.FromJson<SaveHeader>(ack);
            SetLocalRevision(id, result.revision);
            if (!pending) ClearPending(id);
            Debug.Log($"[LumiWorld Save] Đã lưu lên server, revision {result.revision}.");
            yield break;
        }

        if (error != null && error.Code == "SAVE_CONFLICT")
        {
            Debug.LogWarning("[LumiWorld Save] Máy khác đã lưu sau. Dùng bản trên server và tải lại scene.");
            yield return ReloadFromServer(id);
            yield break;
        }

        pending = true;
        nextRetryTime = Time.unscaledTime + RetrySeconds;
        Debug.LogWarning($"[LumiWorld Save] Chưa gửi được save lên server ({error}). Sẽ thử lại sau {RetrySeconds} giây.");
    }

    private IEnumerator ReloadFromServer(string id)
    {
        string body = null;
        ApiError error = null;
        yield return ApiClient.GetText(SavesPath, true, text => body = text, err => error = err);

        if (body == null && error != null && error.StatusCode == 404)
        {
            // Server không còn save (database bị xoá hoặc reset): gửi lại bản máy như lần lưu đầu tiên
            Debug.LogWarning("[LumiWorld Save] Server không còn save của tài khoản này. Gửi lại bản trên máy.");
            PlayerPrefs.DeleteKey(RevisionKey(id));
            PlayerPrefs.Save();
            pending = true;
            nextRetryTime = Time.unscaledTime + RetrySeconds;
            yield break;
        }

        if (body == null)
        {
            // Giữ bản máy và thử gửi lại sau, không mất thay đổi
            Debug.LogWarning($"[LumiWorld Save] Không tải được bản server ({error}). Giữ nguyên bản trên máy.");
            pending = true;
            nextRetryTime = Time.unscaledTime + RetrySeconds;
            yield break;
        }

        // Bản server thắng nên thay đổi chưa gửi trên máy bị bỏ.
        // Chặn ghi trước khi ghi file: scene chỉ tải lại ở frame sau, LateUpdate và OnDestroy frame này không được ghi đè.
        SavesSuspended = true;
        if (!ApplySafely(id, body, true))
        {
            SavesSuspended = false;
            pending = true;
            nextRetryTime = Time.unscaledTime + RetrySeconds;
            yield break;
        }

        ClearPending(id);
        pending = false;
        // SavesSuspended vẫn bật tới khi scene tải lại xong (sceneLoaded), vì object của scene này còn giữ đảo cũ
        yield return DropStaleRuntimeState();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    /// <summary>
    /// Sau khi ghi bản server xuống máy: hủy các dịch vụ sống xuyên scene (ví, kho, đơn hàng, kinh tế,
    /// thành tựu, chăm thú, chế biến) để chúng nạp lại từ file mới, thay vì giữ số cũ trong bộ nhớ rồi ghi đè lên.
    /// Gọi khi SavesSuspended đang bật: OnDestroy của EconomySaveSystem không ghi gì. Đợi một frame để Destroy chạy xong.
    /// </summary>
    private static IEnumerator DropStaleRuntimeState()
    {
        DestroyAccountRuntimeState();
        yield return null;
        Debug.Log("[LumiWorld Save] Đã bỏ dữ liệu kinh tế cũ trong bộ nhớ; lần dùng tới sẽ nạp lại từ bản server.");
    }

    // Ghi file từ server; lỗi định dạng chỉ ghi log để game vẫn chạy bằng bản trên máy.
    // Trả về true nếu đã ghi file.
    private static bool ApplySafely(string id, string body, bool force)
    {
        try
        {
            return ApplyServer(id, body, force);
        }
        catch (Exception ex)
        {
            Debug.LogError($"[LumiWorld Save] Save từ server không đọc được: {ex.Message}. Giữ nguyên bản trên máy.");
            return false;
        }
    }

    /// <summary>Ghi world và economy từ server nếu cần. Trả về false nếu bản máy đã khớp với server.</summary>
    private static bool ApplyServer(string id, string body, bool force)
    {
        SaveHeader header = JsonUtility.FromJson<SaveHeader>(body);
        bool hasLocal = File.Exists(FilePath("world_", id));
        if (!force && hasLocal && LocalRevision(id) == header.revision) return false;

        string world = JsonSlice.ObjectField(body, "world");
        string economy = JsonSlice.ObjectField(body, "economy");
        if (world == null || economy == null)
            throw new InvalidDataException("thiếu world hoặc economy");

        WriteAtomic(FilePath("world_", id), world);
        WriteAtomic(FilePath("economy_", id), economy);
        SetLocalRevision(id, header.revision);

        Debug.Log($"[LumiWorld Save] Đã tải save revision {header.revision} từ server về máy.");
        return true;
    }

    private static void WriteAtomic(string path, string text)
    {
        // Ghi file tạm rồi mới thay file chính, như các store lưu khác
        string temp = path + ".tmp";
        File.WriteAllText(temp, text);

        if (File.Exists(path))
            File.Replace(temp, path, path + ".bak");
        else
            File.Move(temp, path);
    }

    private static string FilePath(string prefix, string playerId)
    {
        string owner = string.IsNullOrEmpty(playerId) ? SaveSlot.GuestId : playerId;
        foreach (char invalid in System.IO.Path.GetInvalidFileNameChars())
        {
            owner = owner.Replace(invalid, '_');
        }

        return System.IO.Path.Combine(Application.persistentDataPath, prefix + owner + ".json");
    }

    // Revision của bản đã đồng bộ lần cuối trên máy này, -1 nếu chưa đồng bộ lần nào
    private static long LocalRevision(string id)
    {
        string text = PlayerPrefs.GetString(RevisionKey(id), "");
        return long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long revision) ? revision : -1;
    }

    private static void SetLocalRevision(string id, long revision)
    {
        PlayerPrefs.SetString(RevisionKey(id), revision.ToString(CultureInfo.InvariantCulture));
        PlayerPrefs.Save();
    }

    private static void ClearPending(string id)
    {
        if (PlayerPrefs.GetInt(PendingKey(id), 0) == 0) return;

        PlayerPrefs.DeleteKey(PendingKey(id));
        PlayerPrefs.Save();
    }

    private static string RevisionKey(string id) => "SaveRevision_" + id;
    private static string PendingKey(string id) => "SavePending_" + id;
}
