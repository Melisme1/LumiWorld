using System.Collections.Generic;
using LumiWorld.Acs;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// "Trade cards" window while visiting another island: pick one of your creature cards and how many
/// to give, one creature card and how many to get, then send the offer to the island owner through
/// TradeSync. The owner's hand is not visible, so any creature card can be requested; the owner can
/// accept only if they hold enough. Cards are chosen with the arrows or from a picker grid.
/// Esc closes the picker first, then the window.
/// </summary>
public class TradeOfferWindow : MonoBehaviour
{
    private const float Width = 620f;
    private const float Height = 486f;
    private const float SlotWidth = 262f;
    private const float SlotHeight = 250f;
    private const float SlotTop = 112f;

    private enum Side { Give, Get }
    private enum Tone { Muted, Success, Error }

    /// <summary>Widgets of one side ("You give" / "You get").</summary>
    private sealed class SlotView
    {
        public Image portrait;
        public TextMeshProUGUI name;
        public TextMeshProUGUI sub;
        public TextMeshProUGUI count;
        public Button less;
        public Button more;
        public Button previous;
        public Button next;
    }

    private RectTransform panel;
    private TextMeshProUGUI title;
    private SlotView giveSlot;
    private SlotView getSlot;
    private TextMeshProUGUI status;
    private Button sendButton;
    private TextMeshProUGUI sendLabel;

    private RectTransform picker;
    private TextMeshProUGUI pickerTitle;
    private RectTransform pickerContent;
    private Side pickerSide;

    private string ownerId;
    private string ownerName;
    private string giveCardId;
    private string getCardId;
    private int giveCount = 1;
    private int getCount = 1;
    private bool busy;

    public bool IsOpen => gameObject.activeSelf;

    public static TradeOfferWindow Open(TradeOfferWindow existing, Transform parent, string ownerId, string ownerName)
    {
        TradeOfferWindow window = existing != null ? existing : Build(parent);
        window.ownerId = ownerId;
        window.ownerName = ownerName;
        window.title.text = "Trade cards with " + ownerName;
        window.SetStatus(string.Empty, Tone.Muted);
        window.picker.gameObject.SetActive(false);
        window.gameObject.SetActive(true);
        window.transform.SetAsLastSibling();
        // Registered without a closer: this window handles Esc itself. Registration makes the camera
        // and the obstacle hand ignore input while it is open.
        EconomyHUD.RegisterWindow(window.gameObject);
        window.FitToScreen();
        window.Refresh();
        return window;
    }

    public void Close()
    {
        picker.gameObject.SetActive(false);
        gameObject.SetActive(false);
        EconomyHUD.MarkWindowClosed();
    }

    private void OnDestroy() => EconomyHUD.UnregisterWindow(gameObject);

    private void Update()
    {
        FitToScreen();
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return;
        if (picker.gameObject.activeSelf) picker.gameObject.SetActive(false);
        else Close();
    }

    private void FitToScreen()
    {
        float scale = LumiWorldUITheme.ComputeResponsiveModalScale(transform, Width, Height);
        panel.localScale = new Vector3(scale, scale, 1f);
    }

    // =========================================================
    // OPTIONS AND STATE
    // =========================================================

    /// <summary>Creature cards in your hand, by name.</summary>
    private static List<KeyValuePair<CardData, int>> GiveOptions()
    {
        List<KeyValuePair<CardData, int>> list = HandCards.Creatures();
        list.Sort((a, b) => string.CompareOrdinal(a.Key.cardName, b.Key.cardName));
        return list;
    }

    /// <summary>Every tradable creature card in the game, by name.</summary>
    private static List<CardData> GetOptions()
    {
        var result = new List<CardData>();
        CardCatalog catalog = WorldSaveSystem.Instance != null ? WorldSaveSystem.Instance.Cards : null;
        if (catalog == null) return result;
        // Some species exist under two card ids (old and new asset); show each name once.
        var seenIds = new HashSet<string>();
        var seenNames = new HashSet<string>();
        foreach (CardData card in catalog.All)
            if (CardTradeIds.IsTradable(card) && seenIds.Add(card.cardID) && seenNames.Add(card.cardName)) result.Add(card);
        result.Sort((a, b) => string.CompareOrdinal(a.cardName, b.cardName));
        return result;
    }

    private void Refresh()
    {
        List<KeyValuePair<CardData, int>> give = GiveOptions();
        List<CardData> get = GetOptions();

        int giveIndex = give.FindIndex(p => p.Key.cardID == giveCardId);
        if (giveIndex < 0 && give.Count > 0) { giveIndex = 0; giveCount = 1; }
        giveCardId = giveIndex >= 0 ? give[giveIndex].Key.cardID : null;

        int getIndex = get.FindIndex(c => c.cardID == getCardId);
        if (getIndex < 0 && get.Count > 0)
        {
            // Start on a card other than the one being given.
            getIndex = get.FindIndex(c => c.cardID != giveCardId);
            if (getIndex < 0) getIndex = 0;
        }
        getCardId = getIndex >= 0 ? get[getIndex].cardID : null;

        CardData giveCard = giveIndex >= 0 ? give[giveIndex].Key : null;
        int held = giveIndex >= 0 ? give[giveIndex].Value : 0;
        int giveMax = Mathf.Max(1, Mathf.Min(held, TradeSync.MaxCardsPerSide));
        giveCount = Mathf.Clamp(giveCount, 1, giveMax);
        getCount = Mathf.Clamp(getCount, 1, TradeSync.MaxCardsPerSide);
        CardData getCard = getIndex >= 0 ? get[getIndex] : null;

        ShowSlot(giveSlot, giveCard, giveCard != null ? "You have " + held : "No creature cards in your hand",
            giveCount, giveMax, give.Count > 1);
        ShowSlot(getSlot, getCard, getCard != null ? "From " + ownerName + "'s hand" : "No creature cards found",
            getCount, TradeSync.MaxCardsPerSide, get.Count > 1);

        string problem = null;
        if (giveCard == null) problem = "You need a creature card in your hand to trade.";
        else if (getCard == null) problem = "No creature cards found.";
        else if (giveCard.cardID == getCard.cardID) problem = "Choose a different card to receive.";

        bool canSend = !busy && problem == null && !string.IsNullOrEmpty(ownerId);
        sendButton.interactable = canSend;
        sendLabel.text = busy ? "Sending..." : canSend
            ? $"Send offer: {giveCount} {giveCard.cardName} for {getCount} {getCard.cardName}"
            : "Send offer";
        if (problem != null && !busy) SetStatus(problem, Tone.Error);
        else if (status.color == LumiWorldUITheme.Error) SetStatus(string.Empty, Tone.Muted);
    }

    private static void ShowSlot(SlotView slot, CardData card, string sub, int count, int max, bool canCycle)
    {
        slot.name.text = card != null ? card.cardName : "—";
        slot.sub.text = sub;
        slot.count.text = card != null ? "x" + count : "—";
        slot.portrait.sprite = Portrait(card);
        slot.portrait.enabled = slot.portrait.sprite != null;
        slot.less.interactable = card != null && count > 1;
        slot.more.interactable = card != null && count < max;
        slot.previous.interactable = slot.next.interactable = canCycle;
    }

    private static Sprite Portrait(CardData card)
    {
        if (card == null) return LumiWorldUITheme.Glyph("G-20");
        return card.cardImage != null ? card.cardImage
            : LumiWorldUITheme.CreaturePortrait(card.cardName) ?? LumiWorldUITheme.Glyph("G-20");
    }

    private void Step(Side side, int direction)
    {
        if (side == Side.Give)
        {
            List<KeyValuePair<CardData, int>> give = GiveOptions();
            if (give.Count == 0) return;
            int i = Mathf.Max(0, give.FindIndex(p => p.Key.cardID == giveCardId));
            giveCardId = give[(i + direction + give.Count) % give.Count].Key.cardID;
            giveCount = 1;
        }
        else
        {
            List<CardData> get = GetOptions();
            if (get.Count == 0) return;
            int i = Mathf.Max(0, get.FindIndex(c => c.cardID == getCardId));
            getCardId = get[(i + direction + get.Count) % get.Count].cardID;
        }
        Refresh();
    }

    private void ChangeCount(Side side, int delta)
    {
        if (side == Side.Give) giveCount += delta;
        else getCount += delta;
        Refresh();
    }

    private void Send()
    {
        if (busy) return;
        CardData giveCard = GiveOptions().Find(p => p.Key.cardID == giveCardId).Key;
        CardData getCard = GetOptions().Find(c => c.cardID == getCardId);
        if (giveCard == null || getCard == null || giveCard.cardID == getCard.cardID) return;

        busy = true;
        SetStatus("Sending your offer...", Tone.Muted);
        Refresh();
        TradeSync.Offer(ownerId, giveCard, giveCount, getCard, getCount, (ok, message) =>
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
    // PICKER
    // =========================================================

    private void OpenPicker(Side side)
    {
        pickerSide = side;
        pickerTitle.text = side == Side.Give ? "Choose a card to give" : "Choose a card to get";
        for (int i = pickerContent.childCount - 1; i >= 0; i--) Destroy(pickerContent.GetChild(i).gameObject);

        if (side == Side.Give)
            foreach (KeyValuePair<CardData, int> pair in GiveOptions())
                AddPickerCell(pair.Key, "x" + pair.Value, pair.Key.cardID == giveCardId);
        else
            foreach (CardData card in GetOptions())
                AddPickerCell(card, null, card.cardID == getCardId);

        picker.gameObject.SetActive(true);
        picker.SetAsLastSibling();
    }

    private void AddPickerCell(CardData card, string badge, bool selected)
    {
        Image cell = LumiWorldUITheme.CreateRoundedSurface(pickerContent, "Card_" + card.cardID,
            LumiWorldUITheme.Slot, selected ? LumiWorldUITheme.Success : LumiWorldUITheme.Edge,
            radius: 12, borderThickness: selected ? 2.5f : 1f, shadowDepth: 1.5f, shadowAlpha: 0.1f, raycastTarget: true);
        Button button = cell.gameObject.AddComponent<Button>();
        button.targetGraphic = cell;
        button.onClick.AddListener(() =>
        {
            if (pickerSide == Side.Give) { giveCardId = card.cardID; giveCount = 1; }
            else getCardId = card.cardID;
            picker.gameObject.SetActive(false);
            Refresh();
        });

        Image portrait = new GameObject("Portrait", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        portrait.transform.SetParent(cell.transform, false);
        LumiWorldUITheme.PlaceTopLeft(portrait.rectTransform, 12f, 8f, 76f, 102f);
        portrait.sprite = Portrait(card);
        portrait.preserveAspect = true;
        portrait.raycastTarget = false;

        TextMeshProUGUI name = LumiWorldUITheme.CreateLabel(cell.transform, "Name", card.cardName, 12.5f,
            LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.Center);
        LumiWorldUITheme.PlaceTopLeft(name.rectTransform, 4f, 112f, 92f, 20f);

        if (!string.IsNullOrEmpty(badge))
        {
            TextMeshProUGUI count = LumiWorldUITheme.CreateLabel(cell.transform, "Count", badge, 12f,
                LumiWorldUITheme.Muted, align: TextAlignmentOptions.Center);
            LumiWorldUITheme.PlaceTopLeft(count.rectTransform, 4f, 130f, 92f, 16f);
        }
    }

    // =========================================================
    // BUILD
    // =========================================================

    private static TradeOfferWindow Build(Transform parent)
    {
        RectTransform root = EconomyHUD.CreateRect("TradeOfferWindow", parent);
        EconomyHUD.Stretch(root);
        var window = root.gameObject.AddComponent<TradeOfferWindow>();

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

        window.title = LumiWorldUITheme.CreateLabel(panel, "Title", "Trade cards", 21f, LumiWorldUITheme.Text, headingFont: true);
        LumiWorldUITheme.PlaceTopLeft(window.title.rectTransform, 24f, 20f, Width - 100f, 30f);
        LumiWorldUITheme.CreateCloseButton(panel, 20f, 18f, window.Close, 34f);

        TextMeshProUGUI intro = LumiWorldUITheme.CreateLabel(panel, "Intro",
            "One card type for one card type. No Coins, no fee. Your cards leave your hand now and come back " +
            "if the owner declines or the offer expires (72 h).", 12.5f, LumiWorldUITheme.Muted, wrap: true);
        LumiWorldUITheme.PlaceTopLeft(intro.rectTransform, 24f, 56f, Width - 48f, 40f);

        window.giveSlot = BuildSlot(window, panel, Side.Give, 24f, "YOU GIVE");
        window.getSlot = BuildSlot(window, panel, Side.Get, Width - 24f - SlotWidth, "YOU GET");
        BuildSwapArrows(panel);

        window.status = LumiWorldUITheme.CreateLabel(panel, "Status", string.Empty, 13.5f, LumiWorldUITheme.Muted,
            align: TextAlignmentOptions.Center, wrap: true);
        LumiWorldUITheme.PlaceTopLeft(window.status.rectTransform, 24f, SlotTop + SlotHeight + 10f, Width - 48f, 36f);

        window.sendButton = LumiWorldUITheme.CreatePillButton(panel, "SendOffer", "Send offer", "G-27", true, 15.5f,
            window.Send, out _, out _, out window.sendLabel, radius: 22);
        LumiWorldUITheme.PlaceTopLeft(window.sendButton.GetComponent<RectTransform>(), 24f, Height - 70f, Width - 48f, 48f);

        BuildPicker(window, panel);
        return window;
    }

    private static SlotView BuildSlot(TradeOfferWindow window, RectTransform panel, Side side, float x, string heading)
    {
        Image card = LumiWorldUITheme.CreateRoundedSurface(panel, side + "Slot", LumiWorldUITheme.Surface, LumiWorldUITheme.Edge,
            radius: 18, borderThickness: 1.5f, shadowDepth: 2f, shadowAlpha: 0.08f, raycastTarget: true);
        RectTransform rt = card.rectTransform;
        LumiWorldUITheme.PlaceTopLeft(rt, x, SlotTop, SlotWidth, SlotHeight);
        var slot = new SlotView();

        TextMeshProUGUI head = LumiWorldUITheme.CreateLabel(rt, "Heading", heading, 12f, LumiWorldUITheme.Muted,
            headingFont: true, align: TextAlignmentOptions.Center);
        LumiWorldUITheme.PlaceTopLeft(head.rectTransform, 0f, 10f, SlotWidth, 18f);

        // Portrait: click to open the picker grid.
        Image frame = LumiWorldUITheme.CreateRoundedSurface(rt, "PortraitFrame", LumiWorldUITheme.Inset, LumiWorldUITheme.Edge,
            radius: 16, borderThickness: 1f, shadowDepth: 0f, raycastTarget: true);
        LumiWorldUITheme.PlaceTopLeft(frame.rectTransform, (SlotWidth - 88f) / 2f, 32f, 88f, 116f);
        Button pick = frame.gameObject.AddComponent<Button>();
        pick.targetGraphic = frame;
        pick.onClick.AddListener(() => window.OpenPicker(side));

        slot.portrait = new GameObject("Portrait", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        slot.portrait.transform.SetParent(frame.transform, false);
        LumiWorldUITheme.Stretch(slot.portrait.rectTransform, 5f);
        slot.portrait.preserveAspect = true;
        slot.portrait.raycastTarget = false;

        slot.previous = SmallButton(rt, "Previous", "<", 22f, 73f, () => window.Step(side, -1));
        slot.next = SmallButton(rt, "Next", ">", SlotWidth - 22f - 34f, 73f, () => window.Step(side, 1));

        // Hint under the art: the portrait opens the picker.
        TextMeshProUGUI tap = LumiWorldUITheme.CreateLabel(rt, "TapHint", "Tap the card to browse", 10.5f,
            LumiWorldUITheme.Muted, align: TextAlignmentOptions.Center);
        LumiWorldUITheme.PlaceTopLeft(tap.rectTransform, 10f, 234f, SlotWidth - 20f, 14f);

        slot.name = LumiWorldUITheme.CreateLabel(rt, "Name", "—", 16.5f, LumiWorldUITheme.Text,
            headingFont: true, align: TextAlignmentOptions.Center);
        LumiWorldUITheme.PlaceTopLeft(slot.name.rectTransform, 10f, 152f, SlotWidth - 20f, 24f);

        slot.sub = LumiWorldUITheme.CreateLabel(rt, "Sub", string.Empty, 12f, LumiWorldUITheme.Muted,
            align: TextAlignmentOptions.Center);
        LumiWorldUITheme.PlaceTopLeft(slot.sub.rectTransform, 10f, 176f, SlotWidth - 20f, 18f);

        float stepperX = (SlotWidth - 150f) / 2f;
        slot.less = SmallButton(rt, "Less", "-", stepperX, 198f, () => window.ChangeCount(side, -1));
        slot.count = LumiWorldUITheme.CreateLabel(rt, "Count", "x1", 16f, LumiWorldUITheme.Text,
            headingFont: true, align: TextAlignmentOptions.Center);
        LumiWorldUITheme.PlaceTopLeft(slot.count.rectTransform, stepperX + 34f, 198f, 82f, 34f);
        slot.more = SmallButton(rt, "More", "+", stepperX + 116f, 198f, () => window.ChangeCount(side, 1));
        return slot;
    }

    /// <summary>Two arrows between the slots: your card goes to the owner, theirs comes back.</summary>
    private static void BuildSwapArrows(RectTransform panel)
    {
        float centerX = Width / 2f;
        for (int i = 0; i < 2; i++)
        {
            Image arrow = new GameObject(i == 0 ? "ArrowOut" : "ArrowIn", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            arrow.transform.SetParent(panel, false);
            LumiWorldUITheme.PlaceTopLeft(arrow.rectTransform, centerX - 11f, SlotTop + 98f + i * 30f, 22f, 22f);
            arrow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            arrow.rectTransform.anchoredPosition += new Vector2(11f, -11f);
            if (i == 0) arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f);
            arrow.sprite = LumiWorldUITheme.Glyph("ArrowLeft");
            arrow.color = LumiWorldUITheme.Muted;
            arrow.preserveAspect = true;
            arrow.raycastTarget = false;
        }
    }

    private static void BuildPicker(TradeOfferWindow window, RectTransform panel)
    {
        Image bg = LumiWorldUITheme.CreateRoundedSurface(panel, "Picker", LumiWorldUITheme.Surface, LumiWorldUITheme.Edge,
            radius: 18, borderThickness: 1.5f, shadowDepth: 4f, shadowAlpha: 0.2f, raycastTarget: true);
        RectTransform picker = bg.rectTransform;
        LumiWorldUITheme.PlaceTopLeft(picker, 16f, 56f, Width - 32f, Height - 72f);
        window.picker = picker;

        window.pickerTitle = LumiWorldUITheme.CreateLabel(picker, "Title", "Choose a card", 16f, LumiWorldUITheme.Text, headingFont: true);
        LumiWorldUITheme.PlaceTopLeft(window.pickerTitle.rectTransform, 18f, 14f, Width - 120f, 26f);
        LumiWorldUITheme.CreateCloseButton(picker, 14f, 12f, () => picker.gameObject.SetActive(false), 30f);

        RectTransform viewport = EconomyHUD.CreateRect("Viewport", picker);
        LumiWorldUITheme.PlaceTopLeft(viewport, 12f, 50f, Width - 56f, Height - 72f - 62f);
        viewport.gameObject.AddComponent<RectMask2D>();
        Image hit = viewport.gameObject.AddComponent<Image>();
        hit.color = new Color(1f, 1f, 1f, 0f);   // lets the wheel and drag scroll between cells

        RectTransform content = EconomyHUD.CreateRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;
        var grid = content.gameObject.AddComponent<GridLayoutGroup>();
        // 5 columns: 5 × 100 + 4 × 10 spacing + 2 × 6 padding = 552, inside the 564-wide viewport.
        grid.cellSize = new Vector2(100f, 150f);
        grid.spacing = new Vector2(10f, 10f);
        grid.padding = new RectOffset(6, 6, 4, 8);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 5;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        window.pickerContent = content;

        var scroll = picker.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;

        picker.gameObject.SetActive(false);
    }

    private static Button SmallButton(RectTransform parent, string name, string glyph, float x, float y, UnityEngine.Events.UnityAction onClick)
    {
        Image bg = LumiWorldUITheme.CreateRoundedSurface(parent, name, LumiWorldUITheme.Slot, LumiWorldUITheme.Edge,
            radius: 10, borderThickness: 1f, shadowDepth: 1.5f, shadowAlpha: 0.12f, raycastTarget: true);
        LumiWorldUITheme.PlaceTopLeft(bg.rectTransform, x, y, 34f, 34f);
        Button button = bg.gameObject.AddComponent<Button>();
        button.targetGraphic = bg;
        ColorBlock colors = button.colors;
        colors.disabledColor = new Color(1f, 1f, 1f, 0.4f);
        button.colors = colors;
        button.onClick.AddListener(onClick);

        TextMeshProUGUI label = LumiWorldUITheme.CreateLabel(bg.transform, "Glyph", glyph, 17f, LumiWorldUITheme.Text,
            headingFont: true, align: TextAlignmentOptions.Center);
        LumiWorldUITheme.Stretch(label.rectTransform);
        return button;
    }
}
