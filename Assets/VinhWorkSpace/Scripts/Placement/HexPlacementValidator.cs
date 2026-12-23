using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Chuyên trách việc kiểm tra logic hợp lệ khi đặt bài lên ô lục giác
/// (Ô đã bị chiếm dụng chưa, loại địa hình có thỏa mãn điều kiện của lá bài không, quy mô cụm Biome).
/// </summary>
public class HexPlacementValidator : MonoBehaviour
{
    [Header("Biome Cluster Limit (Giới hạn quy mô Biome)")]
    [Tooltip("Bật/Tắt giới hạn số ô lục giác tối đa trong một Cụm Biome")]
    [SerializeField] private bool enableBiomeSizeLimit = true;

    [Tooltip("Số ô lục giác tối đa cho phép trong một Cụm Biome (mặc định = 10). Nếu người chơi ghép thêm ô làm cụm vượt quá số này sẽ bị chặn.")]
    [SerializeField] private int maxTilesPerBiome = 10;

    private const string BuildingsCreaturesSeparateError = "Buildings and creatures cannot share a tile.";

    private string lastValidationError = "";

    public bool EnableBiomeSizeLimit
    {
        get => enableBiomeSizeLimit;
        set => enableBiomeSizeLimit = value;
    }

    public int MaxTilesPerBiome
    {
        get => maxTilesPerBiome;
        set => maxTilesPerBiome = value;
    }

    public string LastValidationError => lastValidationError;
    /// <summary>
    /// Kiểm tra ô có thỏa mãn toàn bộ điều kiện để đặt lá bài hiện tại hay không
    /// </summary>
    public bool ValidatePlacement(
        HexCoordinates coords, 
        HexWorldGenerator worldGen, 
        CardData cardData, 
        out GameObject tileObj)
    {
        tileObj = null;
        lastValidationError = string.Empty;
        if (worldGen == null || worldGen.MapTiles == null) return false;

        if (!worldGen.MapTiles.TryGetValue(coords, out tileObj) || tileObj == null)
        {
            return false;
        }

        bool useHabitatRules = LumiWorld.Acs.HabitatRuntimeManager.TryGetActive(out var habitatManager);
        if (!LumiWorld.Acs.Islands.IslandPlacementRules.CanUse(cardData, coords, tileObj, out lastValidationError)) return false;
        if (cardData != null && cardData.IsWindSweep())
        {
            if (!LumiWorld.Acs.DisasterRuntimeManager.TryGetActive(out var windManager))
            {
                lastValidationError = "Wind Sweep is unavailable.";
                return false;
            }
            return windManager.CanSweep(coords, tileObj, out lastValidationError);
        }
        if (cardData != null && cardData.IsThermalWarmth())
        {
            if (!LumiWorld.Acs.DisasterRuntimeManager.TryGetActive(out var thermalManager))
            {
                lastValidationError = "Thermal Warmth is unavailable.";
                return false;
            }
            return thermalManager.CanUseThermalWarmth(coords, tileObj, out lastValidationError);
        }
        if (cardData != null && cardData.IsRainbowSunbreak())
        {
            if (!LumiWorld.Acs.DisasterRuntimeManager.TryGetActive(out var sunbreakManager))
            {
                lastValidationError = "Rainbow Sunbreak is unavailable.";
                return false;
            }
            return sunbreakManager.CanUseRainbowSunbreak(coords, tileObj, out lastValidationError);
        }
        if (cardData != null && cardData.IsSolumbraShift())
        {
            if (!LumiWorld.Acs.DisasterRuntimeManager.TryGetActive(out var shiftManager))
            {
                lastValidationError = "Solumbra Shift is unavailable.";
                return false;
            }
            return shiftManager.CanUseSolumbraShift(coords, tileObj, out lastValidationError);
        }
        if (cardData != null && cardData.IsDivineRevival())
        {
            if (!LumiWorld.Acs.DisasterRuntimeManager.TryGetActive(out var revivalManager))
            {
                lastValidationError = "Divine Revival is unavailable.";
                return false;
            }
            return revivalManager.CanReviveTile(coords, tileObj, out lastValidationError);
        }
        if (cardData != null && cardData.IsRestoreCard())
        {
            HexTileInfo info = tileObj.GetComponent<HexTileInfo>();
            if (info == null) return false;
            // A tile hit by a disaster (fire, drought, cyclone, barren land, obstacle, ash) must be
            // cleared with Rain first; the Restore card cannot be used to skip a disaster.
            if (HexSinglePlacementController.HasDisasterForRestore(tileObj))
            {
                lastValidationError = "This tile is hit by a disaster. Clear it with Rain before restoring it.";
                return false;
            }
            // Save cũ có thể thiếu hoặc ghi nhầm ô đất gốc (bằng chính ô Lush hiện tại): suy ra lại trước khi kiểm tra.
            HexSinglePlacementController.RepairOriginalTileState(tileObj);
            if (!info.hasOriginalTileState || info.originalSourcePrefab == null)
            {
                lastValidationError = "This tile has no saved original terrain to restore.";
                return false;
            }

            bool canRestore = info.sourcePrefab != info.originalSourcePrefab;
            foreach (PlacedCard placed in tileObj.GetComponentsInChildren<PlacedCard>(true))
                // Thẻ Nature không "chiếm ô" (occupiesTile = false); ở các đảo không có Rain ô đất cũng không đổi model,
                // nên phải tính cả thẻ sẽ được trả về tay.
                if (placed != null && (placed.cardData == null || placed.cardData.occupiesTile ||
                                       HexSinglePlacementController.ShouldReturnCardFromRestoredTile(placed.cardData))) { canRestore = true; break; }
            var restoreState = tileObj.GetComponent<LumiWorld.Acs.TileDisasterState>();
            if (restoreState != null && (restoreState.aridity > 0f || restoreState.hasReceivedWater)) canRestore = true;
            if (!canRestore)
            {
                lastValidationError = "There are no occupying cards or terrain changes to restore.";
                return false;
            }
            return true;
        }
        if (cardData != null && cardData.elevationChange != 0) return true;

        // 0. Kiểm tra thẻ Mưa (Rain Card) và trạng thái thiên tai / cháy rụi (isBurned)
        var disasterState = tileObj != null ? tileObj.GetComponent<LumiWorld.Acs.TileDisasterState>() : null;
        bool hasDisasterOrBurned = disasterState != null && (disasterState.HasAnyDisaster || disasterState.isBurned);
        bool hasPendingFire = LumiWorld.Acs.DisasterRuntimeManager.TryGetActive(out var disasterManager) &&
                              disasterManager.IsTilePendingFire(tileObj);
        bool isRainCard = cardData != null && cardData.IsRainCard();

        if (isRainCard)
        {
            if (disasterState != null &&
                LumiWorld.Acs.DisasterRuntimeManager.HasActiveSunbreakCurableDisaster(disasterState) &&
                !disasterState.isBurned &&
                !disasterState.Has(LumiWorld.Acs.DisasterKind.ForestFire) &&
                !disasterState.Has(LumiWorld.Acs.DisasterKind.Drought))
            {
                lastValidationError = "Cannot use Rain on this storm — dispel it with Rainbow Sunbreak (Wet Island).";
                return false;
            }

            if (disasterState != null && !cardData.IsPouringRainCard())
            {
                foreach (var pair in disasterState.ActiveDisasters)
                {
                    if (LumiWorld.Acs.DisasterCatalog.RequiredRainStrength(pair.Key) > (int)LumiWorld.Acs.DisasterRainStrength.Light)
                    {
                        lastValidationError = $"Requires Pouring Rain (Wet Island) to stop {LumiWorld.Acs.DisasterCatalog.DisplayName(pair.Key)}.";
                        return false;
                    }
                }
            }

            // Nếu ô đang có thiên tai (cháy rừng, bão cát, sóng nhiệt, núi lửa...) hoặc đang bị cháy rụi (isBurned)
            // -> CHO PHÉP thả thẻ Mưa phù hợp để dập / phục hồi đất!
            if (hasDisasterOrBurned || hasPendingFire)
            {
                lastValidationError = "";
                return true;
            }

            // Rain biến đổi địa hình thay cả khối ô, sẽ xóa luôn đoạn suối mà mạng sông và bản lưu không hay biết
            if (RiverNetworkManager.Instance != null && RiverNetworkManager.Instance.HasRiver(coords))
            {
                lastValidationError = "This tile already has a stream.";
                return false;
            }

            // Nếu không có thiên tai, kiểm tra xem ô có phải là ô đất khô Arid cần cải tạo hay không
            if (!cardData.IsTileTransformCard() || !cardData.IsTileAllowed(tileObj, worldGen))
            {
                lastValidationError = "This tile has no disaster and is already lush, no need for rain";
                return false;
            }

            // Ô đất khô đã được biến đổi trước đó thì không cho đặt thêm
            PlacedCard[] transformCards = tileObj.GetComponentsInChildren<PlacedCard>();
            foreach (var pc in transformCards)
            {
                if (pc != null && pc.cardData != null && pc.cardData.IsTileTransformCard())
                {
                    lastValidationError = "This tile has already been transformed";
                    return false;
                }
            }

            lastValidationError = "";
            return true;
        }

        // Nếu ô đang bị cháy tro tàn (isBurned), CHẶN các thẻ khác (Terrain, Creature, Building)
        // và yêu cầu người chơi phải dùng thẻ Mưa để dọn tàn tích trước!
        if (disasterState != null && disasterState.isBurned)
        {
            lastValidationError = "This tile is burned to ashes. Use a Rain card to clear ruins first!";
            return false;
        }

        // Nếu ô đang có thiên tai hoạt động (cháy rừng, lốc xoáy...), chặn đặt thẻ thường
        if (disasterState != null && disasterState.HasAnyDisaster)
        {
            lastValidationError = "A disaster is currently active on this tile, cannot place card!";
            return false;
        }

        // Thẻ Xúc Tác Lai Tạo (Silver / Golden Essence) chỉ dùng bên trong Creation Lab, không đặt lên ô lục giác
        if (cardData != null && cardData.IsBreedingCatalyst())
        {
            lastValidationError = "Use this Essence card inside the Creation Lab when breeding!";
            return false;
        }

        // 0.8 Kiểm tra thẻ Sông Suối (River Card)
        if (cardData != null && cardData.IsRiverCard())
        {
            // Ô đã có dòng suối từ trước -> Không cho đặt đè
            if (RiverNetworkManager.Instance != null && RiverNetworkManager.Instance.HasRiver(coords))
            {
                lastValidationError = "This tile already has a stream!";
                return false;
            }

            // Cho phép đặt suối chảy qua ô đã có Biome HOẶC ô đã có Building
            if (!HasPlacedTerrain(tileObj) && tileObj.GetComponent<SettlementTile>() == null)
            {
                lastValidationError = "Must place a Biome or Settlement card before opening a stream!";
                return false;
            }

            // Quy tắc đặt suối: Khởi nguồn từ đỉnh cao nhất & Nối tiếp dòng chảy dốc xuống (Elevation Origin & Downhill Rule)
            HexTileInfo tileInfo = tileObj.GetComponent<HexTileInfo>();
            var (targetTopY, _, _) = HexBiomeClusterConnector.GetTileHeightLevels(tileObj);

            List<HexCoordinates> riverNeighbors = new List<HexCoordinates>();
            if (RiverNetworkManager.Instance != null)
            {
                for (int dir = 0; dir < 6; dir++)
                {
                    HexCoordinates n = coords.GetNeighbor(dir);
                    if (RiverNetworkManager.Instance.HasRiver(n))
                    {
                        riverNeighbors.Add(n);
                    }
                }
            }

            // TRƯỜNG HỢP 1: ĐẶT Ô THƯỢNG NGUỒN (Độc lập, chưa kề ô suối nào)
            if (riverNeighbors.Count == 0)
            {
                // Thượng nguồn BẮT BUỘC phải bắt đầu từ Tầng trung (Tier 1) hoặc Tầng cao (Tier 2): topY >= 1.35m
                // Không cho phép đặt nguồn ở vùng thung lũng trũng thấp nhất (Tier 0)
                if (targetTopY < 1.35f)
                {
                    lastValidationError = "River source must start from Middle Tier (hill) or High Tier (mountain) for downstream slope!";
                    return false;
                }
            }
            // TRƯỜNG HỢP 2: NỐI TIẾP DÒNG SUỐI ĐÃ CÓ (Kề ít nhất 1 ô suối)
            else
            {
                // DỐC ĐỊA HÌNH: Nước chỉ chảy dốc xuống hoặc bằng phẳng, TUYỆT ĐỐI không thể chảy ngược lên dốc cao hơn!
                bool canFlowDownhill = false;
                foreach (var nCoords in riverNeighbors)
                {
                    if (worldGen.MapTiles.TryGetValue(nCoords, out GameObject nTileObj) && nTileObj != null)
                    {
                        var (nTopY, _, _) = HexBiomeClusterConnector.GetTileHeightLevels(nTileObj);
                        if (targetTopY <= nTopY + 0.15f)
                        {
                            canFlowDownhill = true;
                            break;
                        }
                    }
                }

                if (!canFlowDownhill)
                {
                    lastValidationError = "Water cannot flow uphill to a higher elevation!";
                    return false;
                }

                if (targetTopY < 1.35f && RiverNetworkManager.Instance != null &&
                    !RiverNetworkManager.Instance.CanFormAnyConnection(coords, targetTopY, worldGen))
                {
                    lastValidationError = "Cannot connect stream here without creating an isolated pond!";
                    return false;
                }
            }

            lastValidationError = "";
            return true;
        }

        // 1. Phân biệt theo loại thẻ:
        if (cardData != null && cardData.cardType == CardType.Creature)
        {
            // Tách thú ra khỏi building: Thú chỉ sinh sống nơi thiên nhiên hoang dã, không cư ngụ trong khu dân cư
            if (tileObj.GetComponent<SettlementTile>() != null)
            {
                lastValidationError = BuildingsCreaturesSeparateError;
                return false;
            }

            // Thú bắt buộc phải có môi trường sống: Ô phải ĐÃ CÓ thẻ bài loại Terrain được đặt lên trước đó!
            // (Kể cả khi ô đã được tưới Rain thành Lush, người chơi vẫn BẮT BUỘC phải đặt thẻ Terrain lên trước rồi mới được đặt thú)
            if (!HasPlacedTerrain(tileObj))
            {
                lastValidationError = "Must place a Terrain card before placing a creature.";
                return false;
            }

            if (useHabitatRules)
            {
                if (!habitatManager.CanPlaceCreature(cardData, GetPlacedTerrainCard(tileObj), coords, out lastValidationError))
                    return false;
            }
            else
            {
                CardData terrainCard = GetPlacedTerrainCard(tileObj);
                var (clusterSize, creatureCount) = GetClusterCreatureStats(coords, terrainCard, worldGen);
                if (clusterSize < 3)
                {
                    lastValidationError = $"Biome cluster requires at least 3 Nature tiles to raise creatures (Currently: {clusterSize} tiles)";
                    return false;
                }

                int capacity = CalculateClusterCreatureCapacity(clusterSize);
                if (creatureCount >= capacity)
                {
                    lastValidationError = $"Biome cluster has reached max creature capacity ({creatureCount}/{capacity}). Expand the cluster (milestones: 3/6/9 tiles)";
                    return false;
                }
            }
        }
        else if (cardData != null && cardData.cardType == CardType.Terrain)
        {
            // Ô này đã có thẻ Terrain từ trước thì không được đè thêm thẻ Terrain khác
            if (HasPlacedTerrain(tileObj))
            {
                lastValidationError = "This tile already has terrain.";
                return false;
            }

            // Ô đã có Building/Settlement thì không đặt Terrain/Biome đè lên
            if (tileObj.GetComponent<SettlementTile>() != null)
            {
                lastValidationError = "This tile already has a settlement!";
                return false;
            }

            if (IsTileOccupied(tileObj))
            {
                lastValidationError = "This tile is already occupied.";
                return false;
            }
        }
        else if (cardData != null && cardData.IsSettlementCard())
        {
            // Chỉ cho phép đặt Building trên ô đã tưới nước (Lush) và CHƯA có Biome/Terrain
            if (HasPlacedTerrain(tileObj))
            {
                lastValidationError = "Buildings can only be placed on watered tiles without a biome.";
                return false;
            }

            // Bắt buộc ô phải được tưới nước trước (đất tươi tốt / Lush) bằng thẻ Mưa (Rain)
            if (!IsWateredTile(tileObj))
            {
                lastValidationError = "This tile is dry and arid. You must water it with a Rain card first!";
                return false;
            }

            // Đã có khu dân cư / thành phố trên ô này -> Không cho đặt chồng
            if (tileObj.GetComponent<SettlementTile>() != null)
            {
                lastValidationError = "This tile already has a settlement!";
                return false;
            }

            if (HasPlacedCreature(tileObj))
            {
                lastValidationError = BuildingsCreaturesSeparateError;
                return false;
            }

            if (cardData.onePerIsland && SettlementClusterManager.Instance != null)
            {
                string islandAtHex = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance != null
                    ? (LumiWorld.Acs.Islands.IslandRuntimeManager.Instance.IslandAt(coords) ?? "starter")
                    : "starter";
                if (SettlementClusterManager.Instance.HasBuildingTypeOnIsland(cardData.GetBuildingTypeId(), islandAtHex))
                {
                    lastValidationError = $"Only 1 {cardData.GetBuildingDisplayName()} can be built per island.";
                    return false;
                }
            }

            if (IsTileOccupied(tileObj))
            {
                lastValidationError = "This tile is already occupied.";
                return false;
            }
        }
        else
        {
            // Các thẻ Building khác không thuộc Settlement: vẫn bắt buộc ô phải có Terrain
            if (cardData != null && cardData.cardType == CardType.Building && !HasPlacedTerrain(tileObj))
            {
                lastValidationError = "Must place a Terrain card before placing a building.";
                return false;
            }

            if (IsTileOccupied(tileObj))
            {
                lastValidationError = "This tile is already occupied.";
                return false;
            }
        }

        // Không cho phép đặt thêm thẻ biến đổi địa hình (như Rain) nếu ô này đã có thẻ biến đổi địa hình từ trước
        if (cardData != null && cardData.IsTileTransformCard())
        {
            PlacedCard[] placedCards = tileObj.GetComponentsInChildren<PlacedCard>();
            foreach (var pc in placedCards)
            {
                if (pc != null && pc.cardData != null && pc.cardData.IsTileTransformCard())
                {
                    lastValidationError = "This tile has already been transformed.";
                    return false;
                }
            }
        }

        // Mapped creature residency follows GDD affinities; physical prefab lists remain for other cards.
        if (cardData != null && !LumiWorld.Acs.Islands.IslandPlacementRules.UsesPreparedNaturePlacement(cardData) && !(useHabitatRules && cardData.cardType == CardType.Creature) && !cardData.IsTileAllowed(tileObj, worldGen))
        {
            lastValidationError = "Terrain is not suitable for this creature/card.";
            return false;
        }

        lastValidationError = "";
        return true;
    }

    /// <summary>
    /// Kiểm tra xem tọa độ ô lục giác đã có vật thể / công trình nào chiếm chỗ chưa
    /// </summary>
    public bool IsTileOccupied(HexCoordinates coords, HexWorldGenerator worldGen)
    {
        if (worldGen == null || worldGen.MapTiles == null) return false;
        if (worldGen.MapTiles.TryGetValue(coords, out GameObject tileObj))
        {
            return IsTileOccupied(tileObj);
        }
        return false;
    }

    /// <summary>
    /// Kiểm tra xem GameObject của ô lục giác đã có công trình, thẻ bài hoặc habitat chưa
    /// </summary>
    public bool IsTileOccupied(GameObject tileObj)
    {
        if (tileObj == null) return false;

        // 1. Kiểm tra Settlement trên ô
        if (tileObj.GetComponent<SettlementTile>() != null)
        {
            return true;
        }

        // 2. Kiểm tra xem tile có chứa container Habitat_ không
        for (int i = 0; i < tileObj.transform.childCount; i++)
        {
            Transform child = tileObj.transform.GetChild(i);
            if (child != null && child.name.StartsWith("Habitat_"))
            {
                return true;
            }
        }

        // 3. Kiểm tra xem tile hoặc các object con của tile đã gắn PlacedCard loại chiếm ô thật sự không
        // (Thẻ tưới nước Rain / TileTransform và dòng suối River chỉ là record địa hình, không bao giờ tính là chiếm chỗ)
        PlacedCard[] placedCards = tileObj.GetComponentsInChildren<PlacedCard>();
        foreach (var pc in placedCards)
        {
            if (pc == null) continue;
            if (pc.cardData != null)
            {
                BreedingManager.SanitizeNonHybridCardIfCorrupted(pc.cardData);
                if (pc.cardData.IsTileTransformCard() || pc.cardData.IsRiverCard())
                    continue;
                if (pc.cardData.occupiesTile)
                    return true;
            }
        }

        // 4. Nếu không có Settlement, không có Habitat_ và không có PlacedCard chiếm chỗ nào,
        // nhưng cờ isOccupied lại đang bật (ví dụ bị kẹt từ lần tưới Rain cũ), tự động giải phóng cờ kẹt.
        HexTileInfo tileInfo = tileObj.GetComponent<HexTileInfo>();
        if (tileInfo != null && tileInfo.isOccupied)
        {
            tileInfo.isOccupied = false;
        }

        return false;
    }

    /// <summary>
    /// Kiểm tra xem ô lục giác đã có sinh vật (Creature) nào sinh sống chưa
    /// </summary>
    public bool HasPlacedCreature(GameObject tileObj) => CountPlacedCreatures(tileObj) > 0;

    /// <summary>
    /// Đếm số lượng sinh vật (Creature) đang gắn trên ô lục giác này
    /// </summary>
    public int CountPlacedCreatures(GameObject tileObj)
    {
        if (tileObj == null) return 0;

        int count = 0;
        PlacedCard[] placedCards = tileObj.GetComponentsInChildren<PlacedCard>();
        foreach (var pc in placedCards)
        {
            if (pc != null && pc.CardType == CardType.Creature)
            {
                count++;
            }
        }
        return count;
    }

    /// <summary>
    /// Kiểm tra xem ô lục giác đã được tưới nước (Lush / Đất tươi tốt sau khi dùng thẻ Mưa) hay chưa.
    /// </summary>
    public bool IsWateredTile(GameObject tileObj)
    {
        if (tileObj == null) return false;

        HexTileInfo info = tileObj.GetComponent<HexTileInfo>();
        if (info != null && info.hasLushEnvironment) return true;

        // Các đảo không dùng Mưa tưới (ví dụ Ember Dune: allowsRain == false) có ô sạch dùng được ngay không cần tưới
        var islands = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
        if (info != null && islands != null && islands.Catalog != null)
        {
            string region = islands.IslandAt(info.coordinates);
            if (!string.IsNullOrEmpty(region) && !islands.Catalog.AllowsRain(region))
            {
                var st = tileObj.GetComponent<LumiWorld.Acs.TileDisasterState>();
                if (st == null || (!st.IsArid && !st.hasObstacle && !st.isBurned && !st.HasAnyDisaster))
                    return true;
            }
        }

        if (tileObj.name.IndexOf("_Lush", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;

        // Hoặc kiểm tra xem có PlacedCard của Rain / TileTransform không
        PlacedCard[] pcs = tileObj.GetComponentsInChildren<PlacedCard>();
        foreach (var pc in pcs)
        {
            if (pc != null && pc.cardData != null && pc.cardData.IsTileTransformCard())
                return true;
        }

        return false;
    }

    /// <summary>
    /// Kiểm tra xem ô lục giác đã có thẻ bài loại địa hình (Terrain) được đặt lên chưa.
    /// Bắt buộc ô phải có PlacedCard thuộc CardType.Terrain (hoặc container Habitat_ sinh ra từ thẻ Terrain).
    /// Việc chỉ mới dùng thẻ Rain làm đất tươi tốt (Lush) chưa đủ điều kiện, người chơi bắt buộc phải đặt thẻ Terrain lên trước!
    /// </summary>
    public bool HasPlacedTerrain(GameObject tileObj)
    {
        if (tileObj == null) return false;

        // 1. Kiểm tra PlacedCard loại Terrain trên ô
        PlacedCard[] placedCards = tileObj.GetComponentsInChildren<PlacedCard>();
        foreach (var pc in placedCards)
        {
            if (pc != null && pc.CardType == CardType.Terrain)
            {
                return true;
            }
        }

        // 2. Kiểm tra container Habitat_ đã sinh cây cối/cỏ hoa từ thẻ Terrain
        for (int i = 0; i < tileObj.transform.childCount; i++)
        {
            Transform child = tileObj.transform.GetChild(i);
            if (child != null && child.name.StartsWith("Habitat_"))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Giữ tương thích ngược cho các lời gọi cũ
    /// </summary>
    public bool HasPlacedTerrainOrHabitat(GameObject tileObj)
    {
        return HasPlacedTerrain(tileObj);
    }

    /// <summary>
    /// Tính toán kích thước cụm Biome nếu người chơi đặt lá bài địa hình này vào tọa độ targetHex.
    /// Trả về tổng số ô của cụm Biome sau khi sáp nhập.
    /// </summary>
    public int CalculateProspectiveClusterSize(HexCoordinates targetHex, CardData terrainCard, HexWorldGenerator worldGen)
    {
        if (worldGen == null || worldGen.MapTiles == null || terrainCard == null) return 1;

        HashSet<HexCoordinates> prospectiveCluster = new HashSet<HexCoordinates>();
        Queue<HexCoordinates> queue = new Queue<HexCoordinates>();

        prospectiveCluster.Add(targetHex);

        // Quét 6 hướng láng giềng của ô đang muốn đặt
        for (int dir = 0; dir < 6; dir++)
        {
            HexCoordinates neighborHex = targetHex.GetNeighbor(dir);
            if (prospectiveCluster.Contains(neighborHex)) continue;

            if (worldGen.MapTiles.TryGetValue(neighborHex, out GameObject neighborTile) && neighborTile != null &&
                !HasSettlement(neighborTile))
            {
                CardData neighborTerrain = GetPlacedTerrainCard(neighborTile);
                if (neighborTerrain != null && IsMatchingTerrainOrBiome(terrainCard, neighborTerrain))
                {
                    prospectiveCluster.Add(neighborHex);
                    queue.Enqueue(neighborHex);
                }
            }
        }

        // Lan truyền BFS qua tất cả các ô đã kết nối thuộc cùng cụm
        while (queue.Count > 0)
        {
            HexCoordinates current = queue.Dequeue();

            for (int dir = 0; dir < 6; dir++)
            {
                HexCoordinates nextHex = current.GetNeighbor(dir);
                if (prospectiveCluster.Contains(nextHex)) continue;

                if (worldGen.MapTiles.TryGetValue(nextHex, out GameObject nextTile) && nextTile != null &&
                    !HasSettlement(nextTile))
                {
                    CardData nextTerrain = GetPlacedTerrainCard(nextTile);
                    if (nextTerrain != null && IsMatchingTerrainOrBiome(terrainCard, nextTerrain))
                    {
                        prospectiveCluster.Add(nextHex);
                        queue.Enqueue(nextHex);
                    }
                }
            }
        }

        return prospectiveCluster.Count;
    }

    /// <summary>
    /// Lấy thẻ Terrain đã đặt trên ô lục giác (nếu có)
    /// </summary>
    public CardData GetPlacedTerrainCard(GameObject tileObj)
    {
        if (tileObj == null) return null;
        PlacedCard[] placedCards = tileObj.GetComponentsInChildren<PlacedCard>();
        foreach (var pc in placedCards)
        {
            if (pc != null && pc.cardData != null)
            {
                if (pc.CardType == CardType.Terrain || pc.cardData.HasHabitatProps())
                {
                    return pc.cardData;
                }
            }
        }
        return null;
    }

    /// <summary>
    /// Kiểm tra xem hai thẻ địa hình có thuộc cùng một Biome hay không
    /// </summary>
    public static bool IsMatchingTerrainOrBiome(CardData a, CardData b)
    {
        return HexBiomeClusterConnector.AreNatureCardsMatching(a, b);
    }

    /// <summary>
    /// Tính toán sức chứa thú tối đa của một cụm Biome theo các mốc 3, 6, 9 ô:
    /// - Dưới 3 ô: 0 thú (chưa đủ điều kiện hình thành sinh thái)
    /// - 3 đến 5 ô: 1 thú
    /// - 6 đến 8 ô: 2 thú
    /// - 9 ô trở lên: 3 thú
    /// </summary>
    public static int CalculateClusterCreatureCapacity(int hexCount)
    {
        if (hexCount < 3) return 0;
        return Mathf.Clamp(hexCount / 3, 1, 3);
    }

    private static bool HasSettlement(GameObject tileObj)
    {
        return tileObj != null && tileObj.GetComponent<SettlementTile>() != null;
    }

    private static int GetCreatureCapacity(int hexCount, bool useHabitatRules)
    {
        if (!useHabitatRules) return CalculateClusterCreatureCapacity(hexCount);
        if (hexCount >= 10) return 6;
        if (hexCount >= 6) return 4;
        if (hexCount >= 3) return 2;
        return 0;
    }

    /// <summary>
    /// Tìm một ô Biome an toàn (chưa có Settlement, ưu tiên chưa có Creature) trong phần còn lại của cụm để thú né/chuyển sang.
    /// </summary>
    public bool FindSafeBiomeRelocationTile(
        HexCoordinates excludedHex,
        CardData terrainCard,
        HexWorldGenerator worldGen,
        out HexCoordinates safeHex,
        out GameObject safeTileObj)
    {
        safeHex = default;
        safeTileObj = null;
        if (worldGen == null || worldGen.MapTiles == null || terrainCard == null) return false;

        var habitat = LumiWorld.Acs.HabitatRuntimeManager.TryGetActive(out var habitats)
            ? habitats.FindHabitatByHex(excludedHex) : null;

        GameObject fallbackTile = null;
        HexCoordinates fallbackHex = default;
        HashSet<HexCoordinates> visited = new HashSet<HexCoordinates> { excludedHex };
        Queue<HexCoordinates> queue = new Queue<HexCoordinates>();

        for (int dir = 0; dir < 6; dir++)
        {
            HexCoordinates nHex = excludedHex.GetNeighbor(dir);
            if (habitat != null && !habitat.ContainsHex(nHex)) continue;
            if (worldGen.MapTiles.TryGetValue(nHex, out GameObject nTile) && nTile != null && !HasSettlement(nTile))
            {
                CardData nTerrain = GetPlacedTerrainCard(nTile);
                if (nTerrain != null && IsMatchingTerrainOrBiome(terrainCard, nTerrain))
                {
                    visited.Add(nHex);
                    queue.Enqueue(nHex);
                }
            }
        }

        while (queue.Count > 0)
        {
            HexCoordinates current = queue.Dequeue();
            if (worldGen.MapTiles.TryGetValue(current, out GameObject currentTile) && currentTile != null)
            {
                if (!HasPlacedCreature(currentTile))
                {
                    safeHex = current;
                    safeTileObj = currentTile;
                    return true;
                }
                if (fallbackTile == null)
                {
                    fallbackTile = currentTile;
                    fallbackHex = current;
                }
            }

            for (int dir = 0; dir < 6; dir++)
            {
                HexCoordinates nextHex = current.GetNeighbor(dir);
                if (visited.Contains(nextHex)) continue;
                if (habitat != null && !habitat.ContainsHex(nextHex)) continue;
                if (worldGen.MapTiles.TryGetValue(nextHex, out GameObject nextTile) && nextTile != null && !HasSettlement(nextTile))
                {
                    CardData nextTerrain = GetPlacedTerrainCard(nextTile);
                    if (nextTerrain != null && IsMatchingTerrainOrBiome(terrainCard, nextTerrain))
                    {
                        visited.Add(nextHex);
                        queue.Enqueue(nextHex);
                    }
                }
            }
        }

        if (fallbackTile != null)
        {
            safeHex = fallbackHex;
            safeTileObj = fallbackTile;
            return true;
        }
        return false;
    }

    /// <summary>
    /// Kiểm tra xem sau khi tách removedHex khỏi cụm Biome (để xây Building),
    /// các cụm Biome con còn lại có đủ số ô để duy trì toàn bộ thú đang sống trên đó không.
    /// </summary>
    private bool CanRemoveTileFromBiomeCluster(
        HexCoordinates removedHex,
        CardData terrainCard,
        HexWorldGenerator worldGen,
        bool useHabitatRules,
        bool hasCreatureOnRemovedHex,
        out string reason)
    {
        reason = "";
        if (worldGen == null || worldGen.MapTiles == null || terrainCard == null) return true;

        HashSet<HexCoordinates> visited = new HashSet<HexCoordinates> { removedHex };
        bool canRelocateRemovedCreature = !hasCreatureOnRemovedHex;

        for (int dir = 0; dir < 6; dir++)
        {
            HexCoordinates seedHex = removedHex.GetNeighbor(dir);
            if (visited.Contains(seedHex)) continue;

            if (!worldGen.MapTiles.TryGetValue(seedHex, out GameObject seedTile) || seedTile == null ||
                HasSettlement(seedTile))
                continue;

            CardData seedTerrain = GetPlacedTerrainCard(seedTile);
            if (seedTerrain == null || !IsMatchingTerrainOrBiome(terrainCard, seedTerrain)) continue;

            int subClusterSize = 0;
            int creatureCount = 0;
            Queue<HexCoordinates> queue = new Queue<HexCoordinates>();
            visited.Add(seedHex);
            queue.Enqueue(seedHex);

            while (queue.Count > 0)
            {
                HexCoordinates current = queue.Dequeue();
                subClusterSize++;
                if (worldGen.MapTiles.TryGetValue(current, out GameObject currentTile) &&
                    currentTile != null && HasPlacedCreature(currentTile))
                {
                    creatureCount++;
                }

                for (int nDir = 0; nDir < 6; nDir++)
                {
                    HexCoordinates nextHex = current.GetNeighbor(nDir);
                    if (visited.Contains(nextHex)) continue;

                    if (worldGen.MapTiles.TryGetValue(nextHex, out GameObject nextTile) && nextTile != null &&
                        !HasSettlement(nextTile))
                    {
                        CardData nextTerrain = GetPlacedTerrainCard(nextTile);
                        if (nextTerrain != null && IsMatchingTerrainOrBiome(terrainCard, nextTerrain))
                        {
                            visited.Add(nextHex);
                            queue.Enqueue(nextHex);
                        }
                    }
                }
            }

            if (creatureCount > 0)
            {
                int capacity = GetCreatureCapacity(subClusterSize, useHabitatRules);
                if (subClusterSize < 3 || creatureCount > capacity)
                {
                    reason = "Remaining biome would be too small for its creatures.";
                    return false;
                }
            }

            if (!canRelocateRemovedCreature && subClusterSize >= 3)
            {
                int capacity = GetCreatureCapacity(subClusterSize, useHabitatRules);
                if (creatureCount + 1 <= capacity && subClusterSize > creatureCount)
                {
                    canRelocateRemovedCreature = true;
                }
            }
        }

        if (!canRelocateRemovedCreature)
        {
            reason = "Remaining biome has no room for the creature on this tile.";
            return false;
        }

        return true;
    }

    /// <summary>
    /// Đếm số ô và số lượng thú hiện có trong cụm Biome chứa ô hex này (bỏ qua ô đã có Building/Settlement)
    /// </summary>
    public (int clusterSize, int creatureCount) GetClusterCreatureStats(HexCoordinates targetHex, CardData terrainCard, HexWorldGenerator worldGen)
    {
        if (worldGen == null || worldGen.MapTiles == null || terrainCard == null) return (0, 0);

        // 1. Thử lấy theo PlacedCard.clusterId nếu đã được phân cụm
        if (worldGen.MapTiles.TryGetValue(targetHex, out GameObject targetTile) && targetTile != null)
        {
            if (HasSettlement(targetTile)) return (0, 0);

            PlacedCard targetPlaced = HexBiomeClusterConnector.GetHabitatCardOnTile(targetTile);
            if (targetPlaced != null && targetPlaced.clusterId > 0)
            {
                int targetClusterId = targetPlaced.clusterId;
                int size = 0;
                int creatures = 0;
                foreach (var pair in worldGen.MapTiles)
                {
                    if (pair.Value == null || HasSettlement(pair.Value)) continue;
                    PlacedCard pc = HexBiomeClusterConnector.GetHabitatCardOnTile(pair.Value);
                    if (pc != null && pc.clusterId == targetClusterId)
                    {
                        size++;
                        creatures += CountPlacedCreatures(pair.Value);
                    }
                }
                return (size, creatures);
            }
        }

        // 2. Fallback quét BFS theo địa hình liền kề (bỏ qua ô có Settlement)
        HashSet<HexCoordinates> visited = new HashSet<HexCoordinates>();
        Queue<HexCoordinates> queue = new Queue<HexCoordinates>();
        visited.Add(targetHex);
        queue.Enqueue(targetHex);

        int creatureCount = targetTile != null ? CountPlacedCreatures(targetTile) : 0;

        while (queue.Count > 0)
        {
            HexCoordinates current = queue.Dequeue();
            for (int dir = 0; dir < 6; dir++)
            {
                HexCoordinates neighborHex = current.GetNeighbor(dir);
                if (visited.Contains(neighborHex)) continue;

                if (worldGen.MapTiles.TryGetValue(neighborHex, out GameObject neighborTile) && neighborTile != null &&
                    !HasSettlement(neighborTile))
                {
                    CardData neighborTerrain = GetPlacedTerrainCard(neighborTile);
                    if (neighborTerrain != null && IsMatchingTerrainOrBiome(terrainCard, neighborTerrain))
                    {
                        visited.Add(neighborHex);
                        queue.Enqueue(neighborHex);
                        creatureCount += CountPlacedCreatures(neighborTile);
                    }
                }
            }
        }

        return (visited.Count, creatureCount);
    }

    public static void GetTriangleHexes(HexCoordinates anchor, int rotationStep, List<HexCoordinates> results)
    {
        results.Clear();
        results.Add(anchor);
        results.Add(anchor + new HexCoordinates(1, 0).Rotate60Clockwise(rotationStep));
        results.Add(anchor + new HexCoordinates(0, 1).Rotate60Clockwise(rotationStep));
    }

    public bool ValidateTriangleRain(
        HexCoordinates anchorHex,
        int rotationStep,
        HexWorldGenerator worldGen,
        CardData cardData,
        List<HexCoordinates> validTargets,
        List<(HexCoordinates hex, GameObject tileObj, bool valid)> allSlots)
    {
        validTargets.Clear();
        allSlots.Clear();
        lastValidationError = string.Empty;

        if (worldGen == null || worldGen.MapTiles == null || cardData == null)
        {
            lastValidationError = "Missing map or card data.";
            return false;
        }

        List<HexCoordinates> footprint = new List<HexCoordinates>(3);
        GetTriangleHexes(anchorHex, rotationStep, footprint);
        string firstReason = string.Empty;

        for (int i = 0; i < footprint.Count; i++)
        {
            HexCoordinates hex = footprint[i];
            GameObject tileObj = null;
            bool inMap = worldGen.MapTiles.TryGetValue(hex, out tileObj) && tileObj != null;
            bool slotValid = inMap && ValidatePlacement(hex, worldGen, cardData, out _);
            if (!slotValid && string.IsNullOrEmpty(firstReason))
            {
                firstReason = !inMap ? "Need valid tiles in triangle." : lastValidationError;
            }
            if (slotValid)
            {
                validTargets.Add(hex);
            }
            allSlots.Add((hex, tileObj, slotValid));
        }

        if (validTargets.Count == 0)
        {
            lastValidationError = string.IsNullOrEmpty(firstReason)
                ? "No dry or disaster tiles in this 3-hex triangle."
                : firstReason;
            return false;
        }

        lastValidationError = string.Empty;
        return true;
    }
}
