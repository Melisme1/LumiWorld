using System;
using System.Collections.Generic;
using System.Globalization;
using LumiWorld.Acs;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// "Listings from ..." window: one player's market lots, bought on the spot through MarketSync like
/// in the Market. Shared by the World Map and VisitWorld. MarketSync takes the Coins and stores a
/// pending operation before sending, so a lost connection never loses Coins; goods arrive through the
/// inbox. Esc or the X button closes it.
/// </summary>
public class ListingsWindow : MonoBehaviour
{
    private const float Width = 600f;
    private const float RowHeight = 74f;
    private const float RowGap = 8f;
    private const int VisibleRows = 5;
    private const float ListTop = 96f;
    private const float FooterHeight = 52f;

    private enum Tone { Muted, Success, Error }

    private RectTransform panel;
    private TextMeshProUGUI title;
    private TextMeshProUGUI status;
    private RectTransform viewport;
    private RectTransform content;
    private RectTransform emptyState;
    private TextMeshProUGUI emptyText;
    private string sellerId;
    private bool busy;

    public bool IsOpen => gameObject.activeSelf;

    /// <summary>Opens the window (building it the first time) over the whole parent.</summary>
    public static ListingsWindow Open(ListingsWindow existing, Transform parent, string sellerId, string sellerName)
    {
        ListingsWindow window = existing != null ? existing : Build(parent);
        window.sellerId = sellerId;
        window.title.text = "Listings from " + sellerName;
        window.gameObject.SetActive(true);
        // Lets the camera and the obstacle hand ignore input while the window is open.
        EconomyHUD.RegisterWindow(window.gameObject);
        window.transform.SetAsLastSibling();
        window.Refresh();
        return window;
    }

    public void Close()
    {
        gameObject.SetActive(false);
        EconomyHUD.MarkWindowClosed();
    }

    private void OnDestroy() => EconomyHUD.UnregisterWindow(gameObject);

    private int seenMarket;
    private void Update()
    {
        if (!busy && !GameDialogUI.IsAnyOpen && GameSession.Ready && seenMarket != PlayerLiveUpdates.Market)
            Refresh();
        float scale = LumiWorldUITheme.ComputeResponsiveModalScale(transform, Width, panel.sizeDelta.y);
        panel.localScale = new Vector3(scale, scale, 1f);

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !GameDialogUI.IsAnyOpen) Close();
    }

    // =========================================================
    // CONTENT
    // =========================================================

    private void Refresh()
    {
        seenMarket = PlayerLiveUpdates.Market;
        EconomyHUD.ClearChildren(content);
        ShowEmpty("Loading listings...");
        SetStatus("Pay Coins now; the goods arrive in your inventory through the inbox.", Tone.Muted);
        StartCoroutine(WorldShareService.LoadListings(sellerId, Fill, message =>
        {
            ShowEmpty("Could not load the listings.");
            SetStatus(message, Tone.Error);
        }));
    }

    private void Fill(List<MarketListingDto> lots)
    {
        EconomyHUD.ClearChildren(content);
        if (lots.Count == 0)
        {
            ShowEmpty("This player has nothing for sale right now.");
            return;
        }

        emptyState.gameObject.SetActive(false);
        for (int i = 0; i < lots.Count; i++) BuildRow(lots[i], i);
        content.sizeDelta = new Vector2(0f, lots.Count * (RowHeight + RowGap));
        SetListHeight(Mathf.Min(lots.Count, VisibleRows) * (RowHeight + RowGap) - RowGap);
    }

    private void ShowEmpty(string message)
    {
        emptyText.text = message;
        emptyState.gameObject.SetActive(true);
        content.sizeDelta = Vector2.zero;
        SetListHeight(150f);
    }

    /// <summary>The window grows with the list up to <see cref="VisibleRows"/> rows, then scrolls.</summary>
    private void SetListHeight(float listHeight)
    {
        viewport.sizeDelta = new Vector2(Width - 48f, listHeight);
        panel.sizeDelta = new Vector2(Width, ListTop + listHeight + 16f + FooterHeight);
    }

    private void BuildRow(MarketListingDto lot, int index)
    {
        Image row = LumiWorldUITheme.CreateRoundedSurface(content, "Lot" + index, LumiWorldUITheme.Surface, LumiWorldUITheme.Edge,
            radius: 14, borderThickness: 1.2f, shadowDepth: 1.5f, shadowAlpha: 0.08f, raycastTarget: true);
        RectTransform rt = row.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -index * (RowHeight + RowGap));
        rt.sizeDelta = new Vector2(0f, RowHeight);

        bool isCard = CardTradeIds.IsCardId(lot.resourceId);
        Image tile = LumiWorldUITheme.CreateRoundedSurface(rt, "IconTile", LumiWorldUITheme.Inset, LumiWorldUITheme.Edge,
            radius: 12, borderThickness: 1f, shadowDepth: 0f);
        LumiWorldUITheme.PlaceTopLeft(tile.rectTransform, 12f, 9f, 56f, 56f);
        var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        icon.transform.SetParent(tile.transform, false);
        LumiWorldUITheme.Stretch(icon.rectTransform, isCard ? 3f : 8f);
        icon.sprite = IconOf(lot.resourceId);
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        icon.enabled = icon.sprite != null;

        const float textX = 82f, rightBlock = 220f;
        float textWidth = Width - 48f - textX - rightBlock;
        TextMeshProUGUI name = LumiWorldUITheme.CreateLabel(rt, "Name", MarketSync.NameOf(lot.resourceId), 15.5f,
            LumiWorldUITheme.Text, headingFont: true);
        LumiWorldUITheme.PlaceTopLeft(name.rectTransform, textX, 14f, textWidth, 24f);

        TextMeshProUGUI sub = LumiWorldUITheme.CreateLabel(rt, "Sub",
            $"x{lot.amount}  ·  {(isCard ? "Creature card" : "Resource")}  ·  {FormatExpiry(lot.expiresAt)}",
            12f, LumiWorldUITheme.Muted);
        LumiWorldUITheme.PlaceTopLeft(sub.rectTransform, textX, 40f, textWidth, 20f);

        // Price chip and Buy button on the right.
        var coin = new GameObject("Coin", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        coin.transform.SetParent(rt, false);
        LumiWorldUITheme.PlaceTopRight(coin.rectTransform, 202f, 28f, 18f, 18f);
        coin.sprite = EconomyHUD.CoinSprite;
        coin.preserveAspect = true;
        coin.raycastTarget = false;

        TextMeshProUGUI price = LumiWorldUITheme.CreateLabel(rt, "Price", lot.priceCoins.ToString("N0"), 16f,
            LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineRight);
        LumiWorldUITheme.PlaceTopRight(price.rectTransform, 108f, 24f, 92f, 26f);

        bool affordable = CurrencyWallet.Instance == null || CurrencyWallet.Instance.Balance >= lot.priceCoins;
        Button buy = LumiWorldUITheme.CreatePillButton(rt, "Buy", affordable ? "Buy" : "Need Coins", null, true, 13.5f,
            () => ConfirmBuy(lot), out Image buyBg, out _, out _, radius: 18);
        LumiWorldUITheme.PlaceTopRight(buy.GetComponent<RectTransform>(), 12f, 18f, 88f, 38f);
        buyBg.color = affordable ? LumiWorldUITheme.Success : LumiWorldUITheme.Disabled;
        buy.interactable = affordable;
        LumiWorldUITheme.ApplyButtonDisabledNeutral(buy);
    }

    private static Sprite IconOf(string marketId)
    {
        if (CardTradeIds.IsCardId(marketId))
        {
            CardData card = CardTradeIds.Find(marketId);
            if (card == null) return LumiWorldUITheme.Glyph("G-20");
            return card.cardImage != null ? card.cardImage
                : LumiWorldUITheme.CreaturePortrait(card.cardName) ?? LumiWorldUITheme.Glyph("G-20");
        }
        ResourceData res = ResourceCatalog.Find(marketId);
        if (res == null) return LumiWorldUITheme.Glyph("G-18");
        return res.icon != null ? res.icon : ResourceIconUtility.GetResourceSprite(res);
    }

    private static string FormatExpiry(string expiresAtIso)
    {
        if (string.IsNullOrEmpty(expiresAtIso) ||
            !DateTimeOffset.TryParse(expiresAtIso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset at))
            return "No expiry";
        TimeSpan left = at.UtcDateTime - DateTime.UtcNow;
        if (left.TotalSeconds <= 0) return "Expired";
        return left.TotalHours >= 1
            ? $"Ends in {Mathf.FloorToInt((float)left.TotalHours)}h {left.Minutes}m"
            : $"Ends in {Mathf.Max(1, Mathf.FloorToInt((float)left.TotalMinutes))}m";
    }

    // =========================================================
    // BUYING
    // =========================================================

    private void ConfirmBuy(MarketListingDto lot)
    {
        if (busy) return;
        GameDialogUI.ShowConfirm(
            $"Buy {MarketSync.NameOf(lot.resourceId)} x{lot.amount} for {lot.priceCoins:N0} Coins?",
            () => Buy(lot), title: "Buy listing", confirmText: "Buy", cancelText: "Cancel");
    }

    private void Buy(MarketListingDto lot)
    {
        if (busy) return;
        if (MarketSync.Instance == null)
        {
            SetStatus("The market is not ready yet.", Tone.Error);
            return;
        }

        busy = true;
        SetStatus("Buying...", Tone.Muted);
        MarketSync.Buy(lot, (ok, message) =>
        {
            busy = false;
            if (!IsOpen) return;
            if (ok) Refresh();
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

    private static ListingsWindow Build(Transform parent)
    {
        RectTransform root = EconomyHUD.CreateRect("ListingsWindow", parent);
        EconomyHUD.Stretch(root);
        var window = root.gameObject.AddComponent<ListingsWindow>();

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
        window.panel = panel;

        Image badge = new GameObject("TitleIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        badge.transform.SetParent(panel, false);
        LumiWorldUITheme.PlaceTopLeft(badge.rectTransform, 24f, 22f, 26f, 26f);
        badge.sprite = LumiWorldUITheme.Glyph("G-05");
        badge.color = LumiWorldUITheme.Text;
        badge.preserveAspect = true;
        badge.raycastTarget = false;

        window.title = LumiWorldUITheme.CreateLabel(panel, "Title", "Listings", 21f, LumiWorldUITheme.Text, headingFont: true);
        LumiWorldUITheme.PlaceTopLeft(window.title.rectTransform, 58f, 20f, Width - 130f, 30f);
        LumiWorldUITheme.CreateCloseButton(panel, 20f, 18f, window.Close, 34f);

        TextMeshProUGUI hint = LumiWorldUITheme.CreateLabel(panel, "Hint",
            "Lots this player is selling on the market.", 12.5f, LumiWorldUITheme.Muted);
        LumiWorldUITheme.PlaceTopLeft(hint.rectTransform, 24f, 58f, Width - 48f, 22f);

        // Scrollable list: the viewport is resized to its rows by SetListHeight.
        RectTransform viewport = EconomyHUD.CreateRect("Viewport", panel);
        viewport.anchorMin = viewport.anchorMax = new Vector2(0.5f, 1f);
        viewport.pivot = new Vector2(0.5f, 1f);
        viewport.anchoredPosition = new Vector2(0f, -ListTop);
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
        window.viewport = viewport;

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

        // Empty / loading state shown in place of the rows.
        Image empty = LumiWorldUITheme.CreateRoundedSurface(viewport, "Empty", LumiWorldUITheme.Inset, LumiWorldUITheme.Edge,
            radius: 16, borderThickness: 1f, shadowDepth: 0f);
        LumiWorldUITheme.Stretch(empty.rectTransform);
        window.emptyState = empty.rectTransform;
        var emptyIcon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        emptyIcon.transform.SetParent(empty.transform, false);
        emptyIcon.rectTransform.anchorMin = emptyIcon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        emptyIcon.rectTransform.sizeDelta = new Vector2(40f, 40f);
        emptyIcon.rectTransform.anchoredPosition = new Vector2(0f, 18f);
        emptyIcon.sprite = LumiWorldUITheme.Glyph("G-26");
        emptyIcon.color = LumiWorldUITheme.Muted;
        emptyIcon.preserveAspect = true;
        window.emptyText = LumiWorldUITheme.CreateLabel(empty.transform, "Text", string.Empty, 14f, LumiWorldUITheme.Muted,
            align: TextAlignmentOptions.Center);
        RectTransform emptyTextRt = window.emptyText.rectTransform;
        emptyTextRt.anchorMin = emptyTextRt.anchorMax = new Vector2(0.5f, 0.5f);
        emptyTextRt.sizeDelta = new Vector2(Width - 80f, 24f);
        emptyTextRt.anchoredPosition = new Vector2(0f, -22f);

        window.status = LumiWorldUITheme.CreateLabel(panel, "Status", string.Empty, 12.5f, LumiWorldUITheme.Muted,
            align: TextAlignmentOptions.Center, wrap: true);
        RectTransform statusRt = window.status.rectTransform;
        statusRt.anchorMin = statusRt.anchorMax = new Vector2(0.5f, 0f);
        statusRt.pivot = new Vector2(0.5f, 0f);
        statusRt.anchoredPosition = new Vector2(0f, 14f);
        statusRt.sizeDelta = new Vector2(Width - 48f, FooterHeight - 20f);

        window.SetListHeight(150f);
        return window;
    }
}
