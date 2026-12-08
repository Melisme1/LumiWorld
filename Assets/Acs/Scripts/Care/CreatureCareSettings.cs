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
        [Tooltip("Seed để test, giữ reference cũ nếu đã gán. Chỉ dùng món ăn đã chế biến (CraftingCategory.Food).")]
        public ResourceData food;
        public string fallbackFoodResourceId = "resource.leafwood.tender_leaves_crispy";
        [Min(1)] public int seedFoodUnitsToFull = 5;
        public List<CreatureFoodSettings> additionalFoods = new List<CreatureFoodSettings>();
        public bool useDefaultSpeciesDiets = true;
        public List<SpeciesDietSettings> speciesDiets = new List<SpeciesDietSettings>();
        public string FoodResourceId => food != null ? food.resourceID : fallbackFoodResourceId;

        private const string FoodCrispyLeaves = "resource.leafwood.tender_leaves_crispy";
        private const string FoodDaisyPollenBites = "resource.bloomfield.daisy_pollen_bites";
        private const string FoodToastedLichenCrisps = "resource.windheath.toasted_lichen_crisps";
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
                { "caterpillar", (new[] { FoodDaisyPollenBites, FoodDriedRaspberries, FoodHoneyAcorns, FoodBerryNutCake }, new[] { FoodToastedLichenCrisps, FoodDriedBlueberries }) },
                { "petaluff", (new[] { FoodDaisyPollenBites, FoodDriedRaspberries, FoodHoneyAcorns, FoodBerryNutCake }, new[] { FoodToastedLichenCrisps, FoodDriedBlueberries }) },
                { "flowerdog", (new[] { FoodDaisyPollenBites, FoodRoastedAcorns, FoodHoneyAcorns, FoodBerryNutCake }, new[] { FoodToastedLichenCrisps, FoodDriedRaspberries }) },
                { "dandrift", (new[] { FoodDaisyPollenBites, FoodRoastedAcorns, FoodHoneyAcorns, FoodBerryNutCake }, new[] { FoodToastedLichenCrisps, FoodDriedRaspberries }) },
                { "florawisp", (new[] { FoodDaisyPollenBites, FoodHoneyAcorns, FoodBerryNutCake }, new[] { FoodToastedLichenCrisps, FoodRoastedAcorns }) },
                { "bloomhorn", (new[] { FoodDaisyPollenBites, FoodDriedBlueberries, FoodBerryNutCake }, new[] { FoodCrispyLeaves }) },
                { "breezehorn", (new[] { FoodDaisyPollenBites, FoodToastedLichenCrisps, FoodBerryNutCake }, new[] { FoodDriedRaspberries }) },
                // Leafwood
                { "flyingsquirrel", (new[] { FoodCrispyLeaves, FoodRoastedAcorns, FoodHoneyAcorns }, new[] { FoodToastedLichenCrisps, FoodDriedBlueberries }) },
                { "spriglide", (new[] { FoodCrispyLeaves, FoodRoastedAcorns, FoodHoneyAcorns }, new[] { FoodToastedLichenCrisps, FoodDriedBlueberries }) },
                { "braluff", (new[] { FoodCrispyLeaves, FoodRoastedAcorns, FoodDaisyPollenBites, FoodBerryNutCake }, new[] { FoodToastedLichenCrisps, FoodDriedBlueberries }) },
                { "deer", (new[] { FoodCrispyLeaves, FoodDriedRaspberries, FoodDriedFruitMix }, new[] { FoodToastedLichenCrisps, FoodRoastedAcorns }) },
                { "bramblet", (new[] { FoodCrispyLeaves, FoodDriedRaspberries, FoodDriedFruitMix }, new[] { FoodToastedLichenCrisps, FoodRoastedAcorns }) },
                { "grasshopper", (new[] { FoodCrispyLeaves, FoodDriedRaspberries, FoodDaisyPollenBites }, new[] { FoodRoastedAcorns, FoodHoneyAcorns }) },
                { "frondle", (new[] { FoodCrispyLeaves, FoodDriedRaspberries, FoodDaisyPollenBites }, new[] { FoodRoastedAcorns, FoodHoneyAcorns }) },
                { "pinepang", (new[] { FoodRoastedAcorns, FoodHoneyAcorns, FoodCrispyLeaves }, new[] { FoodDaisyPollenBites, FoodDriedBlueberries }) },
                { "sylvaegis", (new[] { FoodCrispyLeaves, FoodHoneyAcorns, FoodBerryNutCake }, new[] { FoodDriedBlueberries }) },
                { "featherglide", (new[] { FoodCrispyLeaves, FoodRoastedAcorns, FoodDriedBlueberries, FoodBerryNutCake }, new[] { FoodDaisyPollenBites }) },
                // Windheath
                { "peacock", (new[] { FoodToastedLichenCrisps, FoodDriedBlueberries, FoodDriedFruitMix }, new[] { FoodCrispyLeaves, FoodRoastedAcorns }) },
                { "galume", (new[] { FoodToastedLichenCrisps, FoodDriedBlueberries, FoodDriedFruitMix }, new[] { FoodCrispyLeaves, FoodRoastedAcorns }) },
                { "highlandcow", (new[] { FoodToastedLichenCrisps, FoodDriedBlueberries, FoodBerryNutCake }, new[] { FoodCrispyLeaves, FoodDriedRaspberries }) },
                { "heathorn", (new[] { FoodToastedLichenCrisps, FoodDriedBlueberries, FoodBerryNutCake }, new[] { FoodCrispyLeaves, FoodDriedRaspberries }) },
                { "cow", (new[] { FoodToastedLichenCrisps, FoodDriedBlueberries, FoodBerryNutCake }, new[] { FoodCrispyLeaves, FoodDriedRaspberries }) },
                { "silenepuff", (new[] { FoodToastedLichenCrisps, FoodDriedBlueberries, FoodDriedFruitMix }, new[] { FoodRoastedAcorns }) },
                { "prismagale", (new[] { FoodToastedLichenCrisps, FoodDriedFruitMix, FoodBerryNutCake }, new[] { FoodCrispyLeaves }) },
                // Reedmarsh & Lilywater
                { "mudskipper", (new[] { FoodCrispyLeaves, FoodRoastedAcorns, FoodToastedLichenCrisps }, new[] { FoodDaisyPollenBites, FoodDriedBlueberries }) },
                { "reedle", (new[] { FoodCrispyLeaves, FoodRoastedAcorns, FoodToastedLichenCrisps }, new[] { FoodDaisyPollenBites, FoodDriedBlueberries }) },
                { "mossycrab", (new[] { FoodRoastedAcorns, FoodHoneyAcorns, FoodToastedLichenCrisps }, new[] { FoodDaisyPollenBites, FoodDriedRaspberries }) },
                { "crab", (new[] { FoodRoastedAcorns, FoodHoneyAcorns, FoodToastedLichenCrisps }, new[] { FoodDaisyPollenBites, FoodDriedRaspberries }) },
                { "craggle", (new[] { FoodRoastedAcorns, FoodHoneyAcorns, FoodToastedLichenCrisps }, new[] { FoodDaisyPollenBites, FoodDriedRaspberries }) },
                { "lotusswan", (new[] { FoodDaisyPollenBites, FoodDriedBlueberries, FoodDriedFruitMix }, new[] { FoodToastedLichenCrisps, FoodRoastedAcorns }) },
                { "swan", (new[] { FoodDaisyPollenBites, FoodDriedBlueberries, FoodDriedFruitMix }, new[] { FoodToastedLichenCrisps, FoodRoastedAcorns }) },
                { "lotelle", (new[] { FoodDaisyPollenBites, FoodDriedBlueberries, FoodDriedFruitMix }, new[] { FoodToastedLichenCrisps, FoodRoastedAcorns }) },
                { "dragonfly", (new[] { FoodDaisyPollenBites, FoodDriedRaspberries, FoodDriedFruitMix }, new[] { FoodRoastedAcorns, FoodHoneyAcorns }) },
                { "iriwing", (new[] { FoodDaisyPollenBites, FoodDriedRaspberries, FoodDriedFruitMix }, new[] { FoodRoastedAcorns, FoodHoneyAcorns }) },
                { "koipetal", (new[] { FoodDaisyPollenBites, FoodDriedFruitMix, FoodBerryNutCake }, new[] { FoodRoastedAcorns }) },
                { "lotriv", (new[] { FoodDaisyPollenBites, FoodDriedBlueberries, FoodDriedFruitMix }, new[] { FoodRoastedAcorns }) },
                { "seraphin", (new[] { FoodDaisyPollenBites, FoodDriedFruitMix, FoodBerryNutCake }, new[] { FoodToastedLichenCrisps }) },
                // Streamstone & Rainleaf
                { "otter", (new[] { FoodDriedBlueberries, FoodDriedFruitMix, FoodBerryNutCake }, new[] { FoodCrispyLeaves, FoodRoastedAcorns }) },
                { "rivlet", (new[] { FoodDriedBlueberries, FoodDriedFruitMix, FoodBerryNutCake }, new[] { FoodCrispyLeaves, FoodRoastedAcorns }) },
                { "capybara", (new[] { FoodCrispyLeaves, FoodDaisyPollenBites, FoodDriedFruitMix }, new[] { FoodToastedLichenCrisps, FoodDriedBlueberries }) },
                { "pebbara", (new[] { FoodCrispyLeaves, FoodDaisyPollenBites, FoodDriedFruitMix }, new[] { FoodToastedLichenCrisps, FoodDriedBlueberries }) },
                { "rilljay", (new[] { FoodDriedBlueberries, FoodDriedRaspberries, FoodDriedFruitMix }, new[] { FoodRoastedAcorns }) },
                { "karstshell", (new[] { FoodToastedLichenCrisps, FoodRoastedAcorns, FoodHoneyAcorns }, new[] { FoodDaisyPollenBites }) },
                { "grassfox", (new[] { FoodRoastedAcorns, FoodHoneyAcorns, FoodBerryNutCake }, new[] { FoodCrispyLeaves, FoodDriedBlueberries }) },
                { "fox", (new[] { FoodRoastedAcorns, FoodHoneyAcorns, FoodBerryNutCake }, new[] { FoodCrispyLeaves, FoodDriedBlueberries }) },
                { "fernkin", (new[] { FoodRoastedAcorns, FoodHoneyAcorns, FoodBerryNutCake }, new[] { FoodCrispyLeaves, FoodDriedBlueberries }) },
                { "blossomfrog", (new[] { FoodCrispyLeaves, FoodDaisyPollenBites, FoodDriedRaspberries }, new[] { FoodToastedLichenCrisps, FoodRoastedAcorns }) },
                { "puddleaf", (new[] { FoodCrispyLeaves, FoodDaisyPollenBites, FoodDriedRaspberries }, new[] { FoodToastedLichenCrisps, FoodRoastedAcorns }) },
                { "parrot", (new[] { FoodDriedBlueberries, FoodDriedFruitMix, FoodBerryNutCake }, new[] { FoodRoastedAcorns, FoodCrispyLeaves }) },
                { "heliko", (new[] { FoodDriedBlueberries, FoodDriedFruitMix, FoodBerryNutCake }, new[] { FoodRoastedAcorns, FoodCrispyLeaves }) },
                { "fernbara", (new[] { FoodCrispyLeaves, FoodHoneyAcorns, FoodDriedFruitMix }, new[] { FoodToastedLichenCrisps }) },
                { "raincroak", (new[] { FoodCrispyLeaves, FoodDriedRaspberries, FoodDriedFruitMix }, new[] { FoodRoastedAcorns }) },
                { "quetzalcroak", (new[] { FoodDriedFruitMix, FoodHoneyAcorns, FoodBerryNutCake }, new[] { FoodToastedLichenCrisps }) },
                { "tropiflora", (new[] { FoodDaisyPollenBites, FoodDriedFruitMix, FoodBerryNutCake }, new[] { FoodRoastedAcorns }) },
                { "mossgarg", (new[] { FoodRoastedAcorns, FoodHoneyAcorns, FoodBerryNutCake }, new[] { FoodDaisyPollenBites }) },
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

                // Chỉ chấp nhận món ăn chế biến (CraftingCategory.Food), tách biệt hoàn toàn với nguyên liệu khai thác thô.
                // Cân bằng độ no chuẩn (với seedFoodUnitsToFull = 5 -> rawBaseSatiety = 20): T1 = 20%, T2 = 35%, T3 = 60%.
                (string id, double satiety)[] knownFoods = new[]
                {
                    (FoodCrispyLeaves, rawBaseSatiety),
                    (FoodDaisyPollenBites, rawBaseSatiety),
                    (FoodToastedLichenCrisps, rawBaseSatiety),
                    (FoodRoastedAcorns, rawBaseSatiety),
                    (FoodDriedRaspberries, rawBaseSatiety),
                    (FoodDriedBlueberries, rawBaseSatiety),
                    (FoodDriedFruitMix, rawBaseSatiety * 1.75),
                    (FoodHoneyAcorns, rawBaseSatiety * 1.75),
                    (FoodBerryNutCake, rawBaseSatiety * 3.0)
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
                                    foods.Add(new CreatureFoodRule(rd.resourceID, rawBaseSatiety));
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
