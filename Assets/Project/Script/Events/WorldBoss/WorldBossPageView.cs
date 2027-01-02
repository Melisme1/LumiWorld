using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using LumiWorld.Acs;

namespace LumiWorld.Events.WorldBoss
{
    /// <summary>
    /// Builds and updates the World Boss (Umbral Leviathan) tab inside EventCenterUI:
    /// - Live 3D animated Leviathan stage in center with unobstructed space
    /// - Lowered pure-icon Rock/Scissors/Paper buttons (no text)
    /// - Fair >50/50 RPS (Boss commits first + Boss Hint eliminates 1 wrong option)
    /// - Flexible MAX (xOwned) staking + Crafting + Global Cleansing Chests + Hidden Top 1-10 Leaderboard
    /// </summary>
    public sealed class WorldBossPageView
    {
        private static readonly Color ColDarkPill = new Color(0.16f, 0.16f, 0.18f, 1f);
        private static readonly Color ColGold = new Color(0.92f, 0.67f, 0.20f, 1f);
        private static readonly Color ColGreen = new Color(0.32f, 0.64f, 0.34f, 1f);
        private static readonly Color ColWarmCard = new Color(1f, 0.99f, 0.96f, 1f);

        private enum BattlePhase { Idle, Countdown321, Choosing5s, Result }

        private BattlePhase phase = BattlePhase.Idle;
        private float phaseTimer;
        private RpsChoice bossSecret;
        private RpsChoice eliminatedHint;
        private RpsChoice playerPick;
        private int currentBet = 1;
        private string resultBannerText = "";

        private WorldBoss3DStage stage3D;
        private RawImage stageRawImg;
        private RectTransform cosmicBgRect;
        private RectTransform timerFillRect;
        private TextMeshProUGUI timerLabel;
        private TextMeshProUGUI hintLabel;
        private TextMeshProUGUI centerOverlayText;
        private GameObject centerOverlayObj;
        private TextMeshProUGUI ownedLabel;
        private TextMeshProUGUI betLabel;
        private TextMeshProUGUI maxBtnLabel;
        private TextMeshProUGUI bossCountdownLabel;
        private TextMeshProUGUI scoreLabel;
        private TextMeshProUGUI cleansingLabel;
        private Image cleansingFillImg;
        private Button startBtn;
        private readonly Button[] rpsButtons = new Button[3];
        private GameObject leaderboardModal;
        private Action<string> setFooterFeedback;
        private Action requestRebuild;
        private RectTransform hostStage;

        private static Sprite sprRock, sprScissors, sprPaper, sprSigil, sprTrophy, sprCosmicBg, sprChest;

        private static Image CreateIconImg(string name, RectTransform parent, Sprite sprite, Vector2 size)
        {
            var r = EconomyHUD.CreateRect(name, parent);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = size;
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private static void EnsureSprites()
        {
            if (sprRock == null) sprRock = Resources.Load<Sprite>("Events/WorldBoss/Boss_Hand_Rock");
            if (sprScissors == null) sprScissors = Resources.Load<Sprite>("Events/WorldBoss/Boss_Hand_Scissors");
            if (sprPaper == null) sprPaper = Resources.Load<Sprite>("Events/WorldBoss/Boss_Hand_Paper");
            if (sprSigil == null) sprSigil = Resources.Load<Sprite>("Events/WorldBoss/Boss_Icon_Sigil");
            if (sprTrophy == null) sprTrophy = Resources.Load<Sprite>("Events/WorldBoss/Boss_Icon_Trophy");
            if (sprCosmicBg == null) sprCosmicBg = Resources.Load<Sprite>("Events/WorldBoss/Boss_Bg_CosmicOcean");
            if (sprChest == null) sprChest = Resources.Load<Sprite>("Events/Tet2026/Event_Icon_Chest");
        }

        public void Build(RectTransform parent, MonoBehaviour hostMono, Action<string> footerCallback, Action rebuildCallback)
        {
            EnsureSprites();
            hostStage = parent;
            setFooterFeedback = footerCallback;
            requestRebuild = rebuildCallback;

            if (stage3D == null)
            {
                stage3D = hostMono.GetComponent<WorldBoss3DStage>();
                if (stage3D == null) stage3D = hostMono.gameObject.AddComponent<WorldBoss3DStage>();
            }
            var rt = stage3D.EnsureInitialized();

            var d = WorldBossState.Data;
            currentBet = Mathf.Clamp(currentBet, 1, Mathf.Max(1, d.EclipseSigils));
            var rem = WorldBossState.GetRemainingTime();

            // 1. Header Pill + Countdown + Hidden Leaderboard Trophy Button
            var hdrPill = EconomyHUD.CreateRect("BossTitlePill", parent);
            hdrPill.anchorMin = hdrPill.anchorMax = hdrPill.pivot = new Vector2(0f, 1f);
            hdrPill.anchoredPosition = new Vector2(0f, -4f);
            hdrPill.sizeDelta = new Vector2(320f, 38f);
            var hpImg = hdrPill.gameObject.AddComponent<Image>();
            hpImg.sprite = LumiWorldUITheme.GetCapsuleSprite(38);
            hpImg.type = Image.Type.Sliced;
            hpImg.color = ColDarkPill;
            var hpTxt = EconomyHUD.CreateText("T", hdrPill, 15.5f, Color.white, TextAlignmentOptions.Center);
            hpTxt.text = "<b>World Boss · Umbral Leviathan</b>";
            EconomyHUD.Stretch(hpTxt.rectTransform);

            bossCountdownLabel = EconomyHUD.CreateText("BossTime", parent, 12f, LumiWorldUITheme.Muted, TextAlignmentOptions.Left);
            bossCountdownLabel.rectTransform.anchorMin = bossCountdownLabel.rectTransform.anchorMax = bossCountdownLabel.rectTransform.pivot = new Vector2(0f, 1f);
            bossCountdownLabel.rectTransform.anchoredPosition = new Vector2(330f, -13f);
            bossCountdownLabel.rectTransform.sizeDelta = new Vector2(280f, 22f);
            bossCountdownLabel.text = $"<b>{rem.Days}d {rem.Hours:D2}h {rem.Minutes:D2}m {rem.Seconds:D2}s</b>  ·  +20% Storm Aura";

            var trophyRect = EconomyHUD.CreateRect("LeaderboardBtn", parent);
            trophyRect.anchorMin = trophyRect.anchorMax = trophyRect.pivot = new Vector2(1f, 1f);
            trophyRect.anchoredPosition = new Vector2(-54f, -4f);
            trophyRect.sizeDelta = new Vector2(38f, 38f);
            var trophyBtn = EconomyHUD.AddButton(trophyRect, new Color(0.98f, 0.87f, 0.52f, 1f));
            trophyBtn.image.sprite = EconomyHUD.CircleSprite;
            trophyBtn.image.type = Image.Type.Simple;
            trophyBtn.onClick.AddListener(ToggleLeaderboardModal);
            var trIcon = CreateIconImg("I", trophyRect, sprTrophy, new Vector2(24f, 24f));
            trIcon.rectTransform.anchoredPosition = Vector2.zero;

            // 2. Global Server Cleansing Bar + 4 Milestone Chests + Your Score
            var barBox = EconomyHUD.CreateRect("CleansingBox", parent);
            barBox.anchorMin = barBox.anchorMax = barBox.pivot = new Vector2(0.5f, 1f);
            barBox.anchoredPosition = new Vector2(0f, -50f);
            barBox.sizeDelta = new Vector2(726f, 58f);
            var bbImg = barBox.gameObject.AddComponent<Image>();
            bbImg.sprite = EconomyHUD.RoundedSprite;
            bbImg.type = Image.Type.Sliced;
            bbImg.color = ColWarmCard;

            cleansingLabel = EconomyHUD.CreateText("CLbl", barBox, 12.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Left);
            cleansingLabel.rectTransform.anchorMin = cleansingLabel.rectTransform.anchorMax = cleansingLabel.rectTransform.pivot = new Vector2(0f, 1f);
            cleansingLabel.rectTransform.anchoredPosition = new Vector2(14f, -6f);
            cleansingLabel.rectTransform.sizeDelta = new Vector2(340f, 20f);
            cleansingLabel.text = $"<b>Global Server Cleansing · {d.GlobalCleansingPercent:0.0}%</b>";

            scoreLabel = EconomyHUD.CreateText("ScoreLbl", barBox, 12.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Right);
            scoreLabel.rectTransform.anchorMin = scoreLabel.rectTransform.anchorMax = scoreLabel.rectTransform.pivot = new Vector2(1f, 1f);
            scoreLabel.rectTransform.anchoredPosition = new Vector2(-14f, -6f);
            scoreLabel.rectTransform.sizeDelta = new Vector2(220f, 20f);
            scoreLabel.text = $"<b>Your Score: {d.PlayerScore:N0} pts</b>";

            var progBg = EconomyHUD.CreateRect("ProgBg", barBox);
            progBg.anchorMin = progBg.anchorMax = progBg.pivot = new Vector2(0f, 0f);
            progBg.anchoredPosition = new Vector2(14f, 14f);
            progBg.sizeDelta = new Vector2(540f, 12f);
            var pbgImg = progBg.gameObject.AddComponent<Image>();
            pbgImg.sprite = LumiWorldUITheme.GetCapsuleSprite(12);
            pbgImg.type = Image.Type.Sliced;
            pbgImg.color = new Color(0.86f, 0.82f, 0.74f, 1f);

            var progFill = EconomyHUD.CreateRect("ProgFill", progBg);
            EconomyHUD.Stretch(progFill);
            cleansingFillImg = progFill.gameObject.AddComponent<Image>();
            cleansingFillImg.sprite = LumiWorldUITheme.GetCapsuleSprite(12);
            cleansingFillImg.type = Image.Type.Filled;
            cleansingFillImg.fillMethod = Image.FillMethod.Horizontal;
            cleansingFillImg.color = ColGreen;
            cleansingFillImg.fillAmount = Mathf.Clamp01(d.GlobalCleansingPercent / 100f);

            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                float req = WorldBossState.GetChestThreshold(idx);
                bool claimed = WorldBossState.IsChestClaimed(idx);
                bool ready = !claimed && d.GlobalCleansingPercent >= req;
                var chRect = EconomyHUD.CreateRect($"Chest_{idx}", barBox);
                chRect.anchorMin = chRect.anchorMax = chRect.pivot = new Vector2(0f, 0f);
                chRect.anchoredPosition = new Vector2(14f + 540f * (req / 100f) - 14f, 6f);
                chRect.sizeDelta = new Vector2(28f, 28f);
                var chBtn = EconomyHUD.AddButton(chRect, claimed ? new Color(0.75f, 0.82f, 0.75f, 1f) : (ready ? ColGold : new Color(0.92f, 0.88f, 0.80f, 1f)));
                chBtn.image.sprite = EconomyHUD.CircleSprite;
                chBtn.image.type = Image.Type.Simple;
                chBtn.onClick.AddListener(() =>
                {
                    if (WorldBossState.TryClaimGlobalChest(idx, out string msg))
                        GameAudioManager.Instance?.PlaySuccessReward();
                    setFooterFeedback?.Invoke(msg);
                    requestRebuild?.Invoke();
                });
                var ci = CreateIconImg("I", chRect, sprChest, new Vector2(20f, 20f));
                ci.rectTransform.anchoredPosition = Vector2.zero;
                if (claimed) ci.color = new Color(1f, 1f, 1f, 0.45f);
            }

            // 3. Center Cosmic 3D Boss Stage (Generous top room for 3D Leviathan + Lowered RPS Buttons!)
            var arena = EconomyHUD.CreateRect("BossArena", parent);
            arena.anchorMin = arena.anchorMax = arena.pivot = new Vector2(0.5f, 1f);
            arena.anchoredPosition = new Vector2(0f, -116f);
            arena.sizeDelta = new Vector2(726f, 344f);
            var arenaMask = arena.gameObject.AddComponent<Image>();
            arenaMask.sprite = EconomyHUD.RoundedSprite;
            arenaMask.type = Image.Type.Sliced;
            arenaMask.color = new Color(0.08f, 0.13f, 0.28f, 1f);
            arena.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            cosmicBgRect = EconomyHUD.CreateRect("CosmicBg", arena);
            cosmicBgRect.anchorMin = cosmicBgRect.anchorMax = cosmicBgRect.pivot = new Vector2(0.5f, 0.5f);
            cosmicBgRect.sizeDelta = new Vector2(790f, 360f);
            var cbgImg = cosmicBgRect.gameObject.AddComponent<Image>();
            cbgImg.sprite = sprCosmicBg;
            cbgImg.preserveAspect = false;

            // Live 3D Animated Umbral Leviathan positioned in upper-center with clear breathing room!
            var bossRawRect = EconomyHUD.CreateRect("Boss3DView", arena);
            bossRawRect.anchorMin = bossRawRect.anchorMax = bossRawRect.pivot = new Vector2(0.5f, 1f);
            bossRawRect.anchoredPosition = new Vector2(0f, -4f);
            bossRawRect.sizeDelta = new Vector2(560f, 224f);
            stageRawImg = bossRawRect.gameObject.AddComponent<RawImage>();
            stageRawImg.texture = rt;
            stageRawImg.raycastTarget = false;

            // Timer Bar & Fair Boss Hint Pill placed cleanly below 3D Boss (crisp 9-sliced rounded capsule via RectMask2D!)
            var timerBg = EconomyHUD.CreateRect("TimerBg", arena);
            timerBg.anchorMin = timerBg.anchorMax = timerBg.pivot = new Vector2(0.5f, 0f);
            timerBg.anchoredPosition = new Vector2(-116f, 100f);
            timerBg.sizeDelta = new Vector2(216f, 26f);
            var tbImg = timerBg.gameObject.AddComponent<Image>();
            tbImg.sprite = LumiWorldUITheme.GetCapsuleSprite(26);
            tbImg.type = Image.Type.Sliced;
            tbImg.color = new Color(0.14f, 0.16f, 0.24f, 0.92f);

            var tMask = EconomyHUD.CreateRect("TMask", timerBg);
            EconomyHUD.Stretch(tMask);
            tMask.gameObject.AddComponent<RectMask2D>();
            timerFillRect = EconomyHUD.CreateRect("TFill", tMask);
            timerFillRect.anchorMin = new Vector2(0f, 0f);
            timerFillRect.anchorMax = new Vector2(1f, 1f);
            timerFillRect.offsetMin = Vector2.zero;
            timerFillRect.offsetMax = Vector2.zero;
            var tfImg = timerFillRect.gameObject.AddComponent<Image>();
            tfImg.sprite = LumiWorldUITheme.GetCapsuleSprite(26);
            tfImg.type = Image.Type.Sliced;
            tfImg.color = ColGold;

            timerLabel = EconomyHUD.CreateText("TLbl", timerBg, 12f, Color.white, TextAlignmentOptions.Center);
            EconomyHUD.Stretch(timerLabel.rectTransform);
            timerLabel.text = "<b>Ready (5.0s)</b>";

            var hintBg = EconomyHUD.CreateRect("HintBg", arena);
            hintBg.anchorMin = hintBg.anchorMax = hintBg.pivot = new Vector2(0.5f, 0f);
            hintBg.anchoredPosition = new Vector2(118f, 100f);
            hintBg.sizeDelta = new Vector2(216f, 26f);
            var hbImg = hintBg.gameObject.AddComponent<Image>();
            hbImg.sprite = LumiWorldUITheme.GetCapsuleSprite(26);
            hbImg.type = Image.Type.Sliced;
            hbImg.color = new Color(0.98f, 0.96f, 0.92f, 0.96f);

            hintLabel = EconomyHUD.CreateText("HLbl", hintBg, 11.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            EconomyHUD.Stretch(hintLabel.rectTransform);
            hintLabel.text = "<b>Boss Hint: Press Start!</b>";

            // Lowered 3 RPS Hand Icon Buttons (pure hand icons, NO text, generous spacing below Boss!)
            Sprite[] handSprites = { sprRock, sprScissors, sprPaper };
            for (int i = 0; i < 3; i++)
            {
                int choiceIdx = i;
                var btnRect = EconomyHUD.CreateRect($"RpsBtn_{i}", arena);
                btnRect.anchorMin = btnRect.anchorMax = btnRect.pivot = new Vector2(0.5f, 0f);
                btnRect.anchoredPosition = new Vector2((i - 1) * 116f, 12f);
                btnRect.sizeDelta = new Vector2(96f, 76f);
                var btn = EconomyHUD.AddButton(btnRect, new Color(0.98f, 0.96f, 0.91f, 0.97f));
                LumiWorldUITheme.AddSoftElevation(btnRect.gameObject, 3f, 0.25f);
                btn.onClick.AddListener(() => OnPlayerPickRps((RpsChoice)choiceIdx));
                rpsButtons[i] = btn;

                var hIcon = CreateIconImg("Hand", btnRect, handSprites[i], new Vector2(58f, 58f));
                hIcon.rectTransform.anchoredPosition = Vector2.zero;
            }

            // Center Countdown / Result Overlay Pill
            var ovRect = EconomyHUD.CreateRect("CenterOverlay", arena);
            ovRect.anchorMin = ovRect.anchorMax = ovRect.pivot = new Vector2(0.5f, 0.5f);
            ovRect.anchoredPosition = new Vector2(0f, 16f);
            ovRect.sizeDelta = new Vector2(400f, 52f);
            var ovImg = ovRect.gameObject.AddComponent<Image>();
            ovImg.sprite = LumiWorldUITheme.GetCapsuleSprite(52);
            ovImg.type = Image.Type.Sliced;
            ovImg.color = new Color(0.10f, 0.12f, 0.20f, 0.88f);
            centerOverlayText = EconomyHUD.CreateText("OvTxt", ovRect, 18f, Color.white, TextAlignmentOptions.Center);
            EconomyHUD.Stretch(centerOverlayText.rectTransform);
            centerOverlayObj = ovRect.gameObject;
            centerOverlayObj.SetActive(false);

            // 4. Bottom Crafting + Flexible Multiplier (x1, x10, x50, x100, MAX xOwned) + Start Battle Bar
            var ctrlBar = EconomyHUD.CreateRect("CtrlBar", parent);
            ctrlBar.anchorMin = ctrlBar.anchorMax = ctrlBar.pivot = new Vector2(0.5f, 0f);
            ctrlBar.anchoredPosition = new Vector2(0f, 22f);
            ctrlBar.sizeDelta = new Vector2(726f, 44f);

            var sigIcon = CreateIconImg("SigIcon", ctrlBar, sprSigil, new Vector2(28f, 28f));
            sigIcon.rectTransform.anchorMin = sigIcon.rectTransform.anchorMax = sigIcon.rectTransform.pivot = new Vector2(0f, 0.5f);
            sigIcon.rectTransform.anchoredPosition = new Vector2(2f, 0f);

            ownedLabel = EconomyHUD.CreateText("Owned", ctrlBar, 12f, LumiWorldUITheme.Text, TextAlignmentOptions.Left);
            ownedLabel.rectTransform.anchorMin = ownedLabel.rectTransform.anchorMax = ownedLabel.rectTransform.pivot = new Vector2(0f, 0.5f);
            ownedLabel.rectTransform.anchoredPosition = new Vector2(34f, 0f);
            ownedLabel.rectTransform.sizeDelta = new Vector2(126f, 34f);

            var craftRect = EconomyHUD.CreateRect("CraftBtn", ctrlBar);
            craftRect.anchorMin = craftRect.anchorMax = craftRect.pivot = new Vector2(0f, 0.5f);
            craftRect.anchoredPosition = new Vector2(162f, 0f);
            craftRect.sizeDelta = new Vector2(70f, 32f);
            var craftBtn = EconomyHUD.AddButton(craftRect, new Color(0.93f, 0.90f, 0.84f, 1f));
            craftBtn.onClick.AddListener(() =>
            {
                if (WorldBossState.TryCraftSigils(1, out string msg))
                    GameAudioManager.Instance?.PlaySuccessReward();
                setFooterFeedback?.Invoke(msg);
                RefreshControls();
            });
            var crTxt = EconomyHUD.CreateText("T", craftRect, 11.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            crTxt.text = "<b>+ Craft</b>";
            EconomyHUD.Stretch(crTxt.rectTransform);

            // Multiplier pills: x1, x10, x50, x100, MAX
            int[] presets = { 1, 10, 50, 100 };
            float xCur = 242f;
            for (int i = 0; i < presets.Length; i++)
            {
                int val = presets[i];
                var pRect = EconomyHUD.CreateRect($"Mult_{val}", ctrlBar);
                pRect.anchorMin = pRect.anchorMax = pRect.pivot = new Vector2(0f, 0.5f);
                pRect.anchoredPosition = new Vector2(xCur, 0f);
                pRect.sizeDelta = new Vector2(40f, 30f);
                var pb = EconomyHUD.AddButton(pRect, new Color(0.94f, 0.91f, 0.85f, 1f));
                pb.onClick.AddListener(() => SetBet(val));
                var pt = EconomyHUD.CreateText("T", pRect, 11f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
                pt.text = $"x{val}";
                EconomyHUD.Stretch(pt.rectTransform);
                xCur += 44f;
            }

            var maxRect = EconomyHUD.CreateRect("Mult_MAX", ctrlBar);
            maxRect.anchorMin = maxRect.anchorMax = maxRect.pivot = new Vector2(0f, 0.5f);
            maxRect.anchoredPosition = new Vector2(xCur, 0f);
            maxRect.sizeDelta = new Vector2(82f, 30f);
            var maxBtn = EconomyHUD.AddButton(maxRect, new Color(0.96f, 0.89f, 0.72f, 1f));
            maxBtn.onClick.AddListener(() => SetBet(Mathf.Max(1, WorldBossState.Data.EclipseSigils)));
            maxBtnLabel = EconomyHUD.CreateText("T", maxRect, 10.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            EconomyHUD.Stretch(maxBtnLabel.rectTransform);
            xCur += 88f;

            // - [Bet] +
            var minusRect = EconomyHUD.CreateRect("BetMinus", ctrlBar);
            minusRect.anchorMin = minusRect.anchorMax = minusRect.pivot = new Vector2(0f, 0.5f);
            minusRect.anchoredPosition = new Vector2(xCur, 0f);
            minusRect.sizeDelta = new Vector2(26f, 30f);
            EconomyHUD.AddButton(minusRect, new Color(0.92f, 0.89f, 0.83f, 1f)).onClick.AddListener(() => SetBet(currentBet - 1));
            var mTxt = EconomyHUD.CreateText("T", minusRect, 14f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            mTxt.text = "<b>-</b>"; EconomyHUD.Stretch(mTxt.rectTransform);

            betLabel = EconomyHUD.CreateText("BetVal", ctrlBar, 13f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            betLabel.rectTransform.anchorMin = betLabel.rectTransform.anchorMax = betLabel.rectTransform.pivot = new Vector2(0f, 0.5f);
            betLabel.rectTransform.anchoredPosition = new Vector2(xCur + 28f, 0f);
            betLabel.rectTransform.sizeDelta = new Vector2(44f, 30f);

            var plusRect = EconomyHUD.CreateRect("BetPlus", ctrlBar);
            plusRect.anchorMin = plusRect.anchorMax = plusRect.pivot = new Vector2(0f, 0.5f);
            plusRect.anchoredPosition = new Vector2(xCur + 74f, 0f);
            plusRect.sizeDelta = new Vector2(26f, 30f);
            EconomyHUD.AddButton(plusRect, new Color(0.92f, 0.89f, 0.83f, 1f)).onClick.AddListener(() => SetBet(currentBet + 1));
            var pTxt = EconomyHUD.CreateText("T", plusRect, 14f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            pTxt.text = "<b>+</b>"; EconomyHUD.Stretch(pTxt.rectTransform);

            // Start Battle Button
            var startRect = EconomyHUD.CreateRect("StartBattleBtn", ctrlBar);
            startRect.anchorMin = startRect.anchorMax = startRect.pivot = new Vector2(1f, 0.5f);
            startRect.anchoredPosition = new Vector2(0f, 0f);
            startRect.sizeDelta = new Vector2(112f, 36f);
            startBtn = EconomyHUD.AddButton(startRect, ColDarkPill);
            startBtn.onClick.AddListener(StartBattleRound);
            var sbTxt = EconomyHUD.CreateText("T", startRect, 13f, Color.white, TextAlignmentOptions.Center);
            sbTxt.text = "<b>Start Battle</b>";
            EconomyHUD.Stretch(sbTxt.rectTransform);

            RefreshControls();
            RestorePhaseControls();
        }

        // Trang có thể dựng lại giữa trận (nhận rương, đổi tab): đặt nút và chữ theo đúng giai đoạn đang chạy
        private void RestorePhaseControls()
        {
            startBtn.interactable = phase == BattlePhase.Idle && WorldBossState.IsWorldBossActive;
            SetRpsButtonsInteractable(phase == BattlePhase.Choosing5s);
            centerOverlayObj.SetActive(phase == BattlePhase.Countdown321 || phase == BattlePhase.Result);
            if (phase == BattlePhase.Countdown321) hintLabel.text = "<b>Boss is preparing...</b>";
            else if (phase != BattlePhase.Idle) hintLabel.text = $"<b>Boss Hint: Not {WorldBossState.ChoiceDisplayName(eliminatedHint)}!</b>";
            if (phase == BattlePhase.Result) centerOverlayText.text = $"<b>{resultBannerText}</b>";
        }

        public void SetStageVisible(bool visible)
        {
            if (stage3D != null) stage3D.SetVisible(visible);
        }

        public void Tick(float dt)
        {
            if (bossCountdownLabel != null)
            {
                var rem = WorldBossState.GetRemainingTime();
                bossCountdownLabel.text = $"<b>{rem.Days}d {rem.Hours:D2}h {rem.Minutes:D2}m {rem.Seconds:D2}s</b>  ·  +20% Storm Aura";
            }

            if (cosmicBgRect != null)
            {
                float drift = Mathf.Sin(Time.unscaledTime * 0.35f) * 24f;
                cosmicBgRect.anchoredPosition = new Vector2(drift, 0f);
            }

            if (phase == BattlePhase.Countdown321)
            {
                phaseTimer -= dt;
                int sec = Mathf.CeilToInt(phaseTimer);
                if (centerOverlayText != null)
                    centerOverlayText.text = $"<b>GET READY... {Mathf.Max(1, sec)}</b>";
                if (phaseTimer <= 0f)
                {
                    phase = BattlePhase.Choosing5s;
                    phaseTimer = 5.0f;
                    if (centerOverlayObj != null) centerOverlayObj.SetActive(false);
                    if (hintLabel != null)
                        hintLabel.text = $"<b>Boss Hint: Not {WorldBossState.ChoiceDisplayName(eliminatedHint)}!</b>";
                    SetRpsButtonsInteractable(true);
                }
            }
            else if (phase == BattlePhase.Choosing5s)
            {
                phaseTimer -= dt;
                float clamped = Mathf.Clamp(phaseTimer, 0f, 5f);
                if (timerFillRect != null) timerFillRect.anchorMax = new Vector2(clamped / 5f, 1f);
                if (timerLabel != null) timerLabel.text = $"<b>{clamped:0.0}s</b>";
                if (phaseTimer <= 0f)
                {
                    // Auto-pick one of the 2 remaining smart options if time expires
                    RpsChoice autoPick = (RpsChoice)(((int)eliminatedHint + 1) % 3);
                    OnPlayerPickRps(autoPick);
                }
            }
            else if (phase == BattlePhase.Result)
            {
                phaseTimer -= dt;
                if (phaseTimer <= 0f)
                {
                    phase = BattlePhase.Idle;
                    if (centerOverlayObj != null) centerOverlayObj.SetActive(false);
                    if (startBtn != null) startBtn.interactable = WorldBossState.IsWorldBossActive;
                    RefreshControls();
                }
            }
        }

        private void SetBet(int value)
        {
            if (phase != BattlePhase.Idle) return;
            int maxOwned = Mathf.Max(1, WorldBossState.Data.EclipseSigils);
            currentBet = Mathf.Clamp(value, 1, maxOwned);
            RefreshControls();
        }

        private void RefreshControls()
        {
            var d = WorldBossState.Data;
            if (ownedLabel != null) ownedLabel.text = $"Eclipse Sigil\n<b>Owned: {d.EclipseSigils}</b>";
            if (betLabel != null) betLabel.text = $"<b>{currentBet}</b>";
            if (maxBtnLabel != null) maxBtnLabel.text = $"<b>MAX (x{Mathf.Max(1, d.EclipseSigils)})</b>";
            if (scoreLabel != null) scoreLabel.text = $"<b>Your Score: {d.PlayerScore:N0} pts</b>";
            if (cleansingLabel != null) cleansingLabel.text = $"<b>Global Server Cleansing · {d.GlobalCleansingPercent:0.0}%</b>";
            if (cleansingFillImg != null) cleansingFillImg.fillAmount = Mathf.Clamp01(d.GlobalCleansingPercent / 100f);
        }

        private void SetRpsButtonsInteractable(bool active)
        {
            for (int i = 0; i < rpsButtons.Length; i++)
            {
                if (rpsButtons[i] != null)
                    rpsButtons[i].interactable = active;
            }
        }

        private void StartBattleRound()
        {
            if (phase != BattlePhase.Idle) return;
            if (!WorldBossState.IsWorldBossActive)
            {
                setFooterFeedback?.Invoke("The World Boss event has ended.");
                return;
            }
            if (WorldBossState.Data.EclipseSigils <= 0)
            {
                setFooterFeedback?.Invoke("No Eclipse Sigils left! Click '+ Craft' to forge +10 Sigils.");
                return;
            }
            currentBet = Mathf.Clamp(currentBet, 1, WorldBossState.Data.EclipseSigils);

            // Boss commits secret choice BEFORE player chooses -> guaranteed fair >50/50!
            WorldBossState.PrepareBossRound(out bossSecret, out eliminatedHint);
            stage3D?.PlayBreachReaction();
            GameAudioManager.Instance?.PlayClick();

            phase = BattlePhase.Countdown321;
            phaseTimer = 3.0f;
            if (startBtn != null) startBtn.interactable = false;
            if (centerOverlayObj != null) centerOverlayObj.SetActive(true);
            if (hintLabel != null) hintLabel.text = "<b>Boss is preparing...</b>";
            SetRpsButtonsInteractable(false);
        }

        private void OnPlayerPickRps(RpsChoice choice)
        {
            if (phase != BattlePhase.Choosing5s) return;
            playerPick = choice;
            SetRpsButtonsInteractable(false);

            WorldBossState.ResolveRound(playerPick, bossSecret, currentBet, out int outcome, out int pts);
            string pName = WorldBossState.ChoiceDisplayName(playerPick);
            string bName = WorldBossState.ChoiceDisplayName(bossSecret);

            if (outcome > 0)
            {
                GameAudioManager.Instance?.PlaySuccessReward();
                stage3D?.PlayBreachReaction();
                resultBannerText = $"<color=#7CFF9B>VICTORY!</color> {pName} beats {bName}  (+{pts:N0} pts)";
                setFooterFeedback?.Invoke($"Victory! +{pts:N0} World Boss Score! (x{currentBet} Sigils preserved)");
            }
            else if (outcome == 0)
            {
                GameAudioManager.Instance?.PlayClick();
                resultBannerText = $"<color=#FFE07A>DRAW!</color> Both {pName}  (Refunded +{pts:N0} pts)";
                setFooterFeedback?.Invoke($"Draw! Your x{currentBet} Sigils were refunded + {pts:N0} clash pts!");
            }
            else
            {
                GameAudioManager.Instance?.PlayClick();
                resultBannerText = $"<color=#FF8888>DEFEAT!</color> Boss chose {bName}  (-{currentBet} Sigils)";
                setFooterFeedback?.Invoke($"Boss chose {bName}! Lost {currentBet} Sigils — try again!");
            }

            if (centerOverlayObj != null) centerOverlayObj.SetActive(true);
            if (centerOverlayText != null) centerOverlayText.text = $"<b>{resultBannerText}</b>";
            phase = BattlePhase.Result;
            phaseTimer = 2.2f;
            RefreshControls();
        }

        private void ToggleLeaderboardModal()
        {
            GameAudioManager.Instance?.PlayClick();
            if (leaderboardModal != null)
            {
                UnityEngine.Object.Destroy(leaderboardModal);
                leaderboardModal = null;
                return;
            }
            if (hostStage == null) return;

            var modalRect = EconomyHUD.CreateRect("BossLeaderboardModal", hostStage);
            EconomyHUD.Stretch(modalRect);
            var dimImg = modalRect.gameObject.AddComponent<Image>();
            dimImg.color = new Color(0.06f, 0.08f, 0.14f, 0.72f);
            leaderboardModal = modalRect.gameObject;

            var card = EconomyHUD.CreateRect("LbCard", modalRect);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(620f, 470f);
            var cImg = card.gameObject.AddComponent<Image>();
            cImg.sprite = EconomyHUD.RoundedSprite;
            cImg.type = Image.Type.Sliced;
            cImg.color = LumiWorldUITheme.Window;
            LumiWorldUITheme.AddSoftElevation(card.gameObject, 6f, 0.25f);

            var title = EconomyHUD.CreateText("LbTitle", card, 17f, LumiWorldUITheme.Text, TextAlignmentOptions.Left);
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = title.rectTransform.pivot = new Vector2(0f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(20f, -14f);
            title.rectTransform.sizeDelta = new Vector2(460f, 30f);
            title.text = "<b>Top 1 - 10 Server Leaderboard & Rewards</b>";

            var closeR = EconomyHUD.CreateRect("LbClose", card);
            closeR.anchorMin = closeR.anchorMax = closeR.pivot = new Vector2(1f, 1f);
            closeR.anchoredPosition = new Vector2(-14f, -12f);
            closeR.sizeDelta = new Vector2(32f, 32f);
            var cBtn = EconomyHUD.AddButton(closeR, ColDarkPill);
            cBtn.image.sprite = EconomyHUD.CircleSprite;
            cBtn.image.type = Image.Type.Simple;
            cBtn.onClick.AddListener(ToggleLeaderboardModal);
            var ct = EconomyHUD.CreateText("X", closeR, 14f, Color.white, TextAlignmentOptions.Center);
            ct.text = "<b>X</b>"; EconomyHUD.Stretch(ct.rectTransform);

            var entries = WorldBossState.GetTop10Leaderboard();
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                var row = EconomyHUD.CreateRect($"Row_{i}", card);
                row.anchorMin = row.anchorMax = row.pivot = new Vector2(0.5f, 1f);
                row.anchoredPosition = new Vector2(0f, -54f - i * 39f);
                row.sizeDelta = new Vector2(584f, 34f);
                var rImg = row.gameObject.AddComponent<Image>();
                rImg.sprite = EconomyHUD.RoundedSprite;
                rImg.type = Image.Type.Sliced;
                rImg.color = e.IsLocalPlayer
                    ? new Color(0.99f, 0.94f, 0.78f, 1f)
                    : (i < 3 ? new Color(0.99f, 0.97f, 0.92f, 1f) : new Color(0.96f, 0.95f, 0.92f, 1f));

                var rk = EconomyHUD.CreateText("Rk", row, 12.5f, i < 3 ? ColGold : LumiWorldUITheme.Text, TextAlignmentOptions.Left);
                rk.rectTransform.anchorMin = rk.rectTransform.anchorMax = rk.rectTransform.pivot = new Vector2(0f, 0.5f);
                rk.rectTransform.anchoredPosition = new Vector2(12f, 0f);
                rk.rectTransform.sizeDelta = new Vector2(180f, 26f);
                rk.text = $"<b>#{e.Rank}  {e.PlayerName}</b>";

                var sc = EconomyHUD.CreateText("Sc", row, 12f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
                sc.rectTransform.anchorMin = sc.rectTransform.anchorMax = sc.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                sc.rectTransform.anchoredPosition = new Vector2(-40f, 0f);
                sc.rectTransform.sizeDelta = new Vector2(110f, 26f);
                sc.text = $"<b>{e.Score:N0} pts</b>";

                var rw = EconomyHUD.CreateText("Rw", row, 11f, LumiWorldUITheme.Muted, TextAlignmentOptions.Right);
                rw.rectTransform.anchorMin = rw.rectTransform.anchorMax = rw.rectTransform.pivot = new Vector2(1f, 0.5f);
                rw.rectTransform.anchoredPosition = new Vector2(-12f, 0f);
                rw.rectTransform.sizeDelta = new Vector2(246f, 26f);
                rw.text = e.RewardSummary;
            }
        }
    }
}
