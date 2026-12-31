using System.Collections;
using System.Collections.Generic;
using LumiWorld.Acs;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Obstacle hand shown only while visiting another player's island.
/// The player drags a card onto a hex; the hand charges the fee and sends the obstacle to the
/// island owner. It is separate from the saved player hand and never uses normal card placement.
///
/// Parts: <see cref="VisitObstacleCardView"/> draws each card, <see cref="VisitObstacleTargetHighlight"/>
/// draws the hex outline, this class lays out the hand and handles sending.
/// </summary>
public sealed class VisitObstacleHandController : MonoBehaviour
{
    private static readonly string[] DefaultKinds =
        { "Obstacle", "BarrenLand", "Drought", "Cyclone", "ForestFire" };

    // Layout, in pixels at 1080p; the hand is scaled to the screen height.
    private const float ReferenceHeight = 1080f;
    private const float HandBaseY = 26f;
    private const float CardSpacing = 172f;   // wider than the name plate, so plates never overlap
    private const float FanAnglePerCard = 5f;
    private const float FanDropPerCard = 7f;
    private const float HoverLift = 40f;
    private const float HoverScale = 1.12f;
    private const float HoverPush = 26f;
    private const float DragScale = 0.95f;
    private const float DragOverTargetScale = 0.62f;
    private const int MaxAutomaticRetries = 2;

    private enum Tone { Info, Success, Error }

    [SerializeField] private Shader targetHighlightShader;

    private readonly List<VisitObstacleCardView> cards = new List<VisitObstacleCardView>();
    private Canvas rootCanvas;
    private RectTransform handRoot;
    private CanvasGroup handGroup;
    private RectTransform dropBlocker;
    private Image statusPill;
    private TextMeshProUGUI statusText;
    private VisitObstacleTargetHighlight highlight;
    private HexWorldGenerator visitedWorld;
    private HexCameraController cameraController;
    private float appliedScale = -1f;

    private string[] allowedKinds = DefaultKinds;
    private string viewIsland;
    private bool configLoaded;

    // Thiên tai gửi được theo từng đảo (khớp điều kiện DisasterRuntimeManager.SpawnDisaster phía chủ đảo).
    // Hand chỉ hiện giao của danh sách này với obstacle.allowedKinds của server.
    private static readonly Dictionary<string, string[]> IslandKinds = new Dictionary<string, string[]>(System.StringComparer.OrdinalIgnoreCase)
    {
        { "starter", new[] { "Obstacle", "BarrenLand", "RainSquall", "Drought", "ForestFire" } },
        { "wet", new[] { "Obstacle", "DampMist", "Cyclone", "MonsoonTempest" } },      // ô đảo Wet không cháy
        { "desert", new[] { "Obstacle", "Sandstorm", "Heatwave", "VolcanicEruption" } },
        { "frost", new[] { "Obstacle", "FrostGale", "Blizzard", "Hailstorm" } },
    };

    private static bool KindFitsIsland(string kind, string islandId)
    {
        if (string.IsNullOrWhiteSpace(kind)) return false;
        if (!IslandKinds.TryGetValue(string.IsNullOrEmpty(islandId) ? "starter" : islandId, out string[] kinds)) return false;
        return System.Array.Exists(kinds, k => string.Equals(k, kind.Trim(), System.StringComparison.OrdinalIgnoreCase));
    }

    private static string CurrentViewIsland()
    {
        var islands = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
        return islands != null ? islands.ActiveIslandId : "starter";
    }

    private static string IslandDisplayName(string islandId)
    {
        var islands = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
        string name = islands != null && islands.Catalog != null ? islands.Catalog.Find(islandId)?.displayName : null;
        return string.IsNullOrEmpty(name) ? "this island" : name;
    }
    private int feeCoins = 20;

    // Ô Nature của đảo đang thăm, lấy từ snapshot của chủ đảo (null = chưa dựng).
    private HashSet<HexCoordinates> snapshotBiomeHexes;
    private HashSet<HexCoordinates> snapshotBurnedHexes;
    private HashSet<HexCoordinates> snapshotFireProofHexes;
    private bool overLandNotBiome;
    private string draggedKind;

    private VisitObstacleCardView hovered;
    private VisitObstacleCardView dragged;

    // Sending state. A pending request keeps its idempotency key, so a retry can never charge twice.
    private ObstacleSendRequest pendingRequest;
    private string pendingIdempotencyKey;
    private int pendingRetryCount;
    private bool sending;
    private bool feePaid;

    private bool Busy => sending || pendingRequest != null;

    // =========================================================
    // LIFECYCLE
    // =========================================================

    private void Start()
    {
        if (!VisitSession.Active ||
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != VisitSession.VisitScene)
        {
            enabled = false;
            return;
        }

        Canvas canvas = GetComponent<Canvas>();
        rootCanvas = canvas != null ? canvas.rootCanvas : GetComponentInParent<Canvas>()?.rootCanvas;
        if (rootCanvas == null)
        {
            Debug.LogError("[LumiWorld Visit] Obstacle hand needs a Canvas.", this);
            enabled = false;
            return;
        }

        highlight = new VisitObstacleTargetHighlight(targetHighlightShader);
        BuildHandRoot();
        SetStatus("Loading obstacle cards...", Tone.Info);
        StartCoroutine(LoadConfigAndBuildCards());
    }

    private void OnDisable() => CancelDrag();

    private void OnDestroy() => highlight?.Dispose();

    private void Update()
    {
        FitToScreen();
        HideWhileWindowOpen();
        if (dragged != null && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CancelDrag();
            SetStatus("Cancelled. Drag a card onto a hex of this island.", Tone.Info);
        }
        // Đổi bài khi camera sang đảo khác (mỗi đảo có thiên tai riêng).
        if (configLoaded && dragged == null && !Busy && CurrentViewIsland() != viewIsland)
        {
            BuildCards();
            ShowReadyStatus();
        }
    }

    private void ShowReadyStatus()
    {
        if (cards.Count == 0)
            SetStatus($"No obstacle cards for {IslandDisplayName(viewIsland)} yet.", Tone.Info);
        else
            SetStatus($"{IslandDisplayName(viewIsland)} · Drag an obstacle card onto a hex · {feeCoins} Coins each", Tone.Info);
    }

    // =========================================================
    // HAND LAYOUT
    // =========================================================

    private void BuildHandRoot()
    {
        handRoot = EconomyHUD.CreateRect("VisitObstacleHand", transform);
        handRoot.anchorMin = handRoot.anchorMax = new Vector2(0.5f, 0f);
        handRoot.pivot = new Vector2(0.5f, 0f);
        handRoot.anchoredPosition = Vector2.zero;
        handRoot.sizeDelta = new Vector2(900f, 340f);
        // Drawn under the visit windows (Listings, Trade cards) and hidden while one is open.
        handRoot.SetAsFirstSibling();
        handGroup = handRoot.gameObject.AddComponent<CanvasGroup>();

        // Area of the hand itself: releasing a card here puts it back instead of sending it.
        dropBlocker = EconomyHUD.CreateRect("DropBlocker", handRoot);
        dropBlocker.anchorMin = dropBlocker.anchorMax = new Vector2(0.5f, 0f);
        dropBlocker.pivot = new Vector2(0.5f, 0f);
        dropBlocker.sizeDelta = new Vector2(820f, VisitObstacleCardView.CardSize.y + HandBaseY + 20f);

        statusPill = LumiWorldUITheme.CreateRoundedSurface(handRoot, "StatusPill", Color.white,
            new Color(1f, 1f, 1f, 0.18f), radius: 18, borderThickness: 1.5f, shadowDepth: 3f, shadowAlpha: 0.25f);
        RectTransform pill = statusPill.rectTransform;
        pill.anchorMin = pill.anchorMax = new Vector2(0.5f, 0f);
        pill.pivot = new Vector2(0.5f, 0f);
        pill.anchoredPosition = new Vector2(0f, HandBaseY + VisitObstacleCardView.CardSize.y + 56f);
        pill.sizeDelta = new Vector2(620f, 40f);

        // The pill grows with its text: the layout group pads the label and the size fitter
        // resizes the pill to the label's preferred size on every layout pass.
        var layout = pill.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(22, 22, 9, 9);
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        var fitter = pill.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        statusText = LumiWorldUITheme.CreateLabel(pill, "Status", string.Empty, 17f, Color.white,
            align: TextAlignmentOptions.Center);
        statusText.overflowMode = TextOverflowModes.Overflow;
        statusText.margin = Vector4.zero;
    }

    /// <summary>Fades the hand out while a window (Trade cards, Listings, a dialog) covers the island.</summary>
    private void HideWhileWindowOpen()
    {
        if (handGroup == null) return;
        bool blocked = EconomyHUD.IsWindowOpen;
        if (blocked && dragged != null) CancelDrag();
        handGroup.blocksRaycasts = !blocked;
        handGroup.alpha = Mathf.MoveTowards(handGroup.alpha, blocked ? 0f : 1f, Time.unscaledDeltaTime * 8f);
    }

    /// <summary>The visit canvas uses constant pixel size, so the hand scales itself to the screen height.</summary>
    private void FitToScreen()
    {
        if (handRoot == null || rootCanvas == null) return;
        float canvasHeight = rootCanvas.pixelRect.height / Mathf.Max(0.01f, rootCanvas.scaleFactor);
        float scale = Mathf.Clamp(canvasHeight / ReferenceHeight, 0.6f, 1.6f);
        if (Mathf.Approximately(scale, appliedScale)) return;
        appliedScale = scale;
        handRoot.localScale = new Vector3(scale, scale, 1f);
    }

    private void BuildCards()
    {
        foreach (VisitObstacleCardView card in cards)
            if (card != null) Destroy(card.gameObject);
        cards.Clear();
        hovered = dragged = null;
        viewIsland = CurrentViewIsland();

        foreach (string raw in allowedKinds ?? new string[0])
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            string kind = raw.Trim();
            if (!KindFitsIsland(kind, viewIsland)) continue;
            VisitObstacleCardView card = VisitObstacleCardView.Create(handRoot, kind, DisplayName(kind), Accent(kind), feeCoins);
            card.Hovered = OnCardHovered;
            card.DragStarted = OnCardDragStarted;
            card.Dragged = OnCardDragged;
            card.DragEnded = OnCardDragEnded;
            cards.Add(card);
        }

        statusPill.transform.SetAsLastSibling();
        RefreshInteractable();
        LayoutHand();
    }

    /// <summary>Fans the cards out; the hovered card lifts and its neighbours make room.</summary>
    private void LayoutHand()
    {
        int hoveredIndex = hovered != null ? cards.IndexOf(hovered) : -1;
        float middle = (cards.Count - 1) * 0.5f;
        for (int i = 0; i < cards.Count; i++)
        {
            VisitObstacleCardView card = cards[i];
            if (card == dragged) continue;

            float offset = i - middle;
            float x = offset * CardSpacing;
            float y = HandBaseY - offset * offset * FanDropPerCard;
            float angle = -offset * FanAnglePerCard;
            float scale = 1f;

            if (hoveredIndex >= 0)
            {
                if (i == hoveredIndex) { y = HandBaseY + HoverLift; angle = 0f; scale = HoverScale; }
                else x += Mathf.Sign(i - hoveredIndex) * HoverPush;
            }
            card.SetPose(new Vector2(x, y), angle, scale);
            card.SetHighlighted(i == hoveredIndex);
        }
        RestoreSiblingOrder();
    }

    private void RestoreSiblingOrder()
    {
        for (int i = 0; i < cards.Count; i++) cards[i].transform.SetSiblingIndex(i);
        if (hovered != null) hovered.transform.SetAsLastSibling();
        if (dragged != null) dragged.transform.SetAsLastSibling();
        statusPill.transform.SetAsLastSibling();
    }

    private void RefreshInteractable()
    {
        foreach (VisitObstacleCardView card in cards) card.SetInteractable(!Busy);
    }

    // =========================================================
    // DRAG AND DROP
    // =========================================================

    private void OnCardHovered(VisitObstacleCardView card, bool entered)
    {
        if (dragged != null) return;
        if (entered) hovered = card;
        else if (hovered == card) hovered = null;
        LayoutHand();
    }

    private void OnCardDragStarted(VisitObstacleCardView card, PointerEventData eventData)
    {
        if (!VisitSession.Active || Busy || dragged != null ||
            eventData.button != PointerEventData.InputButton.Left) return;

        dragged = card;
        draggedKind = card.Kind;
        hovered = null;
        card.SetRaycastBlocking(false);
        card.SetHighlighted(true);
        SetCameraDragging(true);
        LayoutHand();
        FollowPointer(card, eventData.position);
        SetStatus($"Drop {card.DisplayName} on a hex of this island. Esc to cancel.", Tone.Info);
    }

    private void OnCardDragged(VisitObstacleCardView card, PointerEventData eventData)
    {
        if (card == dragged) FollowPointer(card, eventData.position);
    }

    private void OnCardDragEnded(VisitObstacleCardView card, PointerEventData eventData)
    {
        if (card != dragged) return;
        HexCoordinates target = default;
        bool hasTarget = !IsOverHand(eventData.position) && TryGetTargetTile(eventData.position, out target, out _);
        string kind = card.Kind;
        CancelDrag();

        if (!hasTarget)
        {
            SetStatus(overLandNotBiome
                ? $"That tile can't take this card: pick a Nature tile of {IslandDisplayName(viewIsland)} that isn't burned (Forest Fire can't burn Wet Island tiles)."
                : "Drop the card directly onto a Nature tile of this island.", Tone.Info);
            return;
        }
        SendObstacle(kind, target);
    }

    private void FollowPointer(VisitObstacleCardView card, Vector2 screenPosition)
    {
        Camera uiCamera = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(handRoot, screenPosition, uiCamera, out Vector2 local))
            return;

        GameObject tile = null;
        bool onTile = !IsOverHand(screenPosition) && TryGetTargetTile(screenPosition, out _, out tile);
        float scale = onTile ? DragOverTargetScale : DragScale;
        // Card pivot is its bottom centre; keep the pointer at the middle of the card.
        local.y -= VisitObstacleCardView.CardSize.y * 0.5f * scale;
        card.SetPose(local, 0f, scale, followPointer: true);

        if (onTile) highlight.Show(tile, card.Accent);
        else highlight.Hide();
    }

    private void CancelDrag()
    {
        highlight?.Hide();
        if (dragged != null)
        {
            dragged.SetRaycastBlocking(!Busy);
            dragged.SetHighlighted(false);
            dragged = null;
        }
        SetCameraDragging(false);
        if (handRoot != null) LayoutHand();
    }

    private bool IsOverHand(Vector2 screenPosition)
    {
        Camera uiCamera = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera;
        return RectTransformUtility.RectangleContainsScreenPoint(dropBlocker, screenPosition, uiCamera);
    }

    private bool TryGetTargetTile(Vector2 screenPosition, out HexCoordinates target, out GameObject tile)
    {
        target = default;
        tile = null;
        overLandNotBiome = false;
        if (visitedWorld == null) visitedWorld = FindAnyObjectByType<HexWorldGenerator>();
        Camera camera = Camera.main;
        if (visitedWorld == null || camera == null) return false;

        float closest = float.PositiveInfinity;
        foreach (RaycastHit hit in Physics.RaycastAll(camera.ScreenPointToRay(screenPosition), 1000f))
        {
            if (hit.distance >= closest || hit.collider == null) continue;
            HexCoordinates hex;
            if (hit.collider.GetComponentInParent<BiomeSurface>() != null)
            {
                // Biome đã kết cụm: nhiều ô dùng chung một mặt đất liền khối. Mặt này có thể nằm dưới ô ĐẦU TIÊN
                // của cụm (HabitatSeamlessGround, HabitatLagoon), nên không được lấy ô theo object cha, mà phải
                // tính theo điểm chạm. Lùi nhẹ vào trong khối để chạm vách bên không bị tính sang ô kế.
                hex = HexMetrics.WorldToHex(hit.point - hit.normal * 0.05f);
            }
            else
            {
                HexTileInfo info = hit.collider.GetComponentInParent<HexTileInfo>();
                if (info == null) continue;
                hex = info.coordinates;
            }
            if (!visitedWorld.MapTiles.TryGetValue(hex, out GameObject found) || found == null)
                continue;
            closest = hit.distance;
            target = hex;
            tile = found;
        }
        if (tile == null) return false;

        // Chỉ xét ô gần camera nhất dưới con trỏ; ô này không nhận thẻ thì báo, không chọn xuyên sang ô phía sau.
        if (IsTargetableTile(target, tile)) return true;
        overLandNotBiome = true;
        target = default;
        tile = null;
        return false;
    }

    /// <summary>
    /// Ô nhận được chướng ngại: ô Nature (không phải nhà, sông). Ở chế độ thăm, đạo cụ trên ô có thể
    /// không dựng lại được, nên ngoài việc dò object trong scene còn đối chiếu thẳng với snapshot của chủ đảo.
    /// </summary>
    private bool IsTargetableTile(HexCoordinates hex, GameObject tileObj)
    {
        if (snapshotBiomeHexes == null) snapshotBiomeHexes = BuildSnapshotBiomeHexes();
        if (snapshotBurnedHexes == null) snapshotBurnedHexes = BuildSnapshotBurnedHexes();
        if (snapshotFireProofHexes == null) snapshotFireProofHexes = BuildSnapshotFireProofHexes();

        // Chủ đảo sẽ bỏ các mục này (ô đã cháy; Forest Fire trên ô chống cháy), nên không cho thả để khỏi mất lượt.
        if (snapshotBurnedHexes.Contains(hex)) return false;
        // Thiên tai riêng của mỗi đảo chỉ thả được trên đúng đảo đó (Bão cát -> Ember Dune, Bão tuyết -> Frostveil...).
        var islands = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
        if (islands != null && !string.IsNullOrEmpty(draggedKind) && !KindFitsIsland(draggedKind, islands.IslandAt(hex) ?? "starter"))
            return false;
        if (string.Equals(draggedKind, "ForestFire", System.StringComparison.OrdinalIgnoreCase) &&
            (snapshotFireProofHexes.Contains(hex) || LumiWorld.Acs.DisasterRuntimeManager.IsFireProofTile(hex, tileObj)))
            return false;
        // Thiên tai Ember Dune / Frostveil phủ cả ô đất khô, ô băng: chỉ cần không phải nhà.
        string kindIsland = KindFitsIsland(draggedKind, "desert") ? "desert" : KindFitsIsland(draggedKind, "frost") ? "frost" : null;
        if (kindIsland != null && !string.Equals(draggedKind, "Obstacle", System.StringComparison.OrdinalIgnoreCase))
            return !LumiWorld.Acs.DisasterRuntimeManager.HasBuilding(tileObj);

        if (LumiWorld.Acs.DisasterRuntimeManager.IsBiomeTile(hex, tileObj)) return true;
        if (LumiWorld.Acs.DisasterRuntimeManager.HasBuilding(tileObj)) return false;
        return snapshotBiomeHexes.Contains(hex);
    }

    private static HashSet<HexCoordinates> BuildSnapshotBurnedHexes()
    {
        var burned = new HashSet<HexCoordinates>();
        if (!VisitSession.Active) return burned;
        foreach (HexPointRecord point in VisitSession.BurnedTiles)
            if (point != null) burned.Add(new HexCoordinates(point.q, point.r));
        return burned;
    }

    /// <summary>Ô Nature của đảo Wet (thẻ có islandId "wet"): không bao giờ cháy.</summary>
    private static HashSet<HexCoordinates> BuildSnapshotFireProofHexes()
    {
        var wet = new HashSet<HexCoordinates>();
        CardCatalog catalog = WorldSaveSystem.Instance != null ? WorldSaveSystem.Instance.Cards : null;
        if (!VisitSession.Active || VisitSession.Snapshot.placements == null || catalog == null) return wet;
        foreach (SnapshotPlacement placement in VisitSession.Snapshot.placements)
        {
            if (placement == null) continue;
            CardData card = catalog.Find(placement.cardID);
            if (card != null && card.cardType == CardType.Terrain &&
                string.Equals(card.islandId, "wet", System.StringComparison.OrdinalIgnoreCase))
                wet.Add(new HexCoordinates(placement.q, placement.r));
        }
        return wet;
    }

    private static HashSet<HexCoordinates> BuildSnapshotBiomeHexes()
    {
        var nature = new HashSet<HexCoordinates>();
        var blocked = new HashSet<HexCoordinates>();
        CardCatalog catalog = WorldSaveSystem.Instance != null ? WorldSaveSystem.Instance.Cards : null;
        if (!VisitSession.Active || VisitSession.Snapshot.placements == null || catalog == null) return nature;

        foreach (SnapshotPlacement placement in VisitSession.Snapshot.placements)
        {
            if (placement == null) continue;
            CardData card = catalog.Find(placement.cardID);
            if (card == null) continue;
            var hex = new HexCoordinates(placement.q, placement.r);
            if (card.IsRiverCard() || card.IsSettlementCard() || card.cardType == CardType.Building)
                blocked.Add(hex);
            else if (card.cardType == CardType.Terrain)
                nature.Add(hex);
        }
        nature.ExceptWith(blocked);
        if (nature.Count == 0)
            Debug.LogWarning($"[LumiWorld Visit] Snapshot của đảo đang thăm không có ô Nature nào ({VisitSession.Snapshot.placements.Count} thẻ). Không thả được chướng ngại.");
        return nature;
    }

    private void SetCameraDragging(bool on)
    {
        if (cameraController == null) cameraController = FindAnyObjectByType<HexCameraController>();
        if (cameraController != null) cameraController.SetCardDragging(on);
    }

    // =========================================================
    // CONFIG AND SENDING
    // =========================================================

    private IEnumerator LoadConfigAndBuildCards()
    {
        GameConfigDto config = null;
        ApiError error = null;
        yield return ApiClient.Get<GameConfigDto>("/api/v1/config", false,
            value => config = value, value => error = value);

        if (config != null)
        {
            feeCoins = Mathf.Max(0, config.obstacleFeeCoins);
            if (config.obstacleAllowedKinds != null) allowedKinds = config.obstacleAllowedKinds;
        }
        BuildCards();
        configLoaded = true;

        if (config == null)
            SetStatus(error != null && error.IsNetworkError
                ? "Could not load obstacle settings. Showing the default cards."
                : "Could not load obstacle settings: " + MarketSync.Describe(error), Tone.Error);
        else
            ShowReadyStatus();
    }

    private void SendObstacle(string kind, HexCoordinates target)
    {
        CurrencyWallet wallet = CurrencyWallet.Instance;
        if (wallet == null || !wallet.CanAfford(feeCoins))
        {
            SetStatus($"Not enough Coins. {DisplayName(kind)} costs {feeCoins} Coins.", Tone.Error);
            return;
        }
        if (!wallet.TrySpend(feeCoins, CoinReason.ObstacleSend))
        {
            SetStatus($"Could not spend {feeCoins} Coins for {DisplayName(kind)}.", Tone.Error);
            return;
        }

        // Check if the visited island has an ACTIVE Disaster Shield (visible at top-right of the island)
        var islandMgr = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
        string targetIslandId = islandMgr != null ? (islandMgr.IslandAt(target) ?? VisitSession.OwnerRegion) : VisitSession.OwnerRegion;
        if (VisitSession.Active &&
            LumiWorld.Shields.DisasterShieldState.TryConsumeVisitedOwnerActiveShield(
                VisitSession.OwnerId, targetIslandId, DisplayName(kind), out int remainingShields))
        {
            SetStatus($"Blocked! {VisitSession.OwnerName}'s Disaster Shield deflected {DisplayName(kind)} ({remainingShields} active left).", Tone.Error);
            return;
        }

        feePaid = true;
        pendingRequest = new ObstacleSendRequest { kind = kind, q = target.Q, r = target.R };
        pendingIdempotencyKey = System.Guid.NewGuid().ToString("N");
        pendingRetryCount = 0;
        SendPending();
    }

    private void SendPending()
    {
        if (pendingRequest == null || sending) return;
        ObstacleSendRequest request = pendingRequest;
        string name = DisplayName(request.kind);
        sending = true;
        RefreshInteractable();
        SetStatus($"Sending {name} to [{request.q}:{request.r}]...", Tone.Info);

        StartCoroutine(WorldShareService.SendObstacle(VisitSession.OwnerId, request.kind, request.q, request.r,
            pendingIdempotencyKey,
            response =>
            {
                ClearPending();
                SetStatus($"{name} sent to {VisitSession.OwnerName}'s island. It appears on their next login. " +
                          $"-{feeCoins} Coins", Tone.Success);
            },
            error =>
            {
                sending = false;
                if (error != null && error.IsNetworkError)
                {
                    if (pendingRetryCount < MaxAutomaticRetries)
                    {
                        pendingRetryCount++;
                        SetStatus($"Connection interrupted. Retrying ({pendingRetryCount}/{MaxAutomaticRetries})...", Tone.Info);
                        StartCoroutine(RetryPending());
                        return;
                    }
                    // Keep the request and key: the server may have accepted it, so another send
                    // could duplicate the obstacle or charge twice.
                    RefreshInteractable();
                    SetStatus("Could not confirm the result. The request is kept; please don't send another one.", Tone.Error);
                    return;
                }

                if (feePaid) CurrencyWallet.Instance?.Add(feeCoins, CoinReason.ObstacleRefund);
                ClearPending();
                SetStatus(MarketSync.Describe(error) + " Your Coins were refunded.", Tone.Error);
            }));
    }

    private IEnumerator RetryPending()
    {
        yield return new WaitForSecondsRealtime(1.25f);
        SendPending();
    }

    private void ClearPending()
    {
        sending = false;
        feePaid = false;
        pendingRequest = null;
        pendingIdempotencyKey = null;
        pendingRetryCount = 0;
        RefreshInteractable();
    }

    // =========================================================
    // HELPERS
    // =========================================================

    private void SetStatus(string message, Tone tone)
    {
        if (statusText == null) return;
        statusText.text = message;
        if (statusPill != null)
        {
            statusPill.color = tone switch
            {
                Tone.Success => new Color32(46, 104, 64, 225),
                Tone.Error => new Color32(150, 52, 42, 225),
                _ => new Color32(28, 36, 32, 205),
            };
        }
    }

    private static string DisplayName(string kind)
    {
        if (VisitObstacleCardView.TryParseKind(kind, out DisasterKind disasterKind))
            return DisasterCatalog.DisplayName(disasterKind);
        return string.IsNullOrWhiteSpace(kind) ? "Obstacle" : kind;
    }

    private static Color Accent(string kind)
    {
        return VisitObstacleCardView.TryParseKind(kind, out DisasterKind disasterKind)
            ? DisasterCatalog.AccentColor(disasterKind)
            : new Color(0.75f, 0.79f, 0.86f);
    }
}
