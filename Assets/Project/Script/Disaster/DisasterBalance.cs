using System;
using System.Collections.Generic;
using LumiWorld.Acs.Thermal;
using UnityEngine;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Quy tắc riêng cho MỘT loại thiên tai. Cho phép hệ thống linh hoạt theo từng môi trường:
    /// mỗi loại có thể chỉ tác động lên một số BiomeAffinity nhất định, bán kính lan khác nhau...
    /// </summary>
    [Serializable]
    public sealed class DisasterRule
    {
        public DisasterKind kind = DisasterKind.Obstacle;
        [Tooltip("Bỏ chọn để tắt loại disaster này khỏi spawn tự động. Bật lại được mà không cần tạo lại rule.")]
        public bool enabled = true;
        [Tooltip("Tắt tùy chọn này để Rain không chữa/xóa disaster; disaster sẽ kết thúc theo Duration Seconds.")]
        public bool rainCanCure = true;
        [Tooltip("Cho phép loại disaster này được chọn trong lịch spawn tự động theo thời gian.")]
        public bool spawnByTime = true;
        [Min(0f)] public float weight = 1f;

        [Tooltip("Bật: chỉ được spawn trên ô có affinity nằm trong affectedBiomes. Tắt: mọi môi trường.")]
        public bool restrictToBiomes;

        [Tooltip("Danh sách môi trường bị ảnh hưởng. Rỗng + restrictToBiomes = không bao giờ spawn.")]
        public List<BiomeAffinity> affectedBiomes = new List<BiomeAffinity>();

        [Tooltip("Bán kính lan tính theo số bước hex. 0 = chỉ 1 ô.")]
        [Min(0)] public int spreadRadius = 0;

        [Tooltip("Giây giữa 2 nhịp lan. <= 0 = lan ngay 1 lần rồi đứng yên.")]
        [Min(0f)] public float spreadIntervalSeconds = 0f;

        [Tooltip("Số ô bị phủ tối đa (kể cả ô gốc). Chặn bão/cháy lan vô hạn.")]
        [Min(1)] public int maxTiles = 1;

        [Tooltip("Thời lượng tồn tại (giây) nếu không được chữa.")]
        [Min(1f)] public float durationSeconds = 60f;

        [Tooltip("Số thẻ mưa cần để dập hẳn thiên tai này (theo cường độ yêu cầu ở DisasterCatalog).")]
        [Min(1)] public int rainToCure = 1;

        [Tooltip("Hệ số tốc độ khai thác khi thiên tai đang hoạt động trên ô (0 = dừng hẳn).")]
        [Range(0f, 1f)] public float harvestSpeedMultiplier = 0f;

        public bool AffectsBiome(BiomeAffinity affinity)
        {
            if (!restrictToBiomes) return true;
            if (affectedBiomes == null || affectedBiomes.Count == 0) return false;
            for (int i = 0; i < affectedBiomes.Count; i++)
                if (affectedBiomes[i] == affinity) return true;
            return false;
        }
    }

    /// <summary>
    /// Balance tổng của hệ thống thiên tai. Mọi con số "cảm giác game" nằm ở đây, không hard-code.
    ///
    /// AN TOÀN: script này chỉ chứa số liệu và luật. Nó KHÔNG đụng tới Renderer/Material,
    /// nên không thể làm hỏng asset. Việc tô màu ô nằm ở TileDisasterVisualTint.
    /// </summary>
    [CreateAssetMenu(fileName = "DisasterBalance", menuName = "LumiWorld/Disaster/Disaster Balance")]
    public sealed class DisasterBalance : ScriptableObject
    {
        [Header("Nhịp xuất hiện (phút)")]
        [Tooltip("Khoảng nghỉ ngẫu nhiên tối thiểu giữa 2 lần sinh vật cản/thiên tai.")]
        [Min(0f)] public float minSpawnIntervalMinutes = 5f;

        [Tooltip("Khoảng nghỉ ngẫu nhiên tối đa giữa 2 lần sinh vật cản/thiên tai.")]
        [Min(0f)] public float maxSpawnIntervalMinutes = 10f;

        [Tooltip("Bật/Tắt sinh thiên tai tự động. Tắt để test thủ công từ Inspector hoặc bằng phím tắt.")]
        public bool enableAutoSpawn = true;

        [Tooltip("Số thiên tai tối đa cùng tồn tại trên bản đồ.")]
        [Min(0)] public int maxConcurrentDisasters = 3;

        [Header("Vật cản (Obstacle)")]
        [Tooltip("Tỉ lệ spawn ra Vật cản so với các thiên tai khác khi cùng điều kiện.")]
        [Min(0f)] public float obstacleWeight = 3f;

        [Tooltip("Prefab hiển thị vật cản (đá, gỗ mục...). Để trống thì dùng khối debug để vẫn nhìn thấy.")]
        public GameObject obstaclePrefab;

        [Header("Hiệu ứng Particle (Khói / Lửa)")]
        [Tooltip("Prefab particle KHÓI. Dùng cho ô 'sắp cháy' (đang chờ bén lửa) và ô đang cháy. " +
                 "Để trống thì bỏ qua hiệu ứng khói (logic thiên tai vẫn chạy bình thường).")]
        public GameObject smokeParticlePrefab;

        [Tooltip("Prefab particle LỬA. Chỉ dùng khi ô đã bén lửa thật (đã cháy). " +
                 "Để trống thì bỏ qua hiệu ứng lửa.")]
        public GameObject fireParticlePrefab;
        [Tooltip("Prefab particle Cyclone. Leave empty to use only the tile warning tint.")]
        public GameObject cycloneParticlePrefab;
        [Tooltip("Optional separate rain particle prefab emitted with Cyclone.")]
        public GameObject cycloneRainParticlePrefab;
        [Tooltip("Optional lightning / electricity particle shown under the Cyclone cloud.")]
        public GameObject cycloneLightningParticlePrefab;

        [Header("Ràng buộc theo môi trường")]
        [Tooltip("Quy tắc riêng cho từng loại thiên tai. Loại không có mặt ở đây dùng mặc định an toàn.")]
        public List<DisasterRule> rules = new List<DisasterRule>();

        [Header("Bão / Lốc xoáy theo mật độ mưa")]
        [Tooltip("Số thẻ mưa dùng trong cửa sổ thời gian dưới đây sẽ sinh một cơn bão.")]
        [Min(1)] public int cycloneRainThreshold = 4;

        [Tooltip("Độ dài cửa sổ đếm mưa (giây). 4 thẻ trong 10 giây -> bão.")]
        [Min(0.1f)] public float cycloneRainWindowSeconds = 10f;

        [Tooltip("Bão có được sinh tự động khi vượt ngưỡng mưa không.")]
        public bool spawnCycloneOnRainOverdose = true;

        [Header("Starter & Wet Progression")]
        [Tooltip("Hệ số nhân trọng số Forest Fire TRƯỚC khi mở khóa Đảo 3 (Ember Dune) — giữ cháy rừng hiếm ở đầu game.")]
        [Min(0f)] public float forestFirePreIsland3WeightScale = 0.35f;

        [Tooltip("Hệ số nhân trọng số Forest Fire SAU khi mở khóa Đảo 3 (Ember Dune) — cháy rừng xuất hiện thường xuyên hơn.")]
        [Min(0f)] public float forestFirePostIsland3WeightScale = 1.75f;

        [Header("Ember Dune / Wind Sweep")]
        [Min(2)] public int sandstormWindThreshold = 4;
        [Min(1f)] public float sandstormWindWindowSeconds = 10f;

        [Header("Frostveil / Growing Ice Blocks & Thermal Warmth")]
        [Tooltip("Bật/Tắt cơ chế tự mọc Khối Băng (Growing Ice Blocks) theo thời gian chơi hợp lệ trên Frostveil.")]
        public bool enableFrostIceAutoGrowth = true;
        [Tooltip("Số lượng Khối Băng hoạt động tối đa cùng lúc trên Frostveil (Gate 5 chốt: 6).")]
        [Min(0)] public int frostIceMaxActiveBlocks = 6;
        [Tooltip("Chu kỳ tối thiểu giữa 2 lần mọc thêm Khối Băng (phút, chỉ tính thời gian chơi hợp lệ).")]
        [Min(0.1f)] public float frostIceMinGrowthMinutes = 3f;
        [Tooltip("Chu kỳ tối đa giữa 2 lần mọc thêm Khối Băng (phút, chỉ tính thời gian chơi hợp lệ).")]
        [Min(0.1f)] public float frostIceMaxGrowthMinutes = 4f;
        [Tooltip("Số Khối Băng khởi tạo trên vòng ngoài khi lần đầu mở khóa Frostveil.")]
        [Min(0)] public int frostIceInitialCount = 2;
        [Tooltip("Tỉ lệ mọc Khối Băng trên ô vòng ngoài khi mở rộng cụm đất mới trên Frostveil.")]
        [Range(0f, 1f)] public float frostIceExpansionSpawnChance = 0.45f;
        [Tooltip("Số Khối Băng tối đa sinh thêm trong mỗi lần đặt 1 cụm đất mở rộng mới.")]
        [Min(0)] public int frostIceExpansionMaxPerCluster = 2;
        [Tooltip("Bán kính tỏa hàn khí (Chill Aura) tính bằng số vòng hex xung quanh mỗi Khối Băng.")]
        [Range(1, 2)] public int frostChillAuraRadius = 1;
        [Tooltip("Hệ số tốc độ khai thác khi ô bị Hàn Khí mà chưa có lá chắn ấm (0.75 = chậm 25%).")]
        [Range(0.25f, 1f)] public float frostChillHarvestMultiplier = 0.75f;
        [Tooltip("Tốc độ tích lũy phơi lạnh mỗi giây chơi hợp lệ trên mỗi nguồn Khối Băng kế cận.")]
        [Min(0.1f)] public float frostChillExposureRatePerSource = 1f;
        [Tooltip("Giới hạn tốc độ tích lũy phơi lạnh tối đa khi nhiều Khối Băng chồng vùng.")]
        [Min(0.1f)] public float frostChillMaxExposureRate = 2f;
        [Tooltip("Tốc độ tan phơi lạnh mỗi giây khi không còn Khối Băng kế cận hoặc đang có lá chắn ấm.")]
        [Min(0.1f)] public float frostChillDecayRatePerSecond = 1.5f;
        [Tooltip("Ngưỡng giây phơi lạnh để bắt đầu nguy cơ bệnh cho Phase 5C (Illness Core).")]
        [Min(5f)] public float frostChillIllnessThresholdSeconds = 90f;
        [Tooltip("Thời gian hiệu lực lá chắn ấm (Warmth Shield) sau khi dùng thẻ Thermal Warmth (giây chơi hợp lệ).")]
        [Min(5f)] public float thermalWarmthShieldSeconds = 90f;
        [Tooltip("Bán kính lan hơi ấm khi dùng Thermal Warmth lên Khối Băng hoặc ô thường (hex).")]
        [Range(0, 2)] public int thermalWarmthAreaRadius = 1;
        [Tooltip("Mức độ nguồn lạnh tương đương do FrostGale đóng góp vào ThermalExposureCore.")]
        [Range(1, 3)] public int frostGaleColdSources = 1;
        [Tooltip("Mức độ nguồn lạnh tương đương do Blizzard đóng góp vào ThermalExposureCore.")]
        [Range(1, 3)] public int blizzardColdSources = 2;
        [Tooltip("Mức độ nguồn lạnh tương đương do Hailstorm đóng góp vào ThermalExposureCore.")]
        [Range(1, 3)] public int hailstormColdSources = 2;

        [Header("Solumbra / Phase Disasters & Overflip Instability")]
        [Tooltip("Số lần dùng thẻ SolumbraShift thủ công trên đảo sạch trong cửa sổ thời gian sẽ gây bất ổn và sinh thiên tai pha mới.")]
        [Min(2)] public int solumbraOverflipThreshold = 3;
        [Tooltip("Cửa sổ thời gian tích lũy rủi ro Overflip (giây chơi hợp lệ). Hết cửa sổ, số lần lật cũ tự tan.")]
        [Min(5f)] public float solumbraOverflipWindowSeconds = 45f;
        [Tooltip("Bật/Tắt tự sinh thiên tai Solumbra khi lật pha liên tục quá ngưỡng Overflip.")]
        public bool spawnSolumbraCalamityOnOverflip = true;

        [Header("Mặc định cho loại thiên tai thiếu Rule")]
        [Min(1f)] public float defaultDurationSeconds = 60f;
        [Min(1)] public int defaultMaxTiles = 1;
        [Min(1)] public int defaultRainToCure = 1;

        public DisasterRule GetRule(DisasterKind kind)
        {
            if (rules != null)
            {
                for (int i = 0; i < rules.Count; i++)
                {
                    if (rules[i] != null && rules[i].kind == kind) return rules[i];
                }
            }
            return null;
        }

        public int ResolveMaxTiles(DisasterKind kind)
        {
            var rule = GetRule(kind);
            return rule != null ? Mathf.Max(1, rule.maxTiles) : defaultMaxTiles;
        }

        public float ResolveDuration(DisasterKind kind)
        {
            var rule = GetRule(kind);
            return rule != null ? Mathf.Max(1f, rule.durationSeconds) : defaultDurationSeconds;
        }

        public int ResolveRainToCure(DisasterKind kind)
        {
            var rule = GetRule(kind);
            return rule != null ? Mathf.Max(1, rule.rainToCure) : defaultRainToCure;
        }

        public bool CanBeCuredByRain(DisasterKind kind)
        {
            var rule = GetRule(kind);
            return rule == null || rule.rainCanCure;
        }

        public float ResolveHarvestMultiplier(DisasterKind kind)
        {
            if (!DisasterCatalog.BlocksHarvest(kind)) return 1f;
            var rule = GetRule(kind);
            return rule != null ? Mathf.Clamp01(rule.harvestSpeedMultiplier) : 0f;
        }

        public bool AffectsBiome(DisasterKind kind, BiomeAffinity affinity)
        {
            var rule = GetRule(kind);
            return rule == null || rule.AffectsBiome(affinity);
        }

        public float ResolveSpreadInterval(DisasterKind kind)
        {
            var rule = GetRule(kind);
            return rule != null ? Mathf.Max(0f, rule.spreadIntervalSeconds) : 0f;
        }

        public ThermalExposureSettings CreateThermalSettings()
        {
            return new ThermalExposureSettings(
                chillExposureRatePerSource: frostChillExposureRatePerSource,
                chillMaxExposureRate: Mathf.Max(frostChillExposureRatePerSource, frostChillMaxExposureRate),
                chillDecayRatePerSecond: frostChillDecayRatePerSecond,
                chillThresholdSeconds: Mathf.Max(5f, frostChillIllnessThresholdSeconds),
                chilledHarvestSpeedMultiplier: Mathf.Clamp01(frostChillHarvestMultiplier),
                defaultWarmthShieldSeconds: Mathf.Max(0f, thermalWarmthShieldSeconds));
        }

        /// <summary>
        /// Tính trọng số spawn tự động hiệu dụng theo tiến trình mở đảo (ví dụ Forest Fire tăng mạnh sau khi mở Đảo 3).
        /// </summary>
        public float ResolveEffectiveWeight(DisasterRule rule, bool isIsland3Unlocked)
        {
            if (rule == null || !rule.enabled || !rule.spawnByTime) return 0f;
            float baseWeight = rule.kind == DisasterKind.Obstacle ? obstacleWeight : rule.weight;
            if (baseWeight <= 0f) return 0f;

            if (rule.kind == DisasterKind.ForestFire)
            {
                float scale = isIsland3Unlocked
                    ? Mathf.Max(0f, forestFirePostIsland3WeightScale)
                    : Mathf.Max(0f, forestFirePreIsland3WeightScale);
                return baseWeight * scale;
            }

            return baseWeight;
        }

        /// <summary>Chọn ngẫu nhiên một loại thiên tai có thể xuất hiện trên môi trường cho trước.</summary>
        public bool TryPickRandomKind(BiomeAffinity affinity, System.Random rng, out DisasterKind selectedKind) =>
            TryPickRandomKind(affinity, rng, isIsland3Unlocked: false, out selectedKind);

        /// <summary>Chọn ngẫu nhiên một loại thiên tai có xét đến tiến trình mở đảo (ví dụ Đảo 3 kích tăng tần suất Forest Fire).</summary>
        public bool TryPickRandomKind(BiomeAffinity affinity, System.Random rng, bool isIsland3Unlocked, out DisasterKind selectedKind)
        {
            selectedKind = default;
            if (rng == null) rng = new System.Random();

            var pool = new List<DisasterKind>();
            var weights = new List<float>();
            float total = 0f;

            System.Action<DisasterRule> consider = rule =>
            {
                if (rule == null) return;
                float weight = ResolveEffectiveWeight(rule, isIsland3Unlocked);
                if (weight <= 0f) return;
                if (affinity != BiomeAffinity.None && rule.restrictToBiomes && !rule.AffectsBiome(affinity)) return;
                pool.Add(rule.kind);
                weights.Add(weight);
                total += weight;
            };

            consider(GetRule(DisasterKind.Obstacle));
            if (rules != null)
            {
                foreach (var rule in rules)
                {
                    if (rule == null || rule.kind == DisasterKind.Obstacle) continue;
                    consider(rule);
                }
            }

            if (pool.Count == 0) return false;

            double roll = rng.NextDouble() * total;
            for (int i = 0; i < pool.Count; i++)
            {
                roll -= weights[i];
                if (roll <= 0)
                {
                    selectedKind = pool[i];
                    return true;
                }
            }
            selectedKind = pool[pool.Count - 1];
            return true;
        }

        /// <summary>
        /// Kiểm tra asset có đủ dữ liệu để chạy không. Gọi từ OnValidate (Editor) và lúc Start.
        /// Trả về true nếu dùng được.
        /// </summary>
        public bool IsValid(out string error)
        {
            if (rules == null)
            {
                error = "Danh sách rules chưa được khởi tạo.";
                return false;
            }

            var seenKinds = new HashSet<DisasterKind>();
            for (int i = 0; i < rules.Count; i++)
            {
                var rule = rules[i];
                if (rule == null) continue;
                if (!seenKinds.Add(rule.kind))
                {
                    error = $"Rule cho {DisasterCatalog.DisplayName(rule.kind)} bị trùng.";
                    return false;
                }
            }

            if (maxSpawnIntervalMinutes < minSpawnIntervalMinutes)
            {
                error = "maxSpawnIntervalMinutes nhỏ hơn minSpawnIntervalMinutes.";
                return false;
            }

            error = null;
            return true;
        }

        /// <summary>Thêm rule còn thiếu (giữ nguyên rule đã có). Dùng khi asset bị dựng thiếu.</summary>
        [ContextMenu("Fill Missing Rules")]
        public void FillMissingRules()
        {
            if (rules == null) rules = new List<DisasterRule>();

            foreach (DisasterKind wanted in Enum.GetValues(typeof(DisasterKind)))
            {
                if (GetRule(wanted) != null) continue;
                rules.Add(CreateDefaultRule(wanted));
            }
        }

        private static DisasterRule CreateDefaultRule(DisasterKind kind)
        {
            var rule = new DisasterRule { kind = kind };

            switch (kind)
            {
                case DisasterKind.ForestFire:
                    rule.weight = 1f;
                    rule.restrictToBiomes = true;
                    rule.affectedBiomes = new List<BiomeAffinity>
                        { BiomeAffinity.Leafwood, BiomeAffinity.Bloomfield, BiomeAffinity.Windheath };
                    rule.spreadRadius = 1;
                    rule.spreadIntervalSeconds = 6f;
                    rule.maxTiles = 4;
                    rule.durationSeconds = 50f;
                    rule.rainToCure = 1;
                    rule.harvestSpeedMultiplier = 0f;
                    break;

                case DisasterKind.RainSquall:
                    rule.weight = 1.15f;
                    rule.spawnByTime = true;
                    rule.rainCanCure = false;
                    rule.restrictToBiomes = true;
                    rule.affectedBiomes = new List<BiomeAffinity>
                        { BiomeAffinity.Leafwood, BiomeAffinity.Bloomfield, BiomeAffinity.Windheath };
                    rule.spreadRadius = 2;
                    rule.spreadIntervalSeconds = 0f;
                    rule.maxTiles = 10;
                    rule.durationSeconds = 40f;
                    rule.rainToCure = 1;
                    rule.harvestSpeedMultiplier = 0.65f;
                    break;

                case DisasterKind.DampMist:
                    rule.weight = 1.15f;
                    rule.spawnByTime = true;
                    rule.rainCanCure = false;
                    rule.restrictToBiomes = true;
                    rule.affectedBiomes = new List<BiomeAffinity>
                        { BiomeAffinity.Reedmarsh, BiomeAffinity.Lilywater, BiomeAffinity.Streamstone, BiomeAffinity.Rainleaf };
                    rule.spreadRadius = 2;
                    rule.spreadIntervalSeconds = 0f;
                    rule.maxTiles = 10;
                    rule.durationSeconds = 45f;
                    rule.rainToCure = 1;
                    rule.harvestSpeedMultiplier = 0.70f;
                    break;

                case DisasterKind.MonsoonTempest:
                    rule.weight = 0.80f;
                    rule.spawnByTime = true;
                    rule.rainCanCure = false;
                    rule.restrictToBiomes = true;
                    rule.affectedBiomes = new List<BiomeAffinity>
                        { BiomeAffinity.Reedmarsh, BiomeAffinity.Lilywater, BiomeAffinity.Streamstone, BiomeAffinity.Rainleaf };
                    rule.spreadRadius = 2;
                    rule.spreadIntervalSeconds = 0f;
                    rule.maxTiles = 6;
                    rule.durationSeconds = 40f;
                    rule.rainToCure = 1;
                    rule.harvestSpeedMultiplier = 0f;
                    break;

                case DisasterKind.Sandstorm:
                    rule.weight = 0f;
                    rule.spawnByTime = false;
                    rule.rainCanCure = false;
                    rule.durationSeconds = 30f;
                    rule.spreadRadius = 1;
                    rule.maxTiles = 7;
                    rule.harvestSpeedMultiplier = .5f;
                    break;

                case DisasterKind.Heatwave:
                    rule.weight = 1.1f;
                    rule.spawnByTime = true;
                    rule.rainCanCure = true;
                    rule.restrictToBiomes = true;
                    rule.affectedBiomes = new List<BiomeAffinity>
                        { BiomeAffinity.Sundunes, BiomeAffinity.Savannah, BiomeAffinity.Oasis, BiomeAffinity.Ember };
                    rule.spreadRadius = 2;
                    rule.spreadIntervalSeconds = 0f;
                    rule.maxTiles = 10;
                    rule.durationSeconds = 45f;
                    rule.rainToCure = 1;
                    rule.harvestSpeedMultiplier = 0f;
                    break;

                case DisasterKind.VolcanicEruption:
                    rule.weight = 0.9f;
                    rule.spawnByTime = true;
                    rule.rainCanCure = true;
                    rule.restrictToBiomes = true;
                    rule.affectedBiomes = new List<BiomeAffinity>
                        { BiomeAffinity.Sundunes, BiomeAffinity.Savannah, BiomeAffinity.Oasis, BiomeAffinity.Ember };
                    rule.spreadRadius = 2;
                    rule.spreadIntervalSeconds = 0f;
                    rule.maxTiles = 5;
                    rule.durationSeconds = 40f;
                    rule.rainToCure = 1;
                    rule.harvestSpeedMultiplier = 0f;
                    break;

                case DisasterKind.FrostGale:
                    rule.weight = 1.1f;
                    rule.spawnByTime = true;
                    rule.rainCanCure = false;
                    rule.restrictToBiomes = true;
                    rule.affectedBiomes = new List<BiomeAffinity>
                        { BiomeAffinity.Crystalglade, BiomeAffinity.Frostspire, BiomeAffinity.Driftfloe, BiomeAffinity.Aurorafield };
                    rule.spreadRadius = 2;
                    rule.spreadIntervalSeconds = 0f;
                    rule.maxTiles = 10;
                    rule.durationSeconds = 45f;
                    rule.rainToCure = 1;
                    rule.harvestSpeedMultiplier = 0.65f;
                    break;

                case DisasterKind.Blizzard:
                    rule.weight = 0.95f;
                    rule.spawnByTime = true;
                    rule.rainCanCure = false;
                    rule.restrictToBiomes = true;
                    rule.affectedBiomes = new List<BiomeAffinity>
                        { BiomeAffinity.Crystalglade, BiomeAffinity.Frostspire, BiomeAffinity.Driftfloe, BiomeAffinity.Aurorafield };
                    rule.spreadRadius = 2;
                    rule.spreadIntervalSeconds = 0f;
                    rule.maxTiles = 10;
                    rule.durationSeconds = 45f;
                    rule.rainToCure = 1;
                    rule.harvestSpeedMultiplier = 0.35f;
                    break;

                case DisasterKind.Hailstorm:
                    rule.weight = 0.85f;
                    rule.spawnByTime = true;
                    rule.rainCanCure = false;
                    rule.restrictToBiomes = true;
                    rule.affectedBiomes = new List<BiomeAffinity>
                        { BiomeAffinity.Crystalglade, BiomeAffinity.Frostspire, BiomeAffinity.Driftfloe, BiomeAffinity.Aurorafield };
                    rule.spreadRadius = 2;
                    rule.spreadIntervalSeconds = 0f;
                    rule.maxTiles = 5;
                    rule.durationSeconds = 40f;
                    rule.rainToCure = 1;
                    rule.harvestSpeedMultiplier = 0f;
                    break;

                case DisasterKind.SolarEclipse:
                    rule.weight = 0.95f;
                    rule.spawnByTime = true;
                    rule.rainCanCure = false;
                    rule.restrictToBiomes = true;
                    rule.affectedBiomes = new List<BiomeAffinity>
                        { BiomeAffinity.EdenDay, BiomeAffinity.MothhavenDay, BiomeAffinity.StarwellDay };
                    rule.spreadRadius = 2;
                    rule.spreadIntervalSeconds = 0f;
                    rule.maxTiles = 30; // Covers ALL active Day biomes on Solumbra
                    rule.durationSeconds = 45f;
                    rule.rainToCure = 1;
                    rule.harvestSpeedMultiplier = 0f;
                    break;

                case DisasterKind.LunarEclipse:
                    rule.weight = 0.95f;
                    rule.spawnByTime = true;
                    rule.rainCanCure = false;
                    rule.restrictToBiomes = true;
                    rule.affectedBiomes = new List<BiomeAffinity>
                        { BiomeAffinity.EdenNight, BiomeAffinity.MothhavenNight, BiomeAffinity.StarwellNight };
                    rule.spreadRadius = 2;
                    rule.spreadIntervalSeconds = 0f;
                    rule.maxTiles = 30; // Covers ALL active Night biomes on Solumbra
                    rule.durationSeconds = 45f;
                    rule.rainToCure = 1;
                    rule.harvestSpeedMultiplier = 0f;
                    break;

                case DisasterKind.SolarStorm:
                    rule.weight = 0.80f;
                    rule.spawnByTime = true;
                    rule.rainCanCure = false;
                    rule.restrictToBiomes = true;
                    rule.affectedBiomes = new List<BiomeAffinity>
                        { BiomeAffinity.EdenDay, BiomeAffinity.MothhavenDay, BiomeAffinity.StarwellDay };
                    rule.spreadRadius = 2;
                    rule.spreadIntervalSeconds = 0f;
                    rule.maxTiles = 10; // Local to 1 Day biome cluster
                    rule.durationSeconds = 42f;
                    rule.rainToCure = 1;
                    rule.harvestSpeedMultiplier = 0f;
                    break;

                case DisasterKind.UmbralCorruption:
                    rule.weight = 0.80f;
                    rule.spawnByTime = true;
                    rule.rainCanCure = false;
                    rule.restrictToBiomes = true;
                    rule.affectedBiomes = new List<BiomeAffinity>
                        { BiomeAffinity.EdenNight, BiomeAffinity.MothhavenNight, BiomeAffinity.StarwellNight };
                    rule.spreadRadius = 2;
                    rule.spreadIntervalSeconds = 0f;
                    rule.maxTiles = 10; // Local to 1 Night biome cluster
                    rule.durationSeconds = 42f;
                    rule.rainToCure = 1;
                    rule.harvestSpeedMultiplier = 0f;
                    break;

                case DisasterKind.Cyclone:
                    rule.weight = 0.95f;
                    rule.spawnByTime = true;
                    rule.rainCanCure = false;
                    rule.restrictToBiomes = true;
                    rule.affectedBiomes = new List<BiomeAffinity>
                        { BiomeAffinity.Reedmarsh, BiomeAffinity.Lilywater, BiomeAffinity.Streamstone, BiomeAffinity.Rainleaf };
                    rule.spreadRadius = 2;
                    rule.spreadIntervalSeconds = 0f;
                    rule.maxTiles = 10;
                    rule.durationSeconds = 45f;
                    rule.rainToCure = 1;
                    rule.harvestSpeedMultiplier = 0f;
                    break;

                case DisasterKind.Drought:
                    rule.weight = 0.95f;
                    rule.spawnByTime = true;
                    rule.rainCanCure = true;
                    rule.restrictToBiomes = true;
                    rule.affectedBiomes = new List<BiomeAffinity>
                        { BiomeAffinity.Bloomfield, BiomeAffinity.Leafwood, BiomeAffinity.Windheath };
                    rule.spreadRadius = 2;
                    rule.spreadIntervalSeconds = 0f;
                    rule.maxTiles = 10;
                    rule.durationSeconds = 45f;
                    rule.rainToCure = 1;
                    rule.harvestSpeedMultiplier = 0f;
                    break;

                case DisasterKind.BarrenLand:
                    rule.weight = 1f;
                    rule.maxTiles = 1;
                    rule.durationSeconds = 90f;
                    rule.rainToCure = 1;
                    rule.harvestSpeedMultiplier = 0.5f;
                    break;

                default: // Obstacle
                    rule.weight = 0f; // weight riêng ở obstacleWeight
                    rule.maxTiles = 1;
                    rule.durationSeconds = 120f;
                    rule.rainToCure = 1;
                    rule.harvestSpeedMultiplier = 0f;
                    break;
            }

            return rule;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (rules == null) return;
            if (!IsValid(out string error))
                Debug.LogWarning($"[LumiWorld Disaster] DisasterBalance '{name}' chưa hợp lệ: {error}", this);
        }
#endif
    }
}
