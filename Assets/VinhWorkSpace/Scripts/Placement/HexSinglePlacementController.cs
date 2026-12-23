using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using LumiWorld.Acs;

/// <summary>
/// Tổng tài điều phối quá trình đặt một ô lục giác (Single Placement Coordinator).
/// Kết nối Raycaster, Validator và GhostVisual; xử lý sinh vật thể và tính điểm khi đặt thành công.
/// </summary>
public class HexSinglePlacementController : MonoBehaviour
{
    private static HexSinglePlacementController _instance;
    private static bool isApplicationQuitting = false;

    public static HexSinglePlacementController Instance
    {
        get
        {
            if (isApplicationQuitting) return null;
            if (_instance == null)
            {
                _instance = FindAnyObjectByType<HexSinglePlacementController>();
                if (_instance == null && !isApplicationQuitting)
                {
                    GameObject go = new GameObject("HexSinglePlacementController");
                    _instance = go.AddComponent<HexSinglePlacementController>();
                }
            }
            return _instance;
        }
        private set => _instance = value;
    }

    [Header("References")]
    [SerializeField] private HexWorldGenerator worldGenerator;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private Material ghostMaterial;
    [SerializeField] private LayerMask mapLayerMask = ~0;

    [Header("Preview Settings")]
    [Tooltip("Độ dịch lên theo trục Y để vỏ bọc trùm hẳn lên trên bề mặt đỉnh")]
    [SerializeField] private float previewHeightOffset = 0.04f;
    [Tooltip("Tỉ lệ phóng to của vỏ bọc Hologram")]
    [SerializeField] private Vector3 previewScale = new Vector3(1.03f, 1.05f, 1.03f);

    [Header("Indicator Colors")]
    [Tooltip("Màu xanh lá dạ quang bao trọn ô")]
    [SerializeField] private Color validColor = new Color(0.20f, 1.0f, 0.45f, 0.85f);
    [Tooltip("Màu đỏ cảnh báo khi trỏ ra ngoài ô")]
    [SerializeField] private Color invalidColor = new Color(0.95f, 0.20f, 0.20f, 0.70f);

    [Header("Biome Cluster Limit (Giới hạn quy mô Biome)")]
    [Tooltip("Bật/Tắt giới hạn số ô lục giác tối đa cho mỗi Cụm Biome")]
    [SerializeField] private bool enableBiomeSizeLimit = true;

    [Tooltip("Số ô lục giác tối đa cho phép trong một Cụm Biome (mặc định = 9). Nếu người chơi ghép thêm ô vượt quá số này sẽ bị chặn.")]
    [SerializeField] private int maxTilesPerBiome = 10;

    [Header("Modular Components")]
    [SerializeField] private HexPointerRaycaster raycaster;
    [SerializeField] private HexPlacementValidator validator;
    [SerializeField] private HexGhostVisual ghostVisual;

    private HexCoordinates currentHoverHex;
    private HexCoordinates previousHoverHex;
    private bool hasValidPreviousHex = false;
    private bool isHoveringValidTile = false;
    private bool isPreviewing = false;
    private CardData currentCardData;
    private GameObject currentActiveTileObj;
    private int triangleRainRotation = 0;
    private int lastPreviewTriangleRotation = -1;
    private float lastTriangleScrollTime = -10f;
    private readonly List<HexCoordinates> cachedTriangleValidTargets = new List<HexCoordinates>(3);
    private readonly List<(HexCoordinates hex, GameObject tileObj, bool valid)> cachedTriangleSlots = new List<(HexCoordinates, GameObject, bool)>(3);

    public bool IsPreviewing => isPreviewing;
    public bool IsHoveringValidTile => isHoveringValidTile;
    public bool IsPreviewingTriangleRain => isPreviewing && currentCardData != null && currentCardData.isTriangleRain;
    public HexCoordinates CurrentHoverHex => currentHoverHex;

    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
        }

        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        if (worldGenerator == null)
        {
            worldGenerator = FindAnyObjectByType<HexWorldGenerator>();
        }

        // Tự động tìm hoặc gắn các linh kiện thành phần nếu chưa có
        SetupModularComponents();

        // Cố gắng lấy GhostMaterial từ HexPlacementController cũ nếu chưa gán
        if (ghostMaterial == null)
        {
            var multiPlacement = FindAnyObjectByType<HexPlacementController>();
            if (multiPlacement != null)
            {
                var field = typeof(HexPlacementController).GetField("ghostMaterial",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (field != null)
                {
                    ghostMaterial = field.GetValue(multiPlacement) as Material;
                }
            }
        }

        SyncSettingsToSubComponents();
    }

    private void SetupModularComponents()
    {
        if (raycaster == null)
        {
            raycaster = GetComponent<HexPointerRaycaster>();
            if (raycaster == null) raycaster = gameObject.AddComponent<HexPointerRaycaster>();
        }

        if (validator == null)
        {
            validator = GetComponent<HexPlacementValidator>();
            if (validator == null) validator = gameObject.AddComponent<HexPlacementValidator>();
        }

        if (ghostVisual == null)
        {
            ghostVisual = GetComponent<HexGhostVisual>();
            if (ghostVisual == null) ghostVisual = gameObject.AddComponent<HexGhostVisual>();
        }
    }

    private void SyncSettingsToSubComponents()
    {
        if (raycaster != null)
        {
            raycaster.Initialize(mainCamera, mapLayerMask);
        }

        if (ghostVisual != null)
        {
            if (ghostMaterial != null) ghostVisual.GhostMaterial = ghostMaterial;
            ghostVisual.PreviewHeightOffset = previewHeightOffset;
            ghostVisual.PreviewScale = previewScale;
            ghostVisual.ValidColor = validColor;
            ghostVisual.InvalidColor = invalidColor;
        }

        if (validator != null)
        {
            validator.EnableBiomeSizeLimit = enableBiomeSizeLimit;
            validator.MaxTilesPerBiome = maxTilesPerBiome;
        }

        if (HexBiomeClusterConnector.Instance != null)
        {
            HexBiomeClusterConnector.Instance.EnableBiomeSizeLimit = enableBiomeSizeLimit;
            HexBiomeClusterConnector.Instance.MaxTilesPerCluster = maxTilesPerBiome;
        }
    }

    private void Update()
    {
        if (!isPreviewing) return;

        if (IsPreviewingTriangleRain)
        {
            int deltaRot = 0;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (kb != null)
            {
                if (kb.rKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame) deltaRot = 1;
                else if (kb.qKey.wasPressedThisFrame) deltaRot = -1;
            }
            if (deltaRot == 0 && mouse != null && Time.unscaledTime > lastTriangleScrollTime + 0.12f)
            {
                float sy = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(sy) > 0.01f)
                {
                    deltaRot = sy > 0 ? 1 : -1;
                    lastTriangleScrollTime = Time.unscaledTime;
                }
            }
            if (deltaRot != 0)
            {
                triangleRainRotation = (triangleRainRotation + deltaRot + 6) % 6;
                if (mouse != null) UpdatePreview(mouse.position.ReadValue());
            }
        }

        if (ghostVisual != null && ghostVisual.IsGhostActive)
        {
            ghostVisual.AnimatePulseVisuals(isHoveringValidTile);
        }
    }

    /// <summary>
    /// Bắt đầu hiển thị Ghost Preview khi người chơi kéo thẻ bài
    /// </summary>
    public void StartPreview(CardData cardData)
    {
        CancelPreview();

        if (worldGenerator == null) worldGenerator = FindAnyObjectByType<HexWorldGenerator>();
        if (mainCamera == null) mainCamera = Camera.main;

        SetupModularComponents();
        SyncSettingsToSubComponents();

        BreedingManager.SanitizeNonHybridCardIfCorrupted(cardData);
        if (BreedingManager.IsHybridCard(cardData) || (cardData != null && cardData.cardType == CardType.Creature))
        {
            BreedingManager.EnsureCardFullyConfigured(cardData);
        }
        currentCardData = cardData;
        isPreviewing = true;
        isHoveringValidTile = false;
        hasValidPreviousHex = false;
        triangleRainRotation = 0;
        lastPreviewTriangleRotation = -1;

        if (ghostVisual != null)
        {
            ghostVisual.BuildPreview(cardData, ghostMaterial);
        }

        // Bật chỉ dẫn định vị ô đã có thú / ô trống hợp lệ khi kéo thẻ Thú
        if (cardData != null && cardData.cardType == CardType.Creature)
        {
            HexCreatureTileGuide.Instance.ShowGuide(cardData, worldGenerator, validator);
        }
        else
        {
            HexCreatureTileGuide.Instance.HideGuide();
        }
    }

    /// <summary>
    /// Cập nhật vị trí và tính hợp lệ của Ghost theo vị trí con trỏ chuột trên màn hình
    /// </summary>
    public void UpdatePreview(Vector2 screenPosition)
    {
        if (!isPreviewing) return;
        if (mainCamera == null) mainCamera = Camera.main;

        if (raycaster == null || ghostVisual == null || validator == null)
        {
            SetupModularComponents();
            SyncSettingsToSubComponents();
        }

        if (mainCamera == null || raycaster == null) return;

        // Nếu chuột còn ở sát cạnh dưới màn hình (khu vực Hand/Deck)
        if (raycaster.IsOverHandArea(screenPosition))
        {
            if (HexPlacementPreviewHUD.Instance != null) HexPlacementPreviewHUD.Instance.HidePreview();
            if (ghostVisual != null) ghostVisual.SetActive(false);
            currentActiveTileObj = null;
            isHoveringValidTile = false;
            return;
        }

        if (raycaster.TryRaycastHex(screenPosition, mainCamera, out HexCoordinates targetHex, out _))
        {
            GameObject tileObj = null;
            bool isTileInMap = (worldGenerator != null &&
                                worldGenerator.MapTiles != null &&
                                worldGenerator.MapTiles.TryGetValue(targetHex, out tileObj));

            float surfaceY = raycaster.GetTileSurfaceY(tileObj);
            Vector3 baseTilePos = tileObj != null
                ? tileObj.transform.position
                : HexMetrics.HexToWorldPosition(targetHex, worldGenerator != null ? worldGenerator.SpawnOffsetY : HexMetrics.DefaultTileY);

            // Thẻ có phí đặt mà ví không đủ Coins thì ô cũng hiện đỏ như ô không hợp lệ
            int placementFee = currentCardData != null ? currentCardData.placementFee : 0;
            bool canAffordFee = placementFee <= 0 || CurrencyWallet.Instance.CanAfford(placementFee);
            string extraAffordError = string.Empty;
            if (canAffordFee && currentCardData != null && currentCardData.IsSettlementCard())
            {
                int targetLv = SettlementClusterManager.Instance != null
                    ? SettlementClusterManager.Instance.PredictProspectiveLevel(targetHex, currentCardData)
                    : 1;
                BuildingUpgradeRequirement req = BuildingRules.GetConstructionRequirement(
                    currentCardData.GetBuildingTypeId(), targetLv, currentCardData.GetBuildingMaxLevel());
                // Tính cả phí đặt thẻ: lúc đặt sẽ trừ Coins xây + phí đặt thẻ
                if (!BuildingRules.CanAffordRequirement(req, placementFee, out extraAffordError))
                {
                    canAffordFee = false;
                }
            }

            bool isTriangleRain = currentCardData != null && currentCardData.isTriangleRain;
            bool isDivineRevivalCluster = currentCardData != null && currentCardData.IsDivineRevival();
            bool isValid;
            if (isTriangleRain && validator != null)
            {
                isValid = validator.ValidateTriangleRain(targetHex, triangleRainRotation, worldGenerator, currentCardData, cachedTriangleValidTargets, cachedTriangleSlots) && canAffordFee;
            }
            else
            {
                isValid = isTileInMap && validator != null && validator.ValidatePlacement(targetHex, worldGenerator, currentCardData, out _) && canAffordFee;
                if (isDivineRevivalCluster && isTileInMap && tileObj != null)
                {
                    cachedTriangleSlots.Clear();
                    var revivalCluster = new List<(HexCoordinates hex, GameObject tile)>();
                    if (LumiWorld.Acs.DisasterRuntimeManager.TryGetActive(out var revMgr))
                        revMgr.CollectBiomeRevivalCluster(targetHex, tileObj, revivalCluster);
                    else
                        revivalCluster.Add((targetHex, tileObj));
                    for (int i = 0; i < revivalCluster.Count; i++)
                    {
                        cachedTriangleSlots.Add((revivalCluster[i].hex, revivalCluster[i].tile, isValid));
                    }
                }
            }
            bool hexChanged = !hasValidPreviousHex || targetHex != currentHoverHex || (isTriangleRain && lastPreviewTriangleRotation != triangleRainRotation);

            currentHoverHex = targetHex;
            isHoveringValidTile = isValid;
            hasValidPreviousHex = true;

            // Cập nhật phản hồi ô đang rê chuột trong Creature Guide
            HexCreatureTileGuide.Instance.UpdateHover(targetHex);

            // Cập nhật UI xem trước kết quả dự kiến (Preserve Placement Preview Box)
            int prospectiveSize = (currentCardData != null && validator != null && currentCardData.cardType == CardType.Terrain)
                ? validator.CalculateProspectiveClusterSize(targetHex, currentCardData, worldGenerator)
                : 1;

            if (HexPlacementPreviewHUD.Instance != null)
            {
                string previewErr = !string.IsNullOrEmpty(extraAffordError)
                    ? extraAffordError
                    : (validator != null ? validator.LastValidationError : string.Empty);
                string harmonyWarning = null;
                if (isValid && currentCardData != null && currentCardData.cardType == CardType.Creature &&
                    HabitatRuntimeManager.TryGetActive(out var habitats))
                {
                    EcologicalHarmonyRules.WouldPlacementCauseDiscord(habitats.FindHabitatByHex(targetHex),
                        currentCardData, habitats.Catalog, out harmonyWarning);
                }
                HexPlacementPreviewHUD.Instance.UpdatePlacementPreview(
                    currentCardData,
                    targetHex,
                    isValid,
                    previewErr,
                    prospectiveSize,
                    placementFee,
                    canAffordFee,
                    harmonyWarning);
            }

            if (ghostVisual != null)
            {
                ghostVisual.SetActive(true);
                ghostVisual.SetPlacementFee(placementFee, canAffordFee);
                ghostVisual.SetPositionAndOffset(baseTilePos, surfaceY, currentCardData);

                if (isTriangleRain)
                {
                    if (hexChanged)
                    {
                        currentActiveTileObj = tileObj;
                        lastPreviewTriangleRotation = triangleRainRotation;
                        ghostVisual.SyncTriangleHologramShells(cachedTriangleSlots, canAffordFee);
                    }
                    else
                    {
                        ghostVisual.AnimatePulseVisuals(isValid);
                    }
                }
                else if (isDivineRevivalCluster && cachedTriangleSlots.Count > 1)
                {
                    if (hexChanged)
                    {
                        currentActiveTileObj = tileObj;
                        ghostVisual.SyncTriangleHologramShells(cachedTriangleSlots, isValid && canAffordFee);
                    }
                    else
                    {
                        ghostVisual.AnimatePulseVisuals(isValid);
                    }
                }
                else if (hexChanged)
                {
                    currentActiveTileObj = tileObj;
                    ghostVisual.OnHexSelectionChanged(tileObj, isValid);
                }
                else
                {
                    ghostVisual.AnimatePulseVisuals(isValid);
                }
            }

            if (BiomeBuffVisualManager.Instance != null)
            {
                BiomeBuffVisualManager.Instance.UpdateHoverPreview(currentCardData, targetHex, isValid, worldGenerator);
            }

            if (hexChanged && isValid && currentCardData != null && currentCardData.IsSettlementCard())
            {
                NudgeCreaturesFromHoverHex(targetHex, tileObj);
            }
        }
        else
        {
            if (HexPlacementPreviewHUD.Instance != null) HexPlacementPreviewHUD.Instance.HidePreview();
            if (BiomeBuffVisualManager.Instance != null) BiomeBuffVisualManager.Instance.HideHoverPreview();
            isHoveringValidTile = false;
            currentActiveTileObj = null;
            if (ghostVisual != null) ghostVisual.SetActive(false);
        }
    }

    /// <summary>
    /// Xác nhận đặt vật thể của lá bài lên ô lục giác đang trỏ tới
    /// </summary>
    public bool TryConfirmPlacement(CardData cardData, out HexCoordinates placedHex)
    {
        placedHex = currentHoverHex;

        // Đảo đang xem của người khác: không đặt thẻ, không thu phí
        if (WorldLaunch.IsVisit) return false;

        var pointer = UnityEngine.InputSystem.Pointer.current;
        if (EconomyHUD.IsWindowOpen || (pointer != null && EconomyHUD.IsPointerOverInteractiveUI(pointer.position.ReadValue())))
        { CancelPreview(); return false; }

        if (!isPreviewing || !isHoveringValidTile || worldGenerator == null || validator == null)
        {
            CancelPreview();
            return false;
        }

        BreedingManager.SanitizeNonHybridCardIfCorrupted(cardData);
        if (BreedingManager.IsHybridCard(cardData) || (cardData != null && cardData.cardType == CardType.Creature))
        {
            BreedingManager.EnsureCardFullyConfigured(cardData);
        }

        bool isTriangle = cardData != null && cardData.isTriangleRain;
        GameObject targetTileObj = null;
        if (isTriangle)
        {
            if (!validator.ValidateTriangleRain(currentHoverHex, triangleRainRotation, worldGenerator, cardData, cachedTriangleValidTargets, cachedTriangleSlots))
            {
                if (!string.IsNullOrEmpty(validator.LastValidationError))
                {
                    Debug.LogWarning($"<color=#F59E0B>⚠️ [LumiWorld Placement] {validator.LastValidationError}</color>");
                    HexPlacementPreviewHUD.ShowFeedbackToast(validator.LastValidationError);
                }
                CancelPreview();
                return false;
            }
        }
        else if (!validator.ValidatePlacement(currentHoverHex, worldGenerator, cardData, out targetTileObj))
        {
            if (!string.IsNullOrEmpty(validator.LastValidationError))
            {
                Debug.LogWarning($"<color=#F59E0B>⚠️ [LumiWorld Placement] {validator.LastValidationError}</color>");
                HexPlacementPreviewHUD.ShowFeedbackToast(validator.LastValidationError);
            }
            CancelPreview();
            return false;
        }

        // Thiếu Coins trả phí đặt thẻ hoặc thiếu nguyên liệu xây Building: không đặt, CardDrag đưa lá bài về tay
        int placementFee = cardData != null ? cardData.placementFee : 0;
        if (placementFee > 0 && !CurrencyWallet.Instance.CanAfford(placementFee))
        {
            Debug.LogWarning($"<color=#F59E0B>⚠️ [LumiWorld Placement] Not enough Coins to place {cardData.cardName}: need {placementFee}, currently have {CurrencyWallet.Instance.Balance}.</color>");
            HexPlacementPreviewHUD.ShowFeedbackToast($"Not enough Coins! You need {placementFee} Coins to place this card.");
            CancelPreview();
            return false;
        }

        BuildingUpgradeRequirement settlementBuildReq = null;
        if (cardData != null && cardData.IsSettlementCard())
        {
            int targetLv = SettlementClusterManager.Instance != null
                ? SettlementClusterManager.Instance.PredictProspectiveLevel(currentHoverHex, cardData)
                : 1;
            settlementBuildReq = BuildingRules.GetConstructionRequirement(
                cardData.GetBuildingTypeId(), targetLv, cardData.GetBuildingMaxLevel());
            if (!BuildingRules.CanAffordRequirement(settlementBuildReq, placementFee, out string resourceError))
            {
                HexPlacementPreviewHUD.ShowFeedbackToast(resourceError);
                CancelPreview();
                return false;
            }
        }

        if (cardData != null && cardData.IsWindSweep())
        {
            bool swept = LumiWorld.Acs.DisasterRuntimeManager.TryGetActive(out var windManager) &&
                windManager.TrySweep(currentHoverHex, targetTileObj, placementFee);
            if (swept) GameAudioManager.Instance?.PlayWindSweep();
            CancelPreview();
            return swept;
        }

        if (cardData != null && cardData.IsThermalWarmth())
        {
            bool warmed = LumiWorld.Acs.DisasterRuntimeManager.TryGetActive(out var thermalManager) &&
                thermalManager.TryUseThermalWarmth(currentHoverHex, targetTileObj, placementFee);
            if (warmed) GameAudioManager.Instance?.PlayThermalWarmth();
            CancelPreview();
            return warmed;
        }

        if (cardData != null && cardData.IsRainbowSunbreak())
        {
            bool cleared = LumiWorld.Acs.DisasterRuntimeManager.TryGetActive(out var sunbreakManager) &&
                sunbreakManager.TryUseRainbowSunbreak(currentHoverHex, targetTileObj, placementFee);
            if (cleared) GameAudioManager.Instance?.PlayRainbowSunbreak();
            CancelPreview();
            return cleared;
        }

        if (cardData != null && cardData.IsSolumbraShift())
        {
            bool shifted = LumiWorld.Acs.DisasterRuntimeManager.TryGetActive(out var shiftManager) &&
                shiftManager.TryUseSolumbraShift(currentHoverHex, targetTileObj, placementFee);
            if (shifted) GameAudioManager.Instance?.PlaySolumbraShift();
            CancelPreview();
            return shifted;
        }

        if (cardData != null && cardData.IsDivineRevival())
        {
            bool revived = LumiWorld.Acs.DisasterRuntimeManager.TryGetActive(out var revivalManager) &&
                revivalManager.TryReviveTile(currentHoverHex, targetTileObj, placementFee);
            if (revived) GameAudioManager.Instance?.PlayDivineRevival();
            CancelPreview();
            return revived;
        }

        if (isTriangle)
        {
            return ConfirmTriangleRainPlacement(cardData, placementFee);
        }

        // Thẻ khôi phục: trả ô về địa hình gốc và đưa các card đang chiếm ô về tay.
        // Phải chạy trước các nhánh River / Transform / Habitat bên dưới.
        if (cardData != null && cardData.IsRestoreCard())
        {
            bool restored = ConfirmRestorePlacement(cardData, targetTileObj, placementFee);
            if (restored) GameAudioManager.Instance?.PlayCardReturn();
            return restored;
        }

        if (cardData != null && cardData.elevationChange != 0)
        {
            bool changed = LumiWorld.Acs.Islands.IslandPlacementRules.TryTerraform(cardData, currentHoverHex, worldGenerator);
            if (changed) GameAudioManager.Instance?.PlayTerraform(cardData.elevationChange);
            CancelPreview();
            return changed;
        }
        LumiWorld.Acs.HabitatRuntimeManager.PrepareForWorldChange();
        currentActiveTileObj = null;

        float surfaceY = raycaster != null ? raycaster.GetTileSurfaceY(targetTileObj) : HexMetrics.TileHeight;
        Vector3 spawnWorldPos = HexMetrics.HexToWorldPosition(currentHoverHex, surfaceY);

        if (cardData != null)
        {
            spawnWorldPos += cardData.placementOffset;
        }

        PlacedCard placedCardInstance = null;

        // Sinh vật phẩm / hệ sinh thái Props hoặc biến đổi địa hình
        if (cardData != null)
        {
            // Kiểm tra xem có phải thẻ Mưa (Rain Card) hay không
            bool isRainCard = cardData.IsRainCard();
            if (isRainCard)
            {
                var disasterState = targetTileObj.GetComponent<LumiWorld.Acs.TileDisasterState>();
                if (disasterState != null &&
                    LumiWorld.Acs.DisasterRuntimeManager.HasActiveSunbreakCurableDisaster(disasterState) &&
                    !disasterState.isBurned &&
                    !disasterState.Has(LumiWorld.Acs.DisasterKind.ForestFire) &&
                    !disasterState.Has(LumiWorld.Acs.DisasterKind.Drought))
                {
                    CancelPreview();
                    return false;
                }

                bool hasDisasterOrBurned = disasterState != null && (disasterState.HasAnyDisaster || disasterState.isBurned || disasterState.IsArid);
                bool hasPendingFire = LumiWorld.Acs.DisasterRuntimeManager.TryGetActive(out var activeDisasterManager) &&
                                      activeDisasterManager.IsTilePendingFire(targetTileObj);

                // ƯU TIÊN KIỂM TRA: Nếu ô có Disaster hoặc đang bị cháy rụi (isBurned) -> Dập lửa/chữa thiên tai bằng ApplyRain
                if (hasDisasterOrBurned || hasPendingFire)
                {
                    bool applied = false;
                    if (LumiWorld.Acs.DisasterRuntimeManager.Instance != null)
                    {
                        applied = LumiWorld.Acs.DisasterRuntimeManager.Instance.ApplyRain(targetTileObj, LumiWorld.Acs.DisasterRainStrength.Light);
                    }
                    else if (disasterState != null)
                    {
                        disasterState.isBurned = false;
                        disasterState.ClearAll();
                        disasterState.RefreshVisual();
                        applied = true;
                    }

                    if (applied)
                    {
                        PlayCardUseEffect(cardData, spawnWorldPos);

                        if (LumiWorld.Acs.DisasterRuntimeManager.TryGetActive(out var rainManager))
                        {
                            rainManager.RegisterRainCardUse(currentHoverHex);
                            rainManager.NotifyRainCardCast(
                                LumiWorld.Acs.DisasterRainStrength.Light,
                                new[] { targetTileObj },
                                curedDisaster: true);
                        }

                        Debug.Log($"<color=#38BDF8>[LumiWorld Rain] Thẻ Mưa đã dập lửa / phục hồi ô {currentHoverHex} thành công!</color>");

                        if (placementFee > 0)
                        {
                            CurrencyWallet.Instance.TrySpend(placementFee, CoinReason.PlacementFee);
                        }

                        if (ScoreCalculator.Instance != null)
                        {
                            ScoreCalculator.Instance.RecalculateScore();
                        }

                        LumiWorld.Acs.HabitatRuntimeManager.NotifyWorldChanged();
                        if (LumiWorld.Acs.HabitatRuntimeManager.TryGetActive(out var rainHabitatManager))
                            rainHabitatManager.RefreshNow();

                        WorldSaveSystem.MarkDirty();
                        CancelPreview();
                        return true; // Tiêu hao 1 thẻ Rain và DỪNG LẠI, KHÔNG TransformTile!
                    }

                    if (disasterState != null && (disasterState.IsArid || disasterState.Has(LumiWorld.Acs.DisasterKind.Obstacle) ||
                        disasterState.Has(LumiWorld.Acs.DisasterKind.Sandstorm) ||
                        disasterState.Has(LumiWorld.Acs.DisasterKind.Heatwave) ||
                        disasterState.Has(LumiWorld.Acs.DisasterKind.VolcanicEruption)))
                    {
                        HexPlacementPreviewHUD.ShowFeedbackToast(disasterState.HasAnyDisaster
                            ? "Requires Pouring Rain (Wet Island) to stop this disaster."
                            : "Use Pouring Rain to reclaim this tile.");
                        CancelPreview();
                        return false;
                    }
                }
            }

            // TRƯỜNG HỢP 0: THẺ SÔNG SUỐI (RIVER CARD)
            if (cardData.prefabToPlace == null && cardData.cardType == CardType.Creature)
            {
                BreedingManager.EnsureCardFullyConfigured(cardData);
            }

            if (cardData.IsRiverCard())
            {
                if (RiverNetworkManager.Instance != null)
                {
                    placedCardInstance = RiverNetworkManager.Instance.PlaceRiver(currentHoverHex, targetTileObj, cardData, spawnWorldPos);
                }
                PlayCardUseEffect(cardData, spawnWorldPos);
            }
            // TRƯỜNG HỢP 0.5: THẺ KHU DÂN CƯ / LÀNG MẠC (SETTLEMENT CARD)
            else if (cardData.IsSettlementCard())
            {
                if (settlementBuildReq != null && !BuildingRules.TryPayRequirement(settlementBuildReq, 0, out string payError))
                {
                    HexPlacementPreviewHUD.ShowFeedbackToast(payError);
                    CancelPreview();
                    return false;
                }
                RelocateCreaturesFromSettlementHex(currentHoverHex, targetTileObj);
                if (SettlementClusterManager.Instance != null)
                {
                    placedCardInstance = SettlementClusterManager.Instance.PlaceSettlement(currentHoverHex, targetTileObj, cardData, spawnWorldPos, isRestoring: false);
                }
                PlayCardUseEffect(cardData, spawnWorldPos);
            }
            // TRƯỜNG HỢP 1: THẺ BIẾN ĐỔI ĐỊA HÌNH (SPECIAL CARD NHƯ RAIN TRÊN ĐẤT KHÔ ARID)
            else if (cardData.IsTileTransformCard())
            {
                placedCardInstance = TransformTile(targetTileObj, currentHoverHex, cardData);
                if (placedCardInstance != null)
                {
                    PlayCardUseEffect(cardData, spawnWorldPos);
                }
            }
            // TRƯỜNG HỢP 2: THẺ SINH THÁI TỔ HỢP PROPS (HABITAT PROPS NHƯ FOREST, MOUNTAIN...)
            else if (cardData.HasHabitatProps())
            {
                HexHabitatSpawner.Instance.SpawnHabitat(cardData, targetTileObj.transform, spawnWorldPos);

                GameObject cardRecord = new GameObject($"PlacedCard_{cardData.cardName}");
                cardRecord.transform.SetParent(targetTileObj.transform, false);
                placedCardInstance = cardRecord.AddComponent<PlacedCard>();
                placedCardInstance.cardData = cardData;
                placedCardInstance.placedHex = currentHoverHex;

                HexTileInfo tileInfo = targetTileObj.GetComponent<HexTileInfo>();
                if (tileInfo != null && cardData.occupiesTile)
                {
                    tileInfo.isOccupied = true;
                }
            }
            // TRƯỜNG HỢP 3: THẺ ĐẶT MÔ HÌNH ĐƠN LẺ
            else if (cardData.prefabToPlace != null)
            {
                GameObject placedObject = Instantiate(cardData.prefabToPlace, spawnWorldPos, Quaternion.identity, targetTileObj.transform);
                placedObject.name = $"{cardData.cardName}_{currentHoverHex.Q}_{currentHoverHex.R}";
                AnimalMovementAI.EnsureValidCreatureMaterials(placedObject);

                placedCardInstance = placedObject.GetComponent<PlacedCard>();
                if (placedCardInstance == null)
                {
                    placedCardInstance = placedObject.AddComponent<PlacedCard>();
                }
                placedCardInstance.cardData = cardData;
                placedCardInstance.placedHex = currentHoverHex;

                HexTileInfo tileInfo = targetTileObj.GetComponent<HexTileInfo>();
                if (tileInfo != null && cardData.occupiesTile)
                {
                    tileInfo.isOccupied = true;
                }

                // Khởi tạo thông số cá thể cho động vật (Rank 1★-5★, Trait, Tốc độ, Tài nguyên)
                if (cardData.cardType == CardType.Creature || cardData.animalSpeciesData != null)
                {
                    if (placedObject.GetComponent<AnimalMovementAI>() == null)
                    {
                        var rends = placedObject.GetComponentsInChildren<Renderer>(true);
                        if (rends != null && rends.Length > 0)
                        {
                            Bounds b = rends[0].bounds;
                            for (int ri = 1; ri < rends.Length; ri++) b.Encapsulate(rends[ri].bounds);
                            float maxD = Mathf.Max(b.size.x, b.size.y, b.size.z);
                            if (maxD > 0.85f) placedObject.transform.localScale *= (0.65f / maxD);
                        }
                        var moveAI = placedObject.AddComponent<AnimalMovementAI>(); moveAI.SetYOffset(0f, true); if (placedObject.GetComponent<FarmAnimalAI>() == null) placedObject.AddComponent<FarmAnimalAI>();
                        moveAI.SetYOffset(0f, true);
                        
                        
                        
                        if (placedObject.GetComponent<AnimalVisualEnhancer>() == null) placedObject.AddComponent<AnimalVisualEnhancer>();
                        var anim = placedObject.GetComponentInChildren<Animation>(true);
                        if (anim != null)
                        {
                            anim.cullingType = AnimationCullingType.BasedOnRenderers;
                            anim.wrapMode = WrapMode.Loop;
                            if (anim.clip == null)
                            {
                                foreach (AnimationState state in anim)
                                {
                                    if (state != null && state.clip != null)
                                    {
                                        anim.clip = state.clip;
                                        break;
                                    }
                                }
                            }
                            if (anim.clip != null) anim.Play(anim.clip.name);
                            else anim.Play();
                        }
                        else
                        {
                            var animator = placedObject.GetComponentInChildren<Animator>(true);
                            if (animator != null)
                            {
                                animator.enabled = true;
                                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                            }
                        }
                    }
                }
                if (cardData.cardType == CardType.Creature || cardData.animalSpeciesData != null)
                {
                    AnimalIndividual individual = placedObject.GetComponent<AnimalIndividual>();
                    if (individual == null && cardData.animalSpeciesData != null)
                    {
                        individual = placedObject.AddComponent<AnimalIndividual>();
                    }
                    if (individual != null && cardData.animalSpeciesData != null)
                    {
                        individual.Initialize(cardData.animalSpeciesData, targetTileObj);
                    }
                }

                StartCoroutine(AnimatePopIn(placedObject.transform));
            }
            else
            {
                GameObject cardRecord = new GameObject($"PlacedCard_{cardData.cardName}");
                cardRecord.transform.SetParent(targetTileObj.transform, false);
                placedCardInstance = cardRecord.AddComponent<PlacedCard>();
                placedCardInstance.cardData = cardData;
                placedCardInstance.placedHex = currentHoverHex;

                HexTileInfo tileInfo = targetTileObj.GetComponent<HexTileInfo>();
                if (tileInfo != null && cardData.occupiesTile)
                {
                    tileInfo.isOccupied = true;
                }
            }

            if (LumiWorld.Acs.HabitatRuntimeManager.TryGetActive(out _))
                LumiWorld.Acs.HabitatPlacementIdentity.BindPlacedCard(placedCardInstance);

            // Lá thú này từng được đưa về bộ bài: dựng lại đúng con cũ (rank, sao, trait, tên, độ no, thức ăn)
            // trước khi habitat làm mới ở bước 4 bên dưới.
            if (cardData.cardType == CardType.Creature)
                CreatureRecall.ApplyStoredIndividual(placedCardInstance, targetTileObj);

            // 1. Phân bổ Cụm Biome & Kết nối các khối trong cụm (Preserve-style seamless cluster connection)
            if (HexBiomeClusterConnector.Instance != null && placedCardInstance != null)
            {
                if (!cardData.IsRiverCard() && !cardData.IsSettlementCard())
                {
                    HexBiomeClusterConnector.Instance.ConnectCluster(placedCardInstance);
                }
                else
                {
                    // Khi đặt thẻ River: luôn tạo mối nối SeamBridge với các ô xung quanh (không sinh props trên dòng suối)
                    HexBiomeClusterConnector.Instance.ConnectAllNearby(currentHoverHex);
                }
            }

            // 1.5 Kích hoạt phản ứng điểm bến nước / ven suối nếu đặt gần suối
            if (RiverNetworkManager.Instance != null && !cardData.IsRiverCard())
            {
                RiverNetworkManager.Instance.OnNeighborCardPlaced(currentHoverHex, cardData);
            }

            if (BiomeBuffVisualManager.Instance != null)
            {
                BiomeBuffVisualManager.Instance.HideHoverPreview();
                BiomeBuffVisualManager.Instance.RefreshAllBuffs(worldGenerator);
            }

            // 2. Tính toán lại điểm số
            if (ScoreCalculator.Instance != null)
            {
                ScoreCalculator.Instance.RecalculateScore();
            }

            // 3. Hiệu ứng cộng điểm "+X" (Preserve style) - River đã tự hiện popup burst score
            if (!cardData.IsRiverCard())
            {
                ShowPlacementScorePopup(placedCardInstance);
            }

            // 4. Cập nhật hệ thống Habitat theo dõi sản xuất
            LumiWorld.Acs.HabitatRuntimeManager.NotifyWorldChanged();
            if (LumiWorld.Acs.HabitatRuntimeManager.TryGetActive(out var currentHabitatManager))
            {
                currentHabitatManager.RefreshNow();
                if (cardData.cardType == CardType.Creature)
                {
                    var placedHabitat = currentHabitatManager.FindHabitatByHex(currentHoverHex);
                    if (placedHabitat != null)
                    {
                        if (EcologicalHarmonyRules.WouldPlacementCauseDiscord(placedHabitat, cardData,
                            currentHabitatManager.Catalog, out _))
                        {
                            HexPlacementPreviewHUD.ShowFeedbackToast("Ecological Discord! Production paused until Passive & Aggressive creatures are separated.");
                        }
                        LumiWorld.Acs.LegendSummonAuraVfx.TryPlaySummonForPlacedCard(cardData, spawnWorldPos, placedHabitat.habitatId);
                        if (LumiWorld.Acs.HybridAuraResolver.TryGetActive(out var auraResolver))
                        {
                            var summary = auraResolver.GetBiomeSummary(placedHabitat.habitatId);
                            if (summary?.ResidentEffect != null)
                            {
                                var eff = summary.ResidentEffect;
                                Debug.Log(eff.IsEffectActive
                                    ? $"<color=#FACC15>✦ [LumiWorld Hybrid] {eff.DisplayName} ({eff.Tier}) activated {eff.EffectTitle} in {placedHabitat.affinity}!</color>"
                                    : $"<color=#F59E0B>⚠ [LumiWorld Hybrid] {eff.DisplayName} placed in {placedHabitat.affinity}; move to {eff.PrimaryAffinity} to activate {eff.EffectTitle}.</color>");
                            }
                        }
                    }
                }
            }

            if (cardData.cardType == CardType.Creature && placedCardInstance != null)
            {
                GameAudioManager.Instance?.PlayCreaturePlace(cardData.cardID, cardData.cardName);
            }
            else if (cardData.IsRiverCard())
            {
                GameAudioManager.Instance?.PlayRiverPlace();
            }
            else if (cardData.IsSettlementCard() || cardData.cardType == CardType.Building)
            {
                GameAudioManager.Instance?.PlayBuildingPlace();
            }

            // Đặt thành công: trừ phí đặt thẻ (đã kiểm tra đủ Coins ở trên)
            if (placementFee > 0)
            {
                CurrencyWallet.Instance.TrySpend(placementFee, CoinReason.PlacementFee);
            }

            // Rain được tính khi dùng thành công trên đất, kể cả khi không có disaster để chữa.
            if (isRainCard)
            {
                GameAudioManager.Instance?.PlayRainShower();
                if (LumiWorld.Acs.DisasterRuntimeManager.TryGetActive(out var rainCardManager))
                {
                    rainCardManager.RegisterRainCardUse(currentHoverHex);
                    rainCardManager.NotifyRainTileImpact(currentHoverHex, LumiWorld.Acs.DisasterRainStrength.Light);
                    GameObject currentTile = null;
                    if (worldGenerator != null) worldGenerator.MapTiles.TryGetValue(currentHoverHex, out currentTile);
                    if (currentTile == null) currentTile = targetTileObj;
                    if (currentTile != null)
                    {
                        rainCardManager.NotifyRainCardCast(
                            LumiWorld.Acs.DisasterRainStrength.Light,
                            new[] { currentTile },
                            curedDisaster: false);
                    }
                }
            }
        }

        WorldSaveSystem.RegisterPlacement(placedCardInstance);
        CancelPreview();
        return true;
    }

    /// <summary>
    /// Ô được tưới Rain trong các bản game cũ có thể không lưu ô đất gốc, hoặc lúc nạp save bị ghi nhầm
    /// "ô gốc" bằng chính ô đất xanh (Lush) hiện tại. Khi đó thẻ Return báo không có gì để khôi phục.
    /// Hàm này suy ra lại ô đất khô ban đầu: trước hết theo luật biến đổi của thẻ Rain còn nằm trên ô,
    /// sau đó theo cặp dryTiles / lushTiles trong IslandCatalog. Trả về true nếu ô có trạng thái gốc dùng được.
    /// </summary>
    public static bool RepairOriginalTileState(GameObject tile)
    {
        HexTileInfo info = tile != null ? tile.GetComponent<HexTileInfo>() : null;
        if (info == null) return false;

        bool hasUsableOriginal = info.hasOriginalTileState && info.originalSourcePrefab != null;
        bool looksLush = info.hasLushEnvironment ||
                         (info.sourcePrefab != null && info.sourcePrefab.name.IndexOf("Lush", System.StringComparison.OrdinalIgnoreCase) >= 0);
        bool originalIsCurrentLush = hasUsableOriginal && info.originalSourcePrefab == info.sourcePrefab && looksLush;
        if (hasUsableOriginal && !originalIsCurrentLush) return true;

        GameObject dryPrefab = null;
        foreach (PlacedCard placed in tile.GetComponentsInChildren<PlacedCard>(true))
        {
            if (placed != null && placed.cardData != null &&
                placed.cardData.TryGetOriginalTilePrefab(tile, out GameObject inferred) && inferred != null)
            {
                dryPrefab = inferred;
                break;
            }
        }
        if (dryPrefab == null && looksLush) dryPrefab = FindDryPrefabForLushTile(info.sourcePrefab);

        if (dryPrefab == null || dryPrefab == info.sourcePrefab) return hasUsableOriginal;
        info.CaptureOriginalState(dryPrefab, info.ElevationLevel, info.ElevationLevel, false);
        return true;
    }

    private static GameObject FindDryPrefabForLushTile(GameObject lushPrefab)
    {
        if (lushPrefab == null) return null;
        var catalog = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance != null
            ? LumiWorld.Acs.Islands.IslandRuntimeManager.Instance.Catalog
            : null;
        if (catalog == null || catalog.islands == null) return null;

        string lushName = lushPrefab.name.Replace("(Clone)", "").Trim();
        foreach (var island in catalog.islands)
        {
            if (island == null || island.dryTiles == null || island.lushTiles == null) continue;
            int pairs = Mathf.Min(island.dryTiles.Length, island.lushTiles.Length);
            for (int i = 0; i < pairs; i++)
            {
                GameObject lush = island.lushTiles[i];
                if (lush == null || island.dryTiles[i] == null) continue;
                if (lush == lushPrefab || string.Equals(lush.name, lushName, System.StringComparison.OrdinalIgnoreCase))
                    return island.dryTiles[i];
            }
        }
        return null;
    }

    private bool ConfirmRestorePlacement(CardData restoreCard, GameObject oldTile, int placementFee)
    {
        HexTileInfo oldInfo = oldTile != null ? oldTile.GetComponent<HexTileInfo>() : null;
        if (restoreCard == null || oldTile == null || oldInfo == null || worldGenerator == null)
        {
            CancelPreview();
            return false;
        }
        if (HasDisasterForRestore(oldTile))
        {
            HexPlacementPreviewHUD.ShowFeedbackToast("This tile is hit by a disaster. Clear it with Rain before restoring it.");
            CancelPreview();
            return false;
        }

        // Older saves may have the transformed prefab saved but no (or a wrong) original tile snapshot.
        // Recover it before deciding that restoration is invalid.
        RepairOriginalTileState(oldTile);
        if (!oldInfo.hasOriginalTileState || oldInfo.originalSourcePrefab == null)
        {
            CancelPreview();
            return false;
        }

        var occupying = new List<PlacedCard>();
        var removedRecords = new List<PlacedCard>();
        foreach (PlacedCard placed in oldTile.GetComponentsInChildren<PlacedCard>(true))
        {
            if (placed == null) continue;
            if (placed.cardData == null || placed.cardData.occupiesTile) occupying.Add(placed);
            else removedRecords.Add(placed);
        }

        // Refund every card owned by this tile before replacing it. Nature cards in the
        // current deck have occupiesTile=false, so this must not be limited to occupants.
        // Rain is handled separately below: restoring always gives back exactly one Rain card.
        bool allCardsReturned = true;
        CardData recordedRain = null;
        foreach (PlacedCard placed in occupying)
        {
            if (placed != null && placed.cardData != null && ShouldReturnCardFromRestoredTile(placed.cardData))
                allCardsReturned &= HandCards.AddWithoutSaving(placed.cardData, 1);
        }
        foreach (PlacedCard placed in removedRecords)
        {
            if (placed == null || placed.cardData == null) continue;
            if (placed.cardData.IsRainCard())
            {
                // Remember the single-tile Rain used on this tile; a triangle Rain is not refunded as such.
                if (recordedRain == null && !placed.cardData.isTriangleRain) recordedRain = placed.cardData;
                continue;
            }
            if (ShouldReturnCardFromRestoredTile(placed.cardData))
                allCardsReturned &= HandCards.AddWithoutSaving(placed.cardData, 1);
        }
        // Ngoài đảo Starter chỉ hoàn Rain khi ô thật sự đã được tưới; đảo không dùng Rain thì không tặng thẻ.
        string restoreRegion = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance != null
            ? LumiWorld.Acs.Islands.IslandRuntimeManager.Instance.IslandAt(currentHoverHex) : null;
        bool onStarter = string.IsNullOrEmpty(restoreRegion) ||
                         string.Equals(restoreRegion, "starter", System.StringComparison.OrdinalIgnoreCase);
        bool wasWatered = oldInfo.hasLushEnvironment && !oldInfo.originalHasLushEnvironment;
        bool refundRain = recordedRain != null || onStarter || wasWatered;
        CardData rainRefund = recordedRain != null ? recordedRain : refundRain ? ResolveIslandRainCard(currentHoverHex) : null;
        if (rainRefund != null) allCardsReturned &= HandCards.AddWithoutSaving(rainRefund, 1);
        else if (refundRain) Debug.LogWarning("[LumiWorld Restore] No Rain card found to give back for the restored tile.", oldTile);
        if (!allCardsReturned)
        {
            Debug.LogError("Restore card could not return every occupying card to the hand. Restoration was cancelled.", oldTile);
            CancelPreview();
            return false;
        }

        GameObject originalPrefab = oldInfo.originalSourcePrefab;
        int originalTerrain = oldInfo.originalTerrainTypeIndex;
        int originalElevation = oldInfo.originalElevationLevel >= 0 ? oldInfo.originalElevationLevel : oldInfo.ElevationLevel;
        bool originalLush = oldInfo.originalHasLushEnvironment;
        Quaternion rotation = oldTile.transform.rotation;
        HexCoordinates coords = currentHoverHex;

        // Nhớ các ô của biome chứa ô này TRƯỚC khi khôi phục, để sau đó trả bớt thú nếu biome co lại quá nhỏ.
        var shrinkScope = new HashSet<HexCoordinates>();
        if (LumiWorld.Acs.HabitatRuntimeManager.TryGetActive(out var scopeManager))
        {
            var before = scopeManager.FindHabitatByHex(coords);
            if (before != null && before.members != null)
                foreach (var member in before.members) shrinkScope.Add(member.hex);
        }
        LumiWorld.Acs.HabitatRuntimeManager.PrepareForWorldChange();
        HexBiomeClusterConnector connector = HexBiomeClusterConnector.Instance;
        if (connector != null) connector.DetachTerrainClusterFromHex(coords);
        worldGenerator.MapTiles.Remove(coords);

        GameObject restoredTile = worldGenerator.CreateTile(coords, originalPrefab, originalElevation, originalLush, rotation);
        if (restoredTile == null)
        {
            worldGenerator.MapTiles[coords] = oldTile;
            if (connector != null) connector.RestoreMissingBridges();
            CancelPreview();
            return false;
        }

        HexTileInfo restoredInfo = restoredTile.GetComponent<HexTileInfo>();
        if (restoredInfo != null)
        {
            restoredInfo.sourcePrefab = originalPrefab;
            restoredInfo.terrainTypeIndex = originalTerrain;
            restoredInfo.elevationLevel = originalElevation;
            restoredInfo.hasLushEnvironment = originalLush;
            restoredInfo.CaptureOriginalState(originalPrefab, originalTerrain, originalElevation, originalLush);
            restoredInfo.isOccupied = false;
        }

        var removedPlacements = new List<PlacedCard>(occupying.Count + removedRecords.Count);
        removedPlacements.AddRange(occupying);
        removedPlacements.AddRange(removedRecords);
        WorldSaveSystem.ForgetPlacements(removedPlacements);

        bool hadRiver = oldTile.GetComponentInChildren<RiverTileSegment>(true) != null;
        bool hadSettlement = oldTile.GetComponent<SettlementTile>() != null;
        Destroy(oldTile);
        // Building: tường rào và hạ tầng nằm ngoài ô, phải gỡ theo cụm rồi dựng lại phần cụm còn lại.
        if (hadSettlement && SettlementClusterManager.Instance != null)
            SettlementClusterManager.Instance.RemoveSettlement(coords);
        // River: bỏ ô khỏi mạng suối để các ô suối bên cạnh không còn nối về đây.
        if (RiverNetworkManager.Instance != null)
        {
            if (hadRiver) RiverNetworkManager.Instance.RemoveRiver(coords);
            else RiverNetworkManager.Instance.RefreshAllRivers();
        }

        foreach (PlacedCard placed in occupying)
        {
            if (placed == null) continue;
            Destroy(placed.gameObject);
        }
        foreach (PlacedCard placed in removedRecords)
            if (placed != null) Destroy(placed.gameObject);

        if (placementFee > 0) CurrencyWallet.Instance.TrySpend(placementFee, CoinReason.PlacementFee);
        float surfaceY = raycaster != null ? raycaster.GetTileSurfaceY(restoredTile) : HexMetrics.TileHeight;
        PlayCardUseEffect(restoreCard, HexMetrics.HexToWorldPosition(coords, surfaceY) + restoreCard.placementOffset);
        if (connector != null) connector.RestoreMissingBridges();
        if (ScoreCalculator.Instance != null) ScoreCalculator.Instance.RecalculateScore();
        LumiWorld.Acs.HabitatRuntimeManager.NotifyWorldChanged();
        if (LumiWorld.Acs.HabitatRuntimeManager.TryGetActive(out var habitatManager)) habitatManager.RefreshNow();
        // Biome co lại: số thú vượt sức chứa (hoặc biome dưới 3 ô) thì trả bớt thẻ thú về bộ bài.
        int excessReturned = CreatureRecall.ReturnExcessCreatures(shrinkScope);
        if (excessReturned > 0)
            HexPlacementPreviewHUD.ShowFeedbackToast(excessReturned == 1
                ? "The biome got smaller, so 1 creature returned to your deck."
                : $"The biome got smaller, so {excessReturned} creatures returned to your deck.");
        WorldSaveSystem.MarkDirty();
        CancelPreview();
        return true;
    }

    /// <summary>
    /// True while the tile is hit by a disaster or its aftermath: an active disaster, an obstacle,
    /// burned ash, or smoke waiting to catch fire. The Restore card cannot be used there.
    /// </summary>
    public static bool HasDisasterForRestore(GameObject tile)
    {
        if (tile == null) return false;
        var state = tile.GetComponent<LumiWorld.Acs.TileDisasterState>();
        if (state != null && (state.HasAnyDisaster || state.hasObstacle || state.isBurned)) return true;
        return LumiWorld.Acs.DisasterRuntimeManager.TryGetActive(out var disasters) && disasters.IsTilePendingFire(tile);
    }

    /// <summary>The single-tile Rain card of the island that owns this hex (Starter or Wet).</summary>
    private static CardData ResolveIslandRainCard(HexCoordinates hex)
    {
        var islands = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
        if (islands != null && islands.Catalog != null)
        {
            string islandId = islands.IslandAt(hex) ?? islands.ActiveIslandId;
            var island = islands.Catalog.Find(islandId);
            if (island != null && island.rainCard != null) return island.rainCard;
        }
        CardCatalog cards = WorldSaveSystem.Instance != null ? WorldSaveSystem.Instance.Cards : null;
        if (cards != null)
            foreach (CardData card in cards.All)
                if (card != null && card.IsRainCard() && !card.isTriangleRain) return card;
        return null;
    }

    internal static bool ShouldReturnCardFromRestoredTile(CardData card)
    {
        if (card == null || card.IsRestoreCard() || card.IsTileTransformCard()) return false;
        if (card.IsRiverCard()) return true; // Thẻ River được hoàn như mọi thẻ khác trên ô
        return card.occupiesTile || card.cardType == CardType.Terrain || card.cardType == CardType.Creature ||
               card.cardType == CardType.Building || card.IsSettlementCard();
    }

    private bool ConfirmTriangleRainPlacement(CardData cardData, int placementFee)
    {
        if (cardData == null || worldGenerator == null || worldGenerator.MapTiles == null || cachedTriangleValidTargets.Count == 0)
        {
            CancelPreview();
            return false;
        }

        LumiWorld.Acs.HabitatRuntimeManager.PrepareForWorldChange();
        currentActiveTileObj = null;

        var targets = new List<HexCoordinates>(cachedTriangleValidTargets);
        var appliedTiles = new List<GameObject>(targets.Count);
        bool curedAnyDisaster = false;
        int appliedCount = 0;

        for (int i = 0; i < targets.Count; i++)
        {
            HexCoordinates hex = targets[i];
            if (!worldGenerator.MapTiles.TryGetValue(hex, out GameObject tileObj) || tileObj == null)
            {
                continue;
            }

            float surfaceY = raycaster != null ? raycaster.GetTileSurfaceY(tileObj) : HexMetrics.TileHeight;
            Vector3 spawnWorldPos = HexMetrics.HexToWorldPosition(hex, surfaceY) + cardData.placementOffset;

            var disasterState = tileObj.GetComponent<LumiWorld.Acs.TileDisasterState>();
            if (disasterState != null &&
                LumiWorld.Acs.DisasterRuntimeManager.HasActiveSunbreakCurableDisaster(disasterState) &&
                !disasterState.isBurned &&
                !disasterState.Has(LumiWorld.Acs.DisasterKind.ForestFire) &&
                !disasterState.Has(LumiWorld.Acs.DisasterKind.Drought))
            {
                continue;
            }

            bool hasDisasterOrBurned = disasterState != null && (disasterState.HasAnyDisaster || disasterState.isBurned || disasterState.IsArid);
            bool hasPendingFire = LumiWorld.Acs.DisasterRuntimeManager.TryGetActive(out var activeDisasterManager) &&
                                  activeDisasterManager.IsTilePendingFire(tileObj);

            if (hasDisasterOrBurned || hasPendingFire)
            {
                bool cured = false;
                if (LumiWorld.Acs.DisasterRuntimeManager.Instance != null)
                {
                    cured = LumiWorld.Acs.DisasterRuntimeManager.Instance.ApplyRain(tileObj, LumiWorld.Acs.DisasterRainStrength.Heavy);
                }
                else if (disasterState != null)
                {
                    disasterState.isBurned = false;
                    disasterState.ClearAll();
                    disasterState.RefreshVisual();
                    cured = true;
                }

                if (cured)
                {
                    var info = tileObj.GetComponent<HexTileInfo>();
                    var catalog = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance?.Catalog;
                    bool prepareInPlace = info != null && !info.hasLushEnvironment && info.sourcePrefab != null &&
                        catalog?.TryResolveRainLushTile(tileObj) == info.sourcePrefab &&
                        disasterState != null && !disasterState.HasAnyDisaster && !disasterState.hasObstacle && !disasterState.isBurned;
                    if (prepareInPlace)
                    {
                        // The local geology is unchanged when arid ground is reclaimed.
                        info.hasLushEnvironment = true;
                    }
                    PlayCardUseEffect(cardData, spawnWorldPos);
                    appliedTiles.Add(tileObj);
                    curedAnyDisaster = true;
                    appliedCount++;
                }
                continue;
            }

            if (cardData.prefabToPlace == null && cardData.cardType == CardType.Creature)
            {
                BreedingManager.EnsureCardFullyConfigured(cardData);
            }

            if (cardData.IsTileTransformCard() && cardData.IsTileAllowed(tileObj, worldGenerator))
            {
                PlacedCard pc = TransformTile(tileObj, hex, cardData);
                if (pc != null)
                {
                    if (LumiWorld.Acs.HabitatRuntimeManager.TryGetActive(out _))
                    {
                        LumiWorld.Acs.HabitatPlacementIdentity.BindPlacedCard(pc);
                    }
                    if (HexBiomeClusterConnector.Instance != null)
                    {
                        HexBiomeClusterConnector.Instance.ConnectCluster(pc);
                    }
                    if (RiverNetworkManager.Instance != null)
                    {
                        RiverNetworkManager.Instance.OnNeighborCardPlaced(hex, cardData);
                    }
                    PlayCardUseEffect(cardData, spawnWorldPos);
                    ShowPlacementScorePopup(pc);
                    WorldSaveSystem.RegisterPlacement(pc);
                    if (worldGenerator.MapTiles.TryGetValue(hex, out GameObject transformedTile) && transformedTile != null)
                        appliedTiles.Add(transformedTile);
                    appliedCount++;
                }
            }
        }

        if (appliedCount > 0)
        {
            if (placementFee > 0)
            {
                CurrencyWallet.Instance.TrySpend(placementFee, CoinReason.PlacementFee);
            }
            if (ScoreCalculator.Instance != null)
            {
                ScoreCalculator.Instance.RecalculateScore();
            }
            LumiWorld.Acs.HabitatRuntimeManager.NotifyWorldChanged();
            if (LumiWorld.Acs.HabitatRuntimeManager.TryGetActive(out var rainHabitatManager))
            {
                rainHabitatManager.RefreshNow();
            }
            if (LumiWorld.Acs.DisasterRuntimeManager.TryGetActive(out var rainManager))
            {
                rainManager.RegisterRainCardUse(targets[0]);
                rainManager.NotifyRainCardCast(LumiWorld.Acs.DisasterRainStrength.Heavy, appliedTiles, curedAnyDisaster);
            }
            GameAudioManager.Instance?.PlayPouringRainShower();
            WorldSaveSystem.MarkDirty();
        }

        CancelPreview();
        return appliedCount > 0;
    }

    /// <summary>
    /// Biến đổi ô lục giác hiện tại (đất khô) thành ô đất mới (tươi tốt) khi sử dụng thẻ Special như Rain
    /// </summary>
    private PlacedCard TransformTile(GameObject oldTileObj, HexCoordinates coords, CardData cardData)
    {
        if (oldTileObj == null || worldGenerator == null) return null;

        // 1. Xác định Prefab mới (Lush) tương ứng với ô Arid hiện tại
        GameObject transformedPrefab = cardData.GetTransformedPrefab(oldTileObj);
        if (transformedPrefab == null)
        {
            transformedPrefab = cardData.prefabToPlace;
        }

        if (transformedPrefab == null)
        {
            Debug.LogWarning($"[TransformTile] Không tìm thấy prefab đích để biến đổi cho ô {oldTileObj.name}");
            return null;
        }

        Vector3 tilePos = oldTileObj.transform.position;
        Quaternion tileRot = oldTileObj.transform.rotation;
        Transform parentTransform = oldTileObj.transform.parent;
        HexTileInfo oldTileInfo = oldTileObj.GetComponent<HexTileInfo>();
        int previousElevation = oldTileInfo != null ? oldTileInfo.ElevationLevel : -1;
        if (oldTileInfo != null && !oldTileInfo.hasOriginalTileState)
            oldTileInfo.CaptureOriginalState(oldTileInfo.sourcePrefab, oldTileInfo.terrainTypeIndex,
                oldTileInfo.ElevationLevel, oldTileInfo.hasLushEnvironment);
        BiomeAffinity previousAffinity = LumiWorld.Acs.DisasterRuntimeManager.ResolveAffinity(oldTileObj);

        // 2. Xóa ô cũ khỏi Scene
        Destroy(oldTileObj);

        // 3. Sinh khối lục giác mới (Lush tile)
        GameObject newTileObj = Instantiate(transformedPrefab, tilePos, tileRot, parentTransform);
        newTileObj.name = $"Hex_{coords.Q}_{coords.R}_[{transformedPrefab.name}]_Transformed";

        // Đảm bảo có MeshCollider để chuột Raycast chính xác bề mặt
        if (newTileObj.GetComponent<Collider>() == null)
        {
            MeshFilter mf = newTileObj.GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                if (mf.sharedMesh.isReadable)
                {
                    MeshCollider mc = newTileObj.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }
                else
                {
                    BoxCollider box = mf.gameObject.AddComponent<BoxCollider>();
                    box.center = mf.sharedMesh.bounds.center;
                    box.size = mf.sharedMesh.bounds.size;
                }
            }
        }

        // 4. Cập nhật HexTileInfo cho ô mới
        HexTileInfo newTileInfo = newTileObj.GetComponent<HexTileInfo>();
        if (newTileInfo == null)
        {
            newTileInfo = newTileObj.AddComponent<HexTileInfo>();
        }
        newTileInfo.sourcePrefab = transformedPrefab;
        if (oldTileInfo != null)
            newTileInfo.CaptureOriginalState(oldTileInfo.originalSourcePrefab,
                oldTileInfo.originalTerrainTypeIndex, oldTileInfo.originalElevationLevel,
                oldTileInfo.originalHasLushEnvironment);
        newTileInfo.elevationLevel = previousElevation;
        newTileInfo.terrainTypeIndex = -1;
        newTileInfo.hasLushEnvironment = true;
        newTileInfo.coordinates = coords;
        // Ô đất sau khi tưới nước / biến đổi bằng Rain luôn trống để người chơi đặt Biome hoặc Building lên trên
        newTileInfo.isOccupied = (cardData != null && cardData.IsTileTransformCard()) ? false : (cardData != null && cardData.occupiesTile);

        // 5. TÁI TẠO TileDisasterState cho ô mới.
        //
        // BẮT BUỘC: ở bước 2 ta Destroy(oldTileObj) nên TileDisasterState (và lớp tô màu)
        // gắn trên ô cũ cũng bị hủy theo. Trước đây chỉ có HexTileInfo được tạo lại, nên các ô
        // đã biến đổi (tên có hậu tố _Transformed) KHÔNG có TileDisasterState.
        //
        // Hệ quả thực tế đã gặp: hệ thống thiên tai không nhận ra các ô Lush này là Lush
        // (vì đọc IsLushTile qua component), nên:
        //   - Cháy rừng không bao giờ được sinh trên ô Lush.
        //   - Cháy không lan được vào ô Lush.
        //   - Ô Lush không được tô màu khi bị thiên tai.
        var newDisasterState = TileDisasterState.Ensure(newTileObj);
        if (newDisasterState != null)
        {
            // Ô sau biến đổi là Lush (đất tươi tốt) — giữ biome cũ để cháy/hạn lan đúng vùng.
            newDisasterState.affinity = previousAffinity;

            // Đồng bộ toạ độ: state là nơi các xử lý theo vị trí (mưa dập lửa tại ô)
            // đọc để biết ô này nằm ở đâu.
            newDisasterState.coordinates = coords;
        }

        // 6. Cập nhật MapTiles trong HexWorldGenerator
        if (worldGenerator.MapTiles.ContainsKey(coords))
        {
            worldGenerator.MapTiles[coords] = newTileObj;
        }
        else
        {
            worldGenerator.MapTiles.Add(coords, newTileObj);
        }

        // 7. Tạo record PlacedCard cho thẻ Rain
        GameObject cardRecord = new GameObject($"PlacedCard_{cardData.cardName}");
        cardRecord.transform.SetParent(newTileObj.transform, false);
        PlacedCard placedCard = cardRecord.AddComponent<PlacedCard>();
        placedCard.cardData = cardData;
        placedCard.placedHex = coords;

        // 8. Hiệu ứng pop-in nảy nhẹ khi đất được tưới nước tươi tốt
        // Authored tile colliders must stay at full size while Rain effects play.
        // Nature placements parent their props to this transform immediately.
        if (transformedPrefab.GetComponent<MeshCollider>() == null)
            StartCoroutine(AnimatePopIn(newTileObj.transform));

        return placedCard;
    }

    /// <summary>Spawns a card's one-shot use effect independently of the tile lifetime.</summary>
    private static void PlayCardUseEffect(CardData cardData, Vector3 targetPosition)
    {
        if (cardData == null || cardData.useEffectPrefab == null) return;
        if (cardData.IsRainCard() && LumiWorld.Acs.DisasterRuntimeManager.ExternalRainCardVfxActive) return;

        GameObject effect = Instantiate(
            cardData.useEffectPrefab,
            targetPosition + cardData.useEffectOffset,
            Quaternion.identity);

        // Keep the effect within roughly one hex footprint by default; CardData can tune this per card.
        float effectScale = Mathf.Max(0.01f, cardData.useEffectScale);
        effect.transform.localScale = Vector3.one * effectScale;

        ParticleSystem[] particleSystems = effect.GetComponentsInChildren<ParticleSystem>(true);
        foreach (ParticleSystem particleSystem in particleSystems)
        {
            var main = particleSystem.main;
            main.loop = false;
            main.stopAction = ParticleSystemStopAction.Destroy;
            particleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            particleSystem.Play(true);
        }
    }

    /// <summary>
    /// Hiển thị hiệu ứng "+X" cho phần điểm TĂNG THÊM của từng khối trong nhóm
    /// </summary>
    private void ShowPlacementScorePopup(PlacedCard specificCard = null)
    {
        if (HexGroupDetector.Instance == null) return;

        PlacedCard placedCard = specificCard;

        if (placedCard == null)
        {
            GameObject tileObj = null;
            if (worldGenerator != null)
            {
                worldGenerator.MapTiles.TryGetValue(currentHoverHex, out tileObj);
            }

            placedCard = tileObj != null
                ? tileObj.GetComponentInChildren<PlacedCard>()
                : null;
        }

        if (placedCard == null || placedCard.cardData == null) return;

        List<PlacedCard> group = HexGroupDetector.Instance.FindGroup(placedCard);
        if (group == null || group.Count == 0)
        {
            group = new List<PlacedCard> { placedCard };
        }

        int groupRequired = 3;
        int groupMultiplier = 2;

        if (ScoreCalculator.Instance != null)
        {
            groupRequired = ScoreCalculator.Instance.GroupRequired;
            groupMultiplier = ScoreCalculator.Instance.GroupMultiplier;
        }

        bool isCompleteGroup = group.Count >= groupRequired;

        foreach (PlacedCard card in group)
        {
            if (card == null || card.cardData == null) continue;

            int targetScore = card.cardData.alwaysBaseScore
                ? card.cardData.baseScore
                : (isCompleteGroup ? card.cardData.baseScore * groupMultiplier : card.cardData.baseScore);

            int gained = targetScore - card.displayedScore;

            if (gained <= 0) continue;

            Vector3 cardWorldPos = HexMetrics.HexToWorldPosition(card.placedHex, HexMetrics.TileHeight);
            ScorePopupManager.ShowScore(gained, cardWorldPos);

            card.displayedScore = targetScore;
        }
    }

    /// <summary>
    /// Hủy bỏ preview và dọn dẹp
    /// </summary>
    public void CancelPreview()
    {
        isPreviewing = false;
        isHoveringValidTile = false;
        hasValidPreviousHex = false;
        currentActiveTileObj = null;

        if (HexPlacementPreviewHUD.Instance != null)
        {
            HexPlacementPreviewHUD.Instance.HidePreview();
        }

        // CancelPreview is also called from OnDisable while a scene is unloading.
        // Use the non-creating accessor so cleanup cannot spawn a singleton during teardown.
        BiomeBuffVisualManager buffVisualManager = BiomeBuffVisualManager.ExistingInstance;
        if (buffVisualManager != null)
            buffVisualManager.HideHoverPreview();

        if (ghostVisual != null)
        {
            ghostVisual.ClearVisuals();
        }

        if (HexCreatureTileGuide.HasInstance)
        {
            HexCreatureTileGuide.Instance?.HideGuide();
        }
    }

    private void NudgeCreaturesFromHoverHex(HexCoordinates dangerHex, GameObject dangerTileObj)
    {
        if (validator == null || worldGenerator == null || dangerTileObj == null) return;
        CardData terrainCard = validator.GetPlacedTerrainCard(dangerTileObj);
        if (terrainCard == null) return;
        if (!validator.FindSafeBiomeRelocationTile(dangerHex, terrainCard, worldGenerator, out HexCoordinates safeHex, out GameObject safeTileObj))
            return;

        AnimalMovementAI[] animals = FindObjectsByType<AnimalMovementAI>(FindObjectsInactive.Exclude);
        for (int i = 0; i < animals.Length; i++)
        {
            if (animals[i] != null && animals[i].IsOnHex(dangerHex))
            {
                animals[i].FleeToSafeHex(safeHex, safeTileObj, isUrgent: false);
            }
        }
    }

    private void RelocateCreaturesFromSettlementHex(HexCoordinates buildingHex, GameObject buildingTileObj)
    {
        if (validator == null || worldGenerator == null || buildingTileObj == null) return;
        CardData terrainCard = validator.GetPlacedTerrainCard(buildingTileObj);
        if (terrainCard == null) return;
        if (!validator.FindSafeBiomeRelocationTile(buildingHex, terrainCard, worldGenerator, out HexCoordinates safeHex, out GameObject safeTileObj))
            return;

        // 1. Dời thẻ PlacedCard của thú sang ô Biome an toàn (giữ nguyên Habitat/Identity)
        PlacedCard[] cards = buildingTileObj.GetComponentsInChildren<PlacedCard>(true);
        for (int i = 0; i < cards.Length; i++)
        {
            PlacedCard pc = cards[i];
            if (pc == null || pc.CardType != CardType.Creature) continue;
            pc.placedHex = safeHex;
            pc.transform.SetParent(safeTileObj.transform, true);

            if (LumiWorld.Acs.HabitatRuntimeManager.TryGetActive(out _))
            {
                LumiWorld.Acs.HabitatPlacementIdentity.BindPlacedCard(pc);
            }
        }

        // 2. Cho mọi con thú đang đứng trong ô vừa xây chạy nhanh ra ngoài để không bị kẹt trong tường rào
        AnimalMovementAI[] animals = FindObjectsByType<AnimalMovementAI>(FindObjectsInactive.Exclude);
        for (int i = 0; i < animals.Length; i++)
        {
            if (animals[i] != null && animals[i].IsOnHex(buildingHex))
            {
                animals[i].FleeToSafeHex(safeHex, safeTileObj, isUrgent: true);
            }
        }
    }

    private void OnApplicationQuit()
    {
        isApplicationQuitting = true;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    private void OnDisable()
    {
        if (!isApplicationQuitting)
        {
            CancelPreview();
        }
    }

    /// <summary>
    /// Kiểm tra xem ô lục giác đã được đặt bài / vật phẩm từ trước hay chưa
    /// </summary>
    public bool IsTileOccupied(HexCoordinates coords)
    {
        if (validator != null)
        {
            return validator.IsTileOccupied(coords, worldGenerator);
        }
        return false;
    }

    /// <summary>
    /// Kiểm tra xem GameObject của ô lục giác đã được đặt bài / vật phẩm từ trước hay chưa
    /// </summary>
    public bool IsTileOccupied(GameObject tileObj)
    {
        if (validator != null)
        {
            return validator.IsTileOccupied(tileObj);
        }
        return false;
    }

    private IEnumerator AnimatePopIn(Transform target)
    {
        if (target == null) yield break;

        Vector3 finalScale = target.localScale;
        target.localScale = Vector3.zero;

        float duration = 0.25f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            if (target == null) yield break;
            elapsed += Time.deltaTime;
            float t = elapsed / duration;

            float scaleT = Mathf.Sin(t * Mathf.PI * 0.5f);
            target.localScale = Vector3.LerpUnclamped(Vector3.zero, finalScale, scaleT);
            yield return null;
        }

        if (target != null)
        {
            target.localScale = finalScale;
        }
    }
}
