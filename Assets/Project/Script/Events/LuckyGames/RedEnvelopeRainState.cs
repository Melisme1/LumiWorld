using System;
using System.Collections.Generic;
using UnityEngine;

namespace LumiWorld.Events.LuckyGames
{
    [Serializable]
    public sealed class RedEnvelopeRainSaveData
    {
        public string LastPlayedDate = "";
        public int BestCatchCount = 0;
        // Phần đã hứng được nhưng chưa nhận: lưu ngay từng bao nên tắt game giữa chừng không mất
        public int PendingCoins = 0;
        public List<string> PendingCardIds = new List<string>();
        public string PendingRewardId = "";
    }

    /// <summary>
    /// Realtime 1-play-per-day persistence and weighted reward roller for
    /// God of Wealth (Than Tai) Red Envelope Rain (30s minigame).
    /// </summary>
    public static class RedEnvelopeRainState
    {
        private const string PrefKey = "LumiWorld.Event.RedEnvelopeRain.v1";
        private static RedEnvelopeRainSaveData cached;
        private static string owner;
        public static event Action Changed;

        public static RedEnvelopeRainSaveData Data
        {
            get
            {
                if (cached == null || owner != EventClock.Owner) Load();
                return cached;
            }
        }

        private static void Load()
        {
            owner = EventClock.Owner;
            cached = null;
            string raw = PlayerPrefs.GetString(EventClock.AccountKey(PrefKey, owner), "");
            if (!string.IsNullOrEmpty(raw))
            {
                try { cached = JsonUtility.FromJson<RedEnvelopeRainSaveData>(raw); }
                catch { cached = null; }
            }
            if (cached == null) cached = new RedEnvelopeRainSaveData();
            if (cached.PendingCardIds == null) cached.PendingCardIds = new List<string>();
        }

        public static void Save()
        {
            if (cached == null) return;
            PlayerPrefs.SetString(EventClock.AccountKey(PrefKey, owner), JsonUtility.ToJson(cached));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static bool HasPending => Data.PendingCoins > 0 || Data.PendingCardIds.Count > 0;
        public static bool CanPlayToday() => !HasPending && EventClock.IsNewDay(Data.LastPlayedDate);

        /// <summary>Tính lượt chơi ngay khi bắt đầu, để không chơi lại được bằng cách tắt game giữa chừng.</summary>
        public static void MarkPlayedToday()
        {
            Data.LastPlayedDate = EventClock.Today;
            Save();
        }

        public static void AddCatch(int caughtCount, int coins, CardData card)
        {
            var d = Data;
            if (caughtCount > d.BestCatchCount) d.BestCatchCount = caughtCount;
            d.PendingCoins += coins;
            if (card != null) d.PendingCardIds.Add(card.EffectiveCardId);
            Save();
        }

        /// <summary>Cấp phần đang chờ. Thẻ chưa cấp được thì giữ lại, trả false.</summary>
        public static bool TryGrantPending()
        {
            var d = Data;
            if (!HasPending) return true;
            if (string.IsNullOrEmpty(d.PendingRewardId))
            {
                d.PendingRewardId = Guid.NewGuid().ToString("N");
                Save();
            }
            // Luôn xử lý Coins trước rồi lấy từng thẻ từ cuối danh sách. Không vượt qua món ghi lỗi.
            while (d.PendingCoins > 0 || d.PendingCardIds.Count > 0)
            {
                int last = d.PendingCardIds.Count - 1;
                string cardId = d.PendingCoins > 0 ? null : d.PendingCardIds[last];
                if (!EventRewardGrantHelper.TrySaveLuckyReward(d.PendingRewardId, false, d.PendingCoins, cardId)) return false;
                if (d.PendingCoins > 0) d.PendingCoins = 0;
                else d.PendingCardIds.RemoveAt(last);
                d.PendingRewardId = d.PendingCardIds.Count > 0 ? Guid.NewGuid().ToString("N") : "";
                Save();
            }
            return true;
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
