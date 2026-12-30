using System;
using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Use the verified player's cloud revision. Unsent data from a previous session is kept for review.
/// </summary>
public class SaveSync : MonoBehaviour
{
    private const float MinUploadInterval = 1f;
    private const float RetrySeconds = 2f;
    public const int MaxSaveBytes = 1024 * 1024;
    public const string SaveTooLargeMessage =
        "Your island save exceeds the 1 MiB cloud limit and was not uploaded. Your latest progress is safe on this computer. Remove some placed items or free inventory space, then try again.";
    private const string SavesPath = "/api/v1/saves/me";

    private static SaveSync instance;

    private bool pending;
    private bool uploading;
    private bool resetting;
    private bool oversizedBlocked;
    private bool oversizedNoticeShown;
    private long localWrite, confirmedWrite, uncertainWrite, logoutWrite;
    private string uncertainId;
    private float nextRetryTime;

    public static bool IsOversizedBlocked => instance != null && instance.oversizedBlocked;

    public static bool IsSaveTooLargeError(ApiError error)
    {
        return error != null && (error.StatusCode == 413 || string.Equals(error.Code, "SAVE_TOO_LARGE", StringComparison.Ordinal));
    }

    public static bool IsPayloadOversized(string jsonBody)
    {
        return !string.IsNullOrEmpty(jsonBody) && System.Text.Encoding.UTF8.GetByteCount(jsonBody) > MaxSaveBytes;
    }

    /// <summary>Returns the most recent SessionReview folder containing an unsynced backup for the player, or null.</summary>
    public static string GetLatestReviewFolder(string playerId)
    {
        if (string.IsNullOrEmpty(playerId)) return null;
        try
        {
            string root = Path.Combine(Application.persistentDataPath, "SessionReview");
            if (!Directory.Exists(root)) return null;
            string latest = null;
            DateTime latestTime = DateTime.MinValue;
            foreach (string file in Directory.GetFiles(root, "review.json", SearchOption.AllDirectories))
            {
                string json = File.ReadAllText(file);
                if (!json.Contains($"\"playerId\": \"{playerId}\"") && !json.Contains($"\"playerId\":\"{playerId}\""))
                    continue;
                DateTime t = File.GetLastWriteTimeUtc(file);
                if (t >= latestTime)
                {
                    latestTime = t;
                    latest = Path.GetDirectoryName(file);
                }
            }
            return latest;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private void BlockOversizedSave()
    {
        oversizedBlocked = true;
        if (!oversizedNoticeShown)
        {
            oversizedNoticeShown = true;
            GameDialogUI.ShowNotice(SaveTooLargeMessage);
        }
        Debug.LogWarning("[LumiWorld Save] Cloud save refused: payload exceeds 1 MiB limit. Local copy retained.");
    }

    /// <summary>
    /// true từ lúc ghi bản server xuống máy (sau 409) cho tới khi scene tải lại xong. Trong lúc này
    /// WorldSaveSystem và EconomySaveSystem không ghi trạng thái cũ còn trong bộ nhớ đè lên file vừa tải về.
    /// </summary>
    private static bool suspended;
    public static bool SavesSuspended
    {
        get => suspended || SessionGuard.Blocked ||
            (!string.IsNullOrEmpty(AuthSession.AccessToken) && (!GameSession.WorldLoaded || !AuthSession.IsLoggedIn));
        private set => suspended = value;
    }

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

        int epoch = GameSession.Epoch;
        string id = SaveSlot.PlayerId;
        string body = null;
        ApiError error = null;
        yield return ApiClient.GetText(SavesPath, true, text => body = text, err => error = err);

        if (epoch != GameSession.Epoch) yield break;
        if (!string.IsNullOrEmpty(body))
            done?.Invoke(CloudSaveState.Exists);
        else if (error?.Code == "SAVE_NOT_FOUND" && error.StatusCode == 404)
            done?.Invoke(HasLocalWorld(id) || NeedsReview(id) ? CloudSaveState.Unknown : CloudSaveState.Missing);
        else
            done?.Invoke(CloudSaveState.Unknown);
    }

    /// <summary>True when this computer holds a world file for the account.</summary>
    public static bool HasLocalWorld(string playerId) => File.Exists(FilePath("world_", playerId));

    [Serializable]
    private class SaveHeader
    {
        public long revision;
        public string sharing;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;
        suspended = false;

        var go = new GameObject("SaveSync");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SaveSync>();
        SceneManager.sceneLoaded += (scene, mode) => SavesSuspended = false;
        AuthSession.AccountChanging -= HandleAccountChanging;
        AuthSession.AccountChanging += HandleAccountChanging;
    }

    private static void HandleAccountChanging()
    {
        // Never flush runtime state after the ownership fence has changed.
        if (VisitSession.Active) VisitSession.End();
        if (instance != null)
        {
            instance.StopAllCoroutines();
            instance.pending = instance.uploading = instance.resetting = false;
            instance.oversizedBlocked = instance.oversizedNoticeShown = false;
            instance.nextRetryTime = 0f;
            instance.localWrite = instance.confirmedWrite = instance.logoutWrite = 0;
            instance.uncertainId = null;
        }
        if (!string.IsNullOrEmpty(AuthSession.PlayerId)) PreservePending(AuthSession.PlayerId);
        DestroyAccountRuntimeState();
    }

    internal static bool CanReplay(string playerId, long generation)
    {
        if (!GameSession.Ready || SavesSuspended) return false;
        if (generation > 0 && playerId == AuthSession.PlayerId && generation == AuthSession.Generation) return true;
        // Keep unresolved reservations for reconciliation. Never refund or submit from a different grant.
        PlayerPrefs.SetInt("ReviewSave_" + AuthSession.PlayerId, 1);
        return false;
    }

    private static string GenerationKey(string id) => "SaveGeneration_" + id;
    public static bool NeedsReview(string id) =>
        PlayerPrefs.GetInt("ReviewSave_" + id, 0) != 0 || PlayerPrefs.GetInt(PendingKey(id), 0) != 0;

    [Serializable] private class ReviewInfo
    {
        public string playerId;
        public long generation, revision;
        public bool needsReview = true;
    }

    private static bool PreservePending(string id)
    {
        if (PlayerPrefs.GetInt(PendingKey(id), 0) == 0) return true;
        try
        {
            long.TryParse(PlayerPrefs.GetString(GenerationKey(id), "0"), out long generation);
            var info = new ReviewInfo { playerId = id, generation = generation, revision = LocalRevision(id) };
            string folder = Path.Combine(Application.persistentDataPath, "SessionReview", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            bool copied = false;
            foreach (string prefix in new[] { "world_", "economy_" })
            {
                var path = FilePath(prefix, id);
                if (!File.Exists(path)) continue;
                File.Copy(path, Path.Combine(folder, Path.GetFileName(path)));
                copied = true;
            }
            if (!copied) return false;
            File.WriteAllText(Path.Combine(folder, "review.json"), JsonUtility.ToJson(info, true));
            PlayerPrefs.SetInt("ReviewSave_" + id, 1);
            ClearPending(id);
            if (instance != null) instance.pending = false;
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("Could not preserve unsynced files: " + e.GetType().Name);
            return false;
        }
    }

    /// <summary>Đánh dấu save đã đổi. Gọi được từ bất kỳ đâu; chỉ có tác dụng khi đăng nhập bằng tài khoản.</summary>
    public static void QueueUpload()
    {
        if (instance == null || !SaveSlot.IsAccount || SavesSuspended || GameSession.Ending) return;

        instance.pending = true;
        instance.oversizedBlocked = false;
        instance.localWrite++;

        // Ghi nhớ còn bản chưa gửi, phòng khi thoát game trước khi kịp gửi
        string key = PendingKey(SaveSlot.PlayerId);
        if (PlayerPrefs.GetInt(key, 0) == 0)
        {
            PlayerPrefs.SetString(GenerationKey(SaveSlot.PlayerId), AuthSession.Generation.ToString(CultureInfo.InvariantCulture));
            PlayerPrefs.SetInt(key, 1);
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// Gửi ngay save đang chờ, dùng trước khi đọc dữ liệu từ server như bảng xếp hạng.
    /// Không gửi được hoặc quá timeoutSeconds thì thôi, không chặn người gọi.
    /// </summary>
    public static IEnumerator FlushPendingUpload(float timeoutSeconds = 8f)
    {
        if (instance == null || !SaveSlot.IsAccount || !AuthSession.IsLoggedIn) yield break;
        int epoch = GameSession.Epoch;
        float deadline = Time.unscaledTime + timeoutSeconds;
        while (instance != null && instance.uploading && epoch == GameSession.Epoch && Time.unscaledTime < deadline)
            yield return null;
        if (instance == null || epoch != GameSession.Epoch || Time.unscaledTime >= deadline) yield break;
        if (!instance.pending || SavesSuspended || !GameSession.Ready || instance.resetting) yield break;
        yield return instance.Upload();
    }

    public static IEnumerator PullBeforePlay(Action done, Action failed = null)
    {
        if (!SaveSlot.IsAccount || instance == null) { failed?.Invoke(); yield break; }
        int epoch = GameSession.Epoch;
        string id = AuthSession.PlayerId;
        yield return GameSession.Verify(true);
        if (epoch != GameSession.Epoch) yield break;
        if (!GameSession.Verified) { failed?.Invoke(); yield break; }
        while (instance.uploading && epoch == GameSession.Epoch) yield return null;
        if (epoch != GameSession.Epoch) yield break;
        if (instance.pending && GameSession.WorldLoaded) yield return instance.Upload();
        if (epoch != GameSession.Epoch) yield break;
        if (instance.pending) { failed?.Invoke(); yield break; }

        string body = null;
        yield return ApiClient.GetText(SavesPath, true, text => body = text, _ => { });
        if (epoch != GameSession.Epoch) yield break;
        if (body == null || !PreservePending(id)) { failed?.Invoke(); yield break; }
        SavesSuspended = true;
        if (!ApplySafely(id, body, true))
        {
            SavesSuspended = false;
            failed?.Invoke();
            yield break;
        }
        yield return DropStaleRuntimeState();
        if (epoch != GameSession.Epoch) yield break;
        SavesSuspended = false;
        GameSession.WorldReady();
        done?.Invoke();
    }

    // Only reuse the checkpoint while the same island is paused in the confirmation dialog.
    internal static bool CaptureForLogout(WorldSaveSystem checkpoint = null)
    {
        if (!GameSession.WorldLoaded || WorldLaunch.IsVisit || VisitSession.Active) return true;
        if (instance == null || SavesSuspended || instance.resetting) return false;
        var world = WorldSaveSystem.Instance;
        if (world != null && !world.CanSaveForLogout) return false;
        if (EconomySaveSystem.HasInstance &&
            (!EconomySaveSystem.Instance.CanSaveForLogout || !EconomySaveSystem.Instance.SaveNow())) return false;
        if (world != null && (world != checkpoint || world.HasUnsavedChanges) && !world.SaveNow()) return false;
        if (instance.pending)
        {
            instance.logoutWrite = instance.localWrite;
            if (instance.uncertainId == null) instance.nextRetryTime = 0;
        }
        return true;
    }

    public static IEnumerator Logout(Action<bool> done, Action<string> blocked = null,
        WorldSaveSystem checkpoint = null)
    {
        int epoch = GameSession.Epoch;
        if (GameSession.Ending || SessionGuard.Blocked) yield break;
        if (!CaptureForLogout(checkpoint))
        {
            blocked?.Invoke("Could not save your island. You are still signed in. Check your save and try again.");
            yield break;
        }

        if (instance != null && GameSession.WorldLoaded)
        {
            // A PUT can already be in flight. Its acknowledgement covers only the write it sent.
            long target = LocalWrite;
            while (instance.uploading && epoch == GameSession.Epoch) yield return null;
            if (epoch != GameSession.Epoch || SavesSuspended) yield break;
            if (instance.pending && !GameSession.Ready)
                yield return GameSession.Verify();
            if (epoch != GameSession.Epoch || SavesSuspended) yield break;
            if (instance.pending) yield return instance.Upload();
            if (epoch != GameSession.Epoch || SavesSuspended) yield break;

            // Never clear a session on a timeout, a lost acknowledgement or a newer local write.
            bool ownIsland = !WorldLaunch.IsVisit && !VisitSession.Active;
            if (WaitingForCloud || !Confirmed(target) || instance.uncertainId != null ||
                (ownIsland && WorldSaveSystem.Instance != null && WorldSaveSystem.Instance.HasUnsavedChanges) ||
                (ownIsland && EconomySaveSystem.HasInstance && EconomySaveSystem.Instance.HasUnsavedChanges))
            {
                blocked?.Invoke("Your latest save is not confirmed. You are still signed in. Check your connection and try again.");
                yield break;
            }
        }
        if (epoch != GameSession.Epoch) yield break;
        GameSession.BeginLogout();
        epoch = GameSession.Epoch;
        bool confirmed = false;
        ApiError failure = null;
        SavesSuspended = true;
        yield return ApiClient.SessionCall("logout-current", AuthSession.AccessToken, "{}",
            _ => confirmed = true, error => failure = error);
        if (epoch != GameSession.Epoch) yield break;
        if (failure?.Code == "GAME_SESSION_REPLACED" || failure?.Code == "ACCOUNT_SUSPENDED")
        {
            SessionGuard.Reject(failure);
            yield break;
        }
        AuthSession.LogOut();
        yield return null;
        SavesSuspended = false;
        done(confirmed);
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
        int epoch = GameSession.Epoch;
        yield return GameSession.Verify(true);
        if (epoch != GameSession.Epoch) yield break;
        if (!GameSession.Verified) { done(false, "Cannot verify game session."); yield break; }
        instance.resetting = true;
        // A previous save must finish before we read the revision to replace.
        while (instance.uploading) yield return null;
        string id = SaveSlot.PlayerId;
        string current = null;
        ApiError readError = null;
        yield return ApiClient.GetText(SavesPath, true, text => current = text, error => readError = error);
        if (epoch != GameSession.Epoch) yield break;
        if (current == null && (readError?.Code != "SAVE_NOT_FOUND" || readError.StatusCode != 404))
        {
            instance.resetting = false;
            done?.Invoke(false, "Could not check your cloud save on the server. Your existing world has been kept.");
            yield break;
        }

        if (firstWorldOnly && (current != null || HasLocalWorld(id) || NeedsReview(id)))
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
        if (epoch != GameSession.Epoch) yield break;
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
        instance.localWrite = instance.confirmedWrite = 0;
        instance.uncertainId = null;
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
        yield return null;
        if (epoch != GameSession.Epoch) yield break;
        GameSession.WorldReady();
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

    private void OnApplicationFocus(bool focused) => GameSession.Recheck();
    private void OnApplicationPause(bool paused) => GameSession.Recheck();

    private bool quitting, allowExit;
    private void OnEnable() => Application.wantsToQuit += WantsToQuit;
    private void OnDisable() => Application.wantsToQuit -= WantsToQuit;

    private bool WantsToQuit()
    {
        if (quitting && !allowExit) return false;
        if (allowExit || Application.isEditor || !SaveSlot.IsAccount || !GameSession.WorldLoaded ||
            SessionGuard.Blocked || GameSession.Ending || !AuthSession.IsLoggedIn) return true;
        quitting = true;
        StartCoroutine(FinishAndQuit());
        return false;
    }

    private IEnumerator FinishAndQuit()
    {
        int epoch = GameSession.Epoch;
        bool confirmed = false;
        yield return FlushForExit(ok => confirmed = ok);
        if (epoch != GameSession.Epoch) { quitting = false; yield break; }
        if (confirmed) { ExitNow(); yield break; }
        GameDialogUI.ShowConfirm("Server has not confirmed your latest save. Quit anyway?",
            ExitNow, () => quitting = false, "Save pending", "Quit anyway", "Keep playing");
    }

    internal IEnumerator FlushForExit(Action<bool> done)
    {
        int epoch = GameSession.Epoch;
        bool captured = !SavesSuspended;
        if (!WorldLaunch.IsVisit && WorldSaveSystem.Instance != null) captured &= WorldSaveSystem.Instance.SaveNow();
        if (EconomySaveSystem.HasInstance) captured &= EconomySaveSystem.Instance.SaveNow();
        long target = localWrite;
        nextRetryTime = 0;
        float until = Time.realtimeSinceStartup + 12;
        yield return null;
        while (captured && epoch == GameSession.Epoch && (!Confirmed(target) || WaitingForCloud) && Time.realtimeSinceStartup < until)
            yield return null;
        done(captured && epoch == GameSession.Epoch && Confirmed(target) && !WaitingForCloud);
    }

    private void ExitNow()
    {
        allowExit = true;
        Application.Quit();
    }

    // The first change schedules an immediate write. Later changes never move the deadline.
    // At most one request is in flight. A continuous stream is coalesced to one PUT per second.
    private void Update()
    {
        if (GameSession.Due) StartCoroutine(GameSession.Verify());
        if (SavesSuspended || !GameSession.Ready || !pending || uploading || resetting || oversizedBlocked) return;
        if (Time.unscaledTime < nextRetryTime || !AuthSession.IsLoggedIn) return;
        StartCoroutine(Upload());
    }

    internal static long LocalWrite => instance != null ? instance.localWrite : 0;
    internal static bool Confirmed(long write) => instance != null && instance.confirmedWrite >= write;
    public static bool WaitingForCloud => instance != null && (instance.pending || instance.uploading);

    private IEnumerator Upload()
    {
        if (uploading || !pending || SavesSuspended || !GameSession.Ready) yield break;
        int epoch = GameSession.Epoch;
        uploading = true;
        try { yield return UploadOnce(epoch); }
        finally { if (epoch == GameSession.Epoch) uploading = false; }
    }

    private IEnumerator UploadOnce(int epoch)
    {
        string id = SaveSlot.PlayerId;
        if (id != AuthSession.PlayerId) yield break;
        string world, economy;
        try
        {
            world = File.ReadAllText(FilePath("world_", id)).Trim();
            economy = File.ReadAllText(FilePath("economy_", id));
            if (world.Length < 2 || world[0] != '{' || world[world.Length - 1] != '}')
                throw new IOException("Incomplete world save");
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            nextRetryTime = Time.unscaledTime + RetrySeconds;
            Debug.LogWarning("[LumiWorld Save] Local save not ready. Retrying.");
            yield break;
        }

        // If the server committed but the response was lost, recover that exact revision
        // before posting newer edits. Never infer success from the revision number alone.
        if (uncertainId != null)
        {
            yield return ReloadFromServer(id);
            if (epoch != GameSession.Epoch || uncertainId != null || !pending || !GameSession.Ready || SavesSuspended) yield break;
            // Re-read the files on the next tick; state may have changed during the GET.
            nextRetryTime = 0;
            yield break;
        }
        long baseRevision = Math.Max(LocalRevision(id), 0);
        long sending = localWrite;
        string writeId = Guid.NewGuid().ToString("N");
        string stamped = world.Substring(0, world.Length - 1) + ",\"syncWriteId\":\"" + writeId + "\"}";
        string info = "";
        if (!WorldLaunch.IsVisit && WorldSaveSystem.Instance != null)
        {
            if (ScoreManager.Instance != null)
                info += ",\"islandScore\":" + ScoreManager.Instance.CurrentScore.ToString(CultureInfo.InvariantCulture);
            string region = WorldShareService.ResolveLocalHighestIslandId();
            if (!string.IsNullOrEmpty(region) && System.Text.RegularExpressions.Regex.IsMatch(region, @"\A[a-zA-Z0-9_-]{1,64}\z"))
                info += ",\"islandRegion\":\"" + region + "\"";
        }
        string body = "{\"baseRevision\":" + baseRevision.ToString(CultureInfo.InvariantCulture) + info +
                      ",\"world\":" + stamped + ",\"economy\":" + economy + "}";
        // The local files are pretty-printed. In valid JSON a literal line break cannot be
        // inside a string, so trimming only the edges of each line preserves all values.
        if (sending == logoutWrite && body.IndexOf('\n') >= 0)
        {
            var compact = new System.Text.StringBuilder(body.Length);
            using var lines = new StringReader(body);
            while (lines.ReadLine() is string line) compact.Append(line.Trim(' ', '\t'));
            body = compact.ToString();
        }
        if (IsPayloadOversized(body))
        {
            BlockOversizedSave();
            yield break;
        }
        nextRetryTime = Time.unscaledTime + MinUploadInterval;
        string ack = null;
        ApiError error = null;
        yield return ApiClient.PutRaw(SavesPath, body, true, text => ack = text, err => error = err);
        if (epoch != GameSession.Epoch || id != AuthSession.PlayerId || SessionGuard.Blocked) yield break;

        SaveHeader result = null;
        if (!string.IsNullOrEmpty(ack))
        {
            try { result = JsonUtility.FromJson<SaveHeader>(ack); }
            catch (ArgumentException) { }
        }
        if (result != null && result.revision == baseRevision + 1)
        {
            Confirm(id, result.revision, sending);
            if (result.sharing == "invalid")
                Debug.LogWarning("[LumiWorld Save] Private save confirmed. Shared snapshot exceeds limits or is invalid.");
            yield break;
        }
        if (IsSaveTooLargeError(error))
        {
            BlockOversizedSave();
            yield break;
        }
        if (error != null && error.Code == "SAVE_CONFLICT")
        {
            yield return ReloadFromServer(id);
            yield break;
        }
        if (error == null || error.IsNetworkError || error.StatusCode >= 500)
        {
            uncertainId = writeId;
            uncertainWrite = sending;
        }
        nextRetryTime = Time.unscaledTime + RetrySeconds;
        Debug.LogWarning($"[LumiWorld Save] Unconfirmed write ({error}). Will retry.");
    }

    [Serializable] private class SaveStamp { public string syncWriteId; }
    private void Confirm(string id, long revision, long write)
    {
        SetLocalRevision(id, revision);
        uncertainId = null;
        oversizedBlocked = false;
        oversizedNoticeShown = false;
        confirmedWrite = write;
        pending = localWrite > write;
        if (!pending) ClearPending(id);
        Debug.Log($"[LumiWorld Save] Đã lưu lên server, revision {revision}.");
    }

    private IEnumerator ReloadFromServer(string id)
    {
        int epoch = GameSession.Epoch;
        string body = null;
        ApiError error = null;
        yield return ApiClient.GetText(SavesPath, true, text => body = text, err => error = err);

        if (epoch != GameSession.Epoch || id != AuthSession.PlayerId || SessionGuard.Blocked) yield break;
        if (body == null)
        {
            if (error?.StatusCode == 404 && LocalRevision(id) == 0) uncertainId = null;
            nextRetryTime = Time.unscaledTime + RetrySeconds;
            yield break;
        }
        if (uncertainId != null)
        {
            var remote = JsonUtility.FromJson<SaveHeader>(body);
            if (remote.revision == LocalRevision(id))
            {
                uncertainId = null;
                yield break;
            }
            var stamp = JsonUtility.FromJson<SaveStamp>(JsonSlice.ObjectField(body, "world"));
            if (remote.revision == LocalRevision(id) + 1 && stamp?.syncWriteId == uncertainId)
            {
                Confirm(id, remote.revision, uncertainWrite);
                yield break;
            }
        }
        if (!PreservePending(id))
        {
            // A conflict is never permission to recreate a missing save from this device.
            pending = false;
            SessionGuard.Reject(ApiError.FromResponse(409, "{\"code\":\"SAVE_REVIEW\"}"));
            yield break;
        }

        // Chặn ghi trước khi ghi file: scene chỉ tải lại ở frame sau, LateUpdate và OnDestroy frame này không được ghi đè.
        SavesSuspended = true;
        if (!ApplySafely(id, body, true))
        {
            SavesSuspended = false;
            pending = false;
            SessionGuard.Reject(ApiError.FromResponse(409, "{\"code\":\"SAVE_REVIEW\"}"));
            yield break;
        }

        ClearPending(id);
        uncertainId = null;
        pending = false;
        // SavesSuspended vẫn bật tới khi scene tải lại xong (sceneLoaded), vì object của scene này còn giữ đảo cũ
        yield return DropStaleRuntimeState();
        if (epoch != GameSession.Epoch) yield break;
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
        if (header == null || header.revision < 1) throw new InvalidDataException("invalid revision");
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
