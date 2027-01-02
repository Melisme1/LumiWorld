using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using LumiWorld.Acs;

namespace LumiWorld.Events
{
    public enum CardCategoryFilter
    {
        CommonCreature,
        EpicCard,
        LegendCard,
        BiomeCard,
        WeatherCard,
        SpecialCard
    }

    /// <summary>
    /// Reusable helper for all LumiWorld events:
    /// 1) Reliably finds any real CardData (via WorldSaveSystem.Cards catalog + loaded assets)
    ///    and delivers it directly to CardDeskController.AddRewardCard (updates Hand UI + saves!).
    /// 2) Displays a crisp top-layer "Reward Received!" popup so players always see what they earned.
    /// </summary>
    public static class EventRewardGrantHelper
    {
        private static GameObject activePopup;

        public const string CardNotReadyMessage = "Your hand is not ready yet. Return to your island and try again!";
        public const string DefaultFoodId = "resource.leafwood.raspberries";

        /// <summary>
        /// Tìm đúng thẻ theo cardID, không có thì theo đúng tên thẻ. Không so khớp một phần:
        /// "wind" từng ra Windheath thay vì WindSweep.
        /// </summary>
        public static CardData FindCardByIdOrName(string idOrName)
        {
            if (string.IsNullOrEmpty(idOrName)) return null;
            if (string.Equals(idOrName, "wind", StringComparison.OrdinalIgnoreCase)) idOrName = "WindSweep"; // id trong thư CAPSTONE2026 cũ
            if (idOrName.StartsWith("guardian.", StringComparison.OrdinalIgnoreCase))
                return LumiWorld.Guardians.IslandGuardianManager.ResolveGuardianCard(idOrName);

            var catalog = CardCatalog.Instance;
            var card = catalog != null ? catalog.FindIndexed(idOrName) ?? MatchExact(catalog.All, idOrName) : null;
            // Find cấu hình đủ thẻ thú/lai trước khi trả về
            return card != null ? catalog.Find(card.cardID) ?? card : MatchExact(Resources.FindObjectsOfTypeAll<CardData>(), idOrName);
        }

        private static CardData MatchExact(System.Collections.Generic.IReadOnlyList<CardData> list, string key)
        {
            CardData byName = null;
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                if (c == null) continue;
                if (string.Equals(c.EffectiveCardId, key, StringComparison.OrdinalIgnoreCase)) return c;
                if (byName == null && string.Equals(c.cardName, key, StringComparison.OrdinalIgnoreCase)) byName = c;
            }
            return byName;
        }

        public static bool GrantRealCard(string idOrKeyword, int count, out string grantedCardName, out Sprite grantedSprite)
        {
            var card = FindCardByIdOrName(idOrKeyword);
            grantedCardName = card == null ? "" : !string.IsNullOrEmpty(card.cardName) ? card.cardName : card.name;
            grantedSprite = card != null ? card.cardImage : null;
            return GrantSpecificCard(card, count);
        }

        public const string LuckyRewardPendingMessage = "Reward pending. Return to your island and tap Claim to retry.";

        // Hai trò có hàng chờ độc lập. Chỉ xóa món đang chờ khi cả mã và phần thưởng đã ghi thành công.
        internal static bool TrySaveLuckyReward(string rewardId, bool isWheel, int coins, string cardId)
        {
            if (string.IsNullOrEmpty(rewardId) || WorldLaunch.IsVisit || SaveSync.SavesSuspended) return false;
            var save = EconomySaveSystem.Instance;
            if (save == null || !save.CanSaveForLogout) return false;
            var progress = save.Progress;
            ref string lastId = ref (isWheel ? ref progress.lastWheelRewardId : ref progress.lastRainRewardId);
            if (lastId == rewardId) return save.SaveNow();

            if (coins > 0)
            {
                var wallet = CurrencyWallet.Instance;
                if (wallet == null) return false;
                // Listener của ví có thể ghi file ngay khi số dư thay đổi.
                lastId = rewardId;
                wallet.Add(coins, CoinReason.Milestone);
            }
            else
            {
                if (WorldSaveSystem.Instance != null && WorldSaveSystem.Instance.SavesBlocked) return false;
                // Chưa chia bài khởi đầu thì lần nạp tay đầu tiên có thể ghi đè thẻ thưởng.
                var desk = CardDeskController.Instance;
                if (desk != null ? !desk.HandReady : !save.SavedHandReady) return false;
                var card = FindCardByIdOrName(cardId);
                if (card == null || !HandCards.AddWithoutSaving(card, 1)) return false;
                lastId = rewardId;
            }
            // Nếu ghi lỗi, giữ cả mã và món đã cộng trong RAM. Lần thử lại chỉ ghi lại file.
            save.MarkDirty();
            return save.SaveNow();
        }

        /// <summary>Cất thực phẩm vào kho; phần không còn chỗ gửi vào hộp thư để nhận sau. Trả về số đã cất.</summary>
        public static int GrantFoodOrMail(string resourceId, int amount, string source)
        {
            if (amount <= 0) return 0;
            var resource = ResourceCatalog.Find(resourceId);
            int stored = ResourceInventory.Instance != null ? ResourceInventory.Instance.AddFromAccount(resource, amount) : 0;
            if (stored < amount)
                Mailbox.PlayerMailboxState.SendMail("Warehouse Full", $"Your Warehouse had no room for {amount - stored} food from {source}. Free some space, then claim it here.",
                    "LumiWorld Events", new System.Collections.Generic.List<Mailbox.MailAttachment>
                    {
                        new Mailbox.MailAttachment { Kind = Mailbox.MailAttachmentKind.Food, ItemId = resourceId, DisplayLabel = $"x{amount - stored} Food", Amount = amount - stored }
                    });
            return stored;
        }

        public static bool GrantSpecificCard(CardData card, int count = 1)
        {
            if (card == null) return false;
            var desk = CardDeskController.Instance;
            int n = Mathf.Max(1, count);
            if (desk != null && desk.HandReady)
            {
                for (int i = 0; i < n; i++)
                    desk.AddRewardCard(card);
                return true;
            }
            return HandCards.Available && HandCards.AddWithoutSaving(card, n);
        }

        public static CardData PickRandomCardByCategory(CardCategoryFilter category)
        {
            var pool = new System.Collections.Generic.List<CardData>();
            var catalog = WorldSaveSystem.Instance != null ? WorldSaveSystem.Instance.Cards : null;
            if (catalog != null && catalog.All != null)
            {
                for (int i = 0; i < catalog.All.Count; i++)
                {
                    var c = catalog.All[i];
                    if (c != null && MatchesCategory(c, category))
                        pool.Add(c);
                }
            }
            if (pool.Count == 0)
            {
                var loaded = Resources.FindObjectsOfTypeAll<CardData>();
                for (int i = 0; i < loaded.Length; i++)
                {
                    var c = loaded[i];
                    if (c != null && MatchesCategory(c, category))
                        pool.Add(c);
                }
            }
            if (pool.Count == 0) return null;
            return pool[UnityEngine.Random.Range(0, pool.Count)];
        }

        private static bool MatchesCategory(CardData c, CardCategoryFilter cat)
        {
            string id = (c.EffectiveCardId ?? "").ToLowerInvariant();
            string nm = (c.cardName ?? "").ToLowerInvariant();
            if (id.StartsWith("guardian.")) return false; // never roll Guardian cards from normal pools

            switch (cat)
            {
                case CardCategoryFilter.CommonCreature:
                    return c.cardType == CardType.Creature && c.rarity == CardRarity.Common;
                case CardCategoryFilter.EpicCard:
                    return c.rarity == CardRarity.Epic;
                case CardCategoryFilter.LegendCard:
                    return c.rarity == CardRarity.Legend;
                case CardCategoryFilter.BiomeCard:
                    return c.cardType == CardType.Terrain;
                case CardCategoryFilter.WeatherCard:
                    return c.cardType == CardType.Special &&
                           (id.Contains("rain") || nm.Contains("rain") ||
                            id.Contains("wind") || nm.Contains("wind") ||
                            id.Contains("sun") || nm.Contains("sun") ||
                            id.Contains("warm") || nm.Contains("warm") ||
                            id.Contains("solumbra") || nm.Contains("shift"));
                case CardCategoryFilter.SpecialCard:
                    return c.cardType == CardType.Special;
                default:
                    return false;
            }
        }

        public static void ShowRewardPopup(string title, string detail, Sprite icon = null)
        {
            ShowClaimableRewardModal(title, detail, icon, "Awesome!", null);
        }

        public static void ShowClaimableRewardModal(string title, string detail, Sprite icon, string buttonText, Action onConfirm)
        {
            var ecoHud = UnityEngine.Object.FindFirstObjectByType<EconomyHUD>();
            if (ecoHud == null)
            {
                onConfirm?.Invoke();
                return;
            }

            if (activePopup != null)
            {
                UnityEngine.Object.Destroy(activePopup);
                activePopup = null;
            }

            var rootObj = new GameObject("EventRewardClaimedPopup", typeof(RectTransform));
            rootObj.transform.SetParent(ecoHud.transform, false);
            var root = (RectTransform)rootObj.transform;
            EconomyHUD.Stretch(root);

            var canvas = rootObj.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 570; // trên hộp thư (560)
            rootObj.AddComponent<GraphicRaycaster>();
            activePopup = rootObj;

            var dim = rootObj.AddComponent<Image>();
            dim.color = new Color(0.04f, 0.06f, 0.10f, 0.56f);

            var box = EconomyHUD.CreateRect("Box", root);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(420f, icon != null ? 270f : 210f);
            var bImg = box.gameObject.AddComponent<Image>();
            bImg.sprite = EconomyHUD.RoundedSprite;
            bImg.type = Image.Type.Sliced;
            bImg.color = LumiWorldUITheme.Window;
            LumiWorldUITheme.AddSoftElevation(box.gameObject, 8f, 0.28f);

            var hdr = EconomyHUD.CreateText("Title", box, 18f, new Color(0.20f, 0.52f, 0.26f, 1f), TextAlignmentOptions.Center);
            hdr.rectTransform.anchorMin = hdr.rectTransform.anchorMax = hdr.rectTransform.pivot = new Vector2(0.5f, 1f);
            hdr.rectTransform.anchoredPosition = new Vector2(0f, -20f);
            hdr.rectTransform.sizeDelta = new Vector2(380f, 30f);
            hdr.text = $"<b>{title}</b>";

            if (icon != null)
            {
                var icR = EconomyHUD.CreateRect("Icon", box);
                icR.anchorMin = icR.anchorMax = icR.pivot = new Vector2(0.5f, 1f);
                icR.anchoredPosition = new Vector2(0f, -58f);
                icR.sizeDelta = new Vector2(78f, 78f);
                var icImg = icR.gameObject.AddComponent<Image>();
                icImg.sprite = icon;
                icImg.preserveAspect = true;
                icImg.raycastTarget = false;
            }

            var msg = EconomyHUD.CreateText("Msg", box, 13.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            msg.rectTransform.anchorMin = msg.rectTransform.anchorMax = msg.rectTransform.pivot = new Vector2(0.5f, 0f);
            msg.rectTransform.anchoredPosition = new Vector2(0f, 66f);
            msg.rectTransform.sizeDelta = new Vector2(376f, 62f);
            msg.text = detail;

            var okRect = EconomyHUD.CreateRect("OkBtn", box);
            okRect.anchorMin = okRect.anchorMax = okRect.pivot = new Vector2(0.5f, 0f);
            okRect.anchoredPosition = new Vector2(0f, 18f);
            okRect.sizeDelta = new Vector2(140f, 38f);
            var okBtn = EconomyHUD.AddButton(okRect, new Color(0.32f, 0.62f, 0.34f, 1f));
            okBtn.onClick.AddListener(() =>
            {
                GameAudioManager.Instance?.PlayClick();
                if (activePopup != null) UnityEngine.Object.Destroy(activePopup);
                activePopup = null;
                onConfirm?.Invoke();
            });
            var okT = EconomyHUD.CreateText("T", okRect, 14f, Color.white, TextAlignmentOptions.Center);
            okT.text = $"<b>{(string.IsNullOrEmpty(buttonText) ? "Claim" : buttonText)}</b>";
            EconomyHUD.Stretch(okT.rectTransform);
        }
    }
}
