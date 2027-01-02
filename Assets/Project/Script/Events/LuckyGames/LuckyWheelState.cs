using System;
using UnityEngine;

namespace LumiWorld.Events.LuckyGames
{
    public enum WheelPrizeKind
    {
        LoseTurn = 0,
        ExtraSpin = 1,
        Coins = 2,
        CommonCreature = 3,
        BiomeCard = 4,
        WeatherCard = 5,
        SpecialCard = 6,
        Gems = 7,
        EpicCard = 8,
        LegendCard = 9
    }

    public readonly struct WheelSliceDef
    {
        public readonly WheelPrizeKind Kind;
        public readonly string ShortLabel;
        public readonly float HiddenWeight; // Hidden probability weight (Epic/Legend/Gems kept ultra-low!)

        public WheelSliceDef(WheelPrizeKind kind, string shortLabel, float hiddenWeight)
        {
            Kind = kind;
            ShortLabel = shortLabel;
            HiddenWeight = hiddenWeight;
        }
    }

    [Serializable]
    public sealed class LuckyWheelSaveData
    {
        public string LastDate = "";
        public int SpinsAvailable = 0;
        public bool ClaimedLoginSpin = false;
        public bool ClaimedPlay15mSpin = false;
        public float PlayedSecondsToday = 0f;
        // Thưởng đã quay ra nhưng chưa nhận: lưu cùng lúc trừ lượt nên tắt game giữa chừng không mất
        public bool HasPendingPrize = false;
        public int PendingSlice = 0;
        public string PendingCardId = "";
        public string PendingRewardId = "";
    }

    /// <summary>
    /// Persistent realtime state for Lucky Wheel:
    /// - 2 Daily Spins earned from: (1) Daily Login + (2) 15 Minutes Realtime Playtime
    /// - 10-slice weighted RNG with hidden ultra-low odds for Gems, Epic, and Legend cards.
    /// </summary>
    public static class LuckyWheelState
    {
        public const float RequiredPlaySeconds = 900f; // 15 minutes realtime!
        private const string PrefKey = "LumiWorld.Event.LuckyWheel.v1";

        private static LuckyWheelSaveData cached;
        private static string owner;
        private static float unsavedPlayAccumulator;
        public static event Action Changed;

        public static readonly WheelSliceDef[] Slices =
        {
            new WheelSliceDef(WheelPrizeKind.LoseTurn,       "Lose Turn",    20.0f),
            new WheelSliceDef(WheelPrizeKind.ExtraSpin,      "+1 Spin",      14.0f),
            new WheelSliceDef(WheelPrizeKind.Coins,          "500 Coins",    24.0f),
            new WheelSliceDef(WheelPrizeKind.CommonCreature, "Creature",     15.0f),
            new WheelSliceDef(WheelPrizeKind.BiomeCard,      "Biome Card",   10.0f),
            new WheelSliceDef(WheelPrizeKind.WeatherCard,    "Weather",       7.0f),
            new WheelSliceDef(WheelPrizeKind.SpecialCard,    "Special",       6.5f),
            new WheelSliceDef(WheelPrizeKind.Gems,           "1,000 Coins",   2.0f), // Hidden low rate jackpot
            new WheelSliceDef(WheelPrizeKind.EpicCard,       "Epic Card",     1.2f), // Hidden ultra-low rate
            new WheelSliceDef(WheelPrizeKind.LegendCard,     "Legend Card",   0.3f)  // Hidden ultra-low rate
        };

        public static LuckyWheelSaveData Data
        {
            get
            {
                if (cached == null || owner != EventClock.Owner) Load();
                EnsureDailyReset();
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
                try { cached = JsonUtility.FromJson<LuckyWheelSaveData>(raw); }
                catch { cached = null; }
            }
            if (cached == null) cached = new LuckyWheelSaveData();
        }

        private static void EnsureDailyReset()
        {
            if (cached == null) return;
            if (EventClock.IsNewDay(cached.LastDate))
            {
                cached.LastDate = EventClock.Today;
                cached.ClaimedLoginSpin = false;
                cached.ClaimedPlay15mSpin = false;
                cached.PlayedSecondsToday = 0f;
                Save();
            }
        }

        public static void Save()
        {
            if (cached == null) return;
            PlayerPrefs.SetString(EventClock.AccountKey(PrefKey, owner), JsonUtility.ToJson(cached));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void TickRealtimePlaytime(float unscaledDt)
        {
            var d = Data;
            if (d.ClaimedPlay15mSpin || d.PlayedSecondsToday >= RequiredPlaySeconds) return;
            d.PlayedSecondsToday = Mathf.Min(RequiredPlaySeconds, d.PlayedSecondsToday + Mathf.Max(0f, unscaledDt));
            unsavedPlayAccumulator += unscaledDt;
            if (unsavedPlayAccumulator >= 10f || d.PlayedSecondsToday >= RequiredPlaySeconds)
            {
                unsavedPlayAccumulator = 0f;
                Save();
            }
        }

        public static bool CanClaimLoginSpin => !Data.ClaimedLoginSpin;
        public static bool CanClaimPlay15mSpin => !Data.ClaimedPlay15mSpin && Data.PlayedSecondsToday >= RequiredPlaySeconds;
        public static bool HasAnyAlert => Data.HasPendingPrize || CanClaimLoginSpin || CanClaimPlay15mSpin || Data.SpinsAvailable > 0;

        public static bool TryClaimLoginSpin(out string msg)
        {
            var d = Data;
            if (d.ClaimedLoginSpin) { msg = "Already claimed today's Login Spin!"; return false; }
            d.ClaimedLoginSpin = true;
            d.SpinsAvailable++;
            Save();
            msg = "Daily Login completed! Received +1 Lucky Spin!";
            return true;
        }

        public static bool TryClaimPlay15mSpin(out string msg)
        {
            var d = Data;
            if (d.ClaimedPlay15mSpin) { msg = "Already claimed today's 15-min Spin!"; return false; }
            if (d.PlayedSecondsToday < RequiredPlaySeconds)
            {
                var rem = TimeSpan.FromSeconds(RequiredPlaySeconds - d.PlayedSecondsToday);
                msg = $"Play {rem.Minutes:D2}:{rem.Seconds:D2} more to unlock this spin!";
                return false;
            }
            d.ClaimedPlay15mSpin = true;
            d.SpinsAvailable++;
            Save();
            msg = "15 Minutes Playtime completed! Received +1 Lucky Spin!";
            return true;
        }

        public static bool TryConsumeSpinAndRollSlice(out int sliceIndex)
        {
            var d = Data;
            if (d.SpinsAvailable <= 0 || d.HasPendingPrize) { sliceIndex = 0; return false; }
            d.SpinsAvailable--;

            float totalW = 0f;
            for (int i = 0; i < Slices.Length; i++) totalW += Slices[i].HiddenWeight;
            float roll = UnityEngine.Random.Range(0f, totalW);
            float acc = 0f;
            sliceIndex = 0;
            for (int i = 0; i < Slices.Length; i++)
            {
                acc += Slices[i].HiddenWeight;
                if (roll <= acc) { sliceIndex = i; break; }
            }

            var kind = Slices[sliceIndex].Kind;
            CardData card = IsCardPrize(kind) ? EventRewardGrantHelper.PickRandomCardByCategory(FilterOf(kind)) : null;
            d.HasPendingPrize = kind != WheelPrizeKind.LoseTurn;
            d.PendingSlice = sliceIndex;
            d.PendingCardId = card != null ? card.EffectiveCardId : "";
            d.PendingRewardId = d.HasPendingPrize ? Guid.NewGuid().ToString("N") : "";
            Save();
            return true;
        }

        private static bool IsCardPrize(WheelPrizeKind kind) =>
            kind != WheelPrizeKind.LoseTurn && kind != WheelPrizeKind.ExtraSpin && kind != WheelPrizeKind.Coins && kind != WheelPrizeKind.Gems;

        private static CardCategoryFilter FilterOf(WheelPrizeKind kind) =>
            kind == WheelPrizeKind.EpicCard ? CardCategoryFilter.EpicCard
            : kind == WheelPrizeKind.LegendCard ? CardCategoryFilter.LegendCard
            : kind == WheelPrizeKind.BiomeCard ? CardCategoryFilter.BiomeCard
            : kind == WheelPrizeKind.WeatherCard ? CardCategoryFilter.WeatherCard
            : kind == WheelPrizeKind.SpecialCard ? CardCategoryFilter.SpecialCard
            : CardCategoryFilter.CommonCreature;

        /// <summary>Cấp phần thưởng đang chờ đúng một lần. Trả false (và giữ lại) khi tay bài chưa nhận được thẻ.</summary>
        public static bool TryGrantPendingPrize()
        {
            var d = Data;
            if (!d.HasPendingPrize) return false;
            var kind = Slices[Mathf.Clamp(d.PendingSlice, 0, Slices.Length - 1)].Kind;
            if (kind == WheelPrizeKind.ExtraSpin) d.SpinsAvailable++;
            else
            {
                if (string.IsNullOrEmpty(d.PendingRewardId)) // thưởng chờ của bản cũ
                {
                    d.PendingRewardId = Guid.NewGuid().ToString("N");
                    Save();
                }
                int coins = kind == WheelPrizeKind.Coins ? 500 : kind == WheelPrizeKind.Gems ? 1000
                    : string.IsNullOrEmpty(d.PendingCardId) ? 400 : 0;
                if (!EventRewardGrantHelper.TrySaveLuckyReward(d.PendingRewardId, true, coins, d.PendingCardId)) return false;
            }
            d.HasPendingPrize = false;
            d.PendingCardId = "";
            d.PendingRewardId = "";
            Save();
            return true;
        }

        /// <summary>Nội dung hộp thoại cho kết quả vừa quay (hoặc phần thưởng còn chờ từ lần trước).</summary>
        public static void DescribePrize(int sliceIndex, out string title, out string detail, out Sprite icon)
        {
            var slice = Slices[Mathf.Clamp(sliceIndex, 0, Slices.Length - 1)];
            switch (slice.Kind)
            {
                case WheelPrizeKind.LoseTurn:
                    title = "Better Luck Next Spin!";
                    detail = "You landed on Lose Turn. Try again on your next spin!";
                    icon = null;
                    return;

                case WheelPrizeKind.ExtraSpin:
                    title = "Bonus Free Spin!";
                    detail = "You won +1 Extra Spin! Click Claim to spin again right now!";
                    icon = Resources.Load<Sprite>("Events/LuckyGames/Icon_LuckyWheel");
                    return;

                case WheelPrizeKind.Coins:
                    title = "Gold Coins Won!";
                    detail = "You won +500 Gold Coins! Click Claim to add to your wallet.";
                    icon = EconomyHUD.CoinSprite;
                    return;

                case WheelPrizeKind.Gems:
                    title = "Jackpot Coins Won!";
                    detail = "Lucky hit! +1,000 Gold Coins ready to claim!";
                    icon = EconomyHUD.CoinSprite;
                    return;

                default:
                    CardData picked = EventRewardGrantHelper.FindCardByIdOrName(Data.PendingCardId);
                    if (picked != null)
                    {
                        string cardName = !string.IsNullOrEmpty(picked.cardName) ? picked.cardName : picked.name;
                        title = $"{slice.ShortLabel} Won!";
                        detail = $"You won <b>{cardName}</b>!\nClick Claim to add it directly to your Hand!";
                        icon = picked.cardImage;
                    }
                    else if (!string.IsNullOrEmpty(Data.PendingCardId))
                    {
                        title = $"{slice.ShortLabel} Won!";
                        detail = "Your card is still pending. Return to your island to claim it.";
                        icon = null;
                    }
                    else
                    {
                        title = "Bonus Coins Won!";
                        detail = "You won +400 Gold Coins! Click Claim to receive.";
                        icon = EconomyHUD.CoinSprite;
                    }
                    return;
            }
        }
    }
}
