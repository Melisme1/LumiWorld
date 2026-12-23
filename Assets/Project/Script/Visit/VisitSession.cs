using System.Collections.Generic;
using UnityEngine.SceneManagement;

/// <summary>
/// Đảo người khác đang xem (giai đoạn 3). Snapshot tải từ server, giữ cho scene VisitWorld dựng lại.
/// Không ghi gì xuống máy. Rời đảo thì quay về WorldMap (nếu đi từ đó) hoặc đảo của mình,
/// save của mình không bị ghi lại.
/// </summary>
public static class VisitSession
{
    public const string OwnScene = "MapBuilding";
    public const string VisitScene = "VisitWorld";

    public static WorldSnapshot Snapshot { get; private set; }
    public static string OwnerId { get; private set; } = "";
    public static string OwnerName { get; private set; } = "";
    public static int OwnerScore { get; private set; }
    public static int OwnerX { get; private set; }
    public static int OwnerY { get; private set; }
    public static string OwnerRegion { get; private set; } = "starter";

    public static bool Active => Snapshot != null;

    /// <summary>Chuyến thăm bắt đầu từ bản đồ thế giới (overlay hoặc scene cũ): nút Back quay về bản đồ.</summary>
    public static bool FromWorldMap { get; private set; }
    private static bool startedFromOverlay;

    public static void Begin(WorldVisitResponse visit)
    {
        // Refreshing the current visit must preserve where Back should return.
        if (!Active || OwnerId != visit.playerId)
        {
            startedFromOverlay = WorldMapOverlayUI.ReopenOnGameplayLoad;
            FromWorldMap = startedFromOverlay || SceneManager.GetActiveScene().name == WorldMapController.SceneName;
        }
        Snapshot = visit.snapshot;
        OwnerId = visit.playerId ?? "";
        OwnerName = visit.displayName ?? "";
        OwnerScore = visit.score;
        OwnerX = visit.x;
        OwnerY = visit.y;
        OwnerRegion = visit.RegionId;
        WorldLaunch.OpenVisit(OwnerId);
    }

    /// <summary>Bỏ snapshot và trở về chế độ đảo của mình.</summary>
    public static void End()
    {
        Snapshot = null;
        OwnerId = "";
        OwnerName = "";
        OwnerScore = 0;
        OwnerX = 0;
        OwnerY = 0;
        OwnerRegion = "starter";
        FromWorldMap = false;
        startedFromOverlay = false;
        WorldLaunch.OpenOwn(SaveSlot.PlayerId);
    }

    /// <summary>
    /// Nút Back khi đang thăm: nếu đi từ Bi-Fold World Map Overlay thì quay về MapBuilding và tự mở lại bản đồ
    /// đúng vùng/người chơi vừa thăm; nếu đi từ scene WorldMap cũ thì về WorldMap.
    /// </summary>
    public static void Leave()
    {
        bool returnToOverlay = startedFromOverlay;
        bool toOldScene = !returnToOverlay && FromWorldMap && UnityEngine.Application.CanStreamedLevelBeLoaded(WorldMapController.SceneName);
        var focus = new UnityEngine.Vector2Int(OwnerX, OwnerY);
        string focusRegion = OwnerRegion;
        string focusPlayer = OwnerId;

        // Kết thúc chuyến thăm trước khi đổi scene để save của mình chạy lại bình thường
        End();
        if (returnToOverlay)
        {
            WorldMapOverlayUI.ReopenOnGameplayLoad = true;
            WorldMapOverlayUI.ReopenRegionId = focusRegion;
            WorldMapOverlayUI.ReopenPlayerId = focusPlayer;
            SceneManager.LoadScene(OwnScene);
        }
        else if (toOldScene)
        {
            WorldMapController.FocusOnOpen = focus;
            SceneManager.LoadScene(WorldMapController.SceneName);
        }
        else
        {
            WorldMapOverlayUI.ReopenOnGameplayLoad = false;
            SceneManager.LoadScene(OwnScene);
        }
    }

    /// <summary>Snapshot dưới dạng WorldSaveData để WorldSaveSystem dựng lại như một đảo đã lưu.</summary>
    public static WorldSaveData ToSaveData()
    {
        var placements = new List<PlacementRecord>();
        if (Snapshot.placements != null)
            foreach (SnapshotPlacement placement in Snapshot.placements)
                if (placement != null) placements.Add(placement.ToRecord());

        return new WorldSaveData
        {
            playerId = OwnerId,
            tiles = Snapshot.tiles ?? new List<TileRecord>(),
            placements = placements,
            habitats = Snapshot.habitats ?? new List<HabitatSaveRecord>(),
        };
    }

    /// <summary>Ô đã cháy của đảo đang thăm (rỗng với snapshot cũ hoặc khi không thăm).</summary>
    public static List<HexPointRecord> BurnedTiles =>
        Snapshot != null && Snapshot.burned != null ? Snapshot.burned : new List<HexPointRecord>();

    /// <summary>Ô Frozen Ruins của đảo đang thăm (rỗng với snapshot cũ hoặc khi không thăm).</summary>
    public static List<HexPointRecord> FrozenRuinsTiles =>
        Snapshot != null && Snapshot.frozenRuins != null ? Snapshot.frozenRuins : new List<HexPointRecord>();

    /// <summary>Thiên tai đang chạy trên đảo đang thăm lúc chủ đảo Share (rỗng với snapshot cũ hoặc khi không thăm).</summary>
    public static List<SnapshotDisasterTile> DisasterTiles =>
        Snapshot != null && Snapshot.disasterTiles != null ? Snapshot.disasterTiles : new List<SnapshotDisasterTile>();
}
