using System;
using UnityEngine;
using LumiWorld.Events.Tet2026;

namespace LumiWorld.Events
{
    [Serializable]
    public sealed class EventCenterData
    {
        // Welcome Gift 7-Day Newbie Login (realtime UTC 1/day, permanent 7-day track)
        public int WelcomeClaimedDays; // 0..7
        public string LastWelcomeClaimDate = "";

        // Daily Login Everyday (30-Day Monthly Calendar, realtime UTC 1/day, resets each new month)
        public string MonthlyYearMonth = "";
        public int MonthlyClaimedDays; // 0..30
        public string LastMonthlyClaimDate = "";
        public bool ClaimedChestDay5;
        public bool ClaimedChestDay10;
        public bool ClaimedChestDay20;
        public bool ClaimedChestDay30;
    }

    public static class EventCenterState
    {
        private const string PrefKey = "LumiWorld_EventCenterState_v1";
        private static EventCenterData data;
        public static event Action Changed;

        public static EventCenterData Data
        {
            get
            {
                if (data == null) Load();
                EnsureMonthlyRollover();
                return data;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            data = null;
            Changed = null;
        }

        private static void Load()
        {
            string json = PlayerPrefs.GetString(PrefKey, string.Empty);
            if (!string.IsNullOrEmpty(json))
            {
                try { data = JsonUtility.FromJson<EventCenterData>(json); }
                catch { data = null; }
            }
            if (data == null) data = new EventCenterData();
        }

        public static void Save()
        {
            if (data == null) return;
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        private static void EnsureMonthlyRollover()
        {
            string ym = DateTime.Now.ToString("yyyy-MM");
            if (!string.Equals(data.MonthlyYearMonth, ym, StringComparison.Ordinal))
            {
                data.MonthlyYearMonth = ym;
                data.MonthlyClaimedDays = 0;
                data.LastMonthlyClaimDate = "";
                data.ClaimedChestDay5 = false;
                data.ClaimedChestDay10 = false;
                data.ClaimedChestDay20 = false;
                data.ClaimedChestDay30 = false;
                Save();
            }
        }

        public static bool CanClaimWelcomeToday()
        {
            var d = Data;
            if (d.WelcomeClaimedDays >= 7) return false;
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            return !string.Equals(d.LastWelcomeClaimDate, today, StringComparison.Ordinal);
        }

        public static bool TryClaimWelcomeToday(out string summary)
        {
            var d = Data;
            if (!CanClaimWelcomeToday())
            {
                summary = d.WelcomeClaimedDays >= 7
                    ? "All 7 Welcome Gifts have been claimed!"
                    : "Already claimed today! Come back tomorrow.";
                return false;
            }

            d.WelcomeClaimedDays++;
            d.LastWelcomeClaimDate = DateTime.UtcNow.ToString("yyyy-MM-dd");

            switch (d.WelcomeClaimedDays)
            {
                case 1:
                    CurrencyWallet.Instance?.Add(800, CoinReason.Milestone);
                    summary = "Day 1 Welcome Gift: +800 Lumi Coins!";
                    break;
                case 2:
                    CurrencyWallet.Instance?.Add(450, CoinReason.Milestone);
                    Tet2026EventState.Data.DongLeaves += 2;
                    Tet2026EventState.Data.StickyRice += 2;
                    Tet2026EventState.Save();
                    summary = "Day 2 Welcome Gift: Resource Pack (+450 Coins & Ingredients)!";
                    break;
                case 3:
                    CurrencyWallet.Instance?.Add(300, CoinReason.Milestone);
                    LumiWorld.Shields.DisasterShieldState.GrantShield(1, "Welcome Gift Day 3");
                    summary = "Day 3 Welcome Gift: +1 Disaster Shield & +300 Coins!";
                    break;
                case 4:
                    CurrencyWallet.Instance?.Add(600, CoinReason.Milestone);
                    summary = "Day 4 Welcome Gift: +600 Lumi Coins!";
                    break;
                case 5:
                    EventRewardGrantHelper.GrantRealCard("rain", 1, out _, out _);
                    Tet2026EventState.Data.ChessTickets += 3;
                    Tet2026EventState.Save();
                    CurrencyWallet.Instance?.Add(350, CoinReason.Milestone);
                    summary = "Day 5 Welcome Gift: Weather Card (Added to Hand) & +3 Tickets!";
                    break;
                case 6:
                    EventRewardGrantHelper.GrantRealCard("leafwood", 1, out _, out _);
                    CurrencyWallet.Instance?.Add(500, CoinReason.Milestone);
                    summary = "Day 6 Welcome Gift: Biome Card (Added to Hand) & +500 Coins!";
                    break;
                default:
                    EventRewardGrantHelper.GrantRealCard("eclipsar", 1, out _, out _);
                    CurrencyWallet.Instance?.Add(1000, CoinReason.Milestone);
                    Tet2026EventState.Data.SpringSeals += 20;
                    Tet2026EventState.Save();
                    summary = "Day 7 Grand Gift: FREE EPIC CREATURE (Eclipsar in Hand) + 1,000 Coins!";
                    break;
            }

            Save();
            SeasonPass.SeasonPassState.ReportQuestProgress("daily_checkin", 1);
            EventRewardGrantHelper.ShowRewardPopup("Welcome Gift Claimed!", summary);
            return true;
        }

        public static bool CanClaimMonthlyToday()
        {
            var d = Data;
            if (d.MonthlyClaimedDays >= 30) return false;
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            return !string.Equals(d.LastMonthlyClaimDate, today, StringComparison.Ordinal);
        }

        public static bool TryClaimMonthlyToday(out string summary)
        {
            var d = Data;
            if (!CanClaimMonthlyToday())
            {
                summary = d.MonthlyClaimedDays >= 30
                    ? "All 30 Monthly Days claimed this month!"
                    : "Already claimed today's Monthly Reward! Come back tomorrow.";
                return false;
            }

            d.MonthlyClaimedDays++;
            d.LastMonthlyClaimDate = DateTime.Now.ToString("yyyy-MM-dd");
            int day = d.MonthlyClaimedDays;

            int coins = 150 + (day % 7) * 40;
            CurrencyWallet.Instance?.Add(coins, CoinReason.Milestone);

            string cardNote = "";
            Sprite cardSpr = null;
            if (day % 12 == 0)
            {
                if (EventRewardGrantHelper.GrantRealCard("rain", 1, out string cn, out cardSpr))
                    cardNote = $" + Weather Card ({cn})";
            }
            else if (day % 8 == 0)
            {
                if (EventRewardGrantHelper.GrantRealCard("leafwood", 1, out string cn, out cardSpr))
                    cardNote = $" + Biome Card ({cn})";
            }
            else if (day % 4 == 0)
            {
                string key = (day == 4 || day == 24) ? "spriglide" : "fernkin";
                if (EventRewardGrantHelper.GrantRealCard(key, 1, out string cn, out cardSpr))
                    cardNote = $" + Creature Card ({cn})";
            }

            string bonus = "";
            if (day == 5 && !d.ClaimedChestDay5) { d.ClaimedChestDay5 = true; CurrencyWallet.Instance?.Add(300, CoinReason.Milestone); bonus = " + Day 5 Milestone Bonus!"; }
            else if (day == 10 && !d.ClaimedChestDay10) { d.ClaimedChestDay10 = true; CurrencyWallet.Instance?.Add(500, CoinReason.Milestone); bonus = " + Day 10 Milestone Bonus!"; }
            else if (day == 20 && !d.ClaimedChestDay20) { d.ClaimedChestDay20 = true; CurrencyWallet.Instance?.Add(800, CoinReason.Milestone); bonus = " + Day 20 Milestone Bonus!"; }
            else if (day == 30 && !d.ClaimedChestDay30) { d.ClaimedChestDay30 = true; CurrencyWallet.Instance?.Add(2000, CoinReason.Milestone); bonus = " + DAY 30 MYSTERY CHEST!"; }

            Save();
            SeasonPass.SeasonPassState.ReportQuestProgress("daily_checkin", 1);
            summary = $"Monthly Day {day}/30 Claimed: +{coins} Coins{cardNote}{bonus}";
            EventRewardGrantHelper.ShowRewardPopup("Daily Login Reward!", summary, cardSpr);
            return true;
        }

        public static bool HasAnyClaimableToday()
        {
            return CanClaimWelcomeToday() || CanClaimMonthlyToday() || Tet2026EventState.CanClaimLiXiToday();
        }
    }
}
