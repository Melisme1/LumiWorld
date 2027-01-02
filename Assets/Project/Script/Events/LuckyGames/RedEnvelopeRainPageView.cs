using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using LumiWorld.Acs;

namespace LumiWorld.Events.LuckyGames
{
    /// <summary>
    /// 30-second "Than Tai Red Envelope Rain" minigame inside EventCenterUI:
    /// - God of Wealth flies left/right on a golden cloud across the top sky dropping Red & Gold envelopes
    /// - Fall speed scales inversely with remaining time: 30-20s (1x) -> 20-10s (2x) -> 10-0s (3x!)
    /// - Clicking envelopes catches Coins (highest %), Biome, Special, and Common Creature cards
    /// - 1 play/day saved realtime + Claim Summary Modal delivering all real cards to Hand!
    /// </summary>
    public sealed class RedEnvelopeRainPageView
    {
        private static readonly Color ColDarkPill = new Color(0.16f, 0.16f, 0.18f, 1f);
        private static readonly Color ColGold = new Color(0.92f, 0.65f, 0.18f, 1f);
        private static readonly Color ColGreen = new Color(0.32f, 0.64f, 0.34f, 1f);
        private static readonly Color ColCrimson = new Color(0.80f, 0.20f, 0.18f, 1f);

        private sealed class FallingEnvelope
        {
            public RectTransform Rect;
            public bool IsGold;
            public float Speed;
            public float SwayPhase;
        }

        private sealed class PopLabel
        {
            public RectTransform Rect;
            public TextMeshProUGUI Txt;
            public float Life;
        }

        private RectTransform arenaRect;
        private RectTransform thanTaiRect;
        private TextMeshProUGUI timerText;
        private TextMeshProUGUI speedBadgeText;
        private TextMeshProUGUI caughtText;
        private Button startBtn;
        private TextMeshProUGUI startLabel;
        private TextMeshProUGUI startDescription;
        private GameObject startOverlay;

        private bool isPlaying;
        private float timeRemaining;
        private float spawnTimer;
        private float thanTaiPhase;
        private int caughtCount;
        private int earnedCoins;
        private readonly List<CardData> earnedCards = new List<CardData>();
        private readonly List<FallingEnvelope> activeEnvelopes = new List<FallingEnvelope>();
        private readonly List<PopLabel> popLabels = new List<PopLabel>();

        private Action<string> setFooterFeedback;
        private Action requestRebuild;

        private static Sprite sprThanTai, sprRedEnv, sprGoldEnv;

        private static void EnsureSprites()
        {
            if (sprThanTai == null) sprThanTai = Resources.Load<Sprite>("Events/LuckyGames/ThanTai_Cloud");
            if (sprRedEnv == null) sprRedEnv = Resources.Load<Sprite>("Events/LuckyGames/LiXi_Red");
            if (sprGoldEnv == null) sprGoldEnv = Resources.Load<Sprite>("Events/LuckyGames/LiXi_Gold");
        }

        public void Build(RectTransform parent, Action<string> footerCallback, Action rebuildCallback)
        {
            EnsureSprites();
            setFooterFeedback = footerCallback;
            requestRebuild = rebuildCallback;
            ClearActiveDrops();
            isPlaying = false;

            // 1. Header Pill + Live Timer + Speed Pill + Score
            var hdr = EconomyHUD.CreateRect("RainHdr", parent);
            hdr.anchorMin = hdr.anchorMax = hdr.pivot = new Vector2(0f, 1f);
            hdr.anchoredPosition = new Vector2(0f, -4f);
            hdr.sizeDelta = new Vector2(316f, 38f);
            var hImg = hdr.gameObject.AddComponent<Image>();
            hImg.sprite = LumiWorldUITheme.GetCapsuleSprite(38);
            hImg.type = Image.Type.Sliced;
            hImg.color = ColCrimson;
            var ht = EconomyHUD.CreateText("T", hdr, 15f, Color.white, TextAlignmentOptions.Center);
            ht.text = "<b>Lucky Envelope Rain · 30s</b>";
            EconomyHUD.Stretch(ht.rectTransform);

            var statusBar = EconomyHUD.CreateRect("StatusBar", parent);
            statusBar.anchorMin = statusBar.anchorMax = statusBar.pivot = new Vector2(0.5f, 1f);
            statusBar.anchoredPosition = new Vector2(0f, -50f);
            statusBar.sizeDelta = new Vector2(726f, 36f);
            var sbImg = statusBar.gameObject.AddComponent<Image>();
            sbImg.sprite = EconomyHUD.RoundedSprite;
            sbImg.type = Image.Type.Sliced;
            sbImg.color = Color.white;

            timerText = EconomyHUD.CreateText("Timer", statusBar, 13.5f, ColCrimson, TextAlignmentOptions.Left);
            timerText.rectTransform.anchorMin = timerText.rectTransform.anchorMax = timerText.rectTransform.pivot = new Vector2(0f, 0.5f);
            timerText.rectTransform.anchoredPosition = new Vector2(14f, 0f);
            timerText.rectTransform.sizeDelta = new Vector2(170f, 26f);
            timerText.text = "<b>Time: 30.0s</b>";

            speedBadgeText = EconomyHUD.CreateText("Speed", statusBar, 12.5f, ColGold, TextAlignmentOptions.Center);
            speedBadgeText.rectTransform.anchorMin = speedBadgeText.rectTransform.anchorMax = speedBadgeText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            speedBadgeText.rectTransform.sizeDelta = new Vector2(200f, 26f);
            speedBadgeText.text = "<b>Speed: 1x (Normal)</b>";

            caughtText = EconomyHUD.CreateText("Caught", statusBar, 13f, LumiWorldUITheme.Text, TextAlignmentOptions.Right);
            caughtText.rectTransform.anchorMin = caughtText.rectTransform.anchorMax = caughtText.rectTransform.pivot = new Vector2(1f, 0.5f);
            caughtText.rectTransform.anchoredPosition = new Vector2(-14f, 0f);
            caughtText.rectTransform.sizeDelta = new Vector2(260f, 26f);
            caughtText.text = $"Caught: <b>0</b>  ·  Best: <b>{RedEnvelopeRainState.Data.BestCatchCount}</b>";

            // 2. Festive Sky Arena where Than Tai flies on his cloud & drops Red/Gold Envelopes!
            arenaRect = EconomyHUD.CreateRect("ThanTaiArena", parent);
            arenaRect.anchorMin = arenaRect.anchorMax = arenaRect.pivot = new Vector2(0.5f, 1f);
            arenaRect.anchoredPosition = new Vector2(0f, -94f);
            arenaRect.sizeDelta = new Vector2(726f, 412f);
            var aImg = arenaRect.gameObject.AddComponent<Image>();
            aImg.sprite = EconomyHUD.RoundedSprite;
            aImg.type = Image.Type.Sliced;
            aImg.color = new Color(0.99f, 0.93f, 0.80f, 1f);
            arenaRect.gameObject.AddComponent<RectMask2D>();

            // Subtle festive crimson top sky accent
            var skyBand = EconomyHUD.CreateRect("SkyBand", arenaRect);
            skyBand.anchorMin = new Vector2(0f, 0.65f);
            skyBand.anchorMax = new Vector2(1f, 1f);
            skyBand.offsetMin = skyBand.offsetMax = Vector2.zero;
            skyBand.gameObject.AddComponent<Image>().color = new Color(0.96f, 0.84f, 0.66f, 0.55f);

            // God of Wealth (Than Tai) flying on golden cloud at top!
            thanTaiRect = EconomyHUD.CreateRect("ThanTaiOnCloud", arenaRect);
            thanTaiRect.anchorMin = thanTaiRect.anchorMax = thanTaiRect.pivot = new Vector2(0.5f, 1f);
            thanTaiRect.anchoredPosition = new Vector2(0f, -10f);
            thanTaiRect.sizeDelta = new Vector2(116f, 116f);
            var ttImg = thanTaiRect.gameObject.AddComponent<Image>();
            ttImg.sprite = sprThanTai;
            ttImg.preserveAspect = true;
            ttImg.raycastTarget = false;

            // Start Overlay (1 Play Per Day realtime!)
            bool canPlay = RedEnvelopeRainState.CanPlayToday();
            var ov = EconomyHUD.CreateRect("StartOverlay", arenaRect);
            ov.anchorMin = ov.anchorMax = ov.pivot = new Vector2(0.5f, 0.5f);
            ov.anchoredPosition = new Vector2(0f, -44f);
            ov.sizeDelta = new Vector2(450f, 186f);
            var ovBg = ov.gameObject.AddComponent<Image>();
            ovBg.sprite = EconomyHUD.RoundedSprite;
            ovBg.type = Image.Type.Sliced;
            ovBg.color = new Color(1f, 0.98f, 0.94f, 0.96f);
            LumiWorldUITheme.AddSoftElevation(ov.gameObject, 5f, 0.22f);
            startOverlay = ov.gameObject;

            // Concise title only (no wall of text)
            var desc = EconomyHUD.CreateText("Desc", ov, 15.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            startDescription = desc;
            desc.rectTransform.anchorMin = new Vector2(0f, 0.72f);
            desc.rectTransform.anchorMax = new Vector2(1f, 0.96f);
            desc.rectTransform.offsetMin = new Vector2(16f, 0f);
            desc.rectTransform.offsetMax = new Vector2(-16f, 0f);
            desc.text = canPlay
                ? "<b>Catch Falling Lucky Envelopes!</b>"
                : "<b>Played Today — Come Back Tomorrow!</b>";

            // Reward preview icon row (Coins, Biome Card, Special Card, Creature Card)
            var iconRow = EconomyHUD.CreateRect("RewardIconRow", ov);
            iconRow.anchorMin = new Vector2(0.08f, 0.36f);
            iconRow.anchorMax = new Vector2(0.92f, 0.72f);
            iconRow.offsetMin = Vector2.zero;
            iconRow.offsetMax = Vector2.zero;
            var hlg = iconRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 18f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            Sprite sprCoin = Resources.Load<Sprite>("UI/Icons/coin") ?? Resources.Load<Sprite>("Icons/coin") ?? EconomyHUD.CoinSprite;
            Sprite sprBiome = EventRewardGrantHelper.FindCardByIdOrName("leafwood")?.cardImage
                              ?? EventRewardGrantHelper.PickRandomCardByCategory(CardCategoryFilter.BiomeCard)?.cardImage;
            Sprite sprSpecial = EventRewardGrantHelper.FindCardByIdOrName("rain")?.cardImage
                                ?? EventRewardGrantHelper.PickRandomCardByCategory(CardCategoryFilter.SpecialCard)?.cardImage;
            Sprite sprCreature = EventRewardGrantHelper.FindCardByIdOrName("fernkin")?.cardImage
                                 ?? EventRewardGrantHelper.PickRandomCardByCategory(CardCategoryFilter.CommonCreature)?.cardImage;

            CreateRewardPreviewIcon(iconRow, sprCoin, "Coins");
            CreateRewardPreviewIcon(iconRow, sprBiome, "Biome");
            CreateRewardPreviewIcon(iconRow, sprSpecial, "Special");
            CreateRewardPreviewIcon(iconRow, sprCreature, "Creature");

            var sRect = EconomyHUD.CreateRect("StartBtn", ov);
            sRect.anchorMin = sRect.anchorMax = sRect.pivot = new Vector2(0.5f, 0f);
            sRect.anchoredPosition = new Vector2(0f, 18f);
            sRect.sizeDelta = new Vector2(210f, 44f);
            bool canPlayOrClaim = canPlay || RedEnvelopeRainState.HasPending;
            startBtn = EconomyHUD.AddButton(sRect, canPlayOrClaim ? ColCrimson : LumiWorldUITheme.Disabled);
            startBtn.interactable = canPlayOrClaim;
            startBtn.onClick.AddListener(() =>
            {
                if (RedEnvelopeRainState.HasPending) ShowClaimModal("Lucky Rain Rewards");
                else StartMinigame();
            });
            startLabel = EconomyHUD.CreateText("T", sRect, 14.5f, Color.white, TextAlignmentOptions.Center);
            startLabel.text = canPlay ? "<b>Start 30s Rain!</b>" : "<b>Played Today</b>";
            EconomyHUD.Stretch(startLabel.rectTransform);
            // Ván trước bị đóng giữa chừng: cho nhận phần đã hứng được
            if (RedEnvelopeRainState.HasPending) ShowClaimModal("Lucky Rain Rewards");
        }

        private static void CreateRewardPreviewIcon(RectTransform parent, Sprite sprite, string label)
        {
            var slot = EconomyHUD.CreateRect("Reward_" + label, parent);
            slot.sizeDelta = new Vector2(68f, 64f);

            var icoRt = EconomyHUD.CreateRect("Icon", slot);
            icoRt.anchorMin = icoRt.anchorMax = icoRt.pivot = new Vector2(0.5f, 1f);
            icoRt.anchoredPosition = new Vector2(0f, -2f);
            icoRt.sizeDelta = new Vector2(44f, 44f);
            var img = icoRt.gameObject.AddComponent<Image>();
            img.sprite = sprite != null ? sprite : EconomyHUD.CoinSprite;
            img.preserveAspect = true;
            img.raycastTarget = false;

            var lbl = EconomyHUD.CreateText("Label", slot, 11f, new Color(0.38f, 0.36f, 0.33f, 1f), TextAlignmentOptions.Center);
            lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            lbl.rectTransform.anchorMax = new Vector2(1f, 0f);
            lbl.rectTransform.pivot = new Vector2(0.5f, 0f);
            lbl.rectTransform.anchoredPosition = new Vector2(0f, 0f);
            lbl.rectTransform.sizeDelta = new Vector2(0f, 18f);
            lbl.text = label;
        }

        private void StartMinigame()
        {
            if (isPlaying || !RedEnvelopeRainState.CanPlayToday()) return;
            GameAudioManager.Instance?.PlayClick();
            ClearActiveDrops();
            isPlaying = true;
            timeRemaining = 30.0f;
            spawnTimer = 0.1f;
            caughtCount = 0;
            earnedCoins = 0;
            earnedCards.Clear();
            RedEnvelopeRainState.MarkPlayedToday();
            if (startOverlay != null) startOverlay.SetActive(false);
        }

        public void Tick(float dt)
        {
            // Than Tai floats gently on his cloud even before Start!
            if (thanTaiRect != null)
            {
                float speedMult = isPlaying ? GetCurrentSpeedMultiplier() : 0.7f;
                thanTaiPhase += dt * (1.25f + speedMult * 0.55f);
                float tx = Mathf.Sin(thanTaiPhase) * 265f;
                float ty = -10f + Mathf.Sin(thanTaiPhase * 2.2f) * 6f;
                thanTaiRect.anchoredPosition = new Vector2(tx, ty);
            }

            UpdatePopLabels(dt);
            if (!isPlaying || arenaRect == null) return;

            timeRemaining = Mathf.Max(0f, timeRemaining - dt);
            float mult = GetCurrentSpeedMultiplier();

            if (timerText != null) timerText.text = $"<b>Time: {timeRemaining:0.0}s</b>";
            if (speedBadgeText != null)
            {
                speedBadgeText.text = mult >= 3f
                    ? "<color=#C62828><b>FEVER SPEED: 3x!!</b></color>"
                    : (mult >= 2f ? "<color=#D97706><b>FAST SPEED: 2x!</b></color>" : "<b>Speed: 1x (Normal)</b>");
            }

            // Spawn falling Red / Gold envelopes directly from Than Tai's position!
            spawnTimer -= dt;
            if (spawnTimer <= 0f)
            {
                SpawnEnvelopeFromThanTai(mult);
                spawnTimer = mult >= 3f ? 0.25f : (mult >= 2f ? 0.42f : 0.68f);
            }

            // Move falling envelopes downward
            for (int i = activeEnvelopes.Count - 1; i >= 0; i--)
            {
                var env = activeEnvelopes[i];
                if (env.Rect == null) { activeEnvelopes.RemoveAt(i); continue; }

                env.SwayPhase += dt * 3.2f;
                Vector2 pos = env.Rect.anchoredPosition;
                pos.y -= env.Speed * dt;
                pos.x += Mathf.Sin(env.SwayPhase) * 26f * dt;
                env.Rect.anchoredPosition = pos;

                if (pos.y < -430f)
                {
                    UnityEngine.Object.Destroy(env.Rect.gameObject);
                    activeEnvelopes.RemoveAt(i);
                }
            }

            if (timeRemaining <= 0f)
                FinishMinigame();
        }

        private float GetCurrentSpeedMultiplier()
        {
            if (timeRemaining <= 10f) return 3.0f; // 10-0s -> 3x speed!
            if (timeRemaining <= 20f) return 2.0f; // 20-10s -> 2x speed!
            return 1.0f;                           // 30-20s -> 1x normal speed
        }

        private void SpawnEnvelopeFromThanTai(float speedMult)
        {
            bool isGold = UnityEngine.Random.value < 0.28f;
            var r = EconomyHUD.CreateRect("FallingEnv", arenaRect);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 1f);
            float spawnX = (thanTaiRect != null ? thanTaiRect.anchoredPosition.x : 0f) + UnityEngine.Random.Range(-42f, 42f);
            spawnX = Mathf.Clamp(spawnX, -310f, 310f);
            r.anchoredPosition = new Vector2(spawnX, -86f);
            r.sizeDelta = isGold ? new Vector2(58f, 70f) : new Vector2(52f, 64f);

            var img = r.gameObject.AddComponent<Image>();
            img.sprite = isGold ? sprGoldEnv : sprRedEnv;
            img.preserveAspect = true;

            var env = new FallingEnvelope
            {
                Rect = r,
                IsGold = isGold,
                Speed = 135f * speedMult * UnityEngine.Random.Range(0.92f, 1.12f),
                SwayPhase = UnityEngine.Random.Range(0f, 6.28f)
            };

            var btn = r.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => OnEnvelopeClicked(env));
            activeEnvelopes.Add(env);
        }

        private void OnEnvelopeClicked(FallingEnvelope env)
        {
            if (!isPlaying || env == null || env.Rect == null) return;

            Vector2 popPos = env.Rect.anchoredPosition;
            activeEnvelopes.Remove(env);
            UnityEngine.Object.Destroy(env.Rect.gameObject);

            caughtCount++;
            RedEnvelopeRainState.RollEnvelopeDrop(env.IsGold, out int coins, out CardData card);
            RedEnvelopeRainState.AddCatch(caughtCount, coins, card);
            GameAudioManager.Instance?.PlaySuccessReward();

            string popText;
            if (card != null)
            {
                earnedCards.Add(card);
                string cname = !string.IsNullOrEmpty(card.cardName) ? card.cardName : card.name;
                popText = $"+1 {cname}!";
            }
            else
            {
                earnedCoins += coins;
                popText = $"+{coins} Coins!";
            }

            SpawnPopLabel(popPos, popText, card != null ? ColCrimson : ColGold);
            if (caughtText != null)
                caughtText.text = $"Caught: <b>{caughtCount}</b>  ·  Coins: <b>{earnedCoins}</b>  ·  Cards: <b>{earnedCards.Count}</b>";
        }

        private void SpawnPopLabel(Vector2 pos, string text, Color col)
        {
            if (arenaRect == null) return;
            var r = EconomyHUD.CreateRect("Pop", arenaRect);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 1f);
            r.anchoredPosition = pos;
            r.sizeDelta = new Vector2(160f, 26f);
            var t = EconomyHUD.CreateText("T", r, 13f, col, TextAlignmentOptions.Center);
            t.text = $"<b>{text}</b>";
            t.raycastTarget = false;
            EconomyHUD.Stretch(t.rectTransform);
            popLabels.Add(new PopLabel { Rect = r, Txt = t, Life = 0.75f });
        }

        private void UpdatePopLabels(float dt)
        {
            for (int i = popLabels.Count - 1; i >= 0; i--)
            {
                var p = popLabels[i];
                p.Life -= dt;
                if (p.Life <= 0f || p.Rect == null)
                {
                    if (p.Rect != null) UnityEngine.Object.Destroy(p.Rect.gameObject);
                    popLabels.RemoveAt(i);
                    continue;
                }
                p.Rect.anchoredPosition += new Vector2(0f, 44f * dt);
            }
        }

        private void FinishMinigame()
        {
            isPlaying = false;
            ClearActiveDrops();
            GameAudioManager.Instance?.PlaySuccessReward();
            ShowClaimModal("Lucky Rain Complete!");
        }

        private void ShowClaimModal(string title)
        {
            var reward = RedEnvelopeRainState.Data;
            int coins = reward.PendingCoins, cards = reward.PendingCardIds.Count;
            if (RedEnvelopeRainState.HasPending)
            {
                startOverlay.SetActive(true);
                startDescription.text = "<b>Lucky Rain Rewards</b>";
                startLabel.text = "<b>Claim</b>";
                startBtn.interactable = true;
            }
            EventRewardGrantHelper.ShowClaimableRewardModal(title,
                $"Rewards: <b>+{coins:N0} Coins</b> & <b>{cards} Card(s)</b>.\nClick Claim to receive directly into your Hand!",
                sprGoldEnv, "Claim to Hand", () =>
                {
                    if (reward != RedEnvelopeRainState.Data) return;
                    bool done = RedEnvelopeRainState.TryGrantPending();
                    setFooterFeedback?.Invoke(done ? $"Claimed +{coins:N0} Coins & {cards} Card(s) to Hand!" : EventRewardGrantHelper.LuckyRewardPendingMessage);
                    if (done) requestRebuild?.Invoke();
                });
        }

        private void ClearActiveDrops()
        {
            for (int i = 0; i < activeEnvelopes.Count; i++)
                if (activeEnvelopes[i].Rect != null) UnityEngine.Object.Destroy(activeEnvelopes[i].Rect.gameObject);
            activeEnvelopes.Clear();
            for (int i = 0; i < popLabels.Count; i++)
                if (popLabels[i].Rect != null) UnityEngine.Object.Destroy(popLabels[i].Rect.gameObject);
            popLabels.Clear();
        }
    }
}
