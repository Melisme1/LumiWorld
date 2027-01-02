using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LumiWorld.Acs;
using LumiWorld.Events.Giftcode;
using LumiWorld.Events.LuckyGames;
using LumiWorld.Events.Mailbox;
using LumiWorld.Events.SeasonPass;
using LumiWorld.Events.Tet2026;
using LumiWorld.Events.WorldBoss;
using LumiWorld.Guardians;

namespace LumiWorld.Events
{
    /// <summary>
    /// Unified Event Center UI:
    /// - Circular HUD button directly below the Settings button (matching Settings button circle style) with Gift icon + "Event" label
    /// - Top-center World Boss Storm Warning Banner (+20% Storm/Cyclone/Rain alert + "Fight Boss" shortcut)
    /// - Large centered modal with Left Event Navigation Rail:
    ///   1) Welcome Gift 7 Days
    ///   2) Daily Login Everyday (30-Day Monthly Calendar)
    ///   3) World Boss (Umbral Leviathan live 3D animated stage + fair >50/50 RPS + Top 1-10 Leaderboard)
    ///   4) Season Pass · Lv. 30 (Free & Lumi Pass 300 Gems + Daily/Weekly Quests)
    ///   5) Tet Holiday 2026
    /// </summary>
    public sealed class EventCenterUI : MonoBehaviour
    {
        private static EventCenterUI instance;
        public static EventCenterUI Instance => instance;

        private enum EventTab
        {
            Welcome7Day = 0,
            DailyMonth = 1,
            WorldBoss = 2,
            SeasonPass = 3,
            LuckyWheel = 4,
            RedEnvelopeRain = 5,
            TetHoliday = 6,
            Giftcode = 7
        }

        private static readonly Color ColPanel = new Color(0.98f, 0.95f, 0.90f, 1f);
        private static readonly Color ColRailBg = new Color(0.93f, 0.89f, 0.82f, 1f);
        private static readonly Color ColGold = new Color(0.86f, 0.58f, 0.16f, 1f);
        private static readonly Color ColGreen = new Color(0.32f, 0.56f, 0.34f, 1f);
        private static readonly Color ColCrimson = new Color(0.78f, 0.22f, 0.18f, 1f);

        private GameObject hudNotifDot;
        private GameObject settingsMailDot;
        private GameObject bossWarningBanner;
        private GameObject window;
        private RectTransform contentStage;
        private TextMeshProUGUI footerFeedbackText;
        private readonly Image[] tabBtnBgs = new Image[8];
        private readonly TextMeshProUGUI[] tabBtnTexts = new TextMeshProUGUI[8];

        private readonly WorldBossPageView worldBossPage = new WorldBossPageView();
        private readonly SeasonPassPageView seasonPassPage = new SeasonPassPageView();
        private readonly LuckyWheelPageView luckyWheelPage = new LuckyWheelPageView();
        private readonly RedEnvelopeRainPageView redEnvelopeRainPage = new RedEnvelopeRainPageView();
        private readonly GiftcodePageView giftcodePage = new GiftcodePageView();

        private EventTab activeTab = EventTab.Welcome7Day;
        private TextMeshProUGUI tetSubtitle;
        private float nextTetRefresh;
        private bool tetActive;

        public bool IsOpen => window != null && window.activeSelf;

        private void Awake()
        {
            instance = this;
        }

        private void Start()
        {
            BuildCircularHudButton();
            BuildBossStormWarningBanner();
            EventCenterState.Changed += OnAnyStateChanged;
            Tet2026EventState.Changed += OnAnyStateChanged;
            WorldBossState.OnStateChanged += OnAnyStateChanged;
            SeasonPassState.OnStateChanged += OnAnyStateChanged;
            LuckyWheelState.Changed += RefreshHudDot;
            RedEnvelopeRainState.Changed += RefreshHudDot;
            PlayerMailboxState.Changed += RefreshHudDot;
            RefreshHudDot();
        }

        private void Update()
        {
            // Track realtime 15-minute daily playtime continuously while playing!
            LuckyWheelState.TickRealtimePlaytime(Time.unscaledDeltaTime);

            if (Time.unscaledTime >= nextTetRefresh)
            {
                nextTetRefresh = Time.unscaledTime + 1f;
                bool active = Tet2026EventState.IsEventActive;
                if (active != tetActive)
                {
                    tetActive = active;
                    RefreshHudDot();
                }
                if (IsOpen && activeTab == EventTab.TetHoliday) RefreshTetSubtitle();
            }
            if (!IsOpen) return;

            if (activeTab == EventTab.WorldBoss)
                worldBossPage.Tick(Time.unscaledDeltaTime);
            else if (activeTab == EventTab.SeasonPass)
                seasonPassPage.TickLiveTimer();
            else if (activeTab == EventTab.LuckyWheel)
                luckyWheelPage.Tick(Time.unscaledDeltaTime);
            else if (activeTab == EventTab.RedEnvelopeRain)
                redEnvelopeRainPage.Tick(Time.unscaledDeltaTime);
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            EventCenterState.Changed -= OnAnyStateChanged;
            Tet2026EventState.Changed -= OnAnyStateChanged;
            WorldBossState.OnStateChanged -= OnAnyStateChanged;
            SeasonPassState.OnStateChanged -= OnAnyStateChanged;
            LuckyWheelState.Changed -= RefreshHudDot;
            RedEnvelopeRainState.Changed -= RefreshHudDot;
            PlayerMailboxState.Changed -= RefreshHudDot;
            if (window != null) EconomyHUD.UnregisterWindow(window);
        }

        private void OnAnyStateChanged()
        {
            RefreshHudDot();
            if (bossWarningBanner != null && !WorldBossState.IsWorldBossActive)
                bossWarningBanner.SetActive(false);
            if (IsOpen && activeTab != EventTab.WorldBoss && activeTab != EventTab.LuckyWheel && activeTab != EventTab.RedEnvelopeRain)
                RebuildActivePage();
        }

        private void RefreshHudDot()
        {
            if (hudNotifDot != null)
            {
                bool anyReady = EventCenterState.HasAnyClaimableToday() ||
                                SeasonPassState.HasClaimableQuest() ||
                                SeasonPassState.HasAnyClaimableReward() ||
                                LuckyWheelState.HasAnyAlert ||
                                RedEnvelopeRainState.HasPending || RedEnvelopeRainState.CanPlayToday();
                hudNotifDot.SetActive(anyReady);
            }
            if (settingsMailDot != null)
            {
                settingsMailDot.SetActive(PlayerMailboxState.UnclaimedCount > 0);
            }
        }

        private static void StretchPad(RectTransform rect, float pad)
        {
            EconomyHUD.Stretch(rect);
            rect.offsetMin = new Vector2(pad, pad);
            rect.offsetMax = new Vector2(-pad, -pad);
        }

        public void Open(int tabIndex = -1)
        {
            if (window == null) BuildWindow();
            if (tabIndex >= 0 && tabIndex <= 7) activeTab = (EventTab)tabIndex;
            window.SetActive(true);
            window.transform.SetAsLastSibling();
            if (footerFeedbackText != null) footerFeedbackText.text = "";
            RebuildActivePage();
            GameAudioManager.Instance?.PlayClick();
        }

        public void Close()
        {
            if (window != null) window.SetActive(false);
            worldBossPage.SetStageVisible(false);
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        /// <summary>
        /// Compact top-center alert notifying players when Umbral Leviathan is active
        /// (+20% Storm, Tornado & Rain disaster rate on affected islands) with a 1-tap Fight Boss button.
        /// </summary>
        private void BuildBossStormWarningBanner()
        {
            if (!WorldBossState.IsWorldBossActive) return;

            var banner = EconomyHUD.CreateRect("WorldBossStormBanner", transform);
            banner.anchorMin = banner.anchorMax = banner.pivot = new Vector2(0.5f, 1f);
            banner.anchoredPosition = new Vector2(12f, -72f);
            banner.sizeDelta = new Vector2(468f, 38f);
            var bg = banner.gameObject.AddComponent<Image>();
            bg.sprite = LumiWorldUITheme.GetCapsuleSprite(38);
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.11f, 0.16f, 0.30f, 0.92f);
            LumiWorldUITheme.AddSoftElevation(banner.gameObject, 4f, 0.25f);
            bossWarningBanner = banner.gameObject;

            var iconRect = EconomyHUD.CreateRect("Ic", banner);
            iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = new Vector2(12f, 0f);
            iconRect.sizeDelta = new Vector2(24f, 24f);
            var iconImg = iconRect.gameObject.AddComponent<Image>();
            iconImg.sprite = Resources.Load<Sprite>("Events/WorldBoss/Boss_Icon_Sigil");
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            var msg = EconomyHUD.CreateText("Msg", banner, 11f, Color.white, TextAlignmentOptions.Left);
            msg.rectTransform.anchorMin = msg.rectTransform.anchorMax = msg.rectTransform.pivot = new Vector2(0f, 0.5f);
            msg.rectTransform.anchoredPosition = new Vector2(40f, 0f);
            msg.rectTransform.sizeDelta = new Vector2(298f, 30f);
            msg.text = "<b>Umbral Leviathan!</b> +20% Storm, Tornado & Rain";

            var goRect = EconomyHUD.CreateRect("FightBtn", banner);
            goRect.anchorMin = goRect.anchorMax = goRect.pivot = new Vector2(1f, 0.5f);
            goRect.anchoredPosition = new Vector2(-38f, 0f);
            goRect.sizeDelta = new Vector2(88f, 26f);
            var goBtn = EconomyHUD.AddButton(goRect, ColGold);
            goBtn.onClick.AddListener(() => Open((int)EventTab.WorldBoss));
            var gt = EconomyHUD.CreateText("T", goRect, 11f, Color.white, TextAlignmentOptions.Center);
            gt.text = "<b>Fight Boss</b>"; EconomyHUD.Stretch(gt.rectTransform);

            var xRect = EconomyHUD.CreateRect("DismissBtn", banner);
            xRect.anchorMin = xRect.anchorMax = xRect.pivot = new Vector2(1f, 0.5f);
            xRect.anchoredPosition = new Vector2(-8f, 0f);
            xRect.sizeDelta = new Vector2(24f, 24f);
            var xBtn = EconomyHUD.AddButton(xRect, new Color(1f, 1f, 1f, 0.16f));
            xBtn.image.sprite = EconomyHUD.CircleSprite;
            xBtn.image.type = Image.Type.Simple;
            xBtn.onClick.AddListener(() => banner.gameObject.SetActive(false));
            var xt = EconomyHUD.CreateText("X", xRect, 11f, Color.white, TextAlignmentOptions.Center);
            xt.text = "X"; EconomyHUD.Stretch(xt.rectTransform);
        }

        /// <summary>
        /// Circular Event button placed directly underneath the Settings gear button at top-right (-20, -72),
        /// matching LumiWorld's native circular HUD button style with a crisp "Event" label underneath.
        /// </summary>
        private void BuildCircularHudButton()
        {
            var holder = EconomyHUD.CreateRect("Btn_EventCenter", transform);
            holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(1f, 1f);
            holder.anchoredPosition = new Vector2(-296f, -66f);
            holder.sizeDelta = new Vector2(48f, 66f);

            var circleRect = EconomyHUD.CreateRect("CircleBtn", holder);
            circleRect.anchorMin = circleRect.anchorMax = circleRect.pivot = new Vector2(0.5f, 1f);
            circleRect.anchoredPosition = Vector2.zero;
            circleRect.sizeDelta = new Vector2(48f, 48f);

            var btn = circleRect.gameObject.AddComponent<Button>();
            var bg = circleRect.gameObject.AddComponent<Image>();
            bg.sprite = EconomyHUD.CircleSprite;
            bg.color = LumiWorldUITheme.Slot;
            btn.targetGraphic = bg;
            btn.onClick.AddListener(Toggle);
            LumiWorldUITheme.AddSoftElevation(circleRect.gameObject, 3f, 0.16f);

            var iconRect = EconomyHUD.CreateRect("EventStarIcon", circleRect);
            StretchPad(iconRect, 8f);
            var icImg = iconRect.gameObject.AddComponent<Image>();
            icImg.sprite = Resources.Load<Sprite>("Events/LuckyGames/Icon_EventHub_Star");
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            // Red notification dot placed at top-right corner of the Settings gear HUD button when Mailbox has new mail!
            var setDot = EconomyHUD.CreateRect("SettingsMailboxDot", transform);
            setDot.anchorMin = setDot.anchorMax = setDot.pivot = new Vector2(1f, 1f);
            setDot.anchoredPosition = new Vector2(-18f, -14f);
            setDot.sizeDelta = new Vector2(13f, 13f);
            var sdImg = setDot.gameObject.AddComponent<Image>();
            sdImg.sprite = EconomyHUD.CircleSprite;
            sdImg.color = ColCrimson;
            sdImg.raycastTarget = false;
            settingsMailDot = setDot.gameObject;
            settingsMailDot.SetActive(PlayerMailboxState.UnclaimedCount > 0);

            // Notification dot at top-right of circle
            var dotRect = EconomyHUD.CreateRect("NotifDot", circleRect);
            dotRect.anchorMin = dotRect.anchorMax = dotRect.pivot = new Vector2(1f, 1f);
            dotRect.anchoredPosition = new Vector2(-2f, -2f);
            dotRect.sizeDelta = new Vector2(13f, 13f);
            var dotImg = dotRect.gameObject.AddComponent<Image>();
            dotImg.sprite = EconomyHUD.CircleSprite;
            dotImg.color = ColCrimson;
            dotImg.raycastTarget = false;
            hudNotifDot = dotRect.gameObject;

            // Small crisp "Event" pill caption directly under the circle
            var lblBg = EconomyHUD.CreateRect("LabelPill", holder);
            lblBg.anchorMin = lblBg.anchorMax = lblBg.pivot = new Vector2(0.5f, 0f);
            lblBg.anchoredPosition = new Vector2(0f, 0f);
            lblBg.sizeDelta = new Vector2(52f, 16f);
            var lImg = lblBg.gameObject.AddComponent<Image>();
            lImg.sprite = LumiWorldUITheme.GetCapsuleSprite(16);
            lImg.type = Image.Type.Sliced;
            lImg.color = new Color(0.22f, 0.20f, 0.18f, 0.88f);
            lImg.raycastTarget = false;

            var lbl = EconomyHUD.CreateText("Txt", lblBg, 10.5f, Color.white, TextAlignmentOptions.Center);
            lbl.text = "<b>Event</b>";
            lbl.raycastTarget = false;
            EconomyHUD.Stretch(lbl.rectTransform);
        }

        private void BuildWindow()
        {
            window = new GameObject("EventCenterWindow", typeof(RectTransform));
            window.transform.SetParent(transform, false);
            var root = (RectTransform)window.transform;
            EconomyHUD.Stretch(root);

            // Force Event Center above Starter island selector and all HUD bars!
            var winCanvas = window.AddComponent<Canvas>();
            winCanvas.overrideSorting = true;
            winCanvas.sortingOrder = 500;
            window.AddComponent<GraphicRaycaster>();

            var backdrop = window.AddComponent<Image>();
            backdrop.color = new Color(0.05f, 0.06f, 0.09f, 0.62f);

            var panel = EconomyHUD.CreateRect("Panel", root);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(980f, 616f);
            var panelImg = panel.gameObject.AddComponent<Image>();
            panelImg.sprite = EconomyHUD.RoundedSprite;
            panelImg.type = Image.Type.Sliced;
            panelImg.color = ColPanel;
            LumiWorldUITheme.AddSoftElevation(panel.gameObject, 8f, 0.26f);

            // Close Button (top-right)
            var closeRect = EconomyHUD.CreateRect("CloseBtn", panel);
            closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = new Vector2(1f, 1f);
            closeRect.anchoredPosition = new Vector2(-14f, -14f);
            closeRect.sizeDelta = new Vector2(36f, 36f);
            var closeBtn = EconomyHUD.AddButton(closeRect, ColCrimson);
            closeBtn.onClick.AddListener(Close);
            var cTxt = EconomyHUD.CreateText("X", closeRect, 17f, Color.white, TextAlignmentOptions.Center);
            cTxt.text = "X";
            EconomyHUD.Stretch(cTxt.rectTransform);

            // =========================================================
            // LEFT SIDEBAR NAVIGATION RAIL (Welcome 7D / Daily Month / Tet Holiday)
            // =========================================================
            var rail = EconomyHUD.CreateRect("LeftEventRail", panel);
            rail.anchorMin = new Vector2(0f, 0f);
            rail.anchorMax = new Vector2(0f, 1f);
            rail.pivot = new Vector2(0f, 0.5f);
            rail.anchoredPosition = new Vector2(14f, 0f);
            rail.sizeDelta = new Vector2(204f, -28f);
            var railImg = rail.gameObject.AddComponent<Image>();
            railImg.sprite = EconomyHUD.RoundedSprite;
            railImg.type = Image.Type.Sliced;
            railImg.color = ColRailBg;

            var railHeader = EconomyHUD.CreateText("RailTitle", rail, 16f, LumiWorldUITheme.Text, TextAlignmentOptions.Top);
            railHeader.rectTransform.anchorMin = new Vector2(0f, 1f);
            railHeader.rectTransform.anchorMax = new Vector2(1f, 1f);
            railHeader.rectTransform.pivot = new Vector2(0.5f, 1f);
            railHeader.rectTransform.anchoredPosition = new Vector2(0f, -16f);
            railHeader.rectTransform.sizeDelta = new Vector2(-16f, 28f);
            railHeader.text = "<b>EVENTS</b>";

            BuildRailTab(rail, 0, -46f,  "Welcome Gift\n7 Days",      Resources.Load<Sprite>("Events/Tet2026/Event_Icon_Gift"));
            BuildRailTab(rail, 1, -110f, "Daily Login\nEveryday",     Resources.Load<Sprite>("Events/Tet2026/Event_Icon_Chest"));
            BuildRailTab(rail, 2, -174f, "World Boss\nLeviathan",     Resources.Load<Sprite>("Events/WorldBoss/Boss_Icon_Sigil"));
            BuildRailTab(rail, 3, -238f, "Season Pass",               Resources.Load<Sprite>("Events/WorldBoss/Pass_Icon_GoldenCatalyst"));
            BuildRailTab(rail, 4, -302f, "Lucky Wheel",               Resources.Load<Sprite>("Events/LuckyGames/Icon_LuckyWheel"));
            BuildRailTab(rail, 5, -366f, "Lucky Rain\nFortune",       Resources.Load<Sprite>("Events/LuckyGames/LiXi_Red"));
            BuildRailTab(rail, 6, -430f, "Lunar New Year\n2026",      Resources.Load<Sprite>("Guardians/Goat_Portrait"));
            BuildRailTab(rail, 7, -494f, "Giftcode\nRedeem",          Resources.Load<Sprite>("Events/LuckyGames/Icon_Giftcode_Ticket"));

            // =========================================================
            // RIGHT CONTENT STAGE (Dynamic per selected event!)
            // =========================================================
            contentStage = EconomyHUD.CreateRect("ContentStage", panel);
            contentStage.anchorMin = Vector2.zero;
            contentStage.anchorMax = Vector2.one;
            contentStage.offsetMin = new Vector2(232f, 38f);
            contentStage.offsetMax = new Vector2(-18f, -18f);

            footerFeedbackText = EconomyHUD.CreateText("Feedback", panel, 13f, new Color(0.18f, 0.50f, 0.24f, 1f), TextAlignmentOptions.Center);
            footerFeedbackText.rectTransform.anchorMin = new Vector2(0f, 0f);
            footerFeedbackText.rectTransform.anchorMax = new Vector2(1f, 0f);
            footerFeedbackText.rectTransform.pivot = new Vector2(0.5f, 0f);
            footerFeedbackText.rectTransform.anchoredPosition = new Vector2(105f, 10f);
            footerFeedbackText.rectTransform.sizeDelta = new Vector2(-260f, 22f);

            EconomyHUD.RegisterWindow(window, Close);
            window.SetActive(false);
        }

        private void BuildRailTab(RectTransform rail, int idx, float yPos, string label, Sprite icon)
        {
            var rect = EconomyHUD.CreateRect($"Tab_{idx}", rail);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, yPos);
            rect.sizeDelta = new Vector2(182f, 58f);

            var bg = rect.gameObject.AddComponent<Image>();
            bg.sprite = EconomyHUD.RoundedSprite;
            bg.type = Image.Type.Sliced;
            var btn = rect.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() =>
            {
                activeTab = (EventTab)idx;
                if (footerFeedbackText != null) footerFeedbackText.text = "";
                GameAudioManager.Instance?.PlayClick();
                RebuildActivePage();
            });
            tabBtnBgs[idx] = bg;

            if (icon != null)
            {
                var ic = EconomyHUD.CreateRect("Icon", rect);
                ic.anchorMin = ic.anchorMax = ic.pivot = new Vector2(0f, 0.5f);
                ic.anchoredPosition = new Vector2(10f, 0f);
                ic.sizeDelta = new Vector2(36f, 36f);
                var img = ic.gameObject.AddComponent<Image>();
                img.sprite = icon;
                img.preserveAspect = true;
                img.raycastTarget = false;
            }

            var txt = EconomyHUD.CreateText("Txt", rect, 13f, LumiWorldUITheme.Text, TextAlignmentOptions.Left);
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = new Vector2(54f, 4f);
            txt.rectTransform.offsetMax = new Vector2(-8f, -4f);
            txt.text = $"<b>{label}</b>";
            txt.raycastTarget = false;
            tabBtnTexts[idx] = txt;
        }

        private void RebuildActivePage()
        {
            if (contentStage == null) return;
            EconomyHUD.ClearChildren(contentStage);

            for (int i = 0; i < 8; i++)
            {
                bool sel = (int)activeTab == i;
                if (tabBtnBgs[i] != null) tabBtnBgs[i].color = sel ? ColGold : Color.white;
                if (tabBtnTexts[i] != null) tabBtnTexts[i].color = sel ? Color.white : LumiWorldUITheme.Text;
            }

            worldBossPage.SetStageVisible(IsOpen && activeTab == EventTab.WorldBoss);

            switch (activeTab)
            {
                case EventTab.Welcome7Day: BuildWelcome7DayPage(); break;
                case EventTab.DailyMonth: BuildDailyMonthPage(); break;
                case EventTab.WorldBoss:
                    worldBossPage.Build(contentStage, this, msg => { if (footerFeedbackText != null) footerFeedbackText.text = msg; }, RebuildActivePage);
                    break;
                case EventTab.SeasonPass:
                    seasonPassPage.Build(contentStage, msg => { if (footerFeedbackText != null) footerFeedbackText.text = msg; }, RebuildActivePage, tabIdx =>
                    {
                        activeTab = (EventTab)tabIdx;
                        RebuildActivePage();
                    }, () => IsOpen && activeTab == EventTab.SeasonPass);
                    break;
                case EventTab.LuckyWheel:
                    luckyWheelPage.Build(contentStage, msg => { if (footerFeedbackText != null) footerFeedbackText.text = msg; }, RebuildActivePage);
                    break;
                case EventTab.RedEnvelopeRain:
                    redEnvelopeRainPage.Build(contentStage, msg => { if (footerFeedbackText != null) footerFeedbackText.text = msg; }, RebuildActivePage);
                    break;
                case EventTab.TetHoliday: BuildTetHolidayPage(); break;
                case EventTab.Giftcode:
                    giftcodePage.Build(contentStage, this, Close);
                    break;
            }
        }

        private static Sprite FindGameCardSprite(string keyword)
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

        // =================================================================
        // PAGE 1: WELCOME GIFT · 7-DAY LOGIN (Matching Image 1!)
        // =================================================================
        private void BuildWelcome7DayPage()
        {
            var d = EventCenterState.Data;
            bool canClaim = EventCenterState.CanClaimWelcomeToday();

            BuildPageHeader("Welcome Gift · 7-Day Login", "Log in 7 days to claim diverse starter rewards & a Free Epic Creature!");

            Sprite weatherCardSpr = FindGameCardSprite("rain") ?? FindGameCardSprite("wind") ?? Resources.Load<Sprite>("UI_Icon_card/Icon_PhaseFlip_Day");
            Sprite biomeCardSpr = FindGameCardSprite("leafwood") ?? FindGameCardSprite("meadow") ?? EconomyHUD.CoinSprite;

            Sprite[] icons =
            {
                null,
                EconomyHUD.CoinSprite,
                Resources.Load<Sprite>("Events/Tet2026/Tet_Icon_BanhChung"),
                Resources.Load<Sprite>("Events/Tet2026/Event_Icon_Shield"),
                EconomyHUD.CoinSprite,
                weatherCardSpr,
                biomeCardSpr,
            };
            string[] names = { "", "800 Coins", "Resource Pack", "Disaster Shield\n<size=10>Blocks visitor hazards</size>", "600 Coins", "Weather Cards", "Biome Card\n<size=10>+500 Coins</size>" };

            // Left 2x3 Grid (Days 1..6)
            for (int day = 1; day <= 6; day++)
            {
                int col = (day - 1) % 3;
                int row = (day - 1) / 3;
                var card = EconomyHUD.CreateRect($"WelcomeDay_{day}", contentStage);
                card.anchorMin = card.anchorMax = card.pivot = new Vector2(0f, 1f);
                card.anchoredPosition = new Vector2(col * 164f, -86f - row * 210f);
                card.sizeDelta = new Vector2(154f, 198f);

                bool claimed = day <= d.WelcomeClaimedDays;
                bool isToday = day == d.WelcomeClaimedDays + 1 && canClaim;

                var bg = card.gameObject.AddComponent<Image>();
                bg.sprite = EconomyHUD.RoundedSprite;
                bg.type = Image.Type.Sliced;
                bg.color = isToday ? new Color(1f, 0.96f, 0.84f, 1f) : Color.white;
                LumiWorldUITheme.AddSoftElevation(card.gameObject, 3f, 0.12f);

                var dLbl = EconomyHUD.CreateText("D", card, 13.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Top);
                dLbl.rectTransform.anchorMin = new Vector2(0f, 1f);
                dLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
                dLbl.rectTransform.pivot = new Vector2(0.5f, 1f);
                dLbl.rectTransform.anchoredPosition = new Vector2(0f, -10f);
                dLbl.rectTransform.sizeDelta = new Vector2(0f, 22f);
                dLbl.text = $"<b>Day {day}</b>";

                var ic = EconomyHUD.CreateRect("Icon", card);
                ic.anchorMin = ic.anchorMax = ic.pivot = new Vector2(0.5f, 0.56f);
                ic.sizeDelta = new Vector2(68f, 68f);
                var icImg = ic.gameObject.AddComponent<Image>();
                icImg.sprite = icons[day] != null ? icons[day] : EconomyHUD.CoinSprite;
                icImg.preserveAspect = true;

                var rLbl = EconomyHUD.CreateText("Rew", card, 12.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
                rLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
                rLbl.rectTransform.anchorMax = new Vector2(1f, 0f);
                rLbl.rectTransform.pivot = new Vector2(0.5f, 0f);
                rLbl.rectTransform.anchoredPosition = new Vector2(0f, 44f);
                rLbl.rectTransform.sizeDelta = new Vector2(-10f, 34f);
                rLbl.text = $"<b>{names[day]}</b>";

                if (claimed)
                {
                    BuildSmallPill(card, "Claimed", new Color(0.84f, 0.93f, 0.85f, 1f), new Color(0.18f, 0.50f, 0.24f, 1f));
                }
                else if (isToday)
                {
                    var btnRect = EconomyHUD.CreateRect("ClaimDayBtn", card);
                    btnRect.anchorMin = btnRect.anchorMax = btnRect.pivot = new Vector2(0.5f, 0f);
                    btnRect.anchoredPosition = new Vector2(0f, 10f);
                    btnRect.sizeDelta = new Vector2(130f, 30f);
                    var btn = EconomyHUD.AddButton(btnRect, ColGreen);
                    btn.onClick.AddListener(OnClaimWelcomeClicked);
                    var bt = EconomyHUD.CreateText("T", btnRect, 12f, Color.white, TextAlignmentOptions.Center);
                    bt.text = "<b>TODAY · Claim</b>";
                    EconomyHUD.Stretch(bt.rectTransform);
                }
            }

            // Right Tall Showcase Card: Day 7 · Free Epic Creature!
            var day7 = EconomyHUD.CreateRect("WelcomeDay7", contentStage);
            day7.anchorMin = day7.anchorMax = day7.pivot = new Vector2(1f, 1f);
            day7.anchoredPosition = new Vector2(-8f, -86f);
            day7.sizeDelta = new Vector2(216f, 408f);
            var d7Bg = day7.gameObject.AddComponent<Image>();
            d7Bg.sprite = EconomyHUD.RoundedSprite;
            d7Bg.type = Image.Type.Sliced;
            d7Bg.color = new Color(0.18f, 0.26f, 0.24f, 1f);
            LumiWorldUITheme.AddSoftElevation(day7.gameObject, 5f, 0.20f);

            var d7Rim = EconomyHUD.CreateRect("GoldRim", day7);
            EconomyHUD.Stretch(d7Rim);
            var rimImg = d7Rim.gameObject.AddComponent<Image>();
            rimImg.sprite = CardRarityFrameUtility.GetRarityFrameSprite(CardRarity.Legend);
            rimImg.material = CardRarityFrameUtility.GetRarityShimmerMaterial(CardRarity.Legend);
            rimImg.raycastTarget = false;

            var epicImgRect = EconomyHUD.CreateRect("EpicCreature", day7);
            epicImgRect.anchorMin = new Vector2(0.08f, 0.38f);
            epicImgRect.anchorMax = new Vector2(0.92f, 0.90f);
            epicImgRect.offsetMin = epicImgRect.offsetMax = Vector2.zero;
            var epicImg = epicImgRect.gameObject.AddComponent<Image>();
            epicImg.sprite = Resources.Load<Sprite>("CreatureAvatars/Avatar_Eclipsar");
            epicImg.preserveAspect = true;

            var d7Txt = EconomyHUD.CreateText("Txt", day7, 14.5f, new Color(1f, 0.94f, 0.72f, 1f), TextAlignmentOptions.Center);
            d7Txt.rectTransform.anchorMin = new Vector2(0f, 0f);
            d7Txt.rectTransform.anchorMax = new Vector2(1f, 0f);
            d7Txt.rectTransform.pivot = new Vector2(0.5f, 0f);
            d7Txt.rectTransform.anchoredPosition = new Vector2(0f, 76f);
            d7Txt.rectTransform.sizeDelta = new Vector2(-22f, 52f);
            d7Txt.text = "<b>Day 7 · Free Legend Creature!</b>\n<size=11.5>Eclipsar</size>";

            bool day7Claimed = d.WelcomeClaimedDays >= 7;
            bool day7Ready = d.WelcomeClaimedDays == 6 && canClaim;
            var d7BtnRect = EconomyHUD.CreateRect("Day7Btn", day7);
            d7BtnRect.anchorMin = d7BtnRect.anchorMax = d7BtnRect.pivot = new Vector2(0.5f, 0f);
            d7BtnRect.anchoredPosition = new Vector2(0f, 28f);
            d7BtnRect.sizeDelta = new Vector2(166f, 36f);
            var d7Btn = EconomyHUD.AddButton(d7BtnRect, day7Ready ? ColGold : (day7Claimed ? ColGreen : LumiWorldUITheme.Disabled));
            d7Btn.interactable = day7Ready;
            d7Btn.onClick.AddListener(OnClaimWelcomeClicked);
            var d7Bt = EconomyHUD.CreateText("T", d7BtnRect, 13f, Color.white, TextAlignmentOptions.Center);
            d7Bt.text = day7Claimed ? "<b>Claimed</b>" : (day7Ready ? "<b>Claim Eclipsar!</b>" : $"<b>{d.WelcomeClaimedDays}/7 Days</b>");
            EconomyHUD.Stretch(d7Bt.rectTransform);
        }

        private void OnClaimWelcomeClicked()
        {
            if (EventCenterState.TryClaimWelcomeToday(out string msg))
                GameAudioManager.Instance?.PlaySuccessReward();
            if (footerFeedbackText != null) footerFeedbackText.text = msg;
            RebuildActivePage();
        }

        // =================================================================
        // PAGE 2: DAILY LOGIN REWARDS · MONTH (30-Day Calendar matching Image 2!)
        // =================================================================
        private void BuildDailyMonthPage()
        {
            var d = EventCenterState.Data;
            bool canClaim = EventCenterState.CanClaimMonthlyToday();

            BuildPageHeader("Daily Login Rewards · Month", "Log in every day to claim daily gifts and monthly milestone chests!");

            Sprite coinSpr = EconomyHUD.CoinSprite;
            Sprite chestSpr = Resources.Load<Sprite>("Events/Tet2026/Event_Icon_Chest");
            Sprite creatureCardSpr = Resources.Load<Sprite>("CreatureAvatars/01_Spriglide");
            Sprite creatureCardSpr2 = Resources.Load<Sprite>("CreatureAvatars/14_Fernkin");
            Sprite biomeCardSpr = FindGameCardSprite("leafwood") ?? Resources.Load<Sprite>("UI_Icon_card/Leafwood");
            Sprite specialCardSpr = FindGameCardSprite("rain") ?? Resources.Load<Sprite>("UI_Icon_card/Icon_PhaseFlip_Day");

            // Left 7-column x 5-row Monthly Calendar Grid (Days 1..30)
            var calPanel = EconomyHUD.CreateRect("CalendarGrid", contentStage);
            calPanel.anchorMin = calPanel.anchorMax = calPanel.pivot = new Vector2(0f, 1f);
            calPanel.anchoredPosition = new Vector2(0f, -84f);
            calPanel.sizeDelta = new Vector2(518f, 382f);
            var calBg = calPanel.gameObject.AddComponent<Image>();
            calBg.sprite = EconomyHUD.RoundedSprite;
            calBg.type = Image.Type.Sliced;
            calBg.color = new Color(0.95f, 0.91f, 0.84f, 1f);

            for (int day = 1; day <= 30; day++)
            {
                int col = (day - 1) % 7;
                int row = (day - 1) / 7;
                var cell = EconomyHUD.CreateRect($"MDay_{day}", calPanel);
                cell.anchorMin = cell.anchorMax = cell.pivot = new Vector2(0f, 1f);
                cell.anchoredPosition = new Vector2(10f + col * 72f, -10f - row * 73f);
                cell.sizeDelta = new Vector2(66f, 67f);

                bool claimed = day <= d.MonthlyClaimedDays;
                bool isToday = day == d.MonthlyClaimedDays + 1 && canClaim;

                var cBg = cell.gameObject.AddComponent<Image>();
                cBg.sprite = EconomyHUD.RoundedSprite;
                cBg.type = Image.Type.Sliced;
                cBg.color = isToday ? new Color(1f, 0.93f, 0.72f, 1f) : (claimed ? new Color(0.86f, 0.92f, 0.84f, 1f) : Color.white);

                var dTxt = EconomyHUD.CreateText("D", cell, 10f, LumiWorldUITheme.Text, TextAlignmentOptions.Top);
                dTxt.rectTransform.anchorMin = new Vector2(0f, 1f);
                dTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
                dTxt.rectTransform.pivot = new Vector2(0.5f, 1f);
                dTxt.rectTransform.anchoredPosition = new Vector2(0f, -3f);
                dTxt.rectTransform.sizeDelta = new Vector2(0f, 15f);
                dTxt.text = isToday ? "<color=#C62828><b>TODAY</b></color>" : $"Day {day}";

                var ic = EconomyHUD.CreateRect("Ic", cell);
                ic.anchorMin = ic.anchorMax = ic.pivot = new Vector2(0.5f, 0.40f);
                ic.sizeDelta = new Vector2(34f, 34f);
                var icImg = ic.gameObject.AddComponent<Image>();
                // Icon lấy từ đúng phần thưởng sẽ cấp
                switch (EventCenterState.GetMonthlyCardId(day))
                {
                    case "Rain": icImg.sprite = specialCardSpr; break;
                    case "leafwood_001": icImg.sprite = biomeCardSpr; break;
                    case "creature_flyingsquirrel": icImg.sprite = creatureCardSpr; break;
                    case "creature_grassfox": icImg.sprite = creatureCardSpr2; break;
                    default: icImg.sprite = day == 30 ? chestSpr : coinSpr; break;
                }
                icImg.preserveAspect = true;

                if (claimed)
                {
                    var okTag = EconomyHUD.CreateText("OK", cell, 9.5f, new Color(0.16f, 0.48f, 0.22f, 1f), TextAlignmentOptions.Bottom);
                    EconomyHUD.Stretch(okTag.rectTransform);
                    okTag.text = "<b>OK</b>";
                }
            }

            // Right Panel: Monthly Grand Reward (LumiWorld Mystery Chest + Claim Button)
            var rightCard = EconomyHUD.CreateRect("MonthlyGrandCard", contentStage);
            rightCard.anchorMin = rightCard.anchorMax = rightCard.pivot = new Vector2(1f, 1f);
            rightCard.anchoredPosition = new Vector2(-6f, -84f);
            rightCard.sizeDelta = new Vector2(204f, 382f);
            var rBg = rightCard.gameObject.AddComponent<Image>();
            rBg.sprite = EconomyHUD.RoundedSprite;
            rBg.type = Image.Type.Sliced;
            rBg.color = Color.white;
            LumiWorldUITheme.AddSoftElevation(rightCard.gameObject, 3f, 0.12f);

            var rTitle = EconomyHUD.CreateText("T", rightCard, 14f, LumiWorldUITheme.Text, TextAlignmentOptions.Top);
            rTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            rTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            rTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            rTitle.rectTransform.anchoredPosition = new Vector2(0f, -18f);
            rTitle.rectTransform.sizeDelta = new Vector2(-16f, 44f);
            rTitle.text = "<b>Monthly Grand Reward</b>\n<size=11>LumiWorld Mystery Chest</size>";

            var chRect = EconomyHUD.CreateRect("Chest", rightCard);
            chRect.anchorMin = chRect.anchorMax = chRect.pivot = new Vector2(0.5f, 0.54f);
            chRect.sizeDelta = new Vector2(124f, 124f);
            var chImg = chRect.gameObject.AddComponent<Image>();
            chImg.sprite = chestSpr;
            chImg.preserveAspect = true;

            var chLbl = EconomyHUD.CreateText("Sub", rightCard, 12.5f, LumiWorldUITheme.Muted, TextAlignmentOptions.Center);
            chLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            chLbl.rectTransform.anchorMax = new Vector2(1f, 0f);
            chLbl.rectTransform.pivot = new Vector2(0.5f, 0f);
            chLbl.rectTransform.anchoredPosition = new Vector2(0f, 68f);
            chLbl.rectTransform.sizeDelta = new Vector2(-16f, 34f);
            chLbl.text = $"Month: <b>{d.MonthlyYearMonth}</b>\nProgress: <b>{d.MonthlyClaimedDays}/30</b>";

            var claimRect = EconomyHUD.CreateRect("MonthlyClaimBtn", rightCard);
            claimRect.anchorMin = claimRect.anchorMax = claimRect.pivot = new Vector2(0.5f, 0f);
            claimRect.anchoredPosition = new Vector2(0f, 18f);
            claimRect.sizeDelta = new Vector2(168f, 42f);
            var claimBtn = EconomyHUD.AddButton(claimRect, canClaim ? ColGold : LumiWorldUITheme.Disabled);
            claimBtn.interactable = canClaim;
            claimBtn.onClick.AddListener(() =>
            {
                if (EventCenterState.TryClaimMonthlyToday(out string msg))
                    GameAudioManager.Instance?.PlaySuccessReward();
                if (footerFeedbackText != null) footerFeedbackText.text = msg;
                RebuildActivePage();
            });
            var cbTxt = EconomyHUD.CreateText("T", claimRect, 14.5f, Color.white, TextAlignmentOptions.Center);
            cbTxt.text = canClaim ? "<b>Claim Today</b>" : "<b>Claimed Today</b>";
            EconomyHUD.Stretch(cbTxt.rectTransform);

            // Bottom Milestone Bar (Total: X / 30 Days with Day 5 / 10 / 20 / 30 nodes!)
            var totalLbl = EconomyHUD.CreateText("Total", contentStage, 13f, LumiWorldUITheme.Text, TextAlignmentOptions.Left);
            totalLbl.rectTransform.anchorMin = totalLbl.rectTransform.anchorMax = totalLbl.rectTransform.pivot = new Vector2(0f, 0f);
            totalLbl.rectTransform.anchoredPosition = new Vector2(4f, 24f);
            totalLbl.rectTransform.sizeDelta = new Vector2(150f, 24f);
            totalLbl.text = $"<b>Total: {d.MonthlyClaimedDays} / 30 Days</b>";

            var mBarBg = EconomyHUD.CreateRect("MBarBg", contentStage);
            mBarBg.anchorMin = mBarBg.anchorMax = mBarBg.pivot = new Vector2(0f, 0f);
            mBarBg.anchoredPosition = new Vector2(162f, 30f);
            mBarBg.sizeDelta = new Vector2(540f, 12f);
            var mBarBgImg = mBarBg.gameObject.AddComponent<Image>();
            mBarBgImg.sprite = LumiWorldUITheme.GetCapsuleSprite(12);
            mBarBgImg.type = Image.Type.Sliced;
            mBarBgImg.color = new Color(0.86f, 0.82f, 0.74f, 1f);

            var mBarFill = EconomyHUD.CreateRect("MBarFill", mBarBg);
            EconomyHUD.Stretch(mBarFill);
            var mFillImg = mBarFill.gameObject.AddComponent<Image>();
            mFillImg.sprite = LumiWorldUITheme.GetCapsuleSprite(12);
            mFillImg.type = Image.Type.Filled;
            mFillImg.fillMethod = Image.FillMethod.Horizontal;
            mFillImg.color = ColGreen;
            mFillImg.fillAmount = Mathf.Clamp01(d.MonthlyClaimedDays / 30f);

            int[] milestones = { 5, 10, 20, 30 };
            for (int i = 0; i < 4; i++)
            {
                float frac = milestones[i] / 30f;
                float mx = 162f + 540f * frac;
                var node = EconomyHUD.CreateRect($"MNode_{milestones[i]}", contentStage);
                node.anchorMin = node.anchorMax = node.pivot = new Vector2(0f, 0f);
                node.anchoredPosition = new Vector2(mx - 13f, 23f);
                node.sizeDelta = new Vector2(26f, 26f);
                var nImg = node.gameObject.AddComponent<Image>();
                nImg.sprite = EconomyHUD.CircleSprite;
                nImg.color = d.MonthlyClaimedDays >= milestones[i] ? ColGold : new Color(0.78f, 0.74f, 0.66f, 1f);

                var nLbl = EconomyHUD.CreateText("L", contentStage, 10.5f, LumiWorldUITheme.Muted, TextAlignmentOptions.Center);
                nLbl.rectTransform.anchorMin = nLbl.rectTransform.anchorMax = nLbl.rectTransform.pivot = new Vector2(0f, 0f);
                nLbl.rectTransform.anchoredPosition = new Vector2(mx - 24f, 2f);
                nLbl.rectTransform.sizeDelta = new Vector2(48f, 18f);
                nLbl.text = $"Day {milestones[i]}";
            }
        }

        // =================================================================
        // PAGE 3: TET HOLIDAY 2026 (Embedded Entry to Full Tet 2026 Hub!)
        // =================================================================
        private void RefreshTetSubtitle()
        {
            if (tetSubtitle == null) return;
            var rem = Tet2026EventState.GetRemainingEventTime();
            string time = rem <= TimeSpan.Zero ? "Event ended"
                : $"Time Remaining: {rem.Days}d {rem.Hours:D2}h {rem.Minutes:D2}m {rem.Seconds:D2}s";
            tetSubtitle.text = $"{time}  ·  Collect 100 Spring Seals to summon Celestial GOAT!";
        }

        private void BuildTetHolidayPage()
        {
            var d = Tet2026EventState.Data;
            tetSubtitle = BuildPageHeader("Lunar New Year 2026 · Spring Festival", "");
            RefreshTetSubtitle();

            var card = EconomyHUD.CreateRect("TetBannerCard", contentStage);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = new Vector2(0f, -24f);
            card.sizeDelta = new Vector2(710f, 410f);
            var bg = card.gameObject.AddComponent<Image>();
            bg.sprite = EconomyHUD.RoundedSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(1f, 0.97f, 0.89f, 1f);
            LumiWorldUITheme.AddSoftElevation(card.gameObject, 4f, 0.14f);

            var heroRect = EconomyHUD.CreateRect("TetHero", card);
            heroRect.anchorMin = new Vector2(0.05f, 0.30f);
            heroRect.anchorMax = new Vector2(0.95f, 0.94f);
            heroRect.offsetMin = heroRect.offsetMax = Vector2.zero;
            var hImg = heroRect.gameObject.AddComponent<Image>();
            hImg.sprite = Resources.Load<Sprite>("Events/Tet2026/Tet_MaiTree_Hero");
            hImg.preserveAspect = true;

            var summary = EconomyHUD.CreateText("Sum", card, 14f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            summary.rectTransform.anchorMin = new Vector2(0f, 0f);
            summary.rectTransform.anchorMax = new Vector2(1f, 0f);
            summary.rectTransform.pivot = new Vector2(0.5f, 0f);
            summary.rectTransform.anchoredPosition = new Vector2(0f, 76f);
            summary.rectTransform.sizeDelta = new Vector2(-24f, 40f);
            summary.text =
                $"Spring Seals: <b>{d.SpringSeals}/100</b>  ·  Lucky Tokens: <b>{d.LuckyTokens}</b>  ·  Mai Tree: <b>Day {d.MaiTreeLevel}/30</b>";

            var openBtnRect = EconomyHUD.CreateRect("OpenTetHubBtn", card);
            openBtnRect.anchorMin = openBtnRect.anchorMax = openBtnRect.pivot = new Vector2(0.5f, 0f);
            openBtnRect.anchoredPosition = new Vector2(0f, 18f);
            openBtnRect.sizeDelta = new Vector2(320f, 48f);
            var openBtn = EconomyHUD.AddButton(openBtnRect, ColCrimson);
            openBtn.onClick.AddListener(() =>
            {
                Close();
                Tet2026EventHubUI.Instance?.Open();
            });
            var obTxt = EconomyHUD.CreateText("T", openBtnRect, 15.5f, Color.white, TextAlignmentOptions.Center);
            obTxt.text = "<b>Enter Lunar New Year 2026 -></b>";
            EconomyHUD.Stretch(obTxt.rectTransform);
        }

        private TextMeshProUGUI BuildPageHeader(string title, string subtitle)
        {
            var pill = EconomyHUD.CreateRect("PageTitlePill", contentStage);
            pill.anchorMin = pill.anchorMax = pill.pivot = new Vector2(0.5f, 1f);
            pill.anchoredPosition = new Vector2(-12f, -4f);
            pill.sizeDelta = new Vector2(380f, 42f);
            var pBg = pill.gameObject.AddComponent<Image>();
            pBg.sprite = LumiWorldUITheme.GetCapsuleSprite(42);
            pBg.type = Image.Type.Sliced;
            pBg.color = LumiWorldUITheme.Primary;
            var pTxt = EconomyHUD.CreateText("Txt", pill, 16.5f, Color.white, TextAlignmentOptions.Center);
            pTxt.text = $"<b>{title}</b>";
            EconomyHUD.Stretch(pTxt.rectTransform);

            var sub = EconomyHUD.CreateText("PageSubtitle", contentStage, 12.5f, LumiWorldUITheme.Muted, TextAlignmentOptions.Top);
            sub.rectTransform.anchorMin = new Vector2(0f, 1f);
            sub.rectTransform.anchorMax = new Vector2(1f, 1f);
            sub.rectTransform.pivot = new Vector2(0.5f, 1f);
            sub.rectTransform.anchoredPosition = new Vector2(-12f, -52f);
            sub.rectTransform.sizeDelta = new Vector2(-24f, 22f);
            sub.text = subtitle;
            return sub;
        }

        private static void BuildSmallPill(RectTransform parent, string text, Color bgCol, Color txtCol)
        {
            var r = EconomyHUD.CreateRect("Pill", parent);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0f);
            r.anchoredPosition = new Vector2(0f, 10f);
            r.sizeDelta = new Vector2(118f, 26f);
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = LumiWorldUITheme.GetCapsuleSprite(26);
            img.type = Image.Type.Sliced;
            img.color = bgCol;
            var t = EconomyHUD.CreateText("T", r, 11.5f, txtCol, TextAlignmentOptions.Center);
            t.text = $"<b>{text}</b>";
            EconomyHUD.Stretch(t.rectTransform);
        }
    }
}
