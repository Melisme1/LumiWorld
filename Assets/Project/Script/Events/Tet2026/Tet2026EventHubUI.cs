using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LumiWorld.Acs;
using LumiWorld.Guardians;

namespace LumiWorld.Events.Tet2026
{
    /// <summary>
    /// Tet Holiday 2026 Event Hub UI ("Spring Festival · Summon GOAT"):
    /// - Full-size Mai Vang Tree + GOAT hero artwork (no overlapping card)
    /// - Distinct Jade-Gold Lucky Token icon vs yellow Lumi Coins
    /// - Real-time Event Countdown pill beside Title
    /// - 4 dedicated sub-tabs:
    ///   1) Lucky Envelope 7-Day (diverse rewards + real Epic Auroradon on Day 7)
    ///   2) Tet Quiz & Kitchen (100% English, 10 questions/day, stops on wrong answer with popup -> Hidden Crafting Drawer)
    ///   3) Lumi Animal Chess (Palace Den icons, Difficulty Picker, Random Setup, Win/Lose Popup)
    ///   4) Mai Blossom Tree Care (30 Tiers from Seedling to Grand Bloom, 3 random rewards/tier, 50% Epic Auroradon at Tier 30!)
    /// </summary>
    public sealed class Tet2026EventHubUI : MonoBehaviour
    {
        private static Tet2026EventHubUI instance;
        public static Tet2026EventHubUI Instance => instance;

        private static readonly Color ColTetPanel = new Color(0.98f, 0.95f, 0.89f, 1f);
        private static readonly Color ColTetCrimson = new Color(0.78f, 0.22f, 0.18f, 1f);
        private static readonly Color ColTetGold = new Color(0.86f, 0.58f, 0.16f, 1f);
        private static readonly Color ColTetGreen = new Color(0.32f, 0.56f, 0.34f, 1f);

        private GameObject window;
        private LumiAnimalChessUI chessUI;

        // Sub-tab modal
        private GameObject subTabOverlay;
        private RectTransform subTabTopBar;
        private RectTransform subTabBody;
        private TextMeshProUGUI subTabTitleText;
        private TextMeshProUGUI subTabFeedbackText;
        private GameObject quiz7DayStrip;
        private readonly Image[] quizDayDots = new Image[7];
        private GameObject pickRewardOverlay;
        private RectTransform pickRewardCardsRoot;
        private TextMeshProUGUI pickRewardTitleText;
        private string activeSubTab = string.Empty;
        private bool craftingDrawerOpen;
        private bool isWaterAnimating;
        private string lastQuizPopupMessage = string.Empty;
        private string lastTreeDropSummary = string.Empty;

        private TextMeshProUGUI countdownText;
        private TextMeshProUGUI sealsHeaderText;
        private TextMeshProUGUI luckyTokensHeaderText;
        private Image progressFillImg;
        private readonly Image[] milestoneNodeImgs = new Image[4];
        private TextMeshProUGUI goatStatusPillText;
        private Button summonBtn;
        private TextMeshProUGUI summonBtnText;
        private TextMeshProUGUI lixiCardBtnText;
        private TextMeshProUGUI quizCardBtnText;
        private bool shownActive;
        private TextMeshProUGUI chessCardBtnText;
        private TextMeshProUGUI maiTreeCardBtnText;
        private TextMeshProUGUI toastText;

        private float nextLiveStatusRefresh;

        public bool IsOpen => window != null && window.activeSelf;

        private void Awake()
        {
            instance = this;
        }

        private void Start()
        {
            // Entry button now lives inside the unified circular Event button (EventCenterUI -> Tet Holiday 2026 tab)
            Tet2026EventState.Changed += RefreshUI;
            if (IslandGuardianManager.HasInstance)
                IslandGuardianManager.Instance.StateChanged += RefreshUI;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            Tet2026EventState.Changed -= RefreshUI;
            if (IslandGuardianManager.HasInstance)
                IslandGuardianManager.Instance.StateChanged -= RefreshUI;
            if (window != null) EconomyHUD.UnregisterWindow(window);
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (Time.unscaledTime >= nextLiveStatusRefresh)
            {
                nextLiveStatusRefresh = Time.unscaledTime + 1.0f;
                RefreshLiveTimers();
            }
        }

        private static void StretchPad(RectTransform rect, float pad)
        {
            EconomyHUD.Stretch(rect);
            rect.offsetMin = new Vector2(pad, pad);
            rect.offsetMax = new Vector2(-pad, -pad);
        }

        public void Open()
        {
            if (window == null) BuildWindow();
            Tet2026EventState.BeginEvent();
            if (IslandGuardianManager.Instance != null)
            {
                IslandGuardianManager.Instance.StateChanged -= RefreshUI;
                IslandGuardianManager.Instance.StateChanged += RefreshUI;
            }
            window.SetActive(true);
            window.transform.SetAsLastSibling();
            CloseSubTab();
            RefreshUI();
            GameAudioManager.Instance?.PlayClick();
        }

        public void Close()
        {
            CloseSubTab();
            if (window != null) window.SetActive(false);
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        private void BuildHudEntryButton()
        {
            var btnRect = EconomyHUD.CreateRect("Btn_Tet2026Event", transform);
            btnRect.anchorMin = btnRect.anchorMax = btnRect.pivot = new Vector2(1f, 1f);
            btnRect.anchoredPosition = new Vector2(-20f, -72f);
            btnRect.sizeDelta = new Vector2(146f, 40f);

            var btn = EconomyHUD.AddButton(btnRect, ColTetCrimson);
            if (btn != null && btn.targetGraphic is Image bg)
            {
                bg.sprite = LumiWorldUITheme.GetCapsuleSprite(40);
                bg.type = Image.Type.Sliced;
            }
            btn.onClick.AddListener(Toggle);
            LumiWorldUITheme.AddSoftElevation(btnRect.gameObject, 3f, 0.20f);

            var goatSprite = Resources.Load<Sprite>("Guardians/Goat_Portrait");
            if (goatSprite != null)
                EconomyHUD.CreateIcon("GoatIcon", btnRect, goatSprite, 28f, 8f);

            var label = EconomyHUD.CreateText("Label", btnRect, 14f, new Color(1f, 0.95f, 0.78f, 1f), TextAlignmentOptions.Center);
            label.text = "<b>Tet 2026</b>";
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(34f, 0f);
            label.rectTransform.offsetMax = new Vector2(-8f, 0f);
        }

        private void BuildWindow()
        {
            window = new GameObject("Tet2026EventHubWindow", typeof(RectTransform));
            window.transform.SetParent(transform, false);
            var root = (RectTransform)window.transform;
            EconomyHUD.Stretch(root);

            var backdrop = window.AddComponent<Image>();
            backdrop.color = new Color(0.05f, 0.06f, 0.09f, 0.62f);

            var panel = EconomyHUD.CreateRect("Panel", root);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(930f, 594f);
            var panelImg = panel.gameObject.AddComponent<Image>();
            panelImg.sprite = EconomyHUD.RoundedSprite;
            panelImg.type = Image.Type.Sliced;
            panelImg.color = ColTetPanel;
            LumiWorldUITheme.AddSoftElevation(panel.gameObject, 8f, 0.26f);

            var topStrip = EconomyHUD.CreateRect("FestiveTopStrip", panel);
            topStrip.anchorMin = new Vector2(0f, 1f);
            topStrip.anchorMax = new Vector2(1f, 1f);
            topStrip.pivot = new Vector2(0.5f, 1f);
            topStrip.sizeDelta = new Vector2(0f, 6f);
            var stripImg = topStrip.gameObject.AddComponent<Image>();
            stripImg.color = ColTetCrimson;
            stripImg.raycastTarget = false;

            // Header Bar
            var header = EconomyHUD.CreateRect("Header", panel);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = new Vector2(0f, -16f);
            header.sizeDelta = new Vector2(-44f, 44f);

            var titlePill = EconomyHUD.CreateRect("TitlePill", header);
            titlePill.anchorMin = titlePill.anchorMax = titlePill.pivot = new Vector2(0f, 0.5f);
            titlePill.sizeDelta = new Vector2(276f, 40f);
            var titleBg = titlePill.gameObject.AddComponent<Image>();
            titleBg.sprite = LumiWorldUITheme.GetCapsuleSprite(40);
            titleBg.type = Image.Type.Sliced;
            titleBg.color = LumiWorldUITheme.Primary;
            var titleTxt = EconomyHUD.CreateText("Txt", titlePill, 15f, new Color(1f, 0.96f, 0.85f, 1f), TextAlignmentOptions.Center);
            titleTxt.text = "<b>Lunar New Year 2026 · Spring Festival</b>";
            EconomyHUD.Stretch(titleTxt.rectTransform);

            // Real-Time Event Countdown Pill
            var timePill = EconomyHUD.CreateRect("CountdownPill", header);
            timePill.anchorMin = timePill.anchorMax = timePill.pivot = new Vector2(0f, 0.5f);
            timePill.anchoredPosition = new Vector2(282f, 0f);
            timePill.sizeDelta = new Vector2(150f, 34f);
            var timeBg = timePill.gameObject.AddComponent<Image>();
            timeBg.sprite = LumiWorldUITheme.GetCapsuleSprite(34);
            timeBg.type = Image.Type.Sliced;
            timeBg.color = new Color(0.24f, 0.22f, 0.20f, 1f);
            countdownText = EconomyHUD.CreateText("Txt", timePill, 12.5f, new Color(1f, 0.90f, 0.62f, 1f), TextAlignmentOptions.Center);
            EconomyHUD.Stretch(countdownText.rectTransform);

            // Spring Seals Pill
            var sealSpr = Resources.Load<Sprite>("Events/Tet2026/Tet_Icon_SpringSeal");
            var luckySpr = Resources.Load<Sprite>("Events/Tet2026/Tet_Icon_LuckyToken");

            var sealsPill = EconomyHUD.CreateRect("SealsPill", header);
            sealsPill.anchorMin = sealsPill.anchorMax = sealsPill.pivot = new Vector2(1f, 0.5f);
            sealsPill.anchoredPosition = new Vector2(-216f, 0f);
            sealsPill.sizeDelta = new Vector2(156f, 36f);
            var sealsBg = sealsPill.gameObject.AddComponent<Image>();
            sealsBg.sprite = LumiWorldUITheme.GetCapsuleSprite(36);
            sealsBg.type = Image.Type.Sliced;
            sealsBg.color = Color.white;
            if (sealSpr != null) EconomyHUD.CreateIcon("SealIcon", sealsPill, sealSpr, 24f, 7f);
            sealsHeaderText = EconomyHUD.CreateText("Txt", sealsPill, 13.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            sealsHeaderText.rectTransform.anchorMin = Vector2.zero;
            sealsHeaderText.rectTransform.anchorMax = Vector2.one;
            sealsHeaderText.rectTransform.offsetMin = new Vector2(32f, 0f);
            sealsHeaderText.rectTransform.offsetMax = new Vector2(-6f, 0f);

            // Lucky Tokens Pill (DISTINCT Jade-Gold Lucky Token icon — NOT yellow Lumi Coins!)
            var luckyPill = EconomyHUD.CreateRect("LuckyPill", header);
            luckyPill.anchorMin = luckyPill.anchorMax = luckyPill.pivot = new Vector2(1f, 0.5f);
            luckyPill.anchoredPosition = new Vector2(-50f, 0f);
            luckyPill.sizeDelta = new Vector2(156f, 36f);
            var luckyBg = luckyPill.gameObject.AddComponent<Image>();
            luckyBg.sprite = LumiWorldUITheme.GetCapsuleSprite(36);
            luckyBg.type = Image.Type.Sliced;
            luckyBg.color = Color.white;
            EconomyHUD.CreateIcon("LuckyIcon", luckyPill, luckySpr != null ? luckySpr : EconomyHUD.CoinSprite, 24f, 7f);
            luckyTokensHeaderText = EconomyHUD.CreateText("Txt", luckyPill, 13.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            luckyTokensHeaderText.rectTransform.anchorMin = Vector2.zero;
            luckyTokensHeaderText.rectTransform.anchorMax = Vector2.one;
            luckyTokensHeaderText.rectTransform.offsetMin = new Vector2(32f, 0f);
            luckyTokensHeaderText.rectTransform.offsetMax = new Vector2(-6f, 0f);

            var closeRect = EconomyHUD.CreateRect("CloseBtn", header);
            closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.sizeDelta = new Vector2(38f, 38f);
            var closeBtn = EconomyHUD.AddButton(closeRect, ColTetCrimson);
            closeBtn.onClick.AddListener(Close);
            var closeTxt = EconomyHUD.CreateText("X", closeRect, 18f, Color.white, TextAlignmentOptions.Center);
            closeTxt.text = "X";
            EconomyHUD.Stretch(closeTxt.rectTransform);

            // =================================================================
            // LEFT HERO PANEL: FULL-SIZE Mai Tree + GOAT Art (no floating card!)
            // =================================================================
            var heroCard = EconomyHUD.CreateRect("HeroShowcase", panel);
            heroCard.anchorMin = heroCard.anchorMax = heroCard.pivot = new Vector2(0f, 0.5f);
            heroCard.anchoredPosition = new Vector2(24f, -24f);
            heroCard.sizeDelta = new Vector2(430f, 480f);
            var heroBg = heroCard.gameObject.AddComponent<Image>();
            heroBg.sprite = EconomyHUD.RoundedSprite;
            heroBg.type = Image.Type.Sliced;
            heroBg.color = new Color(1f, 0.97f, 0.89f, 1f);
            LumiWorldUITheme.AddSoftElevation(heroCard.gameObject, 4f, 0.14f);

            // Full-size large Mai Tree + Goat Hero illustration!
            var maiSprite = Resources.Load<Sprite>("Events/Tet2026/Tet_MaiTree_Hero");
            if (maiSprite != null)
            {
                var maiRect = EconomyHUD.CreateRect("MaiTreeHero", heroCard);
                maiRect.anchorMin = new Vector2(0.02f, 0.34f);
                maiRect.anchorMax = new Vector2(0.98f, 0.96f);
                maiRect.offsetMin = maiRect.offsetMax = Vector2.zero;
                var maiImg = maiRect.gameObject.AddComponent<Image>();
                maiImg.sprite = maiSprite;
                maiImg.preserveAspect = true;
                maiImg.raycastTarget = false;
            }

            // 4-Stage Milestone Progress Bar
            var barBgRect = EconomyHUD.CreateRect("BarBg", heroCard);
            barBgRect.anchorMin = barBgRect.anchorMax = barBgRect.pivot = new Vector2(0.5f, 0f);
            barBgRect.anchoredPosition = new Vector2(0f, 134f);
            barBgRect.sizeDelta = new Vector2(364f, 14f);
            var barBgImg = barBgRect.gameObject.AddComponent<Image>();
            barBgImg.sprite = LumiWorldUITheme.GetCapsuleSprite(14);
            barBgImg.type = Image.Type.Sliced;
            barBgImg.color = new Color(0.87f, 0.81f, 0.70f, 1f);

            var barFillRect = EconomyHUD.CreateRect("BarFill", barBgRect);
            EconomyHUD.Stretch(barFillRect);
            progressFillImg = barFillRect.gameObject.AddComponent<Image>();
            progressFillImg.sprite = LumiWorldUITheme.GetCapsuleSprite(14);
            progressFillImg.type = Image.Type.Filled;
            progressFillImg.fillMethod = Image.FillMethod.Horizontal;
            progressFillImg.color = ColTetCrimson;

            string[] stageNames = { "25\nBud", "50\nBloom", "75\nRadiant", "100\nGOAT" };
            float[] nodeFrac = { 0.25f, 0.50f, 0.75f, 1.0f };
            for (int i = 0; i < 4; i++)
            {
                float nx = -182f + 364f * nodeFrac[i];
                var node = EconomyHUD.CreateRect($"Node_{i}", heroCard);
                node.anchorMin = node.anchorMax = node.pivot = new Vector2(0.5f, 0f);
                node.anchoredPosition = new Vector2(nx, 128f);
                node.sizeDelta = new Vector2(26f, 26f);
                var nImg = node.gameObject.AddComponent<Image>();
                nImg.sprite = EconomyHUD.CircleSprite;
                nImg.color = ColTetGold;
                milestoneNodeImgs[i] = nImg;

                var nIcon = EconomyHUD.CreateRect("Icon", node);
                StretchPad(nIcon, 4f);
                var niImg = nIcon.gameObject.AddComponent<Image>();
                niImg.sprite = i == 3 ? Resources.Load<Sprite>("Guardians/Goat_Portrait") : sealSpr;
                niImg.preserveAspect = true;

                var nLbl = EconomyHUD.CreateText("Lbl", heroCard, 10.5f, LumiWorldUITheme.Muted, TextAlignmentOptions.Center);
                nLbl.rectTransform.anchorMin = nLbl.rectTransform.anchorMax = nLbl.rectTransform.pivot = new Vector2(0.5f, 0f);
                nLbl.rectTransform.anchoredPosition = new Vector2(nx, 96f);
                nLbl.rectTransform.sizeDelta = new Vector2(64f, 28f);
                nLbl.text = i == 3 ? $"<b>{stageNames[i]}</b>" : stageNames[i];
            }

            var summonRect = EconomyHUD.CreateRect("SummonBtn", heroCard);
            summonRect.anchorMin = summonRect.anchorMax = summonRect.pivot = new Vector2(0.5f, 0f);
            summonRect.anchoredPosition = new Vector2(0f, 18f);
            summonRect.sizeDelta = new Vector2(384f, 46f);
            summonBtn = EconomyHUD.AddButton(summonRect, ColTetGold);
            summonBtn.onClick.AddListener(OnSummonOrDeployClicked);
            summonBtnText = EconomyHUD.CreateText("Txt", summonRect, 15f, Color.white, TextAlignmentOptions.Center);
            EconomyHUD.Stretch(summonBtnText.rectTransform);

            // =================================================================
            // RIGHT 2x2 ACTIVITY CARDS (Card 4 is now 30-Tier Mai Blossom Tree!)
            // =================================================================
            var grid = EconomyHUD.CreateRect("ActivityGrid", panel);
            grid.anchorMin = grid.anchorMax = grid.pivot = new Vector2(1f, 0.5f);
            grid.anchoredPosition = new Vector2(-24f, -24f);
            grid.sizeDelta = new Vector2(436f, 480f);

            BuildCleanTetCard(
                grid, "Card_LiXi", new Vector2(0f, 1f), Vector2.zero,
                "Lucky Envelope 7-Day",
                Resources.Load<Sprite>("Events/Tet2026/Tet_Icon_LiXi"),
                false, ColTetGreen, out lixiCardBtnText, () => OpenSubTab("lixi"));

            BuildCleanTetCard(
                grid, "Card_BanhChung", new Vector2(1f, 1f), Vector2.zero,
                "Spring Quiz & Kitchen",
                Resources.Load<Sprite>("Events/Tet2026/Tet_Icon_BanhChung"),
                false, ColTetGreen, out quizCardBtnText, () => { craftingDrawerOpen = false; lastQuizPopupMessage = ""; OpenSubTab("banhchung"); });

            BuildCleanTetCard(
                grid, "Card_Chess", new Vector2(0f, 0f), Vector2.zero,
                "Lumi Animal Chess",
                Resources.Load<Sprite>("Events/Tet2026/Tet_Icon_ChessBadge"),
                true, ColTetGreen, out chessCardBtnText, OnPlayChessClicked);

            BuildCleanTetCard(
                grid, "Card_MaiTree", new Vector2(1f, 0f), Vector2.zero,
                "Mai Blossom Tree",
                Resources.Load<Sprite>("Events/Tet2026/Tet_Icon_FlowerMarket"),
                false, ColTetGreen, out maiTreeCardBtnText, () => { lastTreeDropSummary = ""; OpenSubTab("maitree"); });

            toastText = EconomyHUD.CreateText("Toast", panel, 12.5f, new Color(0.18f, 0.50f, 0.24f, 1f), TextAlignmentOptions.Center);
            toastText.rectTransform.anchorMin = new Vector2(0f, 0f);
            toastText.rectTransform.anchorMax = new Vector2(1f, 0f);
            toastText.rectTransform.pivot = new Vector2(0.5f, 0f);
            toastText.rectTransform.anchoredPosition = new Vector2(0f, 6f);
            toastText.rectTransform.sizeDelta = new Vector2(-40f, 20f);
            toastText.text = "";

            BuildSubTabModal(root);

            EconomyHUD.RegisterWindow(window, Close);
            window.SetActive(false);
        }

        private static void BuildCleanTetCard(
            RectTransform parent, string name, Vector2 corner, Vector2 offset,
            string title, Sprite artSprite, bool highlightGold, Color btnColor,
            out TextMeshProUGUI buttonLabel, UnityEngine.Events.UnityAction onClick)
        {
            var card = EconomyHUD.CreateRect(name, parent);
            card.anchorMin = card.anchorMax = card.pivot = corner;
            card.anchoredPosition = offset;
            card.sizeDelta = new Vector2(210f, 232f);

            var bg = card.gameObject.AddComponent<Image>();
            bg.sprite = EconomyHUD.RoundedSprite;
            bg.type = Image.Type.Sliced;
            bg.color = highlightGold ? new Color(1f, 0.99f, 0.93f, 1f) : Color.white;
            LumiWorldUITheme.AddSoftElevation(card.gameObject, 4f, 0.14f);

            if (highlightGold)
            {
                var rim = EconomyHUD.CreateRect("GoldRim", card);
                EconomyHUD.Stretch(rim);
                var rimImg = rim.gameObject.AddComponent<Image>();
                rimImg.sprite = CardRarityFrameUtility.GetRarityFrameSprite(CardRarity.Legend);
                rimImg.raycastTarget = false;
            }

            var t = EconomyHUD.CreateText("Title", card, 14.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Top);
            t.rectTransform.anchorMin = new Vector2(0f, 1f);
            t.rectTransform.anchorMax = new Vector2(1f, 1f);
            t.rectTransform.pivot = new Vector2(0.5f, 1f);
            t.rectTransform.anchoredPosition = new Vector2(0f, -14f);
            t.rectTransform.sizeDelta = new Vector2(-14f, 26f);
            t.text = $"<b>{title}</b>";

            var iconRect = EconomyHUD.CreateRect("ArtIcon", card);
            iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = new Vector2(0f, 4f);
            iconRect.sizeDelta = new Vector2(118f, 104f);
            var iconImg = iconRect.gameObject.AddComponent<Image>();
            iconImg.sprite = artSprite != null ? artSprite : EconomyHUD.CoinSprite;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            var btnRect = EconomyHUD.CreateRect("Btn", card);
            btnRect.anchorMin = btnRect.anchorMax = btnRect.pivot = new Vector2(0.5f, 0f);
            btnRect.anchoredPosition = new Vector2(0f, 14f);
            btnRect.sizeDelta = new Vector2(180f, 38f);
            var btn = EconomyHUD.AddButton(btnRect, btnColor);
            if (btn != null && btn.targetGraphic is Image bImg)
            {
                bImg.sprite = LumiWorldUITheme.GetCapsuleSprite(38);
                bImg.type = Image.Type.Sliced;
            }
            btn.onClick.AddListener(onClick);
            buttonLabel = EconomyHUD.CreateText("Txt", btnRect, 14f, Color.white, TextAlignmentOptions.Center);
            EconomyHUD.Stretch(buttonLabel.rectTransform);
        }

        // =================================================================
        // DEDICATED SUB-TAB MODAL (Li Xi 7-Day / English Quiz+Craft / 30-Tier Mai Tree)
        // =================================================================
        private void BuildSubTabModal(RectTransform root)
        {
            subTabOverlay = new GameObject("TetSubTabModal", typeof(RectTransform));
            subTabOverlay.transform.SetParent(root, false);
            EconomyHUD.Stretch((RectTransform)subTabOverlay.transform);
            var bg = subTabOverlay.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.05f, 0.08f, 0.60f);

            var modal = EconomyHUD.CreateRect("Modal", (RectTransform)subTabOverlay.transform);
            modal.anchorMin = modal.anchorMax = modal.pivot = new Vector2(0.5f, 0.5f);
            modal.sizeDelta = new Vector2(730f, 480f);
            var mImg = modal.gameObject.AddComponent<Image>();
            mImg.sprite = EconomyHUD.RoundedSprite;
            mImg.type = Image.Type.Sliced;
            mImg.color = ColTetPanel;
            LumiWorldUITheme.AddSoftElevation(modal.gameObject, 8f, 0.25f);

            subTabTopBar = EconomyHUD.CreateRect("TopBar", modal);
            subTabTopBar.anchorMin = new Vector2(0f, 1f);
            subTabTopBar.anchorMax = new Vector2(1f, 1f);
            subTabTopBar.pivot = new Vector2(0.5f, 1f);
            subTabTopBar.anchoredPosition = new Vector2(0f, -14f);
            subTabTopBar.sizeDelta = new Vector2(-28f, 42f);

            var tPill = EconomyHUD.CreateRect("Pill", subTabTopBar);
            tPill.anchorMin = tPill.anchorMax = tPill.pivot = new Vector2(0f, 0.5f);
            tPill.sizeDelta = new Vector2(280f, 38f);
            var tBg = tPill.gameObject.AddComponent<Image>();
            tBg.sprite = LumiWorldUITheme.GetCapsuleSprite(38);
            tBg.type = Image.Type.Sliced;
            tBg.color = ColTetCrimson;
            subTabTitleText = EconomyHUD.CreateText("Txt", tPill, 15f, Color.white, TextAlignmentOptions.Center);
            EconomyHUD.Stretch(subTabTitleText.rectTransform);

            // 7-Day Quiz Progress Milestone Strip right beside the Quiz title pill!
            var qStripRect = EconomyHUD.CreateRect("Quiz7DayStrip", subTabTopBar);
            qStripRect.anchorMin = qStripRect.anchorMax = qStripRect.pivot = new Vector2(0f, 0.5f);
            qStripRect.anchoredPosition = new Vector2(292f, 0f);
            qStripRect.sizeDelta = new Vector2(340f, 34f);
            quiz7DayStrip = qStripRect.gameObject;
            var qStripBg = quiz7DayStrip.AddComponent<Image>();
            qStripBg.sprite = LumiWorldUITheme.GetCapsuleSprite(34);
            qStripBg.type = Image.Type.Sliced;
            qStripBg.color = new Color(0.93f, 0.89f, 0.80f, 1f);
            for (int dIdx = 0; dIdx < 7; dIdx++)
            {
                var dot = EconomyHUD.CreateRect($"D{dIdx + 1}", qStripRect);
                dot.anchorMin = dot.anchorMax = dot.pivot = new Vector2(0f, 0.5f);
                dot.anchoredPosition = new Vector2(14f + dIdx * 46f, 0f);
                dot.sizeDelta = new Vector2(34f, 24f);
                var dImg = dot.gameObject.AddComponent<Image>();
                dImg.sprite = LumiWorldUITheme.GetCapsuleSprite(24);
                dImg.type = Image.Type.Sliced;
                dImg.color = LumiWorldUITheme.Disabled;
                quizDayDots[dIdx] = dImg;
                var dTxt = EconomyHUD.CreateText("T", dot, 10.5f, Color.white, TextAlignmentOptions.Center);
                dTxt.text = $"<b>D{dIdx + 1}</b>";
                EconomyHUD.Stretch(dTxt.rectTransform);
            }
            quiz7DayStrip.SetActive(false);

            var closeRect = EconomyHUD.CreateRect("Close", subTabTopBar);
            closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.sizeDelta = new Vector2(36f, 36f);
            var closeBtn = EconomyHUD.AddButton(closeRect, LumiWorldUITheme.Primary);
            closeBtn.onClick.AddListener(CloseSubTab);
            var cTxt = EconomyHUD.CreateText("X", closeRect, 17f, Color.white, TextAlignmentOptions.Center);
            cTxt.text = "X";
            EconomyHUD.Stretch(cTxt.rectTransform);

            subTabBody = EconomyHUD.CreateRect("Body", modal);
            subTabBody.anchorMin = Vector2.zero;
            subTabBody.anchorMax = Vector2.one;
            subTabBody.offsetMin = new Vector2(20f, 40f);
            subTabBody.offsetMax = new Vector2(-20f, -66f);

            subTabFeedbackText = EconomyHUD.CreateText("Feedback", modal, 13f, new Color(0.18f, 0.50f, 0.24f, 1f), TextAlignmentOptions.Center);
            subTabFeedbackText.rectTransform.anchorMin = new Vector2(0f, 0f);
            subTabFeedbackText.rectTransform.anchorMax = new Vector2(1f, 0f);
            subTabFeedbackText.rectTransform.pivot = new Vector2(0.5f, 0f);
            subTabFeedbackText.rectTransform.anchoredPosition = new Vector2(0f, 10f);
            subTabFeedbackText.rectTransform.sizeDelta = new Vector2(-32f, 24f);

            // Pick 1 of 3 Mai Tree Rewards Overlay Modal
            pickRewardOverlay = new GameObject("Pick1Of3RewardModal", typeof(RectTransform));
            pickRewardOverlay.transform.SetParent(modal, false);
            EconomyHUD.Stretch((RectTransform)pickRewardOverlay.transform);
            var prBg = pickRewardOverlay.AddComponent<Image>();
            prBg.color = new Color(0.05f, 0.06f, 0.09f, 0.68f);

            var prBox = EconomyHUD.CreateRect("Box", (RectTransform)pickRewardOverlay.transform);
            prBox.anchorMin = prBox.anchorMax = prBox.pivot = new Vector2(0.5f, 0.5f);
            prBox.sizeDelta = new Vector2(610f, 320f);
            var prBoxImg = prBox.gameObject.AddComponent<Image>();
            prBoxImg.sprite = EconomyHUD.RoundedSprite;
            prBoxImg.type = Image.Type.Sliced;
            prBoxImg.color = ColTetPanel;
            LumiWorldUITheme.AddSoftElevation(prBox.gameObject, 8f, 0.28f);

            pickRewardTitleText = EconomyHUD.CreateText("Title", prBox, 18f, LumiWorldUITheme.Text, TextAlignmentOptions.Top);
            pickRewardTitleText.rectTransform.anchorMin = new Vector2(0f, 1f);
            pickRewardTitleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            pickRewardTitleText.rectTransform.pivot = new Vector2(0.5f, 1f);
            pickRewardTitleText.rectTransform.anchoredPosition = new Vector2(0f, -18f);
            pickRewardTitleText.rectTransform.sizeDelta = new Vector2(-24f, 32f);

            pickRewardCardsRoot = EconomyHUD.CreateRect("Choices", prBox);
            pickRewardCardsRoot.anchorMin = Vector2.zero;
            pickRewardCardsRoot.anchorMax = Vector2.one;
            pickRewardCardsRoot.offsetMin = new Vector2(18f, 18f);
            pickRewardCardsRoot.offsetMax = new Vector2(-18f, -58f);

            pickRewardOverlay.SetActive(false);
            subTabOverlay.SetActive(false);
        }

        private void OpenSubTab(string tabId)
        {
            activeSubTab = tabId;
            subTabFeedbackText.text = "";
            subTabOverlay.SetActive(true);
            subTabOverlay.transform.SetAsLastSibling();
            RebuildSubTabContent();
            GameAudioManager.Instance?.PlayClick();
        }

        private void CloseSubTab()
        {
            activeSubTab = string.Empty;
            if (pickRewardOverlay != null) pickRewardOverlay.SetActive(false);
            if (subTabOverlay != null) subTabOverlay.SetActive(false);
        }

        private void RebuildSubTabContent()
        {
            if (subTabBody == null) return;
            EconomyHUD.ClearChildren(subTabBody);
            var d = Tet2026EventState.Data;

            if (!Tet2026EventState.IsEventActive && !(activeSubTab == "maitree" && d.PendingMaiChoices.Count > 0))
            {
                if (quiz7DayStrip != null) quiz7DayStrip.SetActive(false);
                subTabTitleText.text = "<b>Event ended</b>";
                var notice = EconomyHUD.CreateText("EventEnded", subTabBody, 18f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
                EconomyHUD.Stretch(notice.rectTransform);
                notice.text = Tet2026EventState.EventEndedMessage;
                return;
            }

            if (quiz7DayStrip != null)
            {
                bool showQuizDays = activeSubTab == "banhchung" && !craftingDrawerOpen;
                quiz7DayStrip.SetActive(showQuizDays);
                if (showQuizDays)
                {
                    for (int i = 0; i < 7; i++)
                    {
                        if (quizDayDots[i] == null) continue;
                        bool done = i < d.QuizCompletedDays;
                        bool cur = i == d.QuizCompletedDays;
                        quizDayDots[i].color = done ? ColTetGreen : (cur ? ColTetGold : LumiWorldUITheme.Disabled);
                    }
                }
            }
            Sprite sealSpr = Resources.Load<Sprite>("Events/Tet2026/Tet_Icon_SpringSeal");
            Sprite luckySpr = Resources.Load<Sprite>("Events/Tet2026/Tet_Icon_LuckyToken");
            // Genuine Epic Creature (rarity: 1 in Assets/Data/Cards/Creature/Auroradon.asset!)
            Sprite epicCreatureSpr = Resources.Load<Sprite>("UI/Production/Creatures/Portraits/Auroradon")
                                     ?? Resources.Load<Sprite>("UI/Production/Creatures/Portraits/Cresselune");

            if (activeSubTab == "lixi")
            {
                subTabTitleText.text = "<b>Lucky Envelope 7-Day</b>";

                Sprite[] daySprites =
                {
                    null,
                    EconomyHUD.CoinSprite,
                    Resources.Load<Sprite>("UI/Production/Creatures/Portraits/Spriglide"),
                    EconomyHUD.CoinSprite,
                    luckySpr,
                    Resources.Load<Sprite>("Events/Tet2026/Tet_Icon_BanhChung"),
                    Resources.Load<Sprite>("UI/Production/Creatures/Portraits/Heathorn"),
                    epicCreatureSpr
                };
                string[] dayLabels =
                {
                    "",
                    "300 Coins + Leaf",
                    "Spriglide +5 Seals",
                    "400 Coins +5 Seals",
                    "120 Lucky +5 Seals",
                    "Cake Pack +2 Tickets",
                    "Heathorn +5 Seals",
                    "<b>Epic Auroradon +15 Seals!</b>"
                };

                for (int day = 1; day <= 7; day++)
                {
                    int col = (day - 1) % 4;
                    int row = (day - 1) / 4;
                    var tile = EconomyHUD.CreateRect($"Day_{day}", subTabBody);
                    tile.anchorMin = tile.anchorMax = tile.pivot = new Vector2(0f, 1f);
                    tile.anchoredPosition = new Vector2(col * 170f + 6f, -row * 150f - 4f);
                    tile.sizeDelta = new Vector2(day == 7 ? 330f : 160f, 138f);

                    bool claimed = day <= d.ClaimedLiXiDays;
                    bool isToday = day == d.ClaimedLiXiDays + 1 && Tet2026EventState.CanClaimLiXiToday();
                    var bg = tile.gameObject.AddComponent<Image>();
                    bg.sprite = EconomyHUD.RoundedSprite;
                    bg.type = Image.Type.Sliced;
                    bg.color = isToday ? new Color(1f, 0.95f, 0.80f, 1f) : (claimed ? new Color(0.90f, 0.95f, 0.88f, 1f) : Color.white);

                    var lbl = EconomyHUD.CreateText("Day", tile, 12.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Top);
                    lbl.rectTransform.anchorMin = new Vector2(0f, 1f);
                    lbl.rectTransform.anchorMax = new Vector2(1f, 1f);
                    lbl.rectTransform.pivot = new Vector2(0.5f, 1f);
                    lbl.rectTransform.anchoredPosition = new Vector2(0f, -6f);
                    lbl.rectTransform.sizeDelta = new Vector2(0f, 20f);
                    lbl.text = claimed ? $"<b>Day {day} (Claimed)</b>" : (isToday ? $"<color=#C62828><b>Day {day} · TODAY</b></color>" : $"<b>Day {day}</b>");

                    if (day == 7)
                    {
                        BuildMiniEpicCard(tile, new Vector2(-46f, 2f), 56f, 74f, epicCreatureSpr);
                        var sIc = EconomyHUD.CreateRect("SealIcon", tile);
                        sIc.anchorMin = sIc.anchorMax = sIc.pivot = new Vector2(0.5f, 0.5f);
                        sIc.anchoredPosition = new Vector2(46f, 2f);
                        sIc.sizeDelta = new Vector2(64f, 64f);
                        var sImg = sIc.gameObject.AddComponent<Image>();
                        sImg.sprite = sealSpr;
                        sImg.preserveAspect = true;
                    }
                    else
                    {
                        var ic = EconomyHUD.CreateRect("Icon", tile);
                        ic.anchorMin = ic.anchorMax = ic.pivot = new Vector2(0.5f, 0.5f);
                        ic.anchoredPosition = new Vector2(0f, 2f);
                        ic.sizeDelta = new Vector2(66f, 66f);
                        var icImg = ic.gameObject.AddComponent<Image>();
                        icImg.sprite = daySprites[day] != null ? daySprites[day] : EconomyHUD.CoinSprite;
                        icImg.preserveAspect = true;
                    }

                    var rew = EconomyHUD.CreateText("Rew", tile, 11.5f, LumiWorldUITheme.Muted, TextAlignmentOptions.Bottom);
                    rew.rectTransform.anchorMin = Vector2.zero;
                    rew.rectTransform.anchorMax = Vector2.one;
                    rew.rectTransform.offsetMin = new Vector2(4f, 6f);
                    rew.rectTransform.offsetMax = new Vector2(-4f, -96f);
                    rew.text = dayLabels[day];
                }

                var cBtnRect = EconomyHUD.CreateRect("ClaimBtn", subTabBody);
                cBtnRect.anchorMin = cBtnRect.anchorMax = cBtnRect.pivot = new Vector2(0.5f, 0f);
                cBtnRect.anchoredPosition = new Vector2(0f, 4f);
                cBtnRect.sizeDelta = new Vector2(280f, 42f);
                bool canClaimNow = Tet2026EventState.CanClaimLiXiToday();
                var cBtn = EconomyHUD.AddButton(cBtnRect, canClaimNow ? ColTetCrimson : LumiWorldUITheme.Disabled);
                cBtn.interactable = canClaimNow;
                cBtn.onClick.AddListener(() =>
                {
                    if (Tet2026EventState.TryClaimLiXiToday(out string msg)) GameAudioManager.Instance?.PlaySuccessReward();
                    subTabFeedbackText.text = msg;
                    RefreshUI();
                    RebuildSubTabContent();
                });
                var cTxt = EconomyHUD.CreateText("Txt", cBtnRect, 14.5f, Color.white, TextAlignmentOptions.Center);
                cTxt.text = canClaimNow
                    ? $"<b>Claim Day {d.ClaimedLiXiDays + 1}!</b>"
                    : (d.ClaimedLiXiDays >= 7 ? "<b>All 7 Days Claimed</b>" : !Tet2026EventState.IsEventActive ? "<b>Event ended</b>" : "<b>Claimed Today (Locked)</b>");
                EconomyHUD.Stretch(cTxt.rectTransform);
            }
            else if (activeSubTab == "banhchung")
            {
                // =========================================================
                // 100% ENGLISH DAILY QUIZ (10/DAY, STOPS ON WRONG!) + HIDDEN CRAFTING
                // =========================================================
                subTabTitleText.text = craftingDrawerOpen ? "<b>Spring Cake Crafting</b>" : $"<b>Spring Trivia Quiz ({d.DailyQuizAsked}/{Tet2026EventState.DailyQuizLimit})</b>";

                var toggleRect = EconomyHUD.CreateRect("ToggleCraftBtn", subTabBody);
                toggleRect.anchorMin = toggleRect.anchorMax = toggleRect.pivot = new Vector2(1f, 1f);
                toggleRect.anchoredPosition = Vector2.zero;
                toggleRect.sizeDelta = new Vector2(246f, 34f);
                var toggleBtn = EconomyHUD.AddButton(toggleRect, craftingDrawerOpen ? LumiWorldUITheme.Primary : ColTetGold);
                toggleBtn.onClick.AddListener(() =>
                {
                    craftingDrawerOpen = !craftingDrawerOpen;
                    GameAudioManager.Instance?.PlayClick();
                    RebuildSubTabContent();
                });
                var toggleTxt = EconomyHUD.CreateText("Txt", toggleRect, 13f, Color.white, TextAlignmentOptions.Center);
                toggleTxt.text = craftingDrawerOpen
                    ? "<b>< Back to Daily Quiz</b>"
                    : $"<b>Open Crafting (Leaf:{d.DongLeaves} · Rice:{d.StickyRice})</b>";
                EconomyHUD.Stretch(toggleTxt.rectTransform);

                var matPill = EconomyHUD.CreateText("MatInfo", subTabBody, 13f, LumiWorldUITheme.Text, TextAlignmentOptions.Left);
                matPill.rectTransform.anchorMin = matPill.rectTransform.anchorMax = matPill.rectTransform.pivot = new Vector2(0f, 1f);
                matPill.rectTransform.anchoredPosition = new Vector2(4f, -4f);
                matPill.rectTransform.sizeDelta = new Vector2(420f, 28f);
                matPill.text = $"Ingredients: <b>{d.DongLeaves} Dong Leaf</b> · <b>{d.StickyRice} Sticky Rice</b> · Crafted: <b>{d.BanhChungOffered}</b>";

                if (!craftingDrawerOpen)
                {
                    // If Daily Quiz is locked (answered wrong OR completed 10/10) -> show clean Stop Notice Panel!
                    if (d.DailyQuizLocked || d.DailyQuizAsked >= Tet2026EventState.DailyQuizLimit)
                    {
                        var stopCard = EconomyHUD.CreateRect("QuizEndedPanel", subTabBody);
                        stopCard.anchorMin = stopCard.anchorMax = stopCard.pivot = new Vector2(0.5f, 0.5f);
                        stopCard.anchoredPosition = new Vector2(0f, -12f);
                        stopCard.sizeDelta = new Vector2(560f, 250f);
                        var sBg = stopCard.gameObject.AddComponent<Image>();
                        sBg.sprite = EconomyHUD.RoundedSprite;
                        sBg.type = Image.Type.Sliced;
                        sBg.color = Color.white;
                        LumiWorldUITheme.AddSoftElevation(stopCard.gameObject, 4f, 0.14f);

                        var sTitle = EconomyHUD.CreateText("Title", stopCard, 18f, ColTetCrimson, TextAlignmentOptions.Top);
                        sTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
                        sTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
                        sTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
                        sTitle.rectTransform.anchoredPosition = new Vector2(0f, -22f);
                        sTitle.rectTransform.sizeDelta = new Vector2(-28f, 32f);
                        sTitle.text = d.DailyQuizAsked >= Tet2026EventState.DailyQuizLimit && d.DailyQuizCorrect == Tet2026EventState.DailyQuizLimit
                            ? "<color=#2E7D32><b>Daily Quiz Complete (10/10)!</b></color>"
                            : "<b>Today's Quiz Has Ended!</b>";

                        var sBody = EconomyHUD.CreateText("Body", stopCard, 14.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
                        sBody.rectTransform.anchorMin = Vector2.zero;
                        sBody.rectTransform.anchorMax = Vector2.one;
                        sBody.rectTransform.offsetMin = new Vector2(24f, 74f);
                        sBody.rectTransform.offsetMax = new Vector2(-24f, -60f);
                        sBody.text = string.IsNullOrEmpty(lastQuizPopupMessage)
                            ? $"You answered <b>{d.DailyQuizCorrect}/{Tet2026EventState.DailyQuizLimit}</b> correctly today.\nCome back tomorrow for 10 fresh questions, or open Crafting now to use your earned ingredients!"
                            : lastQuizPopupMessage;

                        var goCraftRect = EconomyHUD.CreateRect("GoCraftBtn", stopCard);
                        goCraftRect.anchorMin = goCraftRect.anchorMax = goCraftRect.pivot = new Vector2(0.5f, 0f);
                        goCraftRect.anchoredPosition = new Vector2(0f, 20f);
                        goCraftRect.sizeDelta = new Vector2(260f, 44f);
                        var goCraftBtn = EconomyHUD.AddButton(goCraftRect, ColTetGreen);
                        goCraftBtn.onClick.AddListener(() =>
                        {
                            craftingDrawerOpen = true;
                            GameAudioManager.Instance?.PlayClick();
                            RebuildSubTabContent();
                        });
                        var gcTxt = EconomyHUD.CreateText("Txt", goCraftRect, 15f, Color.white, TextAlignmentOptions.Center);
                        gcTxt.text = "<b>Go to Crafting -></b>";
                        EconomyHUD.Stretch(gcTxt.rectTransform);
                    }
                    else
                    {
                        var q = Tet2026EventState.GetCurrentQuizQuestion();
                        var qCard = EconomyHUD.CreateRect("QuizCard", subTabBody);
                        qCard.anchorMin = new Vector2(0f, 1f);
                        qCard.anchorMax = new Vector2(1f, 1f);
                        qCard.pivot = new Vector2(0.5f, 1f);
                        qCard.anchoredPosition = new Vector2(0f, -44f);
                        qCard.sizeDelta = new Vector2(0f, 94f);
                        var qBg = qCard.gameObject.AddComponent<Image>();
                        qBg.sprite = EconomyHUD.RoundedSprite;
                        qBg.type = Image.Type.Sliced;
                        qBg.color = Color.white;

                        var qTxt = EconomyHUD.CreateText("Question", qCard, 15.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
                        StretchPad(qTxt.rectTransform, 14f);
                        qTxt.text = $"<b>Question {d.DailyQuizAsked + 1}/{Tet2026EventState.DailyQuizLimit}:</b> {q.Question}";

                        for (int i = 0; i < 4; i++)
                        {
                            int optIdx = i;
                            int col = i % 2;
                            int row = i / 2;
                            var optRect = EconomyHUD.CreateRect($"Opt_{i}", subTabBody);
                            optRect.anchorMin = optRect.anchorMax = optRect.pivot = new Vector2(col == 0 ? 0f : 1f, 1f);
                            optRect.anchoredPosition = new Vector2(0f, -154f - row * 72f);
                            optRect.sizeDelta = new Vector2(336f, 58f);
                            var optBtn = EconomyHUD.AddButton(optRect, Color.white);
                            LumiWorldUITheme.AddSoftElevation(optRect.gameObject, 2f, 0.12f);
                            optBtn.onClick.AddListener(() =>
                            {
                                bool ok = Tet2026EventState.SubmitQuizAnswer(optIdx, out bool ended, out string fb);
                                if (ok) GameAudioManager.Instance?.PlaySuccessReward();
                                else GameAudioManager.Instance?.PlayClick();
                                if (ended) lastQuizPopupMessage = fb;
                                subTabFeedbackText.color = ok ? new Color(0.18f, 0.50f, 0.24f, 1f) : ColTetCrimson;
                                subTabFeedbackText.text = ended && Tet2026EventState.IsEventActive ? "" : fb;
                                RefreshUI();
                                RebuildSubTabContent();
                            });
                            var optTxt = EconomyHUD.CreateText("Txt", optRect, 14f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
                            StretchPad(optTxt.rectTransform, 8f);
                            optTxt.text = $"<b>{q.Options[i]}</b>";
                        }

                        var hintTxt = EconomyHUD.CreateText("Hint", subTabBody, 12f, LumiWorldUITheme.Muted, TextAlignmentOptions.Bottom);
                        hintTxt.rectTransform.anchorMin = Vector2.zero;
                        hintTxt.rectTransform.anchorMax = Vector2.one;
                        hintTxt.rectTransform.offsetMin = new Vector2(0f, 4f);
                        hintTxt.rectTransform.offsetMax = new Vector2(0f, -306f);
                        hintTxt.text = "10 questions per day · Careful: a wrong answer ends today's quiz immediately!";
                    }
                }
                else
                {
                    // HIDDEN CRAFTING DRAWER
                    var craftCard = EconomyHUD.CreateRect("CraftCard", subTabBody);
                    craftCard.anchorMin = craftCard.anchorMax = craftCard.pivot = new Vector2(0.5f, 0.5f);
                    craftCard.anchoredPosition = new Vector2(0f, -6f);
                    craftCard.sizeDelta = new Vector2(630f, 228f);
                    var bg = craftCard.gameObject.AddComponent<Image>();
                    bg.sprite = EconomyHUD.RoundedSprite;
                    bg.type = Image.Type.Sliced;
                    bg.color = Color.white;

                    var art = EconomyHUD.CreateRect("Art", craftCard);
                    art.anchorMin = art.anchorMax = art.pivot = new Vector2(0f, 0.5f);
                    art.anchoredPosition = new Vector2(26f, 0f);
                    art.sizeDelta = new Vector2(148f, 140f);
                    var artImg = art.gameObject.AddComponent<Image>();
                    artImg.sprite = Resources.Load<Sprite>("Events/Tet2026/Tet_Icon_BanhChung");
                    artImg.preserveAspect = true;

                    bool hasIslandStock = ResourceInventory.Instance == null || ResourceInventory.Instance.TryFindAnyStock(2, out _, out _);
                    string stockLabel = hasIslandStock ? "<color=#2E7D32>Ready (2+ in Warehouse)</color>" : "<color=#C62828>Need 2 harvested items!</color>";

                    var info = EconomyHUD.CreateText("Info", craftCard, 14.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Left);
                    info.rectTransform.anchorMin = Vector2.zero;
                    info.rectTransform.anchorMax = Vector2.one;
                    info.rectTransform.offsetMin = new Vector2(194f, 16f);
                    info.rectTransform.offsetMax = new Vector2(-18f, -16f);
                    info.text =
                        "<b>Craft Traditional Spring Cake</b>\n\n" +
                        $"• 1 Dong Leaf (Owned: <b>{d.DongLeaves}</b>)\n" +
                        $"• 1 Sticky Rice (Owned: <b>{d.StickyRice}</b>)\n" +
                        $"• 2 Harvested Island Resources: {stockLabel}\n\n" +
                        "Reward: <color=#C62828><b>+12 Spring Seals</b></color> · <b>+90 Lucky Tokens</b>";

                    var craftRect = EconomyHUD.CreateRect("DoCraftBtn", subTabBody);
                    craftRect.anchorMin = craftRect.anchorMax = craftRect.pivot = new Vector2(0.5f, 0f);
                    craftRect.anchoredPosition = new Vector2(0f, 4f);
                    craftRect.sizeDelta = new Vector2(290f, 44f);
                    bool canCraft = Tet2026EventState.IsEventActive;
                    var craftBtn = EconomyHUD.AddButton(craftRect, canCraft ? ColTetGreen : LumiWorldUITheme.Disabled);
                    craftBtn.interactable = canCraft;
                    craftBtn.onClick.AddListener(() =>
                    {
                        bool ok = Tet2026EventState.TryCraftBanhChungFromResources(out string msg);
                        if (ok) GameAudioManager.Instance?.PlaySuccessReward();
                        subTabFeedbackText.color = ok ? new Color(0.18f, 0.50f, 0.24f, 1f) : ColTetCrimson;
                        subTabFeedbackText.text = msg;
                        RefreshUI();
                        RebuildSubTabContent();
                    });
                    var craftTxt = EconomyHUD.CreateText("Txt", craftRect, 15f, Color.white, TextAlignmentOptions.Center);
                    craftTxt.text = canCraft ? "<b>Craft Spring Cake</b>" : "<b>Event ended</b>";
                    EconomyHUD.Stretch(craftTxt.rectTransform);
                }
            }
            else if (activeSubTab == "maitree")
            {
                // =========================================================
                // ANIMATED 30-DAY MAI BLOSSOM TREE (Seed -> Sprout -> Sapling -> Small -> Mature -> 30 Blossoms!)
                // + SAVED 30-DAY PROGRESS BAR + PICK 1 OF 3 REWARDS MODAL!
                // =========================================================
                subTabTitleText.text = $"<b>Mai Blossom Tree · Day {d.MaiTreeLevel}/{Tet2026EventState.MaiTreeMaxLevel}</b>";

                string growthStage = d.MaiTreeLevel == 0 ? "Day 0 · Dormant Seed"
                    : d.MaiTreeLevel == 1 ? "Day 1 · Fresh Green Sprout"
                    : d.MaiTreeLevel <= 4 ? $"Day {d.MaiTreeLevel} · Young Sapling"
                    : d.MaiTreeLevel <= 8 ? $"Day {d.MaiTreeLevel} · Small Mai Tree"
                    : d.MaiTreeLevel <= 12 ? $"Day {d.MaiTreeLevel} · Mature Mai Tree"
                    : d.MaiTreeLevel < 30 ? $"Day {d.MaiTreeLevel} · Blooming ({d.MaiTreeLevel} Blossoms!)"
                    : "Day 30 · Grand 30-Blossom Bloom!";

                // Left Visual Animated Tree Stage Card
                var leftCard = EconomyHUD.CreateRect("TreeStageCard", subTabBody);
                leftCard.anchorMin = leftCard.anchorMax = leftCard.pivot = new Vector2(0f, 0.5f);
                leftCard.anchoredPosition = new Vector2(0f, 4f);
                leftCard.sizeDelta = new Vector2(336f, 344f);
                var lBg = leftCard.gameObject.AddComponent<Image>();
                lBg.sprite = EconomyHUD.RoundedSprite;
                lBg.type = Image.Type.Sliced;
                lBg.color = new Color(1f, 0.98f, 0.90f, 1f);

                // Live Layered Growing Tree Container (animated bounce & water drops on watering!)
                var treeStage = EconomyHUD.CreateRect("AnimatedTreeStage", leftCard);
                treeStage.anchorMin = new Vector2(0.08f, 0.24f);
                treeStage.anchorMax = new Vector2(0.92f, 0.94f);
                treeStage.offsetMin = treeStage.offsetMax = Vector2.zero;
                BuildAnimatedMaiTreeVisual(treeStage, d.MaiTreeLevel);

                var stageLbl = EconomyHUD.CreateText("StageLbl", leftCard, 13.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Bottom);
                stageLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
                stageLbl.rectTransform.anchorMax = new Vector2(1f, 0f);
                stageLbl.rectTransform.pivot = new Vector2(0.5f, 0f);
                stageLbl.rectTransform.anchoredPosition = new Vector2(0f, 52f);
                stageLbl.rectTransform.sizeDelta = new Vector2(-16f, 22f);
                stageLbl.text = $"<b>{growthStage}</b>";

                // Saved 30-Day Progress Strip (30 visual day pips in 2 clean rows of 15!)
                var dayGrid = EconomyHUD.CreateRect("Day30Grid", leftCard);
                dayGrid.anchorMin = dayGrid.anchorMax = dayGrid.pivot = new Vector2(0.5f, 0f);
                dayGrid.anchoredPosition = new Vector2(0f, 10f);
                dayGrid.sizeDelta = new Vector2(304f, 36f);
                for (int day = 1; day <= 30; day++)
                {
                    int col = (day - 1) % 15;
                    int row = (day - 1) / 15;
                    var pip = EconomyHUD.CreateRect($"D{day}", dayGrid);
                    pip.anchorMin = pip.anchorMax = pip.pivot = new Vector2(0f, 1f);
                    pip.anchoredPosition = new Vector2(col * 20.5f + 2f, -row * 18f);
                    pip.sizeDelta = new Vector2(17f, 14f);
                    var pImg = pip.gameObject.AddComponent<Image>();
                    pImg.sprite = EconomyHUD.RoundedSprite;
                    pImg.type = Image.Type.Sliced;
                    pImg.color = day <= d.MaiTreeLevel
                        ? (day == 30 ? ColTetCrimson : ColTetGold)
                        : new Color(0.86f, 0.82f, 0.74f, 1f);
                }

                // Right Panel: Rules + Epic Day 30 Preview + Water Button
                var rightCard = EconomyHUD.CreateRect("TreeInfoCard", subTabBody);
                rightCard.anchorMin = rightCard.anchorMax = rightCard.pivot = new Vector2(1f, 0.5f);
                rightCard.anchoredPosition = new Vector2(0f, 4f);
                rightCard.sizeDelta = new Vector2(336f, 344f);
                var rBg = rightCard.gameObject.AddComponent<Image>();
                rBg.sprite = EconomyHUD.RoundedSprite;
                rBg.type = Image.Type.Sliced;
                rBg.color = Color.white;

                // Distinct Epic Creature for Day 30 (Cresselune — NOT Day 7's Auroradon!)
                Sprite maiEpicSpr = Resources.Load<Sprite>("UI/Production/Creatures/Portraits/Cresselune")
                                    ?? epicCreatureSpr;

                var infoTxt = EconomyHUD.CreateText("Info", rightCard, 13f, LumiWorldUITheme.Text, TextAlignmentOptions.TopLeft);
                infoTxt.rectTransform.anchorMin = new Vector2(0f, 1f);
                infoTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
                infoTxt.rectTransform.pivot = new Vector2(0.5f, 1f);
                infoTxt.rectTransform.anchoredPosition = new Vector2(0f, -14f);
                infoTxt.rectTransform.sizeDelta = new Vector2(-26f, 108f);
                infoTxt.text =
                    "<b>Water Mai Tree · 30 Days</b>\n" +
                    "• Pick 1 of 3 daily rewards\n" +
                    "• <b>Day 30:</b> <color=#7A4EB5><b>Free 1 Epic Creature!</b></color>";

                BuildMiniEpicCard(rightCard, new Vector2(0f, -16f), 76f, 104f, maiEpicSpr);

                var dropBox = EconomyHUD.CreateText("LastDrop", rightCard, 12f, new Color(0.18f, 0.50f, 0.24f, 1f), TextAlignmentOptions.Center);
                dropBox.rectTransform.anchorMin = new Vector2(0f, 0f);
                dropBox.rectTransform.anchorMax = new Vector2(1f, 0f);
                dropBox.rectTransform.pivot = new Vector2(0.5f, 0f);
                dropBox.rectTransform.anchoredPosition = new Vector2(0f, 66f);
                dropBox.rectTransform.sizeDelta = new Vector2(-22f, 40f);
                dropBox.text = string.IsNullOrEmpty(lastTreeDropSummary)
                    ? $"Your Lucky Tokens: <b>{d.LuckyTokens}</b>"
                    : lastTreeDropSummary;

                var waterRect = EconomyHUD.CreateRect("WaterBtn", rightCard);
                waterRect.anchorMin = waterRect.anchorMax = waterRect.pivot = new Vector2(0.5f, 0f);
                waterRect.anchoredPosition = new Vector2(0f, 14f);
                waterRect.sizeDelta = new Vector2(286f, 44f);
                bool isMax = d.MaiTreeLevel >= Tet2026EventState.MaiTreeMaxLevel;
                bool canWaterToday = Tet2026EventState.CanWaterMaiTreeToday();
                bool hasPick = d.PendingMaiChoices.Count > 0; // đã tưới nhưng chưa chọn thưởng
                var waterBtn = EconomyHUD.AddButton(waterRect, (hasPick || (!isMax && canWaterToday)) ? ColTetGreen : LumiWorldUITheme.Disabled);
                waterBtn.interactable = hasPick || (!isMax && canWaterToday);
                waterBtn.onClick.AddListener(() =>
                {
                    if (isWaterAnimating) return;
                    if (Tet2026EventState.Data.PendingMaiChoices.Count > 0)
                    {
                        ShowPick1Of3RewardModal(Tet2026EventState.Data.PendingMaiChoices);
                        return;
                    }
                    if (!Tet2026EventState.TryWaterMaiTreeAndGenerateChoices(out var choices, out string err))
                    {
                        subTabFeedbackText.color = ColTetCrimson;
                        subTabFeedbackText.text = err;
                        return;
                    }
                    StartCoroutine(PlayWaterGrowthThenPickReward(treeStage, choices));
                });
                if (!isMax && canWaterToday && luckySpr != null)
                    EconomyHUD.CreateIcon("CostIcon", waterRect, luckySpr, 22f, 14f);
                var wTxt = EconomyHUD.CreateText("Txt", waterRect, 13.5f, Color.white, TextAlignmentOptions.Center);
                wTxt.text = hasPick ? "<b>Pick Your Reward!</b>" : isMax
                    ? "<b>Day 30 Grand Bloom!</b>"
                    : !Tet2026EventState.IsEventActive ? "<b>Event ended</b>"
                    : (canWaterToday ? $"<b>Water Day {d.MaiTreeLevel + 1} ({Tet2026EventState.MaiTreeWaterCost} Lucky)</b>" : "<b>Watered Today (1/Day)</b>");
                EconomyHUD.Stretch(wTxt.rectTransform);
            }
        }

        private static void BuildAnimatedMaiTreeVisual(RectTransform stage, int level)
        {
            // Warm soil mound / ceramic planter pot at bottom
            var pot = EconomyHUD.CreateRect("Pot", stage);
            pot.anchorMin = pot.anchorMax = pot.pivot = new Vector2(0.5f, 0f);
            pot.anchoredPosition = new Vector2(0f, 4f);
            pot.sizeDelta = new Vector2(126f, 42f);
            var potImg = pot.gameObject.AddComponent<Image>();
            potImg.sprite = EconomyHUD.RoundedSprite;
            potImg.type = Image.Type.Sliced;
            potImg.color = new Color(0.62f, 0.34f, 0.20f, 1f);

            var soil = EconomyHUD.CreateRect("Soil", stage);
            soil.anchorMin = soil.anchorMax = soil.pivot = new Vector2(0.5f, 0f);
            soil.anchoredPosition = new Vector2(0f, 36f);
            soil.sizeDelta = new Vector2(114f, 18f);
            var soilImg = soil.gameObject.AddComponent<Image>();
            soilImg.sprite = EconomyHUD.CircleSprite;
            soilImg.color = new Color(0.36f, 0.24f, 0.14f, 1f);

            if (level == 0)
            {
                // Day 0: Cute Golden Apricot Seed nestled in the soil!
                var seed = EconomyHUD.CreateRect("Seed", stage);
                seed.anchorMin = seed.anchorMax = seed.pivot = new Vector2(0.5f, 0f);
                seed.anchoredPosition = new Vector2(0f, 40f);
                seed.sizeDelta = new Vector2(28f, 34f);
                var sImg = seed.gameObject.AddComponent<Image>();
                sImg.sprite = EconomyHUD.CircleSprite;
                sImg.color = new Color(0.84f, 0.62f, 0.26f, 1f);
                return;
            }

            if (level == 1)
            {
                // Day 1: Fresh Green Sprout with 2 cute leaves!
                var stem = EconomyHUD.CreateRect("Stem", stage);
                stem.anchorMin = stem.anchorMax = stem.pivot = new Vector2(0.5f, 0f);
                stem.anchoredPosition = new Vector2(0f, 42f);
                stem.sizeDelta = new Vector2(8f, 46f);
                stem.gameObject.AddComponent<Image>().color = new Color(0.34f, 0.68f, 0.28f, 1f);

                for (int side = -1; side <= 1; side += 2)
                {
                    var leaf = EconomyHUD.CreateRect($"Leaf_{side}", stage);
                    leaf.anchorMin = leaf.anchorMax = leaf.pivot = new Vector2(0.5f, 0f);
                    leaf.anchoredPosition = new Vector2(side * 18f, 76f);
                    leaf.sizeDelta = new Vector2(30f, 16f);
                    leaf.localRotation = Quaternion.Euler(0f, 0f, -side * 24f);
                    var lImg = leaf.gameObject.AddComponent<Image>();
                    lImg.sprite = EconomyHUD.CircleSprite;
                    lImg.color = new Color(0.42f, 0.78f, 0.32f, 1f);
                }
                return;
            }

            // Days 2..30: Detailed Bonsai Mai Tree Pot + Real 5-Petal Buds, Small Blossoms & Full Blooms!
            Sprite treePotSpr = Resources.Load<Sprite>("Events/Tet2026/Tet_Mai_TreePot");
            Sprite budSpr = Resources.Load<Sprite>("Events/Tet2026/Tet_Mai_Bud");
            Sprite smallSpr = Resources.Load<Sprite>("Events/Tet2026/Tet_Mai_SmallBlossom");
            Sprite fullSpr = Resources.Load<Sprite>("Events/Tet2026/Tet_Mai_FullBlossom");

            if (treePotSpr != null)
            {
                EconomyHUD.ClearChildren(stage);
                var bonsai = EconomyHUD.CreateRect("MaiBonsaiPot", stage);
                bonsai.anchorMin = bonsai.anchorMax = bonsai.pivot = new Vector2(0.5f, 0f);
                bonsai.anchoredPosition = new Vector2(0f, 2f);
                float treeScale = Mathf.Lerp(172f, 232f, Mathf.Clamp01((level - 2) / 14f));
                bonsai.sizeDelta = new Vector2(treeScale, treeScale);
                var bImg = bonsai.gameObject.AddComponent<Image>();
                bImg.sprite = treePotSpr;
                bImg.preserveAspect = true;
                bImg.raycastTarget = false;
            }

            // Place detailed 5-petal Mai buds -> small blossoms -> full golden blossoms along the bonsai canopy!
            int blossomCount = Mathf.Clamp(level, 1, 30);
            float t = Mathf.Clamp01((level - 1) / 29f);
            for (int i = 0; i < blossomCount; i++)
            {
                float ang = i * 2.39996f;
                float rad = Mathf.Sqrt((i + 1) / 30f) * Mathf.Lerp(26f, 82f, t);
                float bx = Mathf.Cos(ang) * rad;
                float by = Mathf.Lerp(108f, 138f, Mathf.Clamp01((level - 2) / 14f)) + Mathf.Sin(ang) * (rad * 0.54f);

                var fl = EconomyHUD.CreateRect($"Blossom_{i}", stage);
                fl.anchorMin = fl.anchorMax = fl.pivot = new Vector2(0.5f, 0f);
                fl.anchoredPosition = new Vector2(bx, by);
                fl.localRotation = Quaternion.Euler(0f, 0f, (i * 37f) % 360f);

                // Progression: early days = Buds (bup), mid days = Small 5-petal, mature/full = Full 5-petal bloom!
                Sprite chosenSpr;
                float fSize;
                if (level <= 4 || i >= blossomCount - 2 && level < 10)
                {
                    chosenSpr = budSpr;
                    fSize = 24f;
                }
                else if (level <= 12 || i % 3 == 0 && level < 24)
                {
                    chosenSpr = smallSpr;
                    fSize = 28f;
                }
                else
                {
                    chosenSpr = fullSpr;
                    fSize = 34f;
                }

                fl.sizeDelta = new Vector2(fSize, fSize);
                var fImg = fl.gameObject.AddComponent<Image>();
                fImg.sprite = chosenSpr != null ? chosenSpr : EconomyHUD.CircleSprite;
                fImg.preserveAspect = true;
                fImg.raycastTarget = false;
                if (chosenSpr == null) fImg.color = new Color(1f, 0.84f, 0.18f, 1f);
            }
        }

        private IEnumerator PlayWaterGrowthThenPickReward(RectTransform treeStage, List<MaiTreeRewardOption> choices)
        {
            isWaterAnimating = true;
            GameAudioManager.Instance?.PlayRainShower();

            // Spawn 5 falling blue water droplets over the tree!
            var drops = new List<RectTransform>();
            for (int i = 0; i < 5; i++)
            {
                var drop = EconomyHUD.CreateRect($"WaterDrop_{i}", treeStage);
                drop.anchorMin = drop.anchorMax = drop.pivot = new Vector2(0.5f, 1f);
                drop.anchoredPosition = new Vector2(-60f + i * 30f, 0f);
                drop.sizeDelta = new Vector2(12f, 16f);
                var dImg = drop.gameObject.AddComponent<Image>();
                dImg.sprite = EconomyHUD.CircleSprite;
                dImg.color = new Color(0.32f, 0.76f, 0.98f, 0.95f);
                drops.Add(drop);
            }

            // Animate droplets falling + tree growth bounce (0.65s)
            float elapsed = 0f;
            const float dur = 0.65f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(elapsed / dur);
                foreach (var dr in drops)
                    if (dr != null) dr.anchoredPosition = new Vector2(dr.anchoredPosition.x, -p * 170f);
                if (treeStage != null)
                {
                    float bounce = 1f + Mathf.Sin(p * Mathf.PI) * 0.16f;
                    treeStage.localScale = new Vector3(bounce, bounce, 1f);
                }
                yield return null;
            }
            if (treeStage != null) treeStage.localScale = Vector3.one;
            foreach (var dr in drops) if (dr != null) Destroy(dr.gameObject);

            isWaterAnimating = false;
            RefreshUI();
            if (!IsOpen || activeSubTab != "maitree") yield break;
            RebuildSubTabContent();
            ShowPick1Of3RewardModal(choices);
        }

        private void ShowPick1Of3RewardModal(List<MaiTreeRewardOption> choices)
        {
            if (pickRewardOverlay == null || choices == null || choices.Count == 0) return;
            EconomyHUD.ClearChildren(pickRewardCardsRoot);
            pickRewardTitleText.text = $"<b>Day {Tet2026EventState.Data.MaiTreeLevel} Bloom! Pick 1 of 3 Rewards:</b>";

            for (int i = 0; i < choices.Count && i < 3; i++)
            {
                var opt = choices[i];
                float xPos = (i - 1) * 190f;
                var card = EconomyHUD.CreateRect($"Choice_{i}", pickRewardCardsRoot);
                card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
                card.anchoredPosition = new Vector2(xPos, 0f);
                card.sizeDelta = new Vector2(174f, 224f);
                var bg = card.gameObject.AddComponent<Image>();
                bg.sprite = EconomyHUD.RoundedSprite;
                bg.type = Image.Type.Sliced;
                bg.color = opt.IsEpicCard ? new Color(0.95f, 0.92f, 1f, 1f) : Color.white;
                LumiWorldUITheme.AddSoftElevation(card.gameObject, 4f, 0.15f);

                if (opt.IsEpicCard)
                {
                    BuildMiniEpicCard(card, new Vector2(0f, 28f), 74f, 98f, Resources.Load<Sprite>(opt.IconResourcePath));
                }
                else
                {
                    var ic = EconomyHUD.CreateRect("Icon", card);
                    ic.anchorMin = ic.anchorMax = ic.pivot = new Vector2(0.5f, 0.5f);
                    ic.anchoredPosition = new Vector2(0f, 28f);
                    ic.sizeDelta = new Vector2(78f, 78f);
                    var img = ic.gameObject.AddComponent<Image>();
                    img.sprite = opt.IsCoin ? EconomyHUD.CoinSprite : Resources.Load<Sprite>(opt.IconResourcePath);
                    img.preserveAspect = true;
                }

                var lbl = EconomyHUD.CreateText("Lbl", card, 13.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
                lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
                lbl.rectTransform.anchorMax = new Vector2(1f, 0f);
                lbl.rectTransform.pivot = new Vector2(0.5f, 0f);
                lbl.rectTransform.anchoredPosition = new Vector2(0f, 52f);
                lbl.rectTransform.sizeDelta = new Vector2(-12f, 40f);
                lbl.text = $"<b>{opt.Title}</b>\n<size=11>{opt.Subtitle}</size>";

                var pickRect = EconomyHUD.CreateRect("PickBtn", card);
                pickRect.anchorMin = pickRect.anchorMax = pickRect.pivot = new Vector2(0.5f, 0f);
                pickRect.anchoredPosition = new Vector2(0f, 10f);
                pickRect.sizeDelta = new Vector2(142f, 36f);
                var btn = EconomyHUD.AddButton(pickRect, opt.IsEpicCard ? ColTetCrimson : ColTetGold);
                btn.onClick.AddListener(() =>
                {
                    string res = Tet2026EventState.ClaimMaiTreeChoice(opt);
                    GameAudioManager.Instance?.PlaySuccessReward();
                    lastTreeDropSummary = res;
                    subTabFeedbackText.color = new Color(0.18f, 0.50f, 0.24f, 1f);
                    subTabFeedbackText.text = res;
                    pickRewardOverlay.SetActive(false);
                    RefreshUI();
                    RebuildSubTabContent();
                });
                var bTxt = EconomyHUD.CreateText("T", pickRect, 14f, Color.white, TextAlignmentOptions.Center);
                bTxt.text = "<b>Pick This</b>";
                EconomyHUD.Stretch(bTxt.rectTransform);
            }

            pickRewardOverlay.SetActive(true);
            pickRewardOverlay.transform.SetAsLastSibling();
        }

        private static void BuildMiniEpicCard(RectTransform parent, Vector2 pos, float w, float h, Sprite portrait)
        {
            var card = EconomyHUD.CreateRect("EpicMiniCard", parent);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = pos;
            card.sizeDelta = new Vector2(w, h);

            var inner = EconomyHUD.CreateRect("Bg", card);
            StretchPad(inner, 4f);
            var innerImg = inner.gameObject.AddComponent<Image>();
            innerImg.sprite = EconomyHUD.RoundedSprite;
            innerImg.type = Image.Type.Sliced;
            innerImg.color = new Color(0.92f, 0.90f, 0.98f, 1f);

            var pRect = EconomyHUD.CreateRect("Portrait", inner);
            StretchPad(pRect, 4f);
            var pImg = pRect.gameObject.AddComponent<Image>();
            pImg.sprite = portrait;
            pImg.preserveAspect = true;

            var frame = EconomyHUD.CreateRect("EpicFrame", card);
            EconomyHUD.Stretch(frame);
            var fImg = frame.gameObject.AddComponent<Image>();
            fImg.sprite = CardRarityFrameUtility.GetRarityFrameSprite(CardRarity.Epic);
            fImg.material = CardRarityFrameUtility.GetRarityShimmerMaterial(CardRarity.Epic);
            fImg.raycastTarget = false;
        }

        private void OnPlayChessClicked()
        {
            // Vé chỉ bị trừ khi ván thật sự bắt đầu (LumiAnimalChessUI)
            string blocked = Tet2026EventState.ChessBlockReason;
            if (blocked != null) { ShowToast(blocked); return; }
            if (chessUI == null)
                chessUI = GetComponent<LumiAnimalChessUI>() ?? gameObject.AddComponent<LumiAnimalChessUI>();
            chessUI.OpenNewMatch();
            RefreshUI();
        }

        private void OnSummonOrDeployClicked()
        {
            if (Tet2026EventState.TrySummonOrDeployGoat(out string msg))
                GameAudioManager.Instance?.PlaySuccessReward();
            ShowToast(msg);
            RefreshUI();
        }

        private void ShowToast(string msg)
        {
            if (toastText != null) toastText.text = msg ?? string.Empty;
        }

        private void RefreshUI()
        {
            if (window == null) return;
            var d = Tet2026EventState.Data;

            if (sealsHeaderText != null)
                sealsHeaderText.text = $"Seals: <b>{d.SpringSeals}/{Tet2026EventState.SealsRequiredForGoat}</b>";
            if (luckyTokensHeaderText != null)
                luckyTokensHeaderText.text = $"Lucky: <b>{d.LuckyTokens:N0}</b>";

            if (progressFillImg != null)
                progressFillImg.fillAmount = Mathf.Clamp01(d.SpringSeals / (float)Tet2026EventState.SealsRequiredForGoat);

            int[] thresholds = { 25, 50, 75, 100 };
            for (int i = 0; i < 4; i++)
            {
                if (milestoneNodeImgs[i] != null)
                    milestoneNodeImgs[i].color = d.SpringSeals >= thresholds[i] ? ColTetGold : new Color(0.78f, 0.74f, 0.66f, 1f);
            }

            bool active = Tet2026EventState.IsEventActive;
            if (shownActive != active && subTabOverlay != null && subTabOverlay.activeSelf)
            {
                subTabFeedbackText.text = "";
                RebuildSubTabContent();
            }
            shownActive = active;
            SetCardButton(lixiCardBtnText, active, Tet2026EventState.CanClaimLiXiToday() ? "Claim" : $"Day {d.ClaimedLiXiDays}/7");
            SetCardButton(quizCardBtnText, active, "Quiz & Craft");
            SetCardButton(chessCardBtnText, active, $"Play · {d.ChessTickets} Tickets");
            // Đã tưới mà chưa chọn thưởng thì vẫn vào nhận được sau khi hết hạn
            bool hasPick = d.PendingMaiChoices.Count > 0;
            SetCardButton(maiTreeCardBtnText, active || hasPick, !active && hasPick ? "Pick Your Reward!" : $"Tier {d.MaiTreeLevel}/{Tet2026EventState.MaiTreeMaxLevel}");

            RefreshLiveTimers();
        }

        private static void SetCardButton(TextMeshProUGUI label, bool enabled, string text)
        {
            if (label == null) return;
            label.text = enabled ? $"<b>{text}</b>" : "<b>Event ended</b>";
            var btn = label.GetComponentInParent<Button>(true);
            if (btn == null) return;
            btn.interactable = enabled;
            if (btn.image != null) btn.image.color = enabled ? ColTetGreen : LumiWorldUITheme.Disabled;
        }

        private void RefreshLiveTimers()
        {
            if (countdownText != null)
            {
                var rem = Tet2026EventState.GetRemainingEventTime();
                countdownText.text = rem > TimeSpan.Zero ? $"<b>{rem.Days}d {rem.Hours:D2}h {rem.Minutes:D2}m {rem.Seconds:D2}s</b>" : "<b>Event ended</b>";
            }
            if (shownActive != Tet2026EventState.IsEventActive) { RefreshUI(); return; } // vừa hết hạn khi đang mở

            var d = Tet2026EventState.Data;
            var mgr = IslandGuardianManager.Instance;
            bool ownsGoat = d.GoatSummoned || (mgr != null && mgr.OwnsGuardian(IslandGuardianManager.GoatGuardianId));
            var sm = mgr != null ? mgr.GetGuardianState(IslandGuardianManager.GoatGuardianId) : null;

            if (summonBtnText != null)
            {
                bool readyToClaim = !ownsGoat && d.SpringSeals >= Tet2026EventState.SealsRequiredForGoat;
                if (summonBtn != null)
                {
                    summonBtn.interactable = readyToClaim;
                    if (summonBtn.image != null)
                        summonBtn.image.color = readyToClaim ? ColTetGold : LumiWorldUITheme.Disabled;
                }
                if (ownsGoat)
                    summonBtnText.text = "<b>GOAT Claimed!</b>";
                else if (readyToClaim)
                    summonBtnText.text = "<b>Claim GOAT!</b>";
                else
                    summonBtnText.text = $"<b>Claim GOAT ({d.SpringSeals}/{Tet2026EventState.SealsRequiredForGoat})</b>";
            }
        }
    }
}
