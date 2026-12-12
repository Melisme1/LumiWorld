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
    /// Service quản lý đặc tính và chỉ số của thú lai (Hybrid Creatures), theo danh sách 12 thú lai
    /// trong bản "Remaster hybrid creatures" của Acs (HybridRosterSetupUtility, BreedingManager.CanonicalRecipes):
    /// 1. Kế thừa khai thác tài nguyên của cả 2 loài bố mẹ (Parent Resource Inheritance) – mọi bậc
    /// 2. Hệ số sản xuất tài nguyên theo bậc hiếm: Good ×1.5, Epic ×2.0, Legendary ×3.0 – mọi bậc
    /// 3. Bền sức / Lâu đói hơn: Good +25% thời gian làm việc
    /// 4. Hào quang (Aura) buff tốc độ khai thác cho cả Biome: Good +5%
    /// 5. Thưởng thêm Coins từ Bảng Đơn Hàng (Order Board): Good +5%
    /// Mục 3–5 của Epic/Legendary do HybridAuraResolver + HybridPassiveCatalog (Acs) xử lý,
    /// nên ở đây trả về 1.0 cho hai bậc này để không cộng dồn hai lần.
    /// Bậc Good tương ứng CardRarity.Common.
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

        // Loài bố mẹ (tên game + speciesID trong Assets/Data/Species) của 6 cặp lai
        private static readonly string[] DandriftHeathorn = { "dandrift", "heathorn", "flowerdog", "highlandcow" };
        private static readonly string[] GalumeSpriglide  = { "galume", "spriglide", "peacock", "flyingsquirrel" };
        private static readonly string[] BrambletPetaluff = { "bramblet", "petaluff", "deer", "caterpillar" };
        private static readonly string[] FernkinPebbara   = { "fernkin", "pebbara", "grassfox", "capybara" };
        private static readonly string[] LotelleRivlet    = { "lotelle", "rivlet", "swan", "lotusswan", "otter", "mudskipper" };
        private static readonly string[] PuddleafHeliko   = { "puddleaf", "heliko", "blossomfrog", "parrot" };

        static HybridCreatureTraitService()
        {
            // Starter Island
            RegisterHybrid(new HybridDef("florawisp",    "Florawisp",    HybridTier.Good,      DandriftHeathorn));
            RegisterHybrid(new HybridDef("breezehorn",   "Breezehorn",   HybridTier.Epic,      DandriftHeathorn));
            RegisterHybrid(new HybridDef("silenepuff",   "Silenepuff",   HybridTier.Good,      GalumeSpriglide));
            RegisterHybrid(new HybridDef("prismagale",   "Prismagale",   HybridTier.Legendary, GalumeSpriglide));
            RegisterHybrid(new HybridDef("pinepang",     "Pinepang",     HybridTier.Good,      BrambletPetaluff));
            RegisterHybrid(new HybridDef("sylvaegis",    "Sylvaegis",    HybridTier.Legendary, BrambletPetaluff));

            // Wet Island
            RegisterHybrid(new HybridDef("rilljay",      "Rilljay",      HybridTier.Good,      FernkinPebbara));
            RegisterHybrid(new HybridDef("karstshell",   "Karstshell",   HybridTier.Epic,      FernkinPebbara));
            RegisterHybrid(new HybridDef("koipetal",     "Koipetal",     HybridTier.Good,      LotelleRivlet));
            RegisterHybrid(new HybridDef("seraphin",     "Seraphin",     HybridTier.Legendary, LotelleRivlet));
            RegisterHybrid(new HybridDef("quetzalcroak", "Quetzalcroak", HybridTier.Good,      PuddleafHeliko));
            RegisterHybrid(new HybridDef("tropiflora",   "Tropiflora",   HybridTier.Legendary, PuddleafHeliko));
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
        /// - Epic / Legendary: ×1.0 ở đây; độ đói của hai bậc này do HybridPassiveCatalog
        ///   (hungerDecayMultiplier) qua HybridAuraResolver quyết định.
        /// </summary>
        public static double GetHungerWorkThresholdMultiplier(string speciesId)
        {
            return GetTier(speciesId) == HybridTier.Good ? 1.25 : 1.0;
        }

        /// <summary>
        /// Mục 4: Hào quang (Aura) buff cho cả cụm Biome:
        /// - Có ít nhất 1 Good Hybrid: +5% tốc độ khai thác
        /// - Aura của Epic / Legendary do HybridAuraResolver áp riêng (ResourceProductionRuntime.ApplyHybridProductionBonuses),
        ///   không tính ở đây để tránh cộng dồn hai lần.
        /// </summary>
        public static double CalculateBiomeAuraMultiplier(IEnumerable<HabitatResident> residents, out string auraDescription)
        {
            auraDescription = string.Empty;
            if (residents == null) return 1.0;

            if (!HasGoodHybrid(residents)) return 1.0;

            const double bonus = 0.05;
            auraDescription = $"Biome Aura (+{bonus * 100:0}% Good Hybrid)";
            return 1.0 + bonus;
        }

        /// <summary>
        /// Mục 5: Thưởng thêm Coins từ Bảng Đơn Hàng (Order Board) khi đảo có thú lai bậc Good sinh sống (+5%).
        /// Thưởng đơn hàng của Epic / Legendary (vd Breezehorn +20% Starter Order Coins) do HybridAuraResolver xử lý.
        /// </summary>
        public static double CalculateOrderCoinBonusMultiplier(IEnumerable<HabitatResident> residents)
        {
            return HasGoodHybrid(residents) ? 1.05 : 1.0;
        }

        private static bool HasGoodHybrid(IEnumerable<HabitatResident> residents)
        {
            if (residents == null) return false;
            foreach (var r in residents)
            {
                if (r != null && !string.IsNullOrEmpty(r.speciesId) && GetTier(r.speciesId) == HybridTier.Good)
                    return true;
            }
            return false;
        }
    }
}
