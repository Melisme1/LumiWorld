using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using LumiWorld.Acs;
using LumiWorld.Events.Mailbox;

namespace LumiWorld.Events.Giftcode
{
    /// <summary>
    /// Giftcode Redemption page inside EventCenterUI:
    /// - Clean input field + Redeem button
    /// - On success, displays a visual popup showing EVERY item image & label
    ///   and confirms delivery to Settings -> Account -> Mailbox (with a 1-tap Open Mailbox button!).
    /// </summary>
    public sealed class GiftcodePageView
    {
        private static readonly Color ColDarkPill = new Color(0.16f, 0.16f, 0.18f, 1f);
        private static readonly Color ColGold = new Color(0.90f, 0.63f, 0.18f, 1f);
        private static readonly Color ColGreen = new Color(0.32f, 0.64f, 0.34f, 1f);
        private static readonly Color ColCrimson = new Color(0.78f, 0.22f, 0.18f, 1f);

        private TMP_InputField codeInput;
        private TextMeshProUGUI statusText;
        private Button redeemBtn;
        private GameObject redeemedModal;
        private RectTransform hostStage;
        private MonoBehaviour hostMono;
        private Action closeEventCenter;

        public void Build(RectTransform parent, MonoBehaviour runner, Action closeCenterCallback)
        {
            hostStage = parent;
            hostMono = runner;
            closeEventCenter = closeCenterCallback;

            // Header Pill
            var hdr = EconomyHUD.CreateRect("GiftHdr", parent);
            hdr.anchorMin = hdr.anchorMax = hdr.pivot = new Vector2(0f, 1f);
            hdr.anchoredPosition = new Vector2(0f, -4f);
            hdr.sizeDelta = new Vector2(300f, 38f);
            var hImg = hdr.gameObject.AddComponent<Image>();
            hImg.sprite = LumiWorldUITheme.GetCapsuleSprite(38);
            hImg.type = Image.Type.Sliced;
            hImg.color = ColDarkPill;
            var ht = EconomyHUD.CreateText("T", hdr, 15.5f, Color.white, TextAlignmentOptions.Center);
            ht.text = "<b>Redeem Giftcode</b>";
            EconomyHUD.Stretch(ht.rectTransform);

            // Center Card
            var card = EconomyHUD.CreateRect("GiftCard", parent);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = new Vector2(0f, -14f);
            card.sizeDelta = new Vector2(640f, 380f);
            var cImg = card.gameObject.AddComponent<Image>();
            cImg.sprite = EconomyHUD.RoundedSprite;
            cImg.type = Image.Type.Sliced;
            cImg.color = Color.white;
            LumiWorldUITheme.AddSoftElevation(card.gameObject, 4f, 0.16f);

            var iconR = EconomyHUD.CreateRect("GiftIcon", card);
            iconR.anchorMin = iconR.anchorMax = iconR.pivot = new Vector2(0.5f, 1f);
            iconR.anchoredPosition = new Vector2(0f, -24f);
            iconR.sizeDelta = new Vector2(78f, 78f);
            var icImg = iconR.gameObject.AddComponent<Image>();
            icImg.sprite = Resources.Load<Sprite>("Events/LuckyGames/Icon_Giftcode_Ticket");
            icImg.preserveAspect = true;

            var title = EconomyHUD.CreateText("Title", card, 17f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -106f);
            title.rectTransform.sizeDelta = new Vector2(-40f, 52f);
            title.text = "<b>Enter Your LumiWorld Giftcode</b>\n<size=12><color=#7A7267>Redeemed rewards are delivered straight to your Mailbox (Settings -> Account -> Mailbox).</color></size>";

            // Rounded TMP_InputField
            var inputBg = EconomyHUD.CreateRect("CodeInputBg", card);
            inputBg.anchorMin = inputBg.anchorMax = inputBg.pivot = new Vector2(0.5f, 0.5f);
            inputBg.anchoredPosition = new Vector2(-62f, -16f);
            inputBg.sizeDelta = new Vector2(360f, 48f);
            var inImg = inputBg.gameObject.AddComponent<Image>();
            inImg.sprite = EconomyHUD.RoundedSprite;
            inImg.type = Image.Type.Sliced;
            inImg.color = new Color(0.96f, 0.94f, 0.90f, 1f);

            var textArea = EconomyHUD.CreateRect("TextArea", inputBg);
            EconomyHUD.Stretch(textArea);
            textArea.offsetMin = new Vector2(16f, 6f);
            textArea.offsetMax = new Vector2(-16f, -6f);
            textArea.gameObject.AddComponent<RectMask2D>();

            var ph = EconomyHUD.CreateText("Placeholder", textArea, 14f, new Color(0.55f, 0.52f, 0.48f, 0.85f), TextAlignmentOptions.MidlineLeft);
            EconomyHUD.Stretch(ph.rectTransform);
            ph.text = "Enter code (e.g. LUMI2026)...";

            var valTxt = EconomyHUD.CreateText("Text", textArea, 15f, LumiWorldUITheme.Text, TextAlignmentOptions.MidlineLeft);
            EconomyHUD.Stretch(valTxt.rectTransform);

            codeInput = inputBg.gameObject.AddComponent<TMP_InputField>();
            codeInput.textViewport = textArea;
            codeInput.textComponent = valTxt;
            codeInput.placeholder = ph;
            codeInput.characterLimit = 32;
            codeInput.contentType = TMP_InputField.ContentType.Alphanumeric;

            // Redeem Button
            var btnR = EconomyHUD.CreateRect("RedeemBtn", card);
            btnR.anchorMin = btnR.anchorMax = btnR.pivot = new Vector2(0.5f, 0.5f);
            btnR.anchoredPosition = new Vector2(194f, -16f);
            btnR.sizeDelta = new Vector2(132f, 48f);
            redeemBtn = EconomyHUD.AddButton(btnR, ColGold);
            redeemBtn.onClick.AddListener(OnRedeemClicked);
            var bt = EconomyHUD.CreateText("T", btnR, 15f, Color.white, TextAlignmentOptions.Center);
            bt.text = "<b>Redeem</b>";
            EconomyHUD.Stretch(bt.rectTransform);

            // Status Feedback Line
            statusText = EconomyHUD.CreateText("Status", card, 13f, ColCrimson, TextAlignmentOptions.Center);
            statusText.rectTransform.anchorMin = new Vector2(0f, 0f);
            statusText.rectTransform.anchorMax = new Vector2(1f, 0f);
            statusText.rectTransform.pivot = new Vector2(0.5f, 0f);
            statusText.rectTransform.anchoredPosition = new Vector2(0f, 44f);
            statusText.rectTransform.sizeDelta = new Vector2(-40f, 34f);
        }

        private void OnRedeemClicked()
        {
            if (codeInput == null) return;
            GameAudioManager.Instance?.PlayClick();
            if (redeemBtn != null) redeemBtn.interactable = false;
            if (statusText != null)
            {
                statusText.color = LumiWorldUITheme.Muted;
                statusText.text = "Checking Giftcode...";
            }

            GiftcodeState.RedeemAsync(hostMono, codeInput.text, (ok, message, attachments) =>
            {
                if (redeemBtn != null) redeemBtn.interactable = true;
                if (!ok)
                {
                    if (statusText != null)
                    {
                        statusText.color = ColCrimson;
                        statusText.text = message;
                    }
                    return;
                }

                GameAudioManager.Instance?.PlaySuccessReward();
                if (codeInput != null) codeInput.text = "";
                if (statusText != null)
                {
                    statusText.color = ColGreen;
                    statusText.text = "Giftcode redeemed! Rewards sent to your Mailbox!";
                }
                ShowRedeemedItemsPopup(message, attachments);
            });
        }

        private void ShowRedeemedItemsPopup(string title, List<MailAttachment> attachments)
        {
            if (redeemedModal != null) UnityEngine.Object.Destroy(redeemedModal);
            if (hostStage == null) return;

            var ov = EconomyHUD.CreateRect("GiftRedeemedModal", hostStage);
            EconomyHUD.Stretch(ov);
            ov.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.06f, 0.10f, 0.72f);
            redeemedModal = ov.gameObject;

            var box = EconomyHUD.CreateRect("Box", ov);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(500f, 300f);
            var bImg = box.gameObject.AddComponent<Image>();
            bImg.sprite = EconomyHUD.RoundedSprite;
            bImg.type = Image.Type.Sliced;
            bImg.color = LumiWorldUITheme.Window;
            LumiWorldUITheme.AddSoftElevation(box.gameObject, 8f, 0.28f);

            var hdr = EconomyHUD.CreateText("Hdr", box, 18f, ColGreen, TextAlignmentOptions.Center);
            hdr.rectTransform.anchorMin = new Vector2(0f, 1f);
            hdr.rectTransform.anchorMax = new Vector2(1f, 1f);
            hdr.rectTransform.pivot = new Vector2(0.5f, 1f);
            hdr.rectTransform.anchoredPosition = new Vector2(0f, -18f);
            hdr.rectTransform.sizeDelta = new Vector2(-24f, 30f);
            hdr.text = $"<b>{title}</b>";

            var sub = EconomyHUD.CreateText("Sub", box, 12.5f, LumiWorldUITheme.Muted, TextAlignmentOptions.Center);
            sub.rectTransform.anchorMin = new Vector2(0f, 1f);
            sub.rectTransform.anchorMax = new Vector2(1f, 1f);
            sub.rectTransform.pivot = new Vector2(0.5f, 1f);
            sub.rectTransform.anchoredPosition = new Vector2(0f, -48f);
            sub.rectTransform.sizeDelta = new Vector2(-24f, 24f);
            sub.text = "Rewards sent to your <b>Mailbox</b> (Settings -> Account -> Mailbox):";

            // Visual Item Icons Row
            int count = attachments != null ? Mathf.Min(4, attachments.Count) : 0;
            float spacing = 112f;
            float startX = -((count - 1) * spacing) * 0.5f;
            for (int i = 0; i < count; i++)
            {
                var att = attachments[i];
                var itemBox = EconomyHUD.CreateRect($"Item_{i}", box);
                itemBox.anchorMin = itemBox.anchorMax = itemBox.pivot = new Vector2(0.5f, 0.5f);
                itemBox.anchoredPosition = new Vector2(startX + i * spacing, 4f);
                itemBox.sizeDelta = new Vector2(100f, 110f);
                var ibBg = itemBox.gameObject.AddComponent<Image>();
                ibBg.sprite = EconomyHUD.RoundedSprite;
                ibBg.type = Image.Type.Sliced;
                ibBg.color = Color.white;

                var icR = EconomyHUD.CreateRect("Ic", itemBox);
                icR.anchorMin = icR.anchorMax = icR.pivot = new Vector2(0.5f, 0.64f);
                icR.sizeDelta = new Vector2(58f, 58f);
                var icImg = icR.gameObject.AddComponent<Image>();
                icImg.sprite = PlayerMailboxState.ResolveAttachmentSprite(att);
                icImg.preserveAspect = true;

                var lbl = EconomyHUD.CreateText("L", itemBox, 10.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Bottom);
                lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
                lbl.rectTransform.anchorMax = new Vector2(1f, 0f);
                lbl.rectTransform.pivot = new Vector2(0.5f, 0f);
                lbl.rectTransform.anchoredPosition = new Vector2(0f, 6f);
                lbl.rectTransform.sizeDelta = new Vector2(-8f, 26f);
                lbl.text = $"<b>{att.DisplayLabel}</b>";
            }

            // Single Centered OK Button (Mailbox is opened exclusively via Settings -> Account -> Mailbox!)
            var okR = EconomyHUD.CreateRect("OkBtn", box);
            okR.anchorMin = okR.anchorMax = okR.pivot = new Vector2(0.5f, 0f);
            okR.anchoredPosition = new Vector2(0f, 18f);
            okR.sizeDelta = new Vector2(150f, 40f);
            var okBtn = EconomyHUD.AddButton(okR, ColDarkPill);
            okBtn.onClick.AddListener(() =>
            {
                GameAudioManager.Instance?.PlayClick();
                if (redeemedModal != null) UnityEngine.Object.Destroy(redeemedModal);
                redeemedModal = null;
            });
            var ot = EconomyHUD.CreateText("T", okR, 13.5f, Color.white, TextAlignmentOptions.Center);
            ot.text = "<b>OK</b>"; EconomyHUD.Stretch(ot.rectTransform);
        }
    }
}
