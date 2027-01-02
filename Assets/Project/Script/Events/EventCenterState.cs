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
        private static string owner;
        public static event Action Changed;

        public static EventCenterData Data
        {
            get
            {
                if (data == null || owner != EventClock.Owner) Load();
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
            owner = EventClock.Owner;
            data = null;
            string json = PlayerPrefs.GetString(EventClock.AccountKey(PrefKey, owner), string.Empty);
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
            PlayerPrefs.SetString(EventClock.AccountKey(PrefKey, owner), JsonUtility.ToJson(data));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        private static void EnsureMonthlyRollover()
        {
            string ym = EventClock.Month;
            if (EventClock.IsAfter(ym, data.MonthlyYearMonth))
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
            return d.WelcomeClaimedDays < 7 && EventClock.IsNewDay(d.LastWelcomeClaimDate);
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

            // Cấp thẻ trước: tay bài chưa sẵn sàng thì chưa đánh dấu đã nhận
            int day = d.WelcomeClaimedDays + 1;
            string cardId = day == 5 ? "Rain" : day == 6 ? "leafwood_001" : day == 7 ? "creature_eclipsar" : null;
            if (cardId != null && !EventRewardGrantHelper.GrantRealCard(cardId, 1, out _, out _))
            {
                summary = EventRewardGrantHelper.CardNotReadyMessage;
                return false;
            }
            d.WelcomeClaimedDays = day;
            d.LastWelcomeClaimDate = EventClock.Today;
            Save();

            switch (day)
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
                    Tet2026EventState.Data.ChessTickets += 3;
                    Tet2026EventState.Save();
                    CurrencyWallet.Instance?.Add(350, CoinReason.Milestone);
                    summary = "Day 5 Welcome Gift: Rain Card (Added to Hand), +3 Chess Tickets & +350 Coins!";
                    break;
                case 6:
                    CurrencyWallet.Instance?.Add(500, CoinReason.Milestone);
                    summary = "Day 6 Welcome Gift: Biome Card (Added to Hand) & +500 Coins!";
                    break;
                default:
                    CurrencyWallet.Instance?.Add(1000, CoinReason.Milestone);
                    Tet2026EventState.Data.SpringSeals += 20;
                    Tet2026EventState.Save();
                    summary = "Day 7 Grand Gift: FREE LEGEND CREATURE (Eclipsar in Hand), +20 Spring Seals & +1,000 Coins!";
                    break;
            }

            SeasonPass.SeasonPassState.ReportQuestProgress("daily_checkin", 1);
            EventRewardGrantHelper.ShowRewardPopup("Welcome Gift Claimed!", summary);
            return true;
        }

        public static bool CanClaimMonthlyToday()
        {
            var d = Data;
            return d.MonthlyClaimedDays < 30 && EventClock.IsNewDay(d.LastMonthlyClaimDate);
        }

        /// <summary>Thẻ được cấp ở ngày này của lịch tháng, null nếu chỉ có Coins. Lịch và lúc nhận dùng chung hàm này.</summary>
        public static string GetMonthlyCardId(int day)
        {
            if (day % 12 == 0) return "Rain";
            if (day % 8 == 0) return "leafwood_001";
            if (day % 4 == 0) return day == 4 ? "creature_flyingsquirrel" : "creature_grassfox";
            return null;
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

            int day = d.MonthlyClaimedDays + 1;
            string cardNote = "";
            Sprite cardSpr = null;
            string cardId = GetMonthlyCardId(day);
            if (cardId != null)
            {
                if (!EventRewardGrantHelper.GrantRealCard(cardId, 1, out string cn, out cardSpr))
                {
                    summary = EventRewardGrantHelper.CardNotReadyMessage;
                    return false;
                }
                cardNote = $" + {cn} Card";
            }
            d.MonthlyClaimedDays = day;
            d.LastMonthlyClaimDate = EventClock.Today;

            int coins = 150 + (day % 7) * 40;
            CurrencyWallet.Instance?.Add(coins, CoinReason.Milestone);

            string bonus = "";
            if (day == 5 && !d.ClaimedChestDay5) { d.ClaimedChestDay5 = true; CurrencyWallet.Instance?.Add(300, CoinReason.Milestone); bonus = " + 300 Bonus Coins!"; }
            else if (day == 10 && !d.ClaimedChestDay10) { d.ClaimedChestDay10 = true; CurrencyWallet.Instance?.Add(500, CoinReason.Milestone); bonus = " + 500 Bonus Coins!"; }
            else if (day == 20 && !d.ClaimedChestDay20) { d.ClaimedChestDay20 = true; CurrencyWallet.Instance?.Add(800, CoinReason.Milestone); bonus = " + 800 Bonus Coins!"; }
            else if (day == 30 && !d.ClaimedChestDay30) { d.ClaimedChestDay30 = true; CurrencyWallet.Instance?.Add(2000, CoinReason.Milestone); bonus = " + DAY 30 CHEST (2,000 Coins)!"; }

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
