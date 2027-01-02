using System;
using System.Collections.Generic;
using UnityEngine;
using LumiWorld.Guardians;

namespace LumiWorld.Events.Tet2026
{
    [Serializable]
    public sealed class Tet2026EventData
    {
        public int SpringSeals;
        public int LuckyTokens = 180;
        public int ChessTickets = 5;
        public string LastTicketRefillDate = "";
        public int ClaimedLiXiDays;
        public string LastLiXiClaimDate = "";
        public int BanhChungOffered;
        public int ChessWins;
        public bool GoatSummoned;

        // 7-Day English Trivia Quiz (10 random unique questions/day x 7 days = 70 unique questions!)
        public int DongLeaves = 1;
        public int StickyRice = 1;
        public string LastQuizDate = "";
        public int DailyQuizAsked;
        public int DailyQuizCorrect;
        public bool DailyQuizLocked;
        public int QuizCompletedDays; // 0..7 milestones
        public bool QuizDayCountedToday;
        public int CurrentQuestionId = -1;
        public List<int> UsedQuizIds = new List<int>();

        // 30-Day Mai Blossom Tree Care (Seed -> Sprout -> Sapling -> Small Tree -> Mature -> 30 Blooming Branches)
        public int MaiTreeLevel; // 0..30
        public string LastMaiWaterDate = "";
        /// <summary>Ba lựa chọn sau khi tưới, giữ tới khi người chơi chọn để tắt game giữa chừng không mất.</summary>
        public List<MaiTreeRewardOption> PendingMaiChoices = new List<MaiTreeRewardOption>();
        public bool WonTier30Epic;
        /// <summary>Hạn sự kiện của tài khoản này; 0 = chưa mở sự kiện lần nào.</summary>
        public double EventEndUtc;
        /// <summary>0 = bản cũ chạy 14 ngày, 1 = chạy một lần 35 ngày.</summary>
        public int ScheduleVersion;
    }

    public sealed class TetQuizQuestion
    {
        public readonly string Question;
        public readonly string[] Options;
        public readonly int CorrectIndex;

        public TetQuizQuestion(string q, string a, string b, string c, string d, int correct)
        {
            Question = q;
            Options = new[] { a, b, c, d };
            CorrectIndex = correct;
        }
    }

    [Serializable]
    public sealed class MaiTreeRewardOption
    {
        public string Title;
        public string Subtitle;
        public string IconResourcePath; // null => CoinSprite or GemSprite
        public bool IsCoin;
        public bool IsGem;
        public bool IsEpicCard;
        public int Kind; // 0=Coins, 1=Seals, 2=Ingredients, 3=Tickets, 4=Cresselune
        public int Amount;
    }

    public static class Tet2026EventState
    {
        public const int SealsRequiredForGoat = 100;
        public const int DailyQuizLimit = 10;
        public const int QuizTotalDays = 7;
        public const int MaiTreeMaxLevel = 30;
        public const int MaiTreeWaterCost = 80;
        private const string PrefKey = "LumiWorld_Tet2026_EventState_v4";

        // 70 UNIQUE pure-English Lunar New Year, Spring & LumiWorld Trivia Questions (7 Days x 10/day)
        public static readonly TetQuizQuestion[] QuizBank =
        {
            // --- SET 1 (1-10) ---
            new TetQuizQuestion("Which traditional square sticky-rice cake symbolizes the Earth during Lunar New Year?", "A. Square Rice Cake", "B. Baguette", "C. Flat Pancake", "D. Waffle", 0),
            new TetQuizQuestion("Which golden blossom tree is the iconic symbol of Spring in Southern Vietnam?", "A. Sunflower", "B. Yellow Apricot Blossom", "C. Red Rose", "D. White Tulip", 1),
            new TetQuizQuestion("What do elders traditionally gift children inside red envelopes for good fortune?", "A. Homework", "B. Lucky Money", "C. Pebbles", "D. Chalk", 1),
            new TetQuizQuestion("Which natural green leaf wraps the traditional New Year rice cake for flavor?", "A. Pine Needle", "B. Cactus Pad", "C. Green Dong Leaf", "D. Oak Bark", 2),
            new TetQuizQuestion("What tradition brings good luck based on the very first guest entering a home on New Year's Day?", "A. First Footing", "B. Sand Sculpting", "C. Ice Fishing", "D. Kite Racing", 0),
            new TetQuizQuestion("Which Celestial Guardian protects your entire island in the 2026 Spring Festival?", "A. Stone Golem", "B. Celestial Goat", "C. Sea Crab", "D. Sand Beetle", 1),
            new TetQuizQuestion("How many kinds of fruit are traditionally arranged on the festive New Year altar tray?", "A. Five Fruits", "B. Two Fruits", "C. Twelve Fruits", "D. Nine Fruits", 0),
            new TetQuizQuestion("How long does the Celestial Goat rest on its golden cloud after cleansing a disaster?", "A. 30 Minutes", "B. 1 Hour", "C. 3 Hours", "D. 24 Hours", 2),
            new TetQuizQuestion("Which festive color is displayed everywhere during Lunar New Year for prosperity?", "A. Bright Red", "B. Ash Grey", "C. Dark Slate", "D. Pale Brown", 0),
            new TetQuizQuestion("What joyful midnight display lights up the sky to welcome the New Year?", "A. Fog Horns", "B. Fireworks", "C. Hailstorms", "D. Sandstorms", 1),

            // --- SET 2 (11-20) ---
            new TetQuizQuestion("Which pink blossom tree symbolizes Lunar New Year in Northern Vietnam?", "A. Peach Blossom", "B. Maple Tree", "C. Coconut Palm", "D. Cactus", 0),
            new TetQuizQuestion("What cylindrical sticky-rice cake is popular in Southern Vietnam during Spring?", "A. Cylindrical Rice Cake", "B. Cheese Tart", "C. Fruit Pie", "D. Donut", 0),
            new TetQuizQuestion("Why do families clean their entire house before New Year's Eve?", "A. To sweep away bad luck", "B. To find lost keys", "C. To paint ceilings", "D. To move furniture", 0),
            new TetQuizQuestion("What traditional dance features a colorful mythical beast moving to drumbeats?", "A. Lion Dance", "B. Ice Skating", "C. Waltz", "D. Ballet", 0),
            new TetQuizQuestion("Which sweet candied snack assortment is served to New Year guests with tea?", "A. Candied Fruit Box", "B. Pickled Olives", "C. Salted Chips", "D. Spicy Soup", 0),
            new TetQuizQuestion("What glowing paper decorations hang along streets during the Spring Festival?", "A. Red Lanterns", "B. Steel Anchors", "C. Rain Boots", "D. Umbrellas", 0),
            new TetQuizQuestion("Which beverage is traditionally poured to welcome visiting relatives on New Year's Day?", "A. Warm Lotus Tea", "B. Ice Water", "C. Soda Pop", "D. Vinegar", 0),
            new TetQuizQuestion("What traditional calligraphy gift is hung on walls for luck and wisdom?", "A. Lucky Scroll", "B. Grocery List", "C. Bus Ticket", "D. Map", 0),
            new TetQuizQuestion("Which fruit's red seeds symbolize abundance and prosperity during New Year?", "A. Watermelon", "B. Lemon", "C. Avocado", "D. Cucumber", 0),
            new TetQuizQuestion("How many animals make up the traditional Eastern Zodiac cycle?", "A. 12 Animals", "B. 5 Animals", "C. 20 Animals", "D. 7 Animals", 0),

            // --- SET 3 (21-30) ---
            new TetQuizQuestion("Which small tree covered in bright orange fruit represents wealth at New Year?", "A. Kumquat Tree", "B. Pine Tree", "C. Willow Tree", "D. Bamboo", 0),
            new TetQuizQuestion("What is the main grain used inside traditional Lunar New Year rice cakes?", "A. Glutinous Sticky Rice", "B. Barley", "C. Oats", "D. Cornmeal", 0),
            new TetQuizQuestion("Which yellow bean forms the savory filling inside a traditional square rice cake?", "A. Mung Bean", "B. Kidney Bean", "C. Coffee Bean", "D. Cocoa Bean", 0),
            new TetQuizQuestion("What is traditionally avoided on the very first morning of the New Year?", "A. Sweeping the floor", "B. Smiling", "C. Wearing new clothes", "D. Greeting elders", 0),
            new TetQuizQuestion("Which night marks the exact transition from the old lunar year to the new year?", "A. New Year's Eve", "B. Midsummer", "C. Autumn Equinox", "D. Harvest Noon", 0),
            new TetQuizQuestion("What warm family meal gathers everyone together on the final evening of the year?", "A. Year-End Reunion Dinner", "B. Quick Picnic", "C. Beach Snack", "D. Midnight Coffee", 0),
            new TetQuizQuestion("Which musical instrument sets the energetic rhythm for a Lion Dance?", "A. Festive Drum", "B. Harp", "C. Flute", "D. Piano", 0),
            new TetQuizQuestion("What does the golden color of apricot blossoms represent in Spring?", "A. Prosperity and hope", "B. Winter frost", "C. Heavy storms", "D. Deep sleep", 0),
            new TetQuizQuestion("In Lumi Animal Chess, which piece moves like a Queen?", "A. Goat", "B. Spriglide", "C. Reedle", "D. Fernkin", 0),
            new TetQuizQuestion("In Lumi Animal Chess, which piece leaps in an L-shape like a Knight?", "A. Lotelle", "B. Heathorn", "C. Goat", "D. Spriglide", 0),

            // --- SET 4 (31-40) ---
            new TetQuizQuestion("In Lumi Animal Chess, which piece moves in straight lines like a Rook?", "A. Fernkin", "B. Lotelle", "C. Reedle", "D. Heathorn", 0),
            new TetQuizQuestion("In Lumi Animal Chess, which piece glides diagonally like a Bishop?", "A. Heathorn", "B. Spriglide", "C. Goat", "D. Reedle", 0),
            new TetQuizQuestion("Which pawn in Lumi Animal Chess can walk across both River and Land?", "A. Reedle", "B. Spriglide", "C. Heathorn", "D. Fernkin", 0),
            new TetQuizQuestion("Which pawn in Lumi Animal Chess can only travel on Land?", "A. Spriglide", "B. Reedle", "C. Lotelle", "D. Goat", 0),
            new TetQuizQuestion("What happens if the Celestial Goat is Awake when a visitor drops a disaster card?", "A. Goat blocks it once and rests 3h", "B. Nothing happens", "C. Island sinks", "D. Coins vanish", 0),
            new TetQuizQuestion("How many Spring Seals are needed to summon the Celestial Goat Guardian?", "A. 100 Seals", "B. 10 Seals", "C. 500 Seals", "D. 1,000 Seals", 0),
            new TetQuizQuestion("Which season begins right with the Lunar New Year festival?", "A. Spring", "B. Winter", "C. Autumn", "D. Monsoon", 0),
            new TetQuizQuestion("What floating paper lights are released on rivers or skies to make wishes?", "A. Wishing Lanterns", "B. Iron Bells", "C. Wooden Crates", "D. Glass Bottles", 0),
            new TetQuizQuestion("What do children traditionally wear on the first day of Lunar New Year?", "A. Brand new festive clothes", "B. Raincoats", "C. Snow boots", "D. Armor", 0),
            new TetQuizQuestion("Which crunchy roasted seeds are commonly shared while chatting during New Year?", "A. Watermelon Seeds", "B. Pine Cones", "C. Acorns", "D. Chestnuts", 0),

            // --- SET 5 (41-50) ---
            new TetQuizQuestion("What traditional flower market opens in the days leading up to Lunar New Year?", "A. Spring Flower Market", "B. Ice Market", "C. Stone Quarry", "D. Timber Yard", 0),
            new TetQuizQuestion("Which sky body determines the dates of the Lunar New Year calendar?", "A. The Moon", "B. Mars", "C. Saturn", "D. Comets", 0),
            new TetQuizQuestion("What is the common greeting wished to everyone at New Year?", "A. Happy New Year", "B. Good Night", "C. See You Later", "D. Safe Flight", 0),
            new TetQuizQuestion("Which mythical creature is celebrated alongside the Lion in New Year parades?", "A. Golden Dragon", "B. Giant Squid", "C. Cave Bat", "D. Sand Mole", 0),
            new TetQuizQuestion("What fragrant sticks are lit at family altars to honor ancestors during New Year?", "A. Incense Sticks", "B. Wooden Pencils", "C. Chalk Sticks", "D. Bamboo Straws", 0),
            new TetQuizQuestion("Which traditional round cake represents the Sky in ancient Vietnamese legend?", "A. Round White Rice Cake", "B. Apple Pie", "C. Chocolate Cake", "D. Sponge Roll", 0),
            new TetQuizQuestion("What color is paired with Red to symbolize royal wealth during Spring Festival?", "A. Gold", "B. Grey", "C. Beige", "D. Charcoal", 0),
            new TetQuizQuestion("How many petals does a classic lucky Yellow Apricot blossom have?", "A. Five Petals", "B. Two Petals", "C. One Petal", "D. Eleven Petals", 0),
            new TetQuizQuestion("What is the first day of the Lunar New Year traditionally dedicated to?", "A. Visiting immediate family", "B. Going to work", "C. Cutting trees", "D. Sailing alone", 0),
            new TetQuizQuestion("Which day of Lunar New Year is traditionally dedicated to visiting teachers?", "A. Third Day", "B. Tenth Day", "C. Twentieth Day", "D. Thirtieth Day", 0),

            // --- SET 6 (51-60) ---
            new TetQuizQuestion("In LumiWorld, how many matching adjacent hexes form a living Habitat?", "A. 3 or more", "B. 1", "C. 2", "D. 12", 0),
            new TetQuizQuestion("Which LumiWorld card extinguishes a Forest Fire on your island?", "A. Rain Card", "B. Wind Card", "C. Snow Card", "D. Sand Card", 0),
            new TetQuizQuestion("Which building automatically feeds hungry creatures on your island?", "A. Granary Post", "B. Lighthouse", "C. Windmill", "D. Clock Tower", 0),
            new TetQuizQuestion("Which facility lets you breed rare Hybrid creatures in LumiWorld?", "A. Breeding Tower", "B. Stone Well", "C. Wooden Pier", "D. Sand Gate", 0),
            new TetQuizQuestion("What special island in LumiWorld shifts dynamically between Day and Night?", "A. Solumbra", "B. Starter", "C. Wet Island", "D. Ember Dune", 0),
            new TetQuizQuestion("Which frosty island in LumiWorld is home to crystalline aurora biomes?", "A. Frostveil", "B. Starter", "C. Wet Island", "D. Savannah", 0),
            new TetQuizQuestion("Which Epic creature can you win at Tier 30 of the Mai Blossom Tree?", "A. Auroradon", "B. Pebble", "C. Sapling", "D. Acorn", 0),
            new TetQuizQuestion("What is the probability of winning an Epic Creature at Tier 30 of the Mai Tree?", "A. 50%", "B. 1%", "C. 5%", "D. 10%", 0),
            new TetQuizQuestion("How many total tiers does the 30-Day Mai Blossom Tree grow through?", "A. 30 Tiers", "B. 5 Tiers", "C. 10 Tiers", "D. 100 Tiers", 0),
            new TetQuizQuestion("How many reward options appear for you to pick from after watering the Mai Tree?", "A. Pick 1 of 3", "B. Pick 1 of 10", "C. None", "D. Pick 5", 0),

            // --- SET 7 (61-70) ---
            new TetQuizQuestion("What happens to the Mai Blossom Tree when you water it on Day 1?", "A. Seed sprouts into a green shoot", "B. It shrinks", "C. It turns to stone", "D. It disappears", 0),
            new TetQuizQuestion("What currency is spent to water and grow the Mai Blossom Tree?", "A. Lucky Tokens", "B. Sand", "C. Pebbles", "D. Logs", 0),
            new TetQuizQuestion("What shape is the distinct Lucky Token icon in the Spring Festival?", "A. Jade Octagon with Gold Clover", "B. Blue Triangle", "C. Grey Square", "D. Black Star", 0),
            new TetQuizQuestion("What visual effect shimmers around the Celestial Goat's card border?", "A. 7-Color Prismatic Gem Glow", "B. Plain Grey Line", "C. Brown Wood", "D. Black Ink", 0),
            new TetQuizQuestion("Which passive production bonus does an Awake Goat give your entire island?", "A. +15% Production Speed", "B. -50% Production", "C. 0% Bonus", "D. +1% Bonus", 0),
            new TetQuizQuestion("How much slower do creatures get hungry while Goat is Awake on their island?", "A. 20% Slower", "B. 20% Faster", "C. No Change", "D. 100% Faster", 0),
            new TetQuizQuestion("What bonus does an Awake Goat grant to creature breeding on its island?", "A. +5% Breeding Success", "B. -10% Success", "C. +0% Success", "D. Instant Reset", 0),
            new TetQuizQuestion("How many unique trivia questions span the full 7-Day Spring Quiz?", "A. 70 Questions", "B. 7 Questions", "C. 14 Questions", "D. 21 Questions", 0),
            new TetQuizQuestion("What happens immediately if you answer a Daily Quiz question incorrectly?", "A. Today's Quiz stops and opens Crafting option", "B. You lose your island", "C. Coins reset", "D. Nothing", 0),
            new TetQuizQuestion("What joyful spirit does the 2026 Spring Festival celebrate across LumiWorld?", "A. Renewal, Harmony & Good Fortune", "B. Endless Winter", "C. Total Silence", "D. Dark Storms", 0),
        };

        private static Tet2026EventData data;
        private static string owner;
        public static event Action Changed;

        public static Tet2026EventData Data
        {
            get
            {
                if (data == null || owner != EventClock.Owner) Load();
                EnsureDailyRefill();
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
                try { data = JsonUtility.FromJson<Tet2026EventData>(json); }
                catch { data = null; }
            }
            if (data == null) data = new Tet2026EventData();
            if (data.UsedQuizIds == null) data.UsedQuizIds = new List<int>();
            if (data.PendingMaiChoices == null) data.PendingMaiChoices = new List<MaiTreeRewardOption>();
            if (data.ScheduleVersion < 1)
            {
                // Bản cũ đặt hạn 14 ngày: nối thêm đúng một lần cho đủ 35 ngày tính từ lúc bắt đầu cũ
                if (data.EventEndUtc > 0) data.EventEndUtc += (EventDays - 14) * 86400.0;
                data.ScheduleVersion = 1;
                PlayerPrefs.SetString(EventClock.AccountKey(PrefKey, owner), JsonUtility.ToJson(data));
                PlayerPrefs.Save();
            }

            if (IslandGuardianManager.HasInstance && IslandGuardianManager.Instance.OwnsGuardian(IslandGuardianManager.GoatGuardianId))
                data.GoatSummoned = true;
        }

        public static void Save()
        {
            if (data == null) return;
            PlayerPrefs.SetString(EventClock.AccountKey(PrefKey, owner), JsonUtility.ToJson(data));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public const int EventDays = 35; // đủ để chăm xong cây Mai 30 ngày
        public const string EventEndedMessage = "The Lunar New Year event has ended.";

        /// <summary>Gọi khi mở sự kiện: lần đầu của tài khoản thì bắt đầu tính 35 ngày. Chỉ đặt một lần, không gia hạn.</summary>
        public static void BeginEvent()
        {
            var d = Data;
            if (d.EventEndUtc > 0) return;
            d.EventEndUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + EventDays * 86400.0;
            Save();
        }

        /// <summary>Còn hạn thì mới kiếm thêm được. Thưởng đang chờ, ván cờ đang chơi và đổi Dê Thần không cần còn hạn.</summary>
        public static bool IsEventActive => GetRemainingEventTime() > TimeSpan.Zero;

        public static TimeSpan GetRemainingEventTime()
        {
            double end = Data.EventEndUtc;
            if (end <= 0) return TimeSpan.FromDays(EventDays);
            double rem = end - DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            return rem > 0 ? TimeSpan.FromSeconds(rem) : TimeSpan.Zero;
        }

        private static void EnsureDailyRefill()
        {
            string today = EventClock.Today;
            bool dirty = false;
            if (EventClock.IsNewDay(data.LastTicketRefillDate))
            {
                data.LastTicketRefillDate = today;
                if (data.ChessTickets < 5) data.ChessTickets = 5;
                dirty = true;
            }
            if (EventClock.IsNewDay(data.LastQuizDate))
            {
                data.LastQuizDate = today;
                data.DailyQuizAsked = 0;
                data.DailyQuizCorrect = 0;
                data.DailyQuizLocked = false;
                data.QuizDayCountedToday = false;
                data.CurrentQuestionId = PickNextRandomUnusedQuestionId();
                dirty = true;
            }
            if (data.CurrentQuestionId < 0 || data.CurrentQuestionId >= QuizBank.Length)
            {
                data.CurrentQuestionId = PickNextRandomUnusedQuestionId();
                dirty = true;
            }
            if (dirty) Save();
        }

        private static int PickNextRandomUnusedQuestionId()
        {
            if (data.UsedQuizIds == null) data.UsedQuizIds = new List<int>();
            if (data.UsedQuizIds.Count >= QuizBank.Length) data.UsedQuizIds.Clear();

            var available = new List<int>();
            for (int i = 0; i < QuizBank.Length; i++)
                if (!data.UsedQuizIds.Contains(i)) available.Add(i);

            int pick = available.Count > 0 ? available[UnityEngine.Random.Range(0, available.Count)] : 0;
            return pick;
        }

        public static bool CanClaimLiXiToday()
        {
            var d = Data;
            return IsEventActive && d.ClaimedLiXiDays < 7 && EventClock.IsNewDay(d.LastLiXiClaimDate);
        }

        public static bool TryClaimLiXiToday(out string summary)
        {
            var d = Data;
            if (!CanClaimLiXiToday())
            {
                summary = !IsEventActive ? EventEndedMessage : d.ClaimedLiXiDays >= 7 ? "All 7 Lucky Envelope days claimed!" : "Come back tomorrow for your next envelope!";
                return false;
            }

            int day = d.ClaimedLiXiDays + 1;
            string cardBonus = "";
            Sprite cardSpr = null;
            string cardId = day == 2 ? "creature_flyingsquirrel" : day == 6 ? "creature_highlandcow" : day == 7 ? "creature_auroradon" : null;
            if (cardId != null)
            {
                if (!EventRewardGrantHelper.GrantRealCard(cardId, 1, out string cn, out cardSpr))
                {
                    summary = EventRewardGrantHelper.CardNotReadyMessage;
                    return false;
                }
                cardBonus = $" + {(day == 7 ? "Epic Creature" : "Creature Card")} ({cn})";
            }

            d.ClaimedLiXiDays = day;
            d.LastLiXiClaimDate = EventClock.Today;
            int coins = 250 + d.ClaimedLiXiDays * 50;
            int seals = d.ClaimedLiXiDays == 7 ? 15 : 5;
            d.SpringSeals += seals;
            d.LuckyTokens += 120;
            d.ChessTickets += 2;
            d.DongLeaves += 1;
            d.StickyRice += 1;
            CurrencyWallet.Instance?.Add(coins, CoinReason.Milestone);

            Save();

            summary = $"Day {d.ClaimedLiXiDays} Claimed: +{coins} Coins, +{seals} Seals{cardBonus}!";
            EventRewardGrantHelper.ShowRewardPopup("Lucky Envelope Claimed!", summary, cardSpr);
            return true;
        }

        public static TetQuizQuestion GetCurrentQuizQuestion()
        {
            var d = Data;
            int id = Mathf.Clamp(d.CurrentQuestionId, 0, QuizBank.Length - 1);
            return QuizBank[id];
        }

        public static bool SubmitQuizAnswer(int optionIndex, out bool quizEndedToday, out string feedback)
        {
            var d = Data;
            if (!IsEventActive) { quizEndedToday = true; feedback = EventEndedMessage; return false; }
            if (d.DailyQuizLocked || d.DailyQuizAsked >= DailyQuizLimit)
            {
                quizEndedToday = true;
                feedback = $"Today's Quiz is finished ({d.DailyQuizCorrect}/{DailyQuizLimit} correct). Open Crafting now!";
                return false;
            }

            var q = GetCurrentQuizQuestion();
            if (!d.UsedQuizIds.Contains(d.CurrentQuestionId))
                d.UsedQuizIds.Add(d.CurrentQuestionId);

            d.DailyQuizAsked++;
            d.CurrentQuestionId = PickNextRandomUnusedQuestionId();

            if (optionIndex == q.CorrectIndex)
            {
                d.DailyQuizCorrect++;
                d.DongLeaves += 1;
                d.StickyRice += 1;
                d.LuckyTokens += 30;
                quizEndedToday = d.DailyQuizAsked >= DailyQuizLimit;
                if (quizEndedToday)
                {
                    d.DailyQuizLocked = true;
                    MarkQuizDayCompleted(d);
                }
                Save();
                if (quizEndedToday) ReportActivity();
                feedback = quizEndedToday
                    ? $"Amazing! Completed Day {d.QuizCompletedDays}/7 ({d.DailyQuizCorrect}/{DailyQuizLimit} correct)! Open Crafting now!"
                    : "Correct! Earned +1 Dong Leaf, +1 Sticky Rice & +30 Lucky!";
                return true;
            }

            // Wrong answer -> immediately lock today's quiz & mark day attempted
            d.DailyQuizLocked = true;
            MarkQuizDayCompleted(d);
            quizEndedToday = true;
            Save();
            ReportActivity();
            feedback = $"Wrong Answer! Today's Quiz has ended ({d.DailyQuizCorrect}/{DailyQuizLimit} correct).\nDay {d.QuizCompletedDays}/7 recorded — open Crafting to use your earned ingredients!";
            return false;
        }

        // Quiz xong trong ngày, xong một ván cờ hoặc tưới cây: tính cho nhiệm vụ Tết của Season Pass
        private static void ReportActivity() => SeasonPass.SeasonPassState.ReportQuestProgress("tet_activity", 1);

        private static void MarkQuizDayCompleted(Tet2026EventData d)
        {
            if (!d.QuizDayCountedToday && d.QuizCompletedDays < QuizTotalDays)
            {
                d.QuizDayCountedToday = true;
                d.QuizCompletedDays++;
            }
        }

        public static bool TryCraftBanhChungFromResources(out string summary)
        {
            var d = Data;
            if (!IsEventActive) { summary = EventEndedMessage; return false; }
            if (d.DongLeaves < 1 || d.StickyRice < 1)
            {
                summary = "Need 1 Dong Leaf & 1 Sticky Rice (from Daily Quiz or Lucky Envelope)!";
                return false;
            }

            var inv = ResourceInventory.Instance;
            string consumedResName = null;
            if (inv != null && inv.TryFindAnyStock(2, out string resId, out _))
            {
                if (!inv.TryConsume(resId, 2, () => true))
                {
                    summary = "Could not consume warehouse resources.";
                    return false;
                }
                consumedResName = resId.Contains(".") ? resId.Substring(resId.LastIndexOf('.') + 1) : resId;
            }
            else if (inv != null)
            {
                summary = "Need at least 2 harvested island resources in your Warehouse!";
                return false;
            }

            d.DongLeaves -= 1;
            d.StickyRice -= 1;
            d.BanhChungOffered++;
            d.SpringSeals += 12;
            d.LuckyTokens += 90;
            Save();

            summary = string.IsNullOrEmpty(consumedResName)
                ? "Crafted Spring Cake! +12 Spring Seals & +90 Lucky!"
                : $"Crafted Spring Cake (used 2 {consumedResName})! +12 Seals & +90 Lucky!";
            return true;
        }

        public static bool CanWaterMaiTreeToday()
        {
            var d = Data;
            return IsEventActive && d.MaiTreeLevel < MaiTreeMaxLevel && d.PendingMaiChoices.Count == 0 && EventClock.IsNewDay(d.LastMaiWaterDate);
        }

        /// <summary>
        /// Step 1 of watering the 30-Day Mai Blossom Tree (strictly once per real day!):
        /// spends 80 Lucky, increments Day/Level (1..30) & saves immediately,
        /// then returns 3 randomized reward choices so the player can PICK 1 OF 3!
        /// Day 30 guarantees Free 1 Epic Creature (Cresselune).
        /// </summary>
        public static bool TryWaterMaiTreeAndGenerateChoices(out List<MaiTreeRewardOption> choices, out string error)
        {
            choices = new List<MaiTreeRewardOption>();
            error = string.Empty;
            var d = Data;

            if (!IsEventActive) { error = EventEndedMessage; return false; }
            if (d.MaiTreeLevel >= MaiTreeMaxLevel)
            {
                error = "Your Mai Blossom Tree has reached Max Day 30 (Grand Bloom)!";
                return false;
            }
            if (!CanWaterMaiTreeToday())
            {
                error = "You already watered the Mai Tree today! Come back tomorrow.";
                return false;
            }
            if (d.LuckyTokens < MaiTreeWaterCost)
            {
                error = $"Need {MaiTreeWaterCost} Lucky Tokens to water (Play Chess, Quiz, or Login)!";
                return false;
            }

            d.LuckyTokens -= MaiTreeWaterCost;
            d.MaiTreeLevel++;
            d.LastMaiWaterDate = EventClock.Today;

            var pool = new List<int> { 0, 1, 2, 3 };
            for (int i = 0; i < 3; i++)
            {
                int idx = UnityEngine.Random.Range(0, pool.Count);
                int kind = pool[idx];
                pool.RemoveAt(idx);
                choices.Add(BuildRewardOption(kind, d.MaiTreeLevel));
            }

            // Day 30 Grand Finale: Free 1 Epic Creature (Cresselune — distinct from Day 7 Auroradon!)
            if (d.MaiTreeLevel == MaiTreeMaxLevel)
            {
                choices[1] = new MaiTreeRewardOption
                {
                    Kind = 4,
                    Amount = 1,
                    Title = "EPIC Cresselune",
                    Subtitle = "Day 30 Free Epic!",
                    IconResourcePath = "UI/Production/Creatures/Portraits/Cresselune",
                    IsEpicCard = true
                };
            }

            d.PendingMaiChoices = new List<MaiTreeRewardOption>(choices);
            Save();
            ReportActivity();
            return true;
        }

        private static MaiTreeRewardOption BuildRewardOption(int kind, int level)
        {
            switch (kind)
            {
                case 0:
                    int coins = 160 + level * 15;
                    return new MaiTreeRewardOption { Kind = 0, Amount = coins, Title = $"+{coins} Coins", Subtitle = "Lumi Coins", IsCoin = true };
                case 1:
                    int seals = 6 + (level >= 20 ? 4 : 0);
                    return new MaiTreeRewardOption { Kind = 1, Amount = seals, Title = $"+{seals} Seals", Subtitle = "Spring Seals", IconResourcePath = "Events/Tet2026/Tet_Icon_SpringSeal" };
                case 2:
                    return new MaiTreeRewardOption { Kind = 2, Amount = 2, Title = "+2 Leaf & Rice", Subtitle = "Crafting Pack", IconResourcePath = "Events/Tet2026/Tet_Icon_BanhChung" };
                default:
                    return new MaiTreeRewardOption { Kind = 3, Amount = 2, Title = "+2 Tickets", Subtitle = "Chess Tickets", IconResourcePath = "Events/Tet2026/Tet_Icon_ChessBadge" };
            }
        }

        public static string ClaimMaiTreeChoice(MaiTreeRewardOption chosen)
        {
            var d = Data;
            if (chosen == null || d.PendingMaiChoices.Count == 0) return string.Empty;
            switch (chosen.Kind)
            {
                case 0:
                    CurrencyWallet.Instance?.Add(chosen.Amount, CoinReason.Milestone);
                    break;
                case 1:
                    d.SpringSeals += chosen.Amount;
                    break;
                case 2:
                    d.DongLeaves += chosen.Amount;
                    d.StickyRice += chosen.Amount;
                    break;
                case 3:
                    d.ChessTickets += chosen.Amount;
                    break;
                case 4:
                    if (!EventRewardGrantHelper.GrantRealCard("creature_cresselune", 1, out _, out _))
                        return EventRewardGrantHelper.CardNotReadyMessage; // giữ lựa chọn để nhận lại
                    d.WonTier30Epic = true;
                    d.SpringSeals += 25;
                    break;
            }
            d.PendingMaiChoices.Clear();
            Save();
            return $"Claimed {chosen.Title} ({chosen.Subtitle})!";
        }

        /// <summary>Lý do chưa bắt đầu được ván cờ mới, null nếu bắt đầu được.</summary>
        public static string ChessBlockReason => !IsEventActive ? EventEndedMessage
            : Data.ChessTickets <= 0 ? "Out of Chess Tickets! Come back tomorrow or water the Mai Tree." : null;

        public static bool TrySpendChessTicket()
        {
            var d = Data;
            if (ChessBlockReason != null) return false;
            d.ChessTickets--;
            Save();
            return true;
        }

        public static void RecordChessMatchResult(bool won, int difficultyLevel, out int sealsAwarded, out int luckyAwarded)
        {
            var d = Data;
            if (won)
            {
                d.ChessWins++;
                sealsAwarded = difficultyLevel == 2 ? 12 : (difficultyLevel == 1 ? 8 : 6);
                luckyAwarded = difficultyLevel == 2 ? 160 : (difficultyLevel == 1 ? 120 : 90);
            }
            else
            {
                sealsAwarded = 2;
                luckyAwarded = 30;
            }
            d.SpringSeals += sealsAwarded;
            d.LuckyTokens += luckyAwarded;
            Save();
            ReportActivity();
        }

        public static bool TrySummonOrDeployGoat(out string summary)
        {
            var d = Data;
            var mgr = IslandGuardianManager.Instance;
            if (mgr == null) { summary = "Guardian system unavailable."; return false; }

            if (!d.GoatSummoned && d.SpringSeals < SealsRequiredForGoat)
            {
                summary = $"Collect {SealsRequiredForGoat - d.SpringSeals} more Spring Seals to summon Goat!";
                return false;
            }

            d.GoatSummoned = true;
            string islandId = IslandGuardianManager.GetCurrentIslandId();
            if (!mgr.OwnsGuardian(IslandGuardianManager.GoatGuardianId))
                mgr.UnlockGuardian(IslandGuardianManager.GoatGuardianId, autoAssignToCurrentIsland: true);
            else
                mgr.AssignGuardianToIsland(IslandGuardianManager.GoatGuardianId, islandId);

            Save();
            summary = $"GOAT deployed to '{islandId}' & Prismatic Card added to Hand!";
            return true;
        }

#if UNITY_EDITOR
        public static void DebugGrantGoatForTesting()
        {
            var d = Data;
            d.SpringSeals = Mathf.Max(d.SpringSeals, SealsRequiredForGoat);
            d.GoatSummoned = true;
            var mgr = IslandGuardianManager.Instance;
            if (mgr != null)
            {
                mgr.UnlockGuardian(IslandGuardianManager.GoatGuardianId, autoAssignToCurrentIsland: true);
                mgr.ForceWakeGuardian(IslandGuardianManager.GoatGuardianId);
            }
            Save();
        }
#endif
    }
}
