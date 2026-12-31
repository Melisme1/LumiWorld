using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using LumiWorld.Acs;

namespace LumiWorld.Events.Mailbox
{
    /// <summary>
    /// Player Mailbox window (opened from Settings -> Account -> Mailbox or Giftcode Redeemed popup).
    /// Displays mails with visual item icons, Claim / Claim All / Delete Claimed actions.
    /// </summary>
    public sealed class PlayerMailboxUI : MonoBehaviour
    {
        private static PlayerMailboxUI instance;

        private static readonly Color ColDarkPill = new Color(0.16f, 0.16f, 0.18f, 1f);
        private static readonly Color ColGreen = new Color(0.32f, 0.64f, 0.34f, 1f);
        private static readonly Color ColCrimson = new Color(0.78f, 0.22f, 0.18f, 1f);
        private static readonly Color ColWarmCard = new Color(1f, 0.99f, 0.96f, 1f);

        private GameObject window;
        private RectTransform listContent;
        private TextMeshProUGUI emptyLabel;
        private TextMeshProUGUI feedbackLabel;

        public static void OpenOrCreate()
        {
            if (instance == null)
            {
                var go = new GameObject("PlayerMailboxUI");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<PlayerMailboxUI>();
            }
            instance.Open();
        }

        private void OnEnable()
        {
            PlayerMailboxState.Changed += RefreshListIfOpen;
        }

        private void OnDisable()
        {
            PlayerMailboxState.Changed -= RefreshListIfOpen;
        }

        private void RefreshListIfOpen()
        {
            if (window != null && window.activeSelf)
                RebuildMailList();
        }

        public void Open()
        {
            if (window == null) BuildWindow();
            window.SetActive(true);
            window.transform.SetAsLastSibling();
            if (feedbackLabel != null) feedbackLabel.text = "";
            RebuildMailList();
            GameAudioManager.Instance?.PlayClick();
        }

        public void Close()
        {
            if (window != null) window.SetActive(false);
        }

        private void BuildWindow()
        {
            var canvasGo = new GameObject("PlayerMailboxCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 560;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            window = canvasGo;

            var dim = EconomyHUD.CreateRect("Dim", (RectTransform)canvasGo.transform);
            EconomyHUD.Stretch(dim);
            dim.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.06f, 0.10f, 0.65f);

            var panel = EconomyHUD.CreateRect("Panel", (RectTransform)canvasGo.transform);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(680f, 520f);
            var pImg = panel.gameObject.AddComponent<Image>();
            pImg.sprite = EconomyHUD.RoundedSprite;
            pImg.type = Image.Type.Sliced;
            pImg.color = LumiWorldUITheme.Window;
            LumiWorldUITheme.AddSoftElevation(panel.gameObject, 8f, 0.28f);

            // Title Pill
            var hdr = EconomyHUD.CreateRect("TitlePill", panel);
            hdr.anchorMin = hdr.anchorMax = hdr.pivot = new Vector2(0f, 1f);
            hdr.anchoredPosition = new Vector2(20f, -16f);
            hdr.sizeDelta = new Vector2(260f, 38f);
            var hImg = hdr.gameObject.AddComponent<Image>();
            hImg.sprite = LumiWorldUITheme.GetCapsuleSprite(38);
            hImg.type = Image.Type.Sliced;
            hImg.color = ColDarkPill;
            var ht = EconomyHUD.CreateText("T", hdr, 15.5f, Color.white, TextAlignmentOptions.Center);
            ht.text = "<b>Player Mailbox</b>";
            EconomyHUD.Stretch(ht.rectTransform);

            // Claim All & Delete Claimed buttons
            var claimAllR = EconomyHUD.CreateRect("ClaimAllBtn", panel);
            claimAllR.anchorMin = claimAllR.anchorMax = claimAllR.pivot = new Vector2(1f, 1f);
            claimAllR.anchoredPosition = new Vector2(-188f, -17f);
            claimAllR.sizeDelta = new Vector2(114f, 34f);
            var caBtn = EconomyHUD.AddButton(claimAllR, ColGreen);
            caBtn.onClick.AddListener(() =>
            {
                if (PlayerMailboxState.ClaimAllMails(out string msg) > 0)
                {
                    GameAudioManager.Instance?.PlaySuccessReward();
                    EventRewardGrantHelper.ShowRewardPopup("All Mail Claimed!", msg);
                }
                if (feedbackLabel != null) feedbackLabel.text = msg;
                RebuildMailList();
            });
            var cat = EconomyHUD.CreateText("T", claimAllR, 12f, Color.white, TextAlignmentOptions.Center);
            cat.text = "<b>Claim All</b>"; EconomyHUD.Stretch(cat.rectTransform);

            var delR = EconomyHUD.CreateRect("DeleteReadBtn", panel);
            delR.anchorMin = delR.anchorMax = delR.pivot = new Vector2(1f, 1f);
            delR.anchoredPosition = new Vector2(-62f, -17f);
            delR.sizeDelta = new Vector2(118f, 34f);
            var delBtn = EconomyHUD.AddButton(delR, new Color(0.88f, 0.85f, 0.78f, 1f));
            delBtn.onClick.AddListener(() =>
            {
                int rem = PlayerMailboxState.DeleteClaimedMails();
                GameAudioManager.Instance?.PlayClick();
                if (feedbackLabel != null) feedbackLabel.text = rem > 0 ? $"Deleted {rem} claimed mail(s)." : "No claimed mails to delete.";
                RebuildMailList();
            });
            var dt = EconomyHUD.CreateText("T", delR, 11.5f, LumiWorldUITheme.Text, TextAlignmentOptions.Center);
            dt.text = "<b>Delete Read</b>"; EconomyHUD.Stretch(dt.rectTransform);

            // Close X
            var closeR = EconomyHUD.CreateRect("CloseBtn", panel);
            closeR.anchorMin = closeR.anchorMax = closeR.pivot = new Vector2(1f, 1f);
            closeR.anchoredPosition = new Vector2(-16f, -16f);
            closeR.sizeDelta = new Vector2(36f, 36f);
            var cBtn = EconomyHUD.AddButton(closeR, ColCrimson);
            cBtn.onClick.AddListener(Close);
            var ct = EconomyHUD.CreateText("X", closeR, 16f, Color.white, TextAlignmentOptions.Center);
            ct.text = "<b>X</b>"; EconomyHUD.Stretch(ct.rectTransform);

            // Scrollable Mail List
            var scrollR = EconomyHUD.CreateRect("MailScroll", panel);
            scrollR.anchorMin = Vector2.zero;
            scrollR.anchorMax = Vector2.one;
            scrollR.offsetMin = new Vector2(18f, 40f);
            scrollR.offsetMax = new Vector2(-18f, -68f);
            var sr = scrollR.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic;

            var vp = EconomyHUD.CreateRect("Viewport", scrollR);
            EconomyHUD.Stretch(vp);
            vp.gameObject.AddComponent<Image>().color = new Color(0.95f, 0.92f, 0.86f, 1f);
            vp.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            sr.viewport = vp;

            listContent = EconomyHUD.CreateRect("Content", vp);
            listContent.anchorMin = new Vector2(0f, 1f);
            listContent.anchorMax = new Vector2(1f, 1f);
            listContent.pivot = new Vector2(0.5f, 1f);
            listContent.sizeDelta = new Vector2(0f, 400f);
            sr.content = listContent;

            emptyLabel = EconomyHUD.CreateText("Empty", scrollR, 14f, LumiWorldUITheme.Muted, TextAlignmentOptions.Center);
            EconomyHUD.Stretch(emptyLabel.rectTransform);
            emptyLabel.text = "Your Mailbox is empty.\nRedeem a Giftcode in the Event Center to receive rewards here!";

            feedbackLabel = EconomyHUD.CreateText("Feedback", panel, 12.5f, new Color(0.18f, 0.50f, 0.24f, 1f), TextAlignmentOptions.Center);
            feedbackLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            feedbackLabel.rectTransform.anchorMax = new Vector2(1f, 0f);
            feedbackLabel.rectTransform.pivot = new Vector2(0.5f, 0f);
            feedbackLabel.rectTransform.anchoredPosition = new Vector2(0f, 10f);
            feedbackLabel.rectTransform.sizeDelta = new Vector2(-36f, 22f);
        }

        private void RebuildMailList()
        {
            if (listContent == null) return;
            EconomyHUD.ClearChildren(listContent);

            var mails = PlayerMailboxState.Data.Mails;
            if (emptyLabel != null) emptyLabel.gameObject.SetActive(mails.Count == 0);

            float rowH = 112f;
            float spacing = 10f;
            listContent.sizeDelta = new Vector2(0f, Mathf.Max(390f, mails.Count * (rowH + spacing) + 16f));

            for (int i = 0; i < mails.Count; i++)
            {
                var m = mails[i];
                var card = EconomyHUD.CreateRect($"Mail_{i}", listContent);
                card.anchorMin = new Vector2(0f, 1f);
                card.anchorMax = new Vector2(1f, 1f);
                card.pivot = new Vector2(0.5f, 1f);
                card.anchoredPosition = new Vector2(0f, -10f - i * (rowH + spacing));
                card.sizeDelta = new Vector2(-20f, rowH);
                var bg = card.gameObject.AddComponent<Image>();
                bg.sprite = EconomyHUD.RoundedSprite;
                bg.type = Image.Type.Sliced;
                bg.color = m.IsClaimed ? new Color(0.92f, 0.94f, 0.91f, 1f) : ColWarmCard;

                var title = EconomyHUD.CreateText("Title", card, 14f, LumiWorldUITheme.Text, TextAlignmentOptions.TopLeft);
                title.rectTransform.anchorMin = new Vector2(0f, 1f);
                title.rectTransform.anchorMax = new Vector2(1f, 1f);
                title.rectTransform.pivot = new Vector2(0.5f, 1f);
                title.rectTransform.anchoredPosition = new Vector2(0f, -10f);
                title.rectTransform.sizeDelta = new Vector2(-148f, 24f);
                var sentDate = new DateTime(m.CreatedUtcTicks, DateTimeKind.Utc).ToLocalTime();
                title.text = $"<b>{m.Title}</b>  <size=11><color=#7A7267>· {m.Sender} · {sentDate:dd/MM HH:mm}</color></size>";

                // Render visual item attachment icons + labels
                if (m.Attachments != null)
                {
                    for (int a = 0; a < m.Attachments.Count && a < 4; a++)
                    {
                        var att = m.Attachments[a];
                        var slot = EconomyHUD.CreateRect($"Att_{a}", card);
                        slot.anchorMin = slot.anchorMax = slot.pivot = new Vector2(0f, 0f);
                        slot.anchoredPosition = new Vector2(14f + a * 124f, 12f);
                        slot.sizeDelta = new Vector2(116f, 60f);
                        var sBg = slot.gameObject.AddComponent<Image>();
                        sBg.sprite = EconomyHUD.RoundedSprite;
                        sBg.type = Image.Type.Sliced;
                        sBg.color = new Color(0.96f, 0.94f, 0.89f, 1f);

                        var icR = EconomyHUD.CreateRect("Ic", slot);
                        icR.anchorMin = icR.anchorMax = icR.pivot = new Vector2(0f, 0.5f);
                        icR.anchoredPosition = new Vector2(8f, 0f);
                        icR.sizeDelta = new Vector2(40f, 40f);
                        var icImg = icR.gameObject.AddComponent<Image>();
                        icImg.sprite = PlayerMailboxState.ResolveAttachmentSprite(att);
                        icImg.preserveAspect = true;

                        var lbl = EconomyHUD.CreateText("L", slot, 10f, LumiWorldUITheme.Text, TextAlignmentOptions.Left);
                        lbl.rectTransform.anchorMin = Vector2.zero;
                        lbl.rectTransform.anchorMax = Vector2.one;
                        lbl.rectTransform.offsetMin = new Vector2(52f, 4f);
                        lbl.rectTransform.offsetMax = new Vector2(-4f, -4f);
                        lbl.text = $"<b>{att.DisplayLabel}</b>";
                    }
                }

                // Individual Claim Button
                var btnR = EconomyHUD.CreateRect("ClaimBtn", card);
                btnR.anchorMin = btnR.anchorMax = btnR.pivot = new Vector2(1f, 0.5f);
                btnR.anchoredPosition = new Vector2(-14f, 0f);
                btnR.sizeDelta = new Vector2(104f, 38f);
                var btn = EconomyHUD.AddButton(btnR, m.IsClaimed ? LumiWorldUITheme.Disabled : ColGreen);
                btn.interactable = !m.IsClaimed;
                string idCap = m.MailId;
                btn.onClick.AddListener(() =>
                {
                    if (PlayerMailboxState.TryClaimMail(idCap, out string msg, out Sprite spr))
                    {
                        GameAudioManager.Instance?.PlaySuccessReward();
                        EventRewardGrantHelper.ShowRewardPopup("Rewards Received!", $"{msg}\nAdded directly to your Hand / Wallet!", spr);
                        if (feedbackLabel != null) feedbackLabel.text = msg;
                        RebuildMailList();
                    }
                });
                var bt = EconomyHUD.CreateText("T", btnR, 12.5f, Color.white, TextAlignmentOptions.Center);
                bt.text = m.IsClaimed ? "<b>Claimed</b>" : "<b>Claim</b>";
                EconomyHUD.Stretch(bt.rectTransform);
            }
        }
    }
}
