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
        /// <summary>Số đã cấp. Kho đầy thì cấp một phần, phần còn lại ở nguyên trong thư.</summary>
        public int GrantedAmount;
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

                var parts = new List<string>();
                m.IsClaimed = GrantAttachments(m.Attachments, parts, ref highlightSprite, out string blocked);
                Save();
                summary = parts.Count > 0 ? $"Claimed: {string.Join(", ", parts)}!" : m.IsClaimed ? "Mail claimed!" : "";
                if (!m.IsClaimed) summary = $"{summary} {blocked}".Trim();
                return m.IsClaimed || parts.Count > 0;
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
            string blocked = null;

            for (int i = 0; i < list.Count; i++)
            {
                var m = list[i];
                if (m == null || m.IsClaimed) continue;
                int before = parts.Count;
                m.IsClaimed = GrantAttachments(m.Attachments, parts, ref dummy, out string why);
                if (!m.IsClaimed) blocked = why;
                if (m.IsClaimed || parts.Count > before) count++;
            }

            if (count == 0)
            {
                summary = blocked ?? "No unclaimed mails left!";
                return 0;
            }

            Save();
            summary = $"Claimed {count} mail(s): {string.Join(", ", parts)}! {blocked}".TrimEnd();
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

        // Cấp những món còn thiếu, ghi lại phần đã cấp. Trả true khi cả thư đã cấp đủ; ngược lại blocked nêu lý do.
        private static bool GrantAttachments(List<MailAttachment> attachments, List<string> parts, ref Sprite highlightSprite, out string blocked)
        {
            blocked = null;
            if (attachments == null) return true;
            for (int i = 0; i < attachments.Count; i++)
            {
                var att = attachments[i];
                if (att == null) continue;
                bool countable = att.Kind == MailAttachmentKind.Coins || att.Kind == MailAttachmentKind.Food;
                int left = (countable ? att.Amount : Mathf.Max(1, att.Amount)) - att.GrantedAmount;
                if (left <= 0) continue;
                switch (att.Kind)
                {
                    case MailAttachmentKind.Coins:
                        if (CurrencyWallet.Instance == null) { blocked = "Your wallet is not ready yet. Try again on your island."; break; }
                        CurrencyWallet.Instance.Add(left, CoinReason.Milestone);
                        att.GrantedAmount += left;
                        parts.Add($"+{left:N0} Coins");
                        if (highlightSprite == null) highlightSprite = EconomyHUD.CoinSprite;
                        break;

                    case MailAttachmentKind.Food:
                        var food = ResourceCatalog.Find(string.IsNullOrEmpty(att.ItemId) ? EventRewardGrantHelper.DefaultFoodId : att.ItemId);
                        int stored = ResourceInventory.Instance != null ? ResourceInventory.Instance.AddFromAccount(food, left) : 0;
                        att.GrantedAmount += stored;
                        if (stored > 0)
                        {
                            parts.Add($"x{stored} Food");
                            if (highlightSprite == null) highlightSprite = ResolveAttachmentSprite(att);
                        }
                        if (stored < left)
                            blocked = food == null ? $"Unknown item '{att.ItemId}'." : $"Warehouse full: {left - stored} food is still in the mail.";
                        break;

                    case MailAttachmentKind.Card:
                        if (EventRewardGrantHelper.GrantRealCard(att.ItemId, left, out string cname, out Sprite cSpr))
                        {
                            att.GrantedAmount += left;
                            parts.Add($"{cname} x{left}");
                            if (cSpr != null) highlightSprite = cSpr;
                        }
                        else blocked = EventRewardGrantHelper.CardNotReadyMessage;
                        break;

                    case MailAttachmentKind.Guardian:
                        string gId = string.IsNullOrEmpty(att.ItemId) ? IslandGuardianManager.GoatGuardianId : att.ItemId;
                        var gMgr = IslandGuardianManager.Instance;
                        if (gMgr == null) { blocked = "Guardian system unavailable."; break; }
                        if (gMgr.GetDefinition(gId) == null) { blocked = "This Guardian is not supported in your game version. Please update."; break; }
                        gMgr.UnlockGuardian(gId);
                        gMgr.EnsureGuardianCardInHand(gId);
                        att.GrantedAmount += left;
                        parts.Add(!string.IsNullOrEmpty(att.DisplayLabel) ? att.DisplayLabel : "Celestial GOAT Card");
                        highlightSprite = Resources.Load<Sprite>("Guardians/Goat_CardArt") ?? Resources.Load<Sprite>("Guardians/Goat_Portrait");
                        break;
                }
            }
            return blocked == null;
        }
    }
}
