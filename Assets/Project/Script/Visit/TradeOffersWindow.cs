using System;
using System.Collections.Generic;
using System.Globalization;
using LumiWorld.Acs;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// "Trade offers" window on your own island, opened from the trade button in the top-right bar.
/// Tab "Offers to you": offers other players sent you (Accept / Decline).
/// Tab "Your offers": offers you sent (Cancel). Cards received arrive in the hand through the inbox.
/// Esc or the X button closes it.
/// </summary>
public class TradeOffersWindow : MonoBehaviour
{
    private const float Width = 640f;
    private const float Height = 560f;
    private const float RowHeight = 96f;
    private const float RowGap = 10f;
    private const float ListTop = 126f;
    private const float FooterHeight = 48f;

    private enum Tab { Incoming = 0, Outgoing = 1 }
    private enum Tone { Muted, Success, Error }

    private RectTransform panel;
    private TextMeshProUGUI status;
    private RectTransform content;
    private RectTransform emptyState;
    private TextMeshProUGUI emptyText;
    private readonly Image[] tabBg = new Image[2];
    private readonly Image[] tabIcon = new Image[2];
    private readonly TextMeshProUGUI[] tabLabel = new TextMeshProUGUI[2];
    private readonly Shadow[] tabShadow = new Shadow[2];

    private Tab tab = Tab.Incoming;
    private List<TradeDto> incoming = new List<TradeDto>();
    private List<TradeDto> outgoing = new List<TradeDto>();
    private bool busy;

    public bool IsOpen => gameObject.activeSelf;

    public static TradeOffersWindow Open(TradeOffersWindow existing, Transform parent)
    {
        TradeOffersWindow window = existing != null ? existing : Build(parent);
        window.SetStatus(string.Empty, Tone.Muted);
        window.gameObject.SetActive(true);
        window.transform.SetAsLastSibling();
        // Lets the camera ignore input behind the window while it is open.
        EconomyHUD.RegisterWindow(window.gameObject);
        window.Refresh();
        return window;
    }

    public void Close()
    {
        gameObject.SetActive(false);
        EconomyHUD.MarkWindowClosed();
    }

    private void OnDestroy() => EconomyHUD.UnregisterWindow(gameObject);

    private int seenOffers;
    private void Update()
    {
        if (!busy && IsOpen && GameSession.Ready && seenOffers != PlayerLiveUpdates.Offers) Refresh();
        float scale = LumiWorldUITheme.ComputeResponsiveModalScale(transform, Width, Height);
        panel.localScale = new Vector3(scale, scale, 1f);

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !GameDialogUI.IsAnyOpen) Close();
    }

    // =========================================================
    // DATA
    // =========================================================

    public void Refresh()
    {
        seenOffers = PlayerLiveUpdates.Offers;
        ShowEmpty("Loading offers...");
        TradeSync.Incoming(list => { incoming = list ?? new List<TradeDto>(); Rebuild(); },
            message => { if (tab == Tab.Incoming) { ShowEmpty("Could not load offers."); SetStatus(message, Tone.Error); } });
        TradeSync.Outgoing(list => { outgoing = list ?? new List<TradeDto>(); Rebuild(); },
            message => { if (tab == Tab.Outgoing) { ShowEmpty("Could not load offers."); SetStatus(message, Tone.Error); } });
    }

    private void SwitchTab(Tab next)
    {
        tab = next;
        Rebuild();
    }

    private void Rebuild()
    {
        if (!IsOpen) return;
        tabLabel[0].text = $"Offers to you ({incoming.Count})";
        tabLabel[1].text = $"Your offers ({outgoing.Count})";
        for (int i = 0; i < 2; i++)
            LumiWorldUITheme.SetSubTabActive(tabBg[i], tabIcon[i], tabLabel[i], tabShadow[i], i == (int)tab, darkActivePill: false);

        EconomyHUD.ClearChildren(content);
        List<TradeDto> trades = tab == Tab.Incoming ? incoming : outgoing;
        if (trades.Count == 0)
        {
            ShowEmpty(tab == Tab.Incoming
                ? "No offers are waiting for you."
                : "You have no open offers. Visit an island and use Trade cards to propose one.");
            return;
        }

        emptyState.gameObject.SetActive(false);
        for (int i = 0; i < trades.Count; i++) BuildRow(trades[i], i);
        content.sizeDelta = new Vector2(0f, trades.Count * (RowHeight + RowGap));
    }

    private void ShowEmpty(string message)
    {
        EconomyHUD.ClearChildren(content);
        content.sizeDelta = Vector2.zero;
        emptyText.text = message;
        emptyState.gameObject.SetActive(true);
    }

    // =========================================================
    // ROWS
    // =========================================================

    private void BuildRow(TradeDto trade, int index)
    {
        bool mine = tab == Tab.Outgoing;
        Image row = LumiWorldUITheme.CreateRoundedSurface(content, "Trade" + index, LumiWorldUITheme.Surface, LumiWorldUITheme.Edge,
            radius: 14, borderThickness: 1.2f, shadowDepth: 1.5f, shadowAlpha: 0.08f, raycastTarget: true);
        RectTransform rt = row.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -index * (RowHeight + RowGap));
        rt.sizeDelta = new Vector2(0f, RowHeight);

        // What you receive on the left, what you give on the right of the arrows.
        string receiveId = mine ? trade.requestCardId : trade.offerCardId;
        int receiveCount = mine ? trade.requestCount : trade.offerCount;
        string giveId = mine ? trade.offerCardId : trade.requestCardId;
        int giveCount = mine ? trade.offerCount : trade.requestCount;

        CardThumb(rt, "Receive", receiveId, receiveCount, 12f);
        SwapArrows(rt, 70f);
        CardThumb(rt, "Give", giveId, giveCount, 96f);

        const float textX = 156f, buttonsWidth = 116f;
        float textWidth = Width - 48f - textX - buttonsWidth - 10f;
        string who = mine ? "To " + trade.toName : trade.fromName;
        TextMeshProUGUI name = LumiWorldUITheme.CreateLabel(rt, "Who", who, 15.5f, LumiWorldUITheme.Text, headingFont: true);
        LumiWorldUITheme.PlaceTopLeft(name.rectTransform, textX, 12f, textWidth, 22f);

        TextMeshProUGUI deal = LumiWorldUITheme.CreateLabel(rt, "Deal",
            $"You get {receiveCount} {CardName(receiveId)}  ·  You give {giveCount} {CardName(giveId)}",
            12.5f, LumiWorldUITheme.Text, wrap: true);
        LumiWorldUITheme.PlaceTopLeft(deal.rectTransform, textX, 36f, textWidth, 34f);

        string giveCardId = CardTradeIds.ToCardId(giveId);
        int held = giveCardId != null ? HandCards.Count(giveCardId) : 0;
        bool enough = mine || held >= giveCount;
        string note = mine ? "Waiting for an answer · " + Age(trade.createdAt)
            : enough ? $"You have {held} {CardName(giveId)} · {Age(trade.createdAt)}"
            : $"You need {giveCount} {CardName(giveId)}, you have {held}";
        TextMeshProUGUI sub = LumiWorldUITheme.CreateLabel(rt, "Note", note, 11.5f,
            enough ? LumiWorldUITheme.Muted : LumiWorldUITheme.Error);
        LumiWorldUITheme.PlaceTopLeft(sub.rectTransform, textX, 70f, textWidth, 16f);

        if (mine)
        {
            Button cancel = LumiWorldUITheme.CreatePillButton(rt, "Cancel", "Cancel", null, false, 13.5f,
                () => CancelOffer(trade), out _, out _, out _, radius: 17);
            LumiWorldUITheme.PlaceTopRight(cancel.GetComponent<RectTransform>(), 12f, 29f, 100f, 38f);
            return;
        }

        Button accept = LumiWorldUITheme.CreatePillButton(rt, "Accept", "Accept", null, true, 13.5f,
            () => ConfirmAccept(trade, receiveId, receiveCount, giveId, giveCount), out Image acceptBg, out _, out _, radius: 17);
        LumiWorldUITheme.PlaceTopRight(accept.GetComponent<RectTransform>(), 12f, 10f, 100f, 36f);
        bool canAccept = enough && HandCards.Available;
        acceptBg.color = canAccept ? LumiWorldUITheme.Success : LumiWorldUITheme.Disabled;
        accept.interactable = canAccept;

        Button decline = LumiWorldUITheme.CreatePillButton(rt, "Decline", "Decline", null, false, 13.5f,
            () => Answer(trade, false), out _, out _, out _, radius: 17);
        LumiWorldUITheme.PlaceTopRight(decline.GetComponent<RectTransform>(), 12f, 52f, 100f, 34f);
    }

    private static void CardThumb(RectTransform row, string name, string marketId, int count, float x)
    {
        Image frame = LumiWorldUITheme.CreateRoundedSurface(row, name, LumiWorldUITheme.Inset, LumiWorldUITheme.Edge,
            radius: 10, borderThickness: 1f, shadowDepth: 0f);
        LumiWorldUITheme.PlaceTopLeft(frame.rectTransform, x, 10f, 52f, 72f);

        var art = new GameObject("Art", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        art.transform.SetParent(frame.transform, false);
        LumiWorldUITheme.Stretch(art.rectTransform, 3f);
        art.sprite = CardArt(marketId);
        art.preserveAspect = true;
        art.raycastTarget = false;

        Image badge = LumiWorldUITheme.CreateRoundedSurface(frame.transform, "Count", LumiWorldUITheme.Primary, Color.clear,
            radius: 9, borderThickness: 0f, shadowDepth: 0f);
        RectTransform badgeRt = badge.rectTransform;
        badgeRt.anchorMin = badgeRt.anchorMax = new Vector2(1f, 0f);
        badgeRt.pivot = new Vector2(1f, 0f);
        badgeRt.anchoredPosition = new Vector2(4f, -4f);
        badgeRt.sizeDelta = new Vector2(30f, 18f);
        TextMeshProUGUI countText = LumiWorldUITheme.CreateLabel(badge.transform, "Text", "x" + count, 11f, Color.white,
            headingFont: true, align: TextAlignmentOptions.Center);
        LumiWorldUITheme.Stretch(countText.rectTransform);
    }

    private static void SwapArrows(RectTransform row, float x)
    {
        for (int i = 0; i < 2; i++)
        {
            var arrow = new GameObject(i == 0 ? "ArrowIn" : "ArrowOut", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            arrow.transform.SetParent(row, false);
            RectTransform a = arrow.rectTransform;
            a.anchorMin = a.anchorMax = new Vector2(0f, 1f);
            a.pivot = new Vector2(0.5f, 0.5f);
            a.sizeDelta = new Vector2(16f, 16f);
            a.anchoredPosition = new Vector2(x + 13f, -36f - i * 22f);
            if (i == 1) a.localRotation = Quaternion.Euler(0f, 0f, 180f);
            arrow.sprite = LumiWorldUITheme.Glyph("ArrowLeft");
            arrow.color = LumiWorldUITheme.Muted;
            arrow.preserveAspect = true;
            arrow.raycastTarget = false;
        }
    }

    private static Sprite CardArt(string marketId)
    {
        CardData card = CardTradeIds.Find(marketId);
        if (card == null) return LumiWorldUITheme.Glyph("G-20");
        return card.cardImage != null ? card.cardImage
            : LumiWorldUITheme.CreaturePortrait(card.cardName) ?? LumiWorldUITheme.Glyph("G-20");
    }

    private static string CardName(string marketId)
    {
        CardData card = CardTradeIds.Find(marketId);
        return card != null ? card.cardName : CardTradeIds.ToCardId(marketId) ?? "card";
    }

    private static string Age(string createdAtIso)
    {
        if (string.IsNullOrEmpty(createdAtIso) ||
            !DateTimeOffset.TryParse(createdAtIso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset at))
            return "just now";
        TimeSpan age = DateTime.UtcNow - at.UtcDateTime;
        if (age.TotalMinutes < 1) return "just now";
        if (age.TotalHours < 1) return $"{Mathf.FloorToInt((float)age.TotalMinutes)}m ago";
        if (age.TotalDays < 1) return $"{Mathf.FloorToInt((float)age.TotalHours)}h ago";
        return $"{Mathf.FloorToInt((float)age.TotalDays)}d ago";
    }

    // =========================================================
    // ACTIONS
    // =========================================================

    private void ConfirmAccept(TradeDto trade, string receiveId, int receiveCount, string giveId, int giveCount)
    {
        if (busy) return;
        GameDialogUI.ShowConfirm(
            $"Give {giveCount} {CardName(giveId)} to {trade.fromName} and get {receiveCount} {CardName(receiveId)}?",
            () => Answer(trade, true), title: "Accept trade", confirmText: "Accept", cancelText: "Not now");
    }

    private void Answer(TradeDto trade, bool accept)
    {
        if (busy) return;
        busy = true;
        SetStatus(accept ? "Accepting..." : "Declining...", Tone.Muted);
        Action<bool, string> done = (ok, message) =>
        {
            busy = false;
            if (!IsOpen) return;
            Refresh();
            SetStatus(message, ok ? Tone.Success : Tone.Error);
        };
        if (accept) TradeSync.Accept(trade, done);
        else TradeSync.Decline(trade, done);
    }

    private void CancelOffer(TradeDto trade)
    {
        if (busy) return;
        busy = true;
        SetStatus("Cancelling...", Tone.Muted);
        TradeSync.Cancel(trade, (ok, message) =>
        {
            busy = false;
            if (!IsOpen) return;
            Refresh();
            SetStatus(message, ok ? Tone.Success : Tone.Error);
        });
    }

    private void SetStatus(string message, Tone tone)
    {
        status.text = message ?? string.Empty;
        status.color = tone == Tone.Success ? LumiWorldUITheme.Success
            : tone == Tone.Error ? LumiWorldUITheme.Error
            : LumiWorldUITheme.Muted;
    }

    // =========================================================
    // BUILD
    // =========================================================

    private static TradeOffersWindow Build(Transform parent)
    {
        RectTransform root = EconomyHUD.CreateRect("TradeOffersWindow", parent);
        EconomyHUD.Stretch(root);
        var window = root.gameObject.AddComponent<TradeOffersWindow>();

        Image shade = EconomyHUD.CreateRect("Backdrop", root).gameObject.AddComponent<Image>();
        EconomyHUD.Stretch(shade.rectTransform);
        shade.color = LumiWorldUITheme.Backdrop;
        shade.raycastTarget = true;
        Button shadeButton = shade.gameObject.AddComponent<Button>();
        shadeButton.transition = Selectable.Transition.None;
        shadeButton.onClick.AddListener(window.Close);

        Image panelImg = LumiWorldUITheme.CreateRoundedSurface(root, "Panel", LumiWorldUITheme.Window, LumiWorldUITheme.Edge,
            radius: 22, borderThickness: 1.5f, shadowDepth: 6f, shadowAlpha: 0.24f, raycastTarget: true);
        RectTransform panel = panelImg.rectTransform;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = Vector2.zero;
        panel.sizeDelta = new Vector2(Width, Height);
        window.panel = panel;

        Image icon = new GameObject("TitleIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        icon.transform.SetParent(panel, false);
        LumiWorldUITheme.PlaceTopLeft(icon.rectTransform, 24f, 22f, 26f, 26f);
        icon.sprite = LumiWorldUITheme.Glyph("G-27");
        icon.color = LumiWorldUITheme.Text;
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        TextMeshProUGUI title = LumiWorldUITheme.CreateLabel(panel, "Title", "Trade offers", 21f, LumiWorldUITheme.Text, headingFont: true);
        LumiWorldUITheme.PlaceTopLeft(title.rectTransform, 58f, 20f, Width - 130f, 30f);
        LumiWorldUITheme.CreateCloseButton(panel, 20f, 18f, window.Close, 34f);

        TextMeshProUGUI hint = LumiWorldUITheme.CreateLabel(panel, "Hint",
            "Card swaps with other players. Accepted cards arrive in your hand through the inbox.", 12.5f, LumiWorldUITheme.Muted);
        LumiWorldUITheme.PlaceTopLeft(hint.rectTransform, 24f, 56f, Width - 48f, 20f);

        string[] labels = { "Offers to you", "Your offers" };
        string[] glyphs = { "G-24", "G-27" };
        for (int i = 0; i < 2; i++)
        {
            Tab target = (Tab)i;
            Button tabButton = LumiWorldUITheme.CreateSubTabButton(panel, "Tab_" + target, labels[i], glyphs[i], 14f,
                () => window.SwitchTab(target), out window.tabBg[i], out window.tabIcon[i], out window.tabLabel[i], out window.tabShadow[i]);
            LumiWorldUITheme.PlaceTopLeft(tabButton.GetComponent<RectTransform>(), 24f + i * 206f, 82f, 196f, 34f);
        }

        float listHeight = Height - ListTop - FooterHeight - 8f;
        RectTransform viewport = EconomyHUD.CreateRect("Viewport", panel);
        LumiWorldUITheme.PlaceTopLeft(viewport, 24f, ListTop, Width - 48f, listHeight);
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0f);

        RectTransform content = EconomyHUD.CreateRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        window.content = content;

        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;

        Image empty = LumiWorldUITheme.CreateRoundedSurface(viewport, "Empty", LumiWorldUITheme.Inset, LumiWorldUITheme.Edge,
            radius: 16, borderThickness: 1f, shadowDepth: 0f);
        LumiWorldUITheme.Stretch(empty.rectTransform);
        window.emptyState = empty.rectTransform;
        var emptyIcon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        emptyIcon.transform.SetParent(empty.transform, false);
        emptyIcon.rectTransform.anchorMin = emptyIcon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        emptyIcon.rectTransform.sizeDelta = new Vector2(44f, 44f);
        emptyIcon.rectTransform.anchoredPosition = new Vector2(0f, 22f);
        emptyIcon.sprite = LumiWorldUITheme.Glyph("G-20");
        emptyIcon.color = LumiWorldUITheme.Muted;
        emptyIcon.preserveAspect = true;
        window.emptyText = LumiWorldUITheme.CreateLabel(empty.transform, "Text", string.Empty, 14f, LumiWorldUITheme.Muted,
            align: TextAlignmentOptions.Center, wrap: true);
        RectTransform emptyTextRt = window.emptyText.rectTransform;
        emptyTextRt.anchorMin = emptyTextRt.anchorMax = new Vector2(0.5f, 0.5f);
        emptyTextRt.sizeDelta = new Vector2(Width - 120f, 44f);
        emptyTextRt.anchoredPosition = new Vector2(0f, -26f);

        window.status = LumiWorldUITheme.CreateLabel(panel, "Status", string.Empty, 12.5f, LumiWorldUITheme.Muted,
            align: TextAlignmentOptions.Center, wrap: true);
        LumiWorldUITheme.PlaceTopLeft(window.status.rectTransform, 24f, Height - FooterHeight + 4f, Width - 48f, FooterHeight - 14f);
        return window;
    }
}
