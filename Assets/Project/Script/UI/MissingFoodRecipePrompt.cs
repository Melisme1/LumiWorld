using System;
using System.Collections.Generic;
using System.Text;
using LumiWorld.Acs;
using LumiWorld.Economy.Crafting;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Shared hover tooltip and click-to-craft recipe modal for unowned (0-stock) creature foods.
/// Reused across HabitatCreaturePanelUI, AutoFeedUI, and MapStructureInfoUI without duplicating UI logic.
/// </summary>
public static class MissingFoodRecipePrompt
{
    public sealed class HoverTooltipController
    {
        private readonly Transform parent;
        private RectTransform boxRect;
        private TextMeshProUGUI titleText;
        private TextMeshProUGUI bodyText;

        public HoverTooltipController(Transform parentTransform)
        {
            parent = parentTransform;
        }

        public void Show(RectTransform anchorRect, string title, string body)
        {
            if (parent == null || anchorRect == null) return;
            EnsureBuilt();

            titleText.text = title ?? string.Empty;
            bodyText.text = body ?? string.Empty;

            boxRect.gameObject.SetActive(true);
            boxRect.SetAsLastSibling();
            bodyText.ForceMeshUpdate();
            float bodyH = Mathf.Clamp(Mathf.Ceil(bodyText.GetPreferredValues(body ?? string.Empty, 256f, 0f).y), 20f, 160f);
            float tipH = 38f + bodyH;
            boxRect.sizeDelta = new Vector2(280f, tipH);

            if (boxRect.parent is RectTransform parentRt)
            {
                Vector3[] corners = new Vector3[4];
                anchorRect.GetWorldCorners(corners);
                Vector3 topMidWorld = (corners[1] + corners[2]) * 0.5f;
                Vector2 localPt = parentRt.InverseTransformPoint(topMidWorld);

                float halfParentW = Mathf.Max(80f, parentRt.rect.width * 0.5f - 148f);
                float maxTopY = Mathf.Max(40f, parentRt.rect.height * 0.5f - tipH - 12f);
                float clampedX = Mathf.Clamp(localPt.x, -halfParentW, halfParentW);
                float posY = localPt.y + 8f;
                if (posY > maxTopY)
                {
                    Vector3 botMidWorld = (corners[0] + corners[3]) * 0.5f;
                    Vector2 botLocal = parentRt.InverseTransformPoint(botMidWorld);
                    posY = botLocal.y - tipH - 8f;
                }
                boxRect.anchoredPosition = new Vector2(clampedX, posY);
            }

            var graphic = boxRect.GetComponent<RoundedCapsuleGraphic>();
            if (graphic != null) graphic.SetAllDirty();
        }

        public void Hide()
        {
            if (boxRect != null && boxRect.gameObject.activeSelf)
            {
                boxRect.gameObject.SetActive(false);
            }
        }

        private void EnsureBuilt()
        {
            if (boxRect != null) return;
            var bg = LumiWorldUITheme.CreateVectorSurface(
                parent,
                "MissingFoodRecipeTooltip",
                new Color(0.16f, 0.14f, 0.12f, 0.96f),
                new Color(0.42f, 0.37f, 0.32f, 1f),
                radius: 12f,
                borderThickness: 1.2f,
                shadowDepth: 4f,
                shadowAlpha: 0.24f,
                fullCapsule: false,
                raycastTarget: false);
            boxRect = bg.rectTransform;
            boxRect.anchorMin = boxRect.anchorMax = new Vector2(0.5f, 0.5f);
            boxRect.pivot = new Vector2(0.5f, 0f);
            boxRect.sizeDelta = new Vector2(280f, 80f);

            titleText = LumiWorldUITheme.CreateLabel(boxRect, "Title", "", 12.5f, new Color(0.98f, 0.89f, 0.67f, 1f), headingFont: true, align: TextAlignmentOptions.MidlineLeft);
            SetTopLeft(titleText.rectTransform, new Vector2(12f, -8f), new Vector2(256f, 18f));

            bodyText = LumiWorldUITheme.CreateLabel(boxRect, "Body", "", 11.5f, new Color(0.96f, 0.94f, 0.90f, 1f), headingFont: false, align: TextAlignmentOptions.TopLeft, wrap: true);
            bodyText.fontStyle = FontStyles.Normal;
            bodyText.richText = true;
            SetTopLeft(bodyText.rectTransform, new Vector2(12f, -28f), new Vector2(256f, 150f));

            boxRect.gameObject.SetActive(false);
        }
    }

    public sealed class HoverTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private RectTransform targetRect;
        private string titleText;
        private string bodyText;
        private Action<RectTransform, string, string> onEnter;
        private Action onExit;

        public void Configure(
            RectTransform target,
            string title,
            string body,
            Action<RectTransform, string, string> enterCb,
            Action exitCb)
        {
            targetRect = target;
            titleText = title;
            bodyText = body;
            onEnter = enterCb;
            onExit = exitCb;
        }

        public void OnPointerEnter(PointerEventData eventData) => onEnter?.Invoke(targetRect, titleText, bodyText);
        public void OnPointerExit(PointerEventData eventData) => onExit?.Invoke();
        private void OnDisable() => onExit?.Invoke();
    }

    public static void AttachHoverTooltip(GameObject host, RectTransform anchorRect, string foodId, HoverTooltipController controller)
    {
        if (host == null || controller == null || string.IsNullOrEmpty(foodId)) return;
        BuildTooltipContent(foodId, out string title, out string body);
        var trig = host.GetComponent<HoverTrigger>();
        if (trig == null) trig = host.AddComponent<HoverTrigger>();
        trig.Configure(anchorRect, title, body, controller.Show, controller.Hide);
    }

    public static void DetachHoverTooltip(GameObject host)
    {
        if (host == null) return;
        var trig = host.GetComponent<HoverTrigger>();
        if (trig != null)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(trig);
            else UnityEngine.Object.DestroyImmediate(trig);
        }
    }

    public static void BuildTooltipContent(string foodId, out string title, out string body)
    {
        ResourceData foodRes = CraftingCatalog.GetResource(foodId) ?? ResourceCatalog.Find(foodId);
        string foodName = ResourceInventoryUIPresentation.LocalizeResourceName(foodId, foodRes != null ? foodRes.resourceName : foodId);
        CraftingRecipeData recipe = CraftingCatalog.FindByOutput(foodId);

        if (recipe == null)
        {
            title = foodName;
            body = "Crafted creature food (no recipe found).";
            return;
        }

        title = $"{foodName} · Recipe (×{Mathf.Max(1, recipe.outputAmount)})";
        var inventory = ResourceInventory.Instance;
        var sb = new StringBuilder();
        if (recipe.inputs != null)
        {
            for (int i = 0; i < recipe.inputs.Count; i++)
            {
                var input = recipe.inputs[i];
                if (string.IsNullOrEmpty(input.resourceId)) continue;
                ResourceData inRes = CraftingCatalog.GetResource(input.resourceId);
                string inName = ResourceInventoryUIPresentation.LocalizeResourceName(
                    input.resourceId,
                    inRes != null ? inRes.resourceName : input.resourceId);
                int owned = inventory != null ? inventory.GetAmount(input.resourceId) : 0;
                bool enough = owned >= input.amount;
                string col = enough ? "#9BE08E" : "#F39A8B";
                if (sb.Length > 0) sb.Append('\n');
                sb.Append($"• {inName}: <color={col}>{owned}/{input.amount}</color>");
            }
        }
        if (sb.Length > 0) sb.Append('\n');
        string durStr = recipe.craftDurationSeconds > 0f ? $"{recipe.craftDurationSeconds:0.#}s" : "Instant";
        sb.Append($"<color=#E6D7BA>Time: {durStr} · Click to Craft →</color>");
        body = sb.ToString();
    }

    public static GameObject OpenRecipeModalForFood(
        Transform parent,
        string foodId,
        string speciesId = "",
        CreatureFoodPreference pref = CreatureFoodPreference.Normal,
        Action onBeforeOpenCrafting = null)
    {
        double satiety = 20d;
        var production = ResourceProductionRuntime.Instance;
        if (production != null && production.FoodTypes != null)
        {
            foreach (var f in production.FoodTypes)
            {
                if (f != null && string.Equals(f.ResourceId, foodId, StringComparison.OrdinalIgnoreCase))
                {
                    satiety = f.SatietyPerUnit;
                    break;
                }
            }
        }
        int careGain = CreatureEnhancementRules.GetCareGainFromFood(speciesId ?? string.Empty, foodId, pref, 1);
        return OpenRecipeModal(parent, foodId, satiety, careGain, onBeforeOpenCrafting);
    }

    public static GameObject OpenRecipeModal(
        Transform parent,
        string foodId,
        double satietyGain,
        int careGain,
        Action onBeforeOpenCrafting = null)
    {
        if (parent == null || string.IsNullOrEmpty(foodId)) return null;

        ResourceData foodRes = CraftingCatalog.GetResource(foodId) ?? ResourceCatalog.Find(foodId);
        string foodName = ResourceInventoryUIPresentation.LocalizeResourceName(foodId, foodRes != null ? foodRes.resourceName : foodId);
        CraftingRecipeData recipe = CraftingCatalog.FindByOutput(foodId);

        var overlay = new GameObject("MissingFoodRecipeModal", typeof(RectTransform), typeof(Image), typeof(Button));
        overlay.transform.SetParent(parent, false);
        EconomyHUD.Stretch(overlay.GetComponent<RectTransform>());
        var dimImg = overlay.GetComponent<Image>();
        dimImg.color = LumiWorldUITheme.Backdrop;
        dimImg.raycastTarget = true;
        overlay.AddComponent<ResourceUIInputBlocker>();

        void CloseModal()
        {
            if (overlay != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(overlay);
                else UnityEngine.Object.DestroyImmediate(overlay);
            }
        }

        var dimBtn = overlay.GetComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        dimBtn.onClick.AddListener(CloseModal);

        int inputCount = recipe != null && recipe.inputs != null ? recipe.inputs.Count : 0;
        float rowH = 52f;
        float gap = 8f;
        float listH = inputCount > 0 ? (inputCount * rowH + Mathf.Max(0, inputCount - 1) * gap) : 52f;
        float modalW = 420f;
        float modalH = 196f + listH;

        var cardBg = LumiWorldUITheme.CreateVectorSurface(
            overlay.transform,
            "RecipeCard",
            LumiWorldUITheme.Window,
            LumiWorldUITheme.Edge,
            radius: 20f,
            borderThickness: 1.5f,
            shadowDepth: 6f,
            shadowAlpha: 0.24f,
            fullCapsule: false,
            raycastTarget: true);
        RectTransform cardRt = cardBg.rectTransform;
        cardRt.anchorMin = cardRt.anchorMax = cardRt.pivot = new Vector2(0.5f, 0.5f);
        cardRt.sizeDelta = new Vector2(modalW, modalH);
        cardBg.gameObject.AddComponent<ResourceUIInputBlocker>();

        // Food icon
        var iconWell = LumiWorldUITheme.CreateVectorSurface(
            cardRt, "IconWell", LumiWorldUITheme.Slot, LumiWorldUITheme.Edge,
            radius: 14f, borderThickness: 1.1f, shadowDepth: 0f, shadowAlpha: 0f, fullCapsule: false, raycastTarget: false);
        SetTopLeft(iconWell.rectTransform, new Vector2(20f, -18f), new Vector2(54f, 54f));
        if (foodRes != null && foodRes.icon != null)
        {
            var icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icObj.transform.SetParent(iconWell.transform, false);
            LumiWorldUITheme.Stretch(icObj.GetComponent<RectTransform>(), 5f);
            var icImg = icObj.GetComponent<Image>();
            icImg.sprite = foodRes.icon;
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;
        }

        var titleLbl = LumiWorldUITheme.CreateLabel(cardRt, "Title", foodName, 19f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        titleLbl.enableAutoSizing = true;
        titleLbl.fontSizeMin = 14f;
        titleLbl.fontSizeMax = 19f;
        SetTopLeft(titleLbl.rectTransform, new Vector2(84f, -18f), new Vector2(modalW - 142f, 26f));

        int gainPct = Mathf.Max(1, Mathf.RoundToInt((float)satietyGain));
        string subInfo = recipe != null
            ? $"Out of stock · +{gainPct}% fullness" + (careGain > 0 ? $" · +{careGain} Care" : "") + $" · Makes ×{Mathf.Max(1, recipe.outputAmount)}"
            : $"Out of stock · +{gainPct}% fullness";
        var subLbl = LumiWorldUITheme.CreateLabel(cardRt, "SubInfo", subInfo, 12f, LumiWorldUITheme.Muted, headingFont: false, align: TextAlignmentOptions.MidlineLeft);
        subLbl.fontStyle = FontStyles.Normal;
        SetTopLeft(subLbl.rectTransform, new Vector2(84f, -46f), new Vector2(modalW - 108f, 20f));

        Button closeX = LumiWorldUITheme.CreateCloseButton(cardRt, 16f, 16f, CloseModal, 32f);
        closeX.gameObject.AddComponent<DialogButtonJuice>();

        var div = new GameObject("Divider", typeof(RectTransform), typeof(Image));
        div.transform.SetParent(cardRt, false);
        SetTopLeft(div.GetComponent<RectTransform>(), new Vector2(20f, -84f), new Vector2(modalW - 40f, 1.5f));
        div.GetComponent<Image>().color = LumiWorldUITheme.Inset;
        div.GetComponent<Image>().raycastTarget = false;

        string durText = recipe != null && recipe.craftDurationSeconds > 0f ? $" · {recipe.craftDurationSeconds:0.#}s" : "";
        var ingHdr = LumiWorldUITheme.CreateLabel(cardRt, "IngredientsHeader", $"REQUIRED INGREDIENTS{durText}", 11.5f, LumiWorldUITheme.Muted, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
        SetTopLeft(ingHdr.rectTransform, new Vector2(22f, -94f), new Vector2(modalW - 44f, 18f));

        float curY = -118f;
        var inventory = ResourceInventory.Instance;
        if (recipe == null || recipe.inputs == null || recipe.inputs.Count == 0)
        {
            var noneCard = LumiWorldUITheme.CreateVectorSurface(
                cardRt, "NoRecipe", LumiWorldUITheme.Surface, LumiWorldUITheme.Edge,
                radius: 12f, borderThickness: 1f, shadowDepth: 0f, shadowAlpha: 0f, fullCapsule: false, raycastTarget: false);
            SetTopLeft(noneCard.rectTransform, new Vector2(20f, curY), new Vector2(modalW - 40f, rowH));
            var noneLbl = LumiWorldUITheme.CreateLabel(noneCard.transform, "Msg", "Craft this dish in the Crafting Workshop.", 13f, LumiWorldUITheme.Muted, headingFont: false, align: TextAlignmentOptions.Center);
            LumiWorldUITheme.Stretch(noneLbl.rectTransform, 8f);
        }
        else
        {
            for (int i = 0; i < recipe.inputs.Count; i++)
            {
                var input = recipe.inputs[i];
                ResourceData inRes = CraftingCatalog.GetResource(input.resourceId);
                string inName = ResourceInventoryUIPresentation.LocalizeResourceName(
                    input.resourceId,
                    inRes != null ? inRes.resourceName : input.resourceId);
                int owned = inventory != null ? inventory.GetAmount(input.resourceId) : 0;
                bool enough = owned >= input.amount;

                var rowBg = LumiWorldUITheme.CreateVectorSurface(
                    cardRt, "Ing_" + i, LumiWorldUITheme.Surface, LumiWorldUITheme.Edge,
                    radius: 12f, borderThickness: 1.1f, shadowDepth: 0f, shadowAlpha: 0f, fullCapsule: false, raycastTarget: false);
                SetTopLeft(rowBg.rectTransform, new Vector2(20f, curY), new Vector2(modalW - 40f, rowH));

                var icBox = LumiWorldUITheme.CreateVectorSurface(
                    rowBg.transform, "IcBox", LumiWorldUITheme.Slot, LumiWorldUITheme.Edge,
                    radius: 10f, borderThickness: 1f, shadowDepth: 0f, shadowAlpha: 0f, fullCapsule: false, raycastTarget: false);
                SetTopLeft(icBox.rectTransform, new Vector2(8f, -7f), new Vector2(38f, 38f));
                if (inRes != null && inRes.icon != null)
                {
                    var iObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                    iObj.transform.SetParent(icBox.transform, false);
                    LumiWorldUITheme.Stretch(iObj.GetComponent<RectTransform>(), 4f);
                    var iImg = iObj.GetComponent<Image>();
                    iImg.sprite = inRes.icon;
                    iImg.preserveAspect = true;
                    iImg.raycastTarget = false;
                }

                var iNameLbl = LumiWorldUITheme.CreateLabel(rowBg.transform, "Name", inName, 14f, LumiWorldUITheme.Text, headingFont: true, align: TextAlignmentOptions.MidlineLeft);
                SetTopLeft(iNameLbl.rectTransform, new Vector2(54f, -6f), new Vector2(214f, 22f));

                string sourceHint = ResolveIngredientSourceLabel(input.resourceId);
                var iSrcLbl = LumiWorldUITheme.CreateLabel(rowBg.transform, "Source", sourceHint, 11.5f, LumiWorldUITheme.Muted, headingFont: false, align: TextAlignmentOptions.MidlineLeft);
                iSrcLbl.fontStyle = FontStyles.Normal;
                SetTopLeft(iSrcLbl.rectTransform, new Vector2(54f, -27f), new Vector2(214f, 18f));

                var countLbl = LumiWorldUITheme.CreateLabel(
                    rowBg.transform,
                    "Count",
                    $"{owned} / {input.amount}",
                    14.5f,
                    enough ? LumiWorldUITheme.Success : LumiWorldUITheme.Error,
                    headingFont: true,
                    align: TextAlignmentOptions.MidlineRight);
                countLbl.rectTransform.anchorMin = countLbl.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                countLbl.rectTransform.pivot = new Vector2(1f, 0.5f);
                countLbl.rectTransform.anchoredPosition = new Vector2(-14f, 0f);
                countLbl.rectTransform.sizeDelta = new Vector2(88f, 28f);

                curY -= rowH + gap;
            }
        }

        // Footer buttons: [Close] and [Go to Crafting]
        Button closeBtn = LumiWorldUITheme.CreatePillButton(
            cardRt, "CloseBtn", "Close", null, primary: false, fontSize: 14f, onClick: CloseModal, out _, out _, out _, radius: 20);
        closeBtn.gameObject.AddComponent<DialogButtonJuice>();
        RectTransform cBtnRt = closeBtn.GetComponent<RectTransform>();
        cBtnRt.anchorMin = cBtnRt.anchorMax = cBtnRt.pivot = new Vector2(0f, 0f);
        cBtnRt.anchoredPosition = new Vector2(20f, 18f);
        cBtnRt.sizeDelta = new Vector2(130f, 40f);

        Button craftBtn = LumiWorldUITheme.CreatePillButton(
            cardRt,
            "GoToCraftingBtn",
            "Go to Crafting",
            "G-02",
            primary: true,
            fontSize: 14f,
            onClick: () =>
            {
                GameAudioManager.Instance?.PlayClick();
                CloseModal();
                onBeforeOpenCrafting?.Invoke();
                OpenCraftingForRecipe(recipe);
            },
            out _,
            out _,
            out _,
            radius: 20);
        craftBtn.gameObject.AddComponent<DialogButtonJuice>();
        RectTransform crBtnRt = craftBtn.GetComponent<RectTransform>();
        crBtnRt.anchorMin = crBtnRt.anchorMax = crBtnRt.pivot = new Vector2(1f, 0f);
        crBtnRt.anchoredPosition = new Vector2(-20f, 18f);
        crBtnRt.sizeDelta = new Vector2(236f, 40f);

        overlay.transform.SetAsLastSibling();
        return overlay;
    }

    public static void OpenCraftingForRecipe(CraftingRecipeData recipe)
    {
        var craftingUI = UnityEngine.Object.FindAnyObjectByType<CraftingUI>(FindObjectsInactive.Include);
        if (craftingUI == null) return;
        if (recipe != null)
        {
            craftingUI.OpenRecipe(recipe);
        }
        else
        {
            craftingUI.Open();
        }
    }

    private static string ResolveIngredientSourceLabel(string resourceId)
    {
        if (string.IsNullOrEmpty(resourceId)) return "Resource";
        if (CraftingCatalog.FindByOutput(resourceId) != null) return "Craft in Workshop";
        string lower = resourceId.ToLowerInvariant();
        if (lower.Contains("leafwood") || lower.Contains("oak") || lower.Contains("sticks") || lower.Contains("tender_leaves") || lower.Contains("raspberries") || lower.Contains("acorns"))
            return "Leafwood harvest";
        if (lower.Contains("bloomfield") || lower.Contains("daisies") || lower.Contains("dandelion") || lower.Contains("nectar") || lower.Contains("lavender") || lower.Contains("wheat"))
            return "Bloomfield harvest";
        if (lower.Contains("windheath") || lower.Contains("foxtail") || lower.Contains("lichen") || lower.Contains("rosemary") || lower.Contains("juniper") || lower.Contains("flax") || lower.Contains("blueberries"))
            return "Windheath harvest";
        return "Biome harvest";
    }

    private static void SetTopLeft(RectTransform rect, Vector2 pos, Vector2 size)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
    }
}
