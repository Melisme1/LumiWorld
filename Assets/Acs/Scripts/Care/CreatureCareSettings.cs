using System;
using System.Collections.Generic;
using UnityEngine;

namespace LumiWorld.Acs
{
    [Serializable]
    public sealed class CreatureFoodSettings
    {
        public ResourceData resource;
        public string resourceId;
        [Min(.001f)] public float satietyPerUnit = 2;
        public string ResourceId => resource != null ? resource.resourceID : resourceId;
    }

    [Serializable]
    public sealed class SpeciesDietSettings
    {
        [Tooltip("Runtime species ID từ registry; không dùng tên hiển thị GDD.")]
        public string speciesId;
        public List<string> allowedFoodIds = new List<string>();
        public List<string> favoriteFoodIds = new List<string>();
        public List<string> dislikedFoodIds = new List<string>();
        [Tooltip("Hệ số thử; favorite phải hồi nhiều hơn món thường (> 1).")]
        [Min(1.01f)] public float favoriteMultiplier = 2;
        [Tooltip("Hệ số món ghét (< 1, mặc định 0.5x độ no).")]
        [Range(0.1f, 0.99f)] public float dislikedMultiplier = 0.5f;
    }

    [Serializable]
    public sealed class CreatureCareSettings
    {
        [Min(.01f)] public float rankIHungerSeconds = 600;
        [Min(.01f)] public float rankIIHungerSeconds = 750;
        [Min(.01f)] public float rankIIIHungerSeconds = 950;
        [Min(.01f)] public float rankIVHungerSeconds = 1200;
        [Min(.01f)] public float rankVHungerSeconds = 1500;
        [Range(0, 99)] public float autoFeedAtSatiety = 20;
        [Min(.01f)] public float foodUnitsPerSecond = 10;
        [Tooltip("Seed để test, giữ reference cũ nếu đã gán. Bổ sung thực phẩm khác ở Additional Foods.")]
        public ResourceData food;
        public string fallbackFoodResourceId = "resource.leafwood.raspberries";
        [Min(1)] public int seedFoodUnitsToFull = 5;
        public List<CreatureFoodSettings> additionalFoods = new List<CreatureFoodSettings>();
        public bool useDefaultSpeciesDiets = true;
        public List<SpeciesDietSettings> speciesDiets = new List<SpeciesDietSettings>();
        public string FoodResourceId => food != null ? food.resourceID : fallbackFoodResourceId;

        private const string FoodRaspberries = "resource.leafwood.raspberries";
        private const string FoodAcorns = "resource.leafwood.acorns";
        private const string FoodBlueberries = "resource.windheath.mountain_blueberries";
        private const string FoodCrispyLeaves = "resource.leafwood.tender_leaves_crispy";
        private const string FoodRoastedAcorns = "resource.leafwood.roasted_acorns";
        private const string FoodDriedRaspberries = "resource.leafwood.dried_raspberries";
        private const string FoodDriedBlueberries = "resource.windheath.dried_mountain_blueberries";
        private const string FoodDriedFruitMix = "resource.food.dried_wild_berries_mix";
        private const string FoodHoneyAcorns = "resource.leafwood.honey_glazed_acorns";
        private const string FoodBerryNutCake = "resource.food.wild_berry_nut_cake";

        private static readonly Dictionary<string, (string[] fav, string[] dislike)> DefaultSpeciesDietProfiles =
            new Dictionary<string, (string[] fav, string[] dislike)>(StringComparer.OrdinalIgnoreCase)
            {
                // Bloomfield
                { "caterpillar", (new[] { FoodRaspberries, FoodDriedRaspberries, FoodHoneyAcorns, FoodBerryNutCake }, new[] { FoodBlueberries, FoodDriedBlueberries }) },
                { "petaluff", (new[] { FoodRaspberries, FoodDriedRaspberries, FoodHoneyAcorns, FoodBerryNutCake }, new[] { FoodBlueberries, FoodDriedBlueberries }) },
                { "flowerdog", (new[] { FoodAcorns, FoodRoastedAcorns, FoodHoneyAcorns, FoodBerryNutCake }, new[] { FoodRaspberries, FoodDriedRaspberries }) },
                { "dandrift", (new[] { FoodAcorns, FoodRoastedAcorns, FoodHoneyAcorns, FoodBerryNutCake }, new[] { FoodRaspberries, FoodDriedRaspberries }) },
                // Leafwood
                { "flyingsquirrel", (new[] { FoodAcorns, FoodRoastedAcorns, FoodCrispyLeaves, FoodHoneyAcorns }, new[] { FoodBlueberries, FoodDriedBlueberries }) },
                { "spriglide", (new[] { FoodAcorns, FoodRoastedAcorns, FoodCrispyLeaves, FoodHoneyAcorns }, new[] { FoodBlueberries, FoodDriedBlueberries }) },
                { "braluff", (new[] { FoodAcorns, FoodRoastedAcorns, FoodCrispyLeaves, FoodBerryNutCake }, new[] { FoodBlueberries, FoodDriedBlueberries }) },
                { "deer", (new[] { FoodRaspberries, FoodDriedRaspberries, FoodCrispyLeaves, FoodDriedFruitMix }, new[] { FoodAcorns, FoodRoastedAcorns }) },
                { "bramblet", (new[] { FoodRaspberries, FoodDriedRaspberries, FoodCrispyLeaves, FoodDriedFruitMix }, new[] { FoodAcorns, FoodRoastedAcorns }) },
                { "grasshopper", (new[] { FoodRaspberries, FoodCrispyLeaves, FoodDriedRaspberries }, new[] { FoodAcorns, FoodHoneyAcorns }) },
                { "frondle", (new[] { FoodRaspberries, FoodCrispyLeaves, FoodDriedRaspberries }, new[] { FoodAcorns, FoodHoneyAcorns }) },
                // Windheath
                { "peacock", (new[] { FoodBlueberries, FoodDriedBlueberries, FoodDriedFruitMix }, new[] { FoodAcorns, FoodRoastedAcorns }) },
                { "galume", (new[] { FoodBlueberries, FoodDriedBlueberries, FoodDriedFruitMix }, new[] { FoodAcorns, FoodRoastedAcorns }) },
                { "highlandcow", (new[] { FoodBlueberries, FoodDriedBlueberries, FoodBerryNutCake }, new[] { FoodRaspberries, FoodDriedRaspberries }) },
                { "heathorn", (new[] { FoodBlueberries, FoodDriedBlueberries, FoodBerryNutCake }, new[] { FoodRaspberries, FoodDriedRaspberries }) },
                { "cow", (new[] { FoodBlueberries, FoodDriedBlueberries, FoodBerryNutCake }, new[] { FoodRaspberries, FoodDriedRaspberries }) },
                // Reedmarsh & Lilywater
                { "mudskipper", (new[] { FoodAcorns, FoodRoastedAcorns, FoodCrispyLeaves }, new[] { FoodBlueberries, FoodDriedBlueberries }) },
                { "reedle", (new[] { FoodAcorns, FoodRoastedAcorns, FoodCrispyLeaves }, new[] { FoodBlueberries, FoodDriedBlueberries }) },
                { "mossycrab", (new[] { FoodAcorns, FoodRoastedAcorns, FoodHoneyAcorns }, new[] { FoodRaspberries, FoodDriedRaspberries }) },
                { "crab", (new[] { FoodAcorns, FoodRoastedAcorns, FoodHoneyAcorns }, new[] { FoodRaspberries, FoodDriedRaspberries }) },
                { "craggle", (new[] { FoodAcorns, FoodRoastedAcorns, FoodHoneyAcorns }, new[] { FoodRaspberries, FoodDriedRaspberries }) },
                { "lotusswan", (new[] { FoodBlueberries, FoodDriedBlueberries, FoodDriedFruitMix }, new[] { FoodAcorns, FoodRoastedAcorns }) },
                { "swan", (new[] { FoodBlueberries, FoodDriedBlueberries, FoodDriedFruitMix }, new[] { FoodAcorns, FoodRoastedAcorns }) },
                { "lotelle", (new[] { FoodBlueberries, FoodDriedBlueberries, FoodDriedFruitMix }, new[] { FoodAcorns, FoodRoastedAcorns }) },
                { "dragonfly", (new[] { FoodRaspberries, FoodDriedRaspberries, FoodDriedFruitMix }, new[] { FoodAcorns, FoodHoneyAcorns }) },
                { "iriwing", (new[] { FoodRaspberries, FoodDriedRaspberries, FoodDriedFruitMix }, new[] { FoodAcorns, FoodHoneyAcorns }) },
                // Streamstone & Rainleaf
                { "otter", (new[] { FoodBlueberries, FoodDriedBlueberries, FoodBerryNutCake }, new[] { FoodAcorns, FoodCrispyLeaves }) },
                { "rivlet", (new[] { FoodBlueberries, FoodDriedBlueberries, FoodBerryNutCake }, new[] { FoodAcorns, FoodCrispyLeaves }) },
                { "capybara", (new[] { FoodRaspberries, FoodCrispyLeaves, FoodDriedFruitMix }, new[] { FoodBlueberries, FoodDriedBlueberries }) },
                { "pebbara", (new[] { FoodRaspberries, FoodCrispyLeaves, FoodDriedFruitMix }, new[] { FoodBlueberries, FoodDriedBlueberries }) },
                { "grassfox", (new[] { FoodAcorns, FoodRoastedAcorns, FoodHoneyAcorns, FoodBerryNutCake }, new[] { FoodBlueberries, FoodCrispyLeaves }) },
                { "fox", (new[] { FoodAcorns, FoodRoastedAcorns, FoodHoneyAcorns, FoodBerryNutCake }, new[] { FoodBlueberries, FoodCrispyLeaves }) },
                { "fernkin", (new[] { FoodAcorns, FoodRoastedAcorns, FoodHoneyAcorns, FoodBerryNutCake }, new[] { FoodBlueberries, FoodCrispyLeaves }) },
                { "blossomfrog", (new[] { FoodRaspberries, FoodDriedRaspberries, FoodCrispyLeaves }, new[] { FoodAcorns, FoodRoastedAcorns }) },
                { "puddleaf", (new[] { FoodRaspberries, FoodDriedRaspberries, FoodCrispyLeaves }, new[] { FoodAcorns, FoodRoastedAcorns }) },
                { "parrot", (new[] { FoodBlueberries, FoodDriedBlueberries, FoodDriedFruitMix, FoodBerryNutCake }, new[] { FoodRoastedAcorns, FoodCrispyLeaves }) },
                { "heliko", (new[] { FoodBlueberries, FoodDriedBlueberries, FoodDriedFruitMix, FoodBerryNutCake }, new[] { FoodRoastedAcorns, FoodCrispyLeaves }) },
            };

        public bool TryGetRules(out CreatureCareRules rules, out string reason)
        {
            rules = null;
            try
            {
                rules = new CreatureCareRules(rankIHungerSeconds, rankIIHungerSeconds,
                    rankIIIHungerSeconds, autoFeedAtSatiety, foodUnitsPerSecond,
                    rankIVHungerSeconds, rankVHungerSeconds);
            }
            catch (ArgumentException exception) { reason = exception.Message; return false; }
            reason = "Độ no giảm theo work; tự ăn từ ngăn riêng từng cá thể. Chưa nối world save.";
            return true;
        }
        public bool TryGetFoodRules(out CreatureFoodRules rules, out string reason, IEnumerable<string> defaultSpeciesIds = null)
        {
            rules = null;
            try
            {
                if (seedFoodUnitsToFull < 1) throw new ArgumentException("Seed Food Units To Full phải >= 1.");
                double rawBaseSatiety = 100d / seedFoodUnitsToFull;
                var foods = new List<CreatureFoodRule>
                { new CreatureFoodRule(FoodResourceId, rawBaseSatiety) };
                var ids = new HashSet<string>(StringComparer.Ordinal) { FoodResourceId };

                foreach (var entry in additionalFoods ?? new List<CreatureFoodSettings>())
                {
                    if (entry == null) throw new ArgumentException("Additional Foods có dòng trống.");
                    if (ids.Add(entry.ResourceId))
                    {
                        foods.Add(new CreatureFoodRule(entry.ResourceId, entry.satietyPerUnit));
                    }
                }

                // Các loại thực phẩm thu hoạch và chế biến thông dụng, cân bằng độ no theo tier dựa trên rawBaseSatiety
                (string id, double satiety)[] knownFoods = new[]
                {
                    (FoodRaspberries, rawBaseSatiety),
                    (FoodAcorns, rawBaseSatiety),
                    (FoodBlueberries, rawBaseSatiety),
                    (FoodCrispyLeaves, rawBaseSatiety * 1.5),
                    (FoodRoastedAcorns, rawBaseSatiety * 1.5),
                    (FoodDriedRaspberries, rawBaseSatiety * 1.5),
                    (FoodDriedBlueberries, rawBaseSatiety * 1.5),
                    (FoodDriedFruitMix, rawBaseSatiety * 2.0),
                    (FoodHoneyAcorns, rawBaseSatiety * 2.0),
                    (FoodBerryNutCake, rawBaseSatiety * 2.5)
                };
                foreach (var kf in knownFoods)
                {
                    if (ids.Add(kf.id))
                    {
                        foods.Add(new CreatureFoodRule(kf.id, kf.satiety));
                    }
                }

                // Tự động nhận diện bổ sung từ xưởng chế biến nếu có trong assembly
                var craftingType = Type.GetType("LumiWorld.Economy.Crafting.CraftingCatalog, Assembly-CSharp");
                if (craftingType != null)
                {
                    var prop = craftingType.GetProperty("All", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (prop != null && prop.GetValue(null) is System.Collections.IEnumerable list)
                    {
                        foreach (var item in list)
                        {
                            if (item == null) continue;
                            var catProp = item.GetType().GetField("category") ?? (System.Reflection.MemberInfo)item.GetType().GetProperty("category");
                            object catVal = catProp is System.Reflection.FieldInfo fi ? fi.GetValue(item) : (catProp is System.Reflection.PropertyInfo pi ? pi.GetValue(item) : null);
                            if (catVal != null && catVal.ToString() == "Food")
                            {
                                var outProp = item.GetType().GetField("outputResource") ?? (System.Reflection.MemberInfo)item.GetType().GetProperty("outputResource");
                                object outVal = outProp is System.Reflection.FieldInfo ofi ? ofi.GetValue(item) : (outProp is System.Reflection.PropertyInfo opi ? opi.GetValue(item) : null);
                                if (outVal is ResourceData rd && !string.IsNullOrEmpty(rd.resourceID) && ids.Add(rd.resourceID))
                                {
                                    foods.Add(new CreatureFoodRule(rd.resourceID, rawBaseSatiety * 1.5));
                                }
                            }
                        }
                    }
                }

                var diets = new List<SpeciesDietRule>();
                var configuredSpecies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var entry in speciesDiets ?? new List<SpeciesDietSettings>())
                {
                    if (entry == null) throw new ArgumentException("Species Diets có dòng trống.");
                    if (!string.IsNullOrWhiteSpace(entry.speciesId))
                        configuredSpecies.Add(entry.speciesId);
                    diets.Add(new SpeciesDietRule(entry.speciesId, entry.allowedFoodIds,
                        entry.favoriteFoodIds, entry.favoriteMultiplier,
                        entry.dislikedFoodIds, entry.dislikedMultiplier));
                }

                if (useDefaultSpeciesDiets)
                {
                    IEnumerable<string> speciesPool = defaultSpeciesIds ?? DefaultSpeciesDietProfiles.Keys;
                    foreach (string speciesId in speciesPool)
                    {
                        if (string.IsNullOrWhiteSpace(speciesId) || !configuredSpecies.Add(speciesId)) continue;
                        if (!DefaultSpeciesDietProfiles.TryGetValue(speciesId, out var prof)) continue;
                        var favs = FilterExisting(prof.fav, ids);
                        var dislikes = FilterExisting(prof.dislike, ids);
                        if (favs.Count > 0 || dislikes.Count > 0)
                            diets.Add(new SpeciesDietRule(speciesId, null, favs, 2.0, dislikes, 0.5));
                    }
                }

                rules = new CreatureFoodRules(foods, diets);
                reason = string.Empty; return true;
            }
            catch (ArgumentException exception) { reason = exception.Message; return false; }
        }

        private static List<string> FilterExisting(string[] candidateIds, HashSet<string> validIds)
        {
            var result = new List<string>();
            if (candidateIds == null || validIds == null) return result;
            foreach (string id in candidateIds)
                if (validIds.Contains(id)) result.Add(id);
            return result;
        }
    }
}
