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
    private AudioSource islandStarterAmbientSource;
    private AudioSource islandWetAmbientSource;
    private AudioSource islandDesertAmbientSource;
    private AudioSource streamAmbientSource;
    private AudioSource marshAmbientSource;
    private AudioSource volcanoAmbientSource;
    private AudioSource desertWindAmbientSource;
    private AudioSource stormLoopSource;
    private AudioSource fireLoopSource;
    private AudioSource droughtLoopSource;
    private AudioSource sandstormLoopSource;
    private AudioSource heatwaveLoopSource;
    private AudioSource eruptionLoopSource;

    private AudioClip clickClip;
    private AudioClip placeClip;
    private AudioClip cardClip;
    private AudioClip coinSpendClip;
    private AudioClip creaturePlaceClip;
    private AudioClip oceanWavesClip;
    private AudioClip islandStarterClip;
    private AudioClip islandWetClip;
    private AudioClip islandDesertClip;
    private AudioClip streamChillClip;
    private AudioClip marshChillClip;
    private AudioClip volcanoChillClip;
    private AudioClip desertWindChillClip;
    private AudioClip successRewardClip;
    private AudioClip progressionRewardClip;
    private AudioClip landExpandClip;
    private AudioClip rainShowerClip;
    private AudioClip pouringRainShowerClip;
    private AudioClip riverPlaceClip;
    private AudioClip terraformRaiseClip;
    private AudioClip terraformLowerClip;
    private AudioClip cardReturnClip;
    private AudioClip windSweepClip;
    private AudioClip divineRevivalClip;
    private AudioClip buildingPlaceClip;
    private AudioClip stormLoopClip;
    private AudioClip wildfireLoopClip;
    private AudioClip droughtLoopClip;
    private AudioClip sandstormLoopClip;
    private AudioClip heatwaveLoopClip;
    private AudioClip eruptionLoopClip;
    private readonly Dictionary<string, AudioClip> creatureVoiceClips = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);

    private float lastCoinSpendTime = -10f;
    private float lastSuccessRewardTime = -10f;
    private float lastCreatureVoiceTime = -10f;
    private float ambientCheckTimer = 0f;
    private float ambientCreatureChirpTimer = 4.5f;
    private string lastAmbientIslandId;
    private HexCameraController cachedCamController;
    private RiverNetworkManager cachedRiverManager;

    private float targetOceanGain = 0f;
    private float targetIslandStarterGain = 0f;
    private float targetIslandWetGain = 0f;
    private float targetIslandDesertGain = 0f;
    private float targetStreamGain = 0f;
    private float targetMarshGain = 0f;
    private float targetVolcanoGain = 0f;
    private float targetDesertWindGain = 0f;
    private float targetStormGain = 0f;
    private float targetFireGain = 0f;
    private float targetDroughtGain = 0f;
    private float targetSandstormGain = 0f;
    private float targetHeatwaveGain = 0f;
    private float targetEruptionGain = 0f;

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

        // 3. Cập nhật âm thanh môi trường sóng biển, biome quanh camera và thiên tai theo đảo
        ambientCheckTimer -= Time.unscaledDeltaTime;
        if (ambientCheckTimer <= 0f)
        {
            ambientCheckTimer = 0.25f;
            UpdateAmbientAndDisasterLoops();
        }
        UpdateSmoothLoopVolumes();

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
        islandStarterAmbientSource = CreateLoopingSource();
        islandWetAmbientSource = CreateLoopingSource();
        islandDesertAmbientSource = CreateLoopingSource();
        streamAmbientSource = CreateLoopingSource();
        marshAmbientSource = CreateLoopingSource();
        volcanoAmbientSource = CreateLoopingSource();
        desertWindAmbientSource = CreateLoopingSource();
        stormLoopSource = CreateLoopingSource();
        fireLoopSource = CreateLoopingSource();
        droughtLoopSource = CreateLoopingSource();
        sandstormLoopSource = CreateLoopingSource();
        heatwaveLoopSource = CreateLoopingSource();
        eruptionLoopSource = CreateLoopingSource();

        ApplyVolumes();
    }

    private AudioSource CreateLoopingSource()
    {
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.loop = true;
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.volume = 0f;
        return src;
    }

    public void ApplyVolumes()
    {
        float master = IsMuted ? 0f : MasterVolume;
        if (bgmSource != null) bgmSource.volume = master * BGMVolume;
        if (sfxSource != null) sfxSource.volume = master * SFXVolume;
        if (creatureVoiceSource != null) creatureVoiceSource.volume = master * SFXVolume;
        if (IsMuted)
        {
            ZeroLoopSource(oceanAmbientSource);
            ZeroLoopSource(islandStarterAmbientSource);
            ZeroLoopSource(islandWetAmbientSource);
            ZeroLoopSource(islandDesertAmbientSource);
            ZeroLoopSource(streamAmbientSource);
            ZeroLoopSource(marshAmbientSource);
            ZeroLoopSource(volcanoAmbientSource);
            ZeroLoopSource(desertWindAmbientSource);
            ZeroLoopSource(stormLoopSource);
            ZeroLoopSource(fireLoopSource);
            ZeroLoopSource(droughtLoopSource);
            ZeroLoopSource(sandstormLoopSource);
            ZeroLoopSource(heatwaveLoopSource);
            ZeroLoopSource(eruptionLoopSource);
        }
        OnVolumeChanged?.Invoke();
    }

    private static void ZeroLoopSource(AudioSource src)
    {
        if (src != null) src.volume = 0f;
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
        PlayOneShotClip(rainShowerClip, 0.78f);
    }

    /// <summary>Âm thanh mưa rào lớn (Pouring Rain 3 ô - Đảo 2), dày và êm hơn Rain thường.</summary>
    public void PlayPouringRainShower()
    {
        PlayOneShotClip(pouringRainShowerClip ?? rainShowerClip, 0.82f);
    }

    /// <summary>Âm thanh nước suối êm dịu khi đặt thẻ Sông/Suối (River).</summary>
    public void PlayRiverPlace()
    {
        PlayOneShotClip(riverPlaceClip, 0.65f);
    }

    /// <summary>Âm thanh nâng / hạ địa hình (Raise / Lower Land).</summary>
    public void PlayTerraform(int elevationChange)
    {
        PlayOneShotClip(elevationChange >= 0 ? terraformRaiseClip : terraformLowerClip, 0.78f);
    }

    /// <summary>Âm thanh lướt gió nhẹ khi dùng thẻ Return thu hồi ô.</summary>
    public void PlayCardReturn()
    {
        PlayOneShotClip(cardReturnClip, 0.72f);
    }

    /// <summary>Âm thanh gió lốc nhẹ khi dùng thẻ Wind Sweep (Đảo 3).</summary>
    public void PlayWindSweep()
    {
        PlayOneShotClip(windSweepClip, 0.76f);
    }

    /// <summary>Âm thanh phép màu trong trẻo khi dùng thẻ Divine Revival.</summary>
    public void PlayDivineRevival()
    {
        PlayOneShotClip(divineRevivalClip, 0.85f);
    }

    /// <summary>Âm thanh đặt công trình (Granary Post, Breeding Tower) đầm ấm.</summary>
    public void PlayBuildingPlace()
    {
        PlayOneShotClip(buildingPlaceClip, 0.80f);
    }

    private void UpdateAmbientAndDisasterLoops()
    {
        bool allowIslandAudio = currentBgmContext == BgmContext.InGame
                             && !LoadingScreen.IsShowing
                             && !IsMuted
                             && !bgmExternallyPaused;

        if (!allowIslandAudio)
        {
            targetOceanGain = 0f;
            targetIslandStarterGain = 0f;
            targetIslandWetGain = 0f;
            targetIslandDesertGain = 0f;
            targetStreamGain = 0f;
            targetMarshGain = 0f;
            targetVolcanoGain = 0f;
            targetDesertWindGain = 0f;
            targetStormGain = 0f;
            targetFireGain = 0f;
            targetDroughtGain = 0f;
            targetSandstormGain = 0f;
            targetHeatwaveGain = 0f;
            targetEruptionGain = 0f;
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
            string focusedRegion = hasCamFocus ? islandMgr.IslandAt(HexMetrics.WorldToHex(camFocusPos)) : null;
            currentIslandId = !string.IsNullOrEmpty(focusedRegion) ? focusedRegion : islandMgr.ActiveIslandId;
        }

        // 1. Thiên tai: lọc đúng theo đảo mà camera đang xem (gồm đủ 6 thiên tai của cả 3 đảo)
        bool hasStorm = false;
        bool hasFire = false;
        bool hasDrought = false;
        bool hasSandstorm = false;
        bool hasHeatwave = false;
        bool hasEruption = false;

        if (LumiWorld.Acs.DisasterRuntimeManager.TryGetActive(out var drm) && drm.ActiveDisasters != null)
        {
            var list = drm.ActiveDisasters;
            for (int i = 0; i < list.Count; i++)
            {
                var d = list[i];
                if (d == null) continue;
                if (islandMgr != null && !string.IsNullOrEmpty(currentIslandId))
                {
                    string disasterIsland = islandMgr.IslandAt(d.origin);
                    if (!string.IsNullOrEmpty(disasterIsland) &&
                        !string.Equals(disasterIsland, currentIslandId, StringComparison.Ordinal))
                        continue;
                }

                switch (d.kind)
                {
                    case LumiWorld.Acs.DisasterKind.Cyclone: hasStorm = true; break;
                    case LumiWorld.Acs.DisasterKind.ForestFire: hasFire = true; break;
                    case LumiWorld.Acs.DisasterKind.Drought: hasDrought = true; break;
                    case LumiWorld.Acs.DisasterKind.Sandstorm: hasSandstorm = true; break;
                    case LumiWorld.Acs.DisasterKind.Heatwave: hasHeatwave = true; break;
                    case LumiWorld.Acs.DisasterKind.VolcanicEruption: hasEruption = true; break;
                }
            }
        }

        targetStormGain = hasStorm ? 0.30f : 0f;
        targetFireGain = hasFire ? 0.30f : 0f;
        targetDroughtGain = hasDrought ? 0.24f : 0f;
        targetSandstormGain = hasSandstorm ? 0.26f : 0f;
        targetHeatwaveGain = hasHeatwave ? 0.22f : 0f;
        targetEruptionGain = hasEruption ? 0.32f : 0f;

        // 2. Ambient đặc trưng riêng từng đảo (Starter / Wet Island / Ember Dune) — nghe rõ sự khác biệt ngay khi chuyển đảo
        bool isWetIsland = !string.IsNullOrEmpty(currentIslandId) &&
                           currentIslandId.IndexOf("wet", StringComparison.OrdinalIgnoreCase) >= 0;
        bool isDesertIsland = !string.IsNullOrEmpty(currentIslandId) &&
                              (currentIslandId.IndexOf("desert", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               currentIslandId.IndexOf("ember", StringComparison.OrdinalIgnoreCase) >= 0);
        bool isStarterIsland = !isWetIsland && !isDesertIsland;

        // 3. Tiếng róc rách suối chảy CHỈ phát cho lá Special đặt suối (RiverNetworkManager), thu hồi ở các biome khác
        float streamProx = 0f;
        const float riverAmbientRadius = 30f;
        if (hasCamFocus)
        {
            if (cachedRiverManager == null)
                cachedRiverManager = FindAnyObjectByType<RiverNetworkManager>();

            if (cachedRiverManager != null)
            {
                if (cachedRiverManager.RiverMap != null)
                {
                    foreach (var kv in cachedRiverManager.RiverMap)
                    {
                        if (islandMgr != null && !string.IsNullOrEmpty(currentIslandId))
                        {
                            string rIsland = islandMgr.IslandAt(kv.Key);
                            if (!string.IsNullOrEmpty(rIsland) && !string.Equals(rIsland, currentIslandId, StringComparison.Ordinal))
                                continue;
                        }
                        Vector3 p = HexMetrics.HexToWorldPosition(kv.Key, 0f);
                        float dist = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(camFocusPos.x, camFocusPos.z));
                        if (dist < riverAmbientRadius)
                            streamProx = Mathf.Max(streamProx, 1f - dist / riverAmbientRadius);
                    }
                }
                if (cachedRiverManager.ContinuousRiverObjects != null)
                {
                    foreach (var kv in cachedRiverManager.ContinuousRiverObjects)
                    {
                        if (islandMgr != null && !string.IsNullOrEmpty(currentIslandId))
                        {
                            string rIsland = islandMgr.IslandAt(kv.Key);
                            if (!string.IsNullOrEmpty(rIsland) && !string.Equals(rIsland, currentIslandId, StringComparison.Ordinal))
                                continue;
                        }
                        Vector3 p = HexMetrics.HexToWorldPosition(kv.Key, 0f);
                        float dist = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(camFocusPos.x, camFocusPos.z));
                        if (dist < riverAmbientRadius)
                            streamProx = Mathf.Max(streamProx, 1f - dist / riverAmbientRadius);
                    }
                }
            }
        }

        // Chỉ giữ tiếng róc rách cho thẻ River; thu hồi các lớp ambient rời theo từng biome
        targetStreamGain = streamProx > 0.04f ? Mathf.Lerp(0.18f, 0.42f, streamProx) : 0f;
        targetMarshGain = 0f;
        targetVolcanoGain = 0f;
        targetDesertWindGain = 0f;

        bool anyDisaster = hasStorm || hasFire || hasDrought || hasSandstorm || hasHeatwave || hasEruption;
        float islandBaseScale = anyDisaster ? 0.35f : 1.0f;

        // Nâng rõ bản sắc môi trường riêng của 3 đảo để chuyển đảo nghe khác biệt tức thì mà vẫn chill
        targetIslandStarterGain = isStarterIsland ? 0.54f * islandBaseScale : 0f;
        targetIslandWetGain = isWetIsland ? 0.56f * islandBaseScale : 0f;
        targetIslandDesertGain = isDesertIsland ? 0.56f * islandBaseScale : 0f;

        // Giữ sóng biển rất nhẹ ở nền để không lấn át bản sắc riêng của 3 đảo và tiếng suối River
        targetOceanGain = anyDisaster ? 0.05f : (streamProx > 0.05f ? 0.06f : 0.11f);
    }

    private void UpdateSmoothLoopVolumes()
    {
        float masterSfx = IsMuted ? 0f : MasterVolume * SFXVolume;
        float fadeSpeed = 0.55f * Time.unscaledDeltaTime;

        UpdateLoopSourceFade(oceanAmbientSource, oceanWavesClip, targetOceanGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(islandStarterAmbientSource, islandStarterClip, targetIslandStarterGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(islandWetAmbientSource, islandWetClip, targetIslandWetGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(islandDesertAmbientSource, islandDesertClip, targetIslandDesertGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(streamAmbientSource, streamChillClip, targetStreamGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(marshAmbientSource, marshChillClip, targetMarshGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(volcanoAmbientSource, volcanoChillClip, targetVolcanoGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(desertWindAmbientSource, desertWindChillClip, targetDesertWindGain * masterSfx, fadeSpeed);

        UpdateLoopSourceFade(stormLoopSource, stormLoopClip, targetStormGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(fireLoopSource, wildfireLoopClip, targetFireGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(droughtLoopSource, droughtLoopClip, targetDroughtGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(sandstormLoopSource, sandstormLoopClip, targetSandstormGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(heatwaveLoopSource, heatwaveLoopClip, targetHeatwaveGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(eruptionLoopSource, eruptionLoopClip, targetEruptionGain * masterSfx, fadeSpeed);
    }

    private static void UpdateLoopSourceFade(AudioSource src, AudioClip clip, float targetVolume, float maxDelta)
    {
        if (src == null || clip == null) return;
        if (targetVolume > 0.002f)
        {
            if (src.clip != clip) src.clip = clip;
            if (!src.isPlaying)
            {
                src.volume = 0f;
                src.Play();
            }
            src.volume = Mathf.MoveTowards(src.volume, targetVolume, maxDelta);
        }
        else if (src.isPlaying)
        {
            src.volume = Mathf.MoveTowards(src.volume, 0f, maxDelta * 1.4f);
            if (src.volume <= 0.001f)
            {
                src.volume = 0f;
                src.Stop();
            }
        }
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
        islandStarterClip = CreateStarterIslandAmbientClip("AMB_Island1_Starter", 10.0f);
        islandWetClip = CreateWetIslandAmbientClip("AMB_Island2_Wet", 10.0f);
        islandDesertClip = CreateDesertIslandAmbientClip("AMB_Island3_Desert", 10.0f);
        streamChillClip = CreateChillStreamClip("AMB_Stream_Chill", 8.0f);
        marshChillClip = CreateChillMarshClip("AMB_Marsh_Chill", 8.0f);
        volcanoChillClip = CreateChillVolcanoClip("AMB_Volcano_Chill", 7.0f);
        desertWindChillClip = CreateChillDesertWindClip("AMB_DesertWind_Chill", 8.0f);
        successRewardClip = CreateSuccessRewardClip("SFX_Success_Reward");
        progressionRewardClip = CreateProgressionRewardClip("SFX_Progression_Reward");
        landExpandClip = CreateLandExpandClip("SFX_Land_Expand");
        rainShowerClip = CreateRainOrStormClip("SFX_Rain_Shower", 0.90f, 0.72f, seamlessLoop: false);
        pouringRainShowerClip = CreateRainOrStormClip("SFX_Pouring_Rain", 1.35f, 0.90f, seamlessLoop: false);
        riverPlaceClip = CreateRiverPlaceClip("SFX_River_Place");
        terraformRaiseClip = CreateTerraformClip("SFX_Terraform_Raise", raising: true);
        terraformLowerClip = CreateTerraformClip("SFX_Terraform_Lower", raising: false);
        cardReturnClip = CreateCardReturnClip("SFX_Card_Return");
        windSweepClip = CreateWindSweepClip("SFX_Wind_Sweep");
        divineRevivalClip = CreateDivineRevivalClip("SFX_Divine_Revival");
        buildingPlaceClip = CreateBuildingPlaceClip("SFX_Building_Place");
        stormLoopClip = CreateRainOrStormClip("AMB_Storm_Loop", 4.0f, 1.0f, seamlessLoop: true);
        wildfireLoopClip = CreateWildfireClip("AMB_Wildfire_Loop", 4.0f);
        droughtLoopClip = CreateDroughtClip("AMB_Drought_Loop", 4.0f);
        sandstormLoopClip = CreateSandstormClip("AMB_Sandstorm_Loop", 5.0f);
        heatwaveLoopClip = CreateHeatwaveClip("AMB_Heatwave_Loop", 5.0f);
        eruptionLoopClip = CreateVolcanicEruptionClip("AMB_VolcanicEruption_Loop", 5.0f);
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

    // =========================================================
    // AMBIENT ĐẶC TRƯNG RIÊNG CHO TỪNG ĐẢO (STARTER / WET / EMBER DUNE)
    // =========================================================

    private AudioClip CreateStarterIslandAmbientClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(751);

        // Đảo 1 (Starter - Rừng xanh & Đồng hoa): chỉ giữ tiếng gió qua tán lá xào xạc nhẹ thật chill, không có tiếng chim hót
        float lp1 = 0f, lp2 = 0f, lpSoft = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            // Gió nhẹ luồn qua tán lá: 2 tầng lọc mượt tạo tiếng lá xào xạc ấm áp, nhịp gió dâng rồi lắng êm
            lp1 = Mathf.Lerp(lp1, white, 0.14f);
            lp2 = Mathf.Lerp(lp2, lp1, 0.28f);
            lpSoft = Mathf.Lerp(lpSoft, white, 0.045f);

            float breezeSwell = 0.35f + 0.65f * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * 2f * u));
            float subRustle = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * 3f * u);
            float leafRustle = (lp1 - lp2 * 0.52f) * breezeSwell * subRustle * 0.78f;
            float warmAir = lpSoft * breezeSwell * 0.32f;

            samples[i] = leafRustle + warmAir;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.5f));
        NormalizePeak(samples, 0.78f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateWetIslandAmbientClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(752);

        // Đảo 2 (Wet Island - Rừng mưa & Đầm lầy): chỉ giữ tiếng mưa phùn êm dịu trên tán lá và dòng không khí ẩm mượt, đã bỏ tiếng giọt nước "tõm/tách" liên tục
        float lp1 = 0f, lp2 = 0f, lpWarm = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            lp1 = Mathf.Lerp(lp1, white, 0.18f);
            lp2 = Mathf.Lerp(lp2, lp1, 0.30f);
            lpWarm = Mathf.Lerp(lpWarm, white, 0.04f);

            float swell = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 1.5f * u);
            float rainMist = (lp1 - lp2 * 0.42f) * swell * 0.62f;
            float pondBed = lpWarm * (0.55f + 0.45f * Mathf.Cos(2f * Mathf.PI * 1f * u)) * 0.42f;

            samples[i] = rainMist + pondBed;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.5f));
        NormalizePeak(samples, 0.72f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateDesertIslandAmbientClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(753);

        // Đảo 3 (Ember Dune - Sa mạc & Núi lửa): gió sa mạc thổi uốn lượn rõ nhịp + tiếng than nóng lách tách nhẹ + âm địa nhiệt trầm ấm
        float windLp1 = 0f, windLp2 = 0f, geoLp = 0f;
        float windWhistlePhase = 0f;
        float emberCrackleEnv = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            // Gió sa mạc dâng lên rồi rút xuống rõ rệt (2 đợt gió trong 10s)
            float duneSwell = 0.28f + 0.72f * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * 2f * u));
            windLp1 = Mathf.Lerp(windLp1, white, 0.14f);
            windLp2 = Mathf.Lerp(windLp2, windLp1, 0.045f);
            float sandWind = (windLp1 - windLp2 * 0.65f) * duneSwell * 0.65f;

            // Tiếng gió rít trầm êm đặc trưng hoang mạc (320-480Hz rất mềm)
            float whistleFreq = Mathf.Lerp(310f, 470f, duneSwell);
            windWhistlePhase += 2f * Mathf.PI * whistleFreq / sampleRate;
            float desertHowl = Mathf.Sin(windWhistlePhase) * duneSwell * duneSwell * 0.14f;

            // Địa nhiệt núi lửa trầm + tàn than lách tách nhẹ
            geoLp = Mathf.Lerp(geoLp, white, 0.022f);
            float warmGeo = geoLp * 0.55f + Mathf.Sin(2f * Mathf.PI * 76f * t) * 0.08f;

            if (rng.NextDouble() < 0.0014)
                emberCrackleEnv = 0.45f + (float)rng.NextDouble() * 0.35f;
            else
                emberCrackleEnv *= 0.968f;
            float emberPop = white * emberCrackleEnv * 0.32f;

            samples[i] = sandWind + desertHowl + warmGeo + emberPop;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.5f));
        NormalizePeak(samples, 0.88f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    // =========================================================
    // AMBIENT MÔI TRƯỜNG CHILL (SUỐI/THÁC, HỒ/ĐẦM LẦY, NÚI LỬA, GIÓ SA MẠC)
    // =========================================================

    private AudioClip CreateChillStreamClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(701);

        float lp1 = 0f, lp2 = 0f, lp3 = 0f;
        float b1Env = 0f, b1Freq = 620f, b1Phase = 0f;
        float b2Env = 0f, b2Freq = 980f, b2Phase = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            // Tiếng nước suối chảy & thác nhỏ rõ chất nước róc rách (band-pass mượt 450–2200Hz) nhưng cực chill, không rít
            lp1 = Mathf.Lerp(lp1, white, 0.30f);
            lp2 = Mathf.Lerp(lp2, lp1, 0.14f);
            lp3 = Mathf.Lerp(lp3, lp2, 0.05f);
            float babbleBand = (lp1 - lp2 * 0.62f) * (0.76f + 0.24f * Mathf.Sin(2f * Mathf.PI * 3f * u));
            float waterBody = lp3 * 0.45f;

            // 2 lớp bong bóng/giọt nước róc rách xen kẽ để nghe ra ngay tiếng suối chảy
            if (rng.NextDouble() < 0.0018)
            {
                b1Env = 0.45f + (float)rng.NextDouble() * 0.35f;
                b1Freq = 460f + (float)rng.NextDouble() * 440f;
                b1Phase = 0f;
            }
            b1Env *= 0.9955f;
            b1Freq += 280f / sampleRate;
            b1Phase += 2f * Mathf.PI * b1Freq / sampleRate;

            if (rng.NextDouble() < 0.0014)
            {
                b2Env = 0.38f + (float)rng.NextDouble() * 0.30f;
                b2Freq = 880f + (float)rng.NextDouble() * 620f;
                b2Phase = 0f;
            }
            b2Env *= 0.9942f;
            b2Freq += 360f / sampleRate;
            b2Phase += 2f * Mathf.PI * b2Freq / sampleRate;

            float droplets = (Mathf.Sin(b1Phase) * b1Env + Mathf.Sin(b2Phase) * b2Env) * 0.36f;
            samples[i] = babbleBand * 0.72f + waterBody + droplets;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.45f));
        NormalizePeak(samples, 0.78f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateChillMarshClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(702);

        float lpWater = 0f, lpMid = 0f;
        float dropEnv = 0f, dropFreq = 520f, dropPhase = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            // Nước hồ sen / đầm lầy gợn sóng êm + tiếng giọt nước rõ nhẹ
            lpMid = Mathf.Lerp(lpMid, white, 0.16f);
            lpWater = Mathf.Lerp(lpWater, lpMid, 0.08f);
            float lap = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 2f * u);

            if (rng.NextDouble() < 0.00085)
            {
                dropEnv = 0.48f;
                dropFreq = 420f + (float)rng.NextDouble() * 380f;
                dropPhase = 0f;
            }
            dropEnv *= 0.9948f;
            dropFreq += 310f / sampleRate;
            dropPhase += 2f * Mathf.PI * dropFreq / sampleRate;
            float plip = Mathf.Sin(dropPhase) * dropEnv * 0.42f;

            samples[i] = (lpWater * 0.70f + (lpMid - lpWater) * 0.35f) * lap + plip;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.45f));
        NormalizePeak(samples, 0.72f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateChillVolcanoClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(703);

        float deep = 0f;
        float bubbleEnv = 0f;
        float bubblePhase = 0f;
        float bubbleFreq = 110f;

        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            // Tiếng địa nhiệt trầm ấm + bọt dung nham sôi ùng ục rõ ràng mà không ồn
            deep = Mathf.Lerp(deep, white, 0.028f);
            float pulse = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 1.5f * u);

            if (rng.NextDouble() < 0.00075)
            {
                bubbleEnv = 0.52f;
                bubbleFreq = 92f + (float)rng.NextDouble() * 88f;
                bubblePhase = 0f;
            }
            bubbleEnv *= 0.9968f;
            bubbleFreq += 65f / sampleRate;
            bubblePhase += 2f * Mathf.PI * bubbleFreq / sampleRate;
            float lavaBubble = Mathf.Sin(bubblePhase) * bubbleEnv * 0.45f;

            samples[i] = deep * pulse * 0.80f + lavaBubble;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.4f));
        NormalizePeak(samples, 0.74f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateChillDesertWindClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(704);

        float lp1 = 0f, lp2 = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp1 = Mathf.Lerp(lp1, white, 0.055f);
            lp2 = Mathf.Lerp(lp2, lp1, 0.14f);
            float breeze = (lp1 - lp2 * 0.65f) * (0.45f + 0.55f * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * 1f * u)));
            samples[i] = breeze;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.45f));
        NormalizePeak(samples, 0.36f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    // =========================================================
    // 3 THIÊN TAI ĐẢO 3 (SANDSTORM, HEATWAVE, VOLCANIC ERUPTION)
    // =========================================================

    private AudioClip CreateSandstormClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(705);

        float lp1 = 0f, lp2 = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp1 = Mathf.Lerp(lp1, white, 0.16f);
            lp2 = Mathf.Lerp(lp2, lp1, 0.06f);
            float gust = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 1.5f * u);
            float grit = (lp1 - lp2) * 0.65f + lp2 * 0.55f;
            samples[i] = grit * gust;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.3f));
        NormalizePeak(samples, 0.50f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateHeatwaveClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(706);

        float lp = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = Mathf.Lerp(lp, white, 0.035f);
            float hum = Mathf.Sin(2f * Mathf.PI * 128f * t) * 0.18f
                      + Mathf.Sin(2f * Mathf.PI * 192f * t) * 0.09f;
            float shimmer = 0.60f + 0.40f * Mathf.Sin(2f * Mathf.PI * 2f * u);
            samples[i] = (lp * 0.72f + hum) * shimmer;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.3f));
        NormalizePeak(samples, 0.46f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateVolcanicEruptionClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(707);

        float rumble = 0f;
        float emberEnv = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            rumble = Mathf.Lerp(rumble, white, 0.025f);
            float surge = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 1.2f * u);

            if (rng.NextDouble() < 0.0022)
                emberEnv = 0.45f + (float)rng.NextDouble() * 0.35f;
            else
                emberEnv *= 0.96f;

            float crackle = white * emberEnv * 0.35f;
            samples[i] = rumble * surge * 0.95f + crackle;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.3f));
        NormalizePeak(samples, 0.55f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    // =========================================================
    // SFX THẺ BÀI SPECIAL & CÔNG TRÌNH
    // =========================================================

    private AudioClip CreateRiverPlaceClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.42f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(711);
        float lp = 0f;
        float plopPhase = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = t / duration;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = Mathf.Lerp(lp, white, 0.14f);

            float plopFreq = Mathf.Lerp(320f, 680f, Mathf.Clamp01(u / 0.32f));
            plopPhase += 2f * Mathf.PI * plopFreq / sampleRate;
            float plop = Mathf.Sin(plopPhase) * Mathf.Exp(-9f * u) * 0.55f;
            float ripple = lp * Mathf.Clamp01(u / 0.12f) * Mathf.Pow(1f - u, 1.5f) * 0.45f;
            samples[i] = plop + ripple;
        }

        NormalizePeak(samples, 0.68f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateTerraformClip(string name, bool raising)
    {
        const int sampleRate = 44100;
        const float duration = 0.28f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(raising ? 712 : 713);
        float lp = 0f;
        float phase = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float f = raising ? Mathf.Lerp(130f, 260f, u) : Mathf.Lerp(240f, 110f, u);
            phase += 2f * Mathf.PI * f / sampleRate;
            float body = Mathf.Sin(phase) * 0.65f;
            lp = Mathf.Lerp(lp, (float)(rng.NextDouble() * 2.0 - 1.0), 0.12f);
            float env = Mathf.Clamp01(u / 0.10f) * Mathf.Pow(1f - u, 1.6f);
            samples[i] = (body + lp * 0.45f) * env;
        }

        NormalizePeak(samples, 0.72f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateCardReturnClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.22f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(714);
        float lp = 0f;
        float phase = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float f = Mathf.Lerp(360f, 740f, u);
            phase += 2f * Mathf.PI * f / sampleRate;
            lp = Mathf.Lerp(lp, (float)(rng.NextDouble() * 2.0 - 1.0), 0.22f);
            float env = Mathf.Sin(u * Mathf.PI);
            samples[i] = (Mathf.Sin(phase) * 0.45f + lp * 0.55f) * env;
        }

        NormalizePeak(samples, 0.68f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateWindSweepClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.55f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(715);
        float lp1 = 0f, lp2 = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            float cutoff = Mathf.Lerp(0.06f, 0.24f, Mathf.Sin(u * Mathf.PI));
            lp1 = Mathf.Lerp(lp1, white, cutoff);
            lp2 = Mathf.Lerp(lp2, lp1, 0.25f);
            float env = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 1.3f);
            samples[i] = (lp1 - lp2 * 0.5f) * env;
        }

        NormalizePeak(samples, 0.66f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateDivineRevivalClip(string name)
    {
        return CreateToneSequenceClip(
            name,
            new[] { 523.25f, 659.25f, 783.99f, 1046.50f, 1318.51f },
            new[] { 0.00f, 0.06f, 0.12f, 0.18f, 0.25f },
            new[] { 0.30f, 0.32f, 0.36f, 0.42f, 0.58f },
            harmonic2: 0.32f,
            volume: 0.36f,
            decayRate: 3.4f);
    }

    private AudioClip CreateBuildingPlaceClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.32f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(716);
        float lp = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = t / duration;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = Mathf.Lerp(lp, white, 0.16f);

            // 2 nhịp đặt gỗ/đá ấm chắc (0.00s và 0.09s) + nốt ấm nhẹ
            float hit1 = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(190f, 92f, Mathf.Clamp01(t / 0.10f)) * t) * Mathf.Exp(-24f * t);
            float t2 = t - 0.09f;
            float hit2 = t2 >= 0f ? Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 135f, Mathf.Clamp01(t2 / 0.12f)) * t2) * Mathf.Exp(-18f * t2) * 0.85f : 0f;
            float chime = t2 >= 0f ? Mathf.Sin(2f * Mathf.PI * 587.33f * t2) * Mathf.Exp(-10f * t2) * 0.24f : 0f;
            samples[i] = hit1 * 0.75f + hit2 + lp * Mathf.Exp(-12f * u) * 0.25f + chime;
        }

        NormalizePeak(samples, 0.76f);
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
            // 4. Reedle (Nhái/Ếch cây Đảo 2 - tiếng "kíp-kíp-kíp" 3 nhịp cao giòn, tách hẳn Frondle & Puddleaf)
            new CreatureVoiceSpec {
                key = "reedle",
                startFreqs = new[] { 680f, 760f, 720f }, endFreqs = new[] { 960f, 1060f, 990f },
                starts = new[] { 0.00f, 0.085f, 0.17f }, durations = new[] { 0.06f, 0.06f, 0.075f },
                harmonic2 = 0.30f, harmonic3 = 0.12f, vibratoHz = 36f, vibratoDepth = 0.04f, decayRate = 6.8f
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
            // 9. Puddleaf (Cóc hoa Đảo 2 - 1 tiếng "ừm-ồm..." bass trầm dài, khác hẳn Frondle & Reedle)
            new CreatureVoiceSpec {
                key = "puddleaf",
                startFreqs = new[] { 112f }, endFreqs = new[] { 165f },
                starts = new[] { 0.00f }, durations = new[] { 0.42f },
                harmonic2 = 0.60f, harmonic3 = 0.32f, vibratoHz = 18f, vibratoDepth = 0.07f, decayRate = 3.2f
            },
            // 10. Heliko (Chim vẹt - tiếng huýt/kêu vẹt rộn ràng)
            new CreatureVoiceSpec {
                key = "heliko",
                startFreqs = new[] { 920f, 1320f }, endFreqs = new[] { 1460f, 980f },
                starts = new[] { 0.00f, 0.12f }, durations = new[] { 0.10f, 0.16f },
                harmonic2 = 0.38f, harmonic3 = 0.18f, vibratoHz = 18f, vibratoDepth = 0.04f, decayRate = 4.5f
            },
            // 11. Bramblet (Hươu rừng - tiếng kêu mềm ấm dịu dàng)
            new CreatureVoiceSpec {
                key = "bramblet",
                startFreqs = new[] { 560f, 490f }, endFreqs = new[] { 620f, 410f },
                starts = new[] { 0.00f, 0.17f }, durations = new[] { 0.15f, 0.22f },
                harmonic2 = 0.42f, harmonic3 = 0.16f, vibratoHz = 9f, vibratoDepth = 0.025f, decayRate = 3.8f
            },
            // 12. Petaluff (Sâu bướm - tiếng ríu nhỏ dễ thương)
            new CreatureVoiceSpec {
                key = "petaluff",
                startFreqs = new[] { 1420f, 1680f }, endFreqs = new[] { 1760f, 1520f },
                starts = new[] { 0.00f, 0.08f }, durations = new[] { 0.065f, 0.075f },
                harmonic2 = 0.18f, harmonic3 = 0.06f, vibratoHz = 22f, vibratoDepth = 0.03f, decayRate = 6.2f
            },
            // 13. Craggle (Cua rêu - tiếng càng gõ "tách tách tách" vui tai)
            new CreatureVoiceSpec {
                key = "craggle",
                startFreqs = new[] { 860f, 1040f, 920f }, endFreqs = new[] { 420f, 510f, 460f },
                starts = new[] { 0.00f, 0.085f, 0.17f }, durations = new[] { 0.045f, 0.045f, 0.055f },
                harmonic2 = 0.35f, harmonic3 = 0.22f, vibratoHz = 0f, vibratoDepth = 0f, decayRate = 9.0f
            },
            // 14. Iriwing (Chuồn chuồn - tiếng vỗ cánh mỏng rung nhẹ lấp lánh)
            new CreatureVoiceSpec {
                key = "iriwing",
                startFreqs = new[] { 620f, 680f }, endFreqs = new[] { 740f, 590f },
                starts = new[] { 0.00f, 0.14f }, durations = new[] { 0.15f, 0.16f },
                harmonic2 = 0.26f, harmonic3 = 0.12f, vibratoHz = 44f, vibratoDepth = 0.075f, decayRate = 4.6f
            },
            // --- ĐẢO 3: EMBER DUNE (16 LOÀI) ---
            // 15. Sparkrunner (Chim chạy bộ sa mạc - "míp-míp!" luyến xuống nhanh, khác hẳn sóc Spriglide)
            new CreatureVoiceSpec {
                key = "sparkrunner",
                startFreqs = new[] { 1620f, 1480f }, endFreqs = new[] { 1180f, 1020f },
                starts = new[] { 0.00f, 0.11f }, durations = new[] { 0.085f, 0.10f },
                harmonic2 = 0.28f, harmonic3 = 0.12f, vibratoHz = 10f, vibratoDepth = 0.02f, decayRate = 5.4f
            },
            // 16. Gildscarab (Bọ hung vàng - cánh vo ve nhẹ kèm ánh leng keng)
            new CreatureVoiceSpec {
                key = "gildscarab",
                startFreqs = new[] { 480f, 1760f }, endFreqs = new[] { 540f, 1980f },
                starts = new[] { 0.00f, 0.06f }, durations = new[] { 0.22f, 0.16f },
                harmonic2 = 0.30f, harmonic3 = 0.14f, vibratoHz = 48f, vibratoDepth = 0.065f, decayRate = 4.5f
            },
            // 17. Agavethorn (Thằn lằn gai xương rồng - tiếng tặc lưỡi / rít nhỏ ấm)
            new CreatureVoiceSpec {
                key = "agavethorn",
                startFreqs = new[] { 640f, 520f }, endFreqs = new[] { 380f, 320f },
                starts = new[] { 0.00f, 0.11f }, durations = new[] { 0.08f, 0.12f },
                harmonic2 = 0.42f, harmonic3 = 0.22f, vibratoHz = 30f, vibratoDepth = 0.05f, decayRate = 6.0f
            },
            // 18. Ambersting (Bọ cạp hổ phách - tiếng càng kẹp sắc + rít cao tách biệt khỏi cua Craggle)
            new CreatureVoiceSpec {
                key = "ambersting",
                startFreqs = new[] { 1680f, 1340f }, endFreqs = new[] { 820f, 1920f },
                starts = new[] { 0.00f, 0.09f }, durations = new[] { 0.045f, 0.13f },
                harmonic2 = 0.45f, harmonic3 = 0.30f, vibratoHz = 38f, vibratoDepth = 0.06f, decayRate = 7.2f
            },
            // 19. Pyrosable (Linh dương sừng lửa - tiếng "be-eee" thanh ấm)
            new CreatureVoiceSpec {
                key = "pyrosable",
                startFreqs = new[] { 340f, 360f }, endFreqs = new[] { 410f, 310f },
                starts = new[] { 0.00f, 0.16f }, durations = new[] { 0.17f, 0.24f },
                harmonic2 = 0.50f, harmonic3 = 0.24f, vibratoHz = 18f, vibratoDepth = 0.055f, decayRate = 3.4f
            },
            // 20. Sunquill (Chim thư ký chân dài - hót giòn 2 nhịp)
            new CreatureVoiceSpec {
                key = "sunquill",
                startFreqs = new[] { 860f, 1140f }, endFreqs = new[] { 1220f, 890f },
                starts = new[] { 0.00f, 0.13f }, durations = new[] { 0.11f, 0.16f },
                harmonic2 = 0.34f, harmonic3 = 0.14f, vibratoHz = 14f, vibratoDepth = 0.03f, decayRate = 4.6f
            },
            // 21. Floradiloph (Khủng long mào hoa - "khì-chíp" tinh nghịch)
            new CreatureVoiceSpec {
                key = "floradiloph",
                startFreqs = new[] { 540f, 980f }, endFreqs = new[] { 880f, 1480f },
                starts = new[] { 0.00f, 0.10f }, durations = new[] { 0.09f, 0.13f },
                harmonic2 = 0.38f, harmonic3 = 0.16f, vibratoHz = 26f, vibratoDepth = 0.045f, decayRate = 5.4f
            },
            // 22. Prismfin (Cá chuồn ngũ sắc - tiếng cá nhảy vỗ nước "tõm-tách" trong trẻo)
            new CreatureVoiceSpec {
                key = "prismfin",
                startFreqs = new[] { 340f, 760f, 1120f }, endFreqs = new[] { 860f, 1280f, 1420f },
                starts = new[] { 0.00f, 0.065f, 0.13f }, durations = new[] { 0.075f, 0.085f, 0.11f },
                harmonic2 = 0.22f, harmonic3 = 0.08f, vibratoHz = 12f, vibratoDepth = 0.02f, decayRate = 6.0f
            },
            // 23. Vapormel (Lạc đà suối hơi nước - tiếng gừ trầm hiền lành)
            new CreatureVoiceSpec {
                key = "vapormel",
                startFreqs = new[] { 168f, 195f }, endFreqs = new[] { 192f, 152f },
                starts = new[] { 0.00f, 0.20f }, durations = new[] { 0.20f, 0.28f },
                harmonic2 = 0.52f, harmonic3 = 0.26f, vibratoHz = 9f, vibratoDepth = 0.035f, decayRate = 3.2f
            },
            // 24. Miraray (Cá đuối bay ảo ảnh - tiếng ngân du dương mềm mại như chuông nước)
            new CreatureVoiceSpec {
                key = "miraray",
                startFreqs = new[] { 392f, 523.25f }, endFreqs = new[] { 466.16f, 587.33f },
                starts = new[] { 0.00f, 0.14f }, durations = new[] { 0.32f, 0.42f },
                harmonic2 = 0.24f, harmonic3 = 0.08f, vibratoHz = 5.5f, vibratoDepth = 0.025f, decayRate = 2.6f
            },
            // 25. Miragelynx (Linh miêu ảo ảnh - tiếng mèo rừng "meo-gừ" thanh thoát)
            new CreatureVoiceSpec {
                key = "miragelynx",
                startFreqs = new[] { 520f, 680f }, endFreqs = new[] { 780f, 440f },
                starts = new[] { 0.00f, 0.11f }, durations = new[] { 0.12f, 0.24f },
                harmonic2 = 0.40f, harmonic3 = 0.18f, vibratoHz = 11f, vibratoDepth = 0.03f, decayRate = 3.6f
            },
            // 26. Cinderlotl (Kỳ nhông lửa Axolotl - tiếng "chíp-chụt" dễ thương)
            new CreatureVoiceSpec {
                key = "cinderlotl",
                startFreqs = new[] { 780f, 620f }, endFreqs = new[] { 1260f, 940f },
                starts = new[] { 0.00f, 0.11f }, durations = new[] { 0.09f, 0.11f },
                harmonic2 = 0.28f, harmonic3 = 0.10f, vibratoHz = 16f, vibratoDepth = 0.03f, decayRate = 5.6f
            },
            // 27. Ashplume (Hồng hạc tro hồng - 3 nhịp "kéc-kéc-kéc" mũi giòn, khác hẳn thiên nga Lotelle)
            new CreatureVoiceSpec {
                key = "ashplume",
                startFreqs = new[] { 560f, 590f, 540f }, endFreqs = new[] { 480f, 510f, 450f },
                starts = new[] { 0.00f, 0.11f, 0.22f }, durations = new[] { 0.08f, 0.08f, 0.11f },
                harmonic2 = 0.58f, harmonic3 = 0.34f, vibratoHz = 16f, vibratoDepth = 0.03f, decayRate = 5.8f
            },
            // 28. Calderoise (Rùa đá dung nham - tiếng rền siêu trầm 84Hz chậm rãi, khác hẳn bò Heathorn & lạc đà Vapormel)
            new CreatureVoiceSpec {
                key = "calderoise",
                startFreqs = new[] { 86f }, endFreqs = new[] { 66f },
                starts = new[] { 0.00f }, durations = new[] { 0.62f },
                harmonic2 = 0.42f, harmonic3 = 0.16f, vibratoHz = 3.2f, vibratoDepth = 0.015f, decayRate = 2.1f
            },
        };

        for (int i = 0; i < specs.Length; i++)
            creatureVoiceClips[specs[i].key] = CreateCreatureVoiceClip(specs[i]);

        // Ghi đè bằng bộ tổng hợp formant chuyên biệt cho Dandrift, Heathorn, Galume, Frondle, Mesamoth (voi ma mút), Pyrohawk (chim ưng)
        creatureVoiceClips["dandrift"] = CreatePuppyBarkClip("SFX_Voice_dandrift");
        creatureVoiceClips["heathorn"] = CreateCowMooClip("SFX_Voice_heathorn");
        creatureVoiceClips["galume"] = CreatePeacockCallClip("SFX_Voice_galume");
        creatureVoiceClips["frondle"] = CreateFrogCroakClip("SFX_Voice_frondle");
        creatureVoiceClips["mesamoth"] = CreateMammothTrumpetClip("SFX_Voice_mesamoth");
        creatureVoiceClips["pyrohawk"] = CreateHawkCryClip("SFX_Voice_pyrohawk");
    }

    private AudioClip CreateMammothTrumpetClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.78f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        // Tiếng voi ma mút rống trầm ấm "bù-ùuu..." (lọc mềm để ấm tai, không gắt)
        float phase = 0f;
        float lp = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = t / duration;
            float f0 = u < 0.30f
                ? Mathf.Lerp(185f, 340f, Mathf.Pow(u / 0.30f, 0.8f))
                : Mathf.Lerp(340f, 215f, (u - 0.30f) / 0.70f);
            f0 *= 1f + 0.025f * Mathf.Sin(2f * Mathf.PI * 11f * t);
            phase += 2f * Mathf.PI * f0 / sampleRate;

            float horn = 0f;
            for (int h = 1; h <= 7; h++)
            {
                float hf = f0 * h;
                float formant = Mathf.Exp(-Mathf.Pow((hf - 720f) / 340f, 2f));
                horn += Mathf.Sin(phase * h) * (1f / Mathf.Pow(h, 0.85f)) * (0.30f + 0.90f * formant);
            }

            lp = Mathf.Lerp(lp, horn, 0.26f);
            float atk = Mathf.Clamp01(t / 0.045f);
            float rel = u > 0.70f ? Mathf.Pow(1f - (u - 0.70f) / 0.30f, 1.5f) : 1f;
            samples[i] = lp * atk * rel;
        }

        NormalizePeak(samples, 0.80f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateHawkCryClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.60f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        // Tiếng chim ưng / phượng hoàng lửa "ki-éee..." vang thanh, gọn nhẹ không chói
        float phase = 0f;
        float lp = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = t / duration;
            float f0 = u < 0.18f
                ? Mathf.Lerp(1180f, 1520f, u / 0.18f)
                : Mathf.Lerp(1520f, 940f, Mathf.Pow((u - 0.18f) / 0.82f, 0.9f));
            f0 *= 1f + 0.018f * Mathf.Sin(2f * Mathf.PI * 22f * t);
            phase += 2f * Mathf.PI * f0 / sampleRate;

            float cry = Mathf.Sin(phase) * 0.75f
                      + Mathf.Sin(phase * 2f) * 0.32f
                      + Mathf.Sin(phase * 3f) * 0.12f;
            lp = Mathf.Lerp(lp, cry, 0.32f);
            float atk = Mathf.Clamp01(t / 0.025f);
            float rel = u > 0.65f ? Mathf.Pow(1f - (u - 0.65f) / 0.35f, 1.6f) : 1f;
            samples[i] = lp * atk * rel;
        }

        NormalizePeak(samples, 0.76f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreatePeacockCallClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.72f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        // Tiếng chim công kêu đặc trưng "i-àooo..." (vang, thanh, hơi khàn mũi nhẹ, kéo dài và luyến xuống)
        float phase = 0f;
        float lp = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = t / duration;

            float f0 = u < 0.22f
                ? Mathf.Lerp(620f, 940f, u / 0.22f)
                : Mathf.Lerp(940f, 510f, Mathf.Pow((u - 0.22f) / 0.78f, 0.85f));
            f0 *= 1f + 0.022f * Mathf.Sin(2f * Mathf.PI * 14f * t);
            phase += 2f * Mathf.PI * f0 / sampleRate;

            float vocal = 0f;
            for (int h = 1; h <= 7; h++)
            {
                float hf = f0 * h;
                float formant1 = Mathf.Exp(-Mathf.Pow((hf - 1550f) / 480f, 2f));
                float formant2 = 0.55f * Mathf.Exp(-Mathf.Pow((hf - 2700f) / 600f, 2f));
                float amp = (1f / Mathf.Pow(h, 0.8f)) * (0.25f + 0.90f * formant1 + formant2);
                vocal += Mathf.Sin(phase * h) * amp;
            }

            lp = Mathf.Lerp(lp, vocal, 0.36f);
            float atk = Mathf.Clamp01(t / 0.035f);
            float rel = u > 0.72f ? Mathf.Pow(1f - (u - 0.72f) / 0.28f, 1.5f) : 1f;
            samples[i] = lp * atk * rel;
        }

        NormalizePeak(samples, 0.82f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateFrogCroakClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.50f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        // Tiếng ếch kêu "ộp... ộp!" 2 nhịp sống động, có độ rung thanh quản đặc trưng của ếch
        float[] starts = { 0.00f, 0.23f };
        float[] durs = { 0.16f, 0.19f };
        for (int b = 0; b < starts.Length; b++)
        {
            int startIdx = Mathf.RoundToInt(starts[b] * sampleRate);
            int count = Mathf.Min(Mathf.RoundToInt(durs[b] * sampleRate), sampleCount - startIdx);
            float phase = 0f;
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float nt = (float)i / sampleRate;
                float u = (float)i / count;
                float f0 = Mathf.Lerp(210f, 440f, Mathf.Pow(u, 0.65f));
                phase += 2f * Mathf.PI * f0 / sampleRate;

                float pulseTrain = 0f;
                for (int h = 1; h <= 6; h++)
                {
                    float hf = f0 * h;
                    float formant = Mathf.Exp(-Mathf.Pow((hf - 680f) / 300f, 2f));
                    pulseTrain += Mathf.Sin(phase * h) * (1f / Mathf.Pow(h, 0.85f)) * (0.35f + 0.90f * formant);
                }

                // Rung cổ họng ếch (~34 Hz)
                float croakMod = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 34f * nt);
                float env = Mathf.Clamp01(nt / 0.012f) * Mathf.Exp(-3.6f * u);
                lp = Mathf.Lerp(lp, pulseTrain * croakMod * env, 0.42f);
                samples[startIdx + i] += lp;
            }
        }

        NormalizePeak(samples, 0.86f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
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
        if (raw.Contains("heathorn") || raw.Contains("highlandcow")) return "heathorn";
        if (raw.Contains("reedle") || raw.Contains("mudskipper")) return "reedle";
        if (raw.Contains("lotelle") || raw.Contains("lotusswan") || raw.Contains("swan") || raw.Contains("thiennga")) return "lotelle";
        if (raw.Contains("rivlet") || raw.Contains("otter") || raw.Contains("raica")) return "rivlet";
        if (raw.Contains("pebbara") || raw.Contains("capybara")) return "pebbara";
        if (raw.Contains("fernkin") || raw.Contains("grassfox")) return "fernkin";
        if (raw.Contains("puddleaf") || raw.Contains("blossomfrog") || raw.Contains("echhoa") || raw.Contains("toad")) return "puddleaf";
        if (raw.Contains("heliko") || raw.Contains("parrot") || raw.Contains("chimvet")) return "heliko";
        if (raw.Contains("galume") || raw.Contains("peacock") || raw.Contains("chimcong")) return "galume";
        if (raw.Contains("frondle") || raw.Contains("grasshopper")) return "frondle";
        if (raw.Contains("bramblet") || raw.Contains("deer")) return "bramblet";
        if (raw.Contains("petaluff") || raw.Contains("caterpillar")) return "petaluff";
        if (raw.Contains("craggle") || raw.Contains("mossycrab") || raw.Contains("crab")) return "craggle";
        if (raw.Contains("iriwing") || raw.Contains("dragonfly")) return "iriwing";
        if (raw.Contains("sparkrunner")) return "sparkrunner";
        if (raw.Contains("gildscarab")) return "gildscarab";
        if (raw.Contains("agavethorn")) return "agavethorn";
        if (raw.Contains("ambersting")) return "ambersting";
        if (raw.Contains("mesamoth")) return "mesamoth";
        if (raw.Contains("pyrosable")) return "pyrosable";
        if (raw.Contains("sunquill")) return "sunquill";
        if (raw.Contains("floradiloph")) return "floradiloph";
        if (raw.Contains("prismfin")) return "prismfin";
        if (raw.Contains("vapormel")) return "vapormel";
        if (raw.Contains("miraray")) return "miraray";
        if (raw.Contains("miragelynx")) return "miragelynx";
        if (raw.Contains("cinderlotl")) return "cinderlotl";
        if (raw.Contains("ashplume")) return "ashplume";
        if (raw.Contains("calderoise")) return "calderoise";
        if (raw.Contains("pyrohawk")) return "pyrohawk";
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
