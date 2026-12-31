using System;
using System.Collections.Generic;
using UnityEngine;

namespace LumiWorld.Shields
{
    [Serializable]
    public sealed class IslandShieldEntry
    {
        public string IslandId;
        public int ActiveCount;
    }

    [Serializable]
    public sealed class DisasterShieldSaveData
    {
        public int ReserveShields;
        public List<IslandShieldEntry> ActiveByIsland = new List<IslandShieldEntry>();
        public List<string> RecentBlockNotifications = new List<string>();
    }

    /// <summary>
    /// Reusable Disaster Shield state & logic (independent of UI / MonoBehaviour).
    /// - Supports Active shields displayed on each island (max 3 per island).
    /// - Supports unlimited Passive (reserve) shields used on-demand when attacked.
    /// - Can be granted from any event (Welcome Gift, Daily Login, Season Pass, Giftcode, Shop).
    /// </summary>
    public static class DisasterShieldState
    {
        public const int MaxActiveShieldsPerIsland = 3;
        private const string PrefKeyPrefix = "LumiWorld_DisasterShields_v1_";

        private static DisasterShieldSaveData cached;
        private static string cachedOwnerId;

        public static event Action OnShieldsChanged;
        public static event Action<int, string> OnShieldGranted;
        public static event Action<string, string, int> OnShieldBlocked;

        private static string CurrentOwnerKey
        {
            get
            {
                string pid = !string.IsNullOrEmpty(SaveSlot.PlayerId) ? SaveSlot.PlayerId : "local";
                return PrefKeyPrefix + pid;
            }
        }

        public static DisasterShieldSaveData Data
        {
            get
            {
                string key = CurrentOwnerKey;
                if (cached == null || cachedOwnerId != key)
                {
                    cachedOwnerId = key;
                    cached = LoadForKey(key);
                }
                return cached;
            }
        }

        private static DisasterShieldSaveData LoadForKey(string key)
        {
            string json = PlayerPrefs.GetString(key, "");
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    var parsed = JsonUtility.FromJson<DisasterShieldSaveData>(json);
                    if (parsed != null)
                    {
                        if (parsed.ActiveByIsland == null) parsed.ActiveByIsland = new List<IslandShieldEntry>();
                        if (parsed.RecentBlockNotifications == null) parsed.RecentBlockNotifications = new List<string>();
                        return parsed;
                    }
                }
                catch { }
            }
            return new DisasterShieldSaveData();
        }

        public static void Save()
        {
            if (cached == null) return;
            PlayerPrefs.SetString(CurrentOwnerKey, JsonUtility.ToJson(cached));
            PlayerPrefs.Save();
            OnShieldsChanged?.Invoke();
        }

        public static string NormalizeIslandId(string islandId)
        {
            return string.IsNullOrWhiteSpace(islandId) ? "starter" : islandId.Trim().ToLowerInvariant();
        }

        public static int ReserveShields => Mathf.Max(0, Data.ReserveShields);

        public static int GetActiveShields(string islandId)
        {
            string id = NormalizeIslandId(islandId);
            var list = Data.ActiveByIsland;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && string.Equals(list[i].IslandId, id, StringComparison.OrdinalIgnoreCase))
                    return Mathf.Clamp(list[i].ActiveCount, 0, MaxActiveShieldsPerIsland);
            }
            return 0;
        }

        private static void SetActiveShields(DisasterShieldSaveData data, string islandId, int value)
        {
            string id = NormalizeIslandId(islandId);
            int clamped = Mathf.Clamp(value, 0, MaxActiveShieldsPerIsland);
            var list = data.ActiveByIsland;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && string.Equals(list[i].IslandId, id, StringComparison.OrdinalIgnoreCase))
                {
                    list[i].ActiveCount = clamped;
                    return;
                }
            }
            list.Add(new IslandShieldEntry { IslandId = id, ActiveCount = clamped });
        }

        /// <summary>
        /// Grants Disaster Shields to the player's reserve and triggers the activation prompt UI.
        /// </summary>
        public static void GrantShield(int amount, string sourceLabel = "Reward")
        {
            if (amount <= 0) return;
            Data.ReserveShields += amount;
            Save();
            OnShieldGranted?.Invoke(amount, sourceLabel);
        }

        /// <summary>
        /// Moves 1 shield from passive reserve onto the island's visible active slots (max 3 per island).
        /// </summary>
        public static bool TryActivateOnIsland(string islandId, out string message)
        {
            string id = NormalizeIslandId(islandId);
            if (Data.ReserveShields <= 0)
            {
                message = "No Disaster Shields left in reserve.";
                return false;
            }
            int cur = GetActiveShields(id);
            if (cur >= MaxActiveShieldsPerIsland)
            {
                message = $"This island already has the maximum {MaxActiveShieldsPerIsland} active shields!";
                return false;
            }

            Data.ReserveShields--;
            SetActiveShields(Data, id, cur + 1);
            Save();
            message = $"Disaster Shield activated on this island ({cur + 1}/{MaxActiveShieldsPerIsland})!";
            return true;
        }

        /// <summary>
        /// Consumes 1 ACTIVE shield on the specified island to automatically block a visitor disaster.
        /// </summary>
        public static bool TryConsumeActiveShield(string islandId, string disasterDisplayName)
        {
            string id = NormalizeIslandId(islandId);
            int cur = GetActiveShields(id);
            if (cur <= 0) return false;

            SetActiveShields(Data, id, cur - 1);
            string note = $"Your active Disaster Shield blocked {disasterDisplayName}! ({cur - 1}/{MaxActiveShieldsPerIsland} active left)";
            Data.RecentBlockNotifications.Add(note);
            if (Data.RecentBlockNotifications.Count > 10)
                Data.RecentBlockNotifications.RemoveAt(0);
            Save();
            OnShieldBlocked?.Invoke(id, disasterDisplayName, cur - 1);
            return true;
        }

        /// <summary>
        /// Consumes 1 PASSIVE (reserve) shield when the owner confirms "Yes" on the incoming-disaster prompt.
        /// </summary>
        public static bool TryConsumeReserveShield(string islandId, string disasterDisplayName)
        {
            if (Data.ReserveShields <= 0) return false;
            Data.ReserveShields--;
            string id = NormalizeIslandId(islandId);
            Save();
            OnShieldBlocked?.Invoke(id, disasterDisplayName, Data.ReserveShields);
            return true;
        }

        // -------------------------------------------------------------------------
        // VISITOR-SIDE HELPERS (when visiting another player's island in VisitWorld)
        // -------------------------------------------------------------------------

        public static int GetVisitedOwnerActiveShields(string ownerId, string islandId)
        {
            if (string.IsNullOrEmpty(ownerId)) return 0;
            string key = PrefKeyPrefix + ownerId;
            var ownerData = LoadForKey(key);
            string id = NormalizeIslandId(islandId);
            for (int i = 0; i < ownerData.ActiveByIsland.Count; i++)
            {
                var entry = ownerData.ActiveByIsland[i];
                if (entry != null && string.Equals(entry.IslandId, id, StringComparison.OrdinalIgnoreCase))
                    return Mathf.Clamp(entry.ActiveCount, 0, MaxActiveShieldsPerIsland);
            }
            return 0;
        }

        public static bool TryConsumeVisitedOwnerActiveShield(string ownerId, string islandId, string disasterDisplayName, out int remainingActive)
        {
            remainingActive = 0;
            if (string.IsNullOrEmpty(ownerId)) return false;

            string key = PrefKeyPrefix + ownerId;
            var ownerData = LoadForKey(key);
            string id = NormalizeIslandId(islandId);
            int cur = 0;
            for (int i = 0; i < ownerData.ActiveByIsland.Count; i++)
            {
                var entry = ownerData.ActiveByIsland[i];
                if (entry != null && string.Equals(entry.IslandId, id, StringComparison.OrdinalIgnoreCase))
                {
                    cur = Mathf.Clamp(entry.ActiveCount, 0, MaxActiveShieldsPerIsland);
                    break;
                }
            }
            if (cur <= 0) return false;

            remainingActive = cur - 1;
            SetActiveShields(ownerData, id, remainingActive);
            ownerData.RecentBlockNotifications.Add($"A visitor's {disasterDisplayName} was blocked by your Disaster Shield! ({remainingActive}/{MaxActiveShieldsPerIsland} left)");
            PlayerPrefs.SetString(key, JsonUtility.ToJson(ownerData));
            PlayerPrefs.Save();

            if (cachedOwnerId == key) cached = ownerData;
            OnShieldsChanged?.Invoke();
            OnShieldBlocked?.Invoke(id, disasterDisplayName, remainingActive);
            return true;
        }

        public static string PopPendingOwnerNotification()
        {
            var list = Data.RecentBlockNotifications;
            if (list == null || list.Count == 0) return null;
            string msg = list[0];
            list.RemoveAt(0);
            Save();
            return msg;
        }
    }
}
