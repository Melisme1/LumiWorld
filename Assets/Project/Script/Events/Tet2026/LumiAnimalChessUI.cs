using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LumiWorld.Acs;

namespace LumiWorld.Events.Tet2026
{
    /// <summary>
    /// Playable "Lumi Animal Chess" (Tet 2026) with:
    /// - Crisp wooden Chinese-Chess board + Palace shrine icons on AI Den & Your Den
    /// - Distinct Jade-Gold Lucky Token icon in Victory Rewards
    /// - Center Win/Lose Result Modal with reward summary
    /// - Difficulty Picker (Easy / Normal / Hard) on New Match
    /// - Randomized piece starting positions behind the River every match!
    /// </summary>
    public sealed class LumiAnimalChessUI : MonoBehaviour
    {
        private const int Cols = 5;
        private const int Rows = 5;

        private sealed class Piece
        {
            public int Rank; // 1..6
            public bool IsPlayer;
            public int Col;
            public int Row;
        }

        private struct CellView
        {
            public Button Button;
            public Image TileBg;
            public Image ValidMoveDot;
            public RectTransform PieceRingRect;
            public Image PieceRing;
            public Image PiecePortrait;
            public TextMeshProUGUI RankText;
        }

        private static readonly string[] PieceNames = { "King (Den)", "Spriglide\n(1 · Land)", "Reedle\n(2 · River)", "Fernkin\n(3 · Rook)", "Lotelle\n(4 · Knight)", "Heathorn\n(5 · Bishop)", "Goat\n(6 · Queen)" };
        private static readonly string[] PieceBadges = { "K", "1", "2", "3", "4", "5", "6" };
        private static readonly string[] DifficultyNames = { "Easy", "Normal", "Hard" };
        private static readonly string[] PortraitPaths =
        {
            "",
            "UI/Production/Creatures/Portraits/Spriglide",
            "UI/Production/Creatures/Portraits/Reedle",
            "UI/Production/Creatures/Portraits/Fernkin",
            "UI/Production/Creatures/Portraits/Lotelle",
            "UI/Production/Creatures/Portraits/Heathorn",
            "Guardians/Goat_Portrait"
        };

        private static readonly Color ColPanelBg = new Color(0.98f, 0.95f, 0.89f, 1f);
        private static readonly Color ColWoodOuter = new Color(0.45f, 0.27f, 0.14f, 1f);
        private static readonly Color ColWoodGold = new Color(0.84f, 0.65f, 0.34f, 1f);
        private static readonly Color ColGridLine = new Color(0.56f, 0.39f, 0.22f, 1f);
        private static readonly Color ColBoardWoodA = new Color(0.93f, 0.85f, 0.70f, 1f);
        private static readonly Color ColBoardWoodB = new Color(0.89f, 0.80f, 0.64f, 1f);
        private static readonly Color ColRiver = new Color(0.28f, 0.72f, 0.86f, 1f);
        private static readonly Color ColPlayerDen = new Color(0.24f, 0.62f, 0.38f, 1f);
        private static readonly Color ColAiDen = new Color(0.76f, 0.24f, 0.20f, 1f);
        private static readonly Color ColValidTarget = new Color(0.99f, 0.87f, 0.34f, 1f);
        private static readonly Color ColSelectedTile = new Color(1f, 0.76f, 0.16f, 1f);

        private GameObject window;
        private TextMeshProUGUI difficultyBadgeText;
        private TextMeshProUGUI turnPillText;
        private Image turnPillBg;
        private TextMeshProUGUI rewardSealsText;
        private TextMeshProUGUI rewardLuckyText;
        private TextMeshProUGUI statusHintText;

        // Center Overlays: Difficulty Picker & Match Result Popup
        private GameObject difficultyOverlay;
        private TextMeshProUGUI difficultySubText;
        private GameObject resultOverlay;
        private TextMeshProUGUI resultTitleText;
        private TextMeshProUGUI resultBodyText;

        private CellView[,] cells = new CellView[Cols, Rows];
        private readonly Sprite[] portraitCache = new Sprite[7];
        private Sprite aiKingSprite;
        private Sprite playerKingSprite;

        private readonly List<Piece> pieces = new List<Piece>();
        private Piece selectedPiece;
        private readonly List<Vector2Int> validMoves = new List<Vector2Int>();
        private int currentDifficulty = 1; // 0=Easy, 1=Normal, 2=Hard
        private bool isPlayerTurn = true;
        private bool matchEnded;
        private bool initialized;
        private Coroutine aiRoutine;

        public bool IsOpen => window != null && window.activeSelf;

        private void OnDestroy()
        {
            if (window != null) EconomyHUD.UnregisterWindow(window);
        }

        private void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;
            for (int r = 1; r <= 6; r++)
                portraitCache[r] = Resources.Load<Sprite>(PortraitPaths[r]);
            aiKingSprite = Resources.Load<Sprite>("Events/Tet2026/Tet_Icon_AiPalace");
            playerKingSprite = Resources.Load<Sprite>("Events/Tet2026/Tet_Icon_PlayerPalace");
            BuildWindow();
        }

        public void OpenNewMatch()
        {
            EnsureInitialized();
            window.SetActive(true);
            window.transform.SetAsLastSibling();
            if (resultOverlay != null) resultOverlay.SetActive(false);
            ShowDifficultyPicker();
        }

        public void Close()
        {
            if (aiRoutine != null) { StopCoroutine(aiRoutine); aiRoutine = null; }
            pieces.Clear();
            matchEnded = false;
            if (window != null) window.SetActive(false);
        }

        private void Update()
        {
            if (IsOpen && difficultyOverlay.activeSelf && !Tet2026EventState.IsEventActive)
                CancelDifficultyPicker(Tet2026EventState.ChessBlockReason);
        }

        private void CancelDifficultyPicker(string reason = null)
        {
            difficultyOverlay.SetActive(false);
            if (matchEnded) resultOverlay.SetActive(true);
            else if (pieces.Count == 0) Close();
            else if (reason != null) statusHintText.text = reason;
        }

        private static void StretchPad(RectTransform rect, float pad)
        {
            EconomyHUD.Stretch(rect);
            rect.offsetMin = new Vector2(pad, pad);
            rect.offsetMax = new Vector2(-pad, -pad);
        }

        private void BuildWindow()
        {
            window = new GameObject("LumiAnimalChessWindow", typeof(RectTransform));
            window.transform.SetParent(transform, false);
            var root = (RectTransform)window.transform;
            EconomyHUD.Stretch(root);

            var backdrop = window.AddComponent<Image>();
            backdrop.color = new Color(0.06f, 0.08f, 0.11f, 0.66f);

            var panel = EconomyHUD.CreateRect("Panel", root);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(910f, 600f);
            var panelImg = panel.gameObject.AddComponent<Image>();
            panelImg.sprite = EconomyHUD.RoundedSprite;
            panelImg.type = Image.Type.Sliced;
            panelImg.color = ColPanelBg;
            LumiWorldUITheme.AddSoftElevation(panel.gameObject, 8f, 0.25f);

            // Header bar
            var header = EconomyHUD.CreateRect("Header", panel);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = new Vector2(0f, -14f);
            header.sizeDelta = new Vector2(-32f, 44f);

            var titlePill = EconomyHUD.CreateRect("TitlePill", header);
            titlePill.anchorMin = titlePill.anchorMax = titlePill.pivot = new Vector2(0f, 0.5f);
            titlePill.sizeDelta = new Vector2(266f, 40f);
            var titleImg = titlePill.gameObject.AddComponent<Image>();
            titleImg.sprite = LumiWorldUITheme.GetCapsuleSprite(40);
            titleImg.type = Image.Type.Sliced;
            titleImg.color = LumiWorldUITheme.Primary;
            var titleTxt = EconomyHUD.CreateText("Txt", titlePill, 15f, new Color(1f, 0.96f, 0.85f, 1f), TextAlignmentOptions.Center);
            titleTxt.text = "<b>Lumi Animal Chess · Spring Festival</b>";
            EconomyHUD.Stretch(titleTxt.rectTransform);

            // Difficulty Pill
            var diffPill = EconomyHUD.CreateRect("DiffPill", header);
            diffPill.anchorMin = diffPill.anchorMax = diffPill.pivot = new Vector2(0f, 0.5f);
            diffPill.anchoredPosition = new Vector2(276f, 0f);
            diffPill.sizeDelta = new Vector2(126f, 36f);
            var diffImg = diffPill.gameObject.AddComponent<Image>();
            diffImg.sprite = LumiWorldUITheme.GetCapsuleSprite(36);
            diffImg.type = Image.Type.Sliced;
            diffImg.color = new Color(0.92f, 0.85f, 0.72f, 1f);
            difficultyBadgeText = EconomyHUD.CreateText("Txt", diffPill, 13.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            difficultyBadgeText.text = "<b>Normal</b>";
            EconomyHUD.Stretch(difficultyBadgeText.rectTransform);

            // Turn Pill
            var turnPill = EconomyHUD.CreateRect("TurnPill", header);
            turnPill.anchorMin = turnPill.anchorMax = turnPill.pivot = new Vector2(0.5f, 0.5f);
            turnPill.anchoredPosition = new Vector2(72f, 0f);
            turnPill.sizeDelta = new Vector2(196f, 38f);
            turnPillBg = turnPill.gameObject.AddComponent<Image>();
            turnPillBg.sprite = LumiWorldUITheme.GetCapsuleSprite(38);
            turnPillBg.type = Image.Type.Sliced;
            turnPillBg.color = LumiWorldUITheme.Success;
            turnPillText = EconomyHUD.CreateText("Txt", turnPill, 15f, Color.white, TextAlignmentOptions.Center);
            turnPillText.text = "<b>YOUR TURN</b>";
            EconomyHUD.Stretch(turnPillText.rectTransform);

            var closeRect = EconomyHUD.CreateRect("CloseBtn", header);
            closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.sizeDelta = new Vector2(38f, 38f);
            var closeBtn = EconomyHUD.AddButton(closeRect, new Color(0.78f, 0.26f, 0.20f, 1f));
            closeBtn.onClick.AddListener(Close);
            var closeTxt = EconomyHUD.CreateText("X", closeRect, 18f, Color.white, TextAlignmentOptions.Center);
            closeTxt.text = "X";
            EconomyHUD.Stretch(closeTxt.rectTransform);

            // =========================================================
            // LEFT: WOODEN BOARD + PALACE SHRINE ICONS ON AI & YOUR DEN
            // =========================================================
            var woodOuter = EconomyHUD.CreateRect("WoodBoardFrame", panel);
            woodOuter.anchorMin = woodOuter.anchorMax = woodOuter.pivot = new Vector2(0f, 0.5f);
            woodOuter.anchoredPosition = new Vector2(26f, -28f);
            woodOuter.sizeDelta = new Vector2(536f, 502f);
            var woodOuterImg = woodOuter.gameObject.AddComponent<Image>();
            woodOuterImg.sprite = EconomyHUD.RoundedSprite;
            woodOuterImg.type = Image.Type.Sliced;
            woodOuterImg.color = ColWoodOuter;
            LumiWorldUITheme.AddSoftElevation(woodOuter.gameObject, 5f, 0.20f);

            var woodGold = EconomyHUD.CreateRect("WoodGoldTrim", woodOuter);
            StretchPad(woodGold, 7f);
            var woodGoldImg = woodGold.gameObject.AddComponent<Image>();
            woodGoldImg.sprite = EconomyHUD.RoundedSprite;
            woodGoldImg.type = Image.Type.Sliced;
            woodGoldImg.color = ColWoodGold;

            var boardGridBg = EconomyHUD.CreateRect("BoardGridBg", woodGold);
            StretchPad(boardGridBg, 5f);
            var gridBgImg = boardGridBg.gameObject.AddComponent<Image>();
            gridBgImg.color = ColGridLine;

            Sprite aiPalaceSpr = Resources.Load<Sprite>("Events/Tet2026/Tet_Icon_AiPalace");
            Sprite playerPalaceSpr = Resources.Load<Sprite>("Events/Tet2026/Tet_Icon_PlayerPalace");

            float cellW = 96f, cellH = 88f, gap = 4f;
            float stepX = cellW + gap, stepY = cellH + gap;
            float originX = -((Cols - 1) * stepX) * 0.5f;
            float originY = -((Rows - 1) * stepY) * 0.5f;

            for (int r = 0; r < Rows; r++)
            {
                for (int c = 0; c < Cols; c++)
                {
                    int colCap = c, rowCap = r;

                    var cellRect = EconomyHUD.CreateRect($"Cell_{c}_{r}", boardGridBg);
                    cellRect.anchorMin = cellRect.anchorMax = cellRect.pivot = new Vector2(0.5f, 0.5f);
                    cellRect.sizeDelta = new Vector2(cellW, cellH);
                    cellRect.anchoredPosition = new Vector2(originX + c * stepX, originY + r * stepY);

                    var bg = cellRect.gameObject.AddComponent<Image>();
                    bg.raycastTarget = false;

                    if (IsRiver(c, r))
                    {
                        var rivLbl = EconomyHUD.CreateText("RivLbl", cellRect, 12.5f, new Color(0.92f, 0.99f, 1f, 0.90f), TextAlignmentOptions.Center);
                        EconomyHUD.Stretch(rivLbl.rectTransform);
                        rivLbl.text = "<b>RIVER</b>\n~ ~ ~";
                        rivLbl.raycastTarget = false;
                    }

                    var dotRect = EconomyHUD.CreateRect("ValidDot", cellRect);
                    dotRect.anchorMin = dotRect.anchorMax = dotRect.pivot = new Vector2(0.5f, 0.5f);
                    dotRect.sizeDelta = new Vector2(22f, 22f);
                    var dotImg = dotRect.gameObject.AddComponent<Image>();
                    dotImg.sprite = EconomyHUD.CircleSprite;
                    dotImg.color = new Color(1f, 0.98f, 0.76f, 0.96f);
                    dotImg.raycastTarget = false;
                    dotRect.gameObject.SetActive(false);

                    var ringRect = EconomyHUD.CreateRect("PieceRing", cellRect);
                    ringRect.anchorMin = ringRect.anchorMax = ringRect.pivot = new Vector2(0.5f, 0.5f);
                    ringRect.sizeDelta = new Vector2(68f, 68f);
                    var ringImg = ringRect.gameObject.AddComponent<Image>();
                    ringImg.sprite = EconomyHUD.CircleSprite;
                    ringImg.raycastTarget = false;

                    var innerDisc = EconomyHUD.CreateRect("InnerDisc", ringRect);
                    StretchPad(innerDisc, 5f);
                    var discImg = innerDisc.gameObject.AddComponent<Image>();
                    discImg.sprite = EconomyHUD.CircleSprite;
                    discImg.color = new Color(1f, 0.98f, 0.93f, 1f);
                    discImg.raycastTarget = false;

                    var portRect = EconomyHUD.CreateRect("Portrait", innerDisc);
                    StretchPad(portRect, 3f);
                    var portImg = portRect.gameObject.AddComponent<Image>();
                    portImg.preserveAspect = true;
                    portImg.raycastTarget = false;

                    var badgeRect = EconomyHUD.CreateRect("RankBadge", ringRect);
                    badgeRect.anchorMin = badgeRect.anchorMax = badgeRect.pivot = new Vector2(1f, 0f);
                    badgeRect.anchoredPosition = new Vector2(2f, -2f);
                    badgeRect.sizeDelta = new Vector2(22f, 22f);
                    var badgeBg = badgeRect.gameObject.AddComponent<Image>();
                    badgeBg.sprite = EconomyHUD.CircleSprite;
                    badgeBg.color = LumiWorldUITheme.Primary;
                    badgeBg.raycastTarget = false;
                    var rankTxt = EconomyHUD.CreateText("Rank", badgeRect, 12.5f, Color.white, TextAlignmentOptions.Center);
                    EconomyHUD.Stretch(rankTxt.rectTransform);
                    rankTxt.raycastTarget = false;

                    ringRect.gameObject.SetActive(false);

                    var hitRect = EconomyHUD.CreateRect("HitArea", cellRect);
                    EconomyHUD.Stretch(hitRect);
                    var hitImg = hitRect.gameObject.AddComponent<Image>();
                    hitImg.color = new Color(1f, 1f, 1f, 0.001f);
                    hitImg.raycastTarget = true;
                    var btn = hitRect.gameObject.AddComponent<Button>();
                    btn.transition = Selectable.Transition.None;
                    btn.onClick.AddListener(() => OnCellClicked(colCap, rowCap));

                    cells[c, r] = new CellView
                    {
                        Button = btn,
                        TileBg = bg,
                        ValidMoveDot = dotImg,
                        PieceRingRect = ringRect,
                        PieceRing = ringImg,
                        PiecePortrait = portImg,
                        RankText = rankTxt
                    };
                }
            }

            // =========================================================
            // RIGHT SIDEBAR: RANK GUIDE + VICTORY REWARDS
            // =========================================================
            var side = EconomyHUD.CreateRect("Sidebar", panel);
            side.anchorMin = side.anchorMax = side.pivot = new Vector2(1f, 0.5f);
            side.anchoredPosition = new Vector2(-24f, -28f);
            side.sizeDelta = new Vector2(304f, 502f);

            var guideCard = EconomyHUD.CreateRect("RankGuideCard", side);
            guideCard.anchorMin = new Vector2(0f, 1f);
            guideCard.anchorMax = new Vector2(1f, 1f);
            guideCard.pivot = new Vector2(0.5f, 1f);
            guideCard.sizeDelta = new Vector2(0f, 250f);
            var guideBg = guideCard.gameObject.AddComponent<Image>();
            guideBg.sprite = EconomyHUD.RoundedSprite;
            guideBg.type = Image.Type.Sliced;
            guideBg.color = Color.white;
            LumiWorldUITheme.AddSoftElevation(guideCard.gameObject, 3f, 0.10f);

            var guideTitle = EconomyHUD.CreateText("Title", guideCard, 15f, LumiWorldUITheme.Text, TextAlignmentOptions.Top);
            guideTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            guideTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            guideTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            guideTitle.rectTransform.anchoredPosition = new Vector2(0f, -10f);
            guideTitle.rectTransform.sizeDelta = new Vector2(0f, 24f);
            guideTitle.text = "<b>Chess Piece Guide</b>";

            int[] ranksOrder = { 6, 5, 4, 3, 2, 1 };
            for (int i = 0; i < 6; i++)
            {
                int rnk = ranksOrder[i];
                int col = i % 3;
                int row = i / 3;
                var item = EconomyHUD.CreateRect($"RankIcon_{rnk}", guideCard);
                item.anchorMin = item.anchorMax = item.pivot = new Vector2(0.5f, 1f);
                item.anchoredPosition = new Vector2(-92f + col * 92f, -42f - row * 80f);
                item.sizeDelta = new Vector2(46f, 46f);
                var icImg = item.gameObject.AddComponent<Image>();
                icImg.sprite = portraitCache[rnk];
                icImg.preserveAspect = true;

                var numDot = EconomyHUD.CreateRect("Num", item);
                numDot.anchorMin = numDot.anchorMax = numDot.pivot = new Vector2(1f, 1f);
                numDot.sizeDelta = new Vector2(20f, 20f);
                var ndBg = numDot.gameObject.AddComponent<Image>();
                ndBg.sprite = EconomyHUD.CircleSprite;
                ndBg.color = LumiWorldUITheme.Success;
                var ndTxt = EconomyHUD.CreateText("T", numDot, 10f, Color.white, TextAlignmentOptions.Center);
                ndTxt.text = $"<b>{PieceBadges[rnk]}</b>";
                EconomyHUD.Stretch(ndTxt.rectTransform);

                var lbl = EconomyHUD.CreateText("Lbl", item, 10f, LumiWorldUITheme.Text, TextAlignmentOptions.Top);
                lbl.rectTransform.anchorMin = new Vector2(0.5f, 0f);
                lbl.rectTransform.anchorMax = new Vector2(0.5f, 0f);
                lbl.rectTransform.pivot = new Vector2(0.5f, 1f);
                lbl.rectTransform.anchoredPosition = new Vector2(0f, -1f);
                lbl.rectTransform.sizeDelta = new Vector2(84f, 26f);
                lbl.text = PieceNames[rnk];
            }

            var specialPill = EconomyHUD.CreateRect("SpecialPill", guideCard);
            specialPill.anchorMin = specialPill.anchorMax = specialPill.pivot = new Vector2(0.5f, 0f);
            specialPill.anchoredPosition = new Vector2(0f, 8f);
            specialPill.sizeDelta = new Vector2(284f, 26f);
            var spImg = specialPill.gameObject.AddComponent<Image>();
            spImg.sprite = LumiWorldUITheme.GetCapsuleSprite(26);
            spImg.type = Image.Type.Sliced;
            spImg.color = new Color(0.88f, 0.58f, 0.18f, 1f);
            var spTxt = EconomyHUD.CreateText("Txt", specialPill, 10.5f, Color.white, TextAlignmentOptions.Center);
            spTxt.text = "<b>1-6 = Max Steps · King (Den) moves 1 step!</b>";
            EconomyHUD.Stretch(spTxt.rectTransform);

            // Victory Rewards Card (uses DISTINCT Jade Lucky Token icon!)
            var rewardCard = EconomyHUD.CreateRect("VictoryRewardsCard", side);
            rewardCard.anchorMin = new Vector2(0f, 0f);
            rewardCard.anchorMax = new Vector2(1f, 0f);
            rewardCard.pivot = new Vector2(0.5f, 0f);
            rewardCard.anchoredPosition = new Vector2(0f, 56f);
            rewardCard.sizeDelta = new Vector2(0f, 184f);
            var rewBg = rewardCard.gameObject.AddComponent<Image>();
            rewBg.sprite = EconomyHUD.RoundedSprite;
            rewBg.type = Image.Type.Sliced;
            rewBg.color = Color.white;
            LumiWorldUITheme.AddSoftElevation(rewardCard.gameObject, 3f, 0.10f);

            var rewTitle = EconomyHUD.CreateText("Title", rewardCard, 15f, LumiWorldUITheme.Text, TextAlignmentOptions.Top);
            rewTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            rewTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            rewTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            rewTitle.rectTransform.anchoredPosition = new Vector2(0f, -10f);
            rewTitle.rectTransform.sizeDelta = new Vector2(0f, 24f);
            rewTitle.text = "<b>Victory Rewards</b>";

            Sprite sealSpr = Resources.Load<Sprite>("Events/Tet2026/Tet_Icon_SpringSeal");
            Sprite luckySpr = Resources.Load<Sprite>("Events/Tet2026/Tet_Icon_LuckyToken");
            rewardSealsText = BuildMiniRewardBox(rewardCard, new Vector2(-70f, -40f), sealSpr, "<b>+8</b>\nSpring Seals");
            rewardLuckyText = BuildMiniRewardBox(rewardCard, new Vector2(70f, -40f), luckySpr, "<b>+120</b>\nLucky Tokens");

            statusHintText = EconomyHUD.CreateText("Result", rewardCard, 12.5f, LumiWorldUITheme.Muted, TextAlignmentOptions.Center);
            statusHintText.rectTransform.anchorMin = new Vector2(0f, 0f);
            statusHintText.rectTransform.anchorMax = new Vector2(1f, 0f);
            statusHintText.rectTransform.pivot = new Vector2(0.5f, 0f);
            statusHintText.rectTransform.anchoredPosition = new Vector2(0f, 8f);
            statusHintText.rectTransform.sizeDelta = new Vector2(-16f, 34f);
            statusHintText.text = "Tap a green piece to move!";

            // Footer Buttons (New Match opens Difficulty Picker!)
            var restartRect = EconomyHUD.CreateRect("RestartBtn", side);
            restartRect.anchorMin = new Vector2(0f, 0f);
            restartRect.anchorMax = new Vector2(0.58f, 0f);
            restartRect.pivot = new Vector2(0f, 0f);
            restartRect.sizeDelta = new Vector2(-6f, 44f);
            var restartBtn = EconomyHUD.AddButton(restartRect, LumiWorldUITheme.Success);
            restartBtn.onClick.AddListener(ShowDifficultyPicker);
            var restartTxt = EconomyHUD.CreateText("Txt", restartRect, 14.5f, Color.white, TextAlignmentOptions.Center);
            restartTxt.text = "<b>New Match</b>";
            EconomyHUD.Stretch(restartTxt.rectTransform);

            var backRect = EconomyHUD.CreateRect("BackBtn", side);
            backRect.anchorMin = new Vector2(0.60f, 0f);
            backRect.anchorMax = new Vector2(1f, 0f);
            backRect.pivot = new Vector2(1f, 0f);
            backRect.sizeDelta = new Vector2(0f, 44f);
            var backBtn = EconomyHUD.AddButton(backRect, new Color(0.86f, 0.80f, 0.70f, 1f));
            backBtn.onClick.AddListener(Close);
            var backTxt = EconomyHUD.CreateText("Txt", backRect, 14.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            backTxt.text = "<b>Close</b>";
            EconomyHUD.Stretch(backTxt.rectTransform);

            BuildDifficultyOverlay(panel);
            BuildResultOverlay(panel);

            EconomyHUD.RegisterWindow(window, Close);
            window.SetActive(false);
        }

        private void BuildDifficultyOverlay(RectTransform parent)
        {
            difficultyOverlay = new GameObject("DifficultyPickerOverlay", typeof(RectTransform));
            difficultyOverlay.transform.SetParent(parent, false);
            EconomyHUD.Stretch((RectTransform)difficultyOverlay.transform);
            var bg = difficultyOverlay.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.06f, 0.09f, 0.62f);

            var box = EconomyHUD.CreateRect("Box", (RectTransform)difficultyOverlay.transform);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(460f, 290f);
            var bImg = box.gameObject.AddComponent<Image>();
            bImg.sprite = EconomyHUD.RoundedSprite;
            bImg.type = Image.Type.Sliced;
            bImg.color = ColPanelBg;
            LumiWorldUITheme.AddSoftElevation(box.gameObject, 8f, 0.28f);

            var title = EconomyHUD.CreateText("Title", box, 19f, LumiWorldUITheme.Text, TextAlignmentOptions.Top);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -20f);
            title.rectTransform.sizeDelta = new Vector2(-24f, 32f);
            title.text = "<b>Choose AI Difficulty</b>";

            var cancel = EconomyHUD.CreateRect("Cancel", box);
            cancel.anchorMin = cancel.anchorMax = cancel.pivot = Vector2.one;
            cancel.anchoredPosition = new Vector2(-10f, -10f);
            cancel.sizeDelta = new Vector2(36f, 36f);
            EconomyHUD.AddButton(cancel, LumiWorldUITheme.Muted).onClick.AddListener(() => CancelDifficultyPicker());
            var closeLabel = EconomyHUD.CreateText("Label", cancel, 18f, Color.white, TextAlignmentOptions.Center);
            closeLabel.text = "X";
            EconomyHUD.Stretch(closeLabel.rectTransform);

            var sub = EconomyHUD.CreateText("Sub", box, 13f, LumiWorldUITheme.Muted, TextAlignmentOptions.Top);
            sub.rectTransform.anchorMin = new Vector2(0f, 1f);
            sub.rectTransform.anchorMax = new Vector2(1f, 1f);
            sub.rectTransform.pivot = new Vector2(0.5f, 1f);
            sub.rectTransform.anchoredPosition = new Vector2(0f, -54f);
            sub.rectTransform.sizeDelta = new Vector2(-24f, 24f);
            difficultySubText = sub;

            BuildDiffButton(box, -94f, "<b>Easy</b>  (+6 Seals · +90 Lucky)", LumiWorldUITheme.Success, 0);
            BuildDiffButton(box, -154f, "<b>Normal</b>  (+8 Seals · +120 Lucky)", new Color(0.86f, 0.58f, 0.16f, 1f), 1);
            BuildDiffButton(box, -214f, "<b>Hard</b>  (+12 Seals · +160 Lucky)", new Color(0.78f, 0.24f, 0.20f, 1f), 2);

            difficultyOverlay.SetActive(false);
        }

        private void BuildDiffButton(RectTransform parent, float yPos, string label, Color color, int level)
        {
            var rect = EconomyHUD.CreateRect($"DiffBtn_{level}", parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, yPos);
            rect.sizeDelta = new Vector2(360f, 48f);
            var btn = EconomyHUD.AddButton(rect, color);
            btn.onClick.AddListener(() =>
            {
                // Mỗi ván mới (kể cả New Match) tốn 1 vé
                if (!IsOpen || !difficultyOverlay.activeSelf) return;
                if (!Tet2026EventState.TrySpendChessTicket())
                {
                    GameAudioManager.Instance?.PlayClick();
                    CancelDifficultyPicker(Tet2026EventState.ChessBlockReason);
                    return;
                }
                currentDifficulty = level;
                difficultyOverlay.SetActive(false);
                GameAudioManager.Instance?.PlayClick();
                StartMatch();
            });
            var txt = EconomyHUD.CreateText("Txt", rect, 14.5f, Color.white, TextAlignmentOptions.Center);
            txt.text = label;
            EconomyHUD.Stretch(txt.rectTransform);
        }

        private void BuildResultOverlay(RectTransform parent)
        {
            resultOverlay = new GameObject("MatchResultOverlay", typeof(RectTransform));
            resultOverlay.transform.SetParent(parent, false);
            EconomyHUD.Stretch((RectTransform)resultOverlay.transform);
            var bg = resultOverlay.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.06f, 0.09f, 0.68f);

            var box = EconomyHUD.CreateRect("Box", (RectTransform)resultOverlay.transform);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(460f, 270f);
            var bImg = box.gameObject.AddComponent<Image>();
            bImg.sprite = EconomyHUD.RoundedSprite;
            bImg.type = Image.Type.Sliced;
            bImg.color = ColPanelBg;
            LumiWorldUITheme.AddSoftElevation(box.gameObject, 8f, 0.30f);

            resultTitleText = EconomyHUD.CreateText("Title", box, 19f, LumiWorldUITheme.Text, TextAlignmentOptions.Top);
            resultTitleText.rectTransform.anchorMin = new Vector2(0f, 1f);
            resultTitleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            resultTitleText.rectTransform.pivot = new Vector2(0.5f, 1f);
            resultTitleText.rectTransform.anchoredPosition = new Vector2(0f, -16f);
            resultTitleText.rectTransform.sizeDelta = new Vector2(-24f, 34f);

            resultBodyText = EconomyHUD.CreateText("Body", box, 14.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            resultBodyText.rectTransform.anchorMin = Vector2.zero;
            resultBodyText.rectTransform.anchorMax = Vector2.one;
            resultBodyText.rectTransform.offsetMin = new Vector2(24f, 76f);
            resultBodyText.rectTransform.offsetMax = new Vector2(-24f, -64f);

            var playRect = EconomyHUD.CreateRect("PlayAgainBtn", box);
            playRect.anchorMin = playRect.anchorMax = playRect.pivot = new Vector2(0.5f, 0f);
            playRect.anchoredPosition = new Vector2(-88f, 20f);
            playRect.sizeDelta = new Vector2(160f, 44f);
            var playBtn = EconomyHUD.AddButton(playRect, LumiWorldUITheme.Success);
            playBtn.onClick.AddListener(ShowDifficultyPicker);
            var pTxt = EconomyHUD.CreateText("Txt", playRect, 15f, Color.white, TextAlignmentOptions.Center);
            pTxt.text = "<b>New Match</b>";
            EconomyHUD.Stretch(pTxt.rectTransform);

            var closeRect = EconomyHUD.CreateRect("CloseResBtn", box);
            closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = new Vector2(0.5f, 0f);
            closeRect.anchoredPosition = new Vector2(88f, 20f);
            closeRect.sizeDelta = new Vector2(160f, 44f);
            var closeBtn = EconomyHUD.AddButton(closeRect, new Color(0.84f, 0.78f, 0.68f, 1f));
            closeBtn.onClick.AddListener(Close);
            var cTxt = EconomyHUD.CreateText("Txt", closeRect, 15f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            cTxt.text = "<b>Close</b>";
            EconomyHUD.Stretch(cTxt.rectTransform);

            resultOverlay.SetActive(false);
        }

        private void ShowDifficultyPicker()
        {
            int tickets = Tet2026EventState.Data.ChessTickets;
            string msg = Tet2026EventState.ChessBlockReason;
            if (msg != null)
            {
                CancelDifficultyPicker(msg);
                return;
            }
            if (difficultySubText != null)
                difficultySubText.text = $"Each match costs 1 Chess Ticket (<b>{tickets}</b> left). Pieces are shuffled every match!";
            if (resultOverlay != null) resultOverlay.SetActive(false);
            if (difficultyOverlay != null)
            {
                difficultyOverlay.SetActive(true);
                difficultyOverlay.transform.SetAsLastSibling();
            }
        }

        private static TextMeshProUGUI BuildMiniRewardBox(RectTransform parent, Vector2 pos, Sprite icon, string label)
        {
            var box = EconomyHUD.CreateRect("MiniReward", parent);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 1f);
            box.anchoredPosition = pos;
            box.sizeDelta = new Vector2(126f, 92f);
            var bg = box.gameObject.AddComponent<Image>();
            bg.sprite = EconomyHUD.RoundedSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.96f, 0.94f, 0.90f, 1f);

            if (icon != null)
            {
                var ic = EconomyHUD.CreateRect("Icon", box);
                ic.anchorMin = ic.anchorMax = ic.pivot = new Vector2(0.5f, 1f);
                ic.anchoredPosition = new Vector2(0f, -8f);
                ic.sizeDelta = new Vector2(42f, 42f);
                var img = ic.gameObject.AddComponent<Image>();
                img.sprite = icon;
                img.preserveAspect = true;
            }

            var txt = EconomyHUD.CreateText("Txt", box, 11.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Bottom);
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = new Vector2(4f, 6f);
            txt.rectTransform.offsetMax = new Vector2(-4f, -48f);
            txt.text = label;
            return txt;
        }

        private void StartMatch()
        {
            if (aiRoutine != null) { StopCoroutine(aiRoutine); aiRoutine = null; }
            if (resultOverlay != null) resultOverlay.SetActive(false);
            pieces.Clear();
            selectedPiece = null;
            validMoves.Clear();
            isPlayerTurn = true;
            matchEnded = false;

            if (difficultyBadgeText != null)
                difficultyBadgeText.text = $"<b>{DifficultyNames[currentDifficulty]}</b>";

            int sRew = currentDifficulty == 2 ? 12 : (currentDifficulty == 1 ? 8 : 6);
            int lRew = currentDifficulty == 2 ? 160 : (currentDifficulty == 1 ? 120 : 90);
            if (rewardSealsText != null) rewardSealsText.text = $"<b>+{sRew}</b>\nSpring Seals";
            if (rewardLuckyText != null) rewardLuckyText.text = $"<b>+{lRew}</b>\nLucky Tokens";

            // Spawn movable King (Den Palace) for both sides + randomly shuffle 6 creatures behind River!
            pieces.Add(new Piece { Rank = 0, IsPlayer = true, Col = 2, Row = 0 });
            pieces.Add(new Piece { Rank = 0, IsPlayer = false, Col = 2, Row = 4 });
            SpawnShuffledSide(isPlayer: true, minRow: 0, maxRow: 1);
            SpawnShuffledSide(isPlayer: false, minRow: 3, maxRow: 4);

            if (statusHintText != null) statusHintText.text = "Tap a green piece to move!";
            RefreshBoard();
        }

        private void SpawnShuffledSide(bool isPlayer, int minRow, int maxRow)
        {
            var slots = new List<Vector2Int>();
            for (int r = minRow; r <= maxRow; r++)
            {
                for (int c = 0; c < Cols; c++)
                {
                    if (isPlayer && IsPlayerDen(c, r)) continue;
                    if (!isPlayer && IsAiDen(c, r)) continue;
                    slots.Add(new Vector2Int(c, r));
                }
            }
            // Fisher-Yates shuffle
            for (int i = slots.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                var tmp = slots[i];
                slots[i] = slots[j];
                slots[j] = tmp;
            }
            for (int rank = 1; rank <= 6; rank++)
            {
                var pos = slots[rank - 1];
                pieces.Add(new Piece { Rank = rank, IsPlayer = isPlayer, Col = pos.x, Row = pos.y });
            }
        }

        private static bool IsRiver(int c, int r) => r == 2 && (c == 1 || c == 2 || c == 3);
        private static bool IsPlayerDen(int c, int r) => c == 2 && r == 0;
        private static bool IsAiDen(int c, int r) => c == 2 && r == 4;

        private Piece GetPieceAt(int c, int r)
        {
            foreach (var p in pieces)
                if (p.Col == c && p.Row == r) return p;
            return null;
        }

        private static bool CanCapture(Piece attacker, Piece defender)
        {
            // True Chess capture rules: any piece can capture any opponent piece it lands on!
            return defender == null || attacker.IsPlayer != defender.IsPlayer;
        }

        private List<Vector2Int> ComputeValidMoves(Piece piece)
        {
            var moves = new List<Vector2Int>();
            if (piece == null) return moves;

            bool IsOwnDen(int c, int r) => (piece.IsPlayer && IsPlayerDen(c, r)) || (!piece.IsPlayer && IsAiDen(c, r));
            bool InBounds(int c, int r) => c >= 0 && c < Cols && r >= 0 && r < Rows;

            void AddSlideDirs(int[,] dirs, int maxSteps, bool allowStopOnRiver)
            {
                for (int d = 0; d < dirs.GetLength(0); d++)
                {
                    int dc = dirs[d, 0], dr = dirs[d, 1];
                    int nc = piece.Col + dc, nr = piece.Row + dr;
                    int steps = 0;
                    while (InBounds(nc, nr) && steps < maxSteps)
                    {
                        steps++;
                        if (!allowStopOnRiver && IsRiver(nc, nr)) break; // quân cạn không xuống sông, kể cả để bắt quân
                        var occ = GetPieceAt(nc, nr);
                        if (occ != null)
                        {
                            if (CanCapture(piece, occ)) moves.Add(new Vector2Int(nc, nr));
                            break;
                        }
                        moves.Add(new Vector2Int(nc, nr));
                        nc += dc;
                        nr += dr;
                    }
                }
            }

            switch (piece.Rank)
            {
                case 0: // Movable King (Den Palace): 1 step in ANY of the 8 directions (Land only) to dodge attacks!
                    AddSlideDirs(new int[,] { {1,0},{-1,0},{0,1},{0,-1},{1,1},{1,-1},{-1,1},{-1,-1} }, maxSteps: 1, allowStopOnRiver: false);
                    break;
                case 6: // Goat = QUEEN (up to 6 steps orthogonal + diagonal, glides over River!)
                    AddSlideDirs(new int[,] { {1,0},{-1,0},{0,1},{0,-1},{1,1},{1,-1},{-1,1},{-1,-1} }, maxSteps: 6, allowStopOnRiver: true);
                    break;
                case 5: // Heathorn = BISHOP (up to 5 steps diagonally, crosses River!)
                    AddSlideDirs(new int[,] { {1,1},{1,-1},{-1,1},{-1,-1} }, maxSteps: 5, allowStopOnRiver: true);
                    break;
                case 4: // Lotelle = KNIGHT (classic L-shape jump, leaps over River & pieces!)
                {
                    int[,] jumps = { {2,1},{2,-1},{-2,1},{-2,-1},{1,2},{1,-2},{-1,2},{-1,-2} };
                    for (int i = 0; i < 8; i++)
                    {
                        int nc = piece.Col + jumps[i, 0], nr = piece.Row + jumps[i, 1];
                        if (!InBounds(nc, nr)) continue;
                        var occ = GetPieceAt(nc, nr);
                        if (CanCapture(piece, occ)) moves.Add(new Vector2Int(nc, nr));
                    }
                    break;
                }
                case 3: // Fernkin = ROOK (up to 3 steps horizontally or vertically)
                    AddSlideDirs(new int[,] { {1,0},{-1,0},{0,1},{0,-1} }, maxSteps: 3, allowStopOnRiver: false);
                    break;
                case 2: // Reedle = RIVER PAWN (up to 2 steps orthogonally on BOTH Land AND River!)
                    AddSlideDirs(new int[,] { {1,0},{-1,0},{0,1},{0,-1} }, maxSteps: 2, allowStopOnRiver: true);
                    break;
                case 1: // Spriglide = LAND PAWN (1 step orthogonally on Land ONLY!)
                    AddSlideDirs(new int[,] { {1,0},{-1,0},{0,1},{0,-1} }, maxSteps: 1, allowStopOnRiver: false);
                    break;
            }
            return moves;
        }

        private void OnCellClicked(int c, int r)
        {
            if (matchEnded || !isPlayerTurn) return;

            var clickedPiece = GetPieceAt(c, r);
            if (clickedPiece != null && clickedPiece.IsPlayer)
            {
                selectedPiece = clickedPiece;
                validMoves.Clear();
                validMoves.AddRange(ComputeValidMoves(selectedPiece));
                GameAudioManager.Instance?.PlayClick();
                if (statusHintText != null)
                    statusHintText.text = $"Selected <b>{PieceNames[clickedPiece.Rank]} ({clickedPiece.Rank})</b> — tap a golden square!";
                RefreshBoard();
                return;
            }

            if (selectedPiece != null && validMoves.Contains(new Vector2Int(c, r)))
            {
                ExecuteMove(selectedPiece, c, r);
                selectedPiece = null;
                validMoves.Clear();
                RefreshBoard();

                if (!matchEnded)
                {
                    isPlayerTurn = false;
                    RefreshBoard();
                    aiRoutine = StartCoroutine(RunAiTurn());
                }
            }
        }

        private void ExecuteMove(Piece piece, int targetCol, int targetRow)
        {
            var defender = GetPieceAt(targetCol, targetRow);
            if (defender != null) pieces.Remove(defender);

            piece.Col = targetCol;
            piece.Row = targetRow;
            GameAudioManager.Instance?.PlayClick();

            // King capture victory / defeat!
            if (defender != null && defender.Rank == 0)
            {
                if (!defender.IsPlayer) { EndMatch(true, "You captured the AI King!"); return; }
                else { EndMatch(false, "The AI captured Your King!"); return; }
            }

            int playerCount = 0, aiCount = 0;
            foreach (var p in pieces) { if (p.IsPlayer) playerCount++; else aiCount++; }
            if (aiCount == 0) EndMatch(true, "You captured all AI pieces!");
            else if (playerCount == 0) EndMatch(false, "All your pieces were captured!");
        }

        private IEnumerator RunAiTurn()
        {
            yield return new WaitForSecondsRealtime(0.55f);
            // Chỉ StartMatch mới bỏ lượt AI cũ sau khi đã trừ vé thành công.
            while (difficultyOverlay.activeSelf) yield return null;
            if (matchEnded) yield break;

            var allMoves = new List<(Piece p, Vector2Int m, int score)>();
            foreach (var p in pieces)
            {
                if (p.IsPlayer) continue;
                foreach (var m in ComputeValidMoves(p))
                {
                    int score = EvaluateAiMove(p, m);
                    allMoves.Add((p, m, score));
                }
            }

            if (allMoves.Count > 0)
            {
                allMoves.Sort((a, b) => b.score.CompareTo(a.score));
                // Easy: picks casually among top 50% moves; Normal: picks top move with small noise; Hard: picks strict optimal!
                int pickIdx = 0;
                if (currentDifficulty == 0 && allMoves.Count > 1)
                    pickIdx = UnityEngine.Random.Range(0, Mathf.Max(2, allMoves.Count / 2));
                var chosen = allMoves[pickIdx];
                ExecuteMove(chosen.p, chosen.m.x, chosen.m.y);
            }

            if (!matchEnded)
            {
                isPlayerTurn = true;
                if (statusHintText != null) statusHintText.text = "Your turn — tap a green piece!";
            }
            RefreshBoard();
        }

        private int EvaluateAiMove(Piece p, Vector2Int m)
        {
            int score = currentDifficulty == 2 ? UnityEngine.Random.Range(0, 2) : UnityEngine.Random.Range(0, 8);
            var victim = GetPieceAt(m.x, m.y);
            if (victim != null)
            {
                if (victim.Rank == 0) return 9000; // Capturing Player King = instant win!
                score += 65 + victim.Rank * 18;
            }

            // Locate Player King to advance toward it
            Piece playerKing = pieces.Find(x => x.IsPlayer && x.Rank == 0);
            int targetX = playerKing != null ? playerKing.Col : 2;
            int targetY = playerKing != null ? playerKing.Row : 0;
            int distToKing = Mathf.Abs(m.x - targetX) + Mathf.Abs(m.y - targetY);
            score += (10 - distToKing) * (currentDifficulty == 2 ? 10 : 5);

            // Protect AI King! Check if AI King is currently threatened and reward moving AI King to safety!
            int origC = p.Col, origR = p.Row;
            p.Col = m.x; p.Row = m.y;
            bool landingUnsafe = false;
            bool aiKingStillThreatened = false;
            Piece aiKing = pieces.Find(x => !x.IsPlayer && x.Rank == 0);

            foreach (var pl in pieces)
            {
                if (!pl.IsPlayer || pl == victim) continue;
                var plMoves = ComputeValidMoves(pl);
                if (plMoves.Contains(m)) landingUnsafe = true;
                if (aiKing != null && plMoves.Contains(new Vector2Int(aiKing.Col, aiKing.Row))) aiKingStillThreatened = true;
            }
            p.Col = origC; p.Row = origR;

            if (p.Rank == 0) // AI King movement
            {
                if (landingUnsafe) score -= 2500;
                else if (!aiKingStillThreatened) score += 300; // Dodge danger!
            }
            else if (currentDifficulty >= 1)
            {
                if (aiKingStillThreatened) score -= 400; // Prefer saving AI King first!
                if (landingUnsafe && currentDifficulty == 2) score -= (45 + p.Rank * 22);
            }
            return score;
        }

        private void EndMatch(bool playerWon, string reason)
        {
            if (matchEnded) return; // mỗi ván chỉ thưởng một lần
            matchEnded = true;
            Tet2026EventState.RecordChessMatchResult(playerWon, currentDifficulty, out int seals, out int lucky);
            if (playerWon) GameAudioManager.Instance?.PlaySuccessReward();

            if (resultOverlay != null)
            {
                resultTitleText.text = playerWon
                    ? "<color=#2E7D32><b>VICTORY! YOU WON!</b></color>"
                    : "<color=#C62828><b>DEFEAT — TRY AGAIN!</b></color>";
                resultBodyText.text =
                    $"{reason}\nDifficulty: <b>{DifficultyNames[currentDifficulty]}</b>\n\n" +
                    $"<b>Rewards Received:</b>\n" +
                    $"• <b>+{seals} Spring Seals</b>\n" +
                    $"• <b>+{lucky} Lucky Tokens</b>";
                resultOverlay.SetActive(true);
                resultOverlay.transform.SetAsLastSibling();
            }
        }

        private void RefreshBoard()
        {
            if (turnPillText != null && turnPillBg != null)
            {
                if (matchEnded) { turnPillText.text = "<b>MATCH COMPLETE</b>"; turnPillBg.color = LumiWorldUITheme.Warning; }
                else if (isPlayerTurn) { turnPillText.text = "<b>YOUR TURN</b>"; turnPillBg.color = LumiWorldUITheme.Success; }
                else { turnPillText.text = "<b>AI TURN...</b>"; turnPillBg.color = new Color(0.76f, 0.28f, 0.24f, 1f); }
            }

            for (int r = 0; r < Rows; r++)
            {
                for (int c = 0; c < Cols; c++)
                {
                    var cv = cells[c, r];
                    bool isValid = validMoves.Contains(new Vector2Int(c, r));
                    bool isSel = selectedPiece != null && selectedPiece.Col == c && selectedPiece.Row == r;

                    if (isSel) cv.TileBg.color = ColSelectedTile;
                    else if (isValid) cv.TileBg.color = ColValidTarget;
                    else if (IsRiver(c, r)) cv.TileBg.color = ColRiver;
                    else cv.TileBg.color = ((c + r) % 2 == 0) ? ColBoardWoodA : ColBoardWoodB;

                    var p = GetPieceAt(c, r);
                    if (cv.ValidMoveDot != null) cv.ValidMoveDot.gameObject.SetActive(isValid && p == null);

                    if (p != null)
                    {
                        cv.PieceRingRect.gameObject.SetActive(true);
                        cv.PieceRingRect.localScale = isSel ? Vector3.one * 1.12f : Vector3.one;
                        cv.PieceRing.color = isSel
                            ? new Color(1f, 0.78f, 0.14f, 1f)
                            : (p.Rank == 0
                                ? (p.IsPlayer ? ColPlayerDen : ColAiDen)
                                : (p.IsPlayer ? new Color(0.22f, 0.62f, 0.38f, 1f) : new Color(0.80f, 0.24f, 0.20f, 1f)));
                        Sprite sp = p.Rank == 0 ? (p.IsPlayer ? playerKingSprite : aiKingSprite) : portraitCache[p.Rank];
                        cv.PiecePortrait.sprite = sp;
                        cv.PiecePortrait.color = sp != null ? Color.white : new Color(1f, 1f, 1f, 0.2f);
                        cv.RankText.text = PieceBadges[p.Rank];
                    }
                    else
                    {
                        cv.PieceRingRect.gameObject.SetActive(false);
                    }
                }
            }
        }
    }
}
