using System.Collections.Generic;
using UnityEngine;

public class HexWorldGenerator : MonoBehaviour
{
    [Header("Prefabs theo thứ tự từ Thấp -> Cao")]
    // [0] Thấp nhất: hex_water
    // [1] Ở giữa: hex_grass
    // [2] Trên cao: hex_road_A hoặc khối đá
    [SerializeField] private GameObject[] terrainPrefabs;

    [Header("Kích thước bản đồ ngẫu nhiên")]
    [SerializeField] private int minRadius = 2;
    [SerializeField] private int maxRadius = 2;

    [Header("Địa hình & Độ cao")]
    [Tooltip("Độ cao bậc giữa các tầng (0 = tất cả cùng nằm trên một mặt phẳng)")]
    [SerializeField] private float stepHeight = 0f;

    [Tooltip("Độ mượt của đồi núi")]
    [SerializeField] private float noiseScale = 0.15f;

    [Tooltip("Độ cao cơ sở khi spawn (để chân khối lục giác chìm xuống dưới mặt nước, tránh lơ lửng). Mặc định -0.5f")]
    [SerializeField] private float spawnOffsetY = -0.5f;

    [Header("Tỷ lệ phân bố tầng địa hình (Noise Thresholds)")]
    [Tooltip("Ngưỡng phân cách Tầng thấp (Dưới ngưỡng này = Tầng thấp / Bloomfield). Giữ vừa phải (~25-28%), không quá nhiều. Mặc định 0.38")]
    [Range(0.2f, 0.6f)]
    [SerializeField] private float lowTierThreshold = 0.38f;

    [Tooltip("Ngưỡng phân cách Tầng trung (Từ lowTierThreshold đến ngưỡng này = Tầng trung / Leafwood ~52-55% cao nhất; trên ngưỡng này = Tầng cao / Windheath ~20-22%). Mặc định 0.63")]
    [Range(0.5f, 0.85f)]
    [SerializeField] private float midTierThreshold = 0.63f;

    public float StepHeight => stepHeight;
    public GameObject[] TerrainPrefabs => terrainPrefabs;
    public float NoiseScale => noiseScale;
    public float SpawnOffsetY => spawnOffsetY;
    public float LowTierThreshold => lowTierThreshold;
    public float MidTierThreshold => midTierThreshold;

    private float seedX;
    private float seedZ;

    // Lưu danh sách các ô đã sinh ra để quản lý logic đặt bài sau này
    public Dictionary<HexCoordinates, GameObject> MapTiles { get; private set; } = new Dictionary<HexCoordinates, GameObject>();

    public GameObject CreateTile(HexCoordinates hex, GameObject prefab, int elevation, bool lush, Quaternion rotation)
    {
        if (prefab == null || MapTiles.ContainsKey(hex)) return null;
        var tile = Instantiate(prefab, HexMetrics.HexToWorldPosition(hex, spawnOffsetY), rotation, transform);
        tile.name = $"Hex_{hex.Q}_{hex.R}_[{prefab.name}]_Type{elevation}";
        var info = tile.GetComponent<HexTileInfo>() ?? tile.AddComponent<HexTileInfo>();
        info.sourcePrefab = prefab;
        info.coordinates = hex;
        info.terrainTypeIndex = elevation;
        info.elevationLevel = elevation;
        info.hasLushEnvironment = lush;
        info.CaptureOriginalState(prefab, elevation, elevation, lush);
        if (tile.GetComponentInChildren<Collider>() == null)
        {
            var mesh = tile.GetComponentInChildren<MeshFilter>();
            if (mesh != null && mesh.sharedMesh != null)
            {
                var collider = mesh.gameObject.AddComponent<BoxCollider>();
                collider.center = mesh.sharedMesh.bounds.center;
                collider.size = mesh.sharedMesh.bounds.size;
            }
        }
        MapTiles.Add(hex, tile);
        return tile;
    }

    public void CreateIslandCenter(HexCoordinates center, int radius, GameObject[] prefabs, int startingElevation)
    {
        for (int q = -radius; q <= radius; q++)
            for (int r = Mathf.Max(-radius, -q - radius); r <= Mathf.Min(radius, -q + radius); r++)
            {
                var relative = new HexCoordinates(q, r);
                // The opening Nature hand always has a legal three-hex home after Rain.
                int level = (q == 0 && r == 0) || (q == 1 && r == 0) || (q == 0 && r == 1)
                    ? startingElevation : Mathf.Abs(q * 7 + r * 11) % 3;
                CreateTile(center + relative, prefabs[level], level, false, Quaternion.identity);
            }
    }

    private void Start()
    {
        // Đảo đã lưu thì dựng lại từ save (WorldSaveSystem chạy Start trước nhờ order -300).
        // Chưa có save thì sinh đảo mới rồi đánh dấu để ghi ngay.
        if (WorldSaveSystem.Instance != null && WorldSaveSystem.Instance.HasRestoredTiles) return;

        GenerateIsland();
        WorldSaveSystem.MarkDirty();
    }

    [ContextMenu("Generate New Island")]
    public void GenerateIsland()
    {
        ClearCurrentMap();

        if (terrainPrefabs == null || terrainPrefabs.Length == 0)
        {
            Debug.LogError("Chưa gán Prefabs vào Terrain Prefabs!");
            return;
        }

        int islandRadius = Random.Range(minRadius, maxRadius + 1);
        seedX = Random.Range(0f, 1000f);
        seedZ = Random.Range(0f, 1000f);

        List<(HexCoordinates coords, float noise)> tileNoiseList = new List<(HexCoordinates, float)>();

        for (int q = -islandRadius; q <= islandRadius; q++)
        {
            int rMin = Mathf.Max(-islandRadius, -q - islandRadius);
            int rMax = Mathf.Min(islandRadius, -q + islandRadius);

            for (int r = rMin; r <= rMax; r++)
            {
                HexCoordinates coords = new HexCoordinates(q, r);
                float sampleX = (q + seedX) * noiseScale;
                float sampleZ = (r + seedZ) * noiseScale;
                float noise = Mathf.PerlinNoise(sampleX, sampleZ);
                tileNoiseList.Add((coords, noise));
            }
        }

        // 1. Phân loại theo tỷ lệ Perlin Noise: Tầng trung cao nhất (~52-55%), Tầng thấp vừa phải (~25-28%), Tầng cao tăng nhẹ (~20-22%)
        int[] tileLevels = new int[tileNoiseList.Count];
        int mountainCount = 0;
        int lowTierCount = 0;

        for (int i = 0; i < tileNoiseList.Count; i++)
        {
            float noise = tileNoiseList[i].noise;
            if (noise < lowTierThreshold)
            {
                tileLevels[i] = 0; // Tầng thấp (Bloomfield - thung lũng hoa)
                lowTierCount++;
            }
            else if (noise < midTierThreshold)
            {
                tileLevels[i] = 1; // Tầng trung (Leafwood - rừng xanh, chiếm cao nhất)
            }
            else
            {
                tileLevels[i] = 2; // Tầng cao (Windheath - cao nguyên gió, tăng nhẹ)
                mountainCount++;
            }
        }

        // 2. Bảo hiểm: Bắt buộc phải có tầng cao (tối thiểu ~18-20% diện tích, ví dụ đảo 19 ô có ít nhất 3-4 ô cao)
        int minMountains = Mathf.Max(3, Mathf.RoundToInt(tileNoiseList.Count * 0.18f));
        if (mountainCount < minMountains)
        {
            List<int> sortedIndices = new List<int>();
            for (int i = 0; i < tileNoiseList.Count; i++) sortedIndices.Add(i);
            sortedIndices.Sort((a, b) => tileNoiseList[b].noise.CompareTo(tileNoiseList[a].noise)); // Từ cao xuống thấp

            for (int k = 0; k < minMountains; k++)
            {
                tileLevels[sortedIndices[k]] = 2; // Đảm bảo các ô đỉnh cao nhất luôn là Tầng cao
            }
        }

        // 3. Khởi tạo vật thể trên cùng mặt phẳng độ cao (Y = 0)
        for (int i = 0; i < tileNoiseList.Count; i++)
        {
            HexCoordinates coords = tileNoiseList[i].coords;
            int levelIndex = tileLevels[i];

            levelIndex = Mathf.Clamp(levelIndex, 0, terrainPrefabs.Length - 1);
            GameObject prefabToSpawn = terrainPrefabs[levelIndex];

            Vector3 worldPosition = HexMetrics.HexToWorldPosition(coords, spawnOffsetY);

                        GameObject tileInstance = Instantiate(prefabToSpawn, worldPosition, Quaternion.identity, transform);
            tileInstance.name = $"Hex_{coords.Q}_{coords.R}_[{prefabToSpawn.name}]_Type{levelIndex}";

            // Tự động gắn MeshCollider nếu prefab chưa có để chuột Raycast chính xác bề mặt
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
            tileInfo.coordinates = coords;
            tileInfo.CaptureOriginalState(prefabToSpawn, levelIndex, levelIndex,
                prefabToSpawn.name.IndexOf("_Lush", System.StringComparison.OrdinalIgnoreCase) >= 0);

            MapTiles.Add(coords, tileInstance);
        }
    }

    /// <summary>
    /// Dựng lại ô đất từ save: đúng prefab, tên, góc xoay và cờ đã lưu. Trả về false nếu không dựng được ô nào.
    /// </summary>
    public bool RestoreTiles(List<TileRecord> records, TileCatalog catalog)
    {
        ClearCurrentMap();

        int restored = 0;
        foreach (TileRecord record in records)
        {
            GameObject prefab = catalog.Find(record.model);
            if (prefab == null)
            {
                Debug.LogWarning($"[LumiWorld World] Không tìm thấy prefab '{record.model}' cho ô ({record.q}, {record.r}), bỏ qua ô này.", this);
                continue;
            }

            HexCoordinates coords = new HexCoordinates(record.q, record.r);
            if (MapTiles.ContainsKey(coords)) continue;

            Vector3 worldPosition = HexMetrics.HexToWorldPosition(coords, spawnOffsetY);
            Quaternion rotation = Quaternion.Euler(0f, record.rotationStep * 60f, 0f);
            GameObject tileInstance = Instantiate(prefab, worldPosition, rotation, transform);
            tileInstance.name = record.objectName;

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

            HexTileInfo tileInfo = tileInstance.GetComponent<HexTileInfo>();
            if (tileInfo == null) tileInfo = tileInstance.AddComponent<HexTileInfo>();
            tileInfo.sourcePrefab = prefab;
            tileInfo.terrainTypeIndex = record.terrainTypeIndex;
            tileInfo.elevationLevel = record.hasElevationLevel ? record.elevationLevel : record.terrainTypeIndex;
            if (tileInfo.elevationLevel < 0)
            {
                // Legacy Rain kept its lush prefab but erased terrainTypeIndex. Infer once from its ground.
                var (top, _, bottom) = HexBiomeClusterConnector.GetTileHeightLevels(tileInstance);
                float height = top - bottom;
                tileInfo.elevationLevel = height > 2.3f ? 2 : height > 1.5f ? 1 : 0;
            }
            tileInfo.hasLushEnvironment = record.terrainDataVersion > 0
                ? record.hasLushEnvironment
                : prefab.name.IndexOf("Lush", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                  (!string.IsNullOrEmpty(record.objectName) &&
                   record.objectName.IndexOf("_Lush", System.StringComparison.OrdinalIgnoreCase) >= 0);
            tileInfo.coordinates = coords;
            tileInfo.isOccupied = record.isOccupied;
            tileInfo.CaptureOriginalState(
                record.hasOriginalTileState && !string.IsNullOrEmpty(record.originalModel)
                    ? catalog.Find(record.originalModel)
                    : prefab,
                record.hasOriginalTileState ? record.originalTerrainTypeIndex : record.terrainTypeIndex,
                record.hasOriginalTileState ? record.originalElevationLevel : tileInfo.ElevationLevel,
                record.hasOriginalTileState ? record.originalHasLushEnvironment : tileInfo.hasLushEnvironment);

            // Ô đã tưới Rain (terrainTypeIndex -1) cần TileDisasterState như lúc biến đổi
            if (record.terrainTypeIndex == -1) LumiWorld.Acs.TileDisasterState.Ensure(tileInstance);

            MapTiles.Add(coords, tileInstance);
            restored++;
        }

        Debug.Log($"[LumiWorld World] Đã dựng lại {restored}/{records.Count} ô đất.");
        return restored > 0;
    }

    private void ClearCurrentMap()
    {
        if (HexBiomeClusterConnector.Instance != null)
        {
            HexBiomeClusterConnector.Instance.ClearAllConnections();
        }

        foreach (var pair in MapTiles)
        {
            if (pair.Value != null)
            {
                if (Application.isPlaying)
                    Destroy(pair.Value);
                else
                    DestroyImmediate(pair.Value);
            }
        }
        MapTiles.Clear();
    }
}
