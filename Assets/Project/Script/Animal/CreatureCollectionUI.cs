using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using LumiWorld.Acs;

/// <summary>Browse creature card data available in the project.</summary>
[DisallowMultipleComponent]
public sealed class CreatureCollectionUI : MonoBehaviour
{
    private const string BackCardResourcePath = "Project/Art/BackCard";
    private static Sprite backCardSprite;
    private static CreatureCollectionUI instance;
    public static CreatureCollectionUI Instance => instance;

    private GameObject backdrop;
    private RectTransform window;
    private RectTransform content;
    private ScrollRect scroll;
    private TextMeshProUGUI countLabel;
    private RectTransform stageRect;
    private Canvas rootCanvas;
    private int lastScreenW, lastScreenH;
    private float lastParentScale;

    // Match CardShopUI's fixed design stage.
    private const float PanelWidth = 880f;
    private const float PanelHeight = 560f;
    private const float CardArtWidth = 150f;
    private const float CardArtHeight = 133f;
    private const float BackCardScale = 1.4f;

    public bool IsOpen => backdrop != null && backdrop.activeSelf;

    // Thẻ không hiện trong bộ sưu tập: thẻ cũ / trùng (theo cardID) và thẻ lai tạo lỗi (theo tên).
    private static readonly HashSet<string> HiddenCardIds = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase)
    {
        "creature_fox", // Fox
        "cow_1",        // Heathorn bản cũ (bò xanh), trùng tên với creature_highlandcow
        "creature_craggle", // Craggle bản cũ trong Resources/Cards; Shop bán creature_mossycrab
    };
    private static readonly HashSet<string> HiddenCardNames = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase)
    {
    };

    // Cheat: khi bảng đang mở, gõ RevealCheatCode để hiện mọi con chưa mở; gõ lại để ẩn.
    // Chỉ đổi cách hiển thị, không đánh dấu là đã khám phá.
    private const string RevealCheatCode = "lumidex";
    private static bool revealAll;
    private string typedCheat = string.Empty;
    private Keyboard cheatKeyboard;

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        Build();
        if (backdrop != null) backdrop.SetActive(false);
    }

    private void OnDestroy()
    {
        if (cheatKeyboard != null) cheatKeyboard.onTextInput -= OnCheatTextInput;
        EconomyHUD.UnregisterWindow(backdrop);
        if (instance == this) instance = null;
    }

    public void Toggle() { if (IsOpen) Close(); else Open(); }
    public void Open()
    {
        backdrop.SetActive(true);
        EconomyHUD.RegisterWindow(backdrop, Close);
        EconomyHUD.BringWindowToFront(backdrop);
        HookCheatKeyboard();
        typedCheat = string.Empty;
        Refresh();
    }
    public void Close()
    {
        if (IsOpen) EconomyHUD.MarkWindowClosed();
        backdrop.SetActive(false);
    }

    private void HookCheatKeyboard()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == cheatKeyboard) return;
        if (cheatKeyboard != null) cheatKeyboard.onTextInput -= OnCheatTextInput;
        cheatKeyboard = keyboard;
        if (cheatKeyboard != null) cheatKeyboard.onTextInput += OnCheatTextInput;
    }

    private void OnCheatTextInput(char c)
    {
        if (!IsOpen || char.IsControl(c)) return;
        typedCheat += char.ToLowerInvariant(c);
        if (typedCheat.Length > RevealCheatCode.Length)
            typedCheat = typedCheat.Substring(typedCheat.Length - RevealCheatCode.Length);
        if (typedCheat != RevealCheatCode) return;

        typedCheat = string.Empty;
        revealAll = !revealAll;
        Debug.Log($"[LumiWorld Collection] Cheat {(revealAll ? "BẬT" : "TẮT")}: {(revealAll ? "hiện" : "ẩn lại")} các con chưa mở.");
        Refresh();
    }

    private void Build()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) return;
        rootCanvas = canvas.rootCanvas;
        backdrop = new GameObject("CreatureCollectionBackdrop", typeof(RectTransform), typeof(Image), typeof(Button));
        backdrop.transform.SetParent(transform, false);
        backdrop.transform.SetAsLastSibling();
        LumiWorldUITheme.Stretch(backdrop.GetComponent<RectTransform>());
        backdrop.GetComponent<Image>().color = LumiWorldUITheme.Backdrop;
        backdrop.GetComponent<Button>().transition = Selectable.Transition.None;

        GameObject stage = new GameObject("FitStage", typeof(RectTransform));
        stage.transform.SetParent(backdrop.transform, false);
        stageRect = stage.GetComponent<RectTransform>();
        SyncStageScale(true);
        Image panel = LumiWorldUITheme.CreateRoundedSurface(stageRect, "CollectionWindow", LumiWorldUITheme.Window, LumiWorldUITheme.Edge, 22, 1.5f, 6f, .22f);
        window = panel.rectTransform;
        window.anchorMin = window.anchorMax = window.pivot = new Vector2(.5f, .5f);
        window.anchoredPosition = Vector2.zero;
        window.sizeDelta = new Vector2(PanelWidth, PanelHeight);

        LumiWorldUITheme.CreateLabel(window, "Title", "Creature Collection", 20, LumiWorldUITheme.Text, true);
        RectTransform title = window.Find("Title") as RectTransform;
        LumiWorldUITheme.PlaceTopLeft(title, 56, 13, 400, 34);
        countLabel = LumiWorldUITheme.CreateLabel(window, "Count", "", 12, LumiWorldUITheme.Muted);
        LumiWorldUITheme.PlaceTopLeft(countLabel.rectTransform, 24, 49, 300, 20);
        LumiWorldUITheme.CreateCloseButton(window, 22, 14, Close, 34);

        Image well = LumiWorldUITheme.CreateRoundedSurface(window, "CollectionWell", LumiWorldUITheme.Well, LumiWorldUITheme.Edge, 18, 1, 0, 0);
        LumiWorldUITheme.PlaceTopLeft(well.rectTransform, 24, 82, 832, 454);
        GameObject vp = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
        vp.transform.SetParent(well.transform, false);
        LumiWorldUITheme.Stretch(vp.GetComponent<RectTransform>(), 8);
        vp.GetComponent<Image>().color = new Color(0, 0, 0, .001f);
        scroll = vp.GetComponent<ScrollRect>();
        scroll.horizontal = false;
        GameObject cg = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
        cg.transform.SetParent(vp.transform, false);
        content = cg.GetComponent<RectTransform>();
        content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(0, 1); content.pivot = new Vector2(0, 1);
        content.anchoredPosition = Vector2.zero;
        GridLayoutGroup grid = cg.GetComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(184, 200);
        grid.spacing = new Vector2(15, 15);
        grid.padding = new RectOffset(18, 16, 12, 12);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 4;
        ContentSizeFitter fitter = cg.GetComponent<ContentSizeFitter>(); fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize; fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = vp.GetComponent<RectTransform>(); scroll.content = content;
        scroll.movementType = ScrollRect.MovementType.Clamped;
    }

    private void LateUpdate() => SyncStageScale();

    private void SyncStageScale(bool force = false)
    {
        if (stageRect == null || rootCanvas == null) return;
        float parentScale = transform.lossyScale.x;
        if (!force && lastScreenW == Screen.width && lastScreenH == Screen.height && Mathf.Approximately(lastParentScale, parentScale)) return;
        lastScreenW = Screen.width; lastScreenH = Screen.height; lastParentScale = parentScale;
        float fit = LumiWorldUITheme.ComputeFitScale(this, out Vector2 stageSize);
        stageRect.anchorMin = stageRect.anchorMax = stageRect.pivot = Vector2.zero;
        stageRect.anchoredPosition = Vector2.zero;
        stageRect.sizeDelta = stageSize;
        stageRect.localScale = Vector3.one * fit;
    }

    private void Refresh()
    {
        if (content == null) return;
        for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);

        List<CardData> creatures = GatherCreatureCatalog();
        CardDeskController desk = CardDeskController.Instance;
        EconomySaveSystem economySave = EconomySaveSystem.Instance;

        // Sync any currently held or placed creatures into persistent discovery storage.
        HashSet<string> placedIds = null;
        if (!WorldLaunch.IsVisit)
        {
            if (WorldSaveSystem.Instance != null)
            {
                placedIds = new HashSet<string>();
                WorldSaveSystem.Instance.CollectPlacedCreatureIds(placedIds);
                if (economySave != null && placedIds.Count > 0)
                    economySave.MarkCreaturesDiscovered(placedIds);
            }
            if (economySave != null && desk != null)
            {
                foreach (CardData card in creatures)
                {
                    string id = card.EffectiveCardId;
                    if (desk.GetHeldCount(id) > 0) economySave.MarkCreatureDiscovered(id);
                }
            }
        }

        int discovered = 0;
        foreach (CardData card in creatures)
        {
            string id = card.EffectiveCardId;
            bool isDiscovered = (economySave != null && economySave.IsCreatureDiscovered(id))
                || (desk != null && desk.GetHeldCount(id) > 0)
                || (placedIds != null && placedIds.Contains(id));
            if (isDiscovered) discovered++;
            BuildEntry(card, isDiscovered || revealAll);
        }
        countLabel.text = revealAll
            ? $"{discovered} / {creatures.Count} discovered  ·  showing all (cheat)"
            : $"{discovered} / {creatures.Count} discovered";
    }

    private static List<CardData> GatherCreatureCatalog()
    {
        var byId = new Dictionary<string, CardData>();

        // Prefer the official CardCatalog (Assets/Data/Save/CardCatalog.asset -> Assets/Data/Cards/Creature)
        // so stale duplicates under Resources/Cards do not shadow updated CardData assets.
        CardCatalog catalog = WorldSaveSystem.Instance != null ? WorldSaveSystem.Instance.Cards : null;
        if (catalog != null && catalog.All != null)
        {
            foreach (CardData card in catalog.All)
            {
                if (card == null || card.cardType != CardType.Creature || IsHidden(card)) continue;
                string id = card.EffectiveCardId;
                if (!string.IsNullOrEmpty(id) && !byId.ContainsKey(id)) byId.Add(id, card);
            }
        }

        // Supplement with runtime-created or uncatalogued creature cards (e.g., Hybrids).
        foreach (CardData card in Resources.FindObjectsOfTypeAll<CardData>())
        {
            if (card == null || card.cardType != CardType.Creature || IsHidden(card)) continue;
            string id = card.EffectiveCardId;
            if (!string.IsNullOrEmpty(id) && !byId.ContainsKey(id)) byId.Add(id, card);
        }

        return byId.Values.OrderBy(c => c.cardName).ToList();
    }

    private static bool IsHidden(CardData card)
    {
        return HiddenCardIds.Contains(card.EffectiveCardId) ||
               (!string.IsNullOrEmpty(card.cardName) && HiddenCardNames.Contains(card.cardName.Trim()));
    }

    private void BuildEntry(CardData card, bool isDiscovered)
    {
        Image bg = LumiWorldUITheme.CreateRoundedSurface(content, "Creature_" + card.name, LumiWorldUITheme.Slot, LumiWorldUITheme.Edge, 16, 1, 2, .1f);
        // GridLayoutGroup exclusively controls the cell dimensions and position.
        // Mặt trước (ảnh, tên, độ hiếm) và mặt sau (thông tin tổng quan) nằm trong 2 lớp riêng để lật thẻ.
        RectTransform front = CreateFace(bg.transform, "Front");
        GameObject imageObj = new GameObject("Artwork", typeof(RectTransform), typeof(Image)); imageObj.transform.SetParent(front, false);
        RectTransform artRect = imageObj.GetComponent<RectTransform>();
        artRect.anchorMin = new Vector2(.5f, 1f); artRect.anchorMax = new Vector2(.5f, 1f); artRect.pivot = new Vector2(.5f, 1f);
        artRect.anchoredPosition = new Vector2(0f, -10f);
        float artScale = isDiscovered ? 1f : BackCardScale;
        artRect.sizeDelta = new Vector2(CardArtWidth * artScale, CardArtHeight * artScale);
        Image art = imageObj.GetComponent<Image>();
        art.sprite = isDiscovered ? card.cardImage : GetBackCardSprite();
        art.preserveAspect = true;
        art.raycastTarget = false;
        if (isDiscovered && card.cardImage != null) FrameAsCard(artRect, art, card);
        TextMeshProUGUI name = LumiWorldUITheme.CreateLabel(front, "Name", isDiscovered ? card.cardName : "?", 18, LumiWorldUITheme.Text, true, TextAlignmentOptions.Center, wrap: true);
        RectTransform nameRect = name.rectTransform;
        nameRect.anchorMin = new Vector2(0f, 0f); nameRect.anchorMax = new Vector2(1f, 0f); nameRect.pivot = new Vector2(.5f, 0f);
        nameRect.offsetMin = new Vector2(10f, 27f); nameRect.offsetMax = new Vector2(-10f, 53f);
        TextMeshProUGUI rarity = LumiWorldUITheme.CreateLabel(front, "Rarity", isDiscovered ? card.rarity.ToString() : "?", 14, LumiWorldUITheme.Muted, false, TextAlignmentOptions.Center);
        RectTransform rarityRect = rarity.rectTransform;
        rarityRect.anchorMin = new Vector2(0f, 0f); rarityRect.anchorMax = new Vector2(1f, 0f); rarityRect.pivot = new Vector2(.5f, 0f);
        rarityRect.offsetMin = new Vector2(10f, 8f); rarityRect.offsetMax = new Vector2(-10f, 28f);

        // Chỉ thẻ đã khám phá mới lật được; thẻ chưa mở giữ nguyên mặt úp.
        if (!isDiscovered) return;
        RectTransform back = CreateFace(bg.transform, "Back");
        BuildBackFace(back, card);
        back.gameObject.SetActive(false);

        RectTransform cardRect = bg.rectTransform;
        bg.raycastTarget = true; // nền thẻ mặc định không nhận cú bấm
        Button flip = bg.gameObject.AddComponent<Button>();
        flip.targetGraphic = bg;
        flip.transition = Selectable.Transition.None;
        flip.onClick.AddListener(() =>
        {
            if (flipping.Contains(cardRect)) return;
            GameAudioManager.Instance?.PlayClick();
            StartCoroutine(FlipCard(cardRect, front.gameObject, back.gameObject));
        });
    }

    // ------------------------------------------------------------------
    // Khung thẻ bài cho ảnh thú, cùng kiểu lá úp: viền nâu mảnh, lớp kem, ảnh bo góc, khung độ hiếm nếu có
    // ------------------------------------------------------------------

    private static readonly Color CardEdgeColor = new Color(0.79f, 0.64f, 0.44f, 1f);   // nâu nhạt như mép lá úp
    private static readonly Color CardCreamColor = new Color(0.98f, 0.92f, 0.80f, 1f);  // nền kem như lá úp
    private const float CardEdgeWidth = 2f;
    private const float CardCreamWidth = 5f;

    private static void FrameAsCard(RectTransform artRect, Image art, CardData card)
    {
        // Thu khung về đúng tỉ lệ ảnh (ảnh đang preserveAspect trong ô 150x133).
        Sprite sprite = art.sprite;
        float aspect = sprite.rect.width / Mathf.Max(1f, sprite.rect.height);
        float pad = CardEdgeWidth + CardCreamWidth;
        // Cả khung nằm gọn trong ô cũ để không đè lên tên thẻ bên dưới.
        Vector2 box = artRect.sizeDelta - new Vector2(pad * 2f, pad * 2f);
        Vector2 shown = box.x / box.y > aspect ? new Vector2(box.y * aspect, box.y) : new Vector2(box.x, box.x / aspect);
        artRect.sizeDelta = shown + new Vector2(pad * 2f, pad * 2f);

        Sprite rounded = CardRarityFrameUtility.GetRoundedMaskSprite(10);
        Sprite roundedInner = CardRarityFrameUtility.GetRoundedMaskSprite(7);

        // Lớp ngoài: viền nâu (dùng chính Image của ảnh làm nền)
        art.sprite = rounded;
        art.type = Image.Type.Sliced;
        art.preserveAspect = false;
        art.color = CardEdgeColor;

        Image cream = new GameObject("CardCream", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        cream.transform.SetParent(artRect, false);
        LumiWorldUITheme.Stretch(cream.rectTransform, CardEdgeWidth);
        cream.sprite = rounded;
        cream.type = Image.Type.Sliced;
        cream.color = CardCreamColor;
        cream.raycastTarget = false;

        Image mask = new GameObject("ArtMask", typeof(RectTransform), typeof(Image), typeof(Mask)).GetComponent<Image>();
        mask.transform.SetParent(artRect, false);
        LumiWorldUITheme.Stretch(mask.rectTransform, pad);
        mask.sprite = roundedInner;
        mask.type = Image.Type.Sliced;
        mask.raycastTarget = false;
        mask.GetComponent<Mask>().showMaskGraphic = false;

        Image picture = new GameObject("Picture", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        picture.transform.SetParent(mask.transform, false);
        LumiWorldUITheme.Stretch(picture.rectTransform);
        picture.sprite = sprite;
        picture.preserveAspect = false;
        picture.raycastTarget = false;

        // Khung độ hiếm (Epic / Legend / thú lai) phủ lên như thẻ trên tay bài
        Image rarityOverlay = null, raiseArrow = null, lowerArrow = null;
        CardRarityFrameUtility.ApplyCardOverlays(artRect, card, ref rarityOverlay, ref raiseArrow, ref lowerArrow);
        if (rarityOverlay != null) rarityOverlay.transform.SetAsLastSibling();
    }

    // ------------------------------------------------------------------
    // Lật thẻ: bấm thẻ đã khám phá để xem thông tin tổng quan, bấm lần nữa để lật lại
    // ------------------------------------------------------------------

    private const float FlipHalfSeconds = 0.12f;
    private readonly HashSet<RectTransform> flipping = new HashSet<RectTransform>();

    private static RectTransform CreateFace(Transform parent, string faceName)
    {
        var face = new GameObject(faceName, typeof(RectTransform)).GetComponent<RectTransform>();
        face.SetParent(parent, false);
        LumiWorldUITheme.Stretch(face);
        return face;
    }

    private IEnumerator FlipCard(RectTransform card, GameObject front, GameObject back)
    {
        flipping.Add(card);
        bool showBack = !back.activeSelf;
        for (float t = 0f; t < FlipHalfSeconds && card != null; t += Time.unscaledDeltaTime)
        {
            card.localScale = new Vector3(Mathf.Lerp(1f, 0f, t / FlipHalfSeconds), 1f, 1f);
            yield return null;
        }
        if (card == null) { flipping.Remove(card); yield break; }
        front.SetActive(!showBack);
        back.SetActive(showBack);
        for (float t = 0f; t < FlipHalfSeconds && card != null; t += Time.unscaledDeltaTime)
        {
            card.localScale = new Vector3(Mathf.Lerp(0f, 1f, t / FlipHalfSeconds), 1f, 1f);
            yield return null;
        }
        if (card != null) card.localScale = Vector3.one;
        flipping.Remove(card);
    }

    private static void BuildBackFace(RectTransform back, CardData card)
    {
        var lines = new System.Text.StringBuilder();
        string island = IslandName(card.islandId);
        bool hybrid = BreedingManager.IsKnownHybridCard(card);
        lines.Append("<size=12><color=#8A8279>").Append(card.rarity).Append(" · ").Append(hybrid ? "Hybrid" : "Wild")
             .Append(" · ").Append(island).Append("</color></size>\n\n");

        SpeciesMappingEntry entry = FindSpecies(card, out ResourceProductionCatalog production);
        if (entry != null)
        {
            lines.Append("<b>Habitat</b>\n").Append(ResourceInventoryUIPresentation.LocalizeBiomeName(entry.primaryAffinity.ToString()));
            if (entry.secondaryAffinity != BiomeAffinity.None)
                lines.Append(" <color=#8A8279>(main)</color> · ")
                     .Append(ResourceInventoryUIPresentation.LocalizeBiomeName(entry.secondaryAffinity.ToString()))
                     .Append(" <color=#8A8279>(side)</color>");
            lines.Append("\n\n");

            var produces = new List<string>();
            if (production != null && production.resources != null)
                foreach (var definition in production.resources)
                {
                    if (definition == null || definition.resource == null || definition.requirements == null) continue;
                    if (!definition.requirements.Exists(r => r != null && string.Equals(r.gddSpeciesKey, entry.gddKey, System.StringComparison.OrdinalIgnoreCase)))
                        continue;
                    string resName = ResourceInventoryUIPresentation.LocalizeResourceName(definition.ResourceId, definition.resource.resourceName);
                    if (!produces.Contains(resName)) produces.Add(resName);
                }
            lines.Append("<b>Helps produce</b>\n");
            if (produces.Count == 0) lines.Append("<color=#8A8279>—</color>");
            else
            {
                int shown = Mathf.Min(4, produces.Count);
                lines.Append(string.Join(", ", produces.GetRange(0, shown)));
                if (produces.Count > shown) lines.Append($" +{produces.Count - shown}");
            }
        }
        else
        {
            lines.Append("<color=#8A8279>Habitat info is not available yet.</color>");
        }

        TextMeshProUGUI title = LumiWorldUITheme.CreateLabel(back, "BackName", card.cardName, 16, LumiWorldUITheme.Text, true, TextAlignmentOptions.TopLeft, wrap: true);
        RectTransform titleRect = title.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 1f); titleRect.anchorMax = new Vector2(1f, 1f); titleRect.pivot = new Vector2(.5f, 1f);
        titleRect.offsetMin = new Vector2(14f, -38f); titleRect.offsetMax = new Vector2(-14f, -12f);

        TextMeshProUGUI body = LumiWorldUITheme.CreateLabel(back, "Overview", lines.ToString(), 12, LumiWorldUITheme.Text, false, TextAlignmentOptions.TopLeft, wrap: true);
        body.richText = true;
        body.enableAutoSizing = true;
        body.fontSizeMin = 9.5f;
        body.fontSizeMax = 12f;
        RectTransform bodyRect = body.rectTransform;
        bodyRect.anchorMin = Vector2.zero; bodyRect.anchorMax = Vector2.one;
        bodyRect.offsetMin = new Vector2(14f, 30f); bodyRect.offsetMax = new Vector2(-14f, -42f);

        TextMeshProUGUI hint = LumiWorldUITheme.CreateLabel(back, "Hint", "Tap to flip back", 10.5f, LumiWorldUITheme.Muted, false, TextAlignmentOptions.Center);
        RectTransform hintRect = hint.rectTransform;
        hintRect.anchorMin = new Vector2(0f, 0f); hintRect.anchorMax = new Vector2(1f, 0f); hintRect.pivot = new Vector2(.5f, 0f);
        hintRect.offsetMin = new Vector2(10f, 8f); hintRect.offsetMax = new Vector2(-10f, 26f);
    }

    private static SpeciesMappingEntry FindSpecies(CardData card, out ResourceProductionCatalog production)
    {
        production = HabitatRuntimeManager.TryGetActive(out var habitats) ? habitats.Catalog : null;
        var registry = production != null ? production.speciesRegistry : null;
        if (registry == null || registry.entries == null) return null;
        string speciesId = card.animalSpeciesData != null ? card.animalSpeciesData.speciesID : null;
        foreach (var entry in registry.entries)
        {
            if (entry == null) continue;
            if (entry.creatureCard == card) return entry;
            if (!string.IsNullOrEmpty(speciesId) && entry.SpeciesId == speciesId) return entry;
        }
        foreach (var entry in registry.entries)
            if (entry != null && entry.creatureCard != null && entry.creatureCard.EffectiveCardId == card.EffectiveCardId) return entry;
        return null;
    }

    private static string IslandName(string islandId)
    {
        string id = string.IsNullOrEmpty(islandId) ? "starter" : islandId;
        var islands = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
        string name = islands != null && islands.Catalog != null ? islands.Catalog.Find(id)?.displayName : null;
        if (!string.IsNullOrEmpty(name)) return name;
        switch (id)
        {
            case "wet": return "Wet Island";
            case "desert": return "Ember Dune";
            case "frost": return "Frostveil";
            default: return "Starter";
        }
    }

    private static Sprite GetBackCardSprite()
    {
        if (backCardSprite == null)
            backCardSprite = Resources.Load<Sprite>(BackCardResourcePath);
        return backCardSprite;
    }
}
