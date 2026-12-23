using System;
using System.Collections.Generic;
using UnityEngine;
using LumiWorld.Acs;

[Serializable]
public class IslandMilestone
{
    public string islandId = "starter";
    public int index;
    public string id;
    public string title;
    public string shortCondition;
    public string description;
    public string rewardText;
    public int rewardCoins;
    public int rewardHarmony;
    public string rewardBonusInfo;
    public int rewardGems = 1; // server cộng (gem_reward_sources "achievement:<id>"), mỗi tài khoản một lần
    public bool isCompleted;
    public bool isClaimed;
    public float currentProgress; // 0.0 to 1.0
}

[Serializable]
public class AchievementGoal
{
    public string islandId = "starter";
    public string id;
    public string title;
    public string description;
    public int targetCount;
    public int currentCount;
    public int rewardCoins;
    public int harmonyPoints;
    // Gem thưởng do server cộng (bảng gem_reward_sources, mặc định 1 mỗi thành tựu); ở đây chỉ để hiển thị
    public int rewardGems = 1;
    public bool rewardGachaCard = false;
    public bool rewardEpicOrLegendGacha = false;
    public string rewardSpecificCardId;
    public string rewardBonusLabel;
    public bool isClaimed;

    public bool IsCompleted => currentCount >= targetCount;
}

/// <summary>
/// Quản lý dữ liệu Cột mốc Harmony, Tiến trình mở đảo mới và Hệ thống Thành tựu (Achievement System):
/// - Ghi nhận điểm Harmony vĩnh viễn (Milestone Score) để mở đảo.
/// - Theo dõi 4 Cột mốc Hệ Sinh Thái Đảo (Môi trường sống đầu tiên, Loài mới, Lên cấp, Câu chuyện đảo).
/// - Quản lý danh sách thành tựu với Claim ID duy nhất 1 lần chống nhận lặp.
/// </summary>
public class AchievementManager : MonoBehaviour
{
    private static AchievementManager instance;
    private static bool isApplicationQuitting = false;

    public static bool HasInstance => instance != null && !isApplicationQuitting;

    public static AchievementManager Instance
    {
        get
        {
            if (isApplicationQuitting) return null;

            if (instance == null)
            {
                instance = FindAnyObjectByType<AchievementManager>();
                if (instance == null)
                {
                    if (!Application.isPlaying || isApplicationQuitting)
                        return null;

                    GameObject go = new GameObject("AchievementManager");
                    instance = go.AddComponent<AchievementManager>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
    }

    [Header("Harmony & Island Unlock Progression")]
    [Tooltip("Harmony khởi điểm của tài khoản mới; sau đó đọc từ bản lưu kinh tế (economy_<id>.json)")]
    [SerializeField] private int totalHarmony = 29;
    [SerializeField] private int nextIslandThreshold = 50;

    [Header("Island Unlock 3 Conditions")]
    [Tooltip("Điều kiện 1: Đạt đủ điểm Harmony (ví dụ 50 điểm)")]
    public bool condition1_HarmonyMet => condition2_MaxHabitatMet && condition3_CreaturesMet;

    [Tooltip("Điều kiện 2: Sở hữu ít nhất 1 cụm Habitat đạt 6 hex")]
    public bool condition2_MaxHabitatMet = false;

    [Tooltip("Điều kiện 3: Nuôi dưỡng ít nhất 3 cá thể sinh vật")]
    public bool condition3_CreaturesMet = false;

    [Header("4 Ecosystem Progression Milestones")]
    [SerializeField] private List<IslandMilestone> milestones = new List<IslandMilestone>();

    [Header("Legacy Achievements List")]
    [SerializeField] private List<AchievementGoal> achievements = new List<AchievementGoal>();

    private readonly HashSet<string> claimedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private bool hasRankedUpAnyCreature = false;
    private float lastEvalTime = 0f;

    public int TotalHarmony => totalHarmony;
    public int NextIslandThreshold => nextIslandThreshold;
    public IReadOnlyList<IslandMilestone> Milestones => milestones;
    public IReadOnlyList<AchievementGoal> Achievements => achievements;

    public event Action<int, int> OnHarmonyChanged;
    public event Action OnAchievementsUpdated;
    public event Action OnMilestonesChanged;
    public event Action<CardData> OnNatureCardRewarded;
    public event Action<CardData> OnGachaCardRewarded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        instance = null;
        isApplicationQuitting = false;
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        isApplicationQuitting = false;
        DontDestroyOnLoad(gameObject);
        InitializeDefaultMilestones();
        InitializeDefaultAchievements();
        LoadProgress();
    }

    // =========================================================
    // LƯU THEO TÀI KHOẢN (economy_<id>.json, SaveSync đẩy lên server)
    // =========================================================

    private static readonly string[] LegacyClaimKeys =
    {
        "ACH_CLAIMED_M1_FIRST_HABITAT", "ACH_CLAIMED_M2_NEW_SPECIES", "ACH_CLAIMED_M3_RANK_UP", "ACH_CLAIMED_M4_ISLAND_STORY"
    };

    private static EconomySaveData SavedProgress
    {
        get
        {
            EconomySaveSystem saveSystem = EconomySaveSystem.Instance;
            return saveSystem != null ? saveSystem.Progress : null;
        }
    }

    /// <summary>
    /// Đọc Harmony, cột mốc và thành tựu đã nhận từ bản lưu kinh tế của tài khoản.
    /// Bản lưu cũ chưa có Harmony thì lấy giá trị khởi điểm rồi ghi lại.
    /// </summary>
    private void LoadProgress()
    {
        InitializeIslandChapters();
        // Khóa PlayerPrefs cũ chỉ theo máy và bị xóa mỗi lần mở game, không chuyển sang tài khoản
        bool removedLegacy = false;
        foreach (string key in LegacyClaimKeys)
        {
            if (!PlayerPrefs.HasKey(key)) continue;
            PlayerPrefs.DeleteKey(key);
            removedLegacy = true;
        }
        if (removedLegacy) PlayerPrefs.Save();

        EconomySaveData progress = SavedProgress;
        if (progress == null) return;

        if (!progress.harmonyInitialized)
        {
            progress.totalHarmony = totalHarmony;
            progress.harmonyInitialized = true;
            EconomySaveSystem.Instance.MarkDirty();
        }

        InitializeIslandChapters();
        totalHarmony = progress.totalHarmony;
        hasRankedUpAnyCreature = progress.hasRankedUpAnyCreature;

        foreach (IslandMilestone milestone in milestones)
            milestone.isClaimed = progress.claimedMilestoneIds.Contains(milestone.id);

        claimedIds.Clear();
        foreach (string id in progress.claimedAchievementIds) claimedIds.Add(id);
        foreach (AchievementGoal goal in achievements)
        {
            goal.isClaimed = claimedIds.Contains(goal.id);
            goal.currentCount = progress.achievementProgress.Find(r => r.id == goal.id)?.count ?? 0;
        }

        OnHarmonyChanged?.Invoke(totalHarmony, nextIslandThreshold);
    }

    // Chỉ đánh giá theo đảo của mình khi đảo đã dựng xong; đang xem đảo người khác hoặc đang
    // tải lại bản server sau xung đột thì giữ nguyên trạng thái cũ
    private static bool CanEvaluateWorld()
    {
        if (WorldLaunch.IsVisit || SaveSync.SavesSuspended) return false;
        WorldSaveSystem world = WorldSaveSystem.Instance;
        return world != null && world.IsWorldReady;
    }

    // Không trao thưởng khi đang xem đảo người khác hoặc đang tải lại bản server
    private static bool CanGrantRewards() => !WorldLaunch.IsVisit && !SaveSync.SavesSuspended;

    /// <summary>
    /// Harmony gửi lên server (bảng xếp hạng đọc economy.totalHarmony) = điểm đảo người chơi đang thấy
    /// (điểm thẻ + điểm thưởng thành tựu). Chỉ ghi khi đảo của mình đã dựng xong và được phép lưu,
    /// để điểm tạm lúc đang nạp hay đảo dựng lỗi không đè lên số đã lưu.
    /// </summary>
    public void SyncHarmonyFromIslandScore(int islandScore)
    {
        if (!CanGrantRewards() || islandScore < 0) return;
        WorldSaveSystem world = WorldSaveSystem.Instance;
        if (world == null || world.SavesBlocked || !world.IsWorldReady) return;
        EconomySaveData progress = SavedProgress;
        if (progress == null || EconomySaveSystem.Instance == null) return;
        if (progress.totalHarmony == islandScore && totalHarmony == islandScore) return;

        totalHarmony = islandScore;
        progress.totalHarmony = islandScore;
        progress.harmonyInitialized = true;
        EconomySaveSystem.Instance.MarkDirty();
        OnHarmonyChanged?.Invoke(totalHarmony, nextIslandThreshold);
    }

    private void Start()
    {
        // Lắng nghe sự kiện nâng rank từ CreatureCareManager
        if (CreatureCareManager.Instance != null)
        {
            CreatureCareManager.Instance.OnRankUpgraded += HandleRankUpgraded;
        }

        EvaluateMilestones();
    }

    private void OnApplicationQuit()
    {
        isApplicationQuitting = true;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }

        if (CreatureCareManager.HasInstance)
        {
            CreatureCareManager.Instance.OnRankUpgraded -= HandleRankUpgraded;
        }
    }

    private void Update()
    {
        // Định kỳ kiểm tra tiến độ mỗi 1.5s
        if (Time.unscaledTime - lastEvalTime > 1.5f)
        {
            lastEvalTime = Time.unscaledTime;
            EvaluateMilestones();
        }
    }

    private static string ResolveChapterId(HabitatIsland island)
    {
        switch (island)
        {
            case HabitatIsland.Wet: return "wet";
            case HabitatIsland.Arid: return "desert";
            case HabitatIsland.Frost: return "frost";
            case HabitatIsland.Solumbra: return "solumbra";
            default: return "starter";
        }
    }

    private static HabitatIsland ResolveHabitatIsland(string chapterId)
    {
        if (string.Equals(chapterId, "wet", StringComparison.OrdinalIgnoreCase)) return HabitatIsland.Wet;
        if (string.Equals(chapterId, "desert", StringComparison.OrdinalIgnoreCase)) return HabitatIsland.Arid;
        if (string.Equals(chapterId, "frost", StringComparison.OrdinalIgnoreCase)) return HabitatIsland.Frost;
        if (string.Equals(chapterId, "solumbra", StringComparison.OrdinalIgnoreCase)) return HabitatIsland.Solumbra;
        return HabitatIsland.Starter;
    }

    private void HandleRankUpgraded(string creatureId, CreatureQualityRank rank)
    {
        if (WorldLaunch.IsVisit) return;
        string chapter = null;
        if (HabitatRuntimeManager.TryGetActive(out var manager))
            foreach (var h in manager.Habitats)
                if (h.residents.Exists(r => r.individualId == creatureId)) chapter = ResolveChapterId(h.island);
        if (chapter == null) return;
        ReportProgress("ACH_FIRST_CARE", 1, chapter);
        if (chapter == "starter")
        {
            hasRankedUpAnyCreature = true;
            if (SavedProgress != null) SavedProgress.hasRankedUpAnyCreature = true;
        }
        EvaluateMilestones();
    }

    private static string GoalKey(string island, string id) => island == "starter" ? id : island + ":" + id;

    private static readonly string[] IslandChapterIds = { "starter", "wet", "desert", "frost", "solumbra" };

    private void InitializeIslandChapters()
    {
        if (milestones.Count >= 4)
        {
            for (int c = 1; c < IslandChapterIds.Length; c++)
            {
                string chapter = IslandChapterIds[c];
                if (milestones.Exists(m => m.islandId == chapter)) continue;
                int baseIndex = milestones.Count;
                for (int i = 0; i < 4; i++)
                {
                    var copy = JsonUtility.FromJson<IslandMilestone>(JsonUtility.ToJson(milestones[i]));
                    copy.index = baseIndex + i; copy.islandId = chapter; copy.id = chapter + ":" + copy.id;
                    copy.isClaimed = SavedProgress != null && SavedProgress.claimedMilestoneIds.Contains(copy.id);
                    copy.isCompleted = false; copy.currentProgress = 0;
                    milestones.Add(copy);
                }
            }
        }

        var starterBaseGoals = achievements.FindAll(g =>
            g != null && g.islandId == "starter" && !string.Equals(g.id, "ACH_CAPSTONE_19HEX", StringComparison.OrdinalIgnoreCase));
        for (int c = 1; c < IslandChapterIds.Length; c++)
        {
            string chapter = IslandChapterIds[c];
            if (achievements.Exists(g => g != null && g.id == GoalKey(chapter, "ACH_FIRST_NATURE")))
                continue;
            foreach (var goal in starterBaseGoals)
            {
                var copy = JsonUtility.FromJson<AchievementGoal>(JsonUtility.ToJson(goal));
                copy.islandId = chapter; copy.id = chapter + ":" + goal.id; copy.currentCount = 0;
                copy.isClaimed = SavedProgress != null && SavedProgress.claimedAchievementIds.Contains(copy.id);
                achievements.Add(copy);
            }
        }
        EnsureCapstone19HexAchievements();
        EnsureFrostveilEpicAchievements();
        EnsureSolumbraLegendAchievements();
    }

    // Mốc Capstone mỗi đảo: mở rộng trọn Vòng 1 (1 cụm trung tâm + 6 cụm kề = 7 cụm = 133 hex) để nhận Gacha Epic/Legend.
    private const int CapstoneTargetClusters = 7;

    private void EnsureCapstone19HexAchievements()
    {
        foreach (string isl in IslandChapterIds)
        {
            string key = GoalKey(isl, "ACH_CAPSTONE_19HEX");
            if (achievements.Exists(g => g.id == key)) continue;
            string islName = isl == "starter" ? "Starter Island"
                : (isl == "wet" ? "Wet Island"
                : (isl == "desert" ? "Ember Dune"
                : (isl == "frost" ? "Frostveil" : "Solumbra")));
            var goal = new AchievementGoal
            {
                islandId = isl,
                id = key,
                title = $"{islName} Master",
                description = $"Expand all {CapstoneTargetClusters} Ring-1 clusters (133 hexes) on {islName} for an Epic/Legend Gacha",
                targetCount = CapstoneTargetClusters,
                currentCount = Mathf.Min(CapstoneTargetClusters, SavedProgress?.achievementProgress.Find(r => r.id == key)?.count ?? 0),
                rewardCoins = 150,
                harmonyPoints = 40,
                rewardGems = 5,
                rewardEpicOrLegendGacha = true,
                rewardBonusLabel = "Epic Gacha",
                isClaimed = SavedProgress != null && SavedProgress.claimedAchievementIds.Contains(key)
            };
            achievements.Add(goal);
        }
    }

    private void EnsureFrostveilEpicAchievements()
    {
        const string auroradonKey = "frost:ACH_FROST_EPIC_AURORADON";
        if (!achievements.Exists(g => g.id == auroradonKey))
        {
            achievements.Add(new AchievementGoal
            {
                islandId = "frost",
                id = auroradonKey,
                title = "Aurora Sovereign",
                description = "Establish all 3 main Frostveil Biomes (Crystalglade, Frostspire, Driftfloe, 3+ hex each) to unlock Epic Auroradon",
                targetCount = 3,
                currentCount = Mathf.Min(3, SavedProgress?.achievementProgress.Find(r => r.id == auroradonKey)?.count ?? 0),
                rewardCoins = 120,
                harmonyPoints = 35,
                rewardGems = 3,
                rewardSpecificCardId = "creature_auroradon",
                rewardBonusLabel = "Auroradon",
                isClaimed = SavedProgress != null && SavedProgress.claimedAchievementIds.Contains(auroradonKey)
            });
        }

        const string cresseluneKey = "frost:ACH_FROST_EPIC_CRESSELUNE";
        if (!achievements.Exists(g => g.id == cresseluneKey))
        {
            achievements.Add(new AchievementGoal
            {
                islandId = "frost",
                id = cresseluneKey,
                title = "Lunar Sanctuary",
                description = "Nurture 4 residents across Frostveil Biomes to awaken Epic Cresselune",
                targetCount = 4,
                currentCount = Mathf.Min(4, SavedProgress?.achievementProgress.Find(r => r.id == cresseluneKey)?.count ?? 0),
                rewardCoins = 140,
                harmonyPoints = 40,
                rewardGems = 3,
                rewardSpecificCardId = "creature_cresselune",
                rewardBonusLabel = "Cresselune",
                isClaimed = SavedProgress != null && SavedProgress.claimedAchievementIds.Contains(cresseluneKey)
            });
        }
    }

    private void EnsureSolumbraLegendAchievements()
    {
        const string seraphleoKey = "solumbra:ACH_SOLUMBRA_LEGEND_SERAPHLEO";
        if (!achievements.Exists(g => g.id == seraphleoKey))
        {
            achievements.Add(new AchievementGoal
            {
                islandId = "solumbra",
                id = seraphleoKey,
                title = "Solar Sovereign",
                description = "Establish all 3 Solumbra Day Biomes (Eden, Mothhaven, Starwell Day, 3+ hex each) to awaken Legend Seraphleo",
                targetCount = 3,
                currentCount = Mathf.Min(3, SavedProgress?.achievementProgress.Find(r => r.id == seraphleoKey)?.count ?? 0),
                rewardCoins = 160,
                harmonyPoints = 45,
                rewardGems = 4,
                rewardSpecificCardId = "creature_seraphleo",
                rewardBonusLabel = "Seraphleo",
                isClaimed = SavedProgress != null && SavedProgress.claimedAchievementIds.Contains(seraphleoKey)
            });
        }

        const string eclipsarKey = "solumbra:ACH_SOLUMBRA_LEGEND_ECLIPSAR";
        if (!achievements.Exists(g => g.id == eclipsarKey))
        {
            achievements.Add(new AchievementGoal
            {
                islandId = "solumbra",
                id = eclipsarKey,
                title = "Umbral Eclipse",
                description = "Establish all 3 Solumbra Night Biomes (Eden, Mothhaven, Starwell Night, 3+ hex each) to awaken Legend Eclipsar",
                targetCount = 3,
                currentCount = Mathf.Min(3, SavedProgress?.achievementProgress.Find(r => r.id == eclipsarKey)?.count ?? 0),
                rewardCoins = 160,
                harmonyPoints = 45,
                rewardGems = 4,
                rewardSpecificCardId = "creature_eclipsar",
                rewardBonusLabel = "Eclipsar",
                isClaimed = SavedProgress != null && SavedProgress.claimedAchievementIds.Contains(eclipsarKey)
            });
        }
    }

    private void UpdateObservedGoal(string island, string id, int count)
    {
        var goal = achievements.Find(g => g.id == GoalKey(island, id));
        if (goal == null || count <= goal.currentCount) return;
        goal.currentCount = Mathf.Min(goal.targetCount, count);
        PersistGoal(goal);
    }

    private void PersistGoal(AchievementGoal goal)
    {
        var progress = SavedProgress;
        if (progress == null || !CanGrantRewards()) return;
        var record = progress.achievementProgress.Find(r => r.id == goal.id);
        if (record == null) { record = new AchievementProgressRecord { id = goal.id }; progress.achievementProgress.Add(record); }
        record.count = goal.currentCount;
        EconomySaveSystem.Instance.MarkDirty();
    }

    public void InitializeDefaultMilestones()
    {
        if (milestones.Count > 0) return;

        // Trạng thái đã nhận đọc từ bản lưu của tài khoản trong LoadProgress()
        milestones.Add(new IslandMilestone
        {
            index = 0,
            id = "M1_FIRST_HABITAT",
            title = "FIRST HABITAT",
            shortCondition = "Establish First Habitat",
            description = "Successfully create a compatible Habitat cluster with at least 1 resident creature settled on the island.",
            rewardText = "Coins & Harmony",
            rewardCoins = 30,
            rewardHarmony = 15,
            rewardBonusInfo = "",
            isCompleted = false,
            isClaimed = false,
            currentProgress = 0f
        });

        milestones.Add(new IslandMilestone
        {
            index = 1,
            id = "M2_NEW_SPECIES",
            title = "NEW SPECIES",
            shortCondition = "Deploy New Species",
            description = "Successfully introduce a new creature species adapted to the island ecosystem.",
            rewardText = "Coins & Terrain Card",
            rewardCoins = 40,
            rewardHarmony = 20,
            rewardBonusInfo = "Nature Card",
            isCompleted = false,
            isClaimed = false,
            currentProgress = 0f
        });

        milestones.Add(new IslandMilestone
        {
            index = 2,
            id = "M3_RANK_UP",
            title = "RANK UP",
            shortCondition = "Promote Creature Quality Rank",
            description = "Care for a creature to reach 100 Care points and promote its quality rank to Rank II or Rank III.",
            rewardText = "Coins & Harmony",
            rewardCoins = 50,
            rewardHarmony = 25,
            rewardBonusInfo = "",
            isCompleted = false,
            isClaimed = false,
            currentProgress = 0f
        });

        milestones.Add(new IslandMilestone
        {
            index = 3,
            id = "M4_ISLAND_STORY",
            title = "ISLAND STORY",
            shortCondition = "Island Ecosystem Milestone",
            description = "Expand a Habitat cluster to 6+ hexes, or nurture 3 or more creatures residing on the island.",
            rewardText = "Coins & Harmony",
            rewardCoins = 100,
            rewardHarmony = 35,
            rewardBonusInfo = "",
            isCompleted = false,
            isClaimed = false,
            currentProgress = 0f
        });
    }

    private void InitializeDefaultAchievements()
    {
        if (achievements.Count > 0) return;

        achievements.Add(new AchievementGoal
        {
            id = "ACH_FIRST_NATURE",
            title = "Pioneer",
            description = "Place your first Nature terrain card on the board",
            targetCount = 1,
            currentCount = 0,
            rewardCoins = 15,
            harmonyPoints = 10
        });

        achievements.Add(new AchievementGoal
        {
            id = "ACH_HABITAT_3",
            title = "Budding Ecology",
            description = "Expand a Biome cluster to 3 hexes (Unlocks first T1 resource slot)",
            targetCount = 3,
            currentCount = 0,
            rewardCoins = 25,
            harmonyPoints = 15
        });

        achievements.Add(new AchievementGoal
        {
            id = "ACH_HABITAT_6",
            title = "Sanctuary Haven",
            description = "Expand a Biome cluster to 6 hexes (Unlocks T2 resource slot)",
            targetCount = 6,
            currentCount = 0,
            rewardCoins = 50,
            harmonyPoints = 25,
            rewardGachaCard = true
        });

        achievements.Add(new AchievementGoal
        {
            id = "ACH_FIRST_CREATURE",
            title = "Forest Companion",
            description = "Place a creature into a compatible Habitat",
            targetCount = 1,
            currentCount = 0,
            rewardCoins = 20,
            harmonyPoints = 10
        });

        achievements.Add(new AchievementGoal
        {
            id = "ACH_CONNECTION_DANCE",
            title = "Wild Harmony",
            description = "Trigger the 20s connection ring effect between creatures",
            targetCount = 1,
            currentCount = 0,
            rewardCoins = 35,
            harmonyPoints = 20,
            rewardGachaCard = true
        });

        achievements.Add(new AchievementGoal
        {
            id = "ACH_FIRST_CARE",
            title = "Caring Hand",
            description = "Fill creature Care bar and promote creature to Rank II",
            targetCount = 1,
            currentCount = 0,
            rewardCoins = 30,
            harmonyPoints = 15,
            rewardGachaCard = true
        });

        achievements.Add(new AchievementGoal
        {
            id = "ACH_HARVEST_10",
            title = "Bountiful Harvest",
            description = "Harvest 10 resource batches into the Warehouse",
            targetCount = 10,
            currentCount = 0,
            rewardCoins = 30,
            harmonyPoints = 15
        });
    }

    private bool isEvaluating = false;

    /// <summary>
    /// Đánh giá trạng thái thực tế của 4 cột mốc tiến trình
    /// </summary>
    public void EvaluateMilestones()
    {
        if (isEvaluating) return;
        isEvaluating = true;
        try
        {
            InitializeDefaultMilestones();
            if (milestones.Count < 4) return;
            if (!CanEvaluateWorld()) return;

        InitializeIslandChapters();
        EvaluateIsland19HexCapstones();
        if (!HabitatRuntimeManager.TryGetActive(out var habitatMgr)) return;
        foreach (string chapter in IslandChapterIds)
        {
            var island = ResolveHabitatIsland(chapter);
            var groups = new List<HabitatState>();
            foreach (var h in habitatMgr.Habitats) if (h.island == island) groups.Add(h);
            int natureCount = 0, maxCluster = 0, creatures = 0, ranked = 0;
            foreach (var h in groups)
            {
                natureCount += h.HexCount;
                maxCluster = Mathf.Max(maxCluster, h.HexCount);
                creatures += h.residents.Count;
                foreach (var resident in h.residents) if (resident.qualityRank >= CreatureQualityRank.RankII) ranked++;
            }
            int chapterIdx = Array.IndexOf(IslandChapterIds, chapter);
            int offset = chapterIdx >= 0 ? chapterIdx * 4 : 0;
            if (offset + 3 >= milestones.Count) continue;
            var careGoal = achievements.Find(g => g.id == GoalKey(chapter, "ACH_FIRST_CARE"));
            bool care = ranked > 0 || (chapter == "starter" && hasRankedUpAnyCreature) ||
                (careGoal != null && careGoal.IsCompleted);
            bool[] complete = { creatures > 0, creatures > 0, care, maxCluster >= 6 || creatures >= 3 };
            float[] ratios = { creatures > 0 ? 1 : natureCount > 0 ? .5f : 0, creatures > 0 ? 1 : 0,
                care ? 1 : 0, Mathf.Max(maxCluster / 6f, creatures / 3f) };
            for (int i = 0; i < 4; i++)
            {
                milestones[offset + i].isCompleted = complete[i];
                milestones[offset + i].currentProgress = Mathf.Clamp01(ratios[i]);
            }
            UpdateObservedGoal(chapter, "ACH_FIRST_NATURE", natureCount);
            UpdateObservedGoal(chapter, "ACH_HABITAT_3", maxCluster);
            UpdateObservedGoal(chapter, "ACH_HABITAT_6", maxCluster);
            UpdateObservedGoal(chapter, "ACH_FIRST_CREATURE", creatures);
            UpdateObservedGoal(chapter, "ACH_FIRST_CARE", care ? 1 : 0);
            if (chapter == "starter")
            {
                condition2_MaxHabitatMet = groups.Exists(h => h.affinity == BiomeAffinity.Leafwood && h.HexCount >= 3) &&
                    groups.Exists(h => h.affinity == BiomeAffinity.Bloomfield && h.HexCount >= 3) &&
                    groups.Exists(h => h.affinity == BiomeAffinity.Windheath && h.HexCount >= 3);
                condition3_CreaturesMet = creatures >= 3;
            }
            else if (chapter == "frost")
            {
                int mainBiomesFormed = 0;
                if (groups.Exists(h => h.affinity == BiomeAffinity.Crystalglade && h.HexCount >= 3)) mainBiomesFormed++;
                if (groups.Exists(h => h.affinity == BiomeAffinity.Frostspire && h.HexCount >= 3)) mainBiomesFormed++;
                if (groups.Exists(h => h.affinity == BiomeAffinity.Driftfloe && h.HexCount >= 3)) mainBiomesFormed++;
                UpdateObservedGoal("frost", "ACH_FROST_EPIC_AURORADON", mainBiomesFormed);
                UpdateObservedGoal("frost", "ACH_FROST_EPIC_CRESSELUNE", creatures);
            }
            else if (chapter == "solumbra")
            {
                int dayBiomesFormed = 0;
                if (groups.Exists(h => h.affinity == BiomeAffinity.EdenDay && h.HexCount >= 3)) dayBiomesFormed++;
                if (groups.Exists(h => h.affinity == BiomeAffinity.MothhavenDay && h.HexCount >= 3)) dayBiomesFormed++;
                if (groups.Exists(h => h.affinity == BiomeAffinity.StarwellDay && h.HexCount >= 3)) dayBiomesFormed++;
                UpdateObservedGoal("solumbra", "ACH_SOLUMBRA_LEGEND_SERAPHLEO", dayBiomesFormed);

                int nightBiomesFormed = 0;
                if (groups.Exists(h => h.affinity == BiomeAffinity.EdenNight && h.HexCount >= 3)) nightBiomesFormed++;
                if (groups.Exists(h => h.affinity == BiomeAffinity.MothhavenNight && h.HexCount >= 3)) nightBiomesFormed++;
                if (groups.Exists(h => h.affinity == BiomeAffinity.StarwellNight && h.HexCount >= 3)) nightBiomesFormed++;
                UpdateObservedGoal("solumbra", "ACH_SOLUMBRA_LEGEND_ECLIPSAR", nightBiomesFormed);
            }
        }

        OnMilestonesChanged?.Invoke();
        OnAchievementsUpdated?.Invoke();
        }
        finally
        {
            isEvaluating = false;
        }
    }

    /// <summary>
    /// Kiểm tra xem có bất kỳ cột mốc nào đã hoàn thành nhưng chưa nhận thưởng không.
    /// Nếu có -> Nút Thành Tựu trên HUD sẽ nhấp nháy liên tục!
    /// </summary>
    public bool HasAnyUnclaimedMilestone()
    {
        InitializeDefaultMilestones();
        foreach (var m in milestones)
        {
            if (m.isCompleted && !m.isClaimed) return true;
        }
        return false;
    }

    /// <summary>
    /// Tính toán tỉ lệ lấp đầy thanh tiến trình (0.0 -> 1.0) kết nối giữa 4 cột mốc
    /// </summary>
    public float GetOverallProgressRatio()
    {
        InitializeDefaultMilestones();
        if (milestones.Count < 4) return 0f;

        float ratio = 0f;
        if (milestones[0].isCompleted)
        {
            ratio = 0.05f; // Đã đạt chạm node 1
            if (milestones[1].isCompleted)
            {
                ratio = 0.333f; // Đạt chạm node 2
                if (milestones[2].isCompleted)
                {
                    ratio = 0.667f; // Đạt chạm node 3
                    if (milestones[3].isCompleted)
                    {
                        ratio = 1.0f; // Đạt chạm node 4 hoàn thành
                    }
                    else
                    {
                        ratio += 0.333f * Mathf.Clamp01(milestones[3].currentProgress);
                    }
                }
                else
                {
                    ratio += 0.333f * Mathf.Clamp01(milestones[2].currentProgress);
                }
            }
            else
            {
                ratio += 0.283f * Mathf.Clamp01(milestones[1].currentProgress);
            }
        }
        else
        {
            ratio = 0.05f * Mathf.Clamp01(milestones[0].currentProgress);
        }
        return Mathf.Clamp01(ratio);
    }

    /// <summary>
    /// Nhận thưởng cho 1 trong 4 cột mốc hệ sinh thái
    /// </summary>
    public bool ClaimMilestone(int index, out string rewardInfo)
    {
        rewardInfo = string.Empty;
        if (!CanGrantRewards())
        {
            rewardInfo = "Không thể nhận thưởng lúc này.";
            return false;
        }
        EvaluateMilestones();

        if (index < 0 || index >= milestones.Count)
        {
            rewardInfo = "Milestone not found.";
            return false;
        }

        var m = milestones[index];
        if (m.isClaimed)
        {
            rewardInfo = "This milestone has already been claimed!";
            return false;
        }

        if (!m.isCompleted)
        {
            rewardInfo = "Milestone requirements not completed!";
            return false;
        }

        // Ghi id đã nhận vào bản lưu tài khoản; Coins và Harmony bên dưới cùng vào bản lưu đó,
        // rồi SaveNow ghi cả ba trong một lần (không có lúc đã cộng thưởng mà chưa đánh dấu đã nhận)
        m.isClaimed = true;
        EconomySaveData progress = SavedProgress;
        if (progress != null && !progress.claimedMilestoneIds.Contains(m.id))
            progress.claimedMilestoneIds.Add(m.id);

        // 1. Thưởng Coins
        if (m.rewardCoins > 0 && CurrencyWallet.Instance != null)
        {
            CurrencyWallet.Instance.Add(m.rewardCoins, CoinReason.Milestone);
        }

        // 2. Thưởng Harmony
        if (m.rewardHarmony > 0)
        {
            AddHarmony(m.rewardHarmony);
        }

        // 3. Cấp thẻ bài / Quà tặng thưởng vào tay người chơi (nếu có CardDeskController)
        CardData milestoneGacha = TryGrantMilestoneCardReward(index);

        SaveProgressNow();

        // 4. Gem: server cộng (mỗi cột mốc một lần cho tài khoản), gửi lại khi mất mạng
        if (m.rewardGems > 0) GemWallet.SyncAchievementRewards();

        string gachaNote = milestoneGacha != null ? $" & Gacha Card ({milestoneGacha.cardName})" : "";
        rewardInfo = $"+{m.rewardCoins} Coins & +{m.rewardHarmony} Harmony" +
            (m.rewardGems > 0 ? $" & +{m.rewardGems} Gem" : "") +
            (string.IsNullOrEmpty(m.rewardBonusInfo) ? gachaNote : $" & {m.rewardBonusInfo}{gachaNote}") + "!";
        OnMilestonesChanged?.Invoke();
        OnAchievementsUpdated?.Invoke();
        return true;
    }

    private CardData TryGrantMilestoneCardReward(int index)
    {
        if (CardDeskController.Instance == null) return null;

        int slot = index % 4;
        string chapterIsland = string.IsNullOrEmpty(milestones[index].islandId) ? "starter" : milestones[index].islandId;

        if (slot == 1 && HabitatRuntimeManager.TryGetActive(out var habitats))
        {
            var island = ResolveHabitatIsland(chapterIsland);
            foreach (var habitat in habitats.Catalog.habitats)
                if (habitat != null && habitat.island == island && habitat.natureCard != null)
                {
                    CardDeskController.Instance.AddCardsWithoutSaving(habitat.natureCard, 1);
                    OnNatureCardRewarded?.Invoke(habitat.natureCard);
                    break;
                }
            return TryGrantNonDuplicateGachaCreatureCard(chapterIsland, epicOrLegendOnly: false);
        }

        if (slot == 3)
        {
            return TryGrantNonDuplicateGachaCreatureCard(chapterIsland, epicOrLegendOnly: false);
        }

        return null;
    }

    private void EvaluateIsland19HexCapstones()
    {
        var islands = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
        if (islands == null || islands.Catalog == null || islands.Catalog.islands == null) return;
        var worldGen = FindAnyObjectByType<HexWorldGenerator>();
        if (worldGen == null || worldGen.MapTiles == null) return;

        foreach (var def in islands.Catalog.islands)
        {
            if (def == null || string.IsNullOrEmpty(def.id) || !islands.IsUnlocked(def.id)) continue;

            // Đếm số cụm đã mở trong Vòng 1 (1 cụm trung tâm + 6 cụm kề = 7 cụm = 133 hex).
            // Đổi từ kiểm tra toàn bộ boundary.LandHexes (703–1,159 hex) sang đúng 7 cụm Vòng 1 để Capstone khả thi (~40–60 phút/đảo).
            int clustersPlaced = 0;
            if (worldGen.MapTiles.ContainsKey(def.center)) clustersPlaced++;
            var offsets = HexPlacementController.GetSuperHexOffsets(def.clusterRadius);
            if (offsets != null)
            {
                for (int i = 0; i < offsets.Length; i++)
                {
                    if (worldGen.MapTiles.ContainsKey(def.center + offsets[i]))
                        clustersPlaced++;
                }
            }
            if (clustersPlaced > 0)
            {
                UpdateObservedGoal(def.id, "ACH_CAPSTONE_19HEX", clustersPlaced);
            }
        }
    }

    /// <summary>
    /// Thưởng 1 thẻ sinh vật Gacha không trùng:
    /// - epicOrLegendOnly = false: chỉ ra Basic Common chưa từng sở hữu theo đảo đã mở.
    /// - epicOrLegendOnly = true: chỉ ra Epic / Legendary chưa từng sở hữu (dùng cho Capstone hoàn thiện 19-hex đảo).
    /// </summary>
    private CardData TryGrantNonDuplicateGachaCreatureCard(string preferredIslandId = null, bool epicOrLegendOnly = false)
    {
        if (CardDeskController.Instance == null) return null;

        var islands = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
        var saveSystem = EconomySaveSystem.Instance;
        var byId = new Dictionary<string, CardData>(StringComparer.OrdinalIgnoreCase);

        void Collect(IEnumerable<CardData> source)
        {
            if (source == null) return;
            HabitatRuntimeManager.TryGetActive(out var habMgr);
            var registry = habMgr != null && habMgr.Catalog != null ? habMgr.Catalog.speciesRegistry : null;
            foreach (var c in source)
            {
                if (c == null || c.cardType != CardType.Creature) continue;
                string id = c.EffectiveCardId;
                if (string.IsNullOrEmpty(id) || byId.ContainsKey(id)) continue;
                if (string.Equals(id, "cow_1", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(id, "creature_fox", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(id, "creature_craggle", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (c.animalSpeciesData == null) continue;
                if (registry != null && !registry.TryGetActiveBySpeciesId(c.animalSpeciesData.speciesID, out _)) continue;
                string isl = string.IsNullOrEmpty(c.islandId) ? "starter" : c.islandId;
                if (isl != "starter" && (islands == null || !islands.IsUnlocked(isl))) continue;
                byId[id] = c;
            }
        }

        if (CardCatalog.Instance != null) Collect(CardCatalog.Instance.AllCards);
        Collect(Resources.LoadAll<CardData>(""));

        if (byId.Count == 0) return null;

        var unownedTarget = new List<CardData>();
        var fallbackTarget = new List<CardData>();

        foreach (var kvp in byId)
        {
            CardData card = kvp.Value;
            string id = kvp.Key;
            bool isEpicOrLegend = card.rarity == CardRarity.Epic || card.rarity == CardRarity.Legend;
            bool isBasicCommon = card.rarity == CardRarity.Common && !BreedingManager.IsNewHybridKey(id);

            if (epicOrLegendOnly ? !isEpicOrLegend : !isBasicCommon)
                continue;

            bool discovered = saveSystem != null && saveSystem.IsCreatureDiscovered(id);
            bool held = CardDeskController.Instance.GetHeldCount(id) > 0;

            // Keep achievement-exclusive creatures (e.g., Auroradon & Cresselune) gated behind their dedicated achievements until first unlocked.
            bool isAchievementExclusive = achievements.Exists(a =>
                a != null && !string.IsNullOrEmpty(a.rewardSpecificCardId) &&
                string.Equals(a.rewardSpecificCardId, id, StringComparison.OrdinalIgnoreCase));
            if (isAchievementExclusive && !discovered && !held)
                continue;

            fallbackTarget.Add(card);
            if (!discovered && !held)
            {
                unownedTarget.Add(card);
            }
        }

        CardData chosen = unownedTarget.Count > 0
            ? PickPreferredIslandCard(unownedTarget, preferredIslandId)
            : PickPreferredIslandCard(fallbackTarget, preferredIslandId);

        if (chosen == null) return null;
        CardDeskController.Instance.AddCardsWithoutSaving(chosen, 1);
        OnGachaCardRewarded?.Invoke(chosen);
        Debug.Log($"[LumiWorld Gacha] Thưởng thẻ ({(epicOrLegendOnly ? "Capstone Epic/Legend" : "Basic Common")}): {chosen.cardName} ({chosen.EffectiveCardId})");
        return chosen;
    }

    private static CardData PickPreferredIslandCard(List<CardData> pool, string preferredIslandId)
    {
        if (pool == null || pool.Count == 0) return null;
        if (!string.IsNullOrEmpty(preferredIslandId))
        {
            var matching = pool.FindAll(c =>
                string.Equals(string.IsNullOrEmpty(c.islandId) ? "starter" : c.islandId, preferredIslandId, StringComparison.OrdinalIgnoreCase));
            if (matching.Count > 0)
                return matching[UnityEngine.Random.Range(0, matching.Count)];
        }
        return pool[UnityEngine.Random.Range(0, pool.Count)];
    }

    // Ghi bản lưu kinh tế ngay sau khi trao thưởng (id đã nhận, Coins, Harmony cùng một lần ghi)
    private static void SaveProgressNow()
    {
        EconomySaveSystem saveSystem = EconomySaveSystem.Instance;
        if (saveSystem == null) return;
        saveSystem.MarkDirty();
        if (!saveSystem.SaveNow())
            Debug.LogWarning("[LumiWorld Save] Chưa ghi được phần thưởng thành tựu; sẽ thử lại ở lần lưu kế tiếp.");
    }

    /// <summary>
    /// Cộng điểm Harmony cột mốc vĩnh viễn
    /// </summary>
    public void AddHarmony(int amount)
    {
        if (amount <= 0 || !CanGrantRewards()) return;
        totalHarmony += amount;

        EconomySaveData progress = SavedProgress;
        if (progress != null)
        {
            progress.totalHarmony = totalHarmony;
            progress.harmonyInitialized = true;
            EconomySaveSystem.Instance.MarkDirty();
        }

        // Harmony chưa dùng cho việc gì khác: cộng thẳng vào điểm đảo (điểm ngoài thẻ, được lưu cùng đảo),
        // nên nhận thành tựu cũng giúp đạt mốc thưởng thẻ của ScoreManager.
        if (ScoreManager.Instance != null)
            ScoreManager.Instance.AddBonusScore(amount);
        else
            Debug.LogWarning($"[LumiWorld Achievement] Không có ScoreManager trong scene, +{amount} điểm Harmony chưa được cộng vào điểm đảo.");

        OnHarmonyChanged?.Invoke(totalHarmony, nextIslandThreshold);
        OnAchievementsUpdated?.Invoke();
    }

    /// <summary>
    /// Cập nhật tiến độ của một thành tựu
    /// </summary>
    public void ReportProgress(string achievementId, int progressToAdd = 1, string islandId = "starter")
    {
        if (!CanGrantRewards() || progressToAdd <= 0) return;
        InitializeIslandChapters();
        var goal = achievements.Find(a => a.id.Equals(GoalKey(islandId, achievementId), StringComparison.OrdinalIgnoreCase));
        if (goal != null && !goal.isClaimed)
        {
            goal.currentCount = Mathf.Min(goal.targetCount, goal.currentCount + progressToAdd);
            PersistGoal(goal);
            OnAchievementsUpdated?.Invoke();
        }
    }

    public void ReportHarvest(ResourceCollectionReceipt receipt)
    {
        if (receipt == null || !HabitatRuntimeManager.TryGetActive(out var manager)) return;
        // Each transferred resource buffer is a batch. Empty/full/rejected transfers earn nothing.
        foreach (var item in receipt.Items)
        {
            if (item.Transferred <= 0) continue;
            var resource = manager.Catalog.FindResource(item.ResourceId);
            if (resource == null) continue;
            var island = HabitatDataRules.GetIsland(resource.affinity);
            if (island == HabitatIsland.Starter || island == HabitatIsland.Wet || island == HabitatIsland.Arid || island == HabitatIsland.Frost || island == HabitatIsland.Solumbra)
                ReportProgress("ACH_HARVEST_10", 1, ResolveChapterId(island));
        }
    }

    public void ReportConnection(PlacedCard creature)
    {
        if (creature == null || creature.cardData == null) return;
        ReportProgress("ACH_CONNECTION_DANCE", 1, creature.cardData.islandId);
    }

    /// <summary>
    /// Nhận thưởng thành tựu (Claim Reward).
    /// Ghi nhận Claim ID duy nhất 1 lần để chống nhận lặp theo GDD!
    /// </summary>
    public bool ClaimAchievement(string achievementId, out string rewardInfo)
    {
        rewardInfo = string.Empty;
        if (!CanGrantRewards())
        {
            rewardInfo = "Không thể nhận thưởng lúc này.";
            return false;
        }

        EvaluateMilestones();
        var goal = achievements.Find(a => a.id.Equals(achievementId, StringComparison.OrdinalIgnoreCase));
        if (goal == null)
        {
            rewardInfo = "Achievement not found.";
            return false;
        }

        if (goal.isClaimed || claimedIds.Contains(goal.id))
        {
            rewardInfo = "This achievement has already been claimed!";
            return false;
        }

        if (!goal.IsCompleted)
        {
            rewardInfo = "Achievement requirements not met!";
            return false;
        }

        // 1. Đánh dấu đã nhận vĩnh viễn
        goal.isClaimed = true;
        claimedIds.Add(goal.id);
        EconomySaveData progress = SavedProgress;
        if (progress != null && !progress.claimedAchievementIds.Contains(goal.id))
            progress.claimedAchievementIds.Add(goal.id);

        // 2. Trao thưởng Coins
        if (goal.rewardCoins > 0 && CurrencyWallet.Instance != null)
        {
            CurrencyWallet.Instance.Add(goal.rewardCoins, CoinReason.Milestone);
        }

        // 3. Trao điểm Harmony vĩnh viễn
        if (goal.harmonyPoints > 0)
        {
            AddHarmony(goal.harmonyPoints);
        }

        // 4. Thưởng thẻ bài: ưu tiên thẻ chỉ định (ví dụ Epic Auroradon/Cresselune), sau đó tới Gacha không trùng
        CardData gachaCard = !string.IsNullOrEmpty(goal.rewardSpecificCardId)
            ? TryGrantSpecificRewardCard(goal.rewardSpecificCardId)
            : (goal.rewardEpicOrLegendGacha
                ? TryGrantNonDuplicateGachaCreatureCard(goal.islandId, epicOrLegendOnly: true)
                : (goal.rewardGachaCard
                    ? TryGrantNonDuplicateGachaCreatureCard(goal.islandId, epicOrLegendOnly: false)
                    : null));

        SaveProgressNow();

        // 5. Gem: server cộng (mỗi thành tựu một lần); mất mạng thì GemWallet gửi lại sau
        if (goal.rewardGems > 0) GemWallet.SyncAchievementRewards();

        string gachaText = gachaCard != null
            ? (!string.IsNullOrEmpty(goal.rewardSpecificCardId) ? $", +1 {gachaCard.cardName} (Epic)" : $", +1 Gacha ({gachaCard.cardName})")
            : "";
        rewardInfo = goal.rewardGems > 0
            ? $"+{goal.rewardCoins} Coins, +{goal.harmonyPoints} Harmony & +{goal.rewardGems} Gem{gachaText}!"
            : $"+{goal.rewardCoins} Coins & +{goal.harmonyPoints} Harmony{gachaText}!";
        OnAchievementsUpdated?.Invoke();
        return true;
    }

    private CardData TryGrantSpecificRewardCard(string targetCardId)
    {
        if (string.IsNullOrEmpty(targetCardId) || CardDeskController.Instance == null) return null;

        CardData found = null;
        if (CardCatalog.Instance != null && CardCatalog.Instance.AllCards != null)
        {
            foreach (var c in CardCatalog.Instance.AllCards)
            {
                if (c != null && string.Equals(c.EffectiveCardId, targetCardId, StringComparison.OrdinalIgnoreCase))
                {
                    found = c;
                    break;
                }
            }
        }
        if (found == null)
        {
            foreach (var c in Resources.LoadAll<CardData>(""))
            {
                if (c != null && string.Equals(c.EffectiveCardId, targetCardId, StringComparison.OrdinalIgnoreCase))
                {
                    found = c;
                    break;
                }
            }
        }
        if (found == null)
        {
            Debug.LogWarning($"[LumiWorld Achievement] Could not find specific reward CardData '{targetCardId}'.");
            return null;
        }

        CardDeskController.Instance.AddCardsWithoutSaving(found, 1);
        if (found.cardType == CardType.Creature)
            EconomySaveSystem.Instance?.MarkCreatureDiscovered(found.EffectiveCardId);
        OnGachaCardRewarded?.Invoke(found);
        Debug.Log($"[LumiWorld Achievement] Granted specific reward card '{found.cardName}' ({found.EffectiveCardId}) and unlocked Shop discovery.");
        return found;
    }
}
