using System;

namespace LumiWorld.Acs
{
    public sealed class CreatureFeedPreview
    {
        public string IndividualId { get; internal set; }
        public string ResourceId { get; internal set; }
        public int Required { get; internal set; }
        public long Available { get; internal set; }
        public double EstimatedEatingSeconds { get; internal set; }
        public double EffectiveSatietyPerUnit { get; internal set; }
        public CreatureFoodPreference Preference { get; internal set; }
        public bool IsFavorite { get; internal set; }
        public bool IsDisliked { get; internal set; }
        public bool CanFeed { get; internal set; }
        public string Reason { get; internal set; }
    }

    public static class CreatureFeedingService
    {
        public static CreatureFeedPreview Preview(CreatureCareView state, CreatureFoodChoice food,
            long available, double unitsPerSecond)
        {
            var pref = food != null ? food.Preference : CreatureFoodPreference.Normal;
            var result = new CreatureFeedPreview
            {
                IndividualId = state?.IndividualId,
                ResourceId = food?.ResourceId,
                Available = available,
                EffectiveSatietyPerUnit = food != null ? food.SatietyPerUnit : 0,
                Preference = pref,
                IsFavorite = pref == CreatureFoodPreference.Favorite,
                IsDisliked = pref == CreatureFoodPreference.Disliked
            };
            result.Reason = state == null ? "Creature not found." :
                state.Satiety >= 100 ? "Already full." :
                state.Status == CreatureHungerStatus.Eating ? state.WaitingForFood ?
                    "Waiting for more suitable food." : "Already eating." :
                food == null || available <= 0 ? "No suitable food in its stock." : "Ready to eat.";
            if (state != null && food != null)
            {
                result.Required = (int)Math.Min(int.MaxValue, Math.Ceiling(Math.Max(0, 100 - state.Satiety) / food.SatietyPerUnit - 1e-9));
                result.EstimatedEatingSeconds = result.Required / unitsPerSecond;
            }
            result.CanFeed = state != null && state.Status != CreatureHungerStatus.Eating &&
                state.Satiety < 100 && food != null && available > 0;
            return result;
        }
    }
}
