using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Bậc độ khó cho Wild Alpha và Minigame thu phục (1..5).
/// Tách biệt hoàn toàn với Quality Rank (1★–5★) và Rarity (CardRarity) của thú nuôi.
/// </summary>
public enum AnimalDifficulty
{
    [InspectorName("Tier 1 - Easy")]
    Easy = 1,

    [InspectorName("Tier 2 - Normal")]
    Normal = 2,

    [InspectorName("Tier 3 - Hard")]
    Hard = 3,

    [InspectorName("Tier 4 - Expert")]
    Expert = 4,

    [InspectorName("Tier 5 - Master")]
    Master = 5
}

/// <summary>
/// Cấu hình trọng số độ khó của Thú Đầu Đàn (Alpha Leader) theo từng Mốc Tiến Trình (Milestone)
/// </summary>
[Serializable]
public class MilestoneRankWeight
{
    [Tooltip("Mốc Milestone tối thiểu để áp dụng cấu hình này (0 = tân thủ, 1 = sau mốc đầu tiên, v.v.)")]
    public int minMilestoneIndex = 0;

    [Range(0, 100)] public float weight1Star = 70f;
    [Range(0, 100)] public float weight2Star = 25f;
    [Range(0, 100)] public float weight3Star = 5f;
    [Range(0, 100)] public float weight4Star = 0f;
    [Range(0, 100)] public float weight5Star = 0f;
}

/// <summary>
/// Ánh xạ một loại Vùng Đất / Biome sang danh sách các loài sinh vật tương thích có thể xuất hiện
/// </summary>
[Serializable]
public class BiomeSpeciesMapping
{
    [Tooltip("Lá bài Địa hình (ví dụ: Leafwood, Bloomfield, Windheath)")]
    public CardData terrainCard;

    [Tooltip("Danh sách các Thẻ Linh Thú (CreatureCard) tương thích có thể xuất hiện ở địa hình này")]
    public List<CardData> compatibleCreatures = new List<CardData>();
}

/// <summary>
/// Cấu hình dữ liệu tập trung cho Hệ thống Thú Hoang Quậy Phá (Wild Pack Incident System)
/// </summary>
[CreateAssetMenu(fileName = "WildIncidentConfig", menuName = "LumiWorld/Ecosystem/Wild Incident Config")]
public class WildIncidentConfig : ScriptableObject
{
    [Header("1. Tiến trình & Kích hoạt (Progression Gatekeeper)")]
    [Tooltip("Mốc Milestone tối thiểu để tính năng thú hoang bắt đầu hoạt động (0 = tự động kích hoạt khi có Cụm 3 ô)")]
    public int requiredUnlockMilestone = 0;

    [Tooltip("Thời gian chờ tối thiểu (giây) giữa các đợt thú hoang (Mặc định: 180s = 3 phút)")]
    public float minIncidentIntervalSeconds = 180f;

    [Tooltip("Thời gian chờ tối đa (giây) giữa các đợt thú hoang (Mặc định: 300s = 5 phút)")]
    public float maxIncidentIntervalSeconds = 300f;

    [Tooltip("Chu kỳ danh nghĩa (dùng cho hiển thị hoặc fallback)")]
    public float incidentIntervalSeconds = 240f;

    [Tooltip("Số lượng sự cố đàn thú tối đa có thể đồng thời hoạt động trên bản đồ")]
    public int maxConcurrentIncidents = 1;

    /// <summary>
    /// Lấy khoảng thời gian chu kỳ ngẫu nhiên cân bằng: không quá nhanh (>= 3 phút) cũng không quá lâu (<= 5 phút).
    /// </summary>
    public float GetRandomInterval()
    {
        float min = minIncidentIntervalSeconds > 0 ? minIncidentIntervalSeconds : 180f;
        float max = maxIncidentIntervalSeconds >= min ? maxIncidentIntervalSeconds : min + 60f;
        return UnityEngine.Random.Range(min, max);
    }

    [Header("2. Quy tắc Cụm Biome 3 - 6 - 9 (Cluster Eligibility)")]
    [Tooltip("Kích thước cụm tối thiểu (số ô hex) để một cụm có thể trở thành Cụm Đầu Não (mặc định mốc 3 ô)")]
    public int minClusterSizeToHost = 3;

    [Header("3. Ảnh hưởng xấu (Obstacle Debuffs)")]
    [Tooltip("Hệ số tốc độ chu kỳ sản xuất cho Cụm Vệ Tinh bị Minion quấy phá (0.7f = giảm 30% tốc độ)")]
    [Range(0.1f, 1.0f)]
    public float satelliteSpeedDebuff = 0.7f;

    [Header("4. Bảng trọng số Rank theo Tiến trình (Progression Gating)")]
    public List<MilestoneRankWeight> milestoneRankWeights = new List<MilestoneRankWeight>
    {
        // Milestone 0 (Mới chơi): 100% ra 1★
        new MilestoneRankWeight { minMilestoneIndex = 0, weight1Star = 100f, weight2Star = 0f, weight3Star = 0f, weight4Star = 0f, weight5Star = 0f },
        // Milestone 1: 75% ra 1★, 25% ra 2★
        new MilestoneRankWeight { minMilestoneIndex = 1, weight1Star = 75f, weight2Star = 25f, weight3Star = 0f, weight4Star = 0f, weight5Star = 0f },
        // Milestone 2: 50% ra 1★, 35% ra 2★, 15% ra 3★
        new MilestoneRankWeight { minMilestoneIndex = 2, weight1Star = 50f, weight2Star = 35f, weight3Star = 15f, weight4Star = 0f, weight5Star = 0f },
        // Milestone 3+: 20% ra 1★, 40% ra 2★, 30% ra 3★, 10% ra 4★
        new MilestoneRankWeight { minMilestoneIndex = 3, weight1Star = 20f, weight2Star = 40f, weight3Star = 30f, weight4Star = 10f, weight5Star = 0f }
    };

    [Header("5. Bể loài tương thích theo từng Biome (Cluster-First Mapping)")]
    public List<BiomeSpeciesMapping> biomeSpeciesMappings = new List<BiomeSpeciesMapping>();

    /// <summary>
    /// Tính toán độ khó của Thú Đầu Đàn (Alpha Leader) dựa trên Tiến trình người chơi
    /// </summary>
    public AnimalDifficulty RollAlphaRank(int playerMilestoneIndex)
    {
        MilestoneRankWeight selectedWeight = null;
        // Tìm cấu hình phù hợp với milestone cao nhất mà người chơi đã đạt được
        foreach (var w in milestoneRankWeights)
        {
            if (w != null && playerMilestoneIndex >= w.minMilestoneIndex)
            {
                if (selectedWeight == null || w.minMilestoneIndex > selectedWeight.minMilestoneIndex)
                {
                    selectedWeight = w;
                }
            }
        }

        if (selectedWeight == null) return AnimalDifficulty.Easy;

        float totalWeight = selectedWeight.weight1Star + selectedWeight.weight2Star +
                            selectedWeight.weight3Star + selectedWeight.weight4Star + selectedWeight.weight5Star;
        if (totalWeight <= 0f) return AnimalDifficulty.Easy;

        float roll = Random.Range(0f, totalWeight);
        if (roll < selectedWeight.weight1Star) return AnimalDifficulty.Easy;
        roll -= selectedWeight.weight1Star;

        if (roll < selectedWeight.weight2Star) return AnimalDifficulty.Normal;
        roll -= selectedWeight.weight2Star;

        if (roll < selectedWeight.weight3Star) return AnimalDifficulty.Hard;
        roll -= selectedWeight.weight3Star;

        if (roll < selectedWeight.weight4Star) return AnimalDifficulty.Expert;
        return AnimalDifficulty.Master;
    }

    /// <summary>
    /// Lấy ngẫu nhiên Thẻ Linh Thú tương thích với Vùng Đất / Biome đã chọn (lọc theo SpeciesMappingRegistry để đảm bảo đặt được sau khi thuần hóa)
    /// </summary>
    public CardData GetCompatibleCreature(CardData terrainCard = null, string biomeKeyword = null)
    {
        var registry = LumiWorld.Acs.HabitatRuntimeManager.TryGetActive(out var hm) && hm.Catalog != null
            ? hm.Catalog.speciesRegistry
            : null;
        var affinity = ResolveBiomeAffinity(terrainCard, biomeKeyword);

        if (biomeSpeciesMappings != null)
        {
            // 1. Khớp chính xác theo CardData
            CardData picked = PickPlaceableFromMapping(FindMappingByTerrain(terrainCard), affinity, registry);
            if (picked != null) return picked;

            // 2. Khớp theo tên hoặc từ khóa Biome (ví dụ "Leafwood", "Bloomfield", "Windheath")
            picked = PickPlaceableFromMapping(FindMappingByKeyword(biomeKeyword), affinity, registry);
            if (picked != null) return picked;
        }

        // 3. Fallback theo SpeciesMappingRegistry của biome (ưu tiên Primary trước)
        if (registry != null && affinity != LumiWorld.Acs.BiomeAffinity.None && registry.entries != null)
        {
            var primaryPool = new List<CardData>();
            var secondaryPool = new List<CardData>();
            foreach (var entry in registry.entries)
            {
                if (entry == null || !entry.IsActive || entry.creatureCard == null) continue;
                var role = entry.GetRole(affinity);
                if (role == LumiWorld.Acs.AffinityRole.Primary) primaryPool.Add(entry.creatureCard);
                else if (role == LumiWorld.Acs.AffinityRole.Secondary) secondaryPool.Add(entry.creatureCard);
            }
            if (primaryPool.Count > 0) return primaryPool[Random.Range(0, primaryPool.Count)];
            if (secondaryPool.Count > 0) return secondaryPool[Random.Range(0, secondaryPool.Count)];
        }

        // 4. Fallback an toàn cuối cùng từ config
        if (biomeSpeciesMappings != null)
        {
            foreach (var mapping in biomeSpeciesMappings)
            {
                if (mapping != null && mapping.compatibleCreatures != null && mapping.compatibleCreatures.Count > 0)
                {
                    return mapping.compatibleCreatures[Random.Range(0, mapping.compatibleCreatures.Count)];
                }
            }
        }

        return null;
    }

    private BiomeSpeciesMapping FindMappingByTerrain(CardData terrainCard)
    {
        if (terrainCard == null || biomeSpeciesMappings == null) return null;
        foreach (var mapping in biomeSpeciesMappings)
        {
            if (mapping != null && mapping.terrainCard == terrainCard) return mapping;
        }
        return null;
    }

    private BiomeSpeciesMapping FindMappingByKeyword(string biomeKeyword)
    {
        if (string.IsNullOrEmpty(biomeKeyword) || biomeSpeciesMappings == null) return null;
        foreach (var mapping in biomeSpeciesMappings)
        {
            if (mapping != null && mapping.terrainCard != null &&
                (mapping.terrainCard.cardName.IndexOf(biomeKeyword, StringComparison.OrdinalIgnoreCase) >= 0 ||
                 mapping.terrainCard.cardID.IndexOf(biomeKeyword, StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return mapping;
            }
        }
        return null;
    }

    private static CardData PickPlaceableFromMapping(
        BiomeSpeciesMapping mapping,
        LumiWorld.Acs.BiomeAffinity affinity,
        LumiWorld.Acs.SpeciesMappingRegistry registry)
    {
        if (mapping == null || mapping.compatibleCreatures == null || mapping.compatibleCreatures.Count == 0)
            return null;

        var valid = new List<CardData>(mapping.compatibleCreatures.Count);
        foreach (var card in mapping.compatibleCreatures)
        {
            if (card == null || card.animalSpeciesData == null) continue;
            if (registry != null && affinity != LumiWorld.Acs.BiomeAffinity.None)
            {
                if (!registry.TryGetActiveBySpeciesId(card.animalSpeciesData.speciesID, out var entry) ||
                    entry.GetRole(affinity) == LumiWorld.Acs.AffinityRole.None)
                {
                    continue;
                }
            }
            valid.Add(card);
        }

        return valid.Count > 0 ? valid[Random.Range(0, valid.Count)] : null;
    }

    private static LumiWorld.Acs.BiomeAffinity ResolveBiomeAffinity(CardData terrainCard, string biomeKeyword)
    {
        string key = biomeKeyword;
        if (string.IsNullOrEmpty(key) && terrainCard != null)
        {
            key = string.IsNullOrEmpty(terrainCard.cardID) ? terrainCard.cardName : terrainCard.cardID;
        }
        if (string.IsNullOrEmpty(key)) return LumiWorld.Acs.BiomeAffinity.None;

        foreach (LumiWorld.Acs.BiomeAffinity val in Enum.GetValues(typeof(LumiWorld.Acs.BiomeAffinity)))
        {
            if (val != LumiWorld.Acs.BiomeAffinity.None &&
                key.IndexOf(val.ToString(), StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return val;
            }
        }
        return LumiWorld.Acs.BiomeAffinity.None;
    }

    /// <summary>
    /// Tính toán số lượng thú con (Minions) tản sang các cụm lân cận dựa trên mốc 3 - 6 - 9
    /// </summary>
    public int CalculateMinionCount(int hostClusterHexCount)
    {
        if (hostClusterHexCount < 3) return 0;

        // Cụm 3 - 5 ô: 1 thú con
        if (hostClusterHexCount < 6) return 1;

        // Cụm 6 - 8 ô: Random 1 đến 2 thú con
        if (hostClusterHexCount < 9) return Random.Range(1, 3);

        // Cụm 9+ ô: Random 2 đến 3 thú con
        return Random.Range(2, 4);
    }
}
