using System;
using System.Collections.Generic;
using UnityEngine;

namespace LumiWorld.Events.SeasonPass
{
    public enum PassRewardIcon
    {
        Coins,
        Gems,
        FoodPack,
        CreatureSpriglide,
        CreatureFernkin,
        CreatureLotelle,
        CreatureHeathorn,
        CardLeafwood,
        CardBloomfield,
        CardRainleaf,
        DisasterShield,
        SilverCatalyst,
        GoldenCatalyst,
        EpicCreature,
        AvatarFrame
    }

    public readonly struct SeasonPassTierReward
    {
        public readonly int Level;
        public readonly string FreeTitle;
        public readonly PassRewardIcon FreeIcon;
        public readonly string FreeIconOverridePath;
        public readonly int FreeCoins;
        public readonly int FreeGems;
        public readonly int FreeFood;
        public readonly string FreeCardId;

        public readonly string PaidTitle;
        public readonly PassRewardIcon PaidIcon;
        public readonly string PaidIconOverridePath;
        public readonly int PaidCoins;
        public readonly int PaidGems;
        public readonly int PaidFood;
        public readonly string PaidCardId;
        public readonly int PaidShields;

        public SeasonPassTierReward(
            int level,
            string freeTitle, PassRewardIcon freeIcon, int freeCoins, int freeGems, int freeFood, string freeCardId,
            string paidTitle, PassRewardIcon paidIcon, int paidCoins, int paidGems, int paidFood, string paidCardId,
            string freeIconOverridePath = null, string paidIconOverridePath = null, int paidShields = 0)
        {
            Level = level;
            FreeTitle = freeTitle;
            FreeIcon = freeIcon;
            FreeIconOverridePath = freeIconOverridePath;
            FreeCoins = freeCoins;
            FreeGems = freeGems;
            FreeFood = freeFood;
            FreeCardId = freeCardId;
            PaidTitle = paidTitle;
            PaidIcon = paidIcon;
            PaidIconOverridePath = paidIconOverridePath;
            PaidCoins = paidCoins;
            PaidGems = paidGems;
            PaidFood = paidFood;
            PaidCardId = paidCardId;
            PaidShields = paidShields;
        }
    }

    public readonly struct SeasonQuestDef
    {
        public readonly string Id;
        public readonly string Title;
        /// <summary>0 = Daily, 1 = Week 1, 2 = Week 2, 3 = Week 3, 4 = Week 4</summary>
        public readonly int TabGroup;
        public readonly int Target;
        public readonly int ExpReward;
        public readonly string ProgressKey;

        public SeasonQuestDef(string id, string title, int tabGroup, int target, int expReward, string progressKey)
        {
            Id = id;
            Title = title;
            TabGroup = tabGroup;
            Target = target;
            ExpReward = expReward;
            ProgressKey = progressKey;
        }
    }

    [Serializable]
    public sealed class QuestProgressRecord
    {
        public string Key;
        public int Count;
    }

    [Serializable]
    public sealed class SeasonPassSaveData
    {
        public long SeasonStartUtcTicks;
        public long SeasonEndUtcTicks;
        public int TotalExp = 0; // 100 EXP per level, Lv. 1..30
        public bool LumiPassUnlocked = false;
        /// <summary>Khóa giao dịch mua Pass đã gửi mà chưa biết kết quả; mua lại phải dùng đúng khóa này.</summary>
        public string PendingUnlockKey = "";
        public int FreeClaimedMask = 0; // bits 0..29
        public int PaidClaimedMask = 0; // bits 0..29
        public string LastDailyQuestDate = "";
        public List<string> ClaimedQuestIds = new List<string>();
        public List<QuestProgressRecord> Progress = new List<QuestProgressRecord>();
    }

    /// <summary>
    /// 30-Level Season Pass (30 Days / 4 Weeks) with long-term progression rewards
    /// (Food, Coins, Gems, Real Creature & Biome Cards, Shields, Catalysts) and
    /// Lien Quan Mobile-style Daily + Week 1..4 Quests.
    /// </summary>
    public static class SeasonPassState
    {
        public const int MaxLevel = 30;
        public const int ExpPerLevel = 100;
        public const int LumiPassGemCost = 300;
        private const string PrefKey = "LumiWorld.Event.SeasonPass.S1.v3";

        private static SeasonPassSaveData cached;
        private static string owner;
        public static event Action OnStateChanged;

        public static SeasonPassSaveData Data
        {
            get
            {
                if (cached == null || owner != EventClock.Owner) Load();
                EnsureDailyReset();
                return cached;
            }
        }

        public static int CurrentLevel => Mathf.Clamp(1 + Data.TotalExp / ExpPerLevel, 1, MaxLevel);
        public static int CurrentLevelExp => CurrentLevel >= MaxLevel ? ExpPerLevel : (Data.TotalExp % ExpPerLevel);

        /// <summary>
        /// Realtime Season Week (1..4) calculated from SeasonStartUtcTicks.
        /// Future weeks cannot be claimed early even if cumulative progress is met!
        /// </summary>
        public static int CurrentSeasonWeek
        {
            get
            {
                var d = Data;
                if (d.SeasonStartUtcTicks <= 0) return 1;
                double elapsedDays = (DateTime.UtcNow - new DateTime(d.SeasonStartUtcTicks, DateTimeKind.Utc)).TotalDays;
                return Mathf.Clamp(1 + (int)Math.Floor(Math.Max(0.0, elapsedDays) / 7.0), 1, 4);
            }
        }

        public static bool IsQuestWeekUnlocked(int tabGroup)
        {
            return tabGroup <= 0 || tabGroup <= CurrentSeasonWeek;
        }

        public static TimeSpan GetRemainingTime()
        {
            var rem = new DateTime(Data.SeasonEndUtcTicks, DateTimeKind.Utc) - DateTime.UtcNow;
            return rem > TimeSpan.Zero ? rem : TimeSpan.Zero;
        }

        public static bool IsSeasonActive => DateTime.UtcNow.Ticks < Data.SeasonEndUtcTicks;

        public static void Load()
        {
            owner = EventClock.Owner;
            cached = null;
            string raw = PlayerPrefs.GetString(EventClock.AccountKey(PrefKey, owner), "");
            if (!string.IsNullOrEmpty(raw))
            {
                try { cached = JsonUtility.FromJson<SeasonPassSaveData>(raw); }
                catch { cached = null; }
            }
            if (cached == null)
            {
                cached = new SeasonPassSaveData
                {
                    SeasonStartUtcTicks = DateTime.UtcNow.Ticks,
                    SeasonEndUtcTicks = DateTime.UtcNow.AddDays(30).Ticks,
                    TotalExp = 0,
                    LumiPassUnlocked = false
                };
                EnsureDailyReset();
                Save();
            }
            else
            {
                bool dirty = false;
                if (cached.SeasonStartUtcTicks <= 0)
                {
                    cached.SeasonStartUtcTicks = DateTime.UtcNow.Ticks;
                    dirty = true;
                }
                if (cached.SeasonEndUtcTicks <= 0)
                {
                    cached.SeasonEndUtcTicks = DateTime.UtcNow.AddDays(30).Ticks;
                    dirty = true;
                }
                if (dirty) Save();
            }
        }

        private static void EnsureDailyReset()
        {
            if (cached == null) return;
            if (EventClock.IsNewDay(cached.LastDailyQuestDate))
            {
                cached.LastDailyQuestDate = EventClock.Today;
                if (cached.ClaimedQuestIds == null) cached.ClaimedQuestIds = new List<string>();
                if (cached.Progress == null) cached.Progress = new List<QuestProgressRecord>();

                cached.ClaimedQuestIds.RemoveAll(id => id.StartsWith("daily_"));
                SetProgressInternal("daily_login", 1);
                SetProgressInternal("craft_sigil_daily", 0);
                SetProgressInternal("boss_battle_daily", 0);
                SetProgressInternal("tet_activity_daily", 0);
                SetProgressInternal("daily_checkin_today", 0);

                // Count unique login days toward Weekly login quests
                AddProgressInternal("w1_login", 1);
                AddProgressInternal("w2_login", 1);
                AddProgressInternal("w3_login", 1);
                AddProgressInternal("w4_login", 1);
                Save();
            }
        }

        public static void Save()
        {
            if (cached == null) return;
            PlayerPrefs.SetString(EventClock.AccountKey(PrefKey, owner), JsonUtility.ToJson(cached));
            PlayerPrefs.Save();
            OnStateChanged?.Invoke();
        }

        public static void ReportQuestProgress(string actionKey, int delta = 1)
        {
            if (!IsSeasonActive) return;
            int amt = Mathf.Max(1, delta);
            if (actionKey == "craft_sigil")
            {
                AddProgressInternal("craft_sigil_daily", amt);
                AddProgressInternal("w_craft", amt);
            }
            else if (actionKey == "boss_battle")
            {
                AddProgressInternal("boss_battle_daily", amt);
                AddProgressInternal("w_boss", amt);
            }
            else if (actionKey == "tet_activity")
            {
                AddProgressInternal("tet_activity_daily", amt);
                AddProgressInternal("w_tet", amt);
            }
            else if (actionKey == "daily_checkin")
            {
                AddProgressInternal("daily_checkin_today", amt);
                AddProgressInternal("w_checkin", amt);
            }
            Save();
        }

        private static int GetProgressInternal(string key)
        {
            var list = Data.Progress;
            if (list == null) return 0;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Key == key) return list[i].Count;
            return 0;
        }

        private static void SetProgressInternal(string key, int value)
        {
            if (cached.Progress == null) cached.Progress = new List<QuestProgressRecord>();
            for (int i = 0; i < cached.Progress.Count; i++)
            {
                if (cached.Progress[i].Key == key)
                {
                    cached.Progress[i].Count = value;
                    return;
                }
            }
            cached.Progress.Add(new QuestProgressRecord { Key = key, Count = value });
        }

        private static void AddProgressInternal(string key, int delta)
        {
            SetProgressInternal(key, GetProgressInternal(key) + Mathf.Max(1, delta));
        }

        /// <summary>
        /// 25 structured quests across Daily (0) and Weeks 1..4 (30-Day Season Pass!).
        /// </summary>
        public static readonly SeasonQuestDef[] Quests =
        {
            // DAILY (Tab 0)
            new SeasonQuestDef("daily_login", "Log in to LumiWorld today", 0, 1, 80, "daily_login"),
            new SeasonQuestDef("daily_checkin", "Claim Daily Login or Welcome Gift", 0, 1, 90, "daily_checkin_today"),
            new SeasonQuestDef("daily_sigil", "Craft Eclipse Sigils (+10)", 0, 1, 100, "craft_sigil_daily"),
            new SeasonQuestDef("daily_boss", "Challenge Umbral Leviathan once", 0, 1, 120, "boss_battle_daily"),
            new SeasonQuestDef("daily_tet", "Join any Spring Festival activity (Quiz / Chess / Tree)", 0, 1, 100, "tet_activity_daily"),

            // WEEK 1 (Tab 1)
            new SeasonQuestDef("w1_login3", "Week 1: Log in 3 days", 1, 3, 200, "w1_login"),
            new SeasonQuestDef("w1_checkin2", "Week 1: Claim 2 Daily Login gifts", 1, 2, 200, "w_checkin"),
            new SeasonQuestDef("w1_boss2", "Week 1: Battle World Boss 2 times", 1, 2, 250, "w_boss"),
            new SeasonQuestDef("w1_craft2", "Week 1: Craft items 2 times", 1, 2, 200, "w_craft"),
            new SeasonQuestDef("w1_tet2", "Week 1: Complete 2 Spring Festival activities", 1, 2, 220, "w_tet"),

            // WEEK 2 (Tab 2)
            new SeasonQuestDef("w2_login7", "Week 2: Log in 7 days total", 2, 7, 250, "w2_login"),
            new SeasonQuestDef("w2_checkin5", "Week 2: Claim 5 Daily Login gifts", 2, 5, 250, "w_checkin"),
            new SeasonQuestDef("w2_boss5", "Week 2: Battle World Boss 5 times", 2, 5, 300, "w_boss"),
            new SeasonQuestDef("w2_craft5", "Week 2: Craft items 5 times", 2, 5, 250, "w_craft"),
            new SeasonQuestDef("w2_tet4", "Week 2: Complete 4 Spring Festival activities", 2, 4, 260, "w_tet"),

            // WEEK 3 (Tab 3)
            new SeasonQuestDef("w3_login14", "Week 3: Log in 14 days total", 3, 14, 300, "w3_login"),
            new SeasonQuestDef("w3_checkin10", "Week 3: Claim 10 Daily Login gifts", 3, 10, 300, "w_checkin"),
            new SeasonQuestDef("w3_boss10", "Week 3: Battle World Boss 10 times", 3, 10, 350, "w_boss"),
            new SeasonQuestDef("w3_craft8", "Week 3: Craft items 8 times", 3, 8, 300, "w_craft"),
            new SeasonQuestDef("w3_tet7", "Week 3: Complete 7 Spring Festival activities", 3, 7, 300, "w_tet"),

            // WEEK 4 (Tab 4)
            new SeasonQuestDef("w4_login21", "Week 4: Log in 21 days total", 4, 21, 400, "w4_login"),
            new SeasonQuestDef("w4_checkin15", "Week 4: Claim 15 Daily Login gifts", 4, 15, 350, "w_checkin"),
            new SeasonQuestDef("w4_boss15", "Week 4: Battle World Boss 15 times", 4, 15, 400, "w_boss"),
            new SeasonQuestDef("w4_craft12", "Week 4: Craft items 12 times", 4, 12, 350, "w_craft"),
            new SeasonQuestDef("w4_tet10", "Week 4: Complete 10 Spring Festival activities", 4, 10, 350, "w_tet")
        };

        public static int GetQuestProgress(SeasonQuestDef q) => GetProgressInternal(q.ProgressKey);
        public static bool IsQuestClaimed(string questId) => Data.ClaimedQuestIds != null && Data.ClaimedQuestIds.Contains(questId);

        public static bool HasClaimableQuest(int filterGroup = -1)
        {
            if (!IsSeasonActive) return false;
            for (int i = 0; i < Quests.Length; i++)
            {
                var q = Quests[i];
                if (filterGroup >= 0 && q.TabGroup != filterGroup) continue;
                if (!IsQuestWeekUnlocked(q.TabGroup)) continue;
                if (!IsQuestClaimed(q.Id) && GetQuestProgress(q) >= q.Target)
                    return true;
            }
            return false;
        }

        public static bool TryClaimQuest(string questId, out string message)
        {
            if (!IsSeasonActive) { message = "This season has ended. Unlocked rewards can still be claimed."; return false; }
            for (int i = 0; i < Quests.Length; i++)
            {
                var q = Quests[i];
                if (q.Id != questId) continue;
                if (!IsQuestWeekUnlocked(q.TabGroup))
                {
                    message = $"Week {q.TabGroup} is locked! Currently in Week {CurrentSeasonWeek}.";
                    return false;
                }
                if (IsQuestClaimed(q.Id)) { message = "Quest already claimed."; return false; }
                if (GetQuestProgress(q) < q.Target) { message = "Complete this quest first!"; return false; }

                Data.ClaimedQuestIds.Add(q.Id);
                Data.TotalExp = Mathf.Min(MaxLevel * ExpPerLevel, Data.TotalExp + q.ExpReward);
                Save();
                message = $"+{q.ExpReward} Pass EXP! Now Lv. {CurrentLevel}/{MaxLevel}!";
                return true;
            }
            message = "Quest not found.";
            return false;
        }

        public static bool IsFreeClaimed(int level) => (Data.FreeClaimedMask & (1 << (level - 1))) != 0;
        public static bool IsPaidClaimed(int level) => (Data.PaidClaimedMask & (1 << (level - 1))) != 0;

        public static bool HasAnyClaimableReward()
        {
            int lv = CurrentLevel;
            bool paid = Data.LumiPassUnlocked;
            for (int i = 1; i <= lv; i++)
            {
                if (!IsFreeClaimed(i)) return true;
                if (paid && !IsPaidClaimed(i)) return true;
            }
            return false;
        }

        // GemWallet bỏ callback khi phiên đăng nhập đổi, nên trạng thái chờ gắn với phiên thay vì chỉ một cờ bool
        private static int unlockEpoch = -1;
        public static bool IsUnlockPending => unlockEpoch == GameSession.Epoch;

        public const string UnconfirmedMessage = "Purchase not confirmed. Tap the button to finish it. You will not be charged twice.";
        /// <summary>Có giao dịch mua Pass chưa rõ kết quả (kể cả từ lần chơi trước).</summary>
        public static bool HasUnconfirmedPurchase => !Data.LumiPassUnlocked && !string.IsNullOrEmpty(Data.PendingUnlockKey);

        /// <summary>
        /// Mua Lumi Pass. Chỉ mở khi server báo đã trừ Gem. Khóa giao dịch được lưu trước khi gửi: chưa biết kết quả
        /// thì giữ khóa để lần bấm sau (kể cả sau khi mở lại game hoặc hết mùa) hỏi lại đúng giao dịch đó.
        /// </summary>
        public static void UnlockLumiPass(Action<bool, string> done)
        {
            if (IsUnlockPending) { done?.Invoke(false, "Your purchase is still being processed..."); return; }
            if (Data.LumiPassUnlocked) { done?.Invoke(false, "Lumi Pass is already unlocked!"); return; }
            bool resume = HasUnconfirmedPurchase;
            if (!resume && !IsSeasonActive) { done?.Invoke(false, "This season has ended."); return; }

            string buyer = EventClock.Owner;
            unlockEpoch = GameSession.Epoch;
            if (!resume)
            {
                Data.PendingUnlockKey = Guid.NewGuid().ToString("N");
                Save();
            }
            GemWallet.SpendWithKey(LumiPassGemCost, "SeasonPass_LumiPass_S1", Data.PendingUnlockKey, resume, (outcome, err) =>
            {
                unlockEpoch = -1;
                if (EventClock.Owner != buyer) return; // khóa vẫn nằm trong dữ liệu của tài khoản cũ
                bool ok = outcome == GemWallet.GemSpendOutcome.Spent;
                if (outcome == GemWallet.GemSpendOutcome.Unknown)
                {
                    done?.Invoke(false, $"{err} {UnconfirmedMessage}".Trim());
                    return;
                }
                if (ok) Data.LumiPassUnlocked = true;
                Data.PendingUnlockKey = "";
                Save();
                done?.Invoke(ok, ok ? $"Lumi Pass Unlocked with {LumiPassGemCost} Gems! Claim all premium rewards now!"
                    : string.IsNullOrEmpty(err) ? "Could not unlock Lumi Pass. No Gems were spent." : err);
            });
        }

        // Cấp phần thưởng một ô rồi mới đánh dấu đã nhận. Thẻ chưa vào tay được thì ô vẫn chưa nhận.
        private static bool GrantTier(SeasonPassTierReward tier, bool isPaid, ref int coins, ref int food, ref int shields, out Sprite sprite)
        {
            sprite = null;
            string cardId = isPaid ? tier.PaidCardId : tier.FreeCardId;
            if (!string.IsNullOrEmpty(cardId) && !EventRewardGrantHelper.GrantRealCard(cardId, 1, out _, out sprite)) return false;
            if (isPaid) Data.PaidClaimedMask |= 1 << (tier.Level - 1);
            else Data.FreeClaimedMask |= 1 << (tier.Level - 1);
            // Client không cấp được Gem (server giữ): phần Gem của bảng thưởng trả bằng Coins, 1 Gem = 10 Coins
            coins += isPaid ? tier.PaidCoins + tier.PaidGems * 10 : tier.FreeCoins + tier.FreeGems * 10;
            food += isPaid ? tier.PaidFood : tier.FreeFood;
            if (isPaid) shields += tier.PaidShields;
            return true;
        }

        private static string PayTotals(int coins, int food, int shields)
        {
            Save();
            if (coins > 0) CurrencyWallet.Instance?.Add(coins, CoinReason.Milestone);
            int stored = EventRewardGrantHelper.GrantFoodOrMail(EventRewardGrantHelper.DefaultFoodId, food, "Season Pass");
            if (shields > 0) LumiWorld.Shields.DisasterShieldState.GrantShield(shields, "Season Pass");
            var parts = new List<string>();
            if (coins > 0) parts.Add($"+{coins:N0} Coins");
            if (food > 0) parts.Add(stored < food ? $"+{stored} Food ({food - stored} sent to Mailbox)" : $"+{food} Food");
            if (shields > 0) parts.Add($"+{shields} Disaster Shield");
            return string.Join(", ", parts);
        }

        /// <summary>
        /// Claims a single unlocked reward cell (either Free track or Lumi Pass track) at the specified level.
        /// </summary>
        public static bool TryClaimSingleReward(int level, bool isPaid, out string message)
        {
            if (level < 1 || level > MaxLevel) { message = "Invalid tier."; return false; }
            if (level > CurrentLevel)
            {
                message = $"Reach Lv. {level} first by completing Quests!";
                return false;
            }
            if (isPaid && !Data.LumiPassUnlocked)
            {
                message = $"Unlock Lumi Pass ({LumiPassGemCost} Gems) to claim premium rewards!";
                return false;
            }

            if (!isPaid && IsFreeClaimed(level)) { message = "Already claimed!"; return false; }
            if (isPaid && IsPaidClaimed(level)) { message = "Already claimed!"; return false; }

            var tier = GetTierReward(level);
            int coins = 0, food = 0, shields = 0;
            if (!GrantTier(tier, isPaid, ref coins, ref food, ref shields, out Sprite popupSpr))
            {
                message = EventRewardGrantHelper.CardNotReadyMessage;
                return false;
            }
            string totals = PayTotals(coins, food, shields);
            message = $"Claimed Lv. {level} {(isPaid ? "Lumi Pass" : "Free")}: {(isPaid ? tier.PaidTitle : tier.FreeTitle)}!";
            EventRewardGrantHelper.ShowRewardPopup(isPaid ? "Lumi Pass Reward!" : "Reward Claimed!", $"{message}\n{totals}", popupSpr);
            return true;
        }

        public static int ClaimAllAvailable(out string message)
        {
            int lv = CurrentLevel;
            bool paid = Data.LumiPassUnlocked;
            int claimedCount = 0, failed = 0, coins = 0, food = 0, shields = 0;
            for (int i = 1; i <= lv; i++)
            {
                var tier = GetTierReward(i);
                if (!IsFreeClaimed(i))
                {
                    if (GrantTier(tier, false, ref coins, ref food, ref shields, out _)) claimedCount++;
                    else failed++;
                }
                if (paid && !IsPaidClaimed(i))
                {
                    if (GrantTier(tier, true, ref coins, ref food, ref shields, out _)) claimedCount++;
                    else failed++;
                }
            }

            if (claimedCount == 0)
            {
                message = failed > 0 ? EventRewardGrantHelper.CardNotReadyMessage
                    : "No unlocked rewards left to claim. Complete Quests to level up!";
                return 0;
            }

            message = $"Claimed {claimedCount} rewards ({PayTotals(coins, food, shields)})!";
            if (failed > 0) message += $" {failed} card reward(s) can be claimed later.";
            return claimedCount;
        }

        // 20 completely unique creatures across all 30 levels (ZERO duplicates between Free & Lumi Pass!)
        private static readonly (string name, string cardKey, string avatarPath)[] FreeUniqueCreatures =
        {
            ("Spriglide", "spriglide", "CreatureAvatars/01_Spriglide"),
            ("Bramblet",  "bramblet",  "CreatureAvatars/02_Bramblet"),
            ("Frondle",   "frondle",   "CreatureAvatars/03_Frondle"),
            ("Petaluff",  "petaluff",  "CreatureAvatars/04_Petaluff"),
            ("Dandrift",  "dandrift",  "CreatureAvatars/05_Dandrift")
        };

        private static readonly (string name, string cardKey, string avatarPath)[] PaidUniqueCreatures =
        {
            ("Fernkin",    "fernkin",    "CreatureAvatars/14_Fernkin"),
            ("Lotelle",    "lotelle",    "CreatureAvatars/10_Lotelle"),
            ("Heathorn",   "heathorn",   "CreatureAvatars/07_Heathorn"),
            ("Galume",     "galume",     "CreatureAvatars/06_Galume"),
            ("Reedle",     "reedle",     "CreatureAvatars/08_Reedle"),
            ("Craggle",    "craggle",    "CreatureAvatars/09_Craggle"),
            ("Iriwing",    "iriwing",    "CreatureAvatars/11_Iriwing"),
            ("Rivlet",     "rivlet",     "CreatureAvatars/12_Rivlet"),
            ("Pebbara",    "pebbara",    "CreatureAvatars/13_Pebbara"),
            ("Puddleaf",   "puddleaf",   "CreatureAvatars/15_Puddleaf"),
            ("Heliko",     "heliko",     "CreatureAvatars/16_Heliko"),
            ("Ashplume",   "ashplume",   "CreatureAvatars/Avatar_Ashplume"),
            ("Agavethorn", "agavethorn", "CreatureAvatars/Avatar_Agavethorn"),
            ("Ambersting", "ambersting", "CreatureAvatars/Avatar_Ambersting"),
            ("Cinderlotl", "cinderlotl", "CreatureAvatars/Avatar_Cinderlotl")
        };

        /// <summary>
        /// Long-term permanent LumiWorld rewards across all 30 levels with 20 UNIQUE creatures (zero duplicates!).
        /// </summary>
        public static SeasonPassTierReward GetTierReward(int level)
        {
            if (level == MaxLevel)
            {
                return new SeasonPassTierReward(
                    30,
                    "Golden Catalyst + 2.5K", PassRewardIcon.GoldenCatalyst, 2500, 0, 100, "catalyst_gold",
                    "Epic Auroradon + 2.7K", PassRewardIcon.EpicCreature, 1500, 120, 150, "creature_auroradon"
                );
            }

            int cycle = (level - 1) / 6; // 0..4
            int m = (level - 1) % 6;
            switch (m)
            {
                case 0:
                    return new SeasonPassTierReward(level,
                        $"{400 + level * 25} Coins", PassRewardIcon.Coins, 400 + level * 25, 0, 0, null,
                        $"{(25 + level) * 10} Gold Coins", PassRewardIcon.Coins, (25 + level) * 10, 0, 0, null);
                case 1:
                    return new SeasonPassTierReward(level,
                        $"x{30 + level * 2} Berry Food", PassRewardIcon.FoodPack, 0, 0, 30 + level * 2, null,
                        "Silver Catalyst + 600", PassRewardIcon.SilverCatalyst, 450, 15, 0, "catalyst_silver");
                case 2:
                {
                    var pc = PaidUniqueCreatures[Mathf.Clamp(cycle * 3, 0, PaidUniqueCreatures.Length - 1)];
                    return new SeasonPassTierReward(level,
                        "Leafwood Biome Card", PassRewardIcon.CardLeafwood, 200, 0, 0, "leafwood_001",
                        $"{pc.name} Card", PassRewardIcon.CreatureFernkin, 250, 0, 0, pc.cardKey,
                        null, pc.avatarPath);
                }
                case 3:
                {
                    var fc = FreeUniqueCreatures[Mathf.Clamp(cycle, 0, FreeUniqueCreatures.Length - 1)];
                    return new SeasonPassTierReward(level,
                        $"{fc.name} Creature", PassRewardIcon.CreatureSpriglide, 200, 0, 0, fc.cardKey,
                        "Disaster Shield", PassRewardIcon.DisasterShield, 350, 20, 0, null,
                        fc.avatarPath, null, 1);
                }
                case 4:
                {
                    var pc = PaidUniqueCreatures[Mathf.Clamp(cycle * 3 + 1, 0, PaidUniqueCreatures.Length - 1)];
                    return new SeasonPassTierReward(level,
                        "Bloomfield Card", PassRewardIcon.CardBloomfield, 250, 0, 25, "bloomfield_001",
                        $"{pc.name} Card", PassRewardIcon.CreatureLotelle, 300, 20, 0, pc.cardKey,
                        null, pc.avatarPath);
                }
                default:
                {
                    var pc = PaidUniqueCreatures[Mathf.Clamp(cycle * 3 + 2, 0, PaidUniqueCreatures.Length - 1)];
                    return new SeasonPassTierReward(level,
                        $"x{50 + level * 2} Food Pack", PassRewardIcon.FoodPack, 200, 0, 50 + level * 2, null,
                        $"{pc.name} Card", PassRewardIcon.CreatureHeathorn, 400, 25, 0, pc.cardKey,
                        null, pc.avatarPath);
                }
            }
        }
    }
}
