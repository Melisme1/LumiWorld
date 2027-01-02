using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using LumiWorld.Acs;

namespace LumiWorld.Events.SeasonPass
{
    /// <summary>
    /// Builds the 30-Level Season Pass ("Season 1: Eclipse of Solumbra") tab inside EventCenterUI:
    /// - Rewards sub-tab: Horizontal 30-level Free + Lumi Pass (300 Gems) with permanent long-term items (Coins, Food, Gems, Real Cards, Shields, Catalysts)
    /// - Quests sub-tab: Lien Quan Mobile-style Daily + Week 1 / Week 2 / Week 3 / Week 4 quest tabs (25 quests across 30 days!)
    /// </summary>
    public sealed class SeasonPassPageView
    {
        private static readonly Color ColDarkPill = new Color(0.16f, 0.16f, 0.18f, 1f);
        private static readonly Color ColGold = new Color(0.92f, 0.65f, 0.18f, 1f);
        private static readonly Color ColGreen = new Color(0.32f, 0.64f, 0.34f, 1f);
        private static readonly Color ColWarmCard = new Color(1f, 0.99f, 0.96f, 1f);
        private static readonly Color ColGoldTint = new Color(1f, 0.96f, 0.84f, 1f);

        private bool showingQuests;
        private int activeQuestTab = 0; // 0=Daily, 1=Week 1, 2=Week 2, 3=Week 3, 4=Week 4
        private Action<string> setFooterFeedback;
        private Action requestRebuild;
        private Func<bool> isShowing;
        private Action<int> navigateToEventTab;
        private RectTransform hostStage;
        private GameObject alertModal;
        private TextMeshProUGUI passCountdownLabel;

        private static Sprite sprGoldCat, sprSilvCat, sprShield, sprFood, sprFrame, sprEpic;
        private static Sprite sprSpriglide, sprFernkin, sprLotelle, sprHeathorn;
        private static Sprite sprLeafwood, sprBloomfield, sprRainleaf;

        private static void EnsureSprites()
        {
            if (sprGoldCat == null) sprGoldCat = Resources.Load<Sprite>("UI_Breeding/Cards/golden_essence_card");
            if (sprGoldCat == null) sprGoldCat = Resources.Load<Sprite>("Events/WorldBoss/Pass_Icon_GoldenCatalyst");
            if (sprSilvCat == null) sprSilvCat = Resources.Load<Sprite>("UI_Breeding/Cards/silver_essence_card");
            if (sprSilvCat == null) sprSilvCat = Resources.Load<Sprite>("Events/Tet2026/Event_Icon_Catalyst");
            if (sprShield == null) sprShield = Resources.Load<Sprite>("Events/Tet2026/Event_Icon_Shield");
            if (sprFood == null) sprFood = Resources.Load<Sprite>("Events/Tet2026/Tet_Icon_BanhChung");
            if (sprFrame == null) sprFrame = Resources.Load<Sprite>("Events/WorldBoss/Pass_Icon_AvatarFrame");
            if (sprEpic == null) sprEpic = Resources.Load<Sprite>("CreatureAvatars/Avatar_Auroradon");
            if (sprSpriglide == null) sprSpriglide = Resources.Load<Sprite>("CreatureAvatars/01_Spriglide");
            if (sprFernkin == null) sprFernkin = Resources.Load<Sprite>("CreatureAvatars/14_Fernkin");
            if (sprLotelle == null) sprLotelle = Resources.Load<Sprite>("CreatureAvatars/10_Lotelle");
            if (sprHeathorn == null) sprHeathorn = Resources.Load<Sprite>("CreatureAvatars/07_Heathorn");
            if (sprLeafwood == null) sprLeafwood = FindCardSprite("leafwood") ?? Resources.Load<Sprite>("UI_Icon_card/Leafwood");
            if (sprBloomfield == null) sprBloomfield = FindCardSprite("bloomfield") ?? Resources.Load<Sprite>("UI_Icon_card/Bloomfield");
            if (sprRainleaf == null) sprRainleaf = FindCardSprite("rainleaf") ?? Resources.Load<Sprite>("UI_Icon_card/Rainleaf");
        }

        private static Sprite FindCardSprite(string keyword)
        {
            var all = Resources.FindObjectsOfTypeAll<CardData>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].cardImage != null &&
                    ((all[i].EffectiveCardId != null && all[i].EffectiveCardId.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) ||
                     (all[i].cardName != null && all[i].cardName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)))
                {
                    return all[i].cardImage;
                }
            }
            return null;
        }

        public void Build(RectTransform parent, Action<string> footerCallback, Action rebuildCallback, Action<int> navTabCallback, Func<bool> showingCheck = null)
        {
            isShowing = showingCheck;
            EnsureSprites();
            hostStage = parent;
            setFooterFeedback = footerCallback;
            requestRebuild = rebuildCallback;
            navigateToEventTab = navTabCallback;

            var d = SeasonPassState.Data;
            int lv = SeasonPassState.CurrentLevel;
            var rem = SeasonPassState.GetRemainingTime();

            // 1. Header Pill + Countdown (shifted cleanly left of Close X!)
            var hdrPill = EconomyHUD.CreateRect("PassTitlePill", parent);
            hdrPill.anchorMin = hdrPill.anchorMax = hdrPill.pivot = new Vector2(0f, 1f);
            hdrPill.anchoredPosition = new Vector2(0f, -4f);
            hdrPill.sizeDelta = new Vector2(390f, 38f);
            var hpImg = hdrPill.gameObject.AddComponent<Image>();
            hpImg.sprite = LumiWorldUITheme.GetCapsuleSprite(38);
            hpImg.type = Image.Type.Sliced;
            hpImg.color = ColDarkPill;
            var hpTxt = EconomyHUD.CreateText("T", hdrPill, 14.5f, Color.white, TextAlignmentOptions.Center);
            hpTxt.text = "<b>Season Pass · Season 1 (30 Days)</b>";
            EconomyHUD.Stretch(hpTxt.rectTransform);

            passCountdownLabel = EconomyHUD.CreateText("PassTime", parent, 12f, LumiWorldUITheme.Muted, TextAlignmentOptions.Right);
            passCountdownLabel.rectTransform.anchorMin = passCountdownLabel.rectTransform.anchorMax = passCountdownLabel.rectTransform.pivot = new Vector2(1f, 1f);
            passCountdownLabel.rectTransform.anchoredPosition = new Vector2(-56f, -12f);
            passCountdownLabel.rectTransform.sizeDelta = new Vector2(190f, 22f);
            TickLiveTimer();

            // 2. Sub-Tab Strip (Rewards / Quests) + Level Progress + Claim All + Unlock Lumi Pass
            var bar = EconomyHUD.CreateRect("PassActionRow", parent);
            bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(0.5f, 1f);
            bar.anchoredPosition = new Vector2(0f, -52f);
            bar.sizeDelta = new Vector2(726f, 40f);

            BuildSubTabBtn(bar, "Rewards", 0f, !showingQuests, () => { showingQuests = false; requestRebuild?.Invoke(); });
            BuildSubTabBtn(bar, SeasonPassState.HasClaimableQuest() ? "Quests (!)" : "Quests", 96f, showingQuests, () => { showingQuests = true; requestRebuild?.Invoke(); });

            var lvLbl = EconomyHUD.CreateText("LvLbl", bar, 12.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Left);
            lvLbl.rectTransform.anchorMin = lvLbl.rectTransform.anchorMax = lvLbl.rectTransform.pivot = new Vector2(0f, 0.5f);
            lvLbl.rectTransform.anchoredPosition = new Vector2(204f, 0f);
            lvLbl.rectTransform.sizeDelta = new Vector2(82f, 24f);
            lvLbl.text = $"<b>Lv. {lv} / 30</b>";

            var lvBarBg = EconomyHUD.CreateRect("LvBarBg", bar);
            lvBarBg.anchorMin = lvBarBg.anchorMax = lvBarBg.pivot = new Vector2(0f, 0.5f);
            lvBarBg.anchoredPosition = new Vector2(286f, 0f);
            lvBarBg.sizeDelta = new Vector2(120f, 12f);
            var lbgImg = lvBarBg.gameObject.AddComponent<Image>();
            lbgImg.sprite = LumiWorldUITheme.GetCapsuleSprite(12);
            lbgImg.type = Image.Type.Sliced;
            lbgImg.color = new Color(0.86f, 0.82f, 0.74f, 1f);

            var lvFill = EconomyHUD.CreateRect("LvFill", lvBarBg);
            EconomyHUD.Stretch(lvFill);
            var lfImg = lvFill.gameObject.AddComponent<Image>();
            lfImg.sprite = LumiWorldUITheme.GetCapsuleSprite(12);
            lfImg.type = Image.Type.Filled;
            lfImg.fillMethod = Image.FillMethod.Horizontal;
            lfImg.color = ColGreen;
            lfImg.fillAmount = Mathf.Clamp01(lv / 30f);

            var claimAllRect = EconomyHUD.CreateRect("ClaimAllBtn", bar);
            claimAllRect.anchorMin = claimAllRect.anchorMax = claimAllRect.pivot = new Vector2(1f, 0.5f);
            claimAllRect.anchoredPosition = new Vector2(-206f, 0f);
            claimAllRect.sizeDelta = new Vector2(96f, 34f);
            var caBtn = EconomyHUD.AddButton(claimAllRect, SeasonPassState.HasAnyClaimableReward() ? ColGreen : LumiWorldUITheme.Disabled);
            caBtn.onClick.AddListener(() =>
            {
                if (SeasonPassState.ClaimAllAvailable(out string msg) > 0)
                    GameAudioManager.Instance?.PlaySuccessReward();
                setFooterFeedback?.Invoke(msg);
                requestRebuild?.Invoke();
            });
            var caTxt = EconomyHUD.CreateText("T", claimAllRect, 12.5f, Color.white, TextAlignmentOptions.Center);
            caTxt.text = "<b>Claim All</b>";
            EconomyHUD.Stretch(caTxt.rectTransform);

            var unlockRect = EconomyHUD.CreateRect("UnlockPassBtn", bar);
            unlockRect.anchorMin = unlockRect.anchorMax = unlockRect.pivot = new Vector2(1f, 0.5f);
            unlockRect.anchoredPosition = new Vector2(0f, 0f);
            unlockRect.sizeDelta = new Vector2(198f, 34f);
            var uBtn = EconomyHUD.AddButton(unlockRect, d.LumiPassUnlocked ? new Color(0.75f, 0.84f, 0.75f, 1f) : ColGold);
            bool unlocking = SeasonPassState.IsUnlockPending;
            bool unconfirmed = !unlocking && SeasonPassState.HasUnconfirmedPurchase;
            if (unconfirmed) setFooterFeedback?.Invoke(SeasonPassState.UnconfirmedMessage);
            uBtn.interactable = !d.LumiPassUnlocked && !unlocking && (unconfirmed || SeasonPassState.IsSeasonActive);
            uBtn.onClick.AddListener(() =>
            {
                GameAudioManager.Instance?.PlayClick();
                // Giao dịch cũ có thể đã trừ Gem nên không xét số dư khi hỏi lại
                if (!SeasonPassState.HasUnconfirmedPurchase && !GemWallet.CanAfford(SeasonPassState.LumiPassGemCost))
                {
                    ShowInsufficientGemsModal($"You need {SeasonPassState.LumiPassGemCost} Gems to unlock Lumi Pass.");
                    return;
                }
                SeasonPassState.UnlockLumiPass((ok, msg) =>
                {
                    // Người chơi có thể đã sang tab khác (đang chơi mưa lì xì): chỉ ghi chữ ở chân trang
                    bool showing = isShowing == null || isShowing();
                    if (ok) GameAudioManager.Instance?.PlaySuccessReward();
                    else if (showing) EventRewardGrantHelper.ShowRewardPopup("Lumi Pass Not Unlocked", msg);
                    if (showing) requestRebuild?.Invoke();
                    setFooterFeedback?.Invoke(msg);
                });
                if (SeasonPassState.IsUnlockPending) requestRebuild?.Invoke(); // khóa nút trong lúc chờ server
            });
            var uTxt = EconomyHUD.CreateText("T", unlockRect, 12f, d.LumiPassUnlocked ? LumiWorldUITheme.Text : Color.white, TextAlignmentOptions.Center);
            uTxt.text = d.LumiPassUnlocked ? "<b>Lumi Pass Active</b>" : unlocking ? "<b>Processing...</b>" : unconfirmed ? "<b>Finish Purchase</b>"
                : SeasonPassState.IsSeasonActive ? "<b>Unlock Lumi Pass (300 Gems)</b>" : "<b>Season Ended</b>";
            EconomyHUD.Stretch(uTxt.rectTransform);

            // 3. Body Content (Rewards 30-Level Horizontal Track OR Daily / Week 1..4 Quests)
            var body = EconomyHUD.CreateRect("PassBody", parent);
            body.anchorMin = body.anchorMax = body.pivot = new Vector2(0.5f, 1f);
            body.anchoredPosition = new Vector2(0f, -104f);
            body.sizeDelta = new Vector2(726f, 412f);
            var bImg = body.gameObject.AddComponent<Image>();
            bImg.sprite = EconomyHUD.RoundedSprite;
            bImg.type = Image.Type.Sliced;
            bImg.color = new Color(0.95f, 0.93f, 0.88f, 1f);

            if (!showingQuests)
                BuildRewardsTrack(body);
            else
                BuildQuestsView(body);
        }

        public void TickLiveTimer()
        {
            if (passCountdownLabel == null) return;
            var rem = SeasonPassState.GetRemainingTime();
            passCountdownLabel.text = $"<b>{rem.Days}d {rem.Hours:D2}h {rem.Minutes:D2}m {rem.Seconds:D2}s</b>";
        }

        private void BuildSubTabBtn(RectTransform parent, string label, float x, bool active, Action onClick)
        {
            var r = EconomyHUD.CreateRect($"Sub_{label}", parent);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 0.5f);
            r.anchoredPosition = new Vector2(x, 0f);
            r.sizeDelta = new Vector2(90f, 32f);
            var btn = EconomyHUD.AddButton(r, active ? ColDarkPill : new Color(0.93f, 0.90f, 0.84f, 1f));
            btn.onClick.AddListener(() => { GameAudioManager.Instance?.PlayClick(); onClick?.Invoke(); });
            var t = EconomyHUD.CreateText("T", r, 12.5f, active ? Color.white : LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            t.text = $"<b>{label}</b>";
            EconomyHUD.Stretch(t.rectTransform);
        }

        private void BuildRewardsTrack(RectTransform body)
        {
            var freeTag = EconomyHUD.CreateRect("FreeTag", body);
            freeTag.anchorMin = freeTag.anchorMax = freeTag.pivot = new Vector2(0f, 1f);
            freeTag.anchoredPosition = new Vector2(10f, -72f);
            freeTag.sizeDelta = new Vector2(58f, 28f);
            freeTag.gameObject.AddComponent<Image>().color = Color.white;
            var ft = EconomyHUD.CreateText("T", freeTag, 11f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            ft.text = "<b>FREE</b>"; EconomyHUD.Stretch(ft.rectTransform);

            var paidTag = EconomyHUD.CreateRect("PaidTag", body);
            paidTag.anchorMin = paidTag.anchorMax = paidTag.pivot = new Vector2(0f, 0f);
            paidTag.anchoredPosition = new Vector2(10f, 80f);
            paidTag.sizeDelta = new Vector2(58f, 40f);
            paidTag.gameObject.AddComponent<Image>().color = ColGoldTint;
            var pt = EconomyHUD.CreateText("T", paidTag, 10.5f, new Color(0.62f, 0.40f, 0.08f, 1f), TextAlignmentOptions.Center);
            pt.text = "<b>LUMI\nPASS</b>"; EconomyHUD.Stretch(pt.rectTransform);

            var scrollGo = EconomyHUD.CreateRect("TrackScroll", body);
            scrollGo.anchorMin = new Vector2(0f, 0f);
            scrollGo.anchorMax = new Vector2(1f, 1f);
            scrollGo.offsetMin = new Vector2(76f, 10f);
            scrollGo.offsetMax = new Vector2(-10f, -10f);
            var sr = scrollGo.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = true;
            sr.vertical = false;
            sr.movementType = ScrollRect.MovementType.Elastic;

            var viewport = EconomyHUD.CreateRect("Viewport", scrollGo);
            EconomyHUD.Stretch(viewport);
            viewport.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.01f);
            viewport.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            sr.viewport = viewport;

            float colW = 112f;
            float grandW = 176f;
            float totalW = 29 * colW + grandW + 20f;
            var content = EconomyHUD.CreateRect("Content", viewport);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0f, 0.5f);
            content.sizeDelta = new Vector2(totalW, 386f);
            sr.content = content;

            var spine = EconomyHUD.CreateRect("Spine", content);
            spine.anchorMin = spine.anchorMax = spine.pivot = new Vector2(0f, 0.5f);
            spine.anchoredPosition = new Vector2(10f, 0f);
            spine.sizeDelta = new Vector2(totalW - 20f, 8f);
            spine.gameObject.AddComponent<Image>().color = new Color(0.76f, 0.84f, 0.74f, 1f);

            int curLv = SeasonPassState.CurrentLevel;
            bool paidUnlocked = SeasonPassState.Data.LumiPassUnlocked;

            for (int lv = 1; lv <= SeasonPassState.MaxLevel; lv++)
            {
                var tier = SeasonPassState.GetTierReward(lv);
                bool isGrand = lv == SeasonPassState.MaxLevel;
                float w = isGrand ? grandW : (colW - 8f);
                float x = 10f + (lv - 1) * colW;
                bool unlocked = lv <= curLv;
                bool freeClaimed = SeasonPassState.IsFreeClaimed(lv);
                bool paidClaimed = SeasonPassState.IsPaidClaimed(lv);

                Sprite freeSpr = !string.IsNullOrEmpty(tier.FreeIconOverridePath)
                    ? (Resources.Load<Sprite>(tier.FreeIconOverridePath) ?? ResolveIcon(tier.FreeIcon))
                    : ResolveIcon(tier.FreeIcon);
                Sprite paidSpr = !string.IsNullOrEmpty(tier.PaidIconOverridePath)
                    ? (Resources.Load<Sprite>(tier.PaidIconOverridePath) ?? ResolveIcon(tier.PaidIcon))
                    : ResolveIcon(tier.PaidIcon);

                BuildRewardCell(content, lv, x, 96f, w, 148f, tier.FreeTitle, freeSpr,
                    false, unlocked, freeClaimed, isGrand);

                var lvPill = EconomyHUD.CreateRect($"LvPill_{lv}", content);
                lvPill.anchorMin = lvPill.anchorMax = lvPill.pivot = new Vector2(0f, 0.5f);
                lvPill.anchoredPosition = new Vector2(x + w * 0.5f - 28f, 0f);
                lvPill.sizeDelta = new Vector2(56f, 24f);
                var lpImg = lvPill.gameObject.AddComponent<Image>();
                lpImg.sprite = LumiWorldUITheme.GetCapsuleSprite(24);
                lpImg.type = Image.Type.Sliced;
                lpImg.color = unlocked ? ColGreen : new Color(0.42f, 0.54f, 0.44f, 1f);
                var lt = EconomyHUD.CreateText("T", lvPill, 11f, Color.white, TextAlignmentOptions.Center);
                lt.text = $"<b>Lv. {lv}</b>"; EconomyHUD.Stretch(lt.rectTransform);

                BuildRewardCell(content, lv, x, -96f, w, 148f, tier.PaidTitle, paidSpr,
                    true, unlocked && paidUnlocked, paidClaimed, isGrand);
            }
        }

        private void BuildRewardCell(RectTransform parent, int level, float x, float yCenter, float w, float h,
            string title, Sprite icon, bool isPaid, bool unlocked, bool claimed, bool isGrand)
        {
            var card = EconomyHUD.CreateRect("Cell", parent);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0f, 0.5f);
            card.anchoredPosition = new Vector2(x, yCenter);
            card.sizeDelta = new Vector2(w, h);
            var bg = card.gameObject.AddComponent<Image>();
            bg.sprite = EconomyHUD.RoundedSprite;
            bg.type = Image.Type.Sliced;
            bg.color = claimed
                ? new Color(0.90f, 0.96f, 0.90f, 1f)
                : (isPaid ? ColGoldTint : ColWarmCard);

            // Make unlocked & unclaimed cards directly clickable to claim one-by-one!
            var cellBtn = card.gameObject.AddComponent<Button>();
            cellBtn.targetGraphic = bg;
            cellBtn.interactable = unlocked && !claimed;
            int lvCapture = level;
            bool paidCapture = isPaid;
            cellBtn.onClick.AddListener(() =>
            {
                if (SeasonPassState.TryClaimSingleReward(lvCapture, paidCapture, out string msg))
                    GameAudioManager.Instance?.PlaySuccessReward();
                setFooterFeedback?.Invoke(msg);
                requestRebuild?.Invoke();
            });

            if (isGrand && isPaid)
            {
                var badge = EconomyHUD.CreateRect("GrandBadge", card);
                badge.anchorMin = badge.anchorMax = badge.pivot = new Vector2(0.5f, 1f);
                badge.anchoredPosition = new Vector2(0f, -6f);
                badge.sizeDelta = new Vector2(w - 16f, 20f);
                badge.gameObject.AddComponent<Image>().color = ColGold;
                var bt = EconomyHUD.CreateText("T", badge, 9.5f, Color.white, TextAlignmentOptions.Center);
                bt.text = "<b>Lv. 30 GRAND PRIZE</b>"; EconomyHUD.Stretch(bt.rectTransform);
            }

            var icRect = EconomyHUD.CreateRect("Ic", card);
            icRect.anchorMin = icRect.anchorMax = icRect.pivot = new Vector2(0.5f, 0.5f);
            icRect.anchoredPosition = new Vector2(0f, 12f);
            icRect.sizeDelta = isGrand ? new Vector2(62f, 62f) : new Vector2(54f, 54f);
            var ic = icRect.gameObject.AddComponent<Image>();
            ic.sprite = icon;
            ic.preserveAspect = true;
            ic.raycastTarget = false;

            var lbl = EconomyHUD.CreateText("Lbl", card, 10.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            lbl.rectTransform.anchorMin = lbl.rectTransform.anchorMax = lbl.rectTransform.pivot = new Vector2(0.5f, 0f);
            lbl.rectTransform.anchoredPosition = new Vector2(0f, 22f);
            lbl.rectTransform.sizeDelta = new Vector2(w - 10f, 30f);
            lbl.text = $"<b>{title}</b>";

            var st = EconomyHUD.CreateText("St", card, 9.5f,
                claimed ? ColGreen : (unlocked ? new Color(0.75f, 0.45f, 0.08f, 1f) : LumiWorldUITheme.Muted),
                TextAlignmentOptions.Center);
            st.rectTransform.anchorMin = st.rectTransform.anchorMax = st.rectTransform.pivot = new Vector2(0.5f, 0f);
            st.rectTransform.anchoredPosition = new Vector2(0f, 5f);
            st.rectTransform.sizeDelta = new Vector2(w - 10f, 16f);
            st.text = claimed ? "<b>Claimed</b>" : (unlocked ? "<b>Ready!</b>" : (isPaid ? "Locked" : "Next Lv"));
        }

        private void BuildQuestsView(RectTransform body)
        {
            // Top Category Strip: Daily | Week 1 | Week 2 | Week 3 | Week 4 (30-Day / 4-Week Season!)
            string[] tabLabels = { "Daily", "Week 1", "Week 2", "Week 3", "Week 4" };
            for (int t = 0; t < 5; t++)
            {
                int idx = t;
                bool sel = activeQuestTab == idx;
                bool weekUnlocked = SeasonPassState.IsQuestWeekUnlocked(idx);
                bool hasReady = weekUnlocked && SeasonPassState.HasClaimableQuest(idx);
                var tr = EconomyHUD.CreateRect($"QTab_{idx}", body);
                tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(0f, 1f);
                tr.anchoredPosition = new Vector2(14f + idx * 140f, -12f);
                tr.sizeDelta = new Vector2(132f, 34f);
                var btn = EconomyHUD.AddButton(tr, sel ? ColGreen : (weekUnlocked ? new Color(0.90f, 0.87f, 0.80f, 1f) : new Color(0.84f, 0.82f, 0.78f, 1f)));
                btn.onClick.AddListener(() =>
                {
                    activeQuestTab = idx;
                    GameAudioManager.Instance?.PlayClick();
                    requestRebuild?.Invoke();
                });
                var lbl = EconomyHUD.CreateText("T", tr, 11.5f, sel ? Color.white : (weekUnlocked ? LumiWorldUITheme.Text : LumiWorldUITheme.Muted), TextAlignmentOptions.Center);
                lbl.text = !weekUnlocked
                    ? $"<b>{tabLabels[idx]} (Lock)</b>"
                    : (hasReady ? $"<b>{tabLabels[idx]} (!)</b>" : $"<b>{tabLabels[idx]}</b>");
                EconomyHUD.Stretch(lbl.rectTransform);
            }

            // Quest Rows for the selected Daily / Week tab
            var quests = SeasonPassState.Quests;
            bool tabUnlocked = SeasonPassState.IsQuestWeekUnlocked(activeQuestTab);
            int rowIdx = 0;
            for (int i = 0; i < quests.Length; i++)
            {
                var q = quests[i];
                if (q.TabGroup != activeQuestTab) continue;

                int prog = SeasonPassState.GetQuestProgress(q);
                bool claimed = SeasonPassState.IsQuestClaimed(q.Id);
                bool ready = tabUnlocked && !claimed && prog >= q.Target;

                var row = EconomyHUD.CreateRect($"Q_{q.Id}", body);
                row.anchorMin = row.anchorMax = row.pivot = new Vector2(0.5f, 1f);
                row.anchoredPosition = new Vector2(0f, -58f - rowIdx * 66f);
                row.sizeDelta = new Vector2(700f, 56f);
                var rImg = row.gameObject.AddComponent<Image>();
                rImg.sprite = EconomyHUD.RoundedSprite;
                rImg.type = Image.Type.Sliced;
                rImg.color = claimed ? new Color(0.91f, 0.96f, 0.91f, 1f) : ColWarmCard;
                rowIdx++;

                var tag = EconomyHUD.CreateRect("Tag", row);
                tag.anchorMin = tag.anchorMax = tag.pivot = new Vector2(0f, 0.5f);
                tag.anchoredPosition = new Vector2(12f, 0f);
                tag.sizeDelta = new Vector2(68f, 26f);
                var tImg = tag.gameObject.AddComponent<Image>();
                tImg.sprite = LumiWorldUITheme.GetCapsuleSprite(26);
                tImg.type = Image.Type.Sliced;
                tImg.color = q.TabGroup == 0 ? ColGreen : ColGold;
                var tt = EconomyHUD.CreateText("T", tag, 10.5f, Color.white, TextAlignmentOptions.Center);
                tt.text = q.TabGroup == 0 ? "<b>DAILY</b>" : $"<b>WEEK {q.TabGroup}</b>";
                EconomyHUD.Stretch(tt.rectTransform);

                var qTxt = EconomyHUD.CreateText("QT", row, 13f, LumiWorldUITheme.Text, TextAlignmentOptions.Left);
                qTxt.rectTransform.anchorMin = qTxt.rectTransform.anchorMax = qTxt.rectTransform.pivot = new Vector2(0f, 0.5f);
                qTxt.rectTransform.anchoredPosition = new Vector2(90f, 0f);
                qTxt.rectTransform.sizeDelta = new Vector2(360f, 34f);
                qTxt.text = $"<b>{q.Title}</b>  ({Mathf.Min(prog, q.Target)}/{q.Target})";

                var expTxt = EconomyHUD.CreateText("Exp", row, 12.5f, new Color(0.76f, 0.48f, 0.08f, 1f), TextAlignmentOptions.Right);
                expTxt.rectTransform.anchorMin = expTxt.rectTransform.anchorMax = expTxt.rectTransform.pivot = new Vector2(1f, 0.5f);
                expTxt.rectTransform.anchoredPosition = new Vector2(-132f, 0f);
                expTxt.rectTransform.sizeDelta = new Vector2(100f, 26f);
                expTxt.text = $"<b>+{q.ExpReward} EXP</b>";

                var actRect = EconomyHUD.CreateRect("ActBtn", row);
                actRect.anchorMin = actRect.anchorMax = actRect.pivot = new Vector2(1f, 0.5f);
                actRect.anchoredPosition = new Vector2(-12f, 0f);
                actRect.sizeDelta = new Vector2(106f, 34f);
                var btn = EconomyHUD.AddButton(actRect, (!tabUnlocked || claimed) ? LumiWorldUITheme.Disabled : (ready ? ColGreen : new Color(0.90f, 0.87f, 0.80f, 1f)));
                btn.interactable = tabUnlocked && !claimed;
                string qId = q.Id;
                btn.onClick.AddListener(() =>
                {
                    if (!tabUnlocked) return;
                    if (ready)
                    {
                        if (SeasonPassState.TryClaimQuest(qId, out string msg))
                            GameAudioManager.Instance?.PlaySuccessReward();
                        setFooterFeedback?.Invoke(msg);
                        requestRebuild?.Invoke();
                    }
                    else
                    {
                        if (qId.Contains("boss") || qId.Contains("sigil") || qId.Contains("craft")) navigateToEventTab?.Invoke(2);
                        else if (qId.Contains("tet")) navigateToEventTab?.Invoke(6);
                        else navigateToEventTab?.Invoke(1);
                    }
                });
                var at = EconomyHUD.CreateText("T", actRect, 11.5f, (!tabUnlocked || claimed || ready) ? Color.white : LumiWorldUITheme.Text, TextAlignmentOptions.Center);
                at.text = !tabUnlocked ? $"<b>Week {q.TabGroup}</b>" : (claimed ? "<b>Claimed</b>" : (ready ? "<b>Claim EXP</b>" : "<b>Go</b>"));
                EconomyHUD.Stretch(at.rectTransform);
            }
        }

        private void ShowInsufficientGemsModal(string message)
        {
            if (alertModal != null) UnityEngine.Object.Destroy(alertModal);
            if (hostStage == null) return;

            var ov = EconomyHUD.CreateRect("InsufficientGemsModal", hostStage);
            EconomyHUD.Stretch(ov);
            ov.gameObject.AddComponent<Image>().color = new Color(0.06f, 0.08f, 0.14f, 0.68f);
            alertModal = ov.gameObject;

            var box = EconomyHUD.CreateRect("Box", ov);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(400f, 200f);
            var bImg = box.gameObject.AddComponent<Image>();
            bImg.sprite = EconomyHUD.RoundedSprite;
            bImg.type = Image.Type.Sliced;
            bImg.color = LumiWorldUITheme.Window;
            LumiWorldUITheme.AddSoftElevation(box.gameObject, 6f, 0.25f);

            var title = EconomyHUD.CreateText("Title", box, 17f, new Color(0.76f, 0.20f, 0.18f, 1f), TextAlignmentOptions.Center);
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -24f);
            title.rectTransform.sizeDelta = new Vector2(360f, 30f);
            title.text = "<b>Not Enough Gems!</b>";

            var bodyTxt = EconomyHUD.CreateText("Body", box, 13.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            bodyTxt.rectTransform.anchorMin = bodyTxt.rectTransform.anchorMax = bodyTxt.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            bodyTxt.rectTransform.anchoredPosition = new Vector2(0f, 2f);
            bodyTxt.rectTransform.sizeDelta = new Vector2(350f, 60f);
            bodyTxt.text = $"{message}\nLumi Pass can only be unlocked with <b>300 Gems</b>.";

            var okRect = EconomyHUD.CreateRect("OkBtn", box);
            okRect.anchorMin = okRect.anchorMax = okRect.pivot = new Vector2(0.5f, 0f);
            okRect.anchoredPosition = new Vector2(0f, 20f);
            okRect.sizeDelta = new Vector2(126f, 36f);
            var okBtn = EconomyHUD.AddButton(okRect, ColDarkPill);
            okBtn.onClick.AddListener(() =>
            {
                GameAudioManager.Instance?.PlayClick();
                if (alertModal != null) UnityEngine.Object.Destroy(alertModal);
                alertModal = null;
            });
            var okT = EconomyHUD.CreateText("T", okRect, 13f, Color.white, TextAlignmentOptions.Center);
            okT.text = "<b>OK</b>";
            EconomyHUD.Stretch(okT.rectTransform);
        }

        private Sprite ResolveIcon(PassRewardIcon icon)
        {
            switch (icon)
            {
                case PassRewardIcon.Coins: return EconomyHUD.CoinSprite;
                case PassRewardIcon.Gems: return GemTopupUI.GemSprite;
                case PassRewardIcon.FoodPack: return sprFood != null ? sprFood : EconomyHUD.CoinSprite;
                case PassRewardIcon.CreatureSpriglide: return sprSpriglide != null ? sprSpriglide : EconomyHUD.CoinSprite;
                case PassRewardIcon.CreatureFernkin: return sprFernkin != null ? sprFernkin : EconomyHUD.CoinSprite;
                case PassRewardIcon.CreatureLotelle: return sprLotelle != null ? sprLotelle : EconomyHUD.CoinSprite;
                case PassRewardIcon.CreatureHeathorn: return sprHeathorn != null ? sprHeathorn : EconomyHUD.CoinSprite;
                case PassRewardIcon.CardLeafwood: return sprLeafwood != null ? sprLeafwood : EconomyHUD.CoinSprite;
                case PassRewardIcon.CardBloomfield: return sprBloomfield != null ? sprBloomfield : EconomyHUD.CoinSprite;
                case PassRewardIcon.CardRainleaf: return sprRainleaf != null ? sprRainleaf : EconomyHUD.CoinSprite;
                case PassRewardIcon.DisasterShield: return sprShield != null ? sprShield : EconomyHUD.CoinSprite;
                case PassRewardIcon.SilverCatalyst: return sprSilvCat != null ? sprSilvCat : EconomyHUD.CoinSprite;
                case PassRewardIcon.GoldenCatalyst: return sprGoldCat != null ? sprGoldCat : EconomyHUD.CoinSprite;
                case PassRewardIcon.AvatarFrame: return sprFrame != null ? sprFrame : sprGoldCat;
                case PassRewardIcon.EpicCreature: return sprEpic != null ? sprEpic : sprGoldCat;
                default: return EconomyHUD.CoinSprite;
            }
        }
    }
}
