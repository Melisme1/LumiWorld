using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using LumiWorld.Acs;

namespace LumiWorld.Events.LuckyGames
{
    /// <summary>
    /// Interactive 10-Slice Lucky Wheel UI inside EventCenterUI:
    /// - Left: Spinning circular wheel with pointer & SPIN button
    /// - Right: 2 Daily Realtime Tasks (Daily Login + 15-Minute Playtime) to earn 2 spins/day
    /// - Short Claim Modal on every task & spin result delivering real cards directly to Hand!
    /// </summary>
    public sealed class LuckyWheelPageView
    {
        private static readonly Color ColDarkPill = new Color(0.16f, 0.16f, 0.18f, 1f);
        private static readonly Color ColGold = new Color(0.92f, 0.65f, 0.18f, 1f);
        private static readonly Color ColGreen = new Color(0.32f, 0.64f, 0.34f, 1f);
        private static readonly Color ColCrimson = new Color(0.80f, 0.22f, 0.18f, 1f);

        private RectTransform wheelDiskRect;
        private Button spinBtn;
        private TextMeshProUGUI spinLabel;
        private TextMeshProUGUI spinCountText;
        private TextMeshProUGUI playTimerText;
        private Button play15mBtn;
        private TextMeshProUGUI play15mBtnText;

        private bool isSpinning;
        private float spinElapsed;
        private const float SpinDuration = 3.6f;
        private float startAngle;
        private float targetAngle;
        private int pendingSlice;

        private Action<string> setFooterFeedback;
        private Action requestRebuild;

        public void Build(RectTransform parent, Action<string> footerCallback, Action rebuildCallback)
        {
            setFooterFeedback = footerCallback;
            requestRebuild = rebuildCallback;

            var d = LuckyWheelState.Data;

            // Header
            var hdr = EconomyHUD.CreateRect("WheelHdr", parent);
            hdr.anchorMin = hdr.anchorMax = hdr.pivot = new Vector2(0f, 1f);
            hdr.anchoredPosition = new Vector2(0f, -4f);
            hdr.sizeDelta = new Vector2(310f, 38f);
            var hImg = hdr.gameObject.AddComponent<Image>();
            hImg.sprite = LumiWorldUITheme.GetCapsuleSprite(38);
            hImg.type = Image.Type.Sliced;
            hImg.color = ColDarkPill;
            var ht = EconomyHUD.CreateText("T", hdr, 15.5f, Color.white, TextAlignmentOptions.Center);
            ht.text = "<b>Lucky Wheel · Daily Spins</b>";
            EconomyHUD.Stretch(ht.rectTransform);

            // LEFT: Circular 10-Slice Wheel Stage
            var wheelStage = EconomyHUD.CreateRect("WheelStage", parent);
            wheelStage.anchorMin = wheelStage.anchorMax = wheelStage.pivot = new Vector2(0f, 0.5f);
            wheelStage.anchoredPosition = new Vector2(10f, -18f);
            wheelStage.sizeDelta = new Vector2(380f, 440f);

            wheelDiskRect = EconomyHUD.CreateRect("WheelDisk", wheelStage);
            wheelDiskRect.anchorMin = wheelDiskRect.anchorMax = wheelDiskRect.pivot = new Vector2(0.5f, 0.5f);
            wheelDiskRect.anchoredPosition = new Vector2(0f, 14f);
            wheelDiskRect.sizeDelta = new Vector2(356f, 356f);
            var wImg = wheelDiskRect.gameObject.AddComponent<Image>();
            wImg.sprite = Resources.Load<Sprite>("Events/LuckyGames/Wheel_Base");
            wImg.preserveAspect = true;
            wheelDiskRect.localRotation = Quaternion.Euler(0f, 0f, startAngle);

            // Place vibrant real icons + compact labels onto each of the 10 rotating slices!
            Sprite leafSpr = EventRewardGrantHelper.FindCardByIdOrName("leafwood")?.cardImage ?? Resources.Load<Sprite>("UI_Icon_card/Leafwood");
            Sprite weatherSpr = EventRewardGrantHelper.FindCardByIdOrName("rain")?.cardImage ?? Resources.Load<Sprite>("UI_Icon_card/Icon_PhaseFlip_Day");
            Sprite[] sliceIcons =
            {
                null, // 0: Lose Turn (crisp red X)
                Resources.Load<Sprite>("Events/LuckyGames/Icon_LuckyWheel"), // 1: +1 Spin
                EconomyHUD.CoinSprite,                                       // 2: 500 Coins
                Resources.Load<Sprite>("CreatureAvatars/01_Spriglide"),      // 3: Common Creature
                leafSpr,                                                     // 4: Biome Card
                weatherSpr,                                                  // 5: Weather Card
                Resources.Load<Sprite>("Events/Tet2026/Event_Icon_Shield"),  // 6: Special Card
                EconomyHUD.CoinSprite,                                       // 7: 1,000 Coins Jackpot
                Resources.Load<Sprite>("CreatureAvatars/Avatar_Eclipsar"),   // 8: Epic Card
                Resources.Load<Sprite>("CreatureAvatars/Avatar_Auroradon")   // 9: Legend Card
            };

            for (int i = 0; i < LuckyWheelState.Slices.Length; i++)
            {
                float degFromTop = i * 36f; // clockwise
                float rad = (90f - degFromTop) * Mathf.Deg2Rad;

                var slotR = EconomyHUD.CreateRect($"SliceSlot_{i}", wheelDiskRect);
                slotR.anchorMin = slotR.anchorMax = slotR.pivot = new Vector2(0.5f, 0.5f);
                slotR.anchoredPosition = new Vector2(Mathf.Cos(rad) * 116f, Mathf.Sin(rad) * 116f);
                slotR.sizeDelta = new Vector2(56f, 56f);
                slotR.localRotation = Quaternion.Euler(0f, 0f, -degFromTop);

                if (sliceIcons[i] != null)
                {
                    var icR = EconomyHUD.CreateRect("Ic", slotR);
                    icR.anchorMin = icR.anchorMax = icR.pivot = new Vector2(0.5f, 0.62f);
                    icR.anchoredPosition = Vector2.zero;
                    icR.sizeDelta = new Vector2(34f, 34f);
                    var icImg = icR.gameObject.AddComponent<Image>();
                    icImg.sprite = sliceIcons[i];
                    icImg.preserveAspect = true;
                    icImg.raycastTarget = false;
                }
                else
                {
                    var xTxt = EconomyHUD.CreateText("X", slotR, 22f, ColCrimson, TextAlignmentOptions.Center);
                    xTxt.rectTransform.anchorMin = xTxt.rectTransform.anchorMax = xTxt.rectTransform.pivot = new Vector2(0.5f, 0.64f);
                    xTxt.rectTransform.sizeDelta = new Vector2(34f, 34f);
                    xTxt.text = "<b>X</b>";
                    xTxt.raycastTarget = false;
                }

                var lt = EconomyHUD.CreateText("T", slotR, 8.2f, i >= 8 ? Color.white : LumiWorldUITheme.Text, TextAlignmentOptions.Bottom);
                lt.rectTransform.anchorMin = new Vector2(0f, 0f);
                lt.rectTransform.anchorMax = new Vector2(1f, 0f);
                lt.rectTransform.pivot = new Vector2(0.5f, 0f);
                lt.rectTransform.anchoredPosition = new Vector2(0f, 1f);
                lt.rectTransform.sizeDelta = new Vector2(14f, 16f);
                lt.text = $"<b>{LuckyWheelState.Slices[i].ShortLabel}</b>";
                lt.raycastTarget = false;
            }

            // Top Pointer Arrow
            var ptr = EconomyHUD.CreateRect("Pointer", wheelStage);
            ptr.anchorMin = ptr.anchorMax = ptr.pivot = new Vector2(0.5f, 1f);
            ptr.anchoredPosition = new Vector2(0f, -12f);
            ptr.sizeDelta = new Vector2(36f, 52f);
            var ptrImg = ptr.gameObject.AddComponent<Image>();
            ptrImg.sprite = Resources.Load<Sprite>("Events/LuckyGames/Wheel_Pointer");
            ptrImg.preserveAspect = true;
            ptrImg.raycastTarget = false;

            // Center SPIN Button (EXACT same anchor, pivot & position as wheelDiskRect!)
            var spinRect = EconomyHUD.CreateRect("SpinBtn", wheelStage);
            spinRect.anchorMin = spinRect.anchorMax = spinRect.pivot = new Vector2(0.5f, 0.5f);
            spinRect.anchoredPosition = new Vector2(0f, 14f);
            spinRect.sizeDelta = new Vector2(64f, 64f);
            bool canSpinOrClaim = d.HasPendingPrize || d.SpinsAvailable > 0;
            spinBtn = EconomyHUD.AddButton(spinRect, canSpinOrClaim ? ColCrimson : LumiWorldUITheme.Disabled);
            spinBtn.image.sprite = EconomyHUD.CircleSprite;
            spinBtn.image.type = Image.Type.Simple;
            spinBtn.interactable = !isSpinning && canSpinOrClaim;
            spinBtn.onClick.AddListener(OnSpinClicked);
            spinLabel = EconomyHUD.CreateText("T", spinRect, 14f, Color.white, TextAlignmentOptions.Center);
            spinLabel.text = "<b>SPIN</b>";
            EconomyHUD.Stretch(spinLabel.rectTransform);

            spinCountText = EconomyHUD.CreateText("SpinsLeft", wheelStage, 14f, LumiWorldUITheme.Text, TextAlignmentOptions.Bottom);
            spinCountText.rectTransform.anchorMin = new Vector2(0f, 0f);
            spinCountText.rectTransform.anchorMax = new Vector2(1f, 0f);
            spinCountText.rectTransform.pivot = new Vector2(0.5f, 0f);
            spinCountText.rectTransform.anchoredPosition = new Vector2(0f, 10f);
            spinCountText.rectTransform.sizeDelta = new Vector2(0f, 26f);
            spinCountText.text = $"Spins Available: <color=#C62828><b>{d.SpinsAvailable}</b></color>";

            // RIGHT: 2 Daily Tasks to Earn 2 Spins/Day
            var taskPanel = EconomyHUD.CreateRect("WheelTasks", parent);
            taskPanel.anchorMin = taskPanel.anchorMax = taskPanel.pivot = new Vector2(1f, 0.5f);
            taskPanel.anchoredPosition = new Vector2(-4f, -18f);
            taskPanel.sizeDelta = new Vector2(322f, 420f);
            var tpImg = taskPanel.gameObject.AddComponent<Image>();
            tpImg.sprite = EconomyHUD.RoundedSprite;
            tpImg.type = Image.Type.Sliced;
            tpImg.color = Color.white;
            LumiWorldUITheme.AddSoftElevation(taskPanel.gameObject, 3f, 0.14f);

            var tTitle = EconomyHUD.CreateText("TT", taskPanel, 15f, LumiWorldUITheme.Text, TextAlignmentOptions.TopLeft);
            tTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            tTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            tTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            tTitle.rectTransform.anchoredPosition = new Vector2(0f, -16f);
            tTitle.rectTransform.sizeDelta = new Vector2(-28f, 48f);
            tTitle.text = "<b>Daily Spin Quests (2/Day)</b>\n<size=11.5>Complete both tasks daily for 2 Free Spins!</size>";

            // Task 1: Daily Login
            BuildTaskCard(taskPanel, -86f, "1. Daily Login", "Log in to LumiWorld today",
                d.ClaimedLoginSpin ? "Claimed" : "Claim +1 Spin",
                !d.ClaimedLoginSpin,
                () =>
                {
                    if (LuckyWheelState.TryClaimLoginSpin(out string msg))
                    {
                        GameAudioManager.Instance?.PlaySuccessReward();
                        EventRewardGrantHelper.ShowRewardPopup("Spin Earned!", msg, Resources.Load<Sprite>("Events/LuckyGames/Icon_LuckyWheel"));
                        setFooterFeedback?.Invoke(msg);
                        requestRebuild?.Invoke();
                    }
                }, out _, out _, out _);

            // Task 2: Play 15 Minutes Realtime
            BuildTaskCard(taskPanel, -210f, "2. Play 15 Minutes", "",
                d.ClaimedPlay15mSpin ? "Claimed" : (LuckyWheelState.CanClaimPlay15mSpin ? "Claim +1 Spin" : "In Progress"),
                LuckyWheelState.CanClaimPlay15mSpin,
                () =>
                {
                    if (LuckyWheelState.TryClaimPlay15mSpin(out string msg))
                    {
                        GameAudioManager.Instance?.PlaySuccessReward();
                        EventRewardGrantHelper.ShowRewardPopup("Spin Earned!", msg, Resources.Load<Sprite>("Events/LuckyGames/Icon_LuckyWheel"));
                        setFooterFeedback?.Invoke(msg);
                        requestRebuild?.Invoke();
                    }
                }, out playTimerText, out play15mBtn, out play15mBtnText);

            RefreshPlaytimeLabel();
            // Lần trước tắt game khi chưa bấm nhận: hiện lại đúng phần thưởng đó
            if (!isSpinning && d.HasPendingPrize) ShowPrizeModal(d.PendingSlice);
        }

        private void ShowPrizeModal(int slice)
        {
            LuckyWheelState.DescribePrize(slice, out string title, out string detail, out Sprite icon);
            bool pending = LuckyWheelState.Data.HasPendingPrize;
            var reward = LuckyWheelState.Data;
            if (pending && spinBtn != null)
            {
                spinLabel.text = "<b>Claim</b>";
                spinBtn.interactable = true;
            }
            if (pending) GameAudioManager.Instance?.PlaySuccessReward();
            EventRewardGrantHelper.ShowClaimableRewardModal(title, detail, icon, pending ? "Claim" : "OK", () =>
            {
                if (reward != LuckyWheelState.Data) return;
                if (pending && !LuckyWheelState.TryGrantPendingPrize())
                {
                    if (reward.HasPendingPrize) setFooterFeedback?.Invoke(EventRewardGrantHelper.LuckyRewardPendingMessage);
                    return;
                }
                setFooterFeedback?.Invoke(title);
                requestRebuild?.Invoke();
            });
        }

        private void BuildTaskCard(RectTransform parent, float yPos, string title, string sub, string btnText, bool ready,
            Action onClick, out TextMeshProUGUI subLbl, out Button outBtn, out TextMeshProUGUI outBtnTxt)
        {
            var card = EconomyHUD.CreateRect("TaskCard", parent);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 1f);
            card.anchoredPosition = new Vector2(0f, yPos);
            card.sizeDelta = new Vector2(292f, 108f);
            var bg = card.gameObject.AddComponent<Image>();
            bg.sprite = EconomyHUD.RoundedSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.97f, 0.95f, 0.90f, 1f);

            var t1 = EconomyHUD.CreateText("T1", card, 13.5f, LumiWorldUITheme.Text, TextAlignmentOptions.TopLeft);
            t1.rectTransform.anchorMin = new Vector2(0f, 1f);
            t1.rectTransform.anchorMax = new Vector2(1f, 1f);
            t1.rectTransform.pivot = new Vector2(0.5f, 1f);
            t1.rectTransform.anchoredPosition = new Vector2(0f, -10f);
            t1.rectTransform.sizeDelta = new Vector2(-24f, 22f);
            t1.text = $"<b>{title}</b>";

            subLbl = EconomyHUD.CreateText("Sub", card, 12f, LumiWorldUITheme.Muted, TextAlignmentOptions.TopLeft);
            subLbl.rectTransform.anchorMin = new Vector2(0f, 1f);
            subLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            subLbl.rectTransform.pivot = new Vector2(0.5f, 1f);
            subLbl.rectTransform.anchoredPosition = new Vector2(0f, -34f);
            subLbl.rectTransform.sizeDelta = new Vector2(-24f, 22f);
            subLbl.text = sub;

            var bR = EconomyHUD.CreateRect("Btn", card);
            bR.anchorMin = bR.anchorMax = bR.pivot = new Vector2(0.5f, 0f);
            bR.anchoredPosition = new Vector2(0f, 10f);
            bR.sizeDelta = new Vector2(256f, 34f);
            outBtn = EconomyHUD.AddButton(bR, ready ? ColGreen : LumiWorldUITheme.Disabled);
            outBtn.interactable = ready;
            outBtn.onClick.AddListener(() => onClick?.Invoke());
            outBtnTxt = EconomyHUD.CreateText("BT", bR, 12.5f, Color.white, TextAlignmentOptions.Center);
            outBtnTxt.text = $"<b>{btnText}</b>";
            EconomyHUD.Stretch(outBtnTxt.rectTransform);
        }

        private void OnSpinClicked()
        {
            if (isSpinning) return;
            if (LuckyWheelState.Data.HasPendingPrize) { ShowPrizeModal(LuckyWheelState.Data.PendingSlice); return; }
            if (!LuckyWheelState.TryConsumeSpinAndRollSlice(out pendingSlice)) return;

            GameAudioManager.Instance?.PlayClick();
            isSpinning = true;
            spinElapsed = 0f;
            if (spinBtn != null) spinBtn.interactable = false;
            if (spinCountText != null)
                spinCountText.text = $"Spins Available: <color=#C62828><b>{LuckyWheelState.Data.SpinsAvailable}</b></color>";

            // Pointer is at top (0 deg). Slice i is at clockwise angle i*36 on the wheel,
            // so rotating Z positively by +i*36 aligns Slice i directly under the top pointer!
            float currentMod = startAngle % 360f;
            float desiredAlign = pendingSlice * 36f;
            float delta = desiredAlign - currentMod;
            if (delta < 0f) delta += 360f;
            targetAngle = startAngle + 360f * 5f + delta + UnityEngine.Random.Range(-10f, 10f);
        }

        public void Tick(float unscaledDt)
        {
            RefreshPlaytimeLabel();

            if (!isSpinning || wheelDiskRect == null) return;
            spinElapsed += unscaledDt;
            float p = Mathf.Clamp01(spinElapsed / SpinDuration);
            // Smooth cubic ease-out deceleration
            float ease = 1f - Mathf.Pow(1f - p, 3f);
            float curAng = Mathf.Lerp(startAngle, targetAngle, ease);
            wheelDiskRect.localRotation = Quaternion.Euler(0f, 0f, curAng);

            if (p >= 1f)
            {
                isSpinning = false;
                startAngle = curAng % 360f;
                ShowPrizeModal(pendingSlice);
            }
        }

        private void RefreshPlaytimeLabel()
        {
            var d = LuckyWheelState.Data;
            if (playTimerText != null)
            {
                var cur = TimeSpan.FromSeconds(Mathf.Min(LuckyWheelState.RequiredPlaySeconds, d.PlayedSecondsToday));
                playTimerText.text = d.ClaimedPlay15mSpin
                    ? "<color=#2E7D32><b>Completed (15:00 / 15:00)</b></color>"
                    : $"Realtime Playtime: <b>{cur.Minutes:D2}:{cur.Seconds:D2} / 15:00</b>";
            }
            if (play15mBtn != null && !d.ClaimedPlay15mSpin && LuckyWheelState.CanClaimPlay15mSpin && !play15mBtn.interactable)
            {
                play15mBtn.interactable = true;
                if (play15mBtn.image != null) play15mBtn.image.color = ColGreen;
                if (play15mBtnText != null) play15mBtnText.text = "<b>Claim +1 Spin</b>";
            }
        }
    }
}
