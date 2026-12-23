using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

public class HexPlacementController : MonoBehaviour
{
    [Header("Tham chiếu các thành phần")]
    [SerializeField] private HexWorldGenerator worldGenerator;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private GameObject[] terrainPrefabs;
    [SerializeField] private Material ghostMaterial;
    [SerializeField] private LayerMask mapLayerMask = ~0; // Layer dùng cho Raycast

    [Header("Cài đặt")]
    [SerializeField] private int clusterRadius = 2;
    [SerializeField] private float stepHeight = 0f;
    [SerializeField] private float smoothSpeed = 25f; // Tốc độ trượt bám theo chuột của Ghost

    /// <summary>
    /// 6 Vector ghép cạnh tạo thành mạng lưới tinh thể Super-Hexagon chuẩn xác (Single Consistent Lattice).
    /// Tuyệt đối KHÔNG trộn lẫn 2 hệ xoay (Chiralities) để tránh tạo ra các lỗ hổng/kẽ hở 1-2 ô ở giữa đảo như Preserve.
    /// </summary>
    public static HexCoordinates[] GetSuperHexOffsets(int radius)
    {
        HexCoordinates baseOffset = new HexCoordinates(radius + 1, radius);
        HexCoordinates[] offsets = new HexCoordinates[6];
        for (int i = 0; i < 6; i++)
        {
            offsets[i] = baseOffset.Rotate60Clockwise(i);
        }
        return offsets;
    }

    // Quản lý các tâm vùng lục giác đã đặt trên bản đồ
    private HashSet<HexCoordinates> placedClusterCenters = new HashSet<HexCoordinates>();
    // Tâm khởi đầu miễn phí của từng đảo (không tính vào bậc giá Coins của các lần mở rộng đất)
    private HashSet<HexCoordinates> islandOriginCenters = new HashSet<HexCoordinates> { new HexCoordinates(0, 0) };

    // Trạng thái vận hành
    private HexClusterData currentCluster;
    private int currentRotationStep = 0; // Bước xoay: 0, 1, 2, 3, 4, 5 (tương ứng 0°, 60°, 120°, 180°, 240°, 300°)
    private HexPreviewGhost previewGhostInstance;
    private HexCoordinates currentHoverHex;
    private bool isHoveringValidPosition = false;
    private bool isInPlacementMode = false;

    public bool IsInPlacementMode => isInPlacementMode;
    private float lastScrollRotateTime = 0f;
    private const float ScrollCooldown = 0.10f;

    public static HexPlacementController Instance { get; private set; }

    public event System.Action<int> OnExpansionChargesChanged;
    public event System.Action<bool> OnPlacementModeChanged;

    [Header("Mở rộng bản đồ theo Milestone (Land Expansion)")]
    [Tooltip("Số lượt mở rộng đất hiện có (được cấp khi đạt mốc điểm trong ScoreManager)")]
    [SerializeField] private int availableExpansionCharges = 0;
    [SerializeField] private UnityEngine.UI.Button createLandButton;
    [SerializeField] private TMPro.TextMeshProUGUI createLandButtonText;
    [SerializeField] private string readyTextFormat = "Create ({0})";
    [SerializeField] private string lockedText = "Create (Locked)";

    [Header("Phí Coins khi mở rộng đất (Option A: Milestone + Coins)")]
    [Tooltip("Bật để thu thêm phí Coins mỗi lần đặt mảng đất mới (19 hex), song song với lượt từ Milestone.")]
    [SerializeField] private bool requireCoinsForExpansion = true;
    [Tooltip("Giá Coins cho lần mở rộng thứ 1, 2, 3...; vượt quá danh sách sẽ tự nhân 1.4x và làm tròn 50.")]
    [SerializeField] private List<int> expansionCoinCosts = new List<int> { 80, 130, 220, 360, 590, 980 };

    [Header("Gói Khai Hoang Khi Đặt Đất Mới (Land Expansion Kit)")]
    [Tooltip("Danh sách thẻ bài được tặng ngay vào tay mỗi khi đặt thành công một mảng đất mới để có bài phủ xanh ngay")]
    [SerializeField] private List<CardData> landPlacementRewardCards = new();

    public int AvailableExpansionCharges => availableExpansionCharges;
    public void RegisterClusterCenter(HexCoordinates center)
    {
        placedClusterCenters.Add(center);
        islandOriginCenters.Add(center);
        UpdateCreateButtonState();
    }
    public UnityEngine.UI.Button CreateLandButton => createLandButton;

    /// <summary>
    /// Đếm số mảng đất 19-hex do người chơi thực sự mở rộng trên đảo đang mở (loại trừ tâm khởi đầu của các đảo).
    /// Mỗi đảo có bậc giá riêng: đảo mới mở khoá bắt đầu lại từ giá lần mở rộng thứ nhất.
    /// </summary>
    private int CountPaidExpansionClusters()
    {
        int paid = 0;
        var islandRuntime = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
        var catalog = islandRuntime?.Catalog;
        string activeIslandId = islandRuntime != null ? islandRuntime.ActiveIslandId : null;
        foreach (HexCoordinates center in placedClusterCenters)
        {
            if (islandOriginCenters.Contains(center)) continue;
            if (activeIslandId != null && islandRuntime.IslandAt(center) != activeIslandId) continue;
            bool isCatalogOrigin = false;
            if (catalog != null && catalog.islands != null)
            {
                for (int i = 0; i < catalog.islands.Count; i++)
                {
                    var def = catalog.islands[i];
                    if (def != null && def.center == center)
                    {
                        isCatalogOrigin = true;
                        break;
                    }
                }
            }
            if (!isCatalogOrigin) paid++;
        }
        return paid;
    }

    /// <summary>Số thứ tự của lần mở rộng đất kế tiếp (1 cho lần mở đầu tiên, không bị nhảy bậc khi mở khóa đảo mới).</summary>
    public int NextExpansionNumber => CountPaidExpansionClusters() + 1;

    /// <summary>Giá Coins cần trả cho lần mở rộng đất kế tiếp (0 nếu tắt thu phí Coins).</summary>
    public int GetNextExpansionCoinCost()
    {
        if (!requireCoinsForExpansion) return 0;
        if (expansionCoinCosts == null || expansionCoinCosts.Count == 0) return 0;

        int index = NextExpansionNumber - 1;
        if (index < expansionCoinCosts.Count)
        {
            return Mathf.Max(0, expansionCoinCosts[index]);
        }

        double cost = Mathf.Max(50, expansionCoinCosts[expansionCoinCosts.Count - 1]);
        int extraSteps = index - (expansionCoinCosts.Count - 1);
        for (int i = 0; i < extraSteps; i++)
        {
            cost *= 1.4;
        }
        return Mathf.Max(50, Mathf.RoundToInt((float)(cost / 50.0)) * 50);
    }

    public bool CanAffordNextExpansion()
    {
        int cost = GetNextExpansionCoinCost();
        return cost <= 0 || CurrencyWallet.Instance == null || CurrencyWallet.Instance.CanAfford(cost);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }
    }

    private void Start()
    {
        // Tâm của hòn đảo khởi đầu mặc định là (0, 0)
        placedClusterCenters.Add(new HexCoordinates(0, 0));

        // Tự động tìm Button trên Canvas nếu chưa gán trong Inspector
        if (createLandButton == null)
        {
            var buttonObj = GameObject.Find("Canvas/Button");
            if (buttonObj != null)
            {
                createLandButton = buttonObj.GetComponent<UnityEngine.UI.Button>();
            }
        }

        if (createLandButtonText == null && createLandButton != null)
        {
            createLandButtonText = createLandButton.GetComponentInChildren<TMPro.TextMeshProUGUI>();
        }

        if (CurrencyWallet.Instance != null)
        {
            CurrencyWallet.Instance.OnBalanceChanged -= HandleWalletBalanceChanged;
            CurrencyWallet.Instance.OnBalanceChanged += HandleWalletBalanceChanged;
        }

        UpdateCreateButtonState();
    }

    private void OnDestroy()
    {
        if (CurrencyWallet.HasInstance)
        {
            CurrencyWallet.Instance.OnBalanceChanged -= HandleWalletBalanceChanged;
        }
    }

    private void HandleWalletBalanceChanged(int _, int __, CoinReason ___)
    {
        UpdateCreateButtonState();
    }

    /// <summary>
    /// Thêm số lượt mở rộng đất (được gọi từ ScoreManager khi đạt mốc Milestone)
    /// </summary>
    public void AddExpansionCharge(int amount = 1)
    {
        availableExpansionCharges += Mathf.Max(0, amount);
        UpdateCreateButtonState();
        OnExpansionChargesChanged?.Invoke(availableExpansionCharges);
        WorldSaveSystem.MarkDirty();
    }

    /// <summary>
    /// Đặt lại lượt mở rộng đất về 0 (khi chơi lại màn mới)
    /// </summary>
    public void ResetExpansionCharges()
    {
        availableExpansionCharges = 0;
        UpdateCreateButtonState();
        OnExpansionChargesChanged?.Invoke(availableExpansionCharges);
        WorldSaveSystem.MarkDirty();
    }

    // =========================================================
    // LƯU / NẠP LƯỢT MỞ RỘNG VÀ TÂM CÁC MẢNG ĐẤT (world_<id>.json)
    // =========================================================

    /// <summary>Ghi lượt mở rộng còn lại và tâm các mảng đất đã mở vào bản lưu đảo.</summary>
    public void CaptureExpansion(WorldProgressData progress)
    {
        progress.expansionCharges = availableExpansionCharges;
        progress.clusterCenters.Clear();
        foreach (HexCoordinates center in placedClusterCenters)
            progress.clusterCenters.Add(new HexPointRecord { q = center.Q, r = center.R });
    }

    /// <summary>
    /// Dựng lại lượt mở rộng và tâm mảng đất từ bản lưu, không phát hiệu ứng nhận lượt.
    /// Bản lưu cũ chưa có tâm: dò lại theo mạng Super-Hexagon từ (0, 0), giữ các tâm có ô đất trên đảo.
    /// </summary>
    public void RestoreExpansion(WorldProgressData progress, HexWorldGenerator generator)
    {
        placedClusterCenters.Clear();
        placedClusterCenters.Add(new HexCoordinates(0, 0));

        if (progress != null && progress.saved)
        {
            availableExpansionCharges = Mathf.Max(0, progress.expansionCharges);
            foreach (HexPointRecord point in progress.clusterCenters)
                if (point != null) placedClusterCenters.Add(new HexCoordinates(point.q, point.r));
        }

        // Luôn dò lại từ bản đồ, kể cả khi save có danh sách tâm: save cũ có thể thiếu tâm của các mảng
        // đã mở rộng hoặc tâm đảo Wet. Thiếu tâm thì TryFindBestSuperHexSnap không sinh được vị trí ghép
        // nào (mọi ô quanh các tâm còn lại đã có đất) và bóng xem trước luôn đỏ.
        RecoverClusterCentersFromMap(generator);

        UpdateCreateButtonState();
    }

    /// <summary>
    /// Dò mạng Super-Hexagon từ (0, 0) và từ tâm mọi đảo trong IslandCatalog đã có đất,
    /// thêm mọi tâm mảng có ô đất ở giữa. Tâm đảo trong catalog cũng được coi là tâm khởi đầu miễn phí.
    /// </summary>
    private void RecoverClusterCentersFromMap(HexWorldGenerator generator)
    {
        if (generator == null || generator.MapTiles == null) return;

        var seeds = new List<HexCoordinates> { new HexCoordinates(0, 0) };
        var catalog = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance != null
            ? LumiWorld.Acs.Islands.IslandRuntimeManager.Instance.Catalog
            : null;
        if (catalog != null && catalog.islands != null)
        {
            foreach (var island in catalog.islands)
            {
                if (island == null || !generator.MapTiles.ContainsKey(island.center)) continue;
                seeds.Add(island.center);
                placedClusterCenters.Add(island.center);
                islandOriginCenters.Add(island.center);
            }
        }

        HexCoordinates[] offsets = GetSuperHexOffsets(clusterRadius);
        var frontier = new Queue<HexCoordinates>(seeds);
        var visited = new HashSet<HexCoordinates>(seeds);
        while (frontier.Count > 0)
        {
            HexCoordinates center = frontier.Dequeue();
            foreach (HexCoordinates offset in offsets)
            {
                HexCoordinates next = center + offset;
                if (!visited.Add(next) || !generator.MapTiles.ContainsKey(next)) continue;
                placedClusterCenters.Add(next);
                frontier.Enqueue(next);
            }
        }
    }

    /// <summary>
    /// Cập nhật trạng thái tương tác và văn bản hiển thị trên nút Create
    /// </summary>
    public void UpdateCreateButtonState()
    {
        int cost = GetNextExpansionCoinCost();
        bool canExpand = availableExpansionCharges > 0 && CanAffordNextExpansion();

        if (createLandButton != null)
        {
            createLandButton.interactable = canExpand;
        }

        if (createLandButtonText != null)
        {
            if (availableExpansionCharges <= 0)
            {
                createLandButtonText.text = lockedText;
            }
            else if (cost > 0)
            {
                createLandButtonText.text = $"{string.Format(readyTextFormat, availableExpansionCharges)} · {cost}c";
            }
            else
            {
                createLandButtonText.text = string.Format(readyTextFormat, availableExpansionCharges);
            }
        }
    }

    private string lastPricedIslandId;

    private void Update()
    {
        RefreshPriceOnIslandSwitch();
        if (!isInPlacementMode || currentCluster == null) return;

        HandleInput();
        UpdateGhostPositionAndValidity();
    }

    /// <summary>
    /// Giá mở rộng tính riêng theo đảo, nên khi camera chuyển sang đảo khác thì cập nhật lại nút Create
    /// và nhãn giá trên ScoreUI (gọi lại OnExpansionChargesChanged với cùng số lượt, không kích hoạt hiệu ứng nhận lượt).
    /// </summary>
    private void RefreshPriceOnIslandSwitch()
    {
        var islandRuntime = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
        string activeIslandId = islandRuntime != null ? islandRuntime.ActiveIslandId : null;
        if (activeIslandId == lastPricedIslandId) return;
        lastPricedIslandId = activeIslandId;
        UpdateCreateButtonState();
        OnExpansionChargesChanged?.Invoke(availableExpansionCharges);
    }

    /// <summary>
    /// Bắt đầu chế độ mô phỏng ngẫu nhiên (dành cho nút UI OnClick gọi trực tiếp)
    /// </summary>
    public void StartPlacement()
    {
        StartPlacement(null);
    }

    /// <summary>
    /// Bắt đầu chế độ mô phỏng với dữ liệu cụm truyền vào
    /// </summary>
    public void StartPlacement(HexClusterData clusterData)
    {
        // Đảo đang xem của người khác: không cho đặt thẻ
        if (WorldLaunch.IsVisit) return;

        // Nếu đang trong chế độ đặt, nhấn nút lần nữa sẽ hủy (toggle tiện lợi)
        if (isInPlacementMode)
        {
            CancelPlacement();
            return;
        }

        // Bắt buộc phải có lượt mở rộng đất (tích lũy từ Milestone)
        if (availableExpansionCharges <= 0)
        {
            Debug.LogWarning("HexPlacementController: Bạn chưa có lượt mở rộng đất! Hãy tích lũy điểm để đạt mốc Milestone.");
            return;
        }

        // Bắt buộc đủ Coins cho lần mở đất kế tiếp (Option A: Milestone + Coins)
        int expansionCost = GetNextExpansionCoinCost();
        if (expansionCost > 0 && CurrencyWallet.Instance != null && !CurrencyWallet.Instance.CanAfford(expansionCost))
        {
            string msg = $"Need {expansionCost} Coins to expand land (have {CurrencyWallet.Instance.Balance}).";
            Debug.LogWarning($"HexPlacementController: {msg}");
            HexPlacementPreviewHUD.ShowFeedbackToast(msg);
            return;
        }

        // Tự động lấy prefabs và stepHeight từ WorldGenerator nếu chưa gán
        if ((terrainPrefabs == null || terrainPrefabs.Length == 0) && worldGenerator != null)
        {
            terrainPrefabs = worldGenerator.TerrainPrefabs;
            stepHeight = worldGenerator.StepHeight;
        }

        // Đảm bảo đảo khởi đầu đã có tâm (0, 0)
        var islandRuntime = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
        if (islandRuntime != null)
        {
            if (!islandRuntime.IsUnlocked(islandRuntime.ActiveIslandId)) return;
            terrainPrefabs = islandRuntime.ActiveTerrain;
        }
        if (placedClusterCenters.Count == 0)
        {
            placedClusterCenters.Add(new HexCoordinates(0, 0));
        }

        if (clusterData == null)
        {
            // Tạo trọn vẹn một vùng hexagon có bán kính Radius = clusterRadius (mặc định 2: 19 khối lục giác)
            currentCluster = HexClusterData.CreateSampleCluster(clusterRadius);
        }
        else
        {
            currentCluster = clusterData;
        }

        currentRotationStep = 0;
        isInPlacementMode = true;
        OnPlacementModeChanged?.Invoke(true);

        CreateOrRebuildGhost();
    }

    private void HandleInput()
    {
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;

        // 1. Xoay cụm 60 độ (Phím R, Q, E hoặc Lăn con lăn chuột)
        if (keyboard != null)
        {
            if (keyboard.rKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame)
            {
                RotateCluster(1);
            }
            else if (keyboard.qKey.wasPressedThisFrame)
            {
                RotateCluster(-1);
            }
        }

        if (mouse != null && Time.time > lastScrollRotateTime + ScrollCooldown)
        {
            float scrollY = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.001f)
            {
                int dir = scrollY > 0f ? 1 : -1;
                RotateCluster(dir);
                lastScrollRotateTime = Time.time;
            }
        }

        // 2. Hủy bỏ (Phím ESC hoặc Click chuột phải)
        if ((keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ||
            (mouse != null && mouse.rightButton.wasPressedThisFrame))
        {
            CancelPlacement();
            return;
        }

        // 3. Đặt vào bản đồ (Click chuột trái)
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            // Tránh click xuyên qua UI
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            if (isHoveringValidPosition)
            {
                ConfirmPlacement();
            }
        }
    }

    /// <summary>
    /// Xoay hướng cụm theo chiều kim đồng hồ (+1) hoặc ngược lại (-1)
    /// </summary>
    public void RotateCluster(int direction)
    {
        currentRotationStep = ((currentRotationStep + direction) % 6 + 6) % 6;
        CreateOrRebuildGhost();
    }

    private void CreateOrRebuildGhost()
    {
        if (previewGhostInstance == null)
        {
            GameObject ghostObj = new GameObject("PlacementPreviewGhost");
            previewGhostInstance = ghostObj.AddComponent<HexPreviewGhost>();
        }

        previewGhostInstance.Initialize(terrainPrefabs, currentCluster, currentRotationStep, ghostMaterial, stepHeight);
    }

    private void UpdateGhostPositionAndValidity()
    {
        if (previewGhostInstance == null || Mouse.current == null) return;

        Vector2 mouseScreenPos = Mouse.current.position.ReadValue();
        Ray ray = mainCamera.ScreenPointToRay(mouseScreenPos);
        Plane groundPlane = new Plane(Vector3.up, Vector3.zero);

        Vector3 hitPoint = Vector3.zero;
        bool hasHit = false;

        if (Physics.Raycast(ray, out RaycastHit hit, 1000f, mapLayerMask))
        {
            hitPoint = hit.point;
            hasHit = true;
        }
        else if (groundPlane.Raycast(ray, out float enter))
        {
            hitPoint = ray.GetPoint(enter);
            hasHit = true;
        }

        if (hasHit)
        {
            HexCoordinates rawMouseHex = HexMetrics.WorldToHex(hitPoint);

            // TÌM VỊ TRÍ SNAP NAM CHÂM GHÉP CẠNH HOÀN HẢO (12 HƯỚNG LỆCH TRÁI + PHẢI)
            if (TryFindBestSuperHexSnap(rawMouseHex, out HexCoordinates bestSnapCenter))
            {
                currentHoverHex = bestSnapCenter;
                isHoveringValidPosition = true;
            }
            else
            {
                currentHoverHex = rawMouseHex;
                isHoveringValidPosition = false;
            }

            Vector3 targetSnapPos = HexMetrics.HexToWorldPosition(currentHoverHex, worldGenerator != null ? worldGenerator.SpawnOffsetY : HexMetrics.DefaultTileY);

            // Cho Ghost lướt mượt mà và hút dính vào vị trí ghép cạnh
            previewGhostInstance.transform.position = Vector3.Lerp(
                previewGhostInstance.transform.position,
                targetSnapPos,
                Time.deltaTime * smoothSpeed
            );

            previewGhostInstance.SetPlacementValidity(isHoveringValidPosition);
        }
    }

    /// <summary>
    /// Tìm vị trí ghép cạnh khít 100% gần nhất với con trỏ chuột theo mạng lưới Super-Hexagon chuẩn
    /// </summary>
    private bool TryFindBestSuperHexSnap(HexCoordinates mouseHex, out HexCoordinates bestSnapCenter)
    {
        bestSnapCenter = mouseHex;
        if (worldGenerator == null || worldGenerator.MapTiles == null || currentCluster == null) return false;

        HashSet<HexCoordinates> candidateCenters = new HashSet<HexCoordinates>();
        HexCoordinates[] offsets = GetSuperHexOffsets(clusterRadius);

        // 1. Quét 6 vị trí ghép cạnh chuẩn trên mạng lưới quanh các tâm vùng đã có
        foreach (var center in placedClusterCenters)
        {
            for (int i = 0; i < offsets.Length; i++)
            {
                HexCoordinates candidate = center + offsets[i];

                // Nếu tâm này chưa từng được đặt
                if (!placedClusterCenters.Contains(candidate))
                {
                    // Kiểm tra xem vị trí này có hợp lệ không (không trùng đè và dính liền bản đồ)
                    if (IsRegionPlacementValid(candidate))
                    {
                        candidateCenters.Add(candidate);
                    }
                }
            }
        }

        if (candidateCenters.Count == 0) return false;

        // 2. Tìm điểm Snap có khoảng cách gần nhất với vị trí chuột
        int minDistance = int.MaxValue;
        bool found = false;

        foreach (var candidate in candidateCenters)
        {
            int dist = HexCoordinates.Distance(mouseHex, candidate);
            if (dist < minDistance)
            {
                minDistance = dist;
                bestSnapCenter = candidate;
                found = true;
            }
        }

        // Nếu chuột ở quá xa đảo (khoảng cách > bán kính hút nam châm), không tự hút snap
        int maxSnapDist = clusterRadius * 3 + 2;
        if (minDistance > maxSnapDist)
        {
            return false;
        }

        return found;
    }

    /// <summary>
    /// Kiểm tra 37 ô của vùng R=3 tại vị trí candidateCenter có hoàn toàn trống và tiếp giáp map không
    /// </summary>
    private bool IsRegionPlacementValid(HexCoordinates candidateCenter)
    {
        var islands = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
        if (islands != null && !islands.AllowsExpansion(candidateCenter)) return false;
        if (worldGenerator == null || worldGenerator.MapTiles == null || currentCluster == null) return false;
        var existingTiles = worldGenerator.MapTiles;

        bool touchesMap = false;

        foreach (var tile in currentCluster.tiles)
        {
            // Tọa độ tương đối đã qua phép xoay
            HexCoordinates rotatedRel = tile.relativeCoord.Rotate60Clockwise(currentRotationStep);
            HexCoordinates worldHex = candidateCenter + rotatedRel;

            // 1. Tuyệt đối không được trùng đè lên bất kỳ ô nào đã có
            if (existingTiles.ContainsKey(worldHex))
            {
                return false;
            }

            // 2. Phải có ít nhất 1 ô tiếp xúc với bản đồ hiện tại
            if (!touchesMap)
            {
                for (int d = 0; d < 6; d++)
                {
                    HexCoordinates neighborHex = worldHex.GetNeighbor(d);
                    if (existingTiles.ContainsKey(neighborHex))
                    {
                        touchesMap = true;
                    }
                }
            }
        }

        return touchesMap;
    }

    /// <summary>
    /// Đặt thực tế các khối của vùng vào bản đồ
    /// </summary>
    private void ConfirmPlacement()
    {
        if (worldGenerator == null || availableExpansionCharges <= 0 || !IsRegionPlacementValid(currentHoverHex)) return;

        int expansionCost = GetNextExpansionCoinCost();
        if (expansionCost > 0 && CurrencyWallet.Instance != null &&
            !CurrencyWallet.Instance.TrySpend(expansionCost, CoinReason.IslandUnlock))
        {
            HexPlacementPreviewHUD.ShowFeedbackToast($"Need {expansionCost} Coins to expand land!");
            CancelPlacement();
            return;
        }

        var activeIslands = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
        var islandDefinition = activeIslands?.Catalog.Find(activeIslands.ActiveIslandId);
        bool useTerrainZones = islandDefinition?.terrainZones?.Length > 0;
        foreach (var tile in currentCluster.tiles)
        {
            // Tọa độ đã qua phép xoay
            HexCoordinates rotatedRel = tile.relativeCoord.Rotate60Clockwise(currentRotationStep);
            HexCoordinates targetCoord = currentHoverHex + rotatedRel;

            int levelIndex = Mathf.Clamp(tile.prefabIndex, 0, terrainPrefabs.Length - 1);
            if (useTerrainZones)
            {
                var terrain = islandDefinition.TerrainAt(targetCoord);
                var land = worldGenerator.CreateTile(targetCoord, terrain[levelIndex], levelIndex, !islandDefinition.allowsRain,
                    Quaternion.Euler(0f, currentRotationStep * 60f, 0f));
                if (land != null)
                    LumiWorld.Acs.DisasterRuntimeManager.Instance?.SeedReclamationObstacle(targetCoord, currentHoverHex);
                continue;
            }
            GameObject prefabToSpawn = terrainPrefabs[levelIndex];

            Vector3 worldPos = HexMetrics.HexToWorldPosition(targetCoord, worldGenerator != null ? worldGenerator.SpawnOffsetY : HexMetrics.DefaultTileY);
            Quaternion spawnRot = Quaternion.Euler(0f, currentRotationStep * 60f, 0f);

                        GameObject tileInstance = Instantiate(prefabToSpawn, worldPos, spawnRot, worldGenerator.transform);
            tileInstance.name = $"Hex_{targetCoord.Q}_{targetCoord.R}_[{prefabToSpawn.name}]_Type{levelIndex}";

            if (tileInstance.GetComponent<Collider>() == null)
            {
                MeshFilter mf = tileInstance.GetComponentInChildren<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    if (mf.sharedMesh.isReadable)
                    {
                        MeshCollider mc = tileInstance.AddComponent<MeshCollider>();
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

            HexTileInfo tileInfo = tileInstance.AddComponent<HexTileInfo>();
            tileInfo.sourcePrefab = prefabToSpawn;
            tileInfo.terrainTypeIndex = levelIndex;
            tileInfo.hasLushEnvironment = prefabToSpawn.name.IndexOf("_Lush", System.StringComparison.OrdinalIgnoreCase) >= 0;
            tileInfo.coordinates = targetCoord;

            // Lưu vào dữ liệu Map
            worldGenerator.MapTiles.Add(targetCoord, tileInstance);
            LumiWorld.Acs.DisasterRuntimeManager.Instance?.SeedReclamationObstacle(targetCoord, currentHoverHex);
        }

        // Ghi nhận tâm vùng mới vào danh sách Super-Hex
        placedClusterCenters.Add(currentHoverHex);
        GameAudioManager.Instance?.PlayLandExpand();

        // Tiêu hao 1 lượt mở rộng đất và khóa lại nếu hết lượt
        availableExpansionCharges = Mathf.Max(0, availableExpansionCharges - 1);
        UpdateCreateButtonState();
        OnExpansionChargesChanged?.Invoke(availableExpansionCharges);

        // Tặng ngay gói thẻ bài khai hoang vào tay để có bài phủ xanh mảng đất mới
        if (landPlacementRewardCards != null && landPlacementRewardCards.Count > 0 && CardDeskController.Instance != null)
        {
            var grantedKit = new List<CardData>();
            var island = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
            if (island != null && island.ActiveIslandId != "starter")
            {
                var definition = island.Catalog.Find(island.ActiveIslandId);
                var nature = definition.startingNature[Random.Range(0, definition.startingNature.Length)];
                for (int i = 0; i < 3; i++) { CardDeskController.Instance.AddRewardCard(nature); grantedKit.Add(nature); }
                var supplies = new List<CardData>();
                if (definition.allowsRain && definition.rainCard != null)
                    supplies.Add(definition.rainCard);
                if (definition.startingTools != null)
                {
                    foreach (var tool in definition.startingTools)
                    {
                        if (tool != null && !supplies.Contains(tool))
                            supplies.Add(tool);
                    }
                }
                foreach (var supply in supplies)
                    if (supply != null && !supply.IsTerraformTool())
                    {
                        int count = supply.IsRainbowSunbreak() ? Mathf.Min(2, definition.startingRain) : definition.startingRain;
                        for (int i = 0; i < count; i++)
                        {
                            CardDeskController.Instance.AddRewardCard(supply);
                            grantedKit.Add(supply);
                        }
                    }
            }
            else
            foreach (var card in landPlacementRewardCards)
            {
                if (card != null)
                {
                    CardDeskController.Instance.AddRewardCard(card);
                    grantedKit.Add(card);
                }
            }
            CardRewardFlyFx.Play(grantedKit, "LAND EXPANSION KIT!");
        }

        WorldSaveSystem.MarkDirty();
        // Kết thúc lượt đặt hiện tại
        CancelPlacement();
    }

    /// <summary>
    /// Hủy bỏ mô phỏng
    /// </summary>
    public void CancelPlacement()
    {
        bool wasInPlacement = isInPlacementMode;
        isInPlacementMode = false;
        currentCluster = null;

        if (previewGhostInstance != null)
        {
            Destroy(previewGhostInstance.gameObject);
            previewGhostInstance = null;
        }

        if (wasInPlacement)
        {
            OnPlacementModeChanged?.Invoke(false);
        }
    }
}
