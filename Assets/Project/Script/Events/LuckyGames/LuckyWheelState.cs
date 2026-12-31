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
                if (cached == null) Load();
                EnsureDailyReset();
                return cached;
            }
        }

        private static void Load()
        {
            string raw = PlayerPrefs.GetString(PrefKey, "");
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
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (!string.Equals(cached.LastDate, today, StringComparison.Ordinal))
            {
                cached.LastDate = today;
                cached.ClaimedLoginSpin = false;
                cached.ClaimedPlay15mSpin = false;
                cached.PlayedSecondsToday = 0f;
                Save();
            }
        }

        public static void Save()
        {
            if (cached == null) return;
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(cached));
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
        public static bool HasAnyAlert => CanClaimLoginSpin || CanClaimPlay15mSpin || Data.SpinsAvailable > 0;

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
            if (d.SpinsAvailable <= 0) { sliceIndex = 0; return false; }
            d.SpinsAvailable--;
            Save();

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
            return true;
        }

        public static void PreparePrizeForSlice(int sliceIndex, out string title, out string detail, out Sprite icon, out Action grantAction)
        {
            var slice = Slices[Mathf.Clamp(sliceIndex, 0, Slices.Length - 1)];
            switch (slice.Kind)
            {
                case WheelPrizeKind.LoseTurn:
                    title = "Better Luck Next Spin!";
                    detail = "You landed on Lose Turn. Try again on your next spin!";
                    icon = null;
                    grantAction = null;
                    return;

                case WheelPrizeKind.ExtraSpin:
                    title = "Bonus Free Spin!";
                    detail = "You won +1 Extra Spin! Click Claim to spin again right now!";
                    icon = Resources.Load<Sprite>("Events/LuckyGames/Icon_LuckyWheel");
                    grantAction = () => { Data.SpinsAvailable++; Save(); };
                    return;

                case WheelPrizeKind.Coins:
                    title = "Gold Coins Won!";
                    detail = "You won +500 Gold Coins! Click Claim to add to your wallet.";
                    icon = EconomyHUD.CoinSprite;
                    grantAction = () => CurrencyWallet.Instance?.Add(500, CoinReason.Milestone);
                    return;

                case WheelPrizeKind.Gems:
                    title = "Jackpot Coins Won!";
                    detail = "Lucky hit! +1,000 Gold Coins ready to claim!";
                    icon = EconomyHUD.CoinSprite;
                    grantAction = () => CurrencyWallet.Instance?.Add(1000, CoinReason.Milestone);
                    return;

                default:
                    CardCategoryFilter filter = slice.Kind == WheelPrizeKind.EpicCard ? CardCategoryFilter.EpicCard
                        : slice.Kind == WheelPrizeKind.LegendCard ? CardCategoryFilter.LegendCard
                        : slice.Kind == WheelPrizeKind.BiomeCard ? CardCategoryFilter.BiomeCard
                        : slice.Kind == WheelPrizeKind.WeatherCard ? CardCategoryFilter.WeatherCard
                        : slice.Kind == WheelPrizeKind.SpecialCard ? CardCategoryFilter.SpecialCard
                        : CardCategoryFilter.CommonCreature;

                    CardData picked = EventRewardGrantHelper.PickRandomCardByCategory(filter);
                    if (picked != null)
                    {
                        string cardName = !string.IsNullOrEmpty(picked.cardName) ? picked.cardName : picked.name;
                        title = $"{slice.ShortLabel} Won!";
                        detail = $"You won <b>{cardName}</b>!\nClick Claim to add it directly to your Hand!";
                        icon = picked.cardImage;
                        grantAction = () => EventRewardGrantHelper.GrantSpecificCard(picked, 1);
                    }
                    else
                    {
                        title = "Bonus Coins Won!";
                        detail = "You won +400 Gold Coins! Click Claim to receive.";
                        icon = EconomyHUD.CoinSprite;
                        grantAction = () => CurrencyWallet.Instance?.Add(400, CoinReason.Milestone);
                    }
                    return;
            }
        }
    }
}
