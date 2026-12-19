using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class ScoreRewardMilestone
{
    [Min(0)] public int scoreThreshold;
    public List<CardData> rewardCards = new();

    [Tooltip("Đạt mốc này có được thưởng thêm 1 lượt nhấn Create để mở rộng đất vào map không?")]
    public bool grantLandExpansion = true;
}

public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance;

    public event Action<int> OnScoreChanged;
    public event Action<ScoreRewardMilestone> OnMilestoneReached;
    public event Action<int, List<CardData>> OnEndlessRewardGranted;

    [Header("Current Score")]
    [SerializeField] private int currentScore = 0;


    private int scorePerReward = 10;
    private CardData rewardCardData;

    [Header("Milestone Rewards")]
    [Tooltip("Each milestone is granted once. The legacy Card Reward fields are used only when this list is empty.")]
    [SerializeField] private List<ScoreRewardMilestone> rewardMilestones = new();

    [Header("Endless / Repeatable Rewards")]
    [Tooltip("Khi vượt qua mốc điểm cao nhất trong danh sách, cứ sau mỗi bao nhiêu điểm sẽ tự động thưởng thêm 1 đợt bài?")]
    [SerializeField] private int endlessInterval = 45;

    [Tooltip("Thẻ Rain dùng để cấp định kỳ trong chế độ Endless")]
    [SerializeField] private CardData endlessRainCard;

    [Tooltip("Bể thẻ bài địa hình và sinh vật dùng để bốc ngẫu nhiên khi đạt mốc Endless")]
    [SerializeField] private List<CardData> endlessRewardPool = new();

    public int CurrentScore => currentScore;
    public int GrantedMilestoneCount => grantedMilestoneIndices.Count;

    private int nextRewardScore;
    private int nextEndlessThreshold = -1;
    private readonly HashSet<int> grantedMilestoneIndices = new();

    // Điểm không đến từ thẻ đã đặt (combo thú). Tổng điểm = điểm thẻ + bonusScore; lưu trong world_<id>.json
    private int bonusScore;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        currentScore = 0;
        grantedMilestoneIndices.Clear();
        nextEndlessThreshold = -1;

        nextRewardScore =
            scorePerReward;

        if (endlessInterval < 40)
        {
            endlessInterval = 45;
        }

        // Chỉ giữ lại thẻ thường / Basic Creature (Common, không phải Hybrid) trong các mốc thưởng Harmony
        FilterOutCreatureCards();
    }

    private void OnValidate()
    {
        FilterOutCreatureCards();
    }

    private static bool IsLegacyExcludedCreatureId(string cardId)
    {
        if (string.IsNullOrEmpty(cardId)) return false;
        return string.Equals(cardId, "cow_1", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(cardId, "creature_fox", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(cardId, "creature_craggle", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsAllowedHarmonyRewardCard(CardData card)
    {
        if (card == null) return false;
        if (card.cardType != CardType.Creature) return true;
        string id = card.EffectiveCardId;
        if (IsLegacyExcludedCreatureId(id)) return false;
        return card.rarity == CardRarity.Common && !BreedingManager.IsNewHybridKey(id);
    }

    /// <summary>
    /// Loại bỏ các thẻ thú Hybrid / Epic / Legend khỏi mốc thưởng Harmony; chỉ cho phép thẻ Basic Creature (Common) và thẻ địa hình/hỗ trợ.
    /// </summary>
    public void FilterOutCreatureCards()
    {
        if (rewardMilestones != null)
        {
            foreach (var m in rewardMilestones)
            {
                if (m != null && m.rewardCards != null)
                {
                    m.rewardCards.RemoveAll(c => !IsAllowedHarmonyRewardCard(c));
                }
            }
        }

        if (endlessRewardPool != null)
        {
            endlessRewardPool.RemoveAll(c => !IsAllowedHarmonyRewardCard(c));
        }
    }

    // =========================================
    // SET SCORE
    // =========================================

    public void SetScore(int newScore)
    {
        // Đảo đang xem của người khác không được cộng điểm hay mốc
        if (WorldLaunch.IsVisit) return;

        currentScore =
            Mathf.Max(0, newScore);

        UpdateUI();

        int grantedBefore = grantedMilestoneIndices.Count;
        int endlessBefore = nextEndlessThreshold;
        int rewardBefore = nextRewardScore;

        CheckCardReward();

        // Vừa trao thưởng mốc: ghi đảo để mốc đó không được trao lại sau khi mở lại game
        if (grantedMilestoneIndices.Count != grantedBefore || nextEndlessThreshold != endlessBefore || nextRewardScore != rewardBefore)
            WorldSaveSystem.MarkDirty();

        // Bảng xếp hạng Harmony đọc từ bản lưu kinh tế: giữ nó bằng đúng điểm đảo.
        if (AchievementManager.HasInstance) AchievementManager.Instance.SyncHarmonyFromIslandScore(currentScore);

        OnScoreChanged?.Invoke(currentScore);
    }

    /// <summary>Đặt điểm theo tổng điểm thẻ đang có trên đảo, giữ nguyên điểm combo.</summary>
    public void SetCardScore(int cardScore)
    {
        SetScore(cardScore + bonusScore);
    }

    /// <summary>Cộng điểm ngoài thẻ (combo thú). Được giữ lại khi tính lại điểm thẻ và khi mở lại game.</summary>
    public void AddBonusScore(int points)
    {
        if (WorldLaunch.IsVisit || points == 0) return;
        bonusScore = Mathf.Max(0, bonusScore + points);
        WorldSaveSystem.MarkDirty();
        SetScore(currentScore + points);
    }

    /// <summary>Ghi điểm combo, mốc đã thưởng và mốc Endless kế tiếp vào bản lưu đảo.</summary>
    public void CaptureProgress(WorldProgressData progress)
    {
        progress.bonusScore = bonusScore;
        progress.nextEndlessThreshold = nextEndlessThreshold;
        progress.nextRewardScore = nextRewardScore;
        progress.grantedMilestoneThresholds.Clear();
        foreach (int index in grantedMilestoneIndices)
        {
            if (index >= 0 && index < rewardMilestones.Count && rewardMilestones[index] != null)
                progress.grantedMilestoneThresholds.Add(rewardMilestones[index].scoreThreshold);
        }
    }

    /// <summary>
    /// Dựng lại điểm và các mốc đã thưởng từ bản lưu, không trao thưởng và không phát sự kiện.
    /// Mốc nằm giữa điểm cũ và điểm mới (nếu có) sẽ được trao ở lần đổi điểm kế tiếp.
    /// </summary>
    public void RestoreProgress(int savedCardScore, WorldProgressData progress)
    {
        bonusScore = Mathf.Max(0, progress.bonusScore);
        currentScore = Mathf.Max(0, savedCardScore + bonusScore);

        grantedMilestoneIndices.Clear();
        for (int i = 0; i < rewardMilestones.Count; i++)
        {
            ScoreRewardMilestone milestone = rewardMilestones[i];
            if (milestone != null && progress.grantedMilestoneThresholds.Contains(milestone.scoreThreshold))
                grantedMilestoneIndices.Add(i);
        }

        nextEndlessThreshold = progress.nextEndlessThreshold;
        nextRewardScore = progress.nextRewardScore > 0
            ? progress.nextRewardScore
            : (scorePerReward > 0 ? (currentScore / scorePerReward + 1) * scorePerReward : 0);
        UpdateUI();
    }

    /// <summary>Rebuilds displayed score from saved cards without granting milestone cards a second time.</summary>
    public void RestoreScoreWithoutRewards(int savedCardScore)
    {
        currentScore = Mathf.Max(0, savedCardScore);
        grantedMilestoneIndices.Clear();
        int maxThreshold = 0;
        for (int i = 0; i < rewardMilestones.Count; i++)
        {
            ScoreRewardMilestone milestone = rewardMilestones[i];
            if (milestone == null) continue;
            maxThreshold = Mathf.Max(maxThreshold, milestone.scoreThreshold);
            if (currentScore >= milestone.scoreThreshold) grantedMilestoneIndices.Add(i);
        }
        nextRewardScore = scorePerReward > 0 ? (currentScore / scorePerReward + 1) * scorePerReward : 0;
        nextEndlessThreshold = maxThreshold > 0 && endlessInterval > 0
            ? maxThreshold + (Mathf.Max(0, currentScore - maxThreshold) / endlessInterval + 1) * endlessInterval
            : -1;
        UpdateUI();
    }

    // =========================================
    // CHECK CARD REWARD
    // =========================================

    private void CheckCardReward()
    {
        if (rewardMilestones.Count > 0)
        {
            CheckMilestoneRewards();
            return;
        }

        if (scorePerReward <= 0)
            return;

        while (currentScore >= nextRewardScore)
        {
            GiveCardReward(rewardCardData, nextRewardScore);

            nextRewardScore +=
                scorePerReward;
        }
    }

    private void CheckMilestoneRewards()
    {
        List<int> milestoneIndices = new();
        int maxThreshold = 0;

        for (int i = 0; i < rewardMilestones.Count; i++)
        {
            if (rewardMilestones[i] != null)
            {
                milestoneIndices.Add(i);
                if (rewardMilestones[i].scoreThreshold > maxThreshold)
                {
                    maxThreshold = rewardMilestones[i].scoreThreshold;
                }
            }
        }

        milestoneIndices.Sort((left, right) =>
            rewardMilestones[left].scoreThreshold.CompareTo(
                rewardMilestones[right].scoreThreshold
            )
        );

        foreach (int index in milestoneIndices)
        {
            ScoreRewardMilestone milestone = rewardMilestones[index];

            if (currentScore < milestone.scoreThreshold ||
                !grantedMilestoneIndices.Add(index))
            {
                continue;
            }

            if (milestone.rewardCards != null)
            {
                foreach (CardData rewardCard in milestone.rewardCards)
                {
                    if (IsAllowedHarmonyRewardCard(rewardCard))
                    {
                        GiveCardReward(rewardCard, milestone.scoreThreshold);
                    }
                }
            }

            // Thưởng 1 lượt mở rộng đất (nhấn Create) nếu mốc này kích hoạt
            if (milestone.grantLandExpansion && HexPlacementController.Instance != null)
            {
                HexPlacementController.Instance.AddExpansionCharge(1);
            }

            OnMilestoneReached?.Invoke(milestone);
        }

        // Kiểm tra phần thưởng Endless sau khi vượt qua mốc cao nhất
        CheckEndlessRewards(maxThreshold);
    }

    private void CheckEndlessRewards(int maxThreshold)
    {
        if (maxThreshold <= 0 || endlessInterval <= 0)
        {
            return;
        }

        if (nextEndlessThreshold < 0)
        {
            nextEndlessThreshold = maxThreshold + endlessInterval;
        }

        while (currentScore >= nextEndlessThreshold)
        {
            var granted = new List<CardData>();

            // 1. Thưởng 2 thẻ Rain để luôn có nước mở rộng đất
            if (endlessRainCard != null)
            {
                GiveCardReward(endlessRainCard, nextEndlessThreshold);
                GiveCardReward(endlessRainCard, nextEndlessThreshold);
                granted.Add(endlessRainCard);
                granted.Add(endlessRainCard);
            }

            // 2. Thưởng 1 thẻ ngẫu nhiên từ bể Endless (hợp lệ theo Harmony) + 1 Basic Creature card theo đảo đã mở
            if (endlessRewardPool != null && endlessRewardPool.Count > 0)
            {
                List<CardData> validPool = endlessRewardPool.FindAll(IsAllowedHarmonyRewardCard);
                if (validPool.Count > 0)
                {
                    CardData randomCard = validPool[UnityEngine.Random.Range(0, validPool.Count)];
                    if (randomCard != null)
                    {
                        GiveCardReward(randomCard, nextEndlessThreshold);
                        granted.Add(randomCard);
                    }
                }
            }

            CardData basicCreature = PickRandomBasicCreatureForUnlockedIslands();
            if (basicCreature != null)
            {
                GiveCardReward(basicCreature, nextEndlessThreshold);
                granted.Add(basicCreature);
            }

            // 3. Thưởng 1 lượt mở rộng đất ở chế độ Endless
            if (HexPlacementController.Instance != null)
            {
                HexPlacementController.Instance.AddExpansionCharge(1);
            }

            OnEndlessRewardGranted?.Invoke(nextEndlessThreshold, granted);
            nextEndlessThreshold += endlessInterval;
        }
    }

    private static CardData PickRandomBasicCreatureForUnlockedIslands()
    {
        var islands = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
        var basicPool = new List<CardData>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Collect(IEnumerable<CardData> source)
        {
            if (source == null) return;
            LumiWorld.Acs.HabitatRuntimeManager.TryGetActive(out var habMgr);
            var registry = habMgr != null && habMgr.Catalog != null ? habMgr.Catalog.speciesRegistry : null;
            foreach (CardData c in source)
            {
                if (c == null || c.cardType != CardType.Creature) continue;
                if (c.rarity != CardRarity.Common || BreedingManager.IsNewHybridKey(c.EffectiveCardId)) continue;
                string id = c.EffectiveCardId;
                if (string.IsNullOrEmpty(id) || !seen.Add(id)) continue;
                if (IsLegacyExcludedCreatureId(id))
                    continue;
                if (c.animalSpeciesData == null) continue;
                if (registry != null && !registry.TryGetActiveBySpeciesId(c.animalSpeciesData.speciesID, out _)) continue;
                string isl = string.IsNullOrEmpty(c.islandId) ? "starter" : c.islandId;
                if (isl != "starter" && (islands == null || !islands.IsUnlocked(isl))) continue;
                basicPool.Add(c);
            }
        }

        if (CardCatalog.Instance != null) Collect(CardCatalog.Instance.AllCards);
        Collect(Resources.LoadAll<CardData>(""));

        return basicPool.Count > 0 ? basicPool[UnityEngine.Random.Range(0, basicPool.Count)] : null;
    }

    // =========================================
    // GIVE CARD
    // =========================================

    private void GiveCardReward(CardData cardData, int rewardScore)
    {
        if (cardData == null)
        {
            Debug.LogWarning(
                "ScoreManager: Reward CardData chưa được gán!"
            );

            return;
        }

        // Chỉ phát thẻ hợp lệ theo quy tắc Harmony (chặn Hybrid/Epic/Legend và thẻ test cũ cow_1/fox/craggle cũ)
        if (!IsAllowedHarmonyRewardCard(cardData))
        {
            return;
        }

        if (CardDeskController.Instance == null)
        {
            Debug.LogWarning(
                "ScoreManager: Không tìm thấy CardDeskController!"
            );

            return;
        }

        CardDeskController.Instance.AddRewardCard(
            cardData
        );


    }

    // =========================================
    // RESET
    // =========================================

    public void ResetScore()
    {
        currentScore = 0;
        bonusScore = 0;

        nextRewardScore =
            scorePerReward;

        grantedMilestoneIndices.Clear();
        nextEndlessThreshold = -1;

        if (HexPlacementController.Instance != null)
        {
            HexPlacementController.Instance.ResetExpansionCharges();
        }

        UpdateUI();
        OnScoreChanged?.Invoke(0);
    }

    // =========================================
    // MILESTONE PROGRESS HELPER
    // =========================================

    /// <summary>
    /// Lấy tiến trình điểm số hướng tới mốc mở rộng đất (Land Expansion) kế tiếp.
    /// </summary>
    public void GetLandExpansionProgress(out int currentPointsInStep, out int targetPointsInStep, out float fillRatio, out int nextThreshold)
    {
        List<int> landThresholds = new();
        if (rewardMilestones != null)
        {
            foreach (var m in rewardMilestones)
            {
                if (m != null && m.grantLandExpansion && m.scoreThreshold > 0)
                {
                    if (!landThresholds.Contains(m.scoreThreshold))
                    {
                        landThresholds.Add(m.scoreThreshold);
                    }
                }
            }
        }

        landThresholds.Sort();

        // Nếu danh sách không có mốc nào có grantLandExpansion, fallback theo interval
        if (landThresholds.Count == 0)
        {
            int interval = Mathf.Max(10, endlessInterval > 0 ? endlessInterval : scorePerReward);
            int step = currentScore / interval;
            int prev = step * interval;
            nextThreshold = prev + interval;
            currentPointsInStep = currentScore - prev;
            targetPointsInStep = interval;
            fillRatio = Mathf.Clamp01((float)currentPointsInStep / targetPointsInStep);
            return;
        }

        int maxThreshold = landThresholds[^1];

        // Nếu đã vượt qua mốc cao nhất -> chuyển sang chế độ Endless
        if (currentScore >= maxThreshold)
        {
            int interval = Mathf.Max(10, endlessInterval);
            int stepsBeyond = (currentScore - maxThreshold) / interval;
            int prev = maxThreshold + stepsBeyond * interval;
            nextThreshold = prev + interval;
            currentPointsInStep = currentScore - prev;
            targetPointsInStep = interval;
            fillRatio = Mathf.Clamp01((float)currentPointsInStep / targetPointsInStep);
            return;
        }

        // Đang nằm giữa các mốc trong danh sách
        int prevThreshold = 0;
        nextThreshold = landThresholds[0];

        for (int i = 0; i < landThresholds.Count; i++)
        {
            if (currentScore < landThresholds[i])
            {
                nextThreshold = landThresholds[i];
                prevThreshold = (i > 0) ? landThresholds[i - 1] : 0;
                break;
            }
        }

        currentPointsInStep = Mathf.Max(0, currentScore - prevThreshold);
        targetPointsInStep = Mathf.Max(1, nextThreshold - prevThreshold);
        fillRatio = Mathf.Clamp01((float)currentPointsInStep / targetPointsInStep);
    }

    /// <summary>
    /// Lấy bộ 3 mốc mở rộng đất (Mốc vừa xong, Mốc đang nạp, Mốc tương lai) cùng tỉ lệ xanh của mốc đang nạp.
    /// </summary>
    public void GetMilestoneLeafTrio(out int completedThreshold, out int activeThreshold, out int upcomingThreshold, out float activeFillRatio)
    {
        List<int> landThresholds = new();
        if (rewardMilestones != null)
        {
            foreach (var m in rewardMilestones)
            {
                if (m != null && m.grantLandExpansion && m.scoreThreshold > 0)
                {
                    if (!landThresholds.Contains(m.scoreThreshold))
                    {
                        landThresholds.Add(m.scoreThreshold);
                    }
                }
            }
        }

        landThresholds.Sort();

        if (landThresholds.Count == 0)
        {
            int interval = Mathf.Max(10, endlessInterval > 0 ? endlessInterval : 30);
            int step = currentScore / interval;
            completedThreshold = Mathf.Max(0, (step - 1) * interval);
            activeThreshold = step * interval;
            upcomingThreshold = (step + 1) * interval;
            activeFillRatio = Mathf.Clamp01((float)(currentScore - completedThreshold) / interval);
            return;
        }

        int maxThreshold = landThresholds[^1];

        if (currentScore >= maxThreshold)
        {
            int interval = Mathf.Max(10, endlessInterval);
            int steps = (currentScore - maxThreshold) / interval;
            completedThreshold = maxThreshold + (steps - 1) * interval;
            activeThreshold = maxThreshold + steps * interval;
            upcomingThreshold = activeThreshold + interval;
            activeFillRatio = Mathf.Clamp01((float)(currentScore - completedThreshold) / interval);
            return;
        }

        // Tìm vị trí của mốc hiện tại
        int activeIdx = 0;
        for (int i = 0; i < landThresholds.Count; i++)
        {
            if (currentScore < landThresholds[i])
            {
                activeIdx = i;
                break;
            }
        }

        activeThreshold = landThresholds[activeIdx];
        completedThreshold = (activeIdx > 0) ? landThresholds[activeIdx - 1] : 0;
        upcomingThreshold = (activeIdx + 1 < landThresholds.Count)
            ? landThresholds[activeIdx + 1]
            : activeThreshold + Mathf.Max(10, endlessInterval);

        int curInStep = Mathf.Max(0, currentScore - completedThreshold);
        int targetInStep = Mathf.Max(1, activeThreshold - completedThreshold);
        activeFillRatio = Mathf.Clamp01((float)curInStep / targetInStep);
    }

    // =========================================
    // UI
    // =========================================

    private void UpdateUI()
    {
        if (ScoreUI.Instance != null)
        {
            ScoreUI.Instance.UpdateScore(
                currentScore
            );
        }
    }
}
