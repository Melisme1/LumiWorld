using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using LumiWorld.Acs;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// V2 World Visiting Overlay directly over the Gameplay scene (replaces old separate WorldMap scene):
/// - Deckled/torn handmade watercolor paper ocean chart with 3D Bi-Fold (2-half) open/close animation.
/// - Data-driven modular islands via WorldMapRegionCatalog; clicking an unlocked island highlights its exact
///   coastline silhouette via LumiWorld/UI/IslandOutline shader and filters the right ledger HUD.
/// - Locked/upcoming islands render desaturated dark-gray ("Locked · Coming Soon") without noisy clouds.
/// - Streamlined Warm Parchment right HUD built 100% with vector RoundedCapsuleGraphic (zero 9-slice scratching/blur),
///   Philosopher + Nunito SDF typography, clustered/paginated explorer rows (inline Listings + Visit), Search,
///   and compact bottom Your Island bar.
/// </summary>
[DisallowMultipleComponent]
public sealed class WorldMapOverlayUI : MonoBehaviour
{
    public static WorldMapOverlayUI Instance { get; private set; }

    /// <summary>Set before visiting from overlay so "Back to map" in VisitWorld reopens the map cleanly.</summary>
    public static bool ReopenOnGameplayLoad { get; set; }
    public static string ReopenRegionId { get; set; }
    public static string ReopenPlayerId { get; set; }

    // 1280x720 reference design layout constants (matches CardDeskController & IslandNavigationUI)
    private const float MapWidth = 912f;
    private const float MapHeight = 596f;
    private const float MapCenterX = -152f;
    private const float HudWidth = 288f;
    private const float HudHeight = 576f;
    private const float HudCenterX = 466f;
    private const int PageSize = 6;
    private const int MaxPinsPerRegion = 4;
    private const float UnfoldDuration = 0.36f;
    private const float FoldCloseDuration = 0.22f;

    // Warm Parchment & Botanical palette harmonizing with the Deckled Paper Map
    private static readonly Color ColParchmentPanel   = new Color(0.961f, 0.937f, 0.894f, 1f); // #F5EFE4
    private static readonly Color ColParchmentWell    = new Color(0.918f, 0.882f, 0.820f, 1f); // #EAE1D1
    private static readonly Color ColParchmentCard    = new Color(0.980f, 0.965f, 0.933f, 1f); // #FAF6EE
    private static readonly Color ColParchmentSelected= new Color(1.000f, 0.992f, 0.973f, 1f); // #FFFDF8
    private static readonly Color ColParchmentFooter  = new Color(0.933f, 0.902f, 0.843f, 1f); // #EEE6D7
    private static readonly Color ColParchmentBtnIdle = new Color(0.933f, 0.906f, 0.851f, 1f); // #EEE7D9
    private static readonly Color ColParchmentBorder  = new Color(0.831f, 0.784f, 0.706f, 1f); // #D4C8B4
    private static readonly Color ColInkDark          = new Color(0.196f, 0.149f, 0.110f, 1f); // #32261C
    private static readonly Color ColInkSepia         = new Color(0.486f, 0.431f, 0.369f, 1f); // #7C6E5E
    private static readonly Color ColBotanicalGreen   = new Color(0.329f, 0.537f, 0.259f, 1f); // #548942
    private static readonly Color ColWarmGoldRim      = new Color(0.965f, 0.855f, 0.541f, 1f); // #F6DA8A
    private static readonly Color ColLockedPlaqueBg   = new Color(0.220f, 0.267f, 0.298f, 0.84f);
    private static readonly Color ColLockedPlaqueEdge = new Color(0.518f, 0.596f, 0.635f, 0.90f);
    private static readonly Color ColLockedText       = new Color(0.910f, 0.933f, 0.949f, 1f);
    private static readonly Color ColLockedSubText    = new Color(0.714f, 0.776f, 0.816f, 1f);
    private static readonly Color ColYouPinBg         = new Color(0.961f, 0.980f, 0.941f, 1f);
    private static readonly Color ColHarmonyTeal      = new Color(0.282f, 0.635f, 0.682f, 1f);

    private static readonly int PropOutlineStrength   = Shader.PropertyToID("_OutlineStrength");
    private static readonly int PropOutlineWidth      = Shader.PropertyToID("_OutlineWidth");
    private static readonly int PropOutlineColor      = Shader.PropertyToID("_OutlineColor");
    private static readonly int PropGlowColor         = Shader.PropertyToID("_GlowColor");
    private static readonly int PropDesaturate        = Shader.PropertyToID("_Desaturate");
    private static readonly int PropLockedTint        = Shader.PropertyToID("_LockedTint");
    private static readonly int PropLockedTintAmount  = Shader.PropertyToID("_LockedTintAmount");
    private static readonly int PropBrightness        = Shader.PropertyToID("_Brightness");

    private sealed class RegionView
    {
        public WorldMapRegionCatalog.RegionEntry config;
        public RectTransform rootRect;
        public Image islandImage;
        public Material islandMat;
        public RoundedCapsuleGraphic plaqueBg;
        public TextMeshProUGUI plaqueTitle;
        public TextMeshProUGUI plaqueSub;
        public bool isHovered;
        public float currentOutline;
        public float currentScale = 1f;
        public int sharedCount;
        public Vector2 mapSpaceCenter;
        public float diameter;
    }

    private sealed class MapPinView
    {
        public WorldMapIsland island;
        public RectTransform rect;
        public RoundedCapsuleGraphic bg;
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI scoreText;
        public bool isYou;
    }

    private sealed class ListRowView
    {
        public WorldMapIsland island;
        public RectTransform rect;
        public RoundedCapsuleGraphic cardBg;
        public RoundedCapsuleGraphic rankBg;
        public TextMeshProUGUI rankText;
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI harmonyText;
        public RoundedCapsuleGraphic visitBg;
        public TextMeshProUGUI visitText;
    }

    // Root & Canvas
    private Canvas rootCanvas;
    private GameObject overlayRoot;
    private CanvasGroup backdropGroup;
    private RectTransform stageRect;

    // Bi-Fold Map Stage
    private RectTransform mapRoot;
    private RectTransform leftLeaf;
    private RectTransform rightLeaf;
    private BiFoldLeafEffect leftLeafEffect;
    private BiFoldLeafEffect rightLeafEffect;
    private Image leftCreaseShadow;
    private Image rightCreaseShadow;
    private CanvasGroup mapOverlayDetailsGroup;
    private WorldMapSeaRoutesGraphic seaRoutesGraphic;
    private RectTransform pinsContainer;

    // Right Parchment Ledger HUD
    private RectTransform hudRect;
    private CanvasGroup hudGroup;
    private TextMeshProUGUI headerRegionTitle;
    private GameObject allFilterResetBtnObj;
    private TMP_InputField searchInput;
    private TextMeshProUGUI listMetaText;
    private Button prevPageBtn;
    private Button nextPageBtn;
    private RectTransform rowsContainer;
    private TextMeshProUGUI emptyOrStatusText;
    private TextMeshProUGUI footerOwnInfoText;
    private TextMeshProUGUI footerStatusText;
    private Button footerPrimaryBtn;
    private RoundedCapsuleGraphic footerPrimaryBg;
    private TextMeshProUGUI footerPrimaryLabel;
    private Button footerUnshareBtn;

    // Auxiliary popup & state
    private ListingsWindow listingsWindow;
    private WorldMapRegionCatalog catalog;
    private readonly List<RegionView> regionViews = new List<RegionView>();
    private readonly Dictionary<string, RegionView> regionById = new Dictionary<string, RegionView>(StringComparer.OrdinalIgnoreCase);
    private readonly List<MapPinView> activePins = new List<MapPinView>();
    private readonly List<ListRowView> activeRows = new List<ListRowView>();
    private readonly Dictionary<string, WorldRegionClusterDto> regionSummaries = new Dictionary<string, WorldRegionClusterDto>(StringComparer.OrdinalIgnoreCase);

    private string activeRegionId = "starter"; // null = All regions
    private string selectedPlayerId;
    private string activeSearchQuery = string.Empty;
    private int currentPage = 1;
    private int totalEntriesInFilter;
    private bool hasMorePages;
    private WorldMapIsland ownIsland;
    private bool ownChecked;
    private bool isBusy;
    private bool isAnimatingClose;
    private int fetchVersion;
    private int lastScreenW;
    private int lastScreenH;
    private float lastCanvasScale;
    private Coroutine foldRoutine;
    private Coroutine refreshRoutine;
    private Coroutine pageRoutine;
    private Coroutine statusClearRoutine;

    private static readonly Dictionary<string, Sprite> s_SpriteCache = new Dictionary<string, Sprite>(StringComparer.Ordinal);
    private static Sprite s_DiamondSprite;

    public bool IsOpen => overlayRoot != null && overlayRoot.activeSelf && !isAnimatingClose;

    /// <summary>Gets or spawns the singleton WorldMapOverlayUI on the active Gameplay canvas.</summary>
    public static WorldMapOverlayUI EnsureInstance()
    {
        if (Instance != null) return Instance;
        Instance = FindAnyObjectByType<WorldMapOverlayUI>(FindObjectsInactive.Include);
        if (Instance != null) return Instance;

        GameObject go = new GameObject("WorldMapOverlayUI");
        Instance = go.AddComponent<WorldMapOverlayUI>();
        return Instance;
    }

    public static void OpenOrToggle()
    {
        if (WorldLaunch.IsVisit) return;
        WorldMapOverlayUI ui = EnsureInstance();
        if (ui.IsOpen) ui.Close();
        else ui.Open();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        catalog = WorldMapRegionCatalog.LoadOrDefault();
    }

    private void Start()
    {
        if (ReopenOnGameplayLoad && !WorldLaunch.IsVisit)
        {
            string reg = ReopenRegionId;
            string pid = ReopenPlayerId;
            ReopenOnGameplayLoad = false;
            ReopenRegionId = null;
            ReopenPlayerId = null;
            Open(reg, pid);
        }
    }

    private void OnDestroy()
    {
        EconomyHUD.UnregisterWindow(overlayRoot);
        for (int i = 0; i < regionViews.Count; i++)
        {
            if (regionViews[i].islandMat != null)
                Destroy(regionViews[i].islandMat);
        }
        if (Instance == this) Instance = null;
    }

    private int seenIslands;
    private float nextMapRefresh;
    private void Update()
    {
        if (IsOpen && !isBusy && GameSession.Ready && seenIslands != PlayerLiveUpdates.Islands &&
            Time.unscaledTime >= nextMapRefresh) RefreshAllData();
        if (overlayRoot == null || !overlayRoot.activeSelf) return;

        SyncResponsiveScale();
        AnimateIslandHighlights();

        Keyboard kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame && !isAnimatingClose)
        {
            if (listingsWindow != null && listingsWindow.IsOpen)
            {
                listingsWindow.Close();
            }
            else if (searchInput != null && searchInput.isFocused)
            {
                searchInput.DeactivateInputField();
            }
            else
            {
                Close();
            }
        }
    }

    // =========================================================
    // OPEN / CLOSE + BI-FOLD 3D ANIMATION
    // =========================================================

    public void Open(string focusRegionId = null, string focusPlayerId = null)
    {
        if (WorldLaunch.IsVisit) return;
        BuildOverlayIfNeeded();
        if (overlayRoot == null) return;

        // Default to player's highest unlocked island (or focusRegionId when returning from a visit)
        if (!string.IsNullOrEmpty(focusRegionId) && regionById.TryGetValue(focusRegionId, out RegionView focusReg) && focusReg.config.isAvailableInGame)
        {
            activeRegionId = focusReg.config.regionId;
        }
        else
        {
            string localHighest = WorldShareService.ResolveLocalHighestIslandId();
            activeRegionId = regionById.TryGetValue(localHighest, out RegionView localReg) && localReg.config.isAvailableInGame
                ? localReg.config.regionId
                : "starter";
        }

        selectedPlayerId = focusPlayerId;
        activeSearchQuery = string.Empty;
        currentPage = 1;
        if (searchInput != null) searchInput.SetTextWithoutNotify(string.Empty);

        isAnimatingClose = false;
        overlayRoot.SetActive(true);
        overlayRoot.transform.SetAsLastSibling();
        EconomyHUD.RegisterWindow(overlayRoot, Close);
        EconomyHUD.BringWindowToFront(overlayRoot);
        SyncResponsiveScale(force: true);

        UpdateHeaderVisuals();
        UpdateRegionVisualTargets();
        UpdateFooterVisuals();

        if (foldRoutine != null) StopCoroutine(foldRoutine);
        foldRoutine = StartCoroutine(PlayBiFoldOpenRoutine());

        RefreshAllData();
    }

    public void Close()
    {
        if (overlayRoot == null || !overlayRoot.activeSelf || isAnimatingClose) return;
        if (listingsWindow != null && listingsWindow.IsOpen) listingsWindow.Close();

        isAnimatingClose = true;
        EconomyHUD.MarkWindowClosed();
        if (foldRoutine != null) StopCoroutine(foldRoutine);
        foldRoutine = StartCoroutine(PlayBiFoldCloseRoutine());
    }

    private IEnumerator PlayBiFoldOpenRoutine()
    {
        SetBiFoldProgress(0f);
        float elapsed = 0f;
        while (elapsed < UnfoldDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / UnfoldDuration);
            // Smooth cubic ease-out with subtle crisp settle
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            SetBiFoldProgress(eased);
            yield return null;
        }
        SetBiFoldProgress(1f);
        foldRoutine = null;
    }

    private IEnumerator PlayBiFoldCloseRoutine()
    {
        float elapsed = 0f;
        while (elapsed < FoldCloseDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / FoldCloseDuration);
            float eased = 1f - t * t;
            SetBiFoldProgress(eased);
            yield return null;
        }
        SetBiFoldProgress(0f);
        overlayRoot.SetActive(false);
        isAnimatingClose = false;
        foldRoutine = null;
    }

    private void SetBiFoldProgress(float progress)
    {
        float p = Mathf.Clamp01(progress);

        if (backdropGroup != null)
            backdropGroup.alpha = Mathf.Clamp01(p * 1.4f);

        // Single clean Bi-Fold (2 halves hinging from +-68 deg to 0 deg along vertical center x=50%)
        float angle = Mathf.Lerp(68f, 0f, p);
        float rad = angle * Mathf.Deg2Rad;
        float flare = Mathf.Sin(rad) * 0.055f;

        if (leftLeaf != null)
            leftLeaf.localRotation = Quaternion.Euler(0f, angle, 0f);
        if (rightLeaf != null)
            rightLeaf.localRotation = Quaternion.Euler(0f, -angle, 0f);

        if (leftLeafEffect != null) leftLeafEffect.SetFlare(flare);
        if (rightLeafEffect != null) rightLeafEffect.SetFlare(flare);

        // Soft dynamic crease shading intensifies when folded, melts smoothly into paper crease when flat
        float creaseAlpha = Mathf.Sin(rad) * 0.30f;
        if (leftCreaseShadow != null)
            leftCreaseShadow.color = new Color(0.08f, 0.14f, 0.18f, creaseAlpha);
        if (rightCreaseShadow != null)
            rightCreaseShadow.color = new Color(0.99f, 0.97f, 0.92f, creaseAlpha * 0.55f);

        if (mapRoot != null)
        {
            float mapScale = Mathf.Lerp(0.92f, 1f, p);
            mapRoot.localScale = new Vector3(mapScale, mapScale, 1f);
        }

        // Sea routes and floating pins fade in cleanly once the paper nears flat
        if (mapOverlayDetailsGroup != null)
        {
            float detailT = Mathf.Clamp01((p - 0.62f) / 0.38f);
            mapOverlayDetailsGroup.alpha = detailT;
            mapOverlayDetailsGroup.blocksRaycasts = detailT > 0.5f;
        }

        // Right Parchment Ledger glides gently in from the right in sync with the map unfold
        if (hudRect != null && hudGroup != null)
        {
            float hudT = Mathf.Clamp01((p - 0.15f) / 0.85f);
            hudGroup.alpha = hudT;
            hudRect.anchoredPosition = new Vector2(Mathf.Lerp(HudCenterX + 34f, HudCenterX, hudT), 0f);
        }
    }

    // =========================================================
    // UI CONSTRUCTION (100% VECTOR CAPSULES — ZERO SCRATCH/BLUR)
    // =========================================================

    private void BuildOverlayIfNeeded()
    {
        if (overlayRoot != null) return;

        rootCanvas = FindBestCanvas();
        if (rootCanvas == null)
        {
            GameObject cObj = new GameObject("WorldMapOverlayCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cObj.transform.SetParent(transform, false);
            rootCanvas = cObj.GetComponent<Canvas>();
            rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rootCanvas.sortingOrder = 130;
            CanvasScaler cs = cObj.GetComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        }

        overlayRoot = new GameObject("WorldMapOverlayRoot", typeof(RectTransform), typeof(CanvasGroup));
        overlayRoot.transform.SetParent(rootCanvas.transform, false);
        RectTransform rootRt = (RectTransform)overlayRoot.transform;
        LumiWorldUITheme.Stretch(rootRt);
        backdropGroup = overlayRoot.GetComponent<CanvasGroup>();

        // Soft dark cozy backdrop blocking camera drag/zoom behind the map
        GameObject bdObj = new GameObject("Backdrop", typeof(RectTransform), typeof(Image), typeof(Button), typeof(ResourceUIInputBlocker));
        bdObj.transform.SetParent(overlayRoot.transform, false);
        LumiWorldUITheme.Stretch((RectTransform)bdObj.transform);
        Image bdImg = bdObj.GetComponent<Image>();
        bdImg.color = new Color(0.08f, 0.065f, 0.05f, 0.60f);
        Button bdBtn = bdObj.GetComponent<Button>();
        bdBtn.transition = Selectable.Transition.None;
        bdBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        bdBtn.onClick.AddListener(Close);

        // Design-space 1280x720 fit stage
        GameObject stageObj = new GameObject("FitStage", typeof(RectTransform));
        stageObj.transform.SetParent(overlayRoot.transform, false);
        stageRect = (RectTransform)stageObj.transform;
        stageRect.anchorMin = stageRect.anchorMax = stageRect.pivot = new Vector2(0.5f, 0.5f);
        stageRect.anchoredPosition = Vector2.zero;
        stageRect.sizeDelta = new Vector2(1280f, 720f);

        BuildBiFoldMapStage(stageRect);
        BuildRightLedgerHud(stageRect);

        overlayRoot.SetActive(false);
    }

    private void BuildBiFoldMapStage(Transform parent)
    {
        GameObject mapObj = new GameObject("BiFoldPaperMap", typeof(RectTransform));
        mapRoot = (RectTransform)mapObj.transform;
        mapRoot.SetParent(parent, false);
        mapRoot.anchorMin = mapRoot.anchorMax = mapRoot.pivot = new Vector2(0.5f, 0.5f);
        mapRoot.anchoredPosition = new Vector2(MapCenterX, 0f);
        mapRoot.sizeDelta = new Vector2(MapWidth, MapHeight);

        Texture2D oceanTex = LoadTexture(WorldMapRegionCatalog.OceanPaperResourcePath);
        float halfW = MapWidth * 0.5f;

        // 1. Left Leaf (pivots along right edge x = center crease!)
        leftLeaf = CreatePaperLeaf(mapRoot, "LeftLeaf", new Vector2(1f, 0.5f), Vector2.zero, new Vector2(halfW, MapHeight),
            oceanTex, new Rect(0f, 0f, 0.5f, 1f), isRightLeaf: false, out leftLeafEffect, out leftCreaseShadow);

        // 2. Right Leaf (pivots along left edge x = center crease!)
        rightLeaf = CreatePaperLeaf(mapRoot, "RightLeaf", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(halfW, MapHeight),
            oceanTex, new Rect(0.5f, 0f, 0.5f, 1f), isRightLeaf: true, out rightLeafEffect, out rightCreaseShadow);

        // 3. Spawn modular islands onto their respective leaf so they fold smoothly with the paper!
        Shader outlineShader = Resources.Load<Shader>(WorldMapRegionCatalog.IslandOutlineShaderPath)
                            ?? Shader.Find("LumiWorld/UI/IslandOutline");
        regionViews.Clear();
        regionById.Clear();

        for (int i = 0; i < catalog.regions.Count; i++)
        {
            WorldMapRegionCatalog.RegionEntry entry = catalog.regions[i];
            if (entry == null) continue;
            RegionView rv = BuildRegionOnLeaf(entry, outlineShader);
            regionViews.Add(rv);
            regionById[entry.regionId] = rv;
        }

        // 4. Flat overlay details (dotted sea routes + floating namepins) fading in cleanly once unfolded
        GameObject detObj = new GameObject("MapOverlayDetails", typeof(RectTransform), typeof(CanvasGroup));
        RectTransform detRt = (RectTransform)detObj.transform;
        detRt.SetParent(mapRoot, false);
        LumiWorldUITheme.Stretch(detRt);
        mapOverlayDetailsGroup = detObj.GetComponent<CanvasGroup>();

        GameObject routeObj = new GameObject("SeaRoutes", typeof(RectTransform), typeof(WorldMapSeaRoutesGraphic));
        RectTransform routeRt = (RectTransform)routeObj.transform;
        routeRt.SetParent(detRt, false);
        LumiWorldUITheme.Stretch(routeRt);
        seaRoutesGraphic = routeObj.GetComponent<WorldMapSeaRoutesGraphic>();
        seaRoutesGraphic.raycastTarget = false;
        RebuildSeaRoutePoints();

        GameObject pinsObj = new GameObject("PlayerPinsLayer", typeof(RectTransform));
        pinsContainer = (RectTransform)pinsObj.transform;
        pinsContainer.SetParent(detRt, false);
        LumiWorldUITheme.Stretch(pinsContainer);
    }

    private static RectTransform CreatePaperLeaf(
        Transform parent,
        string name,
        Vector2 pivot,
        Vector2 centerPos,
        Vector2 size,
        Texture2D oceanTex,
        Rect uvRect,
        bool isRightLeaf,
        out BiFoldLeafEffect leafFx,
        out Image creaseOverlay)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(ResourceUIInputBlocker));
        RectTransform rt = (RectTransform)obj.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = pivot;
        rt.anchoredPosition = centerPos;
        rt.sizeDelta = size;

        // Soft subtle drop shadow behind paper leaf
        GameObject shObj = new GameObject("PaperShadow", typeof(RectTransform), typeof(RawImage));
        RectTransform shRt = (RectTransform)shObj.transform;
        shRt.SetParent(rt, false);
        LumiWorldUITheme.Stretch(shRt);
        shRt.anchoredPosition = new Vector2(2f, -8f);
        RawImage shImg = shObj.GetComponent<RawImage>();
        shImg.texture = oceanTex;
        shImg.uvRect = uvRect;
        shImg.color = new Color(0.05f, 0.04f, 0.03f, 0.34f);
        shImg.raycastTarget = false;

        // Main deckled watercolor paper half
        GameObject imgObj = new GameObject("PaperHalf", typeof(RectTransform), typeof(RawImage), typeof(BiFoldLeafEffect));
        RectTransform imgRt = (RectTransform)imgObj.transform;
        imgRt.SetParent(rt, false);
        LumiWorldUITheme.Stretch(imgRt);
        RawImage raw = imgObj.GetComponent<RawImage>();
        raw.texture = oceanTex;
        raw.uvRect = uvRect;
        raw.color = Color.white;
        raw.raycastTarget = true;

        leafFx = imgObj.GetComponent<BiFoldLeafEffect>();
        leafFx.Configure(isRightLeaf);

        // Dynamic bi-fold crease shade along the hinge edge
        GameObject crObj = new GameObject("CreaseShade", typeof(RectTransform), typeof(Image));
        RectTransform crRt = (RectTransform)crObj.transform;
        crRt.SetParent(rt, false);
        crRt.anchorMin = isRightLeaf ? new Vector2(0f, 0.03f) : new Vector2(1f, 0.03f);
        crRt.anchorMax = isRightLeaf ? new Vector2(0f, 0.97f) : new Vector2(1f, 0.97f);
        crRt.pivot = isRightLeaf ? new Vector2(0f, 0.5f) : new Vector2(1f, 0.5f);
        crRt.anchoredPosition = Vector2.zero;
        crRt.sizeDelta = new Vector2(36f, 0f);
        creaseOverlay = crObj.GetComponent<Image>();
        creaseOverlay.color = Color.clear;
        creaseOverlay.raycastTarget = false;

        return rt;
    }

    private RegionView BuildRegionOnLeaf(WorldMapRegionCatalog.RegionEntry entry, Shader outlineShader)
    {
        bool rightHalf = entry.IsRightHalf;
        RectTransform leafParent = rightHalf ? rightLeaf : leftLeaf;

        // Compute center in full map space (-MapWidth/2..+MapWidth/2, -MapHeight/2..+MapHeight/2)
        float mapX = (entry.normalizedPos.x - 0.5f) * MapWidth;
        float mapY = (entry.normalizedPos.y - 0.5f) * MapHeight;
        float diam = Mathf.Clamp(entry.heightRatio, 0.20f, 0.55f) * MapHeight;

        GameObject regObj = new GameObject("Region_" + entry.regionId, typeof(RectTransform));
        RectTransform regRt = (RectTransform)regObj.transform;
        regRt.SetParent(leafParent, false);
        // Anchor directly at the crease edge of the leaf so mapX translates cleanly to local anchoredPosition!
        regRt.anchorMin = regRt.anchorMax = rightHalf ? new Vector2(0f, 0.5f) : new Vector2(1f, 0.5f);
        regRt.pivot = new Vector2(0.5f, 0.5f);
        regRt.anchoredPosition = new Vector2(mapX, mapY);
        regRt.sizeDelta = new Vector2(diam, diam);

        // Island artwork sprite with custom alpha-contour outline shader
        GameObject artObj = new GameObject("IslandArt", typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform artRt = (RectTransform)artObj.transform;
        artRt.SetParent(regRt, false);
        LumiWorldUITheme.Stretch(artRt);

        Image artImg = artObj.GetComponent<Image>();
        artImg.sprite = entry.overrideSprite != null ? entry.overrideSprite : LoadSprite(entry.spriteResourcePath);
        artImg.preserveAspect = true;
        artImg.raycastTarget = true;

        Material mat = null;
        if (outlineShader != null)
        {
            mat = new Material(outlineShader) { name = "IslandOutline_" + entry.regionId };
            mat.SetColor(PropOutlineColor, new Color(1f, 0.965f, 0.855f, 1f));
            mat.SetColor(PropGlowColor, new Color(1f, 0.895f, 0.56f, 0.52f));
            mat.SetFloat(PropOutlineWidth, 0.0115f);
            mat.SetColor(PropLockedTint, new Color(0.20f, 0.25f, 0.29f, 1f));

            if (entry.isAvailableInGame)
            {
                mat.SetFloat(PropDesaturate, 0f);
                mat.SetFloat(PropLockedTintAmount, 0f);
                mat.SetFloat(PropBrightness, 1.02f);
                mat.SetFloat(PropOutlineStrength, 0f);
                artImg.color = Color.white;
            }
            else
            {
                mat.SetFloat(PropDesaturate, 0.84f);
                mat.SetFloat(PropLockedTintAmount, 0.24f);
                mat.SetFloat(PropBrightness, 0.86f);
                mat.SetFloat(PropOutlineStrength, 0f);
                artImg.color = new Color(1f, 1f, 1f, 0.80f);
            }
            artImg.material = mat;
        }
        else if (!entry.isAvailableInGame)
        {
            artImg.color = new Color(0.55f, 0.60f, 0.64f, 0.78f);
        }

        // Vector RoundedCapsuleGraphic Region Nameplate tucked below coastline
        GameObject plqObj = new GameObject("RegionPlaque", typeof(RectTransform), typeof(RoundedCapsuleGraphic), typeof(Button));
        RectTransform plqRt = (RectTransform)plqObj.transform;
        plqRt.SetParent(regRt, false);
        plqRt.anchorMin = plqRt.anchorMax = plqRt.pivot = new Vector2(0.5f, 0.5f);
        plqRt.anchoredPosition = new Vector2(0f, entry.labelOffsetY * diam);
        plqRt.sizeDelta = new Vector2(entry.isAvailableInGame ? 116f : 118f, 32f);

        RoundedCapsuleGraphic plqBg = plqObj.GetComponent<RoundedCapsuleGraphic>();
        plqBg.ConfigurePill(
            entry.isAvailableInGame ? ColParchmentCard : ColLockedPlaqueBg,
            entry.isAvailableInGame ? ColParchmentBorder : ColLockedPlaqueEdge,
            radius: 10f, fullCapsule: false, borderWidth: 1.2f, shadowAlpha: 0.22f, shadowDepth: 2.5f, shadowBlur: 5f);
        plqBg.raycastTarget = true;

        TextMeshProUGUI titleTxt = CreateText(plqRt, "Title", entry.displayName, 11.5f,
            entry.isAvailableInGame ? ColInkDark : ColLockedText, useDisplayFont: true, bold: true, align: TextAlignmentOptions.Center);
        titleTxt.rectTransform.anchorMin = new Vector2(0f, 0.42f);
        titleTxt.rectTransform.anchorMax = new Vector2(1f, 0.96f);
        titleTxt.rectTransform.offsetMin = new Vector2(6f, 0f);
        titleTxt.rectTransform.offsetMax = new Vector2(-6f, 0f);

        TextMeshProUGUI subTxt = CreateText(plqRt, "Sub",
            entry.isAvailableInGame ? "0 islands" : "Locked · Coming Soon",
            8.2f,
            entry.isAvailableInGame ? ColBotanicalGreen : ColLockedSubText,
            useDisplayFont: false, bold: true, align: TextAlignmentOptions.Center);
        subTxt.rectTransform.anchorMin = new Vector2(0f, 0.06f);
        subTxt.rectTransform.anchorMax = new Vector2(1f, 0.46f);
        subTxt.rectTransform.offsetMin = new Vector2(6f, 0f);
        subTxt.rectTransform.offsetMax = new Vector2(-6f, 0f);

        RegionView rv = new RegionView
        {
            config = entry,
            rootRect = regRt,
            islandImage = artImg,
            islandMat = mat,
            plaqueBg = plqBg,
            plaqueTitle = titleTxt,
            plaqueSub = subTxt,
            mapSpaceCenter = new Vector2(mapX, mapY),
            diameter = diam
        };

        // Wire click + hover on BOTH the island art AND its nameplate!
        WireRegionInteractions(artObj, rv);
        WireRegionInteractions(plqObj, rv);

        return rv;
    }

    private void WireRegionInteractions(GameObject target, RegionView rv)
    {
        Button btn = target.GetComponent<Button>();
        if (btn != null)
        {
            btn.transition = Selectable.Transition.None;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.onClick.AddListener(() => OnRegionClicked(rv));
        }

        EventTrigger trigger = target.AddComponent<EventTrigger>();
        var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ => rv.isHovered = true);
        trigger.triggers.Add(enter);

        var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(_ => rv.isHovered = false);
        trigger.triggers.Add(exit);
    }

    private void RebuildSeaRoutePoints()
    {
        if (seaRoutesGraphic == null || catalog == null || catalog.routes == null) return;
        var built = new List<WorldMapSeaRoutesGraphic.RouteCurve>();
        for (int i = 0; i < catalog.routes.Count; i++)
        {
            WorldMapRegionCatalog.SeaRoute r = catalog.routes[i];
            if (r == null) continue;
            if (!regionById.TryGetValue(r.fromRegionId, out RegionView a) || !regionById.TryGetValue(r.toRegionId, out RegionView b))
                continue;

            Vector2 dir = (b.mapSpaceCenter - a.mapSpaceCenter).normalized;
            Vector2 start = a.mapSpaceCenter + dir * (a.diameter * 0.40f);
            Vector2 end = b.mapSpaceCenter - dir * (b.diameter * 0.40f);
            Vector2 mid = (start + end) * 0.5f;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            Vector2 ctrl = mid + perp * (Vector2.Distance(start, end) * r.curveBend * 2.2f);

            built.Add(new WorldMapSeaRoutesGraphic.RouteCurve
            {
                p0 = start,
                p1 = ctrl,
                p2 = end,
                color = r.activeRoute ? new Color(0.985f, 0.955f, 0.875f, 0.86f) : new Color(0.88f, 0.93f, 0.95f, 0.42f),
                width = r.activeRoute ? 2.4f : 1.7f,
                dashLength = r.activeRoute ? 7.5f : 5.5f,
                gapLength = r.activeRoute ? 6.5f : 7.0f
            });
        }
        seaRoutesGraphic.SetRoutes(built);
    }

    // =========================================================
    // RIGHT PARCHMENT LEDGER HUD (STREAMLINED V2 — VECTOR ONLY)
    // =========================================================

    private void BuildRightLedgerHud(Transform parent)
    {
        GameObject hudObj = new GameObject("RightLedgerHud", typeof(RectTransform), typeof(CanvasGroup), typeof(RoundedCapsuleGraphic), typeof(ResourceUIInputBlocker));
        hudRect = (RectTransform)hudObj.transform;
        hudRect.SetParent(parent, false);
        hudRect.anchorMin = hudRect.anchorMax = hudRect.pivot = new Vector2(0.5f, 0.5f);
        hudRect.anchoredPosition = new Vector2(HudCenterX, 0f);
        hudRect.sizeDelta = new Vector2(HudWidth, HudHeight);

        hudGroup = hudObj.GetComponent<CanvasGroup>();
        RoundedCapsuleGraphic hudBg = hudObj.GetComponent<RoundedCapsuleGraphic>();
        hudBg.ConfigurePill(ColParchmentPanel, ColParchmentBorder, radius: 18f, fullCapsule: false, borderWidth: 1.4f, shadowAlpha: 0.24f, shadowDepth: 5f, shadowBlur: 9f);
        hudBg.raycastTarget = true;

        // 1. Header: Active Island Title (Philosopher Bold!) + "All" reset toggle + Close X
        headerRegionTitle = CreateText(hudRect, "RegionTitle", "Starter Plain", 20f, ColInkDark, useDisplayFont: true, bold: true, align: TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(headerRegionTitle.rectTransform, 16f, 12f, 176f, 28f);

        TextMeshProUGUI subHint = CreateText(hudRect, "SwitchHint", "Click an island on the map to filter", 9.2f, ColInkSepia, useDisplayFont: false, bold: false, align: TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(subHint.rectTransform, 16f, 39f, 224f, 15f);
        Button homeRegion = CreateVectorButton(hudRect, "HomeRegion", "Go to my island", 9f,
            ColParchmentWell, ColParchmentBorder, ColInkDark, out _, out _, fullCapsule: true, borderWidth: 1f, shadowAlpha: 0f);
        LumiWorldUITheme.PlaceTopRight((RectTransform)homeRegion.transform, 14f, 40f, 104f, 17f);
        homeRegion.onClick.AddListener(FocusOwnRegion);

        Button allBtn = CreateVectorButton(hudRect, "AllFilterBtn", "All", 9.5f, ColParchmentWell, ColParchmentBorder, ColInkDark,
            out _, out _, fullCapsule: true, borderWidth: 1.0f, shadowAlpha: 0f);
        allFilterResetBtnObj = allBtn.gameObject;
        LumiWorldUITheme.PlaceTopRight((RectTransform)allBtn.transform, 48f, 14f, 36f, 24f);
        allBtn.onClick.AddListener(SelectAllRegions);

        Button closeBtn = CreateVectorIconButton(hudRect, "CloseBtn", LumiWorldUITheme.Glyph("Close"), 12f, ColParchmentWell, ColParchmentBorder, ColInkDark);
        LumiWorldUITheme.PlaceTopRight((RectTransform)closeBtn.transform, 14f, 12f, 28f, 28f);
        closeBtn.onClick.AddListener(Close);

        // Thin sepia hairline divider
        GameObject divObj = new GameObject("Divider", typeof(RectTransform), typeof(Image));
        RectTransform divRt = (RectTransform)divObj.transform;
        divRt.SetParent(hudRect, false);
        LumiWorldUITheme.PlaceTopLeft(divRt, 15f, 59f, HudWidth - 30f, 1f);
        Image divImg = divObj.GetComponent<Image>();
        divImg.color = new Color(0.84f, 0.79f, 0.71f, 0.85f);
        divImg.raycastTarget = false;

        // 2. Compact Search Bar
        GameObject srchBgObj = new GameObject("SearchField", typeof(RectTransform), typeof(RoundedCapsuleGraphic));
        RectTransform srchBgRt = (RectTransform)srchBgObj.transform;
        srchBgRt.SetParent(hudRect, false);
        LumiWorldUITheme.PlaceTopLeft(srchBgRt, 15f, 69f, 198f, 30f);
        RoundedCapsuleGraphic srchBg = srchBgObj.GetComponent<RoundedCapsuleGraphic>();
        srchBg.ConfigurePill(ColParchmentSelected, ColParchmentBorder, radius: 15f, fullCapsule: true, borderWidth: 1.1f, shadowAlpha: 0f);
        srchBg.raycastTarget = true;

        searchInput = CreateSearchInputField(srchBgRt);
        searchInput.onSubmit.AddListener(_ => RunSearch());
        searchInput.onValueChanged.AddListener(val =>
        {
            if (string.IsNullOrWhiteSpace(val) && !string.IsNullOrEmpty(activeSearchQuery))
            {
                activeSearchQuery = string.Empty;
                currentPage = 1;
                FetchCurrentPage();
            }
        });

        Button findBtn = CreateVectorButton(hudRect, "FindBtn", "Find", 10f, ColInkDark, Color.clear, ColParchmentSelected,
            out _, out _, fullCapsule: true, borderWidth: 0f, shadowAlpha: 0.14f);
        LumiWorldUITheme.PlaceTopRight((RectTransform)findBtn.transform, 15f, 69f, 54f, 30f);
        findBtn.onClick.AddListener(RunSearch);

        // 3. Generous Clustered / Paginated Explorer List Well (NO region tabs, NO Selected Explorer box!)
        GameObject wellObj = new GameObject("ExplorersWell", typeof(RectTransform), typeof(RoundedCapsuleGraphic));
        RectTransform wellRt = (RectTransform)wellObj.transform;
        wellRt.SetParent(hudRect, false);
        LumiWorldUITheme.PlaceTopLeft(wellRt, 15f, 108f, HudWidth - 30f, 382f);
        RoundedCapsuleGraphic wellBg = wellObj.GetComponent<RoundedCapsuleGraphic>();
        wellBg.ConfigurePill(ColParchmentWell, ColParchmentBorder, radius: 13f, fullCapsule: false, borderWidth: 1.1f, shadowAlpha: 0f);
        wellBg.raycastTarget = true;

        listMetaText = CreateText(wellRt, "ListMeta", "Loading...", 9.2f, ColInkSepia, useDisplayFont: false, bold: true, align: TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(listMetaText.rectTransform, 10f, 7f, 152f, 20f);

        prevPageBtn = CreateVectorButton(wellRt, "PrevPageBtn", "‹", 13f, ColParchmentCard, ColParchmentBorder, ColInkDark,
            out _, out _, fullCapsule: true, borderWidth: 1f, shadowAlpha: 0f);
        LumiWorldUITheme.PlaceTopRight((RectTransform)prevPageBtn.transform, 58f, 6f, 24f, 20f);
        prevPageBtn.onClick.AddListener(() => ChangePage(-1));

        nextPageBtn = CreateVectorButton(wellRt, "NextPageBtn", "›", 13f, ColParchmentCard, ColParchmentBorder, ColInkDark,
            out _, out _, fullCapsule: true, borderWidth: 1f, shadowAlpha: 0f);
        LumiWorldUITheme.PlaceTopRight((RectTransform)nextPageBtn.transform, 31f, 6f, 24f, 20f);
        nextPageBtn.onClick.AddListener(() => ChangePage(1));

        Button refreshBtn = CreateVectorButton(wellRt, "RefreshBtn", "↻", 11f, ColParchmentCard, ColParchmentBorder, ColInkDark,
            out _, out _, fullCapsule: true, borderWidth: 1f, shadowAlpha: 0f);
        LumiWorldUITheme.PlaceTopRight((RectTransform)refreshBtn.transform, 7f, 6f, 21f, 20f);
        refreshBtn.onClick.AddListener(() => RefreshAllData());

        GameObject rowsObj = new GameObject("RowsContainer", typeof(RectTransform));
        rowsContainer = (RectTransform)rowsObj.transform;
        rowsContainer.SetParent(wellRt, false);
        rowsContainer.anchorMin = new Vector2(0f, 0f);
        rowsContainer.anchorMax = new Vector2(1f, 1f);
        rowsContainer.offsetMin = new Vector2(7f, 24f);
        rowsContainer.offsetMax = new Vector2(-7f, -31f);

        emptyOrStatusText = CreateText(wellRt, "EmptyStatus", string.Empty, 10.5f, ColInkSepia, useDisplayFont: false, bold: false, align: TextAlignmentOptions.Center, wrap: true);
        emptyOrStatusText.rectTransform.anchorMin = new Vector2(0f, 0.35f);
        emptyOrStatusText.rectTransform.anchorMax = new Vector2(1f, 0.70f);
        emptyOrStatusText.rectTransform.offsetMin = new Vector2(16f, 0f);
        emptyOrStatusText.rectTransform.offsetMax = new Vector2(-16f, 0f);
        emptyOrStatusText.gameObject.SetActive(false);

        TextMeshProUGUI listTip = CreateText(wellRt, "ListTip", "Tap row to locate · Stall opens Listings", 8.2f, ColInkSepia, useDisplayFont: false, bold: false, align: TextAlignmentOptions.Center);
        listTip.rectTransform.anchorMin = new Vector2(0f, 0f);
        listTip.rectTransform.anchorMax = new Vector2(1f, 0f);
        listTip.rectTransform.pivot = new Vector2(0.5f, 0f);
        listTip.rectTransform.anchoredPosition = new Vector2(0f, 5f);
        listTip.rectTransform.sizeDelta = new Vector2(-14f, 16f);

        // 4. Compact Bottom Footer — Your Island (1 tidy card)
        GameObject footObj = new GameObject("YourIslandFooter", typeof(RectTransform), typeof(RoundedCapsuleGraphic));
        RectTransform footRt = (RectTransform)footObj.transform;
        footRt.SetParent(hudRect, false);
        LumiWorldUITheme.PlaceTopLeft(footRt, 15f, 498f, HudWidth - 30f, 64f);
        RoundedCapsuleGraphic footBg = footObj.GetComponent<RoundedCapsuleGraphic>();
        footBg.ConfigurePill(ColParchmentFooter, ColParchmentBorder, radius: 12f, fullCapsule: false, borderWidth: 1.1f, shadowAlpha: 0f);

        TextMeshProUGUI ownHdr = CreateText(footRt, "OwnHdr", "Your Island", 10.5f, ColInkDark, useDisplayFont: false, bold: true, align: TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.PlaceTopLeft(ownHdr.rectTransform, 10f, 6f, 76f, 18f);

        footerOwnInfoText = CreateText(footRt, "OwnInfo", "Checking...", 9.0f, ColBotanicalGreen, useDisplayFont: false, bold: true, align: TextAlignmentOptions.MidlineRight);
        LumiWorldUITheme.PlaceTopRight(footerOwnInfoText.rectTransform, 10f, 6f, 164f, 18f);

        footerPrimaryBtn = CreateVectorButton(footRt, "ShareUpdateBtn", "Share Island", 9.8f, ColBotanicalGreen, Color.clear, Color.white,
            out footerPrimaryBg, out footerPrimaryLabel, fullCapsule: true, borderWidth: 0f, shadowAlpha: 0.14f);
        LumiWorldUITheme.PlaceTopLeft((RectTransform)footerPrimaryBtn.transform, 10f, 30f, 134f, 25f);
        footerPrimaryBtn.onClick.AddListener(OnShareOrUpdateClicked);

        footerUnshareBtn = CreateVectorButton(footRt, "UnshareBtn", "Unshare", 9.6f, ColParchmentCard, ColParchmentBorder, ColInkDark,
            out _, out _, fullCapsule: true, borderWidth: 1.0f, shadowAlpha: 0f);
        LumiWorldUITheme.PlaceTopRight((RectTransform)footerUnshareBtn.transform, 10f, 30f, 96f, 25f);
        footerUnshareBtn.onClick.AddListener(OnUnshareClicked);

        footerStatusText = CreateText(footRt, "FooterStatus", string.Empty, 8.2f, ColInkSepia, useDisplayFont: false, bold: false, align: TextAlignmentOptions.Center);
        footerStatusText.rectTransform.anchorMin = new Vector2(0f, 0f);
        footerStatusText.rectTransform.anchorMax = new Vector2(1f, 0f);
        footerStatusText.rectTransform.pivot = new Vector2(0.5f, 0f);
        footerStatusText.rectTransform.anchoredPosition = new Vector2(0f, -12f);
        footerStatusText.rectTransform.sizeDelta = new Vector2(0f, 13f);
    }

    private TMP_InputField CreateSearchInputField(RectTransform parent)
    {
        GameObject inputObj = new GameObject("Input", typeof(RectTransform), typeof(TMP_InputField));
        RectTransform inputRt = (RectTransform)inputObj.transform;
        inputRt.SetParent(parent, false);
        inputRt.anchorMin = Vector2.zero;
        inputRt.anchorMax = Vector2.one;
        inputRt.offsetMin = new Vector2(12f, 2f);
        inputRt.offsetMax = new Vector2(-10f, -2f);

        GameObject vpObj = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
        RectTransform vpRt = (RectTransform)vpObj.transform;
        vpRt.SetParent(inputRt, false);
        LumiWorldUITheme.Stretch(vpRt);

        TextMeshProUGUI ph = CreateText(vpRt, "Placeholder", "Search player...", 10f, ColInkSepia, useDisplayFont: false, bold: false, align: TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.Stretch(ph.rectTransform);
        ph.color = new Color(ColInkSepia.r, ColInkSepia.g, ColInkSepia.b, 0.72f);

        TextMeshProUGUI txt = CreateText(vpRt, "Text", string.Empty, 10.2f, ColInkDark, useDisplayFont: false, bold: true, align: TextAlignmentOptions.MidlineLeft);
        LumiWorldUITheme.Stretch(txt.rectTransform);

        TMP_InputField field = inputObj.GetComponent<TMP_InputField>();
        field.textViewport = vpRt;
        field.textComponent = txt;
        field.placeholder = ph;
        field.characterLimit = 32;
        field.lineType = TMP_InputField.LineType.SingleLine;
        field.caretColor = ColInkDark;
        field.selectionColor = new Color(0.329f, 0.537f, 0.259f, 0.28f);
        field.navigation = new Navigation { mode = Navigation.Mode.None };
        return field;
    }

    // =========================================================
    // DATA LOADING (CLUSTERED / PAGINATED — ZERO LAG)
    // =========================================================

    private void RefreshAllData()
    {
        seenIslands = PlayerLiveUpdates.Islands;
        nextMapRefresh = Time.unscaledTime + 2f;
        if (refreshRoutine != null) StopCoroutine(refreshRoutine);
        refreshRoutine = StartCoroutine(RefreshAllRoutine());
    }

    private IEnumerator RefreshAllRoutine()
    {
        if (!AuthSession.IsLoggedIn)
        {
            ownIsland = null;
            ownChecked = true;
            regionSummaries.Clear();
            RebuildMapPins();
            UpdateFooterVisuals();
            ShowEmptyList("Log in from the main menu to explore and visit other islands.");
            listMetaText.text = "Offline";
            UpdatePaginationButtons();
            yield break;
        }

        // 1. Check own shared island status
        bool ownDone = false;
        StartCoroutine(WorldShareService.LoadOwnIsland(
            mine =>
            {
                ownIsland = mine != null ? new WorldMapIsland
                {
                    playerId = mine.playerId,
                    displayName = mine.displayName,
                    score = mine.score,
                    x = mine.x,
                    y = mine.y,
                    highestIslandId = mine.RegionId
                } : null;
                ownChecked = true;
                ownDone = true;
            },
            err =>
            {
                ownChecked = true;
                ownDone = true;
                ShowFooterStatus(err);
            }));

        // 2. Fetch compact per-region summary (counts + up to 6 top pins per island)
        bool regDone = false;
        StartCoroutine(WorldShareService.LoadRegionsSummary(
            6,
            summary =>
            {
                regionSummaries.Clear();
                if (summary != null && summary.regions != null)
                {
                    for (int i = 0; i < summary.regions.Count; i++)
                    {
                        WorldRegionClusterDto dto = summary.regions[i];
                        if (dto != null && !string.IsNullOrEmpty(dto.regionId))
                            regionSummaries[dto.regionId.Trim().ToLowerInvariant()] = dto;
                    }
                }
                regDone = true;
            },
            err =>
            {
                regDone = true;
                ShowFooterStatus(err);
            }));

        while (!ownDone || !regDone) yield return null;

        UpdateRegionCountsAndPlaques();
        RebuildMapPins();
        UpdateFooterVisuals();

        // 3. Fetch only 1 page (PageSize = 6) of the active region
        FetchCurrentPage();
        refreshRoutine = null;
    }

    private void FetchCurrentPage()
    {
        if (pageRoutine != null) StopCoroutine(pageRoutine);
        pageRoutine = StartCoroutine(FetchCurrentPageRoutine(++fetchVersion));
    }

    private IEnumerator FetchCurrentPageRoutine(int version)
    {
        if (!AuthSession.IsLoggedIn) yield break;

        ClearRows();
        ShowEmptyList("Loading explorers...");
        listMetaText.text = "Loading...";

        if (!string.IsNullOrEmpty(activeSearchQuery))
        {
            List<WorldMapIsland> found = null;
            string errMsg = null;
            yield return WorldShareService.Search(activeSearchQuery, r => found = r, e => errMsg = e);
            if (version != fetchVersion) yield break;

            if (errMsg != null)
            {
                ShowEmptyList(errMsg);
                listMetaText.text = "Search error";
                totalEntriesInFilter = 0;
                hasMorePages = false;
                UpdatePaginationButtons();
                yield break;
            }

            found = found ?? new List<WorldMapIsland>();
            totalEntriesInFilter = found.Count;
            hasMorePages = false;
            int showCount = Mathf.Min(found.Count, PageSize);
            var slice = new List<WorldMapIsland>(showCount);
            for (int i = 0; i < showCount; i++) slice.Add(found[i]);

            listMetaText.text = $"{found.Count} match{(found.Count == 1 ? "" : "es")}";
            PopulateRows(slice, startRank: 1);
            UpdatePaginationButtons();
            yield break;
        }

        WorldGalleryResponse pageResp = null;
        string loadErr = null;
        yield return WorldShareService.LoadGalleryPage(activeRegionId, currentPage, PageSize, r => pageResp = r, e => loadErr = e);
        if (version != fetchVersion) yield break;

        if (loadErr != null || pageResp == null)
        {
            ShowEmptyList(loadErr ?? "Unable to load islands.");
            listMetaText.text = "Unavailable";
            totalEntriesInFilter = 0;
            hasMorePages = false;
            UpdatePaginationButtons();
            yield break;
        }

        totalEntriesInFilter = Mathf.Max(pageResp.totalCount, pageResp.items != null ? pageResp.items.Count : 0);
        hasMorePages = pageResp.hasMore;
        int totalPages = Mathf.Max(1, Mathf.CeilToInt(totalEntriesInFilter / (float)PageSize));
        listMetaText.text = $"{totalEntriesInFilter} explorer{(totalEntriesInFilter == 1 ? "" : "s")} · Page {currentPage}/{totalPages}";

        var converted = new List<WorldMapIsland>();
        if (pageResp.items != null)
        {
            for (int i = 0; i < pageResp.items.Count; i++)
            {
                WorldGalleryItem it = pageResp.items[i];
                if (it == null) continue;
                converted.Add(new WorldMapIsland
                {
                    playerId = it.playerId,
                    displayName = it.displayName,
                    score = it.score,
                    x = it.x,
                    y = it.y,
                    highestIslandId = it.RegionId
                });
            }
        }

        int startRank = (currentPage - 1) * PageSize + 1;
        PopulateRows(converted, startRank);
        UpdatePaginationButtons();
        pageRoutine = null;
    }

    // =========================================================
    // MAP PINS & LIST ROWS RENDERING
    // =========================================================

    private void UpdateRegionCountsAndPlaques()
    {
        for (int i = 0; i < regionViews.Count; i++)
        {
            RegionView rv = regionViews[i];
            if (!rv.config.isAvailableInGame)
            {
                rv.sharedCount = 0;
                rv.plaqueSub.text = "Locked · Coming Soon";
                continue;
            }

            int count = regionSummaries.TryGetValue(rv.config.regionId, out WorldRegionClusterDto dto) ? dto.count : 0;
            rv.sharedCount = count;
        }
        UpdateRegionVisualTargets();
    }

    private void UpdateRegionVisualTargets()
    {
        for (int i = 0; i < regionViews.Count; i++)
        {
            RegionView rv = regionViews[i];
            if (!rv.config.isAvailableInGame) continue;

            bool isSelected = !string.IsNullOrEmpty(activeRegionId) &&
                              string.Equals(rv.config.regionId, activeRegionId, StringComparison.OrdinalIgnoreCase);

            string countWord = rv.sharedCount == 1 ? "1 island" : $"{rv.sharedCount} islands";
            rv.plaqueSub.text = isSelected ? $"Selected · {countWord}" : countWord;

            rv.plaqueBg.ConfigurePill(
                isSelected ? ColInkDark : ColParchmentCard,
                isSelected ? ColWarmGoldRim : ColParchmentBorder,
                radius: 10f, fullCapsule: false, borderWidth: isSelected ? 1.8f : 1.2f,
                shadowAlpha: isSelected ? 0.28f : 0.18f, shadowDepth: 2.5f, shadowBlur: 5f);
            rv.plaqueTitle.color = isSelected ? ColParchmentSelected : ColInkDark;
            rv.plaqueSub.color = isSelected ? ColWarmGoldRim : ColBotanicalGreen;
        }
    }

    private void AnimateIslandHighlights()
    {
        float dt = Time.unscaledDeltaTime * 11f;
        for (int i = 0; i < regionViews.Count; i++)
        {
            RegionView rv = regionViews[i];
            if (!rv.config.isAvailableInGame) continue;

            bool isSelected = !string.IsNullOrEmpty(activeRegionId) &&
                              string.Equals(rv.config.regionId, activeRegionId, StringComparison.OrdinalIgnoreCase);
            float targetOutline = isSelected ? 1f : (rv.isHovered ? 0.55f : 0f);
            float targetScale = isSelected ? 1.045f : (rv.isHovered ? 1.028f : 1f);

            if (!Mathf.Approximately(rv.currentOutline, targetOutline))
            {
                rv.currentOutline = Mathf.MoveTowards(rv.currentOutline, targetOutline, dt * 1.4f);
                if (rv.islandMat != null)
                {
                    rv.islandMat.SetFloat(PropOutlineStrength, rv.currentOutline);
                    rv.islandMat.SetFloat(PropBrightness, Mathf.Lerp(1.01f, 1.07f, rv.currentOutline));
                }
            }

            if (!Mathf.Approximately(rv.currentScale, targetScale))
            {
                rv.currentScale = Mathf.Lerp(rv.currentScale, targetScale, Mathf.Clamp01(dt));
                if (Mathf.Abs(rv.currentScale - targetScale) < 0.001f) rv.currentScale = targetScale;
                rv.islandImage.rectTransform.localScale = new Vector3(rv.currentScale, rv.currentScale, 1f);
            }
        }
    }

    private void RebuildMapPins()
    {
        if (pinsContainer == null) return;
        for (int i = pinsContainer.childCount - 1; i >= 0; i--)
            Destroy(pinsContainer.GetChild(i).gameObject);
        activePins.Clear();

        for (int r = 0; r < regionViews.Count; r++)
        {
            RegionView rv = regionViews[r];
            if (!rv.config.isAvailableInGame) continue;
            if (!regionSummaries.TryGetValue(rv.config.regionId, out WorldRegionClusterDto cluster) || cluster.topPlayers == null || cluster.topPlayers.Count == 0)
                continue;

            // Prioritize: (1) local player if in this region, (2) selected player if in this region, (3) top Harmony players
            var displayList = new List<WorldMapIsland>();
            if (ownIsland != null && string.Equals(ownIsland.RegionId, rv.config.regionId, StringComparison.OrdinalIgnoreCase))
            {
                displayList.Add(ownIsland);
            }
            for (int i = 0; i < cluster.topPlayers.Count && displayList.Count < MaxPinsPerRegion; i++)
            {
                WorldMapIsland candidate = cluster.topPlayers[i];
                if (candidate == null) continue;
                bool dup = displayList.Exists(x => x.playerId == candidate.playerId);
                if (!dup) displayList.Add(candidate);
            }

            Vector2[] offsets = rv.config.pinOffsets;
            for (int i = 0; i < displayList.Count; i++)
            {
                Vector2 rel = (offsets != null && i < offsets.Length)
                    ? offsets[i]
                    : new Vector2(Mathf.Cos(i * 1.6f) * 0.40f, Mathf.Sin(i * 1.6f) * 0.34f);
                Vector2 pinPos = rv.mapSpaceCenter + rel * rv.diameter;
                MapPinView pin = CreateMapPin(displayList[i], pinPos);
                activePins.Add(pin);
            }

            int remaining = cluster.count - displayList.Count;
            if (remaining > 0)
            {
                Vector2 morePos = rv.mapSpaceCenter + new Vector2(0.30f * rv.diameter, -0.38f * rv.diameter);
                CreateMoreClusterPin(rv, remaining, morePos);
            }
        }

        RefreshPinSelectionStyles();
    }

    private MapPinView CreateMapPin(WorldMapIsland island, Vector2 pos)
    {
        bool isYou = island.playerId == SaveSlot.PlayerId;
        string displayLabel = isYou ? ("★ " + island.displayName) : island.displayName;
        string scoreLabel = island.score.ToString(CultureInfo.InvariantCulture);

        float estW = Mathf.Clamp(34f + displayLabel.Length * 5.6f + scoreLabel.Length * 5.2f, 68f, 138f);
        const float pinH = 22f;

        GameObject obj = new GameObject("Pin_" + island.displayName, typeof(RectTransform), typeof(RoundedCapsuleGraphic), typeof(Button));
        RectTransform rt = (RectTransform)obj.transform;
        rt.SetParent(pinsContainer, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(estW, pinH);

        RoundedCapsuleGraphic bg = obj.GetComponent<RoundedCapsuleGraphic>();
        bg.ConfigurePill(isYou ? ColYouPinBg : ColParchmentCard, isYou ? ColBotanicalGreen : ColParchmentBorder,
            radius: 11f, fullCapsule: true, borderWidth: isYou ? 1.5f : 1.1f, shadowAlpha: 0.24f, shadowDepth: 2f, shadowBlur: 4f);
        bg.raycastTarget = true;

        TextMeshProUGUI nameTxt = CreateText(rt, "Name", displayLabel, 8.8f, isYou ? ColBotanicalGreen : ColInkDark,
            useDisplayFont: false, bold: true, align: TextAlignmentOptions.MidlineLeft);
        nameTxt.rectTransform.anchorMin = Vector2.zero;
        nameTxt.rectTransform.anchorMax = Vector2.one;
        nameTxt.rectTransform.offsetMin = new Vector2(8f, 0f);
        nameTxt.rectTransform.offsetMax = new Vector2(-28f, 0f);

        TextMeshProUGUI scoreTxt = CreateText(rt, "Score", scoreLabel, 8.2f, ColInkSepia,
            useDisplayFont: false, bold: false, align: TextAlignmentOptions.MidlineRight);
        scoreTxt.rectTransform.anchorMin = Vector2.zero;
        scoreTxt.rectTransform.anchorMax = Vector2.one;
        scoreTxt.rectTransform.offsetMin = new Vector2(8f, 0f);
        scoreTxt.rectTransform.offsetMax = new Vector2(-7f, 0f);

        Button btn = obj.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        btn.onClick.AddListener(() => OnMapPinClicked(island));

        return new MapPinView
        {
            island = island,
            rect = rt,
            bg = bg,
            nameText = nameTxt,
            scoreText = scoreTxt,
            isYou = isYou
        };
    }

    private void CreateMoreClusterPin(RegionView rv, int remaining, Vector2 pos)
    {
        GameObject obj = new GameObject("More_" + rv.config.regionId, typeof(RectTransform), typeof(RoundedCapsuleGraphic), typeof(Button));
        RectTransform rt = (RectTransform)obj.transform;
        rt.SetParent(pinsContainer, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(56f, 19f);

        RoundedCapsuleGraphic bg = obj.GetComponent<RoundedCapsuleGraphic>();
        bg.ConfigurePill(ColInkDark, new Color(0.46f, 0.40f, 0.34f, 1f), radius: 9.5f, fullCapsule: true, borderWidth: 1f, shadowAlpha: 0.22f, shadowDepth: 2f, shadowBlur: 4f);
        bg.raycastTarget = true;

        TextMeshProUGUI txt = CreateText(rt, "Label", $"+{remaining} more", 8.0f, ColParchmentSelected, useDisplayFont: false, bold: true, align: TextAlignmentOptions.Center);
        LumiWorldUITheme.Stretch(txt.rectTransform, 2f);

        Button btn = obj.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        btn.onClick.AddListener(() => OnRegionClicked(rv));
    }

    private void ClearRows()
    {
        if (rowsContainer == null) return;
        for (int i = rowsContainer.childCount - 1; i >= 0; i--)
            Destroy(rowsContainer.GetChild(i).gameObject);
        activeRows.Clear();
    }

    private void ShowEmptyList(string message)
    {
        ClearRows();
        if (emptyOrStatusText != null)
        {
            emptyOrStatusText.text = message;
            emptyOrStatusText.gameObject.SetActive(!string.IsNullOrEmpty(message));
        }
    }

    private void PopulateRows(List<WorldMapIsland> items, int startRank)
    {
        ClearRows();
        if (items == null || items.Count == 0)
        {
            string regName = GetActiveRegionDisplayName();
            ShowEmptyList(string.IsNullOrEmpty(activeSearchQuery)
                ? $"No shared islands in {regName} yet."
                : $"No explorer matching \"{activeSearchQuery}\".");
            return;
        }

        if (emptyOrStatusText != null) emptyOrStatusText.gameObject.SetActive(false);

        const float rowH = 47f;
        const float rowGap = 6f;
        Sprite marketGlyph = LumiWorldUITheme.Glyph("G-05");
        Sprite diamondSpr = GetDiamondSprite();

        for (int i = 0; i < items.Count; i++)
        {
            WorldMapIsland item = items[i];
            int rank = startRank + i;
            bool isOwn = item.playerId == SaveSlot.PlayerId;

            GameObject rowObj = new GameObject("Row_" + rank, typeof(RectTransform), typeof(RoundedCapsuleGraphic), typeof(Button));
            RectTransform rt = (RectTransform)rowObj.transform;
            rt.SetParent(rowsContainer, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -i * (rowH + rowGap));
            rt.sizeDelta = new Vector2(0f, rowH);

            RoundedCapsuleGraphic cardBg = rowObj.GetComponent<RoundedCapsuleGraphic>();
            cardBg.ConfigurePill(ColParchmentCard, ColParchmentBorder, radius: 11f, fullCapsule: false, borderWidth: 1.1f, shadowAlpha: 0.09f, shadowDepth: 1.8f, shadowBlur: 3.5f);
            cardBg.raycastTarget = true;

            Button rowBtn = rowObj.GetComponent<Button>();
            rowBtn.transition = Selectable.Transition.None;
            rowBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            WorldMapIsland captured = item;
            rowBtn.onClick.AddListener(() => SelectPlayer(captured));

            // Rank pill
            GameObject rkObj = new GameObject("Rank", typeof(RectTransform), typeof(RoundedCapsuleGraphic));
            RectTransform rkRt = (RectTransform)rkObj.transform;
            rkRt.SetParent(rt, false);
            LumiWorldUITheme.PlaceTopLeft(rkRt, 8f, 12f, 25f, 23f);
            RoundedCapsuleGraphic rkBg = rkObj.GetComponent<RoundedCapsuleGraphic>();
            rkBg.ConfigurePill(ColParchmentWell, Color.clear, radius: 11.5f, fullCapsule: true, borderWidth: 0f, shadowAlpha: 0f);
            rkBg.raycastTarget = false;

            TextMeshProUGUI rkTxt = CreateText(rkRt, "RankTxt", "#" + rank, 8.6f, ColInkDark, useDisplayFont: false, bold: true, align: TextAlignmentOptions.Center);
            LumiWorldUITheme.Stretch(rkTxt.rectTransform);

            // Player Name (bold, crisp — NO repeated island name!)
            string labelName = isOwn ? (item.displayName + " (You)") : item.displayName;
            TextMeshProUGUI nameTxt = CreateText(rt, "Name", labelName, 11.2f, ColInkDark, useDisplayFont: false, bold: true, align: TextAlignmentOptions.MidlineLeft);
            LumiWorldUITheme.PlaceTopLeft(nameTxt.rectTransform, 39f, 7f, 118f, 18f);

            // Harmony diamond + score (clean, zero redundant biome label)
            GameObject dmObj = new GameObject("Diamond", typeof(RectTransform), typeof(Image));
            RectTransform dmRt = (RectTransform)dmObj.transform;
            dmRt.SetParent(rt, false);
            LumiWorldUITheme.PlaceTopLeft(dmRt, 39f, 28f, 8f, 8f);
            Image dmImg = dmObj.GetComponent<Image>();
            dmImg.sprite = diamondSpr;
            dmImg.color = ColHarmonyTeal;
            dmImg.raycastTarget = false;

            TextMeshProUGUI harmTxt = CreateText(rt, "Harmony", $"{item.score} Harmony", 8.8f, ColInkSepia, useDisplayFont: false, bold: false, align: TextAlignmentOptions.MidlineLeft);
            LumiWorldUITheme.PlaceTopLeft(harmTxt.rectTransform, 50f, 24f, 108f, 16f);

            // Inline Market Listings stall icon button (replaces old bottom Selected Explorer panel!)
            if (!isOwn)
            {
                Button shopBtn = CreateVectorIconButton(rt, "ListingsBtn", marketGlyph, 12f, ColParchmentBtnIdle, ColParchmentBorder, ColInkDark);
                LumiWorldUITheme.PlaceTopRight((RectTransform)shopBtn.transform, 64f, 11f, 25f, 25f);
                shopBtn.onClick.AddListener(() => OpenPlayerListings(captured));
            }

            // Inline Visit (or Home) capsule button right on the row
            Button visitBtn = CreateVectorButton(rt, "VisitBtn", isOwn ? "Home" : "Visit", 9.2f,
                ColParchmentBtnIdle, ColParchmentBorder, ColInkDark,
                out RoundedCapsuleGraphic visitBg, out TextMeshProUGUI visitTxt,
                fullCapsule: true, borderWidth: 1.0f, shadowAlpha: 0f);
            LumiWorldUITheme.PlaceTopRight((RectTransform)visitBtn.transform, 8f, 11f, 52f, 25f);
            visitBtn.onClick.AddListener(() =>
            {
                if (isOwn) Close();
                else VisitPlayer(captured);
            });

            activeRows.Add(new ListRowView
            {
                island = item,
                rect = rt,
                cardBg = cardBg,
                rankBg = rkBg,
                rankText = rkTxt,
                nameText = nameTxt,
                harmonyText = harmTxt,
                visitBg = visitBg,
                visitText = visitTxt
            });
        }

        // Auto-highlight first row if selectedPlayerId isn't on this page
        bool selectedInList = !string.IsNullOrEmpty(selectedPlayerId) &&
                              activeRows.Exists(r => r.island.playerId == selectedPlayerId);
        if (!selectedInList && activeRows.Count > 0)
            selectedPlayerId = activeRows[0].island.playerId;

        RefreshRowSelectionStyles();
        RefreshPinSelectionStyles();
    }

    private void RefreshRowSelectionStyles()
    {
        for (int i = 0; i < activeRows.Count; i++)
        {
            ListRowView row = activeRows[i];
            bool sel = !string.IsNullOrEmpty(selectedPlayerId) && row.island.playerId == selectedPlayerId;
            bool isOwn = row.island.playerId == SaveSlot.PlayerId;

            row.cardBg.ConfigurePill(
                sel ? ColParchmentSelected : ColParchmentCard,
                sel ? ColInkDark : ColParchmentBorder,
                radius: 11f, fullCapsule: false, borderWidth: sel ? 1.8f : 1.1f,
                shadowAlpha: sel ? 0.16f : 0.08f, shadowDepth: sel ? 2.5f : 1.6f, shadowBlur: sel ? 5f : 3.5f);

            row.rankBg.ConfigurePill(sel ? ColInkDark : ColParchmentWell, Color.clear, radius: 11.5f, fullCapsule: true, borderWidth: 0f, shadowAlpha: 0f);
            row.rankText.color = sel ? ColParchmentSelected : ColInkDark;

            if (sel && !isOwn)
            {
                row.visitBg.ConfigurePill(ColBotanicalGreen, Color.clear, radius: 12.5f, fullCapsule: true, borderWidth: 0f, shadowAlpha: 0.16f, shadowDepth: 2f, shadowBlur: 4f);
                row.visitText.color = Color.white;
            }
            else
            {
                row.visitBg.ConfigurePill(ColParchmentBtnIdle, ColParchmentBorder, radius: 12.5f, fullCapsule: true, borderWidth: 1f, shadowAlpha: 0f);
                row.visitText.color = ColInkDark;
            }
        }
    }

    private void RefreshPinSelectionStyles()
    {
        for (int i = 0; i < activePins.Count; i++)
        {
            MapPinView pin = activePins[i];
            bool sel = !string.IsNullOrEmpty(selectedPlayerId) && pin.island.playerId == selectedPlayerId;

            if (sel)
            {
                pin.bg.ConfigurePill(ColInkDark, ColWarmGoldRim, radius: 11f, fullCapsule: true, borderWidth: 1.8f, shadowAlpha: 0.30f, shadowDepth: 2.5f, shadowBlur: 5f);
                pin.nameText.color = ColParchmentSelected;
                pin.scoreText.color = ColWarmGoldRim;
                pin.rect.localScale = new Vector3(1.08f, 1.08f, 1f);
                pin.rect.SetAsLastSibling();
            }
            else if (pin.isYou)
            {
                pin.bg.ConfigurePill(ColYouPinBg, ColBotanicalGreen, radius: 11f, fullCapsule: true, borderWidth: 1.5f, shadowAlpha: 0.22f, shadowDepth: 2f, shadowBlur: 4f);
                pin.nameText.color = ColBotanicalGreen;
                pin.scoreText.color = ColInkSepia;
                pin.rect.localScale = Vector3.one;
            }
            else
            {
                pin.bg.ConfigurePill(ColParchmentCard, ColParchmentBorder, radius: 11f, fullCapsule: true, borderWidth: 1.1f, shadowAlpha: 0.20f, shadowDepth: 2f, shadowBlur: 4f);
                pin.nameText.color = ColInkDark;
                pin.scoreText.color = ColInkSepia;
                pin.rect.localScale = Vector3.one;
            }
        }
    }

    // =========================================================
    // USER INTERACTIONS
    // =========================================================

    private void FocusOwnRegion()
    {
        var islands = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
        if (WorldLaunch.IsVisit || islands == null || string.IsNullOrEmpty(activeRegionId) ||
            islands.Catalog.Find(activeRegionId) == null ||
            islands.Stage(activeRegionId) == LumiWorld.Acs.Islands.IslandAccessStage.Hidden)
        {
            ShowFooterStatus("Select a discovered island in your world.");
            return;
        }
        string region = activeRegionId;
        Close();
        islands.FocusIsland(region);
        islands.RequestUnlock(region);
    }

    private void OnRegionClicked(RegionView rv)
    {
        if (rv == null || rv.config == null) return;
        GameAudioManager.Instance?.PlayClick();

        if (!rv.config.isAvailableInGame)
        {
            ShowFooterStatus($"{rv.config.displayName} — Coming in a future update.");
            return;
        }

        activeRegionId = rv.config.regionId;
        activeSearchQuery = string.Empty;
        currentPage = 1;
        if (searchInput != null) searchInput.SetTextWithoutNotify(string.Empty);

        UpdateHeaderVisuals();
        UpdateRegionVisualTargets();
        FetchCurrentPage();
    }

    private void SelectAllRegions()
    {
        GameAudioManager.Instance?.PlayClick();
        activeRegionId = null;
        activeSearchQuery = string.Empty;
        currentPage = 1;
        if (searchInput != null) searchInput.SetTextWithoutNotify(string.Empty);

        UpdateHeaderVisuals();
        UpdateRegionVisualTargets();
        FetchCurrentPage();
    }

    private void OnMapPinClicked(WorldMapIsland island)
    {
        if (island == null) return;
        GameAudioManager.Instance?.PlayClick();

        bool alreadySelected = selectedPlayerId == island.playerId;
        selectedPlayerId = island.playerId;

        // If the pin's region isn't currently shown in the right HUD, switch cleanly to it
        if (!string.IsNullOrEmpty(activeRegionId) &&
            !string.Equals(activeRegionId, island.RegionId, StringComparison.OrdinalIgnoreCase) &&
            regionById.TryGetValue(island.RegionId, out RegionView rv) && rv.config.isAvailableInGame)
        {
            activeRegionId = rv.config.regionId;
            activeSearchQuery = string.Empty;
            currentPage = 1;
            if (searchInput != null) searchInput.SetTextWithoutNotify(string.Empty);
            UpdateHeaderVisuals();
            UpdateRegionVisualTargets();
            FetchCurrentPage();
            return;
        }

        RefreshRowSelectionStyles();
        RefreshPinSelectionStyles();

        // Clicking an already-highlighted non-self pin a second time starts Visit immediately!
        if (alreadySelected && island.playerId != SaveSlot.PlayerId)
        {
            VisitPlayer(island);
        }
    }

    private void SelectPlayer(WorldMapIsland island)
    {
        if (island == null) return;
        GameAudioManager.Instance?.PlayClick();
        selectedPlayerId = island.playerId;
        RefreshRowSelectionStyles();
        RefreshPinSelectionStyles();
    }

    private void RunSearch()
    {
        GameAudioManager.Instance?.PlayClick();
        string q = searchInput != null ? searchInput.text.Trim() : string.Empty;
        activeSearchQuery = q;
        currentPage = 1;
        UpdateHeaderVisuals();
        FetchCurrentPage();
    }

    private void ChangePage(int delta)
    {
        int next = currentPage + delta;
        if (next < 1) return;
        if (delta > 0 && !hasMorePages) return;
        GameAudioManager.Instance?.PlayClick();
        currentPage = next;
        FetchCurrentPage();
    }

    private void OpenPlayerListings(WorldMapIsland island)
    {
        if (island == null) return;
        GameAudioManager.Instance?.PlayClick();
        listingsWindow = ListingsWindow.Open(listingsWindow, overlayRoot.transform, island.playerId, island.displayName);
    }

    private void VisitPlayer(WorldMapIsland island)
    {
        if (island == null || isBusy) return;
        isBusy = true;
        ShowFooterStatus($"Sailing to {island.displayName}...");

        ReopenOnGameplayLoad = true;
        ReopenRegionId = island.RegionId;
        ReopenPlayerId = island.playerId;

        StartCoroutine(WorldShareService.Visit(island.playerId, err =>
        {
            isBusy = false;
            ReopenOnGameplayLoad = false;
            ShowFooterStatus(err);
        }));
    }

    private void OnShareOrUpdateClicked()
    {
        if (isBusy || !AuthSession.IsLoggedIn)
        {
            if (!AuthSession.IsLoggedIn) ShowFooterStatus("Log in from the main menu first.");
            return;
        }
        GameAudioManager.Instance?.PlayClick();
        isBusy = true;
        ShowFooterStatus(ownIsland != null ? "Updating snapshot..." : "Sharing your island...");

        if (!WorldLaunch.IsVisit && WorldSaveSystem.Instance != null)
            WorldSaveSystem.Instance.SaveNow();

        StartCoroutine(WorldShareService.Share((ok, msg) =>
        {
            isBusy = false;
            ShowFooterStatus(msg);
            if (ok) RefreshAllData();
        }));
    }

    private void OnUnshareClicked()
    {
        if (isBusy || ownIsland == null) return;
        GameAudioManager.Instance?.PlayClick();
        isBusy = true;
        ShowFooterStatus("Removing from world map...");

        StartCoroutine(WorldShareService.Unshare((ok, msg) =>
        {
            isBusy = false;
            ShowFooterStatus(msg);
            if (ok)
            {
                ownIsland = null;
                UpdateFooterVisuals();
                RefreshAllData();
            }
        }));
    }

    // =========================================================
    // HEADER / FOOTER / PAGINATION STATE
    // =========================================================

    private string GetActiveRegionDisplayName()
    {
        if (string.IsNullOrEmpty(activeRegionId)) return "All Regions";
        if (regionById.TryGetValue(activeRegionId, out RegionView rv)) return rv.config.displayName;
        return activeRegionId;
    }

    private void UpdateHeaderVisuals()
    {
        if (headerRegionTitle != null)
        {
            headerRegionTitle.text = string.IsNullOrEmpty(activeSearchQuery)
                ? GetActiveRegionDisplayName()
                : "Search Results";
        }

        if (allFilterResetBtnObj != null)
        {
            bool showAllToggle = !string.IsNullOrEmpty(activeRegionId) || !string.IsNullOrEmpty(activeSearchQuery);
            allFilterResetBtnObj.SetActive(showAllToggle);
        }
    }

    private void UpdatePaginationButtons()
    {
        if (prevPageBtn != null) prevPageBtn.interactable = currentPage > 1 && string.IsNullOrEmpty(activeSearchQuery);
        if (nextPageBtn != null) nextPageBtn.interactable = hasMorePages && string.IsNullOrEmpty(activeSearchQuery);
    }

    private void UpdateFooterVisuals()
    {
        if (footerOwnInfoText == null) return;

        if (!AuthSession.IsLoggedIn)
        {
            footerOwnInfoText.text = "Not logged in";
            footerOwnInfoText.color = ColInkSepia;
            footerPrimaryLabel.text = "Share Island";
            footerPrimaryBtn.interactable = false;
            footerUnshareBtn.gameObject.SetActive(false);
            return;
        }

        footerPrimaryBtn.interactable = true;
        if (!ownChecked)
        {
            footerOwnInfoText.text = "Checking...";
            footerOwnInfoText.color = ColInkSepia;
            footerUnshareBtn.gameObject.SetActive(false);
            return;
        }

        if (ownIsland != null)
        {
            string regLabel = regionById.TryGetValue(ownIsland.RegionId, out RegionView rv) ? rv.config.displayName : ownIsland.RegionId;
            footerOwnInfoText.text = $"{regLabel} · {ownIsland.score} Harmony";
            footerOwnInfoText.color = ColBotanicalGreen;
            footerPrimaryLabel.text = "Update Snapshot";
            ((RectTransform)footerPrimaryBtn.transform).sizeDelta = new Vector2(134f, 25f);
            footerUnshareBtn.gameObject.SetActive(true);
        }
        else
        {
            string localReg = WorldShareService.ResolveLocalHighestIslandId();
            string regLabel = regionById.TryGetValue(localReg, out RegionView rv) ? rv.config.displayName : "Starter Plain";
            footerOwnInfoText.text = $"{regLabel} · Not shared";
            footerOwnInfoText.color = ColInkSepia;
            footerPrimaryLabel.text = "Share My Island";
            ((RectTransform)footerPrimaryBtn.transform).sizeDelta = new Vector2(238f, 25f);
            footerUnshareBtn.gameObject.SetActive(false);
        }
    }

    private void ShowFooterStatus(string msg)
    {
        if (footerStatusText == null) return;
        footerStatusText.text = msg ?? string.Empty;
        if (statusClearRoutine != null) StopCoroutine(statusClearRoutine);
        if (!string.IsNullOrEmpty(msg) && isActiveAndEnabled)
            statusClearRoutine = StartCoroutine(ClearFooterStatusAfterDelay());
    }

    private IEnumerator ClearFooterStatusAfterDelay()
    {
        yield return new WaitForSecondsRealtime(4.0f);
        if (footerStatusText != null) footerStatusText.text = string.Empty;
        statusClearRoutine = null;
    }

    // =========================================================
    // RESPONSIVE SCALE & HELPERS
    // =========================================================

    private void SyncResponsiveScale(bool force = false)
    {
        if (stageRect == null || rootCanvas == null || rootCanvas.scaleFactor <= 0.01f) return;
        if (!force && lastScreenW == Screen.width && lastScreenH == Screen.height &&
            Mathf.Approximately(lastCanvasScale, rootCanvas.scaleFactor))
        {
            return;
        }

        lastScreenW = Screen.width;
        lastScreenH = Screen.height;
        lastCanvasScale = rootCanvas.scaleFactor;

        Vector2 pixels = ((RectTransform)rootCanvas.transform).rect.size * rootCanvas.scaleFactor;
        float fit = ResourceInventoryUILayout.FitScale(pixels.x, pixels.y);
        if (fit <= 0.01f) return;

        float localScale = fit / rootCanvas.scaleFactor;
        stageRect.localScale = new Vector3(localScale, localScale, 1f);
    }

    private static Canvas FindBestCanvas()
    {
        if (CardDeskController.Instance != null)
        {
            Canvas c = CardDeskController.Instance.GetComponentInParent<Canvas>()?.rootCanvas;
            if (c != null) return c;
        }
        return FindAnyObjectByType<Canvas>();
    }

    private static TextMeshProUGUI CreateText(
        Transform parent,
        string name,
        string content,
        float fontSize,
        Color color,
        bool useDisplayFont,
        bool bold,
        TextAlignmentOptions align,
        bool wrap = false)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        obj.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = obj.GetComponent<TextMeshProUGUI>();
        tmp.font = useDisplayFont
            ? (LumiWorldUITheme.Display ?? LumiWorldUITheme.Heading ?? LumiWorldUITheme.Body)
            : (bold ? (LumiWorldUITheme.Heading ?? LumiWorldUITheme.Body) : LumiWorldUITheme.Body);
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static Button CreateVectorButton(
        Transform parent,
        string name,
        string label,
        float fontSize,
        Color fill,
        Color border,
        Color textColor,
        out RoundedCapsuleGraphic capsule,
        out TextMeshProUGUI labelTxt,
        bool fullCapsule = true,
        float borderWidth = 1.1f,
        float shadowAlpha = 0.10f)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(RoundedCapsuleGraphic), typeof(Button));
        obj.transform.SetParent(parent, false);
        capsule = obj.GetComponent<RoundedCapsuleGraphic>();
        capsule.ConfigurePill(fill, border, radius: fullCapsule ? 16f : 10f, fullCapsule: fullCapsule, borderWidth: borderWidth, shadowAlpha: shadowAlpha, shadowDepth: 2f, shadowBlur: 4f);
        capsule.raycastTarget = true;

        labelTxt = CreateText(obj.transform, "Label", label, fontSize, textColor, useDisplayFont: false, bold: true, align: TextAlignmentOptions.Center);
        LumiWorldUITheme.Stretch(labelTxt.rectTransform, 3f);

        Button btn = obj.GetComponent<Button>();
        btn.targetGraphic = capsule;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(0.95f, 0.94f, 0.92f, 1f);
        cb.pressedColor = new Color(0.88f, 0.86f, 0.83f, 1f);
        cb.disabledColor = new Color(0.92f, 0.90f, 0.87f, 0.55f);
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
        return btn;
    }

    private static Button CreateVectorIconButton(
        Transform parent,
        string name,
        Sprite glyph,
        float iconSize,
        Color fill,
        Color border,
        Color glyphColor)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(RoundedCapsuleGraphic), typeof(Button));
        obj.transform.SetParent(parent, false);
        RoundedCapsuleGraphic bg = obj.GetComponent<RoundedCapsuleGraphic>();
        bg.ConfigurePill(fill, border, radius: 16f, fullCapsule: true, borderWidth: 1.1f, shadowAlpha: 0.08f, shadowDepth: 1.5f, shadowBlur: 3f);
        bg.raycastTarget = true;

        GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        RectTransform icRt = (RectTransform)icObj.transform;
        icRt.SetParent(obj.transform, false);
        icRt.anchorMin = icRt.anchorMax = icRt.pivot = new Vector2(0.5f, 0.5f);
        icRt.anchoredPosition = Vector2.zero;
        icRt.sizeDelta = new Vector2(iconSize, iconSize);
        Image ic = icObj.GetComponent<Image>();
        ic.sprite = glyph;
        ic.color = glyphColor;
        ic.preserveAspect = true;
        ic.raycastTarget = false;

        Button btn = obj.GetComponent<Button>();
        btn.targetGraphic = bg;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        return btn;
    }

    public static Sprite LoadSprite(string resourcePath)
    {
        if (string.IsNullOrEmpty(resourcePath)) return null;
        if (s_SpriteCache.TryGetValue(resourcePath, out Sprite cached) && cached != null) return cached;

        Sprite sp = Resources.Load<Sprite>(resourcePath);
        if (sp == null)
        {
            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null)
            {
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;
                sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            }
        }
        if (sp != null) s_SpriteCache[resourcePath] = sp;
        return sp;
    }

    private static Texture2D LoadTexture(string resourcePath)
    {
        Sprite sp = LoadSprite(resourcePath);
        if (sp != null && sp.texture != null) return sp.texture;
        return Resources.Load<Texture2D>(resourcePath);
    }

    private static Sprite GetDiamondSprite()
    {
        if (s_DiamondSprite != null) return s_DiamondSprite;
        const int sz = 24;
        Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
        {
            name = "WorldMapHarmonyDiamond",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        Color[] px = new Color[sz * sz];
        float c = sz * 0.5f;
        float r = sz * 0.44f;
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float d = Mathf.Abs(x + 0.5f - c) / 0.85f + Mathf.Abs(y + 0.5f - c);
                float a = Mathf.Clamp01(r - d + 0.7f);
                px[y * sz + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        s_DiamondSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f);
        return s_DiamondSprite;
    }
}

/// <summary>
/// Subtle 3D perspective flare along the outer vertical edge of each Bi-Fold paper leaf
/// while opening/closing on a ScreenSpaceOverlay Canvas. Zero distortion once flat (flare == 0).
/// </summary>
public sealed class BiFoldLeafEffect : BaseMeshEffect
{
    private bool isRightLeaf;
    private float flare;

    public void Configure(bool rightLeaf)
    {
        isRightLeaf = rightLeaf;
        if (graphic != null) graphic.SetVerticesDirty();
    }

    public void SetFlare(float value)
    {
        if (Mathf.Approximately(flare, value)) return;
        flare = value;
        if (graphic != null) graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || Mathf.Abs(flare) < 0.0005f || graphic == null) return;
        Rect r = graphic.rectTransform.rect;
        if (r.width <= 1f || r.height <= 1f) return;

        UIVertex v = default;
        int count = vh.currentVertCount;
        for (int i = 0; i < count; i++)
        {
            vh.PopulateUIVertex(ref v, i);
            float u = Mathf.Clamp01((v.position.x - r.xMin) / r.width);
            // Outer edge is u=0 for LeftLeaf, u=1 for RightLeaf
            float outerWeight = isRightLeaf ? u : (1f - u);
            float dy = v.position.y - r.center.y;
            v.position.y = r.center.y + dy * (1f + outerWeight * flare);
            vh.SetUIVertex(v, i);
        }
    }
}

/// <summary>
/// Resolution-independent vector dotted quadratic Bezier sea-route graphic drawn cleanly across the ocean map.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class WorldMapSeaRoutesGraphic : MaskableGraphic
{
    public struct RouteCurve
    {
        public Vector2 p0;
        public Vector2 p1;
        public Vector2 p2;
        public Color color;
        public float width;
        public float dashLength;
        public float gapLength;
    }

    private readonly List<RouteCurve> routes = new List<RouteCurve>();

    public void SetRoutes(List<RouteCurve> list)
    {
        routes.Clear();
        if (list != null) routes.AddRange(list);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (routes.Count == 0) return;

        for (int r = 0; r < routes.Count; r++)
        {
            DrawDottedBezier(vh, routes[r]);
        }
    }

    private void DrawDottedBezier(VertexHelper vh, RouteCurve c)
    {
        const int samples = 48;
        float halfW = c.width * 0.5f;
        float period = Mathf.Max(2f, c.dashLength + c.gapLength);
        float accum = 0f;
        Vector2 prev = c.p0;
        Color32 col32 = new Color(c.color.r * color.r, c.color.g * color.g, c.color.b * color.b, c.color.a * color.a);

        for (int i = 1; i <= samples; i++)
        {
            float t = (float)i / samples;
            float inv = 1f - t;
            Vector2 curr = inv * inv * c.p0 + 2f * inv * t * c.p1 + t * t * c.p2;
            float segLen = Vector2.Distance(prev, curr);
            if (segLen > 0.1f)
            {
                float mod = accum % period;
                if (mod < c.dashLength)
                {
                    Vector2 dir = (curr - prev) / segLen;
                    Vector2 n = new Vector2(-dir.y, dir.x) * halfW;
                    int idx = vh.currentVertCount;
                    UIVertex v = UIVertex.simpleVert;
                    v.color = col32;
                    v.uv0 = Vector2.zero;

                    v.position = prev - n; vh.AddVert(v);
                    v.position = prev + n; vh.AddVert(v);
                    v.position = curr + n; vh.AddVert(v);
                    v.position = curr - n; vh.AddVert(v);

                    vh.AddTriangle(idx, idx + 1, idx + 2);
                    vh.AddTriangle(idx, idx + 2, idx + 3);
                }
                accum += segLen;
            }
            prev = curr;
        }
    }
}
