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
    private AudioSource islandFrostAmbientSource;
    private AudioSource islandSolumbraDayAmbientSource;
    private AudioSource islandSolumbraNightAmbientSource;
    private AudioSource streamAmbientSource;
    private AudioSource marshAmbientSource;
    private AudioSource volcanoAmbientSource;
    private AudioSource desertWindAmbientSource;
    private AudioSource stormLoopSource;
    private AudioSource rainSquallLoopSource;
    private AudioSource dampMistLoopSource;
    private AudioSource monsoonTempestLoopSource;
    private AudioSource fireLoopSource;
    private AudioSource droughtLoopSource;
    private AudioSource sandstormLoopSource;
    private AudioSource heatwaveLoopSource;
    private AudioSource eruptionLoopSource;
    private AudioSource frostGaleLoopSource;
    private AudioSource blizzardLoopSource;
    private AudioSource hailstormLoopSource;
    private AudioSource solarEclipseLoopSource;
    private AudioSource lunarEclipseLoopSource;
    private AudioSource solarStormLoopSource;
    private AudioSource umbralCorruptionLoopSource;

    private AudioClip clickClip;
    private AudioClip placeClip;
    private AudioClip frostPlaceClip;
    private AudioClip solumbraEdenPlaceClip;
    private AudioClip solumbraMothhavenPlaceClip;
    private AudioClip solumbraStarwellPlaceClip;
    private AudioClip cardClip;
    private AudioClip coinSpendClip;
    private AudioClip creaturePlaceClip;
    private AudioClip oceanWavesClip;
    private AudioClip islandStarterClip;
    private AudioClip islandWetClip;
    private AudioClip islandDesertClip;
    private AudioClip islandFrostClip;
    private AudioClip islandSolumbraDayClip;
    private AudioClip islandSolumbraNightClip;
    private AudioClip dayToNightClip;
    private AudioClip nightToDayClip;
    private AudioClip solumbraShiftClip;
    private AudioClip rainbowSunbreakClip;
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
    private AudioClip thermalWarmthClip;
    private AudioClip divineRevivalClip;
    private AudioClip buildingPlaceClip;
    private AudioClip stormLoopClip;
    private AudioClip rainSquallLoopClip;
    private AudioClip dampMistLoopClip;
    private AudioClip monsoonTempestLoopClip;
    private AudioClip wildfireLoopClip;
    private AudioClip droughtLoopClip;
    private AudioClip sandstormLoopClip;
    private AudioClip heatwaveLoopClip;
    private AudioClip eruptionLoopClip;
    private AudioClip frostGaleLoopClip;
    private AudioClip blizzardLoopClip;
    private AudioClip hailstormLoopClip;
    private AudioClip solarEclipseLoopClip;
    private AudioClip lunarEclipseLoopClip;
    private AudioClip solarStormLoopClip;
    private AudioClip umbralCorruptionLoopClip;
    private readonly Dictionary<string, AudioClip> creatureVoiceClips = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);

    private float lastCoinSpendTime = -10f;
    private float lastSuccessRewardTime = -10f;
    private float lastCreatureVoiceTime = -10f;
    private float lastSolumbraShiftTime = -10f;
    private float ambientCheckTimer = 0f;
    private float ambientCreatureChirpTimer = 4.5f;
    private string lastAmbientIslandId;
    private HexCameraController cachedCamController;
    private RiverNetworkManager cachedRiverManager;
    private LumiWorld.Acs.TimeSystem.GlobalDayNightRuntime subscribedDayNight;

    private float targetOceanGain = 0f;
    private float targetIslandStarterGain = 0f;
    private float targetIslandWetGain = 0f;
    private float targetIslandDesertGain = 0f;
    private float targetIslandFrostGain = 0f;
    private float targetIslandSolumbraDayGain = 0f;
    private float targetIslandSolumbraNightGain = 0f;
    private float targetStreamGain = 0f;
    private float targetMarshGain = 0f;
    private float targetVolcanoGain = 0f;
    private float targetDesertWindGain = 0f;
    private float targetStormGain = 0f;
    private float targetRainSquallGain = 0f;
    private float targetDampMistGain = 0f;
    private float targetMonsoonTempestGain = 0f;
    private float targetFireGain = 0f;
    private float targetDroughtGain = 0f;
    private float targetSandstormGain = 0f;
    private float targetHeatwaveGain = 0f;
    private float targetEruptionGain = 0f;
    private float targetFrostGaleGain = 0f;
    private float targetBlizzardGain = 0f;
    private float targetHailstormGain = 0f;
    private float targetSolarEclipseGain = 0f;
    private float targetLunarEclipseGain = 0f;
    private float targetSolarStormGain = 0f;
    private float targetUmbralCorruptionGain = 0f;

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
        if (subscribedDayNight != null)
        {
            subscribedDayNight.PhaseChanged -= HandleDayNightPhaseChanged;
            subscribedDayNight = null;
        }
        if (instance == this) instance = null;
    }

    private void EnsureDayNightSubscription()
    {
        var dn = LumiWorld.Acs.TimeSystem.GlobalDayNightRuntime.Instance;
        if (subscribedDayNight == dn) return;
        if (subscribedDayNight != null)
            subscribedDayNight.PhaseChanged -= HandleDayNightPhaseChanged;
        subscribedDayNight = dn;
        if (subscribedDayNight != null)
            subscribedDayNight.PhaseChanged += HandleDayNightPhaseChanged;
    }

    private void HandleDayNightPhaseChanged(LumiWorld.Acs.TimeSystem.DayNightPhase from, LumiWorld.Acs.TimeSystem.DayNightPhase to, bool manual)
    {
        if (currentBgmContext != BgmContext.InGame || LoadingScreen.IsShowing || IsMuted || bgmExternallyPaused)
            return;

        if (manual)
            PlaySolumbraShift();
        else
            PlayDayNightTransition(to == LumiWorld.Acs.TimeSystem.DayNightPhase.Night);
    }

    private void OnApplicationQuit()
    {
        isShuttingDown = true;
    }

    private void Update()
    {
        EnsureDayNightSubscription();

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
        islandFrostAmbientSource = CreateLoopingSource();
        islandSolumbraDayAmbientSource = CreateLoopingSource();
        islandSolumbraNightAmbientSource = CreateLoopingSource();
        streamAmbientSource = CreateLoopingSource();
        marshAmbientSource = CreateLoopingSource();
        volcanoAmbientSource = CreateLoopingSource();
        desertWindAmbientSource = CreateLoopingSource();
        stormLoopSource = CreateLoopingSource();
        rainSquallLoopSource = CreateLoopingSource();
        dampMistLoopSource = CreateLoopingSource();
        monsoonTempestLoopSource = CreateLoopingSource();
        fireLoopSource = CreateLoopingSource();
        droughtLoopSource = CreateLoopingSource();
        sandstormLoopSource = CreateLoopingSource();
        heatwaveLoopSource = CreateLoopingSource();
        eruptionLoopSource = CreateLoopingSource();
        frostGaleLoopSource = CreateLoopingSource();
        blizzardLoopSource = CreateLoopingSource();
        hailstormLoopSource = CreateLoopingSource();
        solarEclipseLoopSource = CreateLoopingSource();
        lunarEclipseLoopSource = CreateLoopingSource();
        solarStormLoopSource = CreateLoopingSource();
        umbralCorruptionLoopSource = CreateLoopingSource();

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
            ZeroLoopSource(islandFrostAmbientSource);
            ZeroLoopSource(islandSolumbraDayAmbientSource);
            ZeroLoopSource(islandSolumbraNightAmbientSource);
            ZeroLoopSource(streamAmbientSource);
            ZeroLoopSource(marshAmbientSource);
            ZeroLoopSource(volcanoAmbientSource);
            ZeroLoopSource(desertWindAmbientSource);
            ZeroLoopSource(stormLoopSource);
            ZeroLoopSource(rainSquallLoopSource);
            ZeroLoopSource(dampMistLoopSource);
            ZeroLoopSource(monsoonTempestLoopSource);
            ZeroLoopSource(fireLoopSource);
            ZeroLoopSource(droughtLoopSource);
            ZeroLoopSource(sandstormLoopSource);
            ZeroLoopSource(heatwaveLoopSource);
            ZeroLoopSource(eruptionLoopSource);
            ZeroLoopSource(frostGaleLoopSource);
            ZeroLoopSource(blizzardLoopSource);
            ZeroLoopSource(hailstormLoopSource);
            ZeroLoopSource(solarEclipseLoopSource);
            ZeroLoopSource(lunarEclipseLoopSource);
            ZeroLoopSource(solarStormLoopSource);
            ZeroLoopSource(umbralCorruptionLoopSource);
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

    /// <summary>Âm thanh sưởi ấm / tan băng ấm áp khi dùng thẻ Thermal Warmth (Đảo 4).</summary>
    public void PlayThermalWarmth()
    {
        PlayOneShotClip(thermalWarmthClip, 0.82f);
    }

    /// <summary>Âm thanh đặt biome băng tuyết pha lê (Frostspire, Crystalglade, Driftfloe, Aurorafield - Đảo 4).</summary>
    public void PlayFrostBiomePlace()
    {
        PlayOneShotClip(frostPlaceClip ?? placeClip, 0.82f);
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

    /// <summary>Âm thanh cầu vồng ánh nắng rực rỡ khi dùng thẻ Rainbow Sunbreak (Đảo 2).</summary>
    public void PlayRainbowSunbreak()
    {
        PlayOneShotClip(rainbowSunbreakClip, 0.86f);
    }

    /// <summary>Âm thanh xoay thiên cầu / đồng hồ cát khi dùng thẻ SolumbraShift đổi pha Ngày/Đêm (Đảo 5).</summary>
    public void PlaySolumbraShift()
    {
        if (Time.unscaledTime - lastSolumbraShiftTime < 0.30f) return;
        lastSolumbraShiftTime = Time.unscaledTime;
        PlayOneShotClip(solumbraShiftClip, 0.84f);
    }

    /// <summary>Âm thanh chuyển pha Ngày ↔ Đêm tự nhiên rất nhẹ và êm.</summary>
    public void PlayDayNightTransition(bool toNight)
    {
        PlayOneShotClip(toNight ? dayToNightClip : nightToDayClip, 0.60f);
    }

    /// <summary>Âm thanh đặt 3 biome đặc trưng Đảo 5 Solumbra (Eden / Mothhaven / Starwell).</summary>
    public void PlaySolumbraBiomePlace(string biomeHint = null)
    {
        string lower = string.IsNullOrEmpty(biomeHint) ? string.Empty : biomeHint.ToLowerInvariant();
        if (lower.Contains("moth"))
            PlayOneShotClip(solumbraMothhavenPlaceClip ?? placeClip, 0.82f);
        else if (lower.Contains("starwell"))
            PlayOneShotClip(solumbraStarwellPlaceClip ?? placeClip, 0.82f);
        else
            PlayOneShotClip(solumbraEdenPlaceClip ?? placeClip, 0.82f);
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
            targetIslandFrostGain = 0f;
            targetIslandSolumbraDayGain = 0f;
            targetIslandSolumbraNightGain = 0f;
            targetStreamGain = 0f;
            targetMarshGain = 0f;
            targetVolcanoGain = 0f;
            targetDesertWindGain = 0f;
            targetStormGain = 0f;
            targetRainSquallGain = 0f;
            targetDampMistGain = 0f;
            targetMonsoonTempestGain = 0f;
            targetFireGain = 0f;
            targetDroughtGain = 0f;
            targetSandstormGain = 0f;
            targetHeatwaveGain = 0f;
            targetEruptionGain = 0f;
            targetFrostGaleGain = 0f;
            targetBlizzardGain = 0f;
            targetHailstormGain = 0f;
            targetSolarEclipseGain = 0f;
            targetLunarEclipseGain = 0f;
            targetSolarStormGain = 0f;
            targetUmbralCorruptionGain = 0f;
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

        // 1. Thiên tai: lọc đúng theo đảo mà camera đang xem (gồm đủ 16 thiên tai của cả 5 đảo)
        bool hasStorm = false;
        bool hasRainSquall = false;
        bool hasDampMist = false;
        bool hasMonsoonTempest = false;
        bool hasFire = false;
        bool hasDrought = false;
        bool hasSandstorm = false;
        bool hasHeatwave = false;
        bool hasEruption = false;
        bool hasFrostGale = false;
        bool hasBlizzard = false;
        bool hasHailstorm = false;
        bool hasSolarEclipse = false;
        bool hasLunarEclipse = false;
        bool hasSolarStorm = false;
        bool hasUmbralCorruption = false;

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
                    if (string.IsNullOrEmpty(disasterIsland))
                    {
                        if (d.kind == LumiWorld.Acs.DisasterKind.Sandstorm ||
                            d.kind == LumiWorld.Acs.DisasterKind.Heatwave ||
                            d.kind == LumiWorld.Acs.DisasterKind.VolcanicEruption)
                            disasterIsland = "desert";
                        else if (d.kind == LumiWorld.Acs.DisasterKind.FrostGale ||
                                 d.kind == LumiWorld.Acs.DisasterKind.Blizzard ||
                                 d.kind == LumiWorld.Acs.DisasterKind.Hailstorm)
                            disasterIsland = "frost";
                        else if (d.kind == LumiWorld.Acs.DisasterKind.SolarEclipse ||
                                 d.kind == LumiWorld.Acs.DisasterKind.LunarEclipse ||
                                 d.kind == LumiWorld.Acs.DisasterKind.SolarStorm ||
                                 d.kind == LumiWorld.Acs.DisasterKind.UmbralCorruption)
                            disasterIsland = "solumbra";
                        else if (d.kind == LumiWorld.Acs.DisasterKind.Cyclone ||
                                 d.kind == LumiWorld.Acs.DisasterKind.DampMist ||
                                 d.kind == LumiWorld.Acs.DisasterKind.MonsoonTempest)
                            disasterIsland = "wet";
                        else if (d.kind == LumiWorld.Acs.DisasterKind.RainSquall)
                            disasterIsland = "starter";
                    }
                    if (!string.IsNullOrEmpty(disasterIsland) &&
                        !string.Equals(disasterIsland, currentIslandId, StringComparison.OrdinalIgnoreCase))
                        continue;
                }

                switch (d.kind)
                {
                    case LumiWorld.Acs.DisasterKind.Cyclone: hasStorm = true; break;
                    case LumiWorld.Acs.DisasterKind.RainSquall: hasRainSquall = true; break;
                    case LumiWorld.Acs.DisasterKind.DampMist: hasDampMist = true; break;
                    case LumiWorld.Acs.DisasterKind.MonsoonTempest: hasMonsoonTempest = true; break;
                    case LumiWorld.Acs.DisasterKind.ForestFire: hasFire = true; break;
                    case LumiWorld.Acs.DisasterKind.Drought: hasDrought = true; break;
                    case LumiWorld.Acs.DisasterKind.Sandstorm: hasSandstorm = true; break;
                    case LumiWorld.Acs.DisasterKind.Heatwave: hasHeatwave = true; break;
                    case LumiWorld.Acs.DisasterKind.VolcanicEruption: hasEruption = true; break;
                    case LumiWorld.Acs.DisasterKind.FrostGale: hasFrostGale = true; break;
                    case LumiWorld.Acs.DisasterKind.Blizzard: hasBlizzard = true; break;
                    case LumiWorld.Acs.DisasterKind.Hailstorm: hasHailstorm = true; break;
                    case LumiWorld.Acs.DisasterKind.SolarEclipse: hasSolarEclipse = true; break;
                    case LumiWorld.Acs.DisasterKind.LunarEclipse: hasLunarEclipse = true; break;
                    case LumiWorld.Acs.DisasterKind.SolarStorm: hasSolarStorm = true; break;
                    case LumiWorld.Acs.DisasterKind.UmbralCorruption: hasUmbralCorruption = true; break;
                }
            }
        }

        targetStormGain = hasStorm ? 0.72f : 0f;
        targetRainSquallGain = hasRainSquall ? 0.62f : 0f;
        targetDampMistGain = hasDampMist ? 0.56f : 0f;
        targetMonsoonTempestGain = hasMonsoonTempest ? 0.78f : 0f;
        targetFireGain = hasFire ? 0.74f : 0f;
        targetDroughtGain = hasDrought ? 0.62f : 0f;
        targetSandstormGain = hasSandstorm ? 0.70f : 0f;
        targetHeatwaveGain = hasHeatwave ? 0.62f : 0f;
        targetEruptionGain = hasEruption ? 0.78f : 0f;
        targetFrostGaleGain = hasFrostGale ? 0.64f : 0f;
        targetBlizzardGain = hasBlizzard ? 0.74f : 0f;
        targetHailstormGain = hasHailstorm ? 0.76f : 0f;
        targetSolarEclipseGain = hasSolarEclipse ? 0.66f : 0f;
        targetLunarEclipseGain = hasLunarEclipse ? 0.66f : 0f;
        targetSolarStormGain = hasSolarStorm ? 0.78f : 0f;
        targetUmbralCorruptionGain = hasUmbralCorruption ? 0.76f : 0f;

        // 2. Ambient đặc trưng riêng từng đảo (Starter / Wet / Ember Dune / Frostveil / Solumbra Ngày-Đêm)
        bool isWetIsland = !string.IsNullOrEmpty(currentIslandId) &&
                           currentIslandId.IndexOf("wet", StringComparison.OrdinalIgnoreCase) >= 0;
        bool isDesertIsland = !string.IsNullOrEmpty(currentIslandId) &&
                              (currentIslandId.IndexOf("desert", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               currentIslandId.IndexOf("ember", StringComparison.OrdinalIgnoreCase) >= 0);
        bool isFrostIsland = !string.IsNullOrEmpty(currentIslandId) &&
                             currentIslandId.IndexOf("frost", StringComparison.OrdinalIgnoreCase) >= 0;
        bool isSolumbraIsland = !string.IsNullOrEmpty(currentIslandId) &&
                                currentIslandId.IndexOf("solumbra", StringComparison.OrdinalIgnoreCase) >= 0;
        bool isStarterIsland = !isWetIsland && !isDesertIsland && !isFrostIsland && !isSolumbraIsland;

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

        bool anyDisaster = hasStorm || hasRainSquall || hasDampMist || hasMonsoonTempest || hasFire || hasDrought || hasSandstorm || hasHeatwave || hasEruption || hasFrostGale || hasBlizzard || hasHailstorm || hasSolarEclipse || hasLunarEclipse || hasSolarStorm || hasUmbralCorruption;
        float islandBaseScale = anyDisaster ? 0.16f : 1.0f;

        // Nâng rõ bản sắc môi trường riêng của 5 đảo (Đảo 5 Solumbra tự crossfade Ngày <-> Đêm theo NightBlend)
        float nightBlend = subscribedDayNight != null ? Mathf.Clamp01(subscribedDayNight.NightBlend) : 0f;
        targetIslandStarterGain = isStarterIsland ? 0.54f * islandBaseScale : 0f;
        targetIslandWetGain = isWetIsland ? 0.56f * islandBaseScale : 0f;
        targetIslandDesertGain = isDesertIsland ? 0.56f * islandBaseScale : 0f;
        targetIslandFrostGain = isFrostIsland ? 0.54f * islandBaseScale : 0f;
        targetIslandSolumbraDayGain = isSolumbraIsland ? 0.54f * (1f - nightBlend) * islandBaseScale : 0f;
        targetIslandSolumbraNightGain = isSolumbraIsland ? 0.56f * nightBlend * islandBaseScale : 0f;

        // Giữ sóng biển thật nhỏ, chậm rãi và chill ở nền để không bao giờ bị lớn hay dồn dập
        targetOceanGain = anyDisaster ? 0.018f : (streamProx > 0.05f ? 0.025f : 0.055f);
    }

    private void UpdateSmoothLoopVolumes()
    {
        float masterSfx = IsMuted ? 0f : MasterVolume * SFXVolume;
        float fadeSpeed = 1.10f * Time.unscaledDeltaTime;

        UpdateLoopSourceFade(oceanAmbientSource, oceanWavesClip, targetOceanGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(islandStarterAmbientSource, islandStarterClip, targetIslandStarterGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(islandWetAmbientSource, islandWetClip, targetIslandWetGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(islandDesertAmbientSource, islandDesertClip, targetIslandDesertGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(islandFrostAmbientSource, islandFrostClip, targetIslandFrostGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(islandSolumbraDayAmbientSource, islandSolumbraDayClip, targetIslandSolumbraDayGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(islandSolumbraNightAmbientSource, islandSolumbraNightClip, targetIslandSolumbraNightGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(streamAmbientSource, streamChillClip, targetStreamGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(marshAmbientSource, marshChillClip, targetMarshGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(volcanoAmbientSource, volcanoChillClip, targetVolcanoGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(desertWindAmbientSource, desertWindChillClip, targetDesertWindGain * masterSfx, fadeSpeed);

        UpdateLoopSourceFade(stormLoopSource, stormLoopClip, targetStormGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(rainSquallLoopSource, rainSquallLoopClip, targetRainSquallGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(dampMistLoopSource, dampMistLoopClip, targetDampMistGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(monsoonTempestLoopSource, monsoonTempestLoopClip, targetMonsoonTempestGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(fireLoopSource, wildfireLoopClip, targetFireGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(droughtLoopSource, droughtLoopClip, targetDroughtGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(sandstormLoopSource, sandstormLoopClip, targetSandstormGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(heatwaveLoopSource, heatwaveLoopClip, targetHeatwaveGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(eruptionLoopSource, eruptionLoopClip, targetEruptionGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(frostGaleLoopSource, frostGaleLoopClip, targetFrostGaleGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(blizzardLoopSource, blizzardLoopClip, targetBlizzardGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(hailstormLoopSource, hailstormLoopClip, targetHailstormGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(solarEclipseLoopSource, solarEclipseLoopClip, targetSolarEclipseGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(lunarEclipseLoopSource, lunarEclipseLoopClip, targetLunarEclipseGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(solarStormLoopSource, solarStormLoopClip, targetSolarStormGain * masterSfx, fadeSpeed);
        UpdateLoopSourceFade(umbralCorruptionLoopSource, umbralCorruptionLoopClip, targetUmbralCorruptionGain * masterSfx, fadeSpeed);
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
        frostPlaceClip = CreateFrostBiomePlaceClip("SFX_Place_Frost");
        solumbraEdenPlaceClip = CreateSolumbraBiomePlaceClip("SFX_Place_Solumbra_Eden", 0);
        solumbraMothhavenPlaceClip = CreateSolumbraBiomePlaceClip("SFX_Place_Solumbra_Mothhaven", 1);
        solumbraStarwellPlaceClip = CreateSolumbraBiomePlaceClip("SFX_Place_Solumbra_Starwell", 2);
        cardClip = CreateCardClip("SFX_Card_Tac");
        coinSpendClip = CreateCoinSpendClip("SFX_Coin_Spend");
        creaturePlaceClip = CreateCreaturePlaceClip("SFX_Creature_Place");
        oceanWavesClip = CreateOceanWavesClip("AMB_Ocean_Gentle");
        islandStarterClip = CreateStarterIslandAmbientClip("AMB_Island1_Starter", 10.0f);
        islandWetClip = CreateWetIslandAmbientClip("AMB_Island2_Wet", 10.0f);
        islandDesertClip = CreateDesertIslandAmbientClip("AMB_Island3_Desert", 10.0f);
        islandFrostClip = CreateFrostIslandAmbientClip("AMB_Island4_Frost", 10.0f);
        islandSolumbraDayClip = CreateSolumbraDayAmbientClip("AMB_Island5_Solumbra_Day", 12.0f);
        islandSolumbraNightClip = CreateSolumbraNightAmbientClip("AMB_Island5_Solumbra_Night", 12.0f);
        dayToNightClip = CreateDayNightTransitionClip("SFX_DayNight_ToNight", toNight: true);
        nightToDayClip = CreateDayNightTransitionClip("SFX_DayNight_ToDay", toNight: false);
        solumbraShiftClip = CreateSolumbraShiftClip("SFX_Special_SolumbraShift");
        rainbowSunbreakClip = CreateRainbowSunbreakClip("SFX_Special_RainbowSunbreak");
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
        thermalWarmthClip = CreateThermalWarmthClip("SFX_Thermal_Warmth");
        divineRevivalClip = CreateDivineRevivalClip("SFX_Divine_Revival");
        buildingPlaceClip = CreateBuildingPlaceClip("SFX_Building_Place");
        stormLoopClip = CreateRainOrStormClip("AMB_Storm_Loop", 4.0f, 1.0f, seamlessLoop: true);
        rainSquallLoopClip = CreateRainSquallClip("AMB_RainSquall_Loop", 5.0f);
        dampMistLoopClip = CreateDampMistClip("AMB_DampMist_Loop", 6.0f);
        monsoonTempestLoopClip = CreateMonsoonTempestClip("AMB_MonsoonTempest_Loop", 6.0f);
        wildfireLoopClip = CreateWildfireClip("AMB_Wildfire_Loop", 4.0f);
        droughtLoopClip = CreateDroughtClip("AMB_Drought_Loop", 4.0f);
        sandstormLoopClip = CreateSandstormClip("AMB_Sandstorm_Loop", 6.0f);
        heatwaveLoopClip = CreateHeatwaveClip("AMB_Heatwave_Loop", 6.0f);
        eruptionLoopClip = CreateVolcanicEruptionClip("AMB_VolcanicEruption_Loop", 6.0f);
        frostGaleLoopClip = CreateFrostGaleClip("AMB_FrostGale_Loop", 5.0f);
        blizzardLoopClip = CreateBlizzardClip("AMB_Blizzard_Loop", 5.0f);
        hailstormLoopClip = CreateHailstormClip("AMB_Hailstorm_Loop", 5.0f);
        solarEclipseLoopClip = CreateSolarEclipseClip("AMB_SolarEclipse_Loop", 6.0f);
        lunarEclipseLoopClip = CreateLunarEclipseClip("AMB_LunarEclipse_Loop", 6.0f);
        solarStormLoopClip = CreateSolarStormClip("AMB_SolarStorm_Loop", 6.0f);
        umbralCorruptionLoopClip = CreateUmbralCorruptionClip("AMB_UmbralCorruption_Loop", 6.0f);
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
        const float duration = 16.0f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(2026);

        float lpSurf = 0f;
        float lpDeep = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            // Sóng biển siêu chậm rãi, êm dịu: lọc mượt sâu để không rít và không dồn dập
            lpSurf = Mathf.Lerp(lpSurf, white, 0.042f);
            lpDeep = Mathf.Lerp(lpDeep, white, 0.015f);

            // Chỉ 1 nhịp sóng rất chậm trong 16 giây (dâng lên thật êm rồi rút nhẹ nhàng)
            float waveSwell = 0.25f + 0.75f * Mathf.Pow(0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * u), 1.4f);
            samples[i] = (lpSurf * 0.38f + lpDeep * 0.78f) * waveSwell;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 1.0f));
        NormalizePeak(samples, 0.48f);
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

        NormalizePeak(samples, seamlessLoop ? 0.90f : 0.85f);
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
            rumble = Mathf.Lerp(rumble, white, 0.045f);

            // Tiếng lửa cháy lách tách rõ nét trên nền lửa bập bùng
            if (rng.NextDouble() < 0.0042)
                crackleEnv = 0.65f + (float)rng.NextDouble() * 0.35f;
            else
                crackleEnv *= 0.962f;

            float crackle = white * crackleEnv * 0.72f;
            float flameBed = rumble * 1.15f;
            samples[i] = Mathf.Clamp((flameBed + crackle) * 0.65f, -0.92f, 0.92f);
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.25f));
        NormalizePeak(samples, 0.90f);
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

            // Gió khô sa mạc thổi qua vùng hạn hán + tiếng ve khô nhẹ
            wind = Mathf.Lerp(wind, white, 0.08f);
            float bandWind = wind - prev * 0.68f;
            prev = wind;

            float breezeSwell = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * u));
            float heatShimmer = Mathf.Sin(2f * Mathf.PI * 3200f * t)
                              * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 7f * t)) * 0.05f;
            samples[i] = bandWind * breezeSwell + heatShimmer;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.25f));
        NormalizePeak(samples, 0.88f);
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

    private AudioClip CreateFrostIslandAmbientClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(754);

        // Đảo 4 (Frostveil - Băng tuyết & Cực quang): gió lạnh vùng cực mịn êm + ánh chuông băng cực quang rất khẽ từ xa (chill, không ồn)
        float lp1 = 0f, lp2 = 0f;
        float airyPhase = 0f;
        float[] auroraStarts = { 1.4f, 4.9f, 7.8f };
        float[] auroraFreqs = { 1318.51f, 1567.98f, 1174.66f };

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            float swell = 0.34f + 0.66f * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * 1.5f * u));
            lp1 = Mathf.Lerp(lp1, white, 0.13f);
            lp2 = Mathf.Lerp(lp2, lp1, 0.055f);
            float polarWind = (lp1 - lp2 * 0.60f) * swell * 0.64f;

            // Hơi gió lạnh thanh mềm (540-660Hz cực nhẹ) tạo sắc thái băng tuyết khác hẳn gió cát nóng Đảo 3
            float airyFreq = Mathf.Lerp(540f, 660f, swell);
            airyPhase += 2f * Mathf.PI * airyFreq / sampleRate;
            float iceBreath = Mathf.Sin(airyPhase) * swell * 0.09f;

            // Ánh chuông cực quang ngân khẽ 3 lần trong 10s
            float shimmer = 0f;
            for (int c = 0; c < auroraStarts.Length; c++)
            {
                float dt = t - auroraStarts[c];
                if (dt >= 0f && dt < 1.15f)
                {
                    float cu = dt / 1.15f;
                    float env = Mathf.Clamp01(dt / 0.12f) * Mathf.Exp(-3.4f * cu);
                    float f = auroraFreqs[c];
                    shimmer += (Mathf.Sin(2f * Mathf.PI * f * dt) * 0.72f + Mathf.Sin(4f * Mathf.PI * f * dt) * 0.18f) * env * 0.16f;
                }
            }

            samples[i] = polarWind + iceBreath + shimmer;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.5f));
        NormalizePeak(samples, 0.78f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    // =========================================================
    // 3 THIÊN TAI ĐẢO 4 (FROST GALE, BLIZZARD, HAILSTORM)
    // =========================================================

    private AudioClip CreateFrostGaleClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(755);

        float lp1 = 0f, lp2 = 0f, whistlePhase = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            float gust = 0.45f + 0.55f * Mathf.Sin(2f * Mathf.PI * 1.5f * u);
            lp1 = Mathf.Lerp(lp1, white, 0.16f);
            lp2 = Mathf.Lerp(lp2, lp1, 0.05f);
            float f = Mathf.Lerp(420f, 640f, gust);
            whistlePhase += 2f * Mathf.PI * f / sampleRate;
            samples[i] = (lp1 - lp2 * 0.55f) * gust * 0.72f + Mathf.Sin(whistlePhase) * gust * 0.12f;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.3f));
        NormalizePeak(samples, 0.88f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateBlizzardClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(756);

        float lp1 = 0f, lp2 = 0f, deep = 0f, howlPhase = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            float surge = 0.50f + 0.50f * Mathf.Sin(2f * Mathf.PI * 1.2f * u);
            lp1 = Mathf.Lerp(lp1, white, 0.22f);
            lp2 = Mathf.Lerp(lp2, lp1, 0.06f);
            deep = Mathf.Lerp(deep, white, 0.03f);
            float f = Mathf.Lerp(360f, 590f, surge);
            howlPhase += 2f * Mathf.PI * f / sampleRate;
            samples[i] = ((lp1 - lp2 * 0.45f) * 0.65f + deep * 0.55f + Mathf.Sin(howlPhase) * 0.14f) * surge;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.3f));
        NormalizePeak(samples, 0.90f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateHailstormClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(757);

        // Mưa đá tinh thể Đảo 4: KHÔNG dùng tạp âm lách tách kiểu cháy rừng — thay bằng 3 kênh hạt băng/pha lê rơi gõ lanh canh sắc lạnh trên nền gió tuyết
        float lpWind1 = 0f, lpWind2 = 0f;
        float[] hEnv = new float[3];
        float[] hFreq = new float[3];
        float[] hPhase = new float[3];

        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            // Gió lạnh thổi mượt làm nền (không rào lách tách)
            lpWind1 = Mathf.Lerp(lpWind1, white, 0.14f);
            lpWind2 = Mathf.Lerp(lpWind2, lpWind1, 0.05f);
            float coldWind = (lpWind1 - lpWind2 * 0.50f) * (0.58f + 0.42f * Mathf.Sin(2f * Mathf.PI * 1.5f * u)) * 0.45f;

            // 3 kênh hạt mưa đá pha lê va chạm (âm thanh băng thủy tinh trong lanh canh 2200–4600Hz, hoàn toàn khác lửa cháy)
            float iceHail = 0f;
            for (int k = 0; k < 3; k++)
            {
                if (hEnv[k] < 0.02f && rng.NextDouble() < 0.0038)
                {
                    hEnv[k] = 0.55f + (float)rng.NextDouble() * 0.45f;
                    hFreq[k] = 2200f + (float)rng.NextDouble() * 2300f;
                    hPhase[k] = 0f;
                }
                hEnv[k] *= 0.9915f;
                hPhase[k] += 2f * Mathf.PI * hFreq[k] / sampleRate;
                // Hòa âm tinh thể băng (tỉ lệ phi hài 1.0 + 2.76 tạo tiếng băng/đá va nhau rất thật)
                float crystalHit = (Mathf.Sin(hPhase[k]) * 0.68f + Mathf.Sin(hPhase[k] * 2.76f) * 0.32f) * hEnv[k];
                iceHail += crystalHit * 0.36f;
            }

            samples[i] = coldWind + iceHail;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.35f));
        NormalizePeak(samples, 0.90f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    // =========================================================
    // ĐẢO 5 (SOLUMBRA: NGÀY / ĐÊM, CHUYỂN PHA, 3 BIOME) & THIÊN TAI MỚI ĐẢO 1–2
    // =========================================================

    private AudioClip CreateSolumbraDayAmbientClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(851);

        // Solumbra Pha Ngày: gió nắng ấm mượt + tiếng chuông gió đồng hồ mặt trời khẽ ngân (E5, G#5, B5)
        float lp1 = 0f, lp2 = 0f;
        float[] chimeTimes = { 1.6f, 5.4f, 9.2f };
        float[] chimeFreqs = { 659.25f, 830.61f, 987.77f };

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            lp1 = Mathf.Lerp(lp1, white, 0.048f);
            lp2 = Mathf.Lerp(lp2, lp1, 0.065f);
            float warmSwell = 0.78f + 0.22f * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * u));
            float breeze = lp2 * warmSwell * 0.42f;

            float chime = 0f;
            for (int c = 0; c < chimeTimes.Length; c++)
            {
                float dt = t - chimeTimes[c];
                if (dt >= 0f && dt < 2.1f)
                {
                    float env = Mathf.Clamp01(dt / 0.04f) * Mathf.Exp(-dt * 2.2f);
                    chime += (Mathf.Sin(2f * Mathf.PI * chimeFreqs[c] * dt) * 0.75f
                            + Mathf.Sin(2f * Mathf.PI * chimeFreqs[c] * 2f * dt) * 0.25f) * env * 0.085f;
                }
            }

            samples[i] = breeze + chime;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.8f));
        NormalizePeak(samples, 0.46f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateSolumbraNightAmbientClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(852);

        // Solumbra Pha Đêm: gió đêm sâu êm mượt + ánh sao / cực quang ngân nhẹ huyền ảo (F#5, A#5, C#6)
        float lp1 = 0f, lp2 = 0f;
        float[] starTimes = { 1.2f, 4.5f, 7.6f, 10.1f };
        float[] starFreqs = { 739.99f, 932.33f, 1108.73f, 830.61f };

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            lp1 = Mathf.Lerp(lp1, white, 0.026f);
            lp2 = Mathf.Lerp(lp2, lp1, 0.038f);
            float nightBreath = 0.72f + 0.28f * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * u));
            float velvetBed = lp2 * nightBreath * 0.52f;
            float celestialHum = Mathf.Sin(2f * Mathf.PI * 185.0f * t) * nightBreath * 0.032f;

            float starlight = 0f;
            for (int c = 0; c < starTimes.Length; c++)
            {
                float dt = t - starTimes[c];
                if (dt >= 0f && dt < 2.4f)
                {
                    float env = Mathf.Clamp01(dt / 0.09f) * Mathf.Exp(-dt * 1.8f);
                    float shimmer = 0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 5.2f * dt);
                    starlight += (Mathf.Sin(2f * Mathf.PI * starFreqs[c] * dt) * 0.72f
                                + Mathf.Sin(2f * Mathf.PI * starFreqs[c] * 1.5f * dt) * 0.28f) * env * shimmer * 0.075f;
                }
            }

            samples[i] = velvetBed + celestialHum + starlight;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.9f));
        NormalizePeak(samples, 0.48f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateDayNightTransitionClip(string name, bool toNight)
    {
        const int sampleRate = 44100;
        const float duration = 1.15f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        // Sang Đêm: hợp âm đi xuống ấm huyền bí; Sang Ngày: hợp âm đi lên tươi sáng
        float[] notes = toNight
            ? new[] { 783.99f, 659.25f, 493.88f, 392.00f }
            : new[] { 392.00f, 523.25f, 659.25f, 783.99f };

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float sum = 0f;
            for (int n = 0; n < notes.Length; n++)
            {
                float dt = t - n * 0.12f;
                if (dt < 0f) continue;
                float env = Mathf.Clamp01(dt / 0.025f) * Mathf.Exp(-dt * 3.2f);
                sum += (Mathf.Sin(2f * Mathf.PI * notes[n] * dt) * 0.76f
                      + Mathf.Sin(2f * Mathf.PI * notes[n] * 2f * dt) * 0.24f) * env * 0.28f;
            }
            samples[i] = sum;
        }

        NormalizePeak(samples, 0.72f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateSolumbraShiftClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.95f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(853);

        // Xoay thiên cầu + bụi cát đồng hồ cát lướt sáng huyền ảo
        float lp = 0f, prev = 0f;
        float sweepPhase = 0f;
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f, 1318.51f };

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            lp = Mathf.Lerp(lp, white, 0.12f);
            float sand = (lp - prev * 0.72f) * Mathf.Sin(Mathf.PI * u) * 0.42f;
            prev = lp;

            float sweepFreq = Mathf.Lerp(260f, 880f, Mathf.Sin(Mathf.PI * u));
            sweepPhase += 2f * Mathf.PI * sweepFreq / sampleRate;
            float orb = Mathf.Sin(sweepPhase) * Mathf.Sin(Mathf.PI * u) * 0.20f;

            float chime = 0f;
            for (int n = 0; n < notes.Length; n++)
            {
                float dt = t - (0.06f + n * 0.085f);
                if (dt < 0f) continue;
                float env = Mathf.Clamp01(dt / 0.015f) * Mathf.Exp(-dt * 4.5f);
                chime += (Mathf.Sin(2f * Mathf.PI * notes[n] * dt) * 0.7f
                        + Mathf.Sin(2f * Mathf.PI * notes[n] * 2f * dt) * 0.3f) * env * 0.22f;
            }

            samples[i] = sand + orb + chime;
        }

        NormalizePeak(samples, 0.84f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateSolumbraBiomePlaceClip(string name, int variant)
    {
        const int sampleRate = 44100;
        const float duration = 0.36f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(854 + variant);

        // 0 = Eden (ấm + chuông vàng), 1 = Mothhaven (cánh bướm mềm + phấn sáng), 2 = Starwell (gợn nước hồ sao + tinh thể)
        float lp = 0f, prev = 0f;
        float baseTone = variant == 0 ? 587.33f : (variant == 1 ? 698.46f : 880.00f);
        float waterPhase = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            lp = Mathf.Lerp(lp, white, variant == 1 ? 0.16f : 0.09f);
            float brush = (lp - prev * 0.65f) * Mathf.Exp(-t * 14f) * (variant == 1 ? 0.55f : 0.32f);
            prev = lp;

            float env = Mathf.Clamp01(t / 0.012f) * Mathf.Exp(-t * 9.5f);
            float bell = (Mathf.Sin(2f * Mathf.PI * baseTone * t) * 0.7f
                        + Mathf.Sin(2f * Mathf.PI * baseTone * 1.5f * t) * 0.3f) * env * 0.48f;

            float extra = 0f;
            if (variant == 2)
            {
                float wFreq = Mathf.Lerp(320f, 640f, u);
                waterPhase += 2f * Mathf.PI * wFreq / sampleRate;
                extra = Mathf.Sin(waterPhase) * Mathf.Exp(-t * 11f) * 0.32f;
            }

            samples[i] = brush + bell + extra;
        }

        NormalizePeak(samples, 0.80f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateRainbowSunbreakClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 1.25f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(858);

        // Cầu vồng xua bão Đảo 2: luồng nắng ấm bừng sáng + arpeggio harp major-9 đi lên rực rỡ
        float lp = 0f;
        float[] notes = { 523.25f, 659.25f, 783.99f, 987.77f, 1174.66f, 1567.98f };

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            lp = Mathf.Lerp(lp, white, 0.06f);
            float sunWhoosh = lp * Mathf.Sin(Mathf.PI * u) * 0.36f;

            float harp = 0f;
            for (int n = 0; n < notes.Length; n++)
            {
                float dt = t - n * 0.075f;
                if (dt < 0f) continue;
                float env = Mathf.Clamp01(dt / 0.012f) * Mathf.Exp(-dt * 3.4f);
                harp += (Mathf.Sin(2f * Mathf.PI * notes[n] * dt) * 0.74f
                       + Mathf.Sin(2f * Mathf.PI * notes[n] * 2f * dt) * 0.26f) * env * 0.25f;
            }

            samples[i] = sunWhoosh + harp;
        }

        NormalizePeak(samples, 0.86f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateRainSquallClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(861);

        // Mưa giông nhẹ Đảo 1 (Cấp 1): mưa rào đều vừa phải + gió nhẹ (dịu hơn Cyclone/Monsoon)
        float rainLp = 0f, windLp = 0f, prev = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            rainLp = Mathf.Lerp(rainLp, white, 0.20f);
            float shower = (rainLp - prev * 0.35f) * 0.62f;
            prev = rainLp;

            windLp = Mathf.Lerp(windLp, white, 0.045f);
            float gust = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * 2f * u);
            samples[i] = (shower + windLp * 0.42f) * gust;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.35f));
        NormalizePeak(samples, 0.86f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateDampMistClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(862);

        // Sương ẩm đầm lầy Đảo 2 (Cấp 1): lớp sương trầm ẩm uốn lượn rất êm (không rít, không mưa lớn)
        float lp1 = 0f, lp2 = 0f, humPhase = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            lp1 = Mathf.Lerp(lp1, white, 0.032f);
            lp2 = Mathf.Lerp(lp2, lp1, 0.045f);
            float drift = 0.62f + 0.38f * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * u));

            float freq = Mathf.Lerp(145f, 195f, drift);
            humPhase += 2f * Mathf.PI * freq / sampleRate;
            float mistTone = Mathf.Sin(humPhase) * 0.075f * drift;

            samples[i] = lp2 * 1.15f * drift + mistTone;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.5f));
        NormalizePeak(samples, 0.84f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateMonsoonTempestClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(863);

        // Giông bão nhiệt đới Đảo 2 (Cấp 3): mưa xối xả + gió rít mạnh + 2 tiếng sấm rền xa rõ rệt
        float rainLp = 0f, windLp = 0f, thunderLp = 0f, howlPhase = 0f;
        float[] thunderTimes = { 1.1f, 3.85f };

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            rainLp = Mathf.Lerp(rainLp, white, 0.28f);
            windLp = Mathf.Lerp(windLp, white, 0.06f);
            thunderLp = Mathf.Lerp(thunderLp, white, 0.022f);

            float surge = 0.64f + 0.36f * Mathf.Sin(2f * Mathf.PI * 1.5f * u);
            float hFreq = Mathf.Lerp(280f, 440f, surge);
            howlPhase += 2f * Mathf.PI * hFreq / sampleRate;

            float thunder = 0f;
            for (int k = 0; k < thunderTimes.Length; k++)
            {
                float dt = t - thunderTimes[k];
                if (dt >= 0f && dt < 1.65f)
                {
                    float env = Mathf.Clamp01(dt / 0.06f) * Mathf.Exp(-dt * 2.1f);
                    float rumble = thunderLp * 1.8f + Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(115f, 62f, dt / 1.65f) * dt) * 0.45f;
                    thunder += rumble * env * 0.95f;
                }
            }

            samples[i] = (rainLp * 0.56f + windLp * 0.52f + Mathf.Sin(howlPhase) * 0.12f) * surge + thunder;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.4f));
        NormalizePeak(samples, 0.92f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateSolarEclipseClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(871);

        // Nhật thực Đảo 5 (Ban Ngày — Cấp 2): cộng hưởng trầm sâu + gió tĩnh lặng u huyền khi mặt trời bị che khuất
        float lp1 = 0f, lp2 = 0f, p1 = 0f, p2 = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            lp1 = Mathf.Lerp(lp1, white, 0.035f);
            lp2 = Mathf.Lerp(lp2, lp1, 0.055f);
            float swell = 0.62f + 0.38f * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * u));

            float f1 = Mathf.Lerp(92f, 118f, swell);
            float f2 = f1 * 1.498f; // Quãng 5 trầm u huyền
            p1 += 2f * Mathf.PI * f1 / sampleRate;
            p2 += 2f * Mathf.PI * f2 / sampleRate;

            float drone = (Mathf.Sin(p1) * 0.62f + Mathf.Sin(p2) * 0.32f + Mathf.Sin(p1 * 3f) * 0.10f) * swell;
            samples[i] = drone * 0.68f + lp2 * 0.65f * swell;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.5f));
        NormalizePeak(samples, 0.88f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateLunarEclipseClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(872);

        // Nguyệt thực Đảo 5 (Ban Đêm — Cấp 2): âm vọng trăng máu huyền bí + kính lạnh rung chậm (khác SolarEclipse)
        float lp = 0f, pLow = 0f, pGlass = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            lp = Mathf.Lerp(lp, white, 0.025f);
            float pulse = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * u);
            float trem = 0.78f + 0.22f * Mathf.Sin(2f * Mathf.PI * 3.4f * t);

            pLow += 2f * Mathf.PI * Mathf.Lerp(138f, 124f, pulse) / sampleRate;
            pGlass += 2f * Mathf.PI * Mathf.Lerp(554f, 523f, pulse) / sampleRate;

            float bloodMoon = Mathf.Sin(pLow) * 0.55f + Mathf.Sin(pGlass) * 0.24f * trem + Mathf.Sin(pGlass * 1.189f) * 0.14f * trem;
            samples[i] = bloodMoon * (0.55f + 0.45f * pulse) + lp * 0.45f;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.5f));
        NormalizePeak(samples, 0.88f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateSolarStormClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(873);

        // Bão Mặt Trời Đảo 5 (Ban Ngày — Cấp 3): sóng plasma/bức xạ rít rền uy lực + tia năng lượng nổ cao tần
        float lp1 = 0f, lp2 = 0f, plasmaPhase = 0f, flareEnv = 0f, flarePhase = 0f, flareFreq = 1200f;
        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            float surge = 0.58f + 0.42f * Mathf.Sin(2f * Mathf.PI * 2f * u);
            lp1 = Mathf.Lerp(lp1, white, 0.18f);
            lp2 = Mathf.Lerp(lp2, lp1, 0.045f);
            float solarWind = (lp1 - lp2 * 0.48f) * surge * 0.58f + lp2 * 0.65f;

            float pFreq = Mathf.Lerp(210f, 380f, surge);
            plasmaPhase += 2f * Mathf.PI * pFreq / sampleRate;
            float plasmaHum = (Mathf.Sin(plasmaPhase) * 0.35f + Mathf.Sin(plasmaPhase * 2.01f) * 0.18f) * surge;

            if (flareEnv < 0.03f && rng.NextDouble() < 0.0028)
            {
                flareEnv = 0.7f + (float)rng.NextDouble() * 0.3f;
                flareFreq = 950f + (float)rng.NextDouble() * 1400f;
                flarePhase = 0f;
            }
            flareEnv *= 0.992f;
            flarePhase += 2f * Mathf.PI * flareFreq / sampleRate;
            float flareZap = Mathf.Sin(flarePhase) * flareEnv * 0.32f;

            samples[i] = solarWind + plasmaHum + flareZap;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.4f));
        NormalizePeak(samples, 0.92f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateUmbralCorruptionClip(string name, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(874);

        // Bóng Tối Xâm Thực Đảo 5 (Ban Đêm — Cấp 3): xoáy bóng tối trầm tối + âm thì thầm đi xuống ma mị
        float lp1 = 0f, lp2 = 0f, voidPhase = 0f, whisperPhase = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            float swirl = 0.52f + 0.48f * Mathf.Sin(2f * Mathf.PI * 1.5f * u);
            lp1 = Mathf.Lerp(lp1, white, 0.09f);
            lp2 = Mathf.Lerp(lp2, lp1, 0.03f);
            float darkSwirl = (lp1 - lp2 * 0.55f) * swirl * 0.60f + lp2 * 0.85f;

            // Tần số xoáy hắc ám trầm + quãng 2 thứ/tritone nhẹ
            voidPhase += 2f * Mathf.PI * Mathf.Lerp(112f, 82f, swirl) / sampleRate;
            whisperPhase += 2f * Mathf.PI * (330f - 90f * ((t * 0.8f) % 1f)) / sampleRate;
            float umbralTone = Mathf.Sin(voidPhase) * 0.44f + Mathf.Sin(whisperPhase) * 0.14f * swirl;

            samples[i] = darkSwirl + umbralTone;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.45f));
        NormalizePeak(samples, 0.90f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateThermalWarmthClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.62f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(758);
        float lp = 0f;

        // Tiếng ngọn lửa ấm bùng nhẹ + hợp âm ấm áp lan tỏa tan băng
        float[] freqs = { 349.23f, 440.00f, 523.25f, 698.46f };
        float[] starts = { 0.02f, 0.08f, 0.14f, 0.21f };
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = t / duration;
            lp = Mathf.Lerp(lp, (float)(rng.NextDouble() * 2.0 - 1.0), 0.09f);
            float warmWhoosh = lp * Mathf.Clamp01(u / 0.15f) * Mathf.Pow(1f - u, 1.5f) * 0.52f;

            float glow = 0f;
            for (int n = 0; n < freqs.Length; n++)
            {
                if (t < starts[n]) continue;
                float nt = t - starts[n];
                float env = Mathf.Clamp01(nt / 0.015f) * Mathf.Exp(-4.2f * nt / 0.42f);
                glow += (Mathf.Sin(2f * Mathf.PI * freqs[n] * nt) + Mathf.Sin(4f * Mathf.PI * freqs[n] * nt) * 0.22f) * env * 0.28f;
            }
            samples[i] = warmWhoosh + glow;
        }

        NormalizePeak(samples, 0.78f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateFrostBiomePlaceClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.28f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(759);
        float lp1 = 0f, lp2 = 0f;

        // Tiếng đặt tuyết xốp mềm + ánh pha lê băng cực nhẹ
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = t / duration;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp1 = Mathf.Lerp(lp1, white, 0.34f);
            lp2 = Mathf.Lerp(lp2, lp1, 0.12f);
            float snowCrunch = (lp1 - lp2 * 0.5f) * Mathf.Clamp01(u / 0.10f) * Mathf.Pow(1f - u, 2.0f) * 0.65f;
            float crystal = t >= 0.04f
                ? Mathf.Sin(2f * Mathf.PI * 1760f * (t - 0.04f)) * Mathf.Exp(-14f * (t - 0.04f)) * 0.22f
                : 0f;
            samples[i] = snowCrunch + crystal;
        }

        NormalizePeak(samples, 0.74f);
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

        // Bão cát Đảo 3: tiếng gió hoang mạc hú uốn lượn rõ đợt + hạt cát khô quét xào xạc mạnh theo từng cơn gió
        float lpWind = 0f, lpDeep = 0f, prevWhite = 0f;
        float howlPhase1 = 0f, howlPhase2 = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            // 2 đợt gió bão cát cuộn lên rõ rệt trong 6 giây
            float gust = 0.30f + 0.70f * Mathf.Pow(0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * 2f * u), 1.2f);
            lpWind = Mathf.Lerp(lpWind, white, Mathf.Lerp(0.10f, 0.26f, gust));
            lpDeep = Mathf.Lerp(lpDeep, white, 0.03f);

            // Tiếng hạt cát khô quét sắc nét (high-mid sand grit) khác hẳn tiếng mưa/bão tuyết
            float sandGrit = (white - prevWhite * 0.65f) * 0.28f * gust;
            prevWhite = white;

            // Tiếng gió rít qua đụn cát (2 tầng hài thanh ấm uốn lượn 290->620Hz)
            float f1 = Mathf.Lerp(290f, 580f, gust);
            float f2 = f1 * 1.49f;
            howlPhase1 += 2f * Mathf.PI * f1 / sampleRate;
            howlPhase2 += 2f * Mathf.PI * f2 / sampleRate;
            float windHowl = (Mathf.Sin(howlPhase1) * 0.24f + Mathf.Sin(howlPhase2) * 0.11f) * gust;

            samples[i] = lpWind * gust * 0.68f + lpDeep * 0.35f + sandGrit + windHowl;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.4f));
        NormalizePeak(samples, 0.88f);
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

        // Sóng địa nhiệt Đảo 3: luồng hơi nóng phập phồng cộng hưởng + tiếng hơi nước nóng xì rít nhẹ (khác hẳn hạn hán & cháy rừng)
        float lpHeat = 0f, prevWhite = 0f;
        float dronePhase = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            float wavePulse = 0.38f + 0.62f * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * 3f * u));
            lpHeat = Mathf.Lerp(lpHeat, white, 0.06f);
            float steamHiss = (white - prevWhite * 0.80f) * 0.14f * wavePulse;
            prevWhite = white;

            // Cộng hưởng vòm địa nhiệt rung lăn tăn (115Hz -> 132Hz)
            float f0 = Mathf.Lerp(112f, 134f, wavePulse);
            dronePhase += 2f * Mathf.PI * f0 / sampleRate;
            float thermalHum = (Mathf.Sin(dronePhase) * 0.42f
                              + Mathf.Sin(dronePhase * 1.5f) * 0.22f
                              + Mathf.Sin(dronePhase * 2.0f) * 0.12f) * wavePulse;

            // Tiếng nắng gắt/hơi nóng rung nhẹ tần số cao
            float mirage = Mathf.Sin(2f * Mathf.PI * 1950f * t)
                         * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 9f * t)) * 0.06f * wavePulse;

            samples[i] = lpHeat * 0.52f + thermalHum + steamHiss + mirage;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.4f));
        NormalizePeak(samples, 0.88f);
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

        // Núi lửa phun trào Đảo 3: giàu dải trung-trầm (140-750Hz) để nghe RÕ MỒN MỘT kể cả trên loa laptop:
        // gồm tiếng cột khí/tro phun trào ầm ầm + 3 đợt nổ phun dung nham vang rền + tiếng bọt magma sôi ùng ục
        float roarLp1 = 0f, roarLp2 = 0f;
        float jetPhase = 0f;
        float magmaEnv = 0f, magmaFreq = 165f, magmaPhase = 0f;
        float[] boomStarts = { 0.25f, 2.35f, 4.30f };

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = (float)i / sampleCount;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            // 1. Luồng khí & cột tro núi lửa phun mạnh (dải 180-750Hz nghe rất rõ trên loa laptop)
            roarLp1 = Mathf.Lerp(roarLp1, white, 0.16f);
            roarLp2 = Mathf.Lerp(roarLp2, roarLp1, 0.045f);
            float surge = 0.50f + 0.50f * Mathf.Sin(2f * Mathf.PI * 1.5f * u);
            float ashJet = (roarLp1 - roarLp2 * 0.35f) * surge * 0.72f + roarLp2 * 0.65f;

            // 2. 3 đợt nổ phun trào trầm vang (có đủ họa âm 180-480Hz để loa laptop nghe rõ lực nổ "ÙM-ẦM!")
            float boomSum = 0f;
            for (int b = 0; b < boomStarts.Length; b++)
            {
                float dt = t - boomStarts[b];
                if (dt >= 0f && dt < 1.55f)
                {
                    float bu = dt / 1.55f;
                    float env = Mathf.Clamp01(dt / 0.025f) * Mathf.Exp(-2.4f * bu);
                    float f0 = Mathf.Lerp(210f, 88f, Mathf.Pow(bu, 0.55f));
                    float tone = Mathf.Sin(2f * Mathf.PI * f0 * dt) * 0.55f
                               + Mathf.Sin(2f * Mathf.PI * (f0 * 1.52f) * dt) * 0.35f
                               + Mathf.Sin(2f * Mathf.PI * (f0 * 2.15f) * dt) * 0.22f;
                    float blastRoar = roarLp1 * 0.95f;
                    boomSum += (tone + blastRoar) * env;
                }
            }

            // 3. Bọt dung nham magma sôi ùng ục ở dải 160-360Hz (rất rõ chất dung nham đặc, không giống cháy rừng)
            if (rng.NextDouble() < 0.0020)
            {
                magmaEnv = 0.72f + (float)rng.NextDouble() * 0.28f;
                magmaFreq = 155f + (float)rng.NextDouble() * 110f;
                magmaPhase = 0f;
            }
            magmaEnv *= 0.9952f;
            magmaFreq += 190f / sampleRate;
            magmaPhase += 2f * Mathf.PI * magmaFreq / sampleRate;
            float magmaBloop = (Mathf.Sin(magmaPhase) * 0.75f + Mathf.Sin(magmaPhase * 2f) * 0.25f) * magmaEnv * 0.45f;

            // Nền rung ấm 128Hz nhẹ
            jetPhase += 2f * Mathf.PI * (124f + 16f * surge) / sampleRate;
            float warmCore = Mathf.Sin(jetPhase) * 0.16f * surge;

            samples[i] = ashJet * 0.65f + boomSum * 0.90f + magmaBloop + warmCore;
        }

        ApplySeamlessLoopCrossfade(samples, Mathf.RoundToInt(sampleRate * 0.45f));
        NormalizePeak(samples, 0.94f);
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
            // --- ĐẢO 4: FROSTVEIL (8 LOÀI — HOÀN TOÀN KHÔNG TRÙNG VỚI 32 LOÀI ĐẢO 1–3) ---
            // 29. Narvelis (Kỳ lân biển / Hải cẩu băng - tiếng kêu ngân vui "ó-òoo" kiểu hải cẩu)
            new CreatureVoiceSpec {
                key = "narvelis",
                startFreqs = new[] { 490f, 640f }, endFreqs = new[] { 780f, 430f },
                starts = new[] { 0.00f, 0.14f }, durations = new[] { 0.15f, 0.28f },
                harmonic2 = 0.46f, harmonic3 = 0.18f, vibratoHz = 12f, vibratoDepth = 0.03f, decayRate = 3.2f
            },
            // 30. Laprism (Thủy quái cổ dài hoa pha lê - tiếng hát trầm ấm du dương 3 nốt kiểu cá voi hiền)
            new CreatureVoiceSpec {
                key = "laprism",
                startFreqs = new[] { 220f, 261.63f, 196f }, endFreqs = new[] { 246.94f, 233.08f, 185f },
                starts = new[] { 0.00f, 0.18f, 0.36f }, durations = new[] { 0.22f, 0.22f, 0.30f },
                harmonic2 = 0.28f, harmonic3 = 0.10f, vibratoHz = 4.5f, vibratoDepth = 0.02f, decayRate = 2.6f
            },
            // 31. Yukiveil (Chồn tuyết trắng - 4 tiếng "chít-chít-chít-chít" nhỏ nhanh, lanh lợi)
            new CreatureVoiceSpec {
                key = "yukiveil",
                startFreqs = new[] { 1960f, 2180f, 2040f, 2260f }, endFreqs = new[] { 1640f, 1820f, 1720f, 1880f },
                starts = new[] { 0.00f, 0.06f, 0.12f, 0.18f }, durations = new[] { 0.048f, 0.048f, 0.048f, 0.065f },
                harmonic2 = 0.16f, harmonic3 = 0.06f, vibratoHz = 0f, vibratoDepth = 0f, decayRate = 7.8f
            },
            // 32. Auroradon (Khủng long cổ dài cực quang - rền trầm ngân dài kèm hòa âm cực quang)
            new CreatureVoiceSpec {
                key = "auroradon",
                startFreqs = new[] { 132f, 528f }, endFreqs = new[] { 176f, 704f },
                starts = new[] { 0.00f, 0.08f }, durations = new[] { 0.64f, 0.56f },
                harmonic2 = 0.44f, harmonic3 = 0.20f, vibratoHz = 6.0f, vibratoDepth = 0.025f, decayRate = 2.2f
            },
            // 33. Cresselune (Linh thú trăng lưỡi liềm - 4 nốt chuông hạc pha lê ánh trăng trong trẻo)
            new CreatureVoiceSpec {
                key = "cresselune",
                startFreqs = new[] { 659.25f, 880f, 1174.66f, 1567.98f }, endFreqs = new[] { 659.25f, 880f, 1174.66f, 1567.98f },
                starts = new[] { 0.00f, 0.075f, 0.15f, 0.225f }, durations = new[] { 0.26f, 0.28f, 0.30f, 0.40f },
                harmonic2 = 0.22f, harmonic3 = 0.06f, vibratoHz = 5.0f, vibratoDepth = 0.012f, decayRate = 3.5f
            },
            // === ĐẢO 5 (SOLUMBRA — 14 LOÀI MỚI, 100% KHÔNG TRÙNG NHAU) ===
            // 34. Aurekit (Tiểu hồ ly / mèo con ánh kim - "mew-chirp" thanh ấm 2 nhịp có ánh chuông)
            new CreatureVoiceSpec {
                key = "aurekit",
                startFreqs = new[] { 780f, 960f }, endFreqs = new[] { 1080f, 740f },
                starts = new[] { 0.00f, 0.15f }, durations = new[] { 0.13f, 0.18f },
                harmonic2 = 0.34f, harmonic3 = 0.14f, vibratoHz = 14f, vibratoDepth = 0.025f, decayRate = 4.2f
            },
            // 35. Ophadove (Bồ câu thiên thần - gù "coo-ooo" trầm mượt cộng hưởng)
            new CreatureVoiceSpec {
                key = "ophadove",
                startFreqs = new[] { 440f, 495f, 460f }, endFreqs = new[] { 480f, 450f, 385f },
                starts = new[] { 0.00f, 0.14f, 0.30f }, durations = new[] { 0.12f, 0.14f, 0.24f },
                harmonic2 = 0.12f, harmonic3 = 0.03f, vibratoHz = 18f, vibratoDepth = 0.022f, decayRate = 3.2f
            },
            // 36. Triumbra (Sinh vật 3 bóng đêm - "hoo-whir" 3 tầng huyền bí)
            new CreatureVoiceSpec {
                key = "triumbra",
                startFreqs = new[] { 340f, 510f, 290f }, endFreqs = new[] { 295f, 440f, 240f },
                starts = new[] { 0.00f, 0.09f, 0.20f }, durations = new[] { 0.16f, 0.18f, 0.28f },
                harmonic2 = 0.24f, harmonic3 = 0.12f, vibratoHz = 8.5f, vibratoDepth = 0.035f, decayRate = 3.0f
            },
            // 37. Cocoshell (Kén vỏ bướm - gõ vỏ gỗ "tộc-cộc" 3 nhịp ấm + rung tơ)
            new CreatureVoiceSpec {
                key = "cocoshell",
                startFreqs = new[] { 420f, 510f, 390f }, endFreqs = new[] { 260f, 320f, 240f },
                starts = new[] { 0.00f, 0.095f, 0.19f }, durations = new[] { 0.065f, 0.065f, 0.09f },
                harmonic2 = 0.48f, harmonic3 = 0.22f, vibratoHz = 0f, vibratoDepth = 0f, decayRate = 9.5f
            },
            // 38. Aurekirin (Kỳ lân ánh vàng - hí thanh tao pha âm đàn hạc)
            new CreatureVoiceSpec {
                key = "aurekirin",
                startFreqs = new[] { 620f, 930f, 1240f }, endFreqs = new[] { 1040f, 820f, 1180f },
                starts = new[] { 0.00f, 0.11f, 0.22f }, durations = new[] { 0.15f, 0.18f, 0.26f },
                harmonic2 = 0.36f, harmonic3 = 0.18f, vibratoHz = 16f, vibratoDepth = 0.032f, decayRate = 3.4f
            },
            // 39. Faeluna (Bướm tiên mặt trăng - vỗ cánh mềm + ngân lung linh cao nhẹ)
            new CreatureVoiceSpec {
                key = "faeluna",
                startFreqs = new[] { 1320f, 1568f, 1975f, 1760f }, endFreqs = new[] { 1480f, 1760f, 2093f, 1568f },
                starts = new[] { 0.00f, 0.065f, 0.13f, 0.20f }, durations = new[] { 0.09f, 0.09f, 0.11f, 0.18f },
                harmonic2 = 0.18f, harmonic3 = 0.05f, vibratoHz = 22f, vibratoDepth = 0.018f, decayRate = 4.8f
            },
            // 40. Bakudrift (Mộng thú Baku - khịt/huýt mơ màng trầm êm)
            new CreatureVoiceSpec {
                key = "bakudrift",
                startFreqs = new[] { 235f, 355f }, endFreqs = new[] { 315f, 265f },
                starts = new[] { 0.00f, 0.17f }, durations = new[] { 0.15f, 0.28f },
                harmonic2 = 0.26f, harmonic3 = 0.08f, vibratoHz = 7.2f, vibratoDepth = 0.028f, decayRate = 2.8f
            },
            // 41. Eclipsar (Thú Nhật/Nguyệt thực - cộng hưởng đối lập trầm-cao thần bí)
            new CreatureVoiceSpec {
                key = "eclipsar",
                startFreqs = new[] { 165f, 660f, 495f }, endFreqs = new[] { 130f, 523f, 392f },
                starts = new[] { 0.00f, 0.05f, 0.18f }, durations = new[] { 0.52f, 0.28f, 0.36f },
                harmonic2 = 0.42f, harmonic3 = 0.22f, vibratoHz = 6.5f, vibratoDepth = 0.022f, decayRate = 2.4f
            },
            // 42. Orisun (Hạc giấy mặt trời - hót thanh gọn 3 nhịp nắng sáng)
            new CreatureVoiceSpec {
                key = "orisun",
                startFreqs = new[] { 1180f, 1480f, 1760f }, endFreqs = new[] { 1420f, 1680f, 1320f },
                starts = new[] { 0.00f, 0.08f, 0.16f }, durations = new[] { 0.075f, 0.075f, 0.13f },
                harmonic2 = 0.28f, harmonic3 = 0.10f, vibratoHz = 24f, vibratoDepth = 0.02f, decayRate = 6.2f
            },
            // 43. Astrabell (Chuông sao tinh tú - 3 nốt chuông pha lê "ding-ling-ling")
            new CreatureVoiceSpec {
                key = "astrabell",
                startFreqs = new[] { 1046.50f, 1318.51f, 1567.98f }, endFreqs = new[] { 1046.50f, 1318.51f, 1567.98f },
                starts = new[] { 0.00f, 0.10f, 0.20f }, durations = new[] { 0.24f, 0.26f, 0.36f },
                harmonic2 = 0.30f, harmonic3 = 0.16f, vibratoHz = 4.5f, vibratoDepth = 0.008f, decayRate = 4.0f
            },
            // 44. Auremedusa (Sứa ánh kim hồ sao - bọt nước "bloop-shimmer" mềm mại)
            new CreatureVoiceSpec {
                key = "auremedusa",
                startFreqs = new[] { 310f, 440f, 680f }, endFreqs = new[] { 620f, 840f, 1120f },
                starts = new[] { 0.00f, 0.11f, 0.22f }, durations = new[] { 0.10f, 0.11f, 0.15f },
                harmonic2 = 0.16f, harmonic3 = 0.04f, vibratoHz = 11f, vibratoDepth = 0.015f, decayRate = 5.4f
            },
        };

        for (int i = 0; i < specs.Length; i++)
            creatureVoiceClips[specs[i].key] = CreateCreatureVoiceClip(specs[i]);

        // Ghi đè bằng bộ tổng hợp formant chuyên biệt cho các loài đặc thù
        creatureVoiceClips["dandrift"] = CreatePuppyBarkClip("SFX_Voice_dandrift");
        creatureVoiceClips["heathorn"] = CreateCowMooClip("SFX_Voice_heathorn");
        creatureVoiceClips["galume"] = CreatePeacockCallClip("SFX_Voice_galume");
        creatureVoiceClips["frondle"] = CreateFrogCroakClip("SFX_Voice_frondle");
        creatureVoiceClips["mesamoth"] = CreateMammothTrumpetClip("SFX_Voice_mesamoth");
        creatureVoiceClips["pyrohawk"] = CreateHawkCryClip("SFX_Voice_pyrohawk");
        creatureVoiceClips["rimechime"] = CreateSnowOwlClip("SFX_Voice_rimechime");
        creatureVoiceClips["glacistalk"] = CreateIceDrakeClip("SFX_Voice_glacistalk");
        creatureVoiceClips["smilofrost"] = CreateFrostTigerGrowlClip("SFX_Voice_smilofrost");
        creatureVoiceClips["seraphleo"] = CreateSolarLionRoarClip("SFX_Voice_seraphleo");
        creatureVoiceClips["somnursa"] = CreateSleepyBearHumClip("SFX_Voice_somnursa");
        creatureVoiceClips["astralevi"] = CreateCosmicWhaleSongClip("SFX_Voice_astralevi");
    }

    private AudioClip CreateSolarLionRoarClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.72f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(881);

        // Seraphleo: tiếng gầm sư tử ánh dương ấm uy nghi + ngân hào quang vàng
        float phase = 0f, lp = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = t / duration;
            float f0 = u < 0.25f ? Mathf.Lerp(145f, 178f, u / 0.25f) : Mathf.Lerp(178f, 92f, (u - 0.25f) / 0.75f);
            phase += 2f * Mathf.PI * f0 / sampleRate;

            float vocal = 0f;
            for (int h = 1; h <= 6; h++)
            {
                float form = Mathf.Exp(-Mathf.Pow((f0 * h - 520f) / 260f, 2f));
                vocal += Mathf.Sin(phase * h) * (1f / Mathf.Pow(h, 0.85f)) * (0.35f + 0.85f * form);
            }
            float grit = 0.74f + 0.26f * Mathf.Sin(2f * Mathf.PI * 31f * t);
            float halo = Mathf.Sin(2f * Mathf.PI * 587.33f * t) * Mathf.Exp(-t * 3.8f) * 0.14f;
            float breath = ((float)rng.NextDouble() * 2f - 1f) * 0.08f;
            lp = Mathf.Lerp(lp, vocal * grit + breath, 0.34f);
            float env = Mathf.Clamp01(t / 0.04f) * (u > 0.65f ? Mathf.Pow(1f - (u - 0.65f) / 0.35f, 1.4f) : 1f);
            samples[i] = lp * env + halo;
        }

        NormalizePeak(samples, 0.86f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateSleepyBearHumClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.76f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        // Somnursa: tiếng gấu mộng mơ ngáp/gừ trầm ấm buồn ngủ "mmrr-haa..." cực chill
        float phase = 0f, lp = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = t / duration;
            float f0 = u < 0.45f
                ? Mathf.Lerp(118f, 152f, Mathf.Sin((u / 0.45f) * Mathf.PI * 0.5f))
                : Mathf.Lerp(152f, 96f, (u - 0.45f) / 0.55f);
            f0 *= 1f + 0.02f * Mathf.Sin(2f * Mathf.PI * 6.5f * t);
            phase += 2f * Mathf.PI * f0 / sampleRate;

            float hum = Mathf.Sin(phase) * 0.78f + Mathf.Sin(phase * 2f) * 0.28f + Mathf.Sin(phase * 3f) * 0.08f;
            lp = Mathf.Lerp(lp, hum, 0.22f);
            float env = Mathf.Sin(u * Mathf.PI);
            samples[i] = lp * env;
        }

        NormalizePeak(samples, 0.82f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateCosmicWhaleSongClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 1.05f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        // Astralevi: tiếng ngân dài kiểu cá voi tinh tú / thủy long vũ trụ siêu trầm ấm vang xa
        float phase = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = t / duration;
            float f0 = u < 0.42f
                ? Mathf.Lerp(148f, 246f, Mathf.Pow(u / 0.42f, 0.85f))
                : Mathf.Lerp(246f, 164f, Mathf.Pow((u - 0.42f) / 0.58f, 0.9f));
            f0 *= 1f + 0.018f * Mathf.Sin(2f * Mathf.PI * 4.2f * t);
            phase += 2f * Mathf.PI * f0 / sampleRate;

            float song = Mathf.Sin(phase) * 0.72f + Mathf.Sin(phase * 2f) * 0.24f + Mathf.Sin(phase * 3f) * 0.10f;
            float starTail = Mathf.Sin(2f * Mathf.PI * 740f * t) * Mathf.Exp(-Mathf.Abs(u - 0.55f) * 6f) * 0.10f;
            float env = Mathf.Clamp01(t / 0.12f) * Mathf.Pow(1f - u, 0.65f);
            samples[i] = (song + starTail) * env;
        }

        NormalizePeak(samples, 0.84f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateSnowOwlClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.68f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        // Tiếng cú tuyết "hú... hú-ù" êm trầm như sáo gỗ + chút chuông băng cực nhẹ ở cuối
        float[] hootStarts = { 0.00f, 0.23f };
        float[] hootDurs = { 0.17f, 0.36f };
        for (int b = 0; b < hootStarts.Length; b++)
        {
            int sIdx = Mathf.RoundToInt(hootStarts[b] * sampleRate);
            int cnt = Mathf.Min(Mathf.RoundToInt(hootDurs[b] * sampleRate), sampleCount - sIdx);
            float phase = 0f;
            for (int i = 0; i < cnt; i++)
            {
                float nt = (float)i / sampleRate;
                float u = (float)i / cnt;
                float f0 = b == 0 ? Mathf.Lerp(430f, 465f, u) : Mathf.Lerp(455f, 365f, Mathf.Pow(u, 0.8f));
                f0 *= 1f + 0.015f * Mathf.Sin(2f * Mathf.PI * 6f * nt);
                phase += 2f * Mathf.PI * f0 / sampleRate;
                float flute = Mathf.Sin(phase) * 0.88f + Mathf.Sin(phase * 2f) * 0.14f;
                float env = Mathf.Sin(u * Mathf.PI);
                samples[sIdx + i] += flute * env;
            }
        }
        int chimeIdx = Mathf.RoundToInt(0.32f * sampleRate);
        for (int i = chimeIdx; i < sampleCount; i++)
        {
            float dt = (float)(i - chimeIdx) / sampleRate;
            samples[i] += Mathf.Sin(2f * Mathf.PI * 2093f * dt) * Mathf.Exp(-9f * dt) * 0.18f;
        }

        NormalizePeak(samples, 0.82f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateIceDrakeClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.65f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(761);

        // Tiếng rồng băng gầm nhẹ trầm + hơi lạnh pha lê thổi ra
        float phase = 0f, lp = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = t / duration;
            float f0 = Mathf.Lerp(122f, 86f, u) * (1f + 0.03f * Mathf.Sin(2f * Mathf.PI * 24f * t));
            phase += 2f * Mathf.PI * f0 / sampleRate;
            float growl = (Mathf.Sin(phase) + Mathf.Sin(phase * 2f) * 0.55f + Mathf.Sin(phase * 3f) * 0.30f) * Mathf.Exp(-3.2f * u);
            lp = Mathf.Lerp(lp, (float)(rng.NextDouble() * 2.0 - 1.0), 0.24f);
            float frostBreath = lp * Mathf.Clamp01((u - 0.18f) / 0.20f) * Mathf.Pow(1f - u, 1.4f) * 0.55f;
            float shimmer = Mathf.Sin(2f * Mathf.PI * 1661f * t) * Mathf.Clamp01((u - 0.22f) / 0.18f) * Mathf.Pow(1f - u, 1.8f) * 0.14f;
            samples[i] = (growl * 0.65f + frostBreath + shimmer) * Mathf.Clamp01(t / 0.03f);
        }

        NormalizePeak(samples, 0.82f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateFrostTigerGrowlClip(string name)
    {
        const int sampleRate = 44100;
        const float duration = 0.62f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        var rng = new System.Random(762);

        // Tiếng hổ răng kiếm băng gầm trầm ấm "grừ-ừm" uy lực (rung cổ họng 26Hz)
        float phase = 0f, lp = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float u = t / duration;
            float f0 = Mathf.Lerp(102f, 68f, Mathf.Pow(u, 0.75f));
            phase += 2f * Mathf.PI * f0 / sampleRate;

            float vocal = 0f;
            for (int h = 1; h <= 7; h++)
            {
                float hf = f0 * h;
                float form = Mathf.Exp(-Mathf.Pow((hf - 360f) / 220f, 2f));
                vocal += Mathf.Sin(phase * h) * (1f / Mathf.Pow(h, 0.8f)) * (0.30f + 0.90f * form);
            }
            float rumbleMod = 0.62f + 0.38f * Mathf.Sin(2f * Mathf.PI * 26f * t);
            float breath = ((float)rng.NextDouble() * 2f - 1f) * 0.12f;
            lp = Mathf.Lerp(lp, (vocal * rumbleMod + breath), 0.28f);
            float env = Mathf.Clamp01(t / 0.035f) * (u > 0.68f ? Mathf.Pow(1f - (u - 0.68f) / 0.32f, 1.5f) : 1f);
            samples[i] = lp * env;
        }

        NormalizePeak(samples, 0.84f);
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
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
        if (raw.Contains("rimechime")) return "rimechime";
        if (raw.Contains("glacistalk")) return "glacistalk";
        if (raw.Contains("narvelis")) return "narvelis";
        if (raw.Contains("laprism")) return "laprism";
        if (raw.Contains("yukiveil")) return "yukiveil";
        if (raw.Contains("smilofrost")) return "smilofrost";
        if (raw.Contains("auroradon")) return "auroradon";
        if (raw.Contains("cresselune")) return "cresselune";
        if (raw.Contains("aurekit")) return "aurekit";
        if (raw.Contains("ophadove")) return "ophadove";
        if (raw.Contains("seraphleo")) return "seraphleo";
        if (raw.Contains("triumbra")) return "triumbra";
        if (raw.Contains("somnursa")) return "somnursa";
        if (raw.Contains("cocoshell")) return "cocoshell";
        if (raw.Contains("aurekirin")) return "aurekirin";
        if (raw.Contains("faeluna")) return "faeluna";
        if (raw.Contains("bakudrift")) return "bakudrift";
        if (raw.Contains("eclipsar")) return "eclipsar";
        if (raw.Contains("orisun")) return "orisun";
        if (raw.Contains("astrabell")) return "astrabell";
        if (raw.Contains("auremedusa")) return "auremedusa";
        if (raw.Contains("astralevi")) return "astralevi";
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

    private AudioClip goatBleatClip;

    /// <summary>
    /// Synthesizes and plays a bright, high-pitched, airy Celestial Goat bleat ("Bê..ê..eeeeee!")
    /// with crisp "ê/ee" nasal vowel formants and expressive 17 Hz throat bleat vibrato.
    /// </summary>
    public void PlayGoatBleat(float volumeScale = 0.88f)
    {
        if (goatBleatClip == null)
        {
            goatBleatClip = Resources.Load<AudioClip>("Audio/SFX_GoatBleat");
        }
        if (goatBleatClip == null)
        {
            const int sr = 44100;
            const float dur = 0.98f;
            int n = Mathf.RoundToInt(sr * dur);
            float[] buf = new float[n];
            float phase = 0f;
            System.Random rng = new System.Random(2026);
            float lpNoise = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float u = i / (float)n;

                // Soft "b-" onset (0..0.045s) -> clear sustained "ê..eeeeee" -> smooth airy fadeout
                float attack = Mathf.Clamp01(t / 0.042f);
                float release = u < 0.72f ? 1f : Mathf.Pow(Mathf.Clamp01((1f - u) / 0.28f), 1.25f);
                float env = attack * release;

                // Expressive "bê..ê..eeeeee" syllable dip around u=0.22 + rapid 17.5 Hz goat-throat bleat flutter
                float syllablePulse = 1f - 0.22f * Mathf.Exp(-Mathf.Pow((u - 0.20f) / 0.045f, 2f));
                float vibRate = Mathf.Lerp(15.5f, 18.8f, u);
                float vibMod = Mathf.Sin(2f * Mathf.PI * vibRate * t);
                float tremoloDepth = Mathf.Lerp(0.18f, 0.44f, Mathf.Clamp01((u - 0.06f) / 0.25f));
                float bleatTremolo = (1f - tremoloDepth * 0.5f) + (tremoloDepth * 0.5f) * vibMod;

                // High, clear, graceful pitch contour: "bê" rises 535 -> 655 Hz, "ê..eeeeee" rings bright 655 -> 605 Hz
                float onsetRise = 535f + 120f * Mathf.Clamp01(u / 0.14f);
                float sustainArc = 26f * Mathf.Sin(u * Mathf.PI) - 52f * Mathf.Max(0f, u - 0.25f);
                float pitch = onsetRise + sustainArc + 22f * vibMod * Mathf.Clamp01(u / 0.15f);
                phase += 2f * Mathf.PI * pitch / sr;

                // Bright nasal "ê / ee" vowel formants (~640 Hz, ~1280 Hz, ~1920 Hz, ~2560 Hz)
                float wave = 0.36f * Mathf.Sin(phase)
                           + 0.34f * Mathf.Sin(2f * phase + 0.25f)
                           + 0.24f * Mathf.Sin(3f * phase + 0.55f)
                           + 0.13f * Mathf.Sin(4f * phase)
                           + 0.05f * Mathf.Sin(5f * phase);

                // Subtle soft breathy "b-" consonant air at very beginning (0..0.05s)
                float rawN = (float)(rng.NextDouble() * 2.0 - 1.0);
                lpNoise = lpNoise * 0.82f + rawN * 0.18f;
                float breath = lpNoise * 0.22f * Mathf.Exp(-t * 48f);

                buf[i] = (wave * syllablePulse * bleatTremolo + breath) * env;
            }
            NormalizePeak(buf, 0.78f);
            goatBleatClip = AudioClip.Create("SFX_GoatBleat", n, 1, sr, false);
            goatBleatClip.SetData(buf, 0);
        }

        if (sfxSource != null && goatBleatClip != null)
            sfxSource.PlayOneShot(goatBleatClip, Mathf.Clamp01(volumeScale));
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
