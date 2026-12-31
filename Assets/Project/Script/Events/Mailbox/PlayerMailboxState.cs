using System;
using System.Collections.Generic;
using UnityEngine;
using LumiWorld.Guardians;

namespace LumiWorld.Events.Mailbox
{
    public enum MailAttachmentKind
    {
        Coins = 0,
        Food = 1,
        Card = 2,
        Guardian = 3
    }

    [Serializable]
    public sealed class MailAttachment
    {
        public MailAttachmentKind Kind;
        /// <summary>Card ID/keyword (e.g. "spriglide", "rain", "leafwood") or Guardian ID ("guardian.tet2026.goat").</summary>
        public string ItemId;
        public string DisplayLabel;
        public int Amount = 1;
        public string IconPath;
    }

    [Serializable]
    public sealed class PlayerMailEntry
    {
        public string MailId;
        public string Title;
        public string Body;
        public string Sender = "LumiWorld Events";
        public long CreatedUtcTicks;
        public long ExpireUtcTicks;
        public bool IsClaimed;
        public List<MailAttachment> Attachments = new List<MailAttachment>();
    }

    [Serializable]
    public sealed class PlayerMailboxSaveData
    {
        public List<PlayerMailEntry> Mails = new List<PlayerMailEntry>();
    }

    /// <summary>
    /// Reusable per-account Mailbox state supporting Giftcodes, Reviewer/Tester Guardian drops,
    /// World Boss leaderboard payouts, and future backend server system mails.
    /// </summary>
    public static class PlayerMailboxState
    {
        private const string PrefPrefix = "LumiWorld.PlayerMailbox.v1.";
        private static string loadedKey = "";
        private static PlayerMailboxSaveData cached;

        public static event Action Changed;

        private static string GetAccountPrefKey()
        {
            string u = !string.IsNullOrWhiteSpace(AuthSession.Username) ? AuthSession.Username.Trim().ToLowerInvariant() : "guest";
            return PrefPrefix + u;
        }

        public static PlayerMailboxSaveData Data
        {
            get
            {
                string key = GetAccountPrefKey();
                if (cached == null || !string.Equals(loadedKey, key, StringComparison.Ordinal))
                    Load(key);
                PruneExpired();
                return cached;
            }
        }

        public static int UnclaimedCount
        {
            get
            {
                var list = Data.Mails;
                int c = 0;
                for (int i = 0; i < list.Count; i++)
                    if (!list[i].IsClaimed) c++;
                return c;
            }
        }

        private static void Load(string key)
        {
            loadedKey = key;
            cached = null;
            string raw = PlayerPrefs.GetString(key, "");
            if (!string.IsNullOrEmpty(raw))
            {
                try { cached = JsonUtility.FromJson<PlayerMailboxSaveData>(raw); }
                catch { cached = null; }
            }
            if (cached == null) cached = new PlayerMailboxSaveData();
            if (cached.Mails == null) cached.Mails = new List<PlayerMailEntry>();
        }

        private static void PruneExpired()
        {
            if (cached == null || cached.Mails == null) return;
            long now = DateTime.UtcNow.Ticks;
            int removed = cached.Mails.RemoveAll(m => m == null || (m.ExpireUtcTicks > 0 && now > m.ExpireUtcTicks));
            if (removed > 0) Save();
        }

        public static void Save()
        {
            if (cached == null || string.IsNullOrEmpty(loadedKey)) return;
            PlayerPrefs.SetString(loadedKey, JsonUtility.ToJson(cached));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static PlayerMailEntry SendMail(string title, string body, string sender, List<MailAttachment> attachments, int expireDays = 30)
        {
            var d = Data;
            var mail = new PlayerMailEntry
            {
                MailId = Guid.NewGuid().ToString("N").Substring(0, 12),
                Title = title ?? "System Reward",
                Body = body ?? "",
                Sender = string.IsNullOrEmpty(sender) ? "LumiWorld Events" : sender,
                CreatedUtcTicks = DateTime.UtcNow.Ticks,
                ExpireUtcTicks = DateTime.UtcNow.AddDays(Mathf.Max(1, expireDays)).Ticks,
                IsClaimed = false,
                Attachments = attachments ?? new List<MailAttachment>()
            };
            d.Mails.Insert(0, mail);
            Save();
            return mail;
        }

        public static bool TryClaimMail(string mailId, out string summary, out Sprite highlightSprite)
        {
            summary = "";
            highlightSprite = null;
            var list = Data.Mails;
            for (int i = 0; i < list.Count; i++)
            {
                var m = list[i];
                if (m == null || m.MailId != mailId) continue;
                if (m.IsClaimed) { summary = "Mail already claimed!"; return false; }

                m.IsClaimed = true;
                var parts = new List<string>();
                GrantAttachments(m.Attachments, parts, ref highlightSprite);
                Save();
                summary = parts.Count > 0
                    ? $"Claimed: {string.Join(", ", parts)}!"
                    : "Mail claimed!";
                return true;
            }
            summary = "Mail not found.";
            return false;
        }

        public static int ClaimAllMails(out string summary)
        {
            var list = Data.Mails;
            int count = 0;
            var parts = new List<string>();
            Sprite dummy = null;

            for (int i = 0; i < list.Count; i++)
            {
                var m = list[i];
                if (m == null || m.IsClaimed) continue;
                m.IsClaimed = true;
                GrantAttachments(m.Attachments, parts, ref dummy);
                count++;
            }

            if (count == 0)
            {
                summary = "No unclaimed mails left!";
                return 0;
            }

            Save();
            summary = $"Claimed {count} mail(s): {string.Join(", ", parts)}!";
            return count;
        }

        public static int DeleteClaimedMails()
        {
            var list = Data.Mails;
            int removed = list.RemoveAll(m => m == null || m.IsClaimed);
            if (removed > 0) Save();
            return removed;
        }

        public static Sprite ResolveAttachmentSprite(MailAttachment att)
        {
            if (att == null) return EconomyHUD.CoinSprite;
            if (!string.IsNullOrEmpty(att.IconPath))
            {
                var sp = Resources.Load<Sprite>(att.IconPath);
                if (sp != null) return sp;
            }
            switch (att.Kind)
            {
                case MailAttachmentKind.Coins: return EconomyHUD.CoinSprite;
                case MailAttachmentKind.Food: return Resources.Load<Sprite>("Events/Tet2026/Tet_Icon_BanhChung");
                case MailAttachmentKind.Guardian: return Resources.Load<Sprite>("Guardians/Goat_CardArt") ?? Resources.Load<Sprite>("Guardians/Goat_Portrait");
                case MailAttachmentKind.Card:
                    var card = EventRewardGrantHelper.FindCardByIdOrName(att.ItemId);
                    return card != null && card.cardImage != null ? card.cardImage : EconomyHUD.CoinSprite;
                default: return EconomyHUD.CoinSprite;
            }
        }

        private static void GrantAttachments(List<MailAttachment> attachments, List<string> parts, ref Sprite highlightSprite)
        {
            if (attachments == null) return;
            for (int i = 0; i < attachments.Count; i++)
            {
                var att = attachments[i];
                if (att == null) continue;
                switch (att.Kind)
                {
                    case MailAttachmentKind.Coins:
                        if (att.Amount > 0)
                        {
                            CurrencyWallet.Instance?.Add(att.Amount, CoinReason.Milestone);
                            parts.Add($"+{att.Amount:N0} Coins");
                            if (highlightSprite == null) highlightSprite = EconomyHUD.CoinSprite;
                        }
                        break;

                    case MailAttachmentKind.Food:
                        if (att.Amount > 0)
                        {
                            GrantFoodSafe(string.IsNullOrEmpty(att.ItemId) ? "resource.leafwood.raspberries" : att.ItemId, att.Amount);
                            parts.Add($"x{att.Amount} Food");
                            if (highlightSprite == null) highlightSprite = ResolveAttachmentSprite(att);
                        }
                        break;

                    case MailAttachmentKind.Card:
                        if (EventRewardGrantHelper.GrantRealCard(att.ItemId, Mathf.Max(1, att.Amount), out string cname, out Sprite cSpr))
                        {
                            parts.Add($"{cname} x{Mathf.Max(1, att.Amount)}");
                            if (cSpr != null) highlightSprite = cSpr;
                        }
                        break;

                    case MailAttachmentKind.Guardian:
                        string gId = string.IsNullOrEmpty(att.ItemId) ? IslandGuardianManager.GoatGuardianId : att.ItemId;
                        var gMgr = IslandGuardianManager.Instance;
                        if (gMgr != null)
                        {
                            gMgr.UnlockGuardian(gId);
                            gMgr.EnsureGuardianCardInHand(gId);
                        }
                        parts.Add(!string.IsNullOrEmpty(att.DisplayLabel) ? att.DisplayLabel : "Celestial GOAT Card");
                        highlightSprite = Resources.Load<Sprite>("Guardians/Goat_CardArt") ?? Resources.Load<Sprite>("Guardians/Goat_Portrait");
                        break;
                }
            }
        }

        private static void GrantFoodSafe(string resourceId, int amount)
        {
            var inv = ResourceInventory.Instance;
            if (inv == null || amount <= 0) return;
            var all = Resources.FindObjectsOfTypeAll<ResourceData>();
            ResourceData fallback = null;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                if (string.Equals(all[i].resourceID, resourceId, StringComparison.OrdinalIgnoreCase))
                {
                    inv.AddFromAccount(all[i], amount);
                    return;
                }
                if (fallback == null && !string.IsNullOrEmpty(all[i].resourceID))
                    fallback = all[i];
            }
            if (fallback != null) inv.AddFromAccount(fallback, amount);
        }
    }
}
