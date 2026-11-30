using System;
using System.Collections.Generic;

namespace LumiWorld.Acs
{
    public enum HybridTier
    {
        None = 0,
        Good = 1,
        Epic = 2,
        Legendary = 3
    }

    /// <summary>
    /// Service quản lý đặc tính và chỉ số của thú lai (Hybrid Creatures):
    /// 1. Kế thừa khai thác tài nguyên của cả 2 loài bố mẹ (Parent Resource Inheritance)
    /// 2. Hệ số sản xuất tài nguyên theo bậc hiếm: Good ×1.5, Epic ×2.0, Legendary ×3.0
    /// 3. Bền sức / Lâu đói hơn thú thường khi làm việc: Good +25%, Epic +55%, Legendary +100% thời gian làm việc
    /// 4. Hào quang (Aura) buff tốc độ khai thác cho cả Biome: Good +5%, Epic +15%, Legendary +30%
    /// 5. Thưởng thêm Coins từ Bảng Đơn Hàng (Order Board) khi đảo có thú lai sinh sống
    /// </summary>
    public static class HybridCreatureTraitService
    {
        private sealed class HybridDef
        {
            public readonly string Key;
            public readonly string DisplayName;
            public readonly HybridTier Tier;
            public readonly HashSet<string> InheritedParentSpecies;

            public HybridDef(string key, string displayName, HybridTier tier, params string[] parentAliases)
            {
                Key = key;
                DisplayName = displayName;
                Tier = tier;
                InheritedParentSpecies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                InheritedParentSpecies.Add(key);
                if (parentAliases != null)
                {
                    foreach (var alias in parentAliases)
                    {
                        if (!string.IsNullOrWhiteSpace(alias))
                        {
                            InheritedParentSpecies.Add(alias.Trim().ToLowerInvariant());
                        }
                    }
                }
            }
        }

        private static readonly Dictionary<string, HybridDef> s_HybridsByKey =
            new Dictionary<string, HybridDef>(StringComparer.OrdinalIgnoreCase);

        static HybridCreatureTraitService()
        {
            RegisterHybrid(new HybridDef("bloomhorn", "Bloomhorn", HybridTier.Good,
                "dandrift", "heathorn", "flowerdog", "highlandcow", "creature_flowerdog", "creature_highlandcow"));

            RegisterHybrid(new HybridDef("featherglide", "Featherglide", HybridTier.Good,
                "galume", "spriglide", "peacock", "flyingsquirrel", "creature_peacock", "creature_flyingsquirrel"));

            RegisterHybrid(new HybridDef("fernbara", "Fernbara", HybridTier.Good,
                "fernkin", "pebbara", "grassfox", "capybara", "creature_grassfox", "creature_capybara"));

            RegisterHybrid(new HybridDef("lotriv", "Lotriv", HybridTier.Good,
                "lotelle", "rivlet", "lotusswan", "swan", "otter", "mudskipper", "creature_lotelle", "creature_otter"));

            RegisterHybrid(new HybridDef("raincroak", "Raincroak", HybridTier.Good,
                "puddleaf", "heliko", "blossomfrog", "parrot", "creature_blossomfrog", "creature_parrot"));

            RegisterHybrid(new HybridDef("braluff", "Braluff", HybridTier.Good,
                "bramblet", "petaluff", "deer", "caterpillar", "creature_deer", "creature_caterpillar"));

            // Epic Hybrids
            RegisterHybrid(new HybridDef("quetzalcroak", "Quetzalcroak", HybridTier.Epic,
                "puddleaf", "heliko", "blossomfrog", "parrot", "galume", "spriglide", "peacock", "flyingsquirrel"));

            RegisterHybrid(new HybridDef("mossgarg", "Mossgarg", HybridTier.Epic,
                "fernkin", "pebbara", "grassfox", "capybara", "dandrift", "heathorn", "flowerdog", "highlandcow",
                "lotelle", "rivlet", "lotusswan", "otter"));

            // Legendary Hybrids
            RegisterHybrid(new HybridDef("breezehorn", "Breezehorn", HybridTier.Legendary,
                "dandrift", "heathorn", "flowerdog", "highlandcow", "creature_flowerdog", "creature_highlandcow"));

            RegisterHybrid(new HybridDef("seraphin", "Seraphin", HybridTier.Legendary,
                "lotelle", "rivlet", "lotusswan", "otter", "puddleaf", "heliko", "blossomfrog", "parrot"));

            RegisterHybrid(new HybridDef("prismagale", "Prismagale", HybridTier.Legendary,
                "galume", "spriglide", "peacock", "flyingsquirrel", "fernkin", "pebbara", "grassfox", "capybara"));
        }

        private static void RegisterHybrid(HybridDef def)
        {
            s_HybridsByKey[def.Key] = def;
            s_HybridsByKey["creature_" + def.Key] = def;
        }

        public static string NormalizeSpeciesKey(string speciesId)
        {
            if (string.IsNullOrWhiteSpace(speciesId)) return string.Empty;
            return speciesId.Trim().ToLowerInvariant().Replace("creature_", "");
        }

        public static bool IsHybrid(string speciesId)
        {
            string norm = NormalizeSpeciesKey(speciesId);
            return s_HybridsByKey.ContainsKey(norm);
        }

        public static HybridTier GetTier(string speciesId)
        {
            string norm = NormalizeSpeciesKey(speciesId);
            return s_HybridsByKey.TryGetValue(norm, out var def) ? def.Tier : HybridTier.None;
        }

        /// <summary>
        /// Mục 1: Kiểm tra xem thú cư dân (có thể là thú lai) có đáp ứng yêu cầu loài cần khai thác hay không.
        /// Thú lai kế thừa toàn bộ khả năng khai thác của cả 2 loài bố mẹ.
        /// </summary>
        public static bool CanSatisfySpecies(string residentSpeciesId, string requiredSpeciesId)
        {
            string residentNorm = NormalizeSpeciesKey(residentSpeciesId);
            string requiredNorm = NormalizeSpeciesKey(requiredSpeciesId);

            if (string.Equals(residentNorm, requiredNorm, StringComparison.OrdinalIgnoreCase))
                return true;

            if (s_HybridsByKey.TryGetValue(residentNorm, out var def))
            {
                return def.InheritedParentSpecies.Contains(requiredNorm);
            }

            return false;
        }

        /// <summary>
        /// Mục 2: Tăng hệ số năng suất khai thác cá nhân theo bậc hiếm của thú lai:
        /// - Thú thường: ×1.0
        /// - Good Hybrid: ×1.5
        /// - Epic (khung Bạc): ×2.0
        /// - Legendary (khung Vàng): ×3.0
        /// </summary>
        public static double GetProductionMultiplier(string speciesId)
        {
            switch (GetTier(speciesId))
            {
                case HybridTier.Good: return 1.5;
                case HybridTier.Epic: return 2.0;
                case HybridTier.Legendary: return 3.0;
                default: return 1.0;
            }
        }

        /// <summary>
        /// Mục 3: Bền sức / Lâu đói hơn bố mẹ:
        /// Tăng thời gian làm việc trước khi đói (WorkSecondsThreshold):
        /// - Thú thường: ×1.0
        /// - Good: ×1.25 (+25% work duration / 20% slower hunger)
        /// - Epic: ×1.55 (+55% work duration / 35% slower hunger)
        /// - Legendary: ×2.00 (+100% work duration / 50% slower hunger)
        /// </summary>
        public static double GetHungerWorkThresholdMultiplier(string speciesId)
        {
            switch (GetTier(speciesId))
            {
                case HybridTier.Good: return 1.25;
                case HybridTier.Epic: return 1.55;
                case HybridTier.Legendary: return 2.00;
                default: return 1.0;
            }
        }

        /// <summary>
        /// Mục 4: Hào quang (Aura) buff cho cả cụm Biome:
        /// - Có ít nhất 1 Good Hybrid: +5% tốc độ khai thác
        /// - Có ít nhất 1 Epic: +15% tốc độ khai thác
        /// - Có ít nhất 1 Legendary: +30% tốc độ khai thác
        /// Có thể cộng dồn nếu có nhiều bậc khác nhau (tối đa +50% khi đủ cả 3 bậc).
        /// </summary>
        public static double CalculateBiomeAuraMultiplier(IEnumerable<HabitatResident> residents, out string auraDescription)
        {
            auraDescription = string.Empty;
            if (residents == null) return 1.0;

            bool hasGood = false;
            bool hasEpic = false;
            bool hasLegendary = false;

            foreach (var r in residents)
            {
                if (r == null || string.IsNullOrEmpty(r.speciesId)) continue;
                switch (GetTier(r.speciesId))
                {
                    case HybridTier.Good: hasGood = true; break;
                    case HybridTier.Epic: hasEpic = true; break;
                    case HybridTier.Legendary: hasLegendary = true; break;
                }
            }

            double bonus = 0.0;
            var parts = new List<string>(3);
            if (hasGood) { bonus += 0.05; parts.Add("+5% Good"); }
            if (hasEpic) { bonus += 0.15; parts.Add("+15% Epic"); }
            if (hasLegendary) { bonus += 0.30; parts.Add("+30% Legendary"); }

            if (parts.Count > 0)
            {
                auraDescription = $"Biome Aura ({string.Join(", ", parts)} = +{bonus * 100:0}%)";
            }

            return 1.0 + bonus;
        }

        /// <summary>
        /// Mục 5: Thưởng thêm Coins từ Bảng Đơn Hàng (Order Board) khi đảo có thú lai sinh sống.
        /// </summary>
        public static double CalculateOrderCoinBonusMultiplier(IEnumerable<HabitatResident> residents)
        {
            if (residents == null) return 1.0;

            bool hasGood = false;
            bool hasEpic = false;
            bool hasLegendary = false;

            foreach (var r in residents)
            {
                if (r == null || string.IsNullOrEmpty(r.speciesId)) continue;
                switch (GetTier(r.speciesId))
                {
                    case HybridTier.Good: hasGood = true; break;
                    case HybridTier.Epic: hasEpic = true; break;
                    case HybridTier.Legendary: hasLegendary = true; break;
                }
            }

            double bonus = 0.0;
            if (hasGood) bonus += 0.05;
            if (hasEpic) bonus += 0.15;
            if (hasLegendary) bonus += 0.30;

            return 1.0 + bonus;
        }
    }
}
