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

    public void CreateIslandCenter(HexCoordinates center, int radius, GameObject[] prefabs, int startingElevation, System.Func<HexCoordinates, GameObject[]> terrainAt = null, bool initialLush = false)
    {
        for (int q = -radius; q <= radius; q++)
            for (int r = Mathf.Max(-radius, -q - radius); r <= Mathf.Min(radius, -q + radius); r++)
            {
                var relative = new HexCoordinates(q, r);
                // The opening Nature hand always has a legal three-hex home after Rain.
                int level = (q == 0 && r == 0) || (q == 1 && r == 0) || (q == 0 && r == 1)
                    ? startingElevation : Mathf.Abs(q * 7 + r * 11) % 3;
                HexCoordinates hex = center + relative;
                var palette = terrainAt?.Invoke(hex) ?? prefabs;
                CreateTile(hex, palette[level], level, initialLush, Quaternion.identity);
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

        for (int i = 0; i < tileNoiseList.Count; i++)
        {
            float noise = tileNoiseList[i].noise;
            if (noise < lowTierThreshold)
            {
                tileLevels[i] = 0; // Tầng thấp (Bloomfield - thung lũng hoa)
            }
            else if (noise < midTierThreshold)
            {
                tileLevels[i] = 1; // Tầng trung (Leafwood - rừng xanh, chiếm cao nhất)
            }
            else
            {
                tileLevels[i] = 2; // Tầng cao (Windheath - cao nguyên gió, tăng nhẹ)
            }
        }

        // 2. Bảo hiểm khởi đầu: Đảm bảo đủ 3 tầng (0, 1, 2), mỗi tầng tạo được cụm >= 3 và tầng trung (1 - Leafwood) có cụm >= 6 liền nhau
        EnsureStarterClusterRequirements(tileNoiseList, tileLevels);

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

    private void EnsureStarterClusterRequirements(List<(HexCoordinates coords, float noise)> tileNoiseList, int[] tileLevels)
    {
        const int minLowCluster = 3;
        const int minMidCluster = 6;
        const int minHighCluster = 3;

        int n = tileNoiseList.Count;
        if (terrainPrefabs == null || terrainPrefabs.Length < 3 || n < minLowCluster + minMidCluster + minHighCluster)
            return;

        List<int>[] adjacency = BuildHexAdjacency(tileNoiseList);
        if (HasStarterTierClusters(tileLevels, adjacency, minLowCluster, minMidCluster, minHighCluster))
            return;

        int[] rawLevels = (int[])tileLevels.Clone();
        int[] assigned = new int[n];
        for (int i = 0; i < n; i++) assigned[i] = -1;

        // Pick a boundary seed for low tier (Bloomfield) preferring low Perlin noise among outer ring hexes.
        List<int> boundary = new List<int>();
        for (int i = 0; i < n; i++)
        {
            if (adjacency[i].Count < 6) boundary.Add(i);
        }
        if (boundary.Count == 0)
        {
            for (int i = 0; i < n; i++) boundary.Add(i);
        }

        boundary.Sort((a, b) => tileNoiseList[a].noise.CompareTo(tileNoiseList[b].noise));
        int seedLow = boundary[Random.Range(0, Mathf.Min(3, boundary.Count))];
        GrowNonDisconnectingCluster(tileNoiseList, adjacency, assigned, seedLow, targetTier: 0, targetSize: minLowCluster, preferHigherNoise: false);

        // Pick an unassigned boundary seed on the opposite side of the island for high tier (Windheath).
        int seedHigh = -1;
        int bestScore = int.MinValue;
        float bestNoise = float.MinValue;
        for (int i = 0; i < boundary.Count; i++)
        {
            int idx = boundary[i];
            if (assigned[idx] != -1) continue;
            int dist = tileNoiseList[idx].coords.DistanceTo(tileNoiseList[seedLow].coords);
            float noise = tileNoiseList[idx].noise;
            if (dist > bestScore || (dist == bestScore && noise > bestNoise))
            {
                bestScore = dist;
                bestNoise = noise;
                seedHigh = idx;
            }
        }
        if (seedHigh >= 0)
        {
            GrowNonDisconnectingCluster(tileNoiseList, adjacency, assigned, seedHigh, targetTier: 2, targetSize: minHighCluster, preferHigherNoise: true);
        }

        // Assign all remaining connected unassigned tiles to mid tier (Leafwood >= 6 contiguous).
        for (int i = 0; i < n; i++)
        {
            tileLevels[i] = assigned[i] != -1 ? assigned[i] : 1;
        }

        // Restore extra natural Perlin low/high tiles around borders only if all cluster invariants stay satisfied.
        List<int> extras = new List<int>();
        for (int i = 0; i < n; i++)
        {
            if (tileLevels[i] == 1 && (rawLevels[i] == 0 || rawLevels[i] == 2))
                extras.Add(i);
        }
        extras.Sort((a, b) => Mathf.Abs(tileNoiseList[b].noise - 0.5f).CompareTo(Mathf.Abs(tileNoiseList[a].noise - 0.5f)));
        for (int i = 0; i < extras.Count; i++)
        {
            int idx = extras[i];
            int prev = tileLevels[idx];
            tileLevels[idx] = rawLevels[idx];
            if (!HasStarterTierClusters(tileLevels, adjacency, minLowCluster, minMidCluster, minHighCluster))
            {
                tileLevels[idx] = prev;
            }
        }
    }

    private static List<int>[] BuildHexAdjacency(List<(HexCoordinates coords, float noise)> tiles)
    {
        int n = tiles.Count;
        var map = new Dictionary<HexCoordinates, int>(n);
        for (int i = 0; i < n; i++) map[tiles[i].coords] = i;

        var adjacency = new List<int>[n];
        for (int i = 0; i < n; i++)
        {
            var list = new List<int>(6);
            HexCoordinates c = tiles[i].coords;
            for (int d = 0; d < 6; d++)
            {
                if (map.TryGetValue(c.GetNeighbor(d), out int neighborIdx))
                    list.Add(neighborIdx);
            }
            adjacency[i] = list;
        }
        return adjacency;
    }

    private static bool HasStarterTierClusters(int[] tileLevels, List<int>[] adjacency, int minLow, int minMid, int minHigh)
    {
        return LargestConnectedCluster(tileLevels, adjacency, 0) >= minLow
            && LargestConnectedCluster(tileLevels, adjacency, 1) >= minMid
            && LargestConnectedCluster(tileLevels, adjacency, 2) >= minHigh;
    }

    private static int LargestConnectedCluster(int[] tileLevels, List<int>[] adjacency, int targetTier)
    {
        int n = tileLevels.Length;
        bool[] visited = new bool[n];
        var queue = new Queue<int>();
        int best = 0;

        for (int i = 0; i < n; i++)
        {
            if (visited[i] || tileLevels[i] != targetTier) continue;
            visited[i] = true;
            queue.Enqueue(i);
            int size = 0;
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                size++;
                List<int> nbrs = adjacency[cur];
                for (int j = 0; j < nbrs.Count; j++)
                {
                    int nb = nbrs[j];
                    if (!visited[nb] && tileLevels[nb] == targetTier)
                    {
                        visited[nb] = true;
                        queue.Enqueue(nb);
                    }
                }
            }
            if (size > best) best = size;
        }
        return best;
    }

    private static void GrowNonDisconnectingCluster(
        List<(HexCoordinates coords, float noise)> tiles,
        List<int>[] adjacency,
        int[] assigned,
        int seedIdx,
        int targetTier,
        int targetSize,
        bool preferHigherNoise)
    {
        var cluster = new List<int> { seedIdx };
        assigned[seedIdx] = targetTier;

        var inFrontier = new HashSet<int>();
        var frontier = new List<int>();
        void AddNeighbors(int idx)
        {
            List<int> nbrs = adjacency[idx];
            for (int i = 0; i < nbrs.Count; i++)
            {
                int nb = nbrs[i];
                if (assigned[nb] == -1 && inFrontier.Add(nb))
                    frontier.Add(nb);
            }
        }
        AddNeighbors(seedIdx);

        while (cluster.Count < targetSize && frontier.Count > 0)
        {
            int chosen = -1;
            int chosenUnassignedLargest = -1;
            bool chosenFullyConnected = false;
            float chosenNoise = preferHigherNoise ? float.MinValue : float.MaxValue;

            for (int i = 0; i < frontier.Count; i++)
            {
                int cand = frontier[i];
                if (assigned[cand] != -1) continue;

                assigned[cand] = targetTier;
                int remainingTotal = 0;
                for (int k = 0; k < assigned.Length; k++)
                {
                    if (assigned[k] == -1) remainingTotal++;
                }
                int largestUnassigned = LargestConnectedCluster(assigned, adjacency, -1);
                assigned[cand] = -1;

                bool keepsConnected = largestUnassigned == remainingTotal;
                float noise = tiles[cand].noise;
                bool betterNoise = preferHigherNoise ? noise > chosenNoise : noise < chosenNoise;

                if (chosen < 0
                    || (keepsConnected && !chosenFullyConnected)
                    || (keepsConnected == chosenFullyConnected && (largestUnassigned > chosenUnassignedLargest || (largestUnassigned == chosenUnassignedLargest && betterNoise))))
                {
                    chosen = cand;
                    chosenFullyConnected = keepsConnected;
                    chosenUnassignedLargest = largestUnassigned;
                    chosenNoise = noise;
                }
            }

            if (chosen < 0) break;
            assigned[chosen] = targetTier;
            cluster.Add(chosen);
            frontier.Remove(chosen);
            AddNeighbors(chosen);
        }
    }
}
