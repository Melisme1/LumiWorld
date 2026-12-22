using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Quản lý âm thanh toàn diện cho LumiWorld:
/// - Nhạc nền (BGM):
///   + Màn chơi chính (MapBuilding / Ingame): phát luân phiên 5 bài ingame1..ingame5.
///   + Màn hình bản đồ thế giới (WorldMap): phát bài worldmap (Cozy Café Groove).
///   + Tất cả các màn hình khác (Login, MainMenu, VisitWorld, Loading...): phát bài waitgame.
/// - Hiệu ứng âm thanh (SFX):
///   + Tiếng "tít" (PlayClick): tự động gắn cho TẤT CẢ nút bấm trong toàn bộ game.
///   + Tiếng "xoạc" (PlayPlace): khi đặt môi trường / terrain lên bản đồ.
///   + Tiếng "tắc" (PlayCard): khi thả / dùng thẻ bài.
/// - Lưu trữ âm lượng vào PlayerPrefs và đồng bộ tức thì với GameSettingsUI.
/// </summary>
[DefaultExecutionOrder(-300)]
public class GameAudioManager : MonoBehaviour
{
    private static GameAudioManager instance;
    private static bool isShuttingDown;
    public static bool HasInstance => instance != null && !isShuttingDown;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        instance = null;
        isShuttingDown = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void BootstrapOnStartup()
    {
        _ = Instance;
    }

    public static GameAudioManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindAnyObjectByType<GameAudioManager>();
                if (instance == null && !isShuttingDown && Application.isPlaying)
                {
                    GameObject go = new GameObject("GameAudioManager");
                    instance = go.AddComponent<GameAudioManager>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
    }

    private const string PREF_MASTER_VOL = "Lumi_MasterVolume";
    private const string PREF_BGM_VOL = "Lumi_BGMVolume";
    private const string PREF_SFX_VOL = "Lumi_SFXVolume";
    private const string PREF_MUTED = "Lumi_IsMuted";

    private AudioSource bgmSource;
    private AudioSource sfxSource;
    private AudioSource creatureVoiceSource;
    private AudioSource oceanAmbientSource;
    private AudioSource stormLoopSource;
    private AudioSource fireLoopSource;
    private AudioSource droughtLoopSource;

    private AudioClip clickClip;
    private AudioClip placeClip;
    private AudioClip cardClip;
    private AudioClip coinSpendClip;
    private AudioClip creaturePlaceClip;
    private AudioClip oceanWavesClip;
    private AudioClip successRewardClip;
    private AudioClip progressionRewardClip;
    private AudioClip landExpandClip;
    private AudioClip rainShowerClip;
    private AudioClip stormLoopClip;
    private AudioClip wildfireLoopClip;
    private AudioClip droughtLoopClip;
    private readonly Dictionary<string, AudioClip> creatureVoiceClips = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);

    private float lastCoinSpendTime = -10f;
    private float lastSuccessRewardTime = -10f;
    private float lastCreatureVoiceTime = -10f;
    private float ambientCheckTimer = 0f;
    private float ambientCreatureChirpTimer = 4.5f;
    private string lastAmbientIslandId;
    private HexCameraController cachedCamController;

    private enum BgmContext
    {
        Other,
        InGame,
        WorldMap
    }

    private static readonly string[] IngameTrackNames = new string[]
    {
        "ingame1",
        "ingame2",
        "ingame3",
        "ingame4",
        "ingame5"
    };

    // Nhạc nền game theo màn hình
    private readonly AudioClip[] ingameClips = new AudioClip[5];
    private AudioClip worldmapClip;
    private AudioClip waitgameClip;

    private int currentIngameIndex = 0;
    private BgmContext currentBgmContext = BgmContext.Other;
    private bool bgmExternallyPaused = false;

    // Quản lý tự động gắn âm thanh cho tất cả Button trong game
    private readonly HashSet<Button> hookedButtons = new HashSet<Button>();
    private float buttonScanTimer = 0f;

    public float MasterVolume { get; private set; } = 1.0f;
    public float BGMVolume { get; private set; } = 0.7f;
    public float SFXVolume { get; private set; } = 0.85f;
    public bool IsMuted { get; private set; } = false;

    public event Action OnVolumeChanged;

    private void Awake()
    {
        isShuttingDown = false;
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);

        LoadSettings();
        InitializeAudioSources();
        GenerateProceduralSfx();
        LoadBgmClips();

        SceneManager.sceneLoaded += OnSceneLoaded;
        CheckCurrentScene(SceneManager.GetActiveScene().name);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (instance == this) instance = null;
    }

    private void OnApplicationQuit()
    {
        isShuttingDown = true;
    }

    private void Update()
    {
        // 1. Tự động kiểm tra bài nhạc BGM kế tiếp khi bài hiện tại chạy hết
        HandleBgmLoop();

        // 2. Tự động quét và gắn tiếng "tít" cho tất cả các Button mới xuất hiện
        buttonScanTimer -= Time.unscaledDeltaTime;
        if (buttonScanTimer <= 0f)
        {
            buttonScanTimer = 0.4f;
            HookAllSceneButtons();
        }

        // 3. Cập nhật âm thanh môi trường sóng biển và thiên tai (Bão / Cháy rừng)
        ambientCheckTimer -= Time.unscaledDeltaTime;
        if (ambientCheckTimer <= 0f)
        {
            ambientCheckTimer = 0.25f;
            UpdateAmbientAndDisasterLoops();
        }

        // 4. Tiếng kêu tự nhiên ngẫu nhiên của các sinh vật đang sống trên đảo
        UpdateAmbientCreatureChirps();
    }

    private void LoadSettings()
    {
        MasterVolume = PlayerPrefs.GetFloat(PREF_MASTER_VOL, 1.0f);
        BGMVolume = PlayerPrefs.GetFloat(PREF_BGM_VOL, 0.7f);
        SFXVolume = PlayerPrefs.GetFloat(PREF_SFX_VOL, 0.85f);
        IsMuted = PlayerPrefs.GetInt(PREF_MUTED, 0) == 1;
    }

    private void SaveSettings()
    {
        PlayerPrefs.SetFloat(PREF_MASTER_VOL, MasterVolume);
        PlayerPrefs.SetFloat(PREF_BGM_VOL, BGMVolume);
        PlayerPrefs.SetFloat(PREF_SFX_VOL, SFXVolume);
        PlayerPrefs.SetInt(PREF_MUTED, IsMuted ? 1 : 0);
        PlayerPrefs.Save();
    }

    private void InitializeAudioSources()
    {
        bgmSource = gameObject.AddComponent<AudioSource>();
        bgmSource.loop = false; // Tự chuyển bài ingame1 <-> ingame2
        bgmSource.playOnAwake = false;

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.loop = false;
        sfxSource.playOnAwake = false;

        creatureVoiceSource = gameObject.AddComponent<AudioSource>();
        creatureVoiceSource.loop = false;
        creatureVoiceSource.playOnAwake = false;
        creatureVoiceSource.spatialBlend = 0f;

        oceanAmbientSource = CreateLoopingSource();
        stormLoopSource = CreateLoopingSource();
        fireLoopSource = CreateLoopingSource();
        droughtLoopSource = CreateLoopingSource();

        ApplyVolumes();
    }

    private AudioSource CreateLoopingSource()
    {
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.loop = true;
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        return src;
    }

    public void ApplyVolumes()
    {
        float master = IsMuted ? 0f : MasterVolume;
        if (bgmSource != null) bgmSource.volume = master * BGMVolume;
        if (sfxSource != null) sfxSource.volume = master * SFXVolume;
        if (creatureVoiceSource != null) creatureVoiceSource.volume = master * SFXVolume;
        if (oceanAmbientSource != null) oceanAmbientSource.volume = master * SFXVolume * 0.42f;
        if (stormLoopSource != null) stormLoopSource.volume = master * SFXVolume * 0.42f;
        if (fireLoopSource != null) fireLoopSource.volume = master * SFXVolume * 0.42f;
        if (droughtLoopSource != null) droughtLoopSource.volume = master * SFXVolume * 0.36f;
        OnVolumeChanged?.Invoke();
    }

    public void SetMasterVolume(float vol)
    {
        MasterVolume = Mathf.Clamp01(vol);
        SaveSettings();
        ApplyVolumes();
    }

    public void SetBGMVolume(float vol)
    {
        BGMVolume = Mathf.Clamp01(vol);
        SaveSettings();
        ApplyVolumes();
    }

    public void SetSFXVolume(float vol)
    {
        SFXVolume = Mathf.Clamp01(vol);
        SaveSettings();
        ApplyVolumes();
    }

    public void SetMuted(bool muted)
    {
        IsMuted = muted;
        SaveSettings();
        ApplyVolumes();
    }

    public void ToggleMute()
    {
        SetMuted(!IsMuted);
    }

    // =========================================================
    // QUẢN LÝ NHẠC NỀN THEO SCENE
    // =========================================================

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        CheckCurrentScene(scene.name);
    }

    public void RefreshSceneBgm()
    {
        CheckCurrentScene(SceneManager.GetActiveScene().name);
    }

    private void CheckCurrentScene(string sceneName)
    {
        BgmContext newContext = BgmContext.Other;
        if (!LoadingScreen.IsShowing)
        {
            if (sceneName.Equals("MapBuilding", StringComparison.OrdinalIgnoreCase))
            {
                newContext = BgmContext.InGame;
            }
            else if (sceneName.Equals("WorldMap", StringComparison.OrdinalIgnoreCase))
            {
                newContext = BgmContext.WorldMap;
            }
        }

        if (newContext != currentBgmContext || !bgmSource.isPlaying)
        {
            currentBgmContext = newContext;
            PlayAppropriateBgm();
        }
    }

    private AudioClip GetIngameClipAt(int preferredIndex)
    {
        int count = ingameClips.Length;
        for (int offset = 0; offset < count; offset++)
        {
            int idx = (preferredIndex + offset) % count;
            if (ingameClips[idx] != null)
            {
                currentIngameIndex = idx;
                return ingameClips[idx];
            }
        }
        return waitgameClip;
    }

    private void PlayAppropriateBgm()
    {
        if (currentBgmContext == BgmContext.InGame)
        {
            // Trong màn chơi: phát luân phiên 5 bài ingame1..ingame5
            AudioClip clip = GetIngameClipAt(currentIngameIndex);
            PlayBgm(clip);
        }
        else if (currentBgmContext == BgmContext.WorldMap)
        {
            // Màn hình The World Map: phát worldmap
            PlayBgm(worldmapClip ?? waitgameClip ?? GetIngameClipAt(0));
        }
        else
        {
            // Tất cả màn hình khác (Login, MainMenu, Visit...): phát waitgame
            PlayBgm(waitgameClip ?? GetIngameClipAt(0));
        }
    }

    public void SetBgmPaused(bool paused)
    {
        bgmExternallyPaused = paused;
        if (bgmSource == null) return;
        if (paused)
        {
            if (bgmSource.isPlaying) bgmSource.Pause();
        }
        else
        {
            if (bgmSource.clip != null) bgmSource.UnPause();
            else PlayAppropriateBgm();
        }
    }

    private void HandleBgmLoop()
    {
        if (bgmExternallyPaused) return;
        if (bgmSource == null || !bgmSource.isPlaying)
        {
            if (currentBgmContext == BgmContext.InGame)
            {
                // Chuyển luân phiên qua 5 bài ingame1 -> ingame2 -> ingame3 -> ingame4 -> ingame5
                int nextIdx = (currentIngameIndex + 1) % ingameClips.Length;
                AudioClip nextClip = GetIngameClipAt(nextIdx);
                PlayBgm(nextClip);
            }
            else if (currentBgmContext == BgmContext.WorldMap)
            {
                // Lặp lại nhạc World Map
                AudioClip mapClip = worldmapClip ?? waitgameClip;
                if (mapClip != null) PlayBgm(mapClip);
            }
            else
            {
                // Lặp lại waitgame
                if (waitgameClip != null) PlayBgm(waitgameClip);
            }
        }
    }

    private void PlayBgm(AudioClip clip)
    {
        if (clip == null || bgmSource == null) return;
        bgmSource.Stop();
        bgmSource.clip = clip;
        bgmSource.Play();
    }

    private void LoadBgmClips()
    {
        // 1. Tải từ Resources/Audio trước (hoạt động cả trong Editor và bản Build)
        for (int i = 0; i < IngameTrackNames.Length; i++)
        {
            ingameClips[i] = Resources.Load<AudioClip>("Audio/" + IngameTrackNames[i]);
        }
        worldmapClip = Resources.Load<AudioClip>("Audio/worldmap");
        waitgameClip = Resources.Load<AudioClip>("Audio/waitgame");

        // 2. Nếu Unity chưa import kịp vào Resources, load trực tiếp từ file mp3 trong Assets/nhacgame
        for (int i = 0; i < IngameTrackNames.Length; i++)
        {
            if (ingameClips[i] == null)
            {
                int trackIdx = i;
                StartCoroutine(LoadStreamingAudio(IngameTrackNames[i] + ".mp3", (c) =>
                {
                    ingameClips[trackIdx] = c;
                    if (currentBgmContext == BgmContext.InGame && !bgmSource.isPlaying)
                        PlayAppropriateBgm();
                }));
            }
        }
        if (worldmapClip == null)
        {
            StartCoroutine(LoadStreamingAudio("worldmap.mp3", (c) =>
            {
                worldmapClip = c;
                if (currentBgmContext == BgmContext.WorldMap && (bgmSource == null || !bgmSource.isPlaying || bgmSource.clip != worldmapClip))
                    PlayAppropriateBgm();
            }));
        }
        if (waitgameClip == null)
        {
            StartCoroutine(LoadStreamingAudio("waitgame.mp3", (c) =>
            {
                waitgameClip = c;
                if (currentBgmContext == BgmContext.Other && !bgmSource.isPlaying)
                    PlayAppropriateBgm();
            }));
        }

        // 3. Fallback: Nếu chưa load xong clip mp3 nào, dùng procedural loop tạm thời
        bool anyLoaded = worldmapClip != null || waitgameClip != null;
        for (int i = 0; i < ingameClips.Length && !anyLoaded; i++)
            if (ingameClips[i] != null) anyLoaded = true;

        if (!anyLoaded)
        {
            AudioClip fallbackBgm = CreateBgmClip("BGM_Fallback");
            PlayBgm(fallbackBgm);
        }
    }

    private IEnumerator LoadStreamingAudio(string fileName, Action<AudioClip> onLoaded)
    {
        string fullPath = System.IO.Path.Combine(Application.dataPath, "nhacgame", fileName);
        if (!System.IO.File.Exists(fullPath)) yield break;

        string uri = "file://" + fullPath.Replace('\\', '/');
        using (UnityWebRequest www = UnityWebRequestMultimedia.GetAudioClip(uri, AudioType.MPEG))
        {
            yield return www.SendWebRequest();
            if (www.result == UnityWebRequest.Result.Success)
            {
                AudioClip clip = DownloadHandlerAudioClip.GetContent(www);
                if (clip != null)
                {
                    clip.name = fileName;
                    onLoaded?.Invoke(clip);
                }
            }
        }
    }

    // =========================================================
    // HIỆU ỨNG ÂM THANH CHO TẤT CẢ CÁC NÚT (GLOBAL BUTTON SOUND)
    // =========================================================

    private void HookAllSceneButtons()
    {
        Button[] buttons = FindObjectsByType<Button>(FindObjectsInactive.Include);
        foreach (Button btn in buttons)
        {
            if (btn == null) continue;
            if (hookedButtons.Add(btn))
            {
                btn.onClick.AddListener(PlayClick);
            }
        }
    }

    // =========================================================
    // PHÁT SFX
    // =========================================================

    /// <summary>
    /// Phát âm thanh "tít" trong trẻo khi bấm bất kỳ nút nào trong game
    /// </summary>
    public void PlayClick()
    {
        PlayOneShotClip(clickClip, 1f);
    }

    /// <summary>
    /// Phát âm thanh "xoạc" sột soạt khi đặt môi trường / terrain
    /// </summary>
    public void PlayPlace()
    {
        PlayOneShotClip(placeClip, 1f);
    }

    /// <summary>
    /// Phát âm thanh "tắc" lách cách dứt khoát khi dùng / thả thẻ bài
    /// </summary>
    public void PlayCard()
    {
        PlayOneShotClip(cardClip, 1f);
    }

    /// <summary>
    /// Phát một AudioClip UI theo đúng âm lượng SFX và trạng thái mute hiện tại.
    /// </summary>
    public void PlayOneShotClip(AudioClip clip, float volumeScale = 1f)
    {
        if (IsMuted || clip == null || sfxSource == null) return;
        sfxSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
    }

    /// <summary>Âm thanh leng keng khi tiêu / trừ Coins.</summary>
    public void PlayCoinSpend()
    {
        if (Time.unscaledTime - lastCoinSpendTime < 0.06f) return;
        lastCoinSpendTime = Time.unscaledTime;
        PlayOneShotClip(coinSpendClip, 0.9f);
    }

    /// <summary>Âm thanh ấm áp khi đặt sinh vật (Creature) xuống đảo; tự phát tiếng kêu đặc trưng nếu có.</summary>
    public void PlayCreaturePlace(string speciesOrCardId = null, string displayName = null)
    {
        PlayOneShotClip(creaturePlaceClip, 0.55f);
        if (!string.IsNullOrEmpty(ResolveCreatureVoiceKey(speciesOrCardId, displayName)))
            StartCoroutine(PlayCreatureVoiceDelayed(speciesOrCardId, displayName, 0.10f, 1.0f));
    }

    private IEnumerator PlayCreatureVoiceDelayed(string speciesOrCardId, string displayName, float delaySeconds, float volumeScale)
    {
        yield return new WaitForSecondsRealtime(delaySeconds);
        PlayCreatureVoice(speciesOrCardId, displayName, volumeScale);
    }

    /// <summary>Phát tiếng kêu đặc trưng của 10 loài sinh vật (Spriglide, Dandrift, Heathorn, Reedle, Lotelle, Rivlet, Pebbara, Fernkin, Puddleaf, Heliko).</summary>
    public bool PlayCreatureVoice(string speciesOrCardId, string displayName = null, float volumeScale = 1.0f)
    {
        if (IsMuted) return false;
        string key = ResolveCreatureVoiceKey(speciesOrCardId, displayName);
        if (string.IsNullOrEmpty(key) || !creatureVoiceClips.TryGetValue(key, out AudioClip clip) || clip == null)
            return false;

        if (Time.unscaledTime - lastCreatureVoiceTime < 0.12f)
            return true;
        lastCreatureVoiceTime = Time.unscaledTime;

        AudioSource targetSource = creatureVoiceSource != null ? creatureVoiceSource : sfxSource;
        if (targetSource == null) return false;
        targetSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
        return true;
    }

    /// <summary>Âm thanh thành công khi bắt thú, nhận thẻ mới hoặc nhận thú lai mới.</summary>
    public void PlaySuccessReward()
    {
        if (Time.unscaledTime - lastSuccessRewardTime < 0.15f) return;
        lastSuccessRewardTime = Time.unscaledTime;
        PlayOneShotClip(successRewardClip, 0.95f);
    }

    /// <summary>Âm thanh rạng rỡ khi nhận thưởng cột mốc / thành tựu tiến trình.</summary>
    public void PlayProgressionReward()
    {
        PlayOneShotClip(progressionRewardClip, 0.95f);
    }

    /// <summary>Âm thanh đầm chắc khi đặt cụm ô đất mở rộng.</summary>
    public void PlayLandExpand()
    {
        PlayOneShotClip(landExpandClip, 0.95f);
    }

    /// <summary>Âm thanh mưa rào ngắn khi đặt thẻ Rain lên bio.</summary>
    public void PlayRainShower()
    {
        PlayOneShotClip(rainShowerClip, 0.85f);
    }

    private void UpdateAmbientAndDisasterLoops()
    {
        bool allowIslandAudio = currentBgmContext == BgmContext.InGame
                             && !LoadingScreen.IsShowing
                             && !IsMuted
                             && !bgmExternallyPaused;

        SyncLoopState(oceanAmbientSource, oceanWavesClip, allowIslandAudio);

        bool hasStorm = false;
        bool hasFire = false;
        bool hasDrought = false;
        if (allowIslandAudio && LumiWorld.Acs.DisasterRuntimeManager.TryGetActive(out var drm) && drm.ActiveDisasters != null)
        {
            var list = drm.ActiveDisasters;
            for (int i = 0; i < list.Count; i++)
            {
                var d = list[i];
                if (d == null) continue;
                if (d.kind == LumiWorld.Acs.DisasterKind.Cyclone ||
                    d.kind == LumiWorld.Acs.DisasterKind.RainSquall ||
                    d.kind == LumiWorld.Acs.DisasterKind.MonsoonTempest) hasStorm = true;
                else if (d.kind == LumiWorld.Acs.DisasterKind.ForestFire) hasFire = true;
                else if (d.kind == LumiWorld.Acs.DisasterKind.Drought) hasDrought = true;
            }
        }

        SyncLoopState(stormLoopSource, stormLoopClip, hasStorm);
        SyncLoopState(fireLoopSource, wildfireLoopClip, hasFire);
        SyncLoopState(droughtLoopSource, droughtLoopClip, hasDrought);
    }

    private void UpdateAmbientCreatureChirps()
    {
        bool allowIslandAudio = currentBgmContext == BgmContext.InGame
                             && !LoadingScreen.IsShowing
                             && !IsMuted
                             && !bgmExternallyPaused;
        if (!allowIslandAudio)
        {
            if (creatureVoiceSource != null && creatureVoiceSource.isPlaying)
                creatureVoiceSource.Stop();
            return;
        }

        if (cachedCamController == null)
            cachedCamController = FindAnyObjectByType<HexCameraController>();

        Vector3 camFocusPos = Vector3.zero;
        bool hasCamFocus = cachedCamController != null && cachedCamController.TryGetGroundFocus(out camFocusPos);
        if (!hasCamFocus)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                camFocusPos = cam.transform.position;
                hasCamFocus = true;
            }
        }

        var islandMgr = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
        string currentIslandId = null;
        if (islandMgr != null)
        {
            string focusedRegion = (cachedCamController != null && cachedCamController.TryGetGroundFocus(out Vector3 focusWorld))
                ? islandMgr.IslandAt(HexMetrics.WorldToHex(focusWorld))
                : null;
            currentIslandId = !string.IsNullOrEmpty(focusedRegion) ? focusedRegion : islandMgr.ActiveIslandId;

            if (!string.Equals(currentIslandId, lastAmbientIslandId, StringComparison.Ordinal))
            {
                lastAmbientIslandId = currentIslandId;
                if (creatureVoiceSource != null && creatureVoiceSource.isPlaying)
                    creatureVoiceSource.Stop();
                ambientCreatureChirpTimer = Mathf.Min(ambientCreatureChirpTimer, 2.5f);
            }
        }

        ambientCreatureChirpTimer -= Time.unscaledDeltaTime;
        if (ambientCreatureChirpTimer > 0f) return;

        ambientCreatureChirpTimer = UnityEngine.Random.Range(8.5f, 14.5f);

        if (!LumiWorld.Acs.HabitatRuntimeManager.TryGetActive(out var hm) || hm.Habitats == null)
            return;

        const float maxCamDistanceSq = 38f * 38f;
        var voicedSpecies = new List<string>();
        var habitats = hm.Habitats;
        for (int h = 0; h < habitats.Count; h++)
        {
            var hab = habitats[h];
            if (hab?.residents == null || hab.residents.Count == 0) continue;
            if (hab.members == null || hab.members.Count == 0) continue;

            // Chỉ lấy sinh vật thuộc đúng island mà camera đang lia tới
            if (islandMgr != null && !string.IsNullOrEmpty(currentIslandId))
            {
                string habRegion = islandMgr.IslandAt(hab.members[0].hex);
                if (!string.Equals(habRegion, currentIslandId, StringComparison.Ordinal))
                    continue;
            }

            // Nếu camera đang lia ra ngoài biển xa đảo (hoặc ở Visit mode), bỏ qua sinh vật ở xa
            if (hasCamFocus)
            {
                Vector3 habPos = HexMetrics.HexToWorldPosition(hab.members[0].hex, 0f);
                float dx = habPos.x - camFocusPos.x;
                float dz = habPos.z - camFocusPos.z;
                if (dx * dx + dz * dz > maxCamDistanceSq)
                    continue;
            }

            for (int r = 0; r < hab.residents.Count; r++)
            {
                var res = hab.residents[r];
                if (res == null || string.IsNullOrEmpty(res.speciesId)) continue;
                if (!string.IsNullOrEmpty(ResolveCreatureVoiceKey(res.speciesId, null)))
                    voicedSpecies.Add(res.speciesId);
            }
        }

        if (voicedSpecies.Count == 0) return;
        string chosen = voicedSpecies[UnityEngine.Random.Range(0, voicedSpecies.Count)];
        PlayCreatureVoice(chosen, null, 0.58f);
    }

    private static void SyncLoopState(AudioSource src, AudioClip clip, bool shouldPlay)
    {
        if (src == null || clip == null) return;
        if (shouldPlay)
        {
            if (src.clip != clip) src.clip = clip;
            if (!src.isPlaying) src.Play();
        }
        else if (src.isPlaying)
        {
            src.Stop();
        }
    }

    // =========================================================
    // TẠO SFX BẰNG CODE (PROCEDURAL AUDIO)
    // =========================================================

    private void GenerateProceduralSfx()
    {
        clickClip = CreateClickClip("SFX_Click_Tach");
        placeClip = CreatePlaceClip("SFX_Place_Xoac");
        cardClip = CreateCardClip("SFX_Card_Tac");
        coinSpendClip = CreateCoinSpendClip("SFX_Coin_Spend");
        creaturePlaceClip = CreateCreaturePlaceClip("SFX_Creature_Place");
        oceanWavesClip = CreateOceanWavesClip("AMB_Ocean_Gentle");
        successRewardClip = CreateSuccessRewardClip("SFX_Success_Reward");
        progressionRewardClip = CreateProgressionRewardClip("SFX_Progression_Reward");
        landExpandClip = CreateLandExpandClip("SFX_Land_Expand");
        rainShowerClip = CreateRainOrStormClip("SFX_Rain_Shower", 0.90f, 0.72f, seamlessLoop: false);
        stormLoopClip = CreateRainOrStormClip("AMB_Storm_Loop", 4.0f, 1.0f, seamlessLoop: true);
        wildfireLoopClip = CreateWildfireClip("AMB_Wildfire_Loop", 4.0f);
        droughtLoopClip = CreateDroughtClip("AMB_Drought_Loop", 4.0f);
        BuildCreatureVoiceClips();
    }

    private AudioClip CreateClickClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.045f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float progress = (float)i / sampleCount;

            // Tiếng "tách" lách cách dứt khoát, thanh thoát, đầm tay
            float freq = Mathf.Lerp(950f, 520f, progress);
            float body = Mathf.Sin(2f * Mathf.PI * freq * t);

            // Xung click đanh ở đầu âm (5ms đầu)
            float snap = progress < 0.12f
                ? Mathf.Sin(2f * Mathf.PI * 2600f * t) * (1f - progress / 0.12f)
                : 0f;

            float env = Mathf.Exp(-progress * 11f);
            samples[i] = (body * 0.7f + snap * 0.45f) * env * 0.85f;
        }

        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreatePlaceClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.22f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(42);

        float lastNoise = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float progress = (float)i / sampleCount;

            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            float filteredNoise = Mathf.Lerp(lastNoise, white, 0.45f);
            lastNoise = filteredNoise;

            float bodyFreq = Mathf.Lerp(380f, 160f, progress);
            float bodyTone = Mathf.Sin(2f * Mathf.PI * bodyFreq * t) * 0.35f;

            float env = progress < 0.15f
                ? (progress / 0.15f)
                : Mathf.Pow(1f - (progress - 0.15f) / 0.85f, 2.2f);

            samples[i] = (filteredNoise * 0.65f + bodyTone) * env * 0.8f;
        }

        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateCardClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.07f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float progress = (float)i / sampleCount;

            float snapFreq = Mathf.Lerp(520f, 240f, progress);
            float wave = Mathf.Sin(2f * Mathf.PI * snapFreq * t);
            float click = progress < 0.1f ? Mathf.Sin(2f * Mathf.PI * 2200f * t) * (1f - progress / 0.1f) : 0f;
            float env = Mathf.Exp(-progress * 9f);
            samples[i] = (wave * 0.7f + click * 0.4f) * env * 0.85f;
        }

        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateBgmClip(string name)
    {
        const int sampleRate = 22050;
        const float duration = 12.0f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        float[][] chords = new float[][]
        {
            new float[] { 261.63f, 329.63f, 392.00f, 493.88f },
            new float[] { 220.00f, 261.63f, 329.63f, 392.00f },
            new float[] { 174.61f, 261.63f, 329.63f, 349.23f },
            new float[] { 196.00f, 246.94f, 293.66f, 392.00f }
        };

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            int chordIndex = Mathf.Clamp(Mathf.FloorToInt(t / 3.0f), 0, chords.Length - 1);
            float[] chord = chords[chordIndex];

            float localT = t % 3.0f;
            float chordEnv = Mathf.Sin((localT / 3.0f) * Mathf.PI);

            float sum = 0f;
            for (int n = 0; n < chord.Length; n++)
            {
                float freq = chord[n];
                float note = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.5f
                           + Mathf.Sin(4f * Mathf.PI * freq * t) * 0.15f;
                sum += note;
            }

            float loopFade = 1f;
            if (t < 0.2f) loopFade = t / 0.2f;
            else if (t > duration - 0.2f) loopFade = (duration - t) / 0.2f;

            samples[i] = sum * 0.12f * chordEnv * loopFade;
        }

        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateToneSequenceClip(
        string name, float[] freqs, float[] starts, float[] durations,
        float harmonic2, float volume, float decayRate)
    {
        const int sampleRate = 44100;
        float totalDuration = 0.05f;
        for (int i = 0; i < freqs.Length; i++)
            totalDuration = Mathf.Max(totalDuration, starts[i] + durations[i]);

        int sampleCount = Mathf.RoundToInt(sampleRate * totalDuration);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float sum = 0f;
            for (int n = 0; n < freqs.Length; n++)
            {
                if (t < starts[n]) continue;
                float nt = t - starts[n];
                if (nt >= durations[n]) continue;
                float u = nt / durations[n];
                float atk = Mathf.Clamp01(nt / 0.006f);
                float env = atk * Mathf.Exp(-decayRate * u);
                float f = freqs[n];
                float tone = Mathf.Sin(2f * Mathf.PI * f * nt)
                           + Mathf.Sin(4f * Mathf.PI * f * nt) * harmonic2;
                sum += tone * env;
            }
            samples[i] = Mathf.Clamp(sum * volume, -0.95f, 0.95f);
        }

        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateCoinSpendClip(string name)
    {
        return CreateToneSequenceClip(
            name,
            new[] { 1318.51f, 1760.00f },
            new[] { 0.00f, 0.055f },
            new[] { 0.11f, 0.16f },
            harmonic2: 0.25f,
            volume: 0.42f,
            decayRate: 7.5f);
    }

    private AudioClip CreateCreaturePlaceClip(string name)
    {
        return CreateToneSequenceClip(
            name,
            new[] { 293.66f, 523.25f, 659.25f },
            new[] { 0.00f, 0.03f, 0.09f },
            new[] { 0.12f, 0.18f, 0.24f },
            harmonic2: 0.20f,
            volume: 0.45f,
            decayRate: 5.5f);
    }

    private AudioClip CreateSuccessRewardClip(string name)
    {
        return CreateToneSequenceClip(
            name,
            new[] { 523.25f, 659.25f, 783.99f, 987.77f, 1174.66f },
            new[] { 0.00f, 0.07f, 0.14f, 0.21f, 0.29f },
            new[] { 0.26f, 0.28f, 0.30f, 0.35f, 0.55f },
            harmonic2: 0.30f,
            volume: 0.38f,
            decayRate: 4.0f);
    }

    private AudioClip CreateProgressionRewardClip(string name)
    {
        return CreateToneSequenceClip(
            name,
            new[] { 392.00f, 493.88f, 587.33f, 783.99f },
            new[] { 0.00f, 0.08f, 0.16f, 0.25f },
            new[] { 0.35f, 0.38f, 0.42f, 0.65f },
            harmonic2: 0.28f,
            volume: 0.40f,
            decayRate: 3.6f);
    }

    private AudioClip CreateLandExpandClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.34f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(107);
        float lastNoise = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = (float)i / sampleCount;

            float earthFreq = Mathf.Lerp(145f, 56f, u);
            float thud = Mathf.Sin(2f * Mathf.PI * earthFreq * t) * Mathf.Exp(-9.5f * u);

            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lastNoise = Mathf.Lerp(lastNoise, white, 0.18f);
            float rustle = lastNoise * Mathf.Exp(-7.0f * u) * 0.45f;

            float chime = t >= 0.06f
                ? Mathf.Sin(2f * Mathf.PI * 523.25f * (t - 0.06f)) * Mathf.Exp(-6.0f * (t - 0.06f) / 0.28f) * 0.25f
                : 0f;

            samples[i] = Mathf.Clamp((thud * 0.7f + rustle + chime) * 0.85f, -0.95f, 0.95f);
        }

        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateOceanWavesClip(string name)
    {
        const int sampleRate = 22050;
        const float duration = 10.0f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(2026);

        float lpSurf = 0f;
        float lpDeep = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            // Sóng biển êm dịu: tầng bọt sóng mượt (0.085) + tầng nước trầm (0.03)
            lpSurf = Mathf.Lerp(lpSurf, white, 0.085f);
            lpDeep = Mathf.Lerp(lpDeep, white, 0.025f);

            // 2 nhịp sóng chậm rãi trong 10 giây (mỗi đợt sóng 5s dâng lên rồi rút êm)
            float waveSwell = 0.35f + 0.65f * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * 2f * u));
            float subSwell = 0.70f + 0.30f * Mathf.Sin(2f * Mathf.PI * 3f * u);
            samples[i] = (lpSurf * 0.45f + lpDeep * 0.75f) * waveSwell * subSwell;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.5f));
        NormalizePeak(samples, 0.58f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateRainOrStormClip(string name, float duration, float intensity, bool seamlessLoop)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(seamlessLoop ? 303 : 404);

        float rainBed = 0f;
        float prevWhite = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            // Tiếng mưa rào rào (high-mid shower + gentle low wind bed)
            rainBed = Mathf.Lerp(rainBed, white, 0.22f);
            float crispDrop = (white - prevWhite) * 0.14f;
            prevWhite = white;

            float env = seamlessLoop
                ? (0.82f + 0.18f * Mathf.Sin(2f * Mathf.PI * u))
                : (Mathf.Clamp01(u / 0.10f) * Mathf.Pow(1f - u, 1.35f));

            samples[i] = Mathf.Clamp((rainBed * 0.65f + crispDrop) * env * intensity * 0.55f, -0.85f, 0.85f);
        }

        if (seamlessLoop)
            ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.25f));

        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateWildfireClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(505);

        float rumble = 0f;
        float crackleEnv = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            rumble = Mathf.Lerp(rumble, white, 0.04f);

            // Tiếng lửa cháy lách tách ngẫu nhiên nhẹ nhàng
            if (rng.NextDouble() < 0.0028)
                crackleEnv = 0.55f + (float)rng.NextDouble() * 0.45f;
            else
                crackleEnv *= 0.965f;

            float crackle = white * crackleEnv * 0.55f;
            float flameBed = rumble * 0.95f;
            samples[i] = Mathf.Clamp((flameBed + crackle) * 0.55f, -0.85f, 0.85f);
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.25f));
        NormalizePeak(samples, 0.58f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateDroughtClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(606);

        float wind = 0f;
        float prev = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            // Gió khô sa mạc thổi qua vùng hạn hán + tiếng ve khô rất nhẹ
            wind = Mathf.Lerp(wind, white, 0.06f);
            float bandWind = wind - prev * 0.72f;
            prev = wind;

            float breezeSwell = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * u));
            float heatShimmer = Mathf.Sin(2f * Mathf.PI * 3200f * t)
                              * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 7f * t)) * 0.03f;
            samples[i] = bandWind * breezeSwell + heatShimmer;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.25f));
        NormalizePeak(samples, 0.52f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private struct CreatureVoiceSpec
    {
        public string key;
        public float[] startFreqs;
        public float[] endFreqs;
        public float[] starts;
        public float[] durations;
        public float harmonic2;
        public float harmonic3;
        public float vibratoHz;
        public float vibratoDepth;
        public float decayRate;
    }

    private void BuildCreatureVoiceClips()
    {
        creatureVoiceClips.Clear();
        CreatureVoiceSpec[] specs = new CreatureVoiceSpec[]
        {
            // 1. Spriglide (Sóc bay - ríu rít lanh lảnh 3 nhịp)
            new CreatureVoiceSpec {
                key = "spriglide",
                startFreqs = new[] { 1850f, 2100f, 1750f }, endFreqs = new[] { 2550f, 2750f, 2350f },
                starts = new[] { 0.00f, 0.075f, 0.15f }, durations = new[] { 0.06f, 0.06f, 0.08f },
                harmonic2 = 0.22f, harmonic3 = 0.08f, vibratoHz = 28f, vibratoDepth = 0.04f, decayRate = 5.5f
            },
            // 2. Dandrift (Chó con - sủa 2 tiếng "gâu gâu" dễ thương)
            new CreatureVoiceSpec {
                key = "dandrift",
                startFreqs = new[] { 460f, 520f }, endFreqs = new[] { 780f, 410f },
                starts = new[] { 0.00f, 0.14f }, durations = new[] { 0.11f, 0.13f },
                harmonic2 = 0.40f, harmonic3 = 0.18f, vibratoHz = 0f, vibratoDepth = 0f, decayRate = 6.5f
            },
            // 3. Heathorn (Bò cao nguyên - tiếng "ù...mò" trầm ấm)
            new CreatureVoiceSpec {
                key = "heathorn",
                startFreqs = new[] { 142f }, endFreqs = new[] { 168f },
                starts = new[] { 0.00f }, durations = new[] { 0.52f },
                harmonic2 = 0.55f, harmonic3 = 0.30f, vibratoHz = 5f, vibratoDepth = 0.025f, decayRate = 2.6f
            },
            // 4. Reedle (Ếch xanh - tiếng "ộp ộp" vang giòn)
            new CreatureVoiceSpec {
                key = "reedle",
                startFreqs = new[] { 270f, 300f }, endFreqs = new[] { 540f, 590f },
                starts = new[] { 0.00f, 0.16f }, durations = new[] { 0.11f, 0.13f },
                harmonic2 = 0.45f, harmonic3 = 0.20f, vibratoHz = 24f, vibratoDepth = 0.05f, decayRate = 5.0f
            },
            // 5. Lotelle (Thiên nga - tiếng kêu thanh tao ngân nhẹ)
            new CreatureVoiceSpec {
                key = "lotelle",
                startFreqs = new[] { 410f, 370f }, endFreqs = new[] { 460f, 330f },
                starts = new[] { 0.00f, 0.17f }, durations = new[] { 0.15f, 0.24f },
                harmonic2 = 0.48f, harmonic3 = 0.22f, vibratoHz = 7f, vibratoDepth = 0.02f, decayRate = 3.8f
            },
            // 6. Rivlet (Rái cá - tiếng rít/chiếp vui tai dưới nước)
            new CreatureVoiceSpec {
                key = "rivlet",
                startFreqs = new[] { 1080f, 1260f }, endFreqs = new[] { 1540f, 1680f },
                starts = new[] { 0.00f, 0.10f }, durations = new[] { 0.085f, 0.10f },
                harmonic2 = 0.25f, harmonic3 = 0.10f, vibratoHz = 20f, vibratoDepth = 0.03f, decayRate = 5.0f
            },
            // 7. Pebbara (Capybara - tiếng gừ/chíp hiền lành dễ thương)
            new CreatureVoiceSpec {
                key = "pebbara",
                startFreqs = new[] { 310f, 290f, 330f }, endFreqs = new[] { 380f, 350f, 410f },
                starts = new[] { 0.00f, 0.09f, 0.18f }, durations = new[] { 0.075f, 0.075f, 0.10f },
                harmonic2 = 0.35f, harmonic3 = 0.12f, vibratoHz = 16f, vibratoDepth = 0.03f, decayRate = 5.5f
            },
            // 8. Fernkin (Cáo cỏ - tiếng kêu "yíp" lanh lẹ)
            new CreatureVoiceSpec {
                key = "fernkin",
                startFreqs = new[] { 720f, 840f }, endFreqs = new[] { 1180f, 680f },
                starts = new[] { 0.00f, 0.12f }, durations = new[] { 0.10f, 0.14f },
                harmonic2 = 0.36f, harmonic3 = 0.15f, vibratoHz = 14f, vibratoDepth = 0.03f, decayRate = 5.2f
            },
            // 9. Puddleaf (Cóc hoa - tiếng "ộp" trầm ồm đặc trưng)
            new CreatureVoiceSpec {
                key = "puddleaf",
                startFreqs = new[] { 145f, 130f }, endFreqs = new[] { 235f, 195f },
                starts = new[] { 0.00f, 0.19f }, durations = new[] { 0.15f, 0.18f },
                harmonic2 = 0.55f, harmonic3 = 0.28f, vibratoHz = 22f, vibratoDepth = 0.06f, decayRate = 4.4f
            },
            // 10. Heliko (Chim vẹt - tiếng huýt/kêu vẹt rộn ràng)
            new CreatureVoiceSpec {
                key = "heliko",
                startFreqs = new[] { 920f, 1320f }, endFreqs = new[] { 1460f, 980f },
                starts = new[] { 0.00f, 0.12f }, durations = new[] { 0.10f, 0.16f },
                harmonic2 = 0.38f, harmonic3 = 0.18f, vibratoHz = 18f, vibratoDepth = 0.04f, decayRate = 4.5f
            },
        };

        for (int i = 0; i < specs.Length; i++)
            creatureVoiceClips[specs[i].key] = CreateCreatureVoiceClip(specs[i]);

        // Ghi đè bằng bộ tổng hợp formant chuyên biệt cho Dandrift (chó con sủa "gâu gâu") và Heathorn (bò kêu "ùm bò...")
        creatureVoiceClips["dandrift"] = CreatePuppyBarkClip("SFX_Voice_dandrift");
        creatureVoiceClips["heathorn"] = CreateCowMooClip("SFX_Voice_heathorn");
    }

    private AudioClip CreateCowMooClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.95f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(811);

        float phase = 0f;
        float lp1 = 0f;
        float lp2 = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = t / duration;

            // Đường cao độ tiếng bò "ùm... bòoooo": mở đầu 112Hz -> ngân lên 134Hz -> hạ trầm 98Hz
            float pitchCurve;
            if (u < 0.22f)
                pitchCurve = Mathf.Lerp(112f, 134f, u / 0.22f);
            else if (u < 0.55f)
                pitchCurve = Mathf.Lerp(134f, 122f, (u - 0.22f) / 0.33f);
            else
                pitchCurve = Mathf.Lerp(122f, 98f, (u - 0.55f) / 0.45f);

            float vib = 1f + 0.018f * Mathf.Sin(2f * Mathf.PI * 5.2f * t);
            float f0 = pitchCurve * vib;
            phase += 2f * Mathf.PI * f0 / sampleRate;

            // Sóng thanh quản giàu họa âm (glottal pulse / saw-like) để ra chất giọng trầm ồm của bò
            float glottal = 0f;
            float mouthOpen = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.14f) / 0.18f));
            for (int h = 1; h <= 9; h++)
            {
                float hFreq = f0 * h;
                // Formant 1 (280Hz khi ngậm miệng "ùm" -> 560Hz khi mở miệng "bò") + Formant 2 (~1050Hz)
                float f1Center = Mathf.Lerp(260f, 560f, mouthOpen);
                float f1Gain = Mathf.Exp(-Mathf.Pow((hFreq - f1Center) / 210f, 2f));
                float f2Gain = 0.45f * mouthOpen * Mathf.Exp(-Mathf.Pow((hFreq - 1050f) / 260f, 2f));
                float amp = (1f / Mathf.Pow(h, 0.85f)) * (0.28f + 0.95f * f1Gain + f2Gain);
                glottal += Mathf.Sin(phase * h) * amp;
            }

            // Thêm chút hơi thở trầm tự nhiên
            float breath = ((float)rng.NextDouble() * 2f - 1f) * 0.045f * (0.3f + 0.7f * mouthOpen);
            float raw = glottal + breath;

            // Lọc thông thấp nhẹ theo độ mở miệng ("ùm" ấm tối -> "bò" vang hơn)
            float cutoffLerp = Mathf.Lerp(0.08f, 0.24f, mouthOpen);
            lp1 = Mathf.Lerp(lp1, raw, cutoffLerp);
            lp2 = Mathf.Lerp(lp2, lp1, 0.45f);

            float atk = Mathf.Clamp01(t / 0.045f);
            float rel = u > 0.78f ? Mathf.Pow(1f - (u - 0.78f) / 0.22f, 1.4f) : 1f;
            samples[i] = lp2 * atk * rel;
        }

        NormalizePeak(samples, 0.90f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreatePuppyBarkClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.44f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(912);

        float[] barkStarts = { 0.00f, 0.19f };
        float[] barkDurs = { 0.125f, 0.145f };
        float[] barkPeakHz = { 640f, 590f };

        for (int b = 0; b < barkStarts.Length; b++)
        {
            float startT = barkStarts[b];
            float dur = barkDurs[b];
            float peakHz = barkPeakHz[b];
            int startIdx = Mathf.RoundToInt(startT * sampleRate);
            int count = Mathf.Min(Mathf.RoundToInt(dur * sampleRate), sampleCount - startIdx);

            float phase = 0f;
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float nt = (float)i / sampleRate;
                float u = (float)i / count;

                // Tiếng "gâu" của chó con: bật nhanh lên cao ("gâ-") rồi tụt gọn xuống ("-u")
                float f0 = u < 0.28f
                    ? Mathf.Lerp(390f, peakHz, u / 0.28f)
                    : Mathf.Lerp(peakHz, 290f, Mathf.Pow((u - 0.28f) / 0.72f, 0.75f));

                phase += 2f * Mathf.PI * f0 / sampleRate;

                float vocal = 0f;
                for (int h = 1; h <= 6; h++)
                {
                    float hFreq = f0 * h;
                    float formant = Mathf.Exp(-Mathf.Pow((hFreq - 980f) / 480f, 2f));
                    float amp = (1f / Mathf.Pow(h, 0.9f)) * (0.45f + 0.85f * formant);
                    vocal += Mathf.Sin(phase * h) * amp;
                }

                // Tiếng bật hơi đầu âm "g-" trong ~28ms đầu
                float chuff = u < 0.24f
                    ? ((float)rng.NextDouble() * 2f - 1f) * (1f - u / 0.24f) * 0.42f
                    : 0f;

                float atk = Mathf.Clamp01(nt / 0.005f);
                float env = atk * Mathf.Exp(-4.8f * u);
                float raw = (vocal + chuff) * env;
                lp = Mathf.Lerp(lp, raw, 0.48f);
                samples[startIdx + i] += lp;
            }
        }

        NormalizePeak(samples, 0.90f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateCreatureVoiceClip(CreatureVoiceSpec s)
    {
        const int sampleRate = 44100;
        float totalDur = 0.1f;
        for (int i = 0; i < s.startFreqs.Length; i++)
            totalDur = Mathf.Max(totalDur, s.starts[i] + s.durations[i]);

        int sampleCount = Mathf.RoundToInt(sampleRate * totalDur);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float sum = 0f;
            for (int n = 0; n < s.startFreqs.Length; n++)
            {
                if (t < s.starts[n]) continue;
                float nt = t - s.starts[n];
                if (nt >= s.durations[n]) continue;
                float u = nt / s.durations[n];
                float atk = Mathf.Clamp01(nt / 0.010f);
                float env = atk * Mathf.Exp(-s.decayRate * u);
                float baseF = Mathf.Lerp(s.startFreqs[n], s.endFreqs[n], u);
                float vib = s.vibratoHz > 0f ? 1f + s.vibratoDepth * Mathf.Sin(2f * Mathf.PI * s.vibratoHz * nt) : 1f;
                float f = baseF * vib;
                float wave = Mathf.Sin(2f * Mathf.PI * f * nt)
                           + Mathf.Sin(4f * Mathf.PI * f * nt) * s.harmonic2
                           + Mathf.Sin(6f * Mathf.PI * f * nt) * s.harmonic3;
                sum += wave * env;
            }
            samples[i] = sum;
        }

        NormalizePeak(samples, 0.88f);
        AudioClip clip = AudioClip.Create("SFX_Voice_" + s.key, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static string ResolveCreatureVoiceKey(string speciesOrCardId, string displayName)
    {
        string raw = ((speciesOrCardId ?? "") + " " + (displayName ?? "")).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(raw)) return null;

        if (raw.Contains("spriglide") || raw.Contains("flyingsquirrel") || raw.Contains("squirrel") || raw.Contains("socbay")) return "spriglide";
        if (raw.Contains("dandrift") || raw.Contains("flowerdog") || raw.Contains("puppy")) return "dandrift";
        if (raw.Contains("heathorn") || raw.Contains("highlandcow") || raw.Contains("cow")) return "heathorn";
        if (raw.Contains("reedle") || raw.Contains("mudskipper")) return "reedle";
        if (raw.Contains("lotelle") || raw.Contains("lotusswan") || raw.Contains("swan") || raw.Contains("thiennga")) return "lotelle";
        if (raw.Contains("rivlet") || raw.Contains("otter") || raw.Contains("raica")) return "rivlet";
        if (raw.Contains("pebbara") || raw.Contains("capybara")) return "pebbara";
        if (raw.Contains("fernkin") || raw.Contains("grassfox") || raw.Contains("fox")) return "fernkin";
        if (raw.Contains("puddleaf") || raw.Contains("blossomfrog") || raw.Contains("echhoa") || raw.Contains("toad")) return "puddleaf";
        if (raw.Contains("heliko") || raw.Contains("parrot") || raw.Contains("chimvet")) return "heliko";
        return null;
    }

    private static void NormalizePeak(float[] samples, float targetPeak)
    {
        float maxAbs = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float a = Mathf.Abs(samples[i]);
            if (a > maxAbs) maxAbs = a;
        }
        if (maxAbs <= 1e-5f) return;
        float gain = targetPeak / maxAbs;
        for (int i = 0; i < samples.Length; i++)
            samples[i] = Mathf.Clamp(samples[i] * gain, -0.95f, 0.95f);
    }

    private static void ApplySeamlessLoopCrossfade(float[] samples, int fadeSamples)
    {
        int n = samples.Length;
        fadeSamples = Mathf.Min(fadeSamples, n / 4);
        for (int i = 0; i < fadeSamples; i++)
        {
            float t = (float)i / fadeSamples;
            float blended = Mathf.Lerp(samples[n - fadeSamples + i], samples[i], t);
            samples[i] = blended;
            samples[n - fadeSamples + i] = Mathf.Lerp(samples[n - fadeSamples + i], blended, t);
        }
    }
}
