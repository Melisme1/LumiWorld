using System;
using System.Collections.Generic;
using UnityEngine;
using LumiWorld.Acs;

namespace LumiWorld.Events.WorldBoss
{
    public enum RpsChoice
    {
        Rock = 0,
        Scissors = 1,
        Paper = 2
    }

    [Serializable]
    public sealed class RealBossRankRecord
    {
        public string PlayerName;
        public int Score;
    }

    [Serializable]
    public sealed class WorldBossSaveData
    {
        public long EventEndUtcTicks;
        public int EclipseSigils = 25;
        public int PlayerScore = 0;
        public float GlobalCleansingPercent = 0f;
        public int ClaimedChestMask = 0; // bits 0..3 for 25%, 50%, 75%, 100%
        public int TotalBattlesPlayed = 0;
        public int TotalSigilsCrafted = 0;
        public List<RealBossRankRecord> RealLeaderboard = new List<RealBossRankRecord>();
    }

    public readonly struct BossLeaderboardEntry
    {
        public readonly int Rank;
        public readonly string PlayerName;
        public readonly int Score;
        public readonly string RewardSummary;
        public readonly bool IsLocalPlayer;

        public BossLeaderboardEntry(int rank, string playerName, int score, string rewardSummary, bool isLocalPlayer)
        {
            Rank = rank;
            PlayerName = playerName;
            Score = score;
            RewardSummary = rewardSummary;
            IsLocalPlayer = isLocalPlayer;
        }
    }

    /// <summary>
    /// Persistent state, fair >50/50 RPS engine, Global Cleansing milestones,
    /// Top 1-10 Server Leaderboard, and +20% Storm/Cyclone/Rain disaster aura for World Boss.
    /// </summary>
    public static class WorldBossState
    {
        private const string PrefKey = "LumiWorld.Event.WorldBoss.S1.Real.v2";
        private static WorldBossSaveData cached;
        private static string owner;
        private static readonly System.Random rng = new System.Random();

        public static event Action OnStateChanged;

        public static WorldBossSaveData Data
        {
            get
            {
                if (cached == null || owner != EventClock.Owner) Load();
                return cached;
            }
        }

        public static bool IsWorldBossActive
        {
            get
            {
                var d = Data;
                return d.GlobalCleansingPercent < 100f && DateTime.UtcNow.Ticks < d.EventEndUtcTicks;
            }
        }

        public static TimeSpan GetRemainingTime()
        {
            var rem = new DateTime(Data.EventEndUtcTicks, DateTimeKind.Utc) - DateTime.UtcNow;
            return rem > TimeSpan.Zero ? rem : TimeSpan.Zero;
        }

        /// <summary>
        /// Returns true if the given disaster is one of the 3 sea-storm hazards amplified (+20%)
        /// by Umbral Leviathan: Storm (MonsoonTempest), Tornado (Cyclone), Rain (RainSquall).
        /// </summary>
        public static bool IsBossAmplifiedDisaster(DisasterKind kind)
        {
            return kind == DisasterKind.MonsoonTempest ||
                   kind == DisasterKind.Cyclone ||
                   kind == DisasterKind.RainSquall;
        }

        /// <summary>
        /// Returns 1.20f (+20% frequency) while World Boss is active and un-cleansed; otherwise 1.0f.
        /// </summary>
        public static float GetDisasterFrequencyMultiplier()
        {
            return IsWorldBossActive ? 1.20f : 1.0f;
        }

        public static void Load()
        {
            owner = EventClock.Owner;
            cached = null;
            string raw = PlayerPrefs.GetString(EventClock.AccountKey(PrefKey, owner), "");
            if (!string.IsNullOrEmpty(raw))
            {
                try { cached = JsonUtility.FromJson<WorldBossSaveData>(raw); }
                catch { cached = null; }
            }
            if (cached == null)
            {
                cached = new WorldBossSaveData
                {
                    EventEndUtcTicks = DateTime.UtcNow.AddDays(13).AddHours(18).Ticks,
                    EclipseSigils = 25,
                    PlayerScore = 0,
                    GlobalCleansingPercent = 0f,
                    RealLeaderboard = new List<RealBossRankRecord>()
                };
                Save();
            }
            else if (cached.EventEndUtcTicks <= 0)
            {
                cached.EventEndUtcTicks = DateTime.UtcNow.AddDays(13).AddHours(18).Ticks;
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

        /// <summary>
        /// Crafts +10 Eclipse Sigils for 150 Coins. Also advances Season Pass quest progress.
        /// </summary>
        public static bool TryCraftSigils(int batchCount, out string message)
        {
            if (!IsWorldBossActive) { message = "The World Boss event has ended."; return false; }
            int count = Mathf.Max(1, batchCount);
            int coinCost = 150 * count;
            int sigilsGain = 10 * count;
            var wallet = CurrencyWallet.Instance;
            if (wallet != null && (!wallet.CanAfford(coinCost) || !wallet.TrySpend(coinCost, CoinReason.CardPurchase)))
            {
                message = $"Need {coinCost} Coins to craft {sigilsGain} Eclipse Sigils!";
                return false;
            }
            Data.EclipseSigils += sigilsGain;
            Data.TotalSigilsCrafted += sigilsGain;
            Save();
            SeasonPass.SeasonPassState.ReportQuestProgress("craft_sigil", count);
            message = $"Crafted +{sigilsGain} Eclipse Sigils (-{coinCost} Coins)!";
            return true;
        }

        /// <summary>
        /// Commits Boss's secret RPS choice BEFORE the player chooses (never reads player input),
        /// and reveals 1 guaranteed false option as the Boss Hint so odds are strictly >50/50.
        /// </summary>
        public static void PrepareBossRound(out RpsChoice bossSecret, out RpsChoice eliminatedHint)
        {
            bossSecret = (RpsChoice)rng.Next(0, 3);
            int offset = rng.Next(1, 3); // 1 or 2 -> guaranteed != bossSecret
            eliminatedHint = (RpsChoice)(((int)bossSecret + offset) % 3);
        }

        /// <summary>
        /// Resolves RPS round. Outcome: +1 Win (keeps bet + bet*100 pts), 0 Draw (keeps bet + bet*25 pts), -1 Loss (loses bet).
        /// </summary>
        public static void ResolveRound(RpsChoice playerChoice, RpsChoice bossSecret, int betAmount, out int outcome, out int pointsEarned)
        {
            var d = Data;
            int bet = Mathf.Clamp(betAmount, 1, Mathf.Max(1, d.EclipseSigils));
            d.TotalBattlesPlayed++;

            if (playerChoice == bossSecret)
            {
                outcome = 0; // Draw: fair refund + small clash bonus!
                pointsEarned = bet * 25;
                d.PlayerScore += pointsEarned;
                d.GlobalCleansingPercent = Mathf.Min(100f, d.GlobalCleansingPercent + Mathf.Clamp(bet * 0.02f, 0.05f, 1.5f));
            }
            else if ((playerChoice == RpsChoice.Rock && bossSecret == RpsChoice.Scissors) ||
                     (playerChoice == RpsChoice.Scissors && bossSecret == RpsChoice.Paper) ||
                     (playerChoice == RpsChoice.Paper && bossSecret == RpsChoice.Rock))
            {
                outcome = 1; // Victory!
                pointsEarned = bet * 100;
                d.PlayerScore += pointsEarned;
                d.GlobalCleansingPercent = Mathf.Min(100f, d.GlobalCleansingPercent + Mathf.Clamp(bet * 0.08f, 0.15f, 4.0f));
            }
            else
            {
                outcome = -1; // Defeat: lose staked Sigils
                pointsEarned = 0;
                d.EclipseSigils = Mathf.Max(0, d.EclipseSigils - bet);
            }

            UpdateRealPlayerLeaderboardRecord(d);
            Save();
            SeasonPass.SeasonPassState.ReportQuestProgress("boss_battle", 1);
        }

        private static string GetCurrentRealPlayerName()
        {
            string u = AuthSession.Username;
            return !string.IsNullOrWhiteSpace(u) ? u.Trim() : "You";
        }

        private static void UpdateRealPlayerLeaderboardRecord(WorldBossSaveData d)
        {
            if (d.RealLeaderboard == null) d.RealLeaderboard = new List<RealBossRankRecord>();
            string name = GetCurrentRealPlayerName();
            for (int i = 0; i < d.RealLeaderboard.Count; i++)
            {
                if (string.Equals(d.RealLeaderboard[i].PlayerName, name, StringComparison.OrdinalIgnoreCase))
                {
                    d.RealLeaderboard[i].Score = d.PlayerScore;
                    return;
                }
            }
            d.RealLeaderboard.Add(new RealBossRankRecord { PlayerName = name, Score = d.PlayerScore });
        }

        public static bool IsChestClaimed(int index)
        {
            return (Data.ClaimedChestMask & (1 << index)) != 0;
        }

        public static float GetChestThreshold(int index)
        {
            switch (index)
            {
                case 0: return 25f;
                case 1: return 50f;
                case 2: return 75f;
                default: return 100f;
            }
        }

        public static bool TryClaimGlobalChest(int index, out string message)
        {
            if (index < 0 || index > 3) { message = "Invalid chest."; return false; }
            if (IsChestClaimed(index)) { message = "Chest already claimed!"; return false; }
            float req = GetChestThreshold(index);
            if (Data.GlobalCleansingPercent < req)
            {
                message = $"Server Cleansing must reach {req:0}% first!";
                return false;
            }

            Data.ClaimedChestMask |= (1 << index);
            var wallet = CurrencyWallet.Instance;
            switch (index)
            {
                case 0:
                    wallet?.Add(600, CoinReason.Milestone);
                    Data.EclipseSigils += 10;
                    message = "25% Chest: +600 Coins & +10 Eclipse Sigils!";
                    break;
                case 1:
                    wallet?.Add(900, CoinReason.Milestone);
                    Data.EclipseSigils += 15;
                    message = "50% Chest: +900 Coins & +15 Eclipse Sigils!";
                    break;
                case 2:
                    wallet?.Add(1600, CoinReason.Milestone);
                    Data.EclipseSigils += 20;
                    message = "75% Chest: +1,600 Coins & +20 Eclipse Sigils!";
                    break;
                default:
                    wallet?.Add(3000, CoinReason.Milestone);
                    Data.EclipseSigils += 35;
                    message = "100% Cleansing Chest: +3,000 Coins & +35 Eclipse Sigils!";
                    break;
            }
            Save();
            return true;
        }

        public static List<BossLeaderboardEntry> GetTop10Leaderboard()
        {
            var d = Data;
            string localName = GetCurrentRealPlayerName();
            var realList = new List<RealBossRankRecord>();
            if (d.RealLeaderboard != null)
                realList.AddRange(d.RealLeaderboard);

            bool hasLocal = false;
            for (int i = 0; i < realList.Count; i++)
            {
                if (string.Equals(realList[i].PlayerName, localName, StringComparison.OrdinalIgnoreCase))
                {
                    realList[i].Score = d.PlayerScore;
                    hasLocal = true;
                    break;
                }
            }
            if (!hasLocal && d.PlayerScore > 0)
            {
                realList.Add(new RealBossRankRecord { PlayerName = localName, Score = d.PlayerScore });
            }

            realList.Sort((a, b) => b.Score.CompareTo(a.Score));

            var result = new List<BossLeaderboardEntry>(10);
            for (int i = 0; i < 10; i++)
            {
                int rank = i + 1;
                if (i < realList.Count)
                {
                    var rec = realList[i];
                    bool isLocal = string.Equals(rec.PlayerName, localName, StringComparison.OrdinalIgnoreCase);
                    string display = isLocal ? $"{rec.PlayerName} (You)" : rec.PlayerName;
                    result.Add(new BossLeaderboardEntry(rank, display, rec.Score, GetRankRewardSummary(rank), isLocal));
                }
                else
                {
                    result.Add(new BossLeaderboardEntry(rank, "---", 0, GetRankRewardSummary(rank), false));
                }
            }
            return result;
        }

        public static string GetRankRewardSummary(int rank)
        {
            if (rank == 1) return "Epic Astralevi + 500 Gems + Gold Frame";
            if (rank == 2) return "350 Gems + 5 Golden Catalysts";
            if (rank == 3) return "250 Gems + 3 Golden Catalysts";
            if (rank <= 5) return "180 Gems + 2 Golden Catalysts";
            return "100 Gems + 2 Silver Catalysts";
        }

        public static string ChoiceDisplayName(RpsChoice c)
        {
            switch (c)
            {
                case RpsChoice.Rock: return "Rock";
                case RpsChoice.Scissors: return "Scissors";
                default: return "Paper";
            }
        }
    }
}
