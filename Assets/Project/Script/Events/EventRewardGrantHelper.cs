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

        public static CardData FindCardByIdOrName(string idOrKeyword)
        {
            if (string.IsNullOrEmpty(idOrKeyword)) return null;

            string shortKey = idOrKeyword.Contains(".")
                ? idOrKeyword.Substring(idOrKeyword.LastIndexOf('.') + 1)
                : idOrKeyword;
            if (shortKey.Contains("_"))
                shortKey = shortKey.Substring(shortKey.LastIndexOf('_') + 1);

            // 1. Primary: WorldSaveSystem CardCatalog (authoritative registry of ALL Creature, Biome & Weather cards!)
            var catalog = WorldSaveSystem.Instance != null ? WorldSaveSystem.Instance.Cards : null;
            if (catalog != null)
            {
                var exact = catalog.Find(idOrKeyword);
                if (exact != null) return exact;

                var allCatalog = catalog.All;
                if (allCatalog != null)
                {
                    CardData partialCat = null;
                    for (int i = 0; i < allCatalog.Count; i++)
                    {
                        var c = allCatalog[i];
                        if (c == null) continue;
                        if (string.Equals(c.cardID, idOrKeyword, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(c.EffectiveCardId, idOrKeyword, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(c.cardName, idOrKeyword, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(c.cardName, shortKey, StringComparison.OrdinalIgnoreCase))
                            return c;

                        if (partialCat == null && !string.IsNullOrEmpty(shortKey))
                        {
                            if ((c.cardID != null && c.cardID.IndexOf(shortKey, StringComparison.OrdinalIgnoreCase) >= 0) ||
                                (c.cardName != null && c.cardName.IndexOf(shortKey, StringComparison.OrdinalIgnoreCase) >= 0))
                                partialCat = c;
                        }
                    }
                    if (partialCat != null) return partialCat;
                }
            }

            // 2. Fallback: loaded CardData assets in memory
            var all = Resources.FindObjectsOfTypeAll<CardData>();
            CardData partialMatch = null;
            for (int i = 0; i < all.Length; i++)
            {
                var c = all[i];
                if (c == null) continue;
                if (string.Equals(c.EffectiveCardId, idOrKeyword, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(c.cardID, idOrKeyword, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(c.cardName, idOrKeyword, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(c.cardName, shortKey, StringComparison.OrdinalIgnoreCase))
                    return c;

                if (partialMatch == null && !string.IsNullOrEmpty(shortKey))
                {
                    if ((c.EffectiveCardId != null && c.EffectiveCardId.IndexOf(shortKey, StringComparison.OrdinalIgnoreCase) >= 0) ||
                        (c.cardName != null && c.cardName.IndexOf(shortKey, StringComparison.OrdinalIgnoreCase) >= 0))
                        partialMatch = c;
                }
            }
            return partialMatch;
        }

        public static bool GrantRealCard(string idOrKeyword, int count, out string grantedCardName, out Sprite grantedSprite)
        {
            grantedCardName = "";
            grantedSprite = null;
            var card = FindCardByIdOrName(idOrKeyword);
            if (card == null) return false;

            grantedCardName = !string.IsNullOrEmpty(card.cardName) ? card.cardName : card.name;
            grantedSprite = card.cardImage;

            var desk = CardDeskController.Instance;
            int n = Mathf.Max(1, count);
            if (desk != null && desk.HandReady)
            {
                for (int i = 0; i < n; i++)
                    desk.AddRewardCard(card);
                return true;
            }
            if (HandCards.Available)
            {
                HandCards.AddWithoutSaving(card, n);
                return true;
            }
            return false;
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
            if (HandCards.Available)
            {
                HandCards.AddWithoutSaving(card, n);
                return true;
            }
            return false;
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
            canvas.sortingOrder = 550;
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
