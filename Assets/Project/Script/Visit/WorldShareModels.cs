using System;
using System.Collections.Generic;

// Tên trường khớp JSON của server (JsonUtility so đúng tên trường).

/// <summary>
/// Snapshot đảo gửi lên server (giai đoạn 3): bản rút gọn của WorldSaveData, không có hand, creature hay timer.
/// Thêm trường mới thì không đổi version (server chỉ nhận version 1); snapshot cũ thiếu trường thì để mặc định.
/// </summary>
[Serializable]
public class WorldSnapshot
{
    public int version = WorldSaveData.CurrentVersion;
    public int score;
    public string highestIslandId = "starter";
    public List<TileRecord> tiles = new List<TileRecord>();
    public List<SnapshotPlacement> placements = new List<SnapshotPlacement>();

    // Ô đã cháy thành tro: người thăm thấy ô đen, không có cây. Snapshot cũ không có trường này.
    public List<HexPointRecord> burned = new List<HexPointRecord>();

    // Ô thành Frozen Ruins (Mưa đá / Bão tuyết Frostveil): người thăm thấy model đổ nát như chủ đảo. Snapshot cũ không có.
    public List<HexPointRecord> frozenRuins = new List<HexPointRecord>();

    // Thiên tai đang chạy lúc Share (cháy rừng, lốc xoáy, hạn hán, vật cản...): người thăm thấy lửa, lốc,
    // khối vật cản và màu ô như chủ đảo. Chỉ để xem, không chạy hay lan. Snapshot cũ không có trường này.
    public List<SnapshotDisasterTile> disasterTiles = new List<SnapshotDisasterTile>();

    // Biome đã ghép (tam giác 3/6/10 ô ở đảo Wet...) để người thăm thấy model biome như chủ đảo.
    // Thành viên khớp theo placementId của SnapshotPlacement. Snapshot cũ không có: biome hiện từng ô lẻ.
    public List<HabitatSaveRecord> habitats = new List<HabitatSaveRecord>();
}

[Serializable]
public class SnapshotDisasterTile
{
    public int q, r;
    public bool hasObstacle;
    public bool isFrozenRuins;
    public bool isSolumbraRuins;
    public float aridity;
    public List<string> kinds = new List<string>(); // tên DisasterKind đang đánh dấu ô này
}

/// <summary>
/// Thẻ đã đặt trong snapshot: chỉ phần người thăm cần để dựng lại đảo (thẻ, ô, cụm, rank, tên, sao).
/// Không gửi id nội bộ (placementId, animalId) và thời gian hồi combo; người thăm dựng lại với id mới.
/// </summary>
[Serializable]
public class SnapshotPlacement
{
    public string cardID;
    public int q, r;
    public int clusterId = -1;
    public int displayedScore;
    public int qualityRank;
    public string animalName;
    public int animalStar;
    public int animalTrait;
    public int riverFlowStep = -1;
    public bool riverIsOrigin;
    // placementId: để khớp thành viên biome (habitats); buildingLevel: cấp công trình. Snapshot cũ thiếu thì để mặc định.
    public string placementId;
    public int buildingLevel = 1;

    public static SnapshotPlacement From(PlacementRecord record) => new SnapshotPlacement
    {
        cardID = record.cardID, q = record.q, r = record.r, clusterId = record.clusterId,
        displayedScore = record.displayedScore, qualityRank = record.qualityRank,
        animalName = record.animalName, animalStar = record.animalStar, animalTrait = record.animalTrait,
        riverFlowStep = record.riverFlowStep, riverIsOrigin = record.riverIsOrigin,
        placementId = record.placementId, buildingLevel = record.buildingLevel,
    };

    public PlacementRecord ToRecord() => new PlacementRecord
    {
        cardID = cardID, q = q, r = r, clusterId = clusterId, displayedScore = displayedScore,
        qualityRank = qualityRank, animalName = animalName, animalStar = animalStar, animalTrait = animalTrait,
        riverFlowStep = riverFlowStep, riverIsOrigin = riverIsOrigin,
        placementId = placementId, buildingLevel = buildingLevel >= 1 ? buildingLevel : 1,
    };
}

[Serializable]
public class WorldShareResponse
{
    public bool published;
    public int score;
    public int x;
    public int y;
    public string highestIslandId;
}

[Serializable]
public class WorldGalleryItem
{
    public string playerId;
    public string displayName;
    public int score;
    public string updatedAt;
    public int x;
    public int y;
    public string highestIslandId;

    public string RegionId => string.IsNullOrEmpty(highestIslandId) ? "starter" : highestIslandId.Trim().ToLowerInvariant();
}

/// <summary>Kết quả của GET /api/v1/worlds (có phân trang &amp; lọc theo vùng).</summary>
[Serializable]
public class WorldGalleryResponse
{
    public List<WorldGalleryItem> items = new List<WorldGalleryItem>();
    public int page;
    public int totalCount;
    public bool hasMore;
}

/// <summary>Kết quả của GET /api/v1/worlds/{playerId}: snapshot của đảo người khác.</summary>
[Serializable]
public class WorldVisitResponse
{
    public string playerId;
    public string displayName;
    public int score;
    public string updatedAt;
    public int x;
    public int y;
    public string highestIslandId;
    public WorldSnapshot snapshot;

    // Server cũ không trả highestIslandId ở cấp ngoài: lấy vùng từ snapshot mà chủ đảo đã gửi.
    public string RegionId
    {
        get
        {
            string id = !string.IsNullOrEmpty(highestIslandId) ? highestIslandId
                : snapshot != null ? snapshot.highestIslandId : null;
            return string.IsNullOrEmpty(id) ? "starter" : id.Trim().ToLowerInvariant();
        }
    }
}

[Serializable]
public class ObstacleSendRequest
{
    public string kind;
    public int q;
    public int r;
}

[Serializable]
public class ObstacleSendResponse
{
    public string obstacleId;
    public int feeCoins;
}

/// <summary>Một đảo trên bản đồ thế giới, ô [x:y] cố định (toạ độ bắt đầu từ 1).</summary>
[Serializable]
public class WorldMapIsland
{
    public string playerId;
    public string displayName;
    public int score;
    public int x;
    public int y;
    public string highestIslandId;

    public string RegionId => string.IsNullOrEmpty(highestIslandId) ? "starter" : highestIslandId.Trim().ToLowerInvariant();
}

[Serializable]
public class WorldRegionClusterDto
{
    public string regionId;
    public int count;
    public List<WorldMapIsland> topPlayers = new List<WorldMapIsland>();
}

/// <summary>Kết quả của GET /api/v1/worlds/regions: đếm số người chơi + top pin đại diện theo vùng.</summary>
[Serializable]
public class WorldRegionsSummaryResponse
{
    public int totalShared;
    public List<WorldRegionClusterDto> regions = new List<WorldRegionClusterDto>();
}

/// <summary>Kết quả của GET /api/v1/worlds/map: các đảo trong vùng, kèm kích thước lưới hiện có.</summary>
[Serializable]
public class WorldMapResponse
{
    public int x;
    public int y;
    public int w;
    public int h;
    public int columns;
    public int rows;
    public List<WorldMapIsland> islands = new List<WorldMapIsland>();
}

/// <summary>Kết quả của GET /api/v1/worlds/search?q=.</summary>
[Serializable]
public class WorldSearchResponse
{
    public List<WorldMapIsland> items = new List<WorldMapIsland>();
}
