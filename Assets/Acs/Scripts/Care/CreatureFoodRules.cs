using System;
using System.Collections.Generic;

namespace LumiWorld.Acs
{
    public enum CreatureFoodPreference
    {
        Normal = 0,
        Favorite = 1,
        Disliked = 2
    }

    public sealed class CreatureFoodRule
    {
        public string ResourceId { get; }
        public double SatietyPerUnit { get; }
        public CreatureFoodRule(string resourceId, double satietyPerUnit)
        {
            if (string.IsNullOrWhiteSpace(resourceId)) throw new ArgumentException("Food ID is required.");
            CreatureCareRules.Positive(satietyPerUnit);
            ResourceId = resourceId; SatietyPerUnit = satietyPerUnit;
        }
    }

    public sealed class SpeciesDietRule
    {
        public string SpeciesId { get; }
        public IReadOnlyList<string> AllowedFoods { get; }
        public IReadOnlyList<string> FavoriteFoods { get; }
        public IReadOnlyList<string> DislikedFoods { get; }
        public double FavoriteMultiplier { get; }
        public double DislikedMultiplier { get; }

        public SpeciesDietRule(string speciesId, IEnumerable<string> allowedFoods,
            IEnumerable<string> favoriteFoods, double favoriteMultiplier,
            IEnumerable<string> dislikedFoods = null, double dislikedMultiplier = 0.5)
        {
            if (string.IsNullOrWhiteSpace(speciesId)) throw new ArgumentException("Species ID is required.");
            CreatureCareRules.Positive(favoriteMultiplier);
            if (favoriteMultiplier <= 1) throw new ArgumentException("Favorite multiplier must be greater than one.");
            CreatureCareRules.Positive(dislikedMultiplier);
            if (dislikedMultiplier >= 1) throw new ArgumentException("Disliked multiplier must be less than one.");
            SpeciesId = speciesId;
            AllowedFoods = new List<string>(allowedFoods ?? Array.Empty<string>()).AsReadOnly();
            FavoriteFoods = new List<string>(favoriteFoods ?? Array.Empty<string>()).AsReadOnly();
            DislikedFoods = new List<string>(dislikedFoods ?? Array.Empty<string>()).AsReadOnly();
            FavoriteMultiplier = favoriteMultiplier;
            DislikedMultiplier = dislikedMultiplier;
        }
    }

    public sealed class CreatureFoodChoice
    {
        public string ResourceId { get; }
        public double BaseSatietyPerUnit { get; }
        public double SatietyPerUnit { get; }
        public double Multiplier { get; }
        public CreatureFoodPreference Preference { get; }
        public bool IsFavorite => Preference == CreatureFoodPreference.Favorite;
        public bool IsDisliked => Preference == CreatureFoodPreference.Disliked;
        internal CreatureFoodChoice(string id, double baseSatiety, double satiety, double multiplier, CreatureFoodPreference preference)
        {
            ResourceId = id;
            BaseSatietyPerUnit = baseSatiety;
            SatietyPerUnit = satiety;
            Multiplier = multiplier;
            Preference = preference;
        }
    }

    // Immutable gameplay data. Unknown species use the catalog foods (seed/test default).
    // Empty AllowedFoods permits any food in the catalog; Favorite/Disliked apply multipliers.
    public sealed class CreatureFoodRules
    {
        public IReadOnlyList<CreatureFoodRule> Foods { get; }
        private readonly Dictionary<string, CreatureFoodRule> foodById = new Dictionary<string, CreatureFoodRule>(StringComparer.Ordinal);
        private readonly Dictionary<string, SpeciesDietRule> diets = new Dictionary<string, SpeciesDietRule>(StringComparer.OrdinalIgnoreCase);

        public CreatureFoodRules(IEnumerable<CreatureFoodRule> foods, IEnumerable<SpeciesDietRule> speciesDiets)
        {
            var list = new List<CreatureFoodRule>(foods ?? throw new ArgumentNullException(nameof(foods)));
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var food in list)
            {
                if (food == null || !ids.Add(food.ResourceId)) throw new ArgumentException("Food ID missing or duplicated.");
                foodById.Add(food.ResourceId, food);
            }
            list.Sort((a, b) => string.CompareOrdinal(a.ResourceId, b.ResourceId));
            Foods = list.AsReadOnly();
            foreach (var diet in speciesDiets ?? Array.Empty<SpeciesDietRule>())
            {
                if (diet == null || diets.ContainsKey(diet.SpeciesId)) throw new ArgumentException("Species diet missing or duplicated.");
                bool enforceWhitelist = diet.AllowedFoods.Count > 0;
                foreach (string id in diet.AllowedFoods)
                    if (!ids.Contains(id)) throw new ArgumentException("Allowed food is not in the food catalog: " + id);
                foreach (string id in diet.FavoriteFoods)
                {
                    if (!ids.Contains(id)) throw new ArgumentException("Favorite food is not in the food catalog: " + id);
                    if (enforceWhitelist && !Contains(diet.AllowedFoods, id)) throw new ArgumentException("Favorite food must also be allowed: " + id);
                }
                foreach (string id in diet.DislikedFoods)
                {
                    if (!ids.Contains(id)) throw new ArgumentException("Disliked food is not in the food catalog: " + id);
                    if (Contains(diet.FavoriteFoods, id)) throw new ArgumentException("Food cannot be both favorite and disliked: " + id);
                    if (enforceWhitelist && !Contains(diet.AllowedFoods, id)) throw new ArgumentException("Disliked food must also be allowed: " + id);
                }
                diets.Add(diet.SpeciesId, diet);
            }
        }

        public bool ContainsFood(string id) => !string.IsNullOrEmpty(id) && foodById.ContainsKey(id);

        public bool IsFoodAllowed(string speciesId, string resourceId)
        {
            if (!ContainsFood(resourceId)) return false;
            if (!TryGetDiet(speciesId, out var diet) || diet.AllowedFoods.Count == 0) return true;
            return Contains(diet.AllowedFoods, resourceId);
        }

        public CreatureFoodPreference GetPreference(string speciesId, string resourceId)
        {
            if (!TryGetDiet(speciesId, out var diet) || string.IsNullOrEmpty(resourceId))
                return CreatureFoodPreference.Normal;
            if (Contains(diet.FavoriteFoods, resourceId)) return CreatureFoodPreference.Favorite;
            if (Contains(diet.DislikedFoods, resourceId)) return CreatureFoodPreference.Disliked;
            return CreatureFoodPreference.Normal;
        }

        public CreatureFoodChoice EvaluateFood(string speciesId, string resourceId)
        {
            if (string.IsNullOrEmpty(resourceId) || !foodById.TryGetValue(resourceId, out var food))
                return null;
            if (!IsFoodAllowed(speciesId, resourceId))
                return null;
            CreatureFoodPreference pref = GetPreference(speciesId, resourceId);
            double mult = 1.0;
            if (TryGetDiet(speciesId, out var diet))
            {
                if (pref == CreatureFoodPreference.Favorite) mult = diet.FavoriteMultiplier;
                else if (pref == CreatureFoodPreference.Disliked) mult = diet.DislikedMultiplier;
            }
            return new CreatureFoodChoice(food.ResourceId, food.SatietyPerUnit, food.SatietyPerUnit * mult, mult, pref);
        }

        public CreatureFoodChoice Choose(string speciesId, Func<string, long> available)
            => Choose(speciesId, available, preferredFoodId: null, allowDislikedFallback: false);

        public CreatureFoodChoice Choose(string speciesId, Func<string, long> available, string preferredFoodId, bool allowDislikedFallback)
        {
            if (available == null) return null;
            if (!string.IsNullOrEmpty(preferredFoodId) && available(preferredFoodId) > 0)
            {
                var explicitChoice = EvaluateFood(speciesId, preferredFoodId);
                if (explicitChoice != null && (allowDislikedFallback || !explicitChoice.IsDisliked))
                    return explicitChoice;
            }

            CreatureFoodChoice normalFallback = null;
            CreatureFoodChoice dislikedFallback = null;
            foreach (var food in Foods)
            {
                if (available(food.ResourceId) <= 0) continue;
                var choice = EvaluateFood(speciesId, food.ResourceId);
                if (choice == null) continue;
                if (choice.Preference == CreatureFoodPreference.Favorite) return choice;
                if (choice.Preference == CreatureFoodPreference.Normal)
                {
                    if (normalFallback == null) normalFallback = choice;
                }
                else if (allowDislikedFallback && dislikedFallback == null)
                {
                    dislikedFallback = choice;
                }
            }
            return normalFallback ?? dislikedFallback;
        }

        private bool TryGetDiet(string speciesId, out SpeciesDietRule diet)
        {
            diet = null;
            return !string.IsNullOrEmpty(speciesId) && diets.TryGetValue(speciesId, out diet);
        }

        private static bool Contains(IReadOnlyList<string> values, string id)
        {
            foreach (string value in values)
                if (string.Equals(value, id, StringComparison.Ordinal)) return true;
            return false;
        }
    }
}
