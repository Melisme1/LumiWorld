using System;
using UnityEngine;

namespace LumiWorld.Events.LuckyGames
{
    [Serializable]
    public sealed class RedEnvelopeRainSaveData
    {
        public string LastPlayedDate = "";
        public int BestCatchCount = 0;
    }

    /// <summary>
    /// Realtime 1-play-per-day persistence and weighted reward roller for
    /// God of Wealth (Than Tai) Red Envelope Rain (30s minigame).
    /// </summary>
    public static class RedEnvelopeRainState
    {
        private const string PrefKey = "LumiWorld.Event.RedEnvelopeRain.v1";
        private static RedEnvelopeRainSaveData cached;
        public static event Action Changed;

        public static RedEnvelopeRainSaveData Data
        {
            get
            {
                if (cached == null) Load();
                return cached;
            }
        }

        private static void Load()
        {
            string raw = PlayerPrefs.GetString(PrefKey, "");
            if (!string.IsNullOrEmpty(raw))
            {
                try { cached = JsonUtility.FromJson<RedEnvelopeRainSaveData>(raw); }
                catch { cached = null; }
            }
            if (cached == null) cached = new RedEnvelopeRainSaveData();
        }

        public static void Save()
        {
            if (cached == null) return;
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(cached));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static bool CanPlayToday()
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            return !string.Equals(Data.LastPlayedDate, today, StringComparison.Ordinal);
        }

        public static void MarkPlayedToday(int caughtCount)
        {
            var d = Data;
            d.LastPlayedDate = DateTime.Now.ToString("yyyy-MM-dd");
            if (caughtCount > d.BestCatchCount) d.BestCatchCount = caughtCount;
            Save();
        }

        /// <summary>
        /// Rolls a single envelope reward:
        /// Coins (~62% highest rate!), Biome Card (~14%), Special Card (~12%), Common Creature (~12%).
        /// Gold envelopes give higher coins and slightly better card chance.
        /// </summary>
        public static void RollEnvelopeDrop(bool isGold, out int coins, out CardData card)
        {
            coins = 0;
            card = null;
            float roll = UnityEngine.Random.Range(0f, 100f);
            float coinCutoff = isGold ? 52f : 66f;

            if (roll < coinCutoff)
            {
                coins = isGold ? 120 : 40;
                return;
            }

            float cardRoll = (roll - coinCutoff) / (100f - coinCutoff); // 0..1
            CardCategoryFilter filter = cardRoll < 0.37f ? CardCategoryFilter.BiomeCard
                : cardRoll < 0.69f ? CardCategoryFilter.SpecialCard
                : CardCategoryFilter.CommonCreature;

            card = EventRewardGrantHelper.PickRandomCardByCategory(filter);
            if (card == null)
                coins = isGold ? 100 : 40;
        }
    }
}
