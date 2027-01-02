using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class CardDrag : MonoBehaviour,
    IBeginDragHandler,
    IDragHandler,
    IEndDragHandler,
    IPointerClickHandler
{
    [Header("Return Animation")]
    [SerializeField] private float returnDuration = 0.25f;

    [Header("Drag Scaling & Visibility")]
    [Tooltip("Tỉ lệ thu nhỏ khi kéo bài ra ngoài bản đồ (mặc định 0.38x để không che khuất map)")]
    [SerializeField] private float fieldDragScale = 0.38f;

    [Tooltip("Tỉ lệ thu nhỏ siêu gọn khi đang nhắm vào 1 ô lục giác (mặc định 0.28x)")]
    [SerializeField] private float tileHoverScale = 0.28f;

    [Tooltip("Độ trong suốt khi đang nhắm vào ô để nhìn xuyên thấu địa hình 3D (0.1 - 1.0)")]
    [Range(0.1f, 1f)]
    [SerializeField] private float tileHoverAlpha = 0.40f;

    [Tooltip("Độ trong suốt khi đang lơ lửng trên bản đồ")]
    [Range(0.1f, 1f)]
    [SerializeField] private float fieldDragAlpha = 0.75f;

    [Header("Drag Feel (Juice & Motion)")]
    [Tooltip("Độ nghiêng lá bài theo quán tính khi di chuột qua lại")]
    [SerializeField] private float tiltStrength = 0.8f;
    [SerializeField] private float maxTiltAngle = 18f;

    private RectTransform rectTransform;
    private RectTransform parentRect;
    private Canvas canvas;
    private CanvasGroup canvasGroup;

    private CardHandSlot handSlot;

    private int originalSiblingIndex;

    private Coroutine returnCoroutine;
    private HexCameraController cameraController;
    private HexSinglePlacementController singlePlacementController;
    private CardUI cardUI;
    private CardDeskController deskController;

    private float currentTilt = 0f;
    private float targetTilt = 0f;
    private Vector2 currentPointerPosition;

    // Độ lệch giữa con trỏ và tâm lá lúc bắt đầu kéo, đo theo ĐƠN VỊ CỦA LÁ (đã bỏ scale).
    // Vì card scale quanh tâm (pivot 0.5,0.5) và scale thay đổi khi kéo, nếu lưu offset
    // theo đơn vị tuyệt đối thì mỗi lần đổi scale lá sẽ trượt khỏi con trỏ -> cảm giác
    // "không nhất quán". Lưu theo tỉ lệ nội suy (localRatio) rồi nhân lại với scale hiện
    // tại mỗi frame để điểm nắm luôn nằm đúng dưới con trỏ.
    private Vector2 dragGrabOffset;

    // Đang kéo thẻ Raise / Lower: TerraformToolController lo ô được chọn thay cho HexSinglePlacementController.
    private bool draggingTerraform;

    // Important:
    // CardHover uses this to know whether
    // the card is currently being dragged.
    public bool IsDragging { get; private set; }
    public bool IsReturningToHand { get; private set; }

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        parentRect = rectTransform.parent as RectTransform;
        canvas = GetComponentInParent<Canvas>();
        canvasGroup = GetComponent<CanvasGroup>();
        handSlot = GetComponent<CardHandSlot>();
        cardUI = GetComponent<CardUI>();
        deskController = GetComponentInParent<CardDeskController>();
        cameraController = FindAnyObjectByType<HexCameraController>();
        singlePlacementController = FindAnyObjectByType<HexSinglePlacementController>();
    }

    private void Update()
    {
        if (!IsDragging) return;

        // 1. Xác định vị trí chuột bằng Input System (tương thích hoàn toàn với New Input System)
        Vector2 mousePos = currentPointerPosition;
        if (Mouse.current != null)
        {
            mousePos = Mouse.current.position.ReadValue();
        }

        bool isOverBoard = (mousePos.y > Screen.height * 0.20f);

        float targetScale = 1.0f;
        float targetAlpha = 0.95f;

        if (isOverBoard)
        {
            bool isOverTile = draggingTerraform
                ? TerraformToolController.IsDragHoveringValidTile
                : (singlePlacementController != null && singlePlacementController.IsHoveringValidTile);

            if (isOverTile)
            {
                // Khi đang nhắm trúng ô lục giác: thu nhỏ cực gọn + trong suốt cao để ngắm trọn ô 3D
                targetScale = tileHoverScale;
                targetAlpha = tileHoverAlpha;
            }
            else
            {
                // Khi đang lướt trên bản đồ
                targetScale = fieldDragScale;
                targetAlpha = fieldDragAlpha;
            }
        }
        else
        {
            // Khi kéo gần về vùng cầm bài dưới đáy màn hình
            targetScale = 1.0f;
            targetAlpha = 0.95f;
        }

        // 2. Nội suy mượt mà Kích thước (Scale)
        transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * targetScale, Time.deltaTime * 15f);

        // 3. Nội suy mượt mà Độ trong suốt (Alpha)
        if (canvasGroup != null)
        {
            canvasGroup.alpha = Mathf.Lerp(canvasGroup.alpha, targetAlpha, Time.deltaTime * 15f);
        }

        // 4. Nội suy mượt mà Góc nghiêng quán tính (Tilt)
        targetTilt = Mathf.Lerp(targetTilt, 0f, Time.deltaTime * 6f);
        currentTilt = Mathf.Lerp(currentTilt, targetTilt, Time.deltaTime * 15f);
        transform.localRotation = Quaternion.Euler(0f, 0f, currentTilt);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (IsDragging || cardUI == null || cardUI.CardData == null || !cardUI.CardData.IsTerraformTool())
        {
            return;
        }

        if (cardUI.IsLocked)
        {
            HexPlacementPreviewHUD.ShowFeedbackToast($"[!] Card is locked: {cardUI.CurrentLockReason}");
            return;
        }

        TerraformToolController.Instance.HandleCardClick(cardUI, eventData);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        // Clicking the bottom-left Day/Night phase flip button should never start a card drag.
        if (cardUI != null && eventData != null && cardUI.IsPhaseFlipButton(eventData.pointerPressRaycast.gameObject ?? eventData.pointerEnter))
        {
            return;
        }

        // 0. Kiểm tra trạng thái khóa (Escrow, Breeding, Account-bound)
        if (cardUI != null && cardUI.IsLocked)
        {
            HexPlacementPreviewHUD.ShowFeedbackToast($"Card locked: {cardUI.CurrentLockReason}");
            return;
        }

        draggingTerraform = false;
        if (cardUI != null && cardUI.CardData != null && cardUI.CardData.IsTerraformTool())
        {
            TerraformToolController terraform = TerraformToolController.Instance;
            if (terraform == null || !terraform.BeginCardDrag(cardUI)) return;
            draggingTerraform = true;
        }

        IsDragging = true;
        cardUI?.EndCardHover();
        IsReturningToHand = false;
        targetTilt = 0f;
        currentTilt = 0f;
        currentPointerPosition = eventData.position;

        // Ghi lại điểm "nắm" lá: khoảng cách từ con trỏ tới tâm lá tại thời điểm bắt đầu.
        // Chia cho scale lúc bắt đầu để quy về "đơn vị gốc" (scale 1). Nhờ vậy:
        //  - Lá không bị giật về tâm chuột (giữ đúng chỗ đã nắm).
        //  - Khi lá thu nhỏ/phóng to trong lúc kéo, OnDrag nhân lại với scale hiện tại
        //    để điểm nắm vẫn nằm đúng dưới con trỏ.
        float beginScale = Mathf.Max(0.0001f, transform.localScale.x);
        dragGrabOffset = (rectTransform.anchoredPosition - ScreenToCardParentPosition(eventData.position)) / beginScale;

        if (cameraController != null)
        {
            cameraController.SetCardDragging(true);
        }

        if (cardUI != null && cardUI.CardData != null && cardUI.CardData.cardType == CardType.Creature)
        {
            HabitatDiamondBadgeManager.Instance?.OnStartDraggingCreature(cardUI.CardData);
        }

        if (deskController == null)
        {
            deskController = FindAnyObjectByType<CardDeskController>();
        }

        if (singlePlacementController == null)
        {
            singlePlacementController = HexSinglePlacementController.Instance != null
                ? HexSinglePlacementController.Instance
                : FindAnyObjectByType<HexSinglePlacementController>();
        }

        if (!draggingTerraform && singlePlacementController != null && cardUI != null)
        {
            singlePlacementController.StartPreview(cardUI.ActivePlacementCardData);
        }

        if (returnCoroutine != null)
        {
            StopCoroutine(returnCoroutine);
            returnCoroutine = null;
        }

        // Hover moves a card to the last sibling. Restore its normal hand
        // order before remembering the index used to return from dragging.
        CardHover cardHover = GetComponent<CardHover>();
        if (cardHover != null)
        {
            cardHover.EndHoverForDrag();
        }

        originalSiblingIndex = transform.GetSiblingIndex();
        transform.SetAsLastSibling();

        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = false;
        }
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (canvas == null) return;

        currentPointerPosition = eventData.position;

        // Đặt lá theo vị trí TUYỆT ĐỐI của con trỏ + độ lệch đã nắm.
        // Nhân offset với scale hiện tại vì lá scale quanh tâm: khi thu nhỏ, điểm nắm
        // phải co lại theo để vẫn nằm đúng dưới con trỏ (nếu không lá sẽ trượt khỏi chuột).
        float scaleFactor = transform.localScale.x;
        rectTransform.anchoredPosition = ScreenToCardParentPosition(eventData.position) + dragGrabOffset * scaleFactor;

        // Cập nhật góc nghiêng theo vận tốc kéo chuột sang trái/phải
        float deltaX = eventData.delta.x;
        targetTilt = Mathf.Clamp(-deltaX * tiltStrength, -maxTiltAngle, maxTiltAngle);

        if (!draggingTerraform && singlePlacementController != null)
        {
            singlePlacementController.UpdatePreview(eventData.position);
        }
    }

    /// <summary>
    /// Đổi vị trí con trỏ (screen pixel) sang toạ độ anchoredPosition của LÁ BÀI.
    ///
    /// Phải dùng đúng parent RectTransform của lá (cardContainer) làm hệ quy chiếu,
    /// KHÔNG dùng RectTransform của Canvas: anchoredPosition của lá được đo so với
    /// pivot của parent, còn toạ độ tính từ Canvas sẽ lệch đúng bằng độ lệch của
    /// cardContainer so với tâm Canvas -> lá trôi khỏi con trỏ khi kéo.
    /// </summary>
    private Vector2 ScreenToCardParentPosition(Vector2 screenPosition)
    {
        RectTransform reference = parentRect != null ? parentRect : canvas?.transform as RectTransform;
        if (reference == null) return screenPosition;

        Camera cam = null;
        if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            cam = canvas.worldCamera;
        }

        Vector2 localPoint;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                reference,
                screenPosition,
                cam,
                out localPoint))
        {
            return localPoint;
        }

        return screenPosition / (canvas != null ? canvas.scaleFactor : 1f);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        IsDragging = false;
        targetTilt = 0f;
        currentTilt = 0f;

        if (cameraController != null)
        {
            cameraController.SetCardDragging(false);
        }

        HabitatDiamondBadgeManager.Instance?.OnStopDraggingCreature();

        // Raise / Lower: thả vào ô chỉ chọn ô; thẻ về tay, Apply mới tiêu hao stack.
        if (draggingTerraform)
        {
            draggingTerraform = false;
            TerraformToolController.Instance?.EndCardDrag(cardUI, eventData.position);
            if (canvasGroup != null) canvasGroup.blocksRaycasts = true;
            ReturnToHand();
            return;
        }

        bool placedSuccessfully = false;
        CardData draggedCard = cardUI != null ? cardUI.ActivePlacementCardData : null;

        // Island Guardian card (e.g., Tet 2026 GOAT): dropping anywhere onto the island deploys it soaring overhead!
        if (draggedCard != null && !string.IsNullOrEmpty(draggedCard.cardID) &&
            draggedCard.cardID.StartsWith("guardian.", System.StringComparison.OrdinalIgnoreCase))
        {
            if (canvasGroup != null) canvasGroup.blocksRaycasts = true;
            if (singlePlacementController != null) singlePlacementController.CancelPreview();
            if (eventData.position.y > Screen.height * 0.22f && LumiWorld.Guardians.IslandGuardianManager.Instance != null)
            {
                string activeIsland = LumiWorld.Guardians.IslandGuardianManager.GetCurrentIslandId();
                if (LumiWorld.Guardians.IslandGuardianManager.Instance.AssignGuardianToIsland(draggedCard.cardID, activeIsland))
                    GameAudioManager.Instance?.PlaySuccessReward();
            }
            ReturnToHand();
            return;
        }
        bool isPreviewing = singlePlacementController != null && singlePlacementController.IsPreviewing;
        bool lacksCoins = draggedCard != null && draggedCard.placementFee > 0 && !CurrencyWallet.Instance.CanAfford(draggedCard.placementFee);

        if (singlePlacementController != null && cardUI != null)
        {
            placedSuccessfully = singlePlacementController.TryConfirmPlacement(draggedCard, out _);
        }

        // Keep the dragged card out of the UI raycast until placement checks the drop target.
        // Otherwise its own Image would be mistaken for a panel blocking the map.
        if (canvasGroup != null) canvasGroup.blocksRaycasts = true;

        if (placedSuccessfully)
        {
            bool hasDedicatedPlacementSfx = draggedCard != null && (
                draggedCard.cardType == CardType.Creature ||
                draggedCard.cardType == CardType.Building ||
                draggedCard.IsSettlementCard() ||
                draggedCard.IsRiverCard() ||
                draggedCard.IsRainCard() ||
                draggedCard.IsWindSweep() ||
                draggedCard.IsThermalWarmth() ||
                draggedCard.IsRainbowSunbreak() ||
                draggedCard.IsSolumbraShift() ||
                draggedCard.IsDivineRevival() ||
                draggedCard.IsRestoreCard() ||
                draggedCard.IsTerraformTool() ||
                draggedCard.IsTileTransformCard());

            if (draggedCard != null && draggedCard.cardType == CardType.Terrain && !hasDedicatedPlacementSfx)
            {
                if (string.Equals(draggedCard.islandId, "frost", System.StringComparison.OrdinalIgnoreCase))
                    GameAudioManager.Instance?.PlayFrostBiomePlace();
                else if (string.Equals(draggedCard.islandId, "solumbra", System.StringComparison.OrdinalIgnoreCase) ||
                         LumiWorld.Acs.LumiWorldUITheme.IsSolumbraName(draggedCard.cardID) ||
                         LumiWorld.Acs.LumiWorldUITheme.IsSolumbraName(draggedCard.cardName))
                    GameAudioManager.Instance?.PlaySolumbraBiomePlace($"{draggedCard.cardID} {draggedCard.cardName}");
                else
                    GameAudioManager.Instance?.PlayPlace();
            }
            else if (!hasDedicatedPlacementSfx)
            {
                GameAudioManager.Instance?.PlayCard();
            }

            // Đặt thành công: khôi phục alpha/scale về bình thường trước khi rời tay.
            // Nếu chồng còn lá (slot được giữ lại), card phải trở về trạng thái rõ nét.
            RestoreVisualAfterPlacement();

            if (draggedCard != null && draggedCard.reusable)
            {
                ReturnToHand();
            }
            else if (deskController != null)
            {
                deskController.RemoveCard(gameObject);
            }
            else
            {
                Destroy(gameObject);
            }
        }
        else
        {
            ReturnToHand();

            // Nếu người chơi thả thẻ lúc đang rê trên bản đồ nhưng không đặt được:
            // Hiển thị Panel Thông Báo chuẩn của game (kèm nút OK) giải thích rõ lý do.
            if (isPreviewing && draggedCard != null)
            {
                if (lacksCoins)
                {
                    string cardTitle = CardShop.TranslateToEnglish(draggedCard.cardName, draggedCard.cardID);
                    GameDialogUI.ShowNotice(
                        $"Not enough Coins to pay placement fee!\nNeed {draggedCard.placementFee} Coins to place \"{cardTitle}\".",
                        title: "NOTICE");
                }
                else
                {
                    HexPlacementValidator val = singlePlacementController.GetComponent<HexPlacementValidator>();
                    string reason = val != null ? val.LastValidationError : string.Empty;
                    if (!string.IsNullOrEmpty(reason))
                    {
                        GameDialogUI.ShowNotice(
                            $"Invalid card placement!\n{reason}",
                            title: "NOTICE");
                    }
                }
            }
        }
    }

    /// <summary>
    /// Khôi phục alpha và scale của card về trạng thái bình thường sau khi đặt thành công.
    /// CardDrag.Update chỉ chạy khi IsDragging nên nếu không làm bước này,
    /// alpha sẽ kẹt ở giá trị mờ (tileHoverAlpha / fieldDragAlpha) khi slot còn lá.
    /// </summary>
    private void RestoreVisualAfterPlacement()
    {
        float bScale = GetComponent<CardHover>() != null ? GetComponent<CardHover>().BaseScale : 1f;
        transform.localScale = Vector3.one * bScale;
        transform.localRotation = Quaternion.identity;

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
        }
    }

    public void ReturnToHand()
    {
        if (handSlot == null) return;

        IsReturningToHand = true;
        Vector2 targetPosition = handSlot.TargetPosition;

        if (returnCoroutine != null)
        {
            StopCoroutine(returnCoroutine);
        }

        if (!gameObject.activeInHierarchy)
        {
            rectTransform.anchoredPosition = targetPosition;
            RestoreVisualAfterPlacement();
            transform.SetSiblingIndex(originalSiblingIndex);
            IsReturningToHand = false;
            returnCoroutine = null;
            GetComponent<CardHover>()?.SyncAfterReturn();
            return;
        }

        returnCoroutine = StartCoroutine(ReturnAnimation(targetPosition));
    }

    /// <summary>
    /// Cancels an uncommitted drag/placement immediately (e.g., when collapsing the P-03 Card Tray)
    /// without consuming the card or spending coins.
    /// </summary>
    public void CancelDragImmediately()
    {
        if (!IsDragging && !IsReturningToHand) return;

        IsDragging = false;
        IsReturningToHand = false;
        targetTilt = 0f;
        currentTilt = 0f;

        if (returnCoroutine != null)
        {
            StopCoroutine(returnCoroutine);
            returnCoroutine = null;
        }

        if (cameraController != null)
        {
            cameraController.SetCardDragging(false);
        }

        HabitatDiamondBadgeManager.Instance?.OnStopDraggingCreature();

        if (draggingTerraform)
        {
            draggingTerraform = false;
            TerraformToolController.Instance?.Deactivate();
        }
        else if (singlePlacementController != null)
        {
            singlePlacementController.CancelPreview();
        }

        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = true;
        }

        if (handSlot != null)
        {
            rectTransform.anchoredPosition = handSlot.TargetPosition;
        }

        RestoreVisualAfterPlacement();
        transform.SetSiblingIndex(originalSiblingIndex);
        GetComponent<CardHover>()?.SyncAfterReturn();
    }

    private IEnumerator ReturnAnimation(Vector2 targetPosition)
    {
        Vector2 startPosition = rectTransform.anchoredPosition;
        Vector3 startScale = transform.localScale;
        Quaternion startRotation = transform.localRotation;
        float bScale = GetComponent<CardHover>() != null ? GetComponent<CardHover>().BaseScale : 1f;
        Vector3 endScale = Vector3.one * bScale;

        // Alpha được hồi từ mức mờ lúc kéo -> 1.0. CardDrag là nguồn duy nhất ghi
        // canvasGroup.alpha trong giai đoạn này (CardAppear tự nhường quyền qua
        // IsDragOwned), nên alpha không bị animation khác đè ngược về trạng thái mờ.
        float startAlpha = canvasGroup != null ? canvasGroup.alpha : 1f;

        float elapsed = 0f;

        while (elapsed < returnDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / returnDuration;
            t = Mathf.SmoothStep(0f, 1f, t);

            rectTransform.anchoredPosition = Vector2.Lerp(startPosition, targetPosition, t);
            transform.localScale = Vector3.Lerp(startScale, endScale, t);
            transform.localRotation = Quaternion.Lerp(startRotation, Quaternion.identity, t);

            if (canvasGroup != null)
            {
                canvasGroup.alpha = Mathf.Lerp(startAlpha, 1f, t);
            }

            yield return null;
        }

        RestoreVisualAfterPlacement();

        transform.SetSiblingIndex(originalSiblingIndex);
        IsReturningToHand = false;
        returnCoroutine = null;

        // Thông báo cho CardHover biết card đã yên vị để nó đồng bộ lại target.
        CardHover cardHover = GetComponent<CardHover>();
        if (cardHover != null)
        {
            cardHover.SyncAfterReturn();
        }
    }
}
