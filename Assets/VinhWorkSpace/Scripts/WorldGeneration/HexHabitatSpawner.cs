using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Quản lý việc sinh hệ sinh thái Props ngẫu nhiên (Preserve-style) trên ô lục giác
/// Đảm bảo không trùng lặp, không lòi ra ngoài mép ô và không đè lấn lên nhau
/// </summary>
public class HexHabitatSpawner : MonoBehaviour
{
    private static HexHabitatSpawner _instance;
    public static HexHabitatSpawner Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindAnyObjectByType<HexHabitatSpawner>();
                if (_instance == null)
                {
                    GameObject go = new GameObject("HexHabitatSpawner");
                    _instance = go.AddComponent<HexHabitatSpawner>();
                }
            }
            return _instance;
        }
        private set => _instance = value;
    }

    [Header("Spawn Settings")]
    [Tooltip("Thời gian trễ giữa mỗi prop khi mọc lên (tạo hiệu ứng tuần tự tự nhiên)")]
    [SerializeField] private float staggerDelay = 0.035f;

    [Tooltip("Thời gian diễn hoạt trồi nảy của mỗi prop")]
    [SerializeField] private float popDuration = 0.28f;

    // Cache bán kính thực tế của từng Prefab để không phải tính lại nhiều lần
    private static readonly Dictionary<GameObject, float> _radiusCache = new Dictionary<GameObject, float>();
    private static readonly Dictionary<GameObject, float> _bottomOffsetCache = new Dictionary<GameObject, float>();

    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
        }
    }

    /// <summary>
    /// Kích hoạt sinh toàn bộ hệ sinh thái prop lên đỉnh ô lục giác
    /// </summary>
    public void SpawnHabitat(CardData cardData, Transform tileTransform, Vector3 centerWorldPos)
    {
        if (cardData == null || !cardData.HasHabitatProps() || tileTransform == null) return;
        if (LumiWorld.Acs.HabitatDiorama.UsesClusterLayout(cardData)) return;

        StartCoroutine(SpawnHabitatRoutine(cardData, tileTransform, centerWorldPos, false, null));
    }

    /// <summary>
    /// Sinh props cảnh quan thuần visual cho ô Building (không tạo Habitat_ và không gắn thẻ Terrain).
    /// </summary>
    public void SpawnSettlementDecor(CardData cardData, Transform tileTransform, Vector3 centerWorldPos, System.Action onCompleted = null)
    {
        if (cardData == null || !cardData.HasHabitatProps() || tileTransform == null)
        {
            onCompleted?.Invoke();
            return;
        }

        StartCoroutine(SpawnHabitatRoutine(cardData, tileTransform, centerWorldPos, true, onCompleted));
    }

    private IEnumerator SpawnHabitatRoutine(CardData cardData, Transform tileTransform, Vector3 centerWorldPos, bool isSettlementDecor, System.Action onCompleted)
    {
        string prefix = isSettlementDecor ? "SettlementBiomeDecor_" : "Habitat_";
        for (int i = tileTransform.childCount - 1; i >= 0; i--)
        {
            Transform existing = tileTransform.GetChild(i);
            if (existing != null && existing.name.StartsWith(prefix, System.StringComparison.Ordinal))
            {
                onCompleted?.Invoke();
                yield break;
            }
        }

        // Tạo GameObject cha để gom nhóm toàn bộ props trên ô
        GameObject habitatContainer = new GameObject($"{prefix}{cardData.cardName}");
        habitatContainer.transform.SetParent(tileTransform, true);
        habitatContainer.transform.position = centerWorldPos;

        // Seed theo ô + thẻ: cây, đá mọc y hệt mỗi lần vào game và khi người khác thăm đảo (không lưu gì thêm)
        HexTileInfo seedTile = tileTransform.GetComponent<HexTileInfo>();
        DecorRandom rng = DecorRandom.ForTile(seedTile != null ? seedTile.coordinates : default, cardData.cardID, "habitat");

        // Danh sách lưu tọa độ cục bộ (X, Z), bán kính chiếm dụng, và clusterId
        List<(Vector2 pos2D, float clearanceRadius, int clusterId)> placedProps = new List<(Vector2, float, int)>();

        HexTileInfo tileInfo = tileTransform.GetComponent<HexTileInfo>();
        RiverTileSegment riverSeg = null;
        if (tileInfo != null && RiverNetworkManager.Instance != null)
        {
            RiverNetworkManager.Instance.RiverMap.TryGetValue(tileInfo.coordinates, out riverSeg);
        }
        bool tileHasRiver = (riverSeg != null);

        // Bán kính vùng an toàn của ô hex (Pointed-top: InnerRadius = 1.0f)
        float maxHexRadius = HexMetrics.InnerRadius * Mathf.Clamp(cardData.habitatSpawnMargin, 0.5f, 1.05f);

        // KÍCH HOẠT TẦNG PHỦ CỎ (FILLEDGROUND) RIÊNG BIỆT NẾU LÁ BÀI YÊU CẦU HOẶC LÀ LEAFWOOD
        CardData.HabitatPropRule filledGroundRule = null;
        if (cardData.habitatProps != null)
        {
            foreach (var r in cardData.habitatProps)
            {
                if (HexFilledGroundSpawner.Instance.IsFilledGroundRule(r))
                {
                    filledGroundRule = r;
                    break;
                }
            }
        }

        if (filledGroundRule != null || HexFilledGroundSpawner.Instance.HasFilledGround(cardData))
        {
            List<Vector2> reservedObstacles = new List<Vector2> { Vector2.zero }; // Né tâm cho cây Anchor
            HexFilledGroundSpawner.Instance.SpawnFilledGround(
                cardData,
                habitatContainer.transform,
                centerWorldPos,
                reservedObstacles,
                filledGroundRule
            );
        }

        WaitForSeconds waitStagger = (!isSettlementDecor && staggerDelay > 0f) ? new WaitForSeconds(staggerDelay) : null;
        int nextClusterId = 0;

        // Duyệt qua từng quy tắc prop đã cấu hình trong lá bài
        foreach (var rule in cardData.habitatProps)
        {
            if (rule == null || rule.prefabs == null || rule.prefabs.Count == 0) continue;

            // Bỏ qua quy tắc FilledGround ở vòng lặp thường vì đã được HexFilledGroundSpawner xử lý chuyên biệt
            if (HexFilledGroundSpawner.Instance.IsFilledGroundRule(rule)) continue;

            if (rule.clusterAsPatch)
            {
                // =========================================================================
                // CHẾ ĐỘ 1: SINH THEO CỤM / BẦY (CLUSTERS / PATCHES)
                // Khi clusterAsPatch = true, countRange đóng vai trò là SỐ LƯỢNG CỤM trên ô hex
                // =========================================================================
                int numClusters = rng.Range(rule.countRange.x, rule.countRange.y + 1);
                if (numClusters <= 0) continue;

                for (int c = 0; c < numClusters; c++)
                {
                    int propsInCluster = rng.Range(rule.propsPerClusterRange.x, rule.propsPerClusterRange.y + 1);
                    if (propsInCluster <= 0) continue;

                    int thisClusterId = nextClusterId++;

                    // 1. Tìm vị trí đặt tâm cụm (clusterCenter) - Cho phép rải rộng ra khắp ô hex
                    float clusterRadius = Mathf.Clamp(rule.clusterRadius, 0.12f, 0.45f);
                    float allowedCenterRadius = Mathf.Max(0.15f, maxHexRadius - Mathf.Clamp(clusterRadius * 0.5f, 0.05f, 0.22f));

                    Vector2 clusterCenter = Vector2.zero;
                    bool foundClusterCenter = false;
                    float bestCenterScore = -1f;

                    int maxCenterAttempts = tileHasRiver ? 80 : 40;
                    for (int tryCenter = 0; tryCenter < maxCenterAttempts; tryCenter++)
                    {
                        Vector2 sampleCenter = GetRandomPointInHexagon(allowedCenterRadius, rng);
                        float minDist = float.MaxValue;
                        bool farEnough = true;

                        if (tileHasRiver && IsTooCloseToRiver(sampleCenter, riverSeg, true, false))
                        {
                            farEnough = false;
                        }

                        // Khi có suối hoặc sau nhiều lần thử, nới lỏng nhẹ khoảng cách để tận dụng tối đa đất khô 2 bên bờ
                        float distRelax = (tryCenter >= 40) ? 0.60f : 0.80f;
                        float requiredDist = Mathf.Max(0.12f, rule.minDistance * distRelax);

                        foreach (var placed in placedProps)
                        {
                            float d = Vector2.Distance(sampleCenter, placed.pos2D);
                            if (d < minDist) minDist = d;

                            if (d < requiredDist)
                            {
                                farEnough = false;
                                break;
                            }
                        }

                        if (farEnough && minDist > bestCenterScore)
                        {
                            bestCenterScore = minDist;
                            clusterCenter = sampleCenter;
                            foundClusterCenter = true;
                        }
                    }

                    // Nếu ô còn chỗ trống cho cụm: sinh cụm này; nếu đã chật cứng (dư ra) thì bỏ qua
                    if (!foundClusterCenter)
                    {
                        if (placedProps.Count == 0)
                        {
                            clusterCenter = Vector2.zero;
                            foundClusterCenter = true;
                        }
                        else
                        {
                            continue; // Ô đã chật, bỏ qua cụm dư thừa này
                        }
                    }

                    // 2. Sinh các cây/bụi tụ lại quây quần xung quanh clusterCenter
                    for (int pIdx = 0; pIdx < propsInCluster; pIdx++)
                    {
                        GameObject selectedPrefab = rule.prefabs[rng.Range(0, rule.prefabs.Count)];
                        if (selectedPrefab == null) continue;

                        float randomScale = rng.Range(rule.scaleRange.x, rule.scaleRange.y);
                        Vector2 propPos2D = clusterCenter;

                        if (pIdx == 0)
                        {
                            // Bụi / cây đầu tiên đặt ngay tâm cụm (lệch ngẫu nhiên cực nhẹ 2-3cm)
                            propPos2D = clusterCenter + rng.insideUnitCircle * 0.03f;
                        }
                        else
                        {
                            // Các bụi tiếp theo tìm vị trí quây tụ quanh clusterCenter trong bán kính clusterRadius
                            bool foundSpotInCluster = false;
                            Vector2 bestSpotInCluster = clusterCenter;
                            float bestDistToSibling = -1f;

                            int maxSpotAttempts = tileHasRiver ? 50 : 30;
                            for (int trySpot = 0; trySpot < maxSpotAttempts; trySpot++)
                            {
                                float angle = rng.Range(0f, Mathf.PI * 2f);
                                float dist = rng.Range(0.08f, clusterRadius);
                                Vector2 candidateSpot = clusterCenter + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist;

                                float siblingFootprint = GetPrefabHorizontalFootprint(selectedPrefab, rule, randomScale);
                                if (!IsPointInHexagon(candidateSpot, Mathf.Max(0.12f, maxHexRadius - siblingFootprint))) continue;
                                if (tileHasRiver && IsTooCloseToRiver(candidateSpot, riverSeg, false, false)) continue;

                                bool validWithAll = true;
                                float minSiblingDist = float.MaxValue;

                                float siblingMinD = (trySpot >= 25) ? 0.07f : 0.09f;
                                float externalMinD = (trySpot >= 25) ? Mathf.Max(0.10f, rule.minDistance * 0.45f) : Mathf.Max(0.14f, rule.minDistance * 0.60f);

                                foreach (var placed in placedProps)
                                {
                                    float d = Vector2.Distance(candidateSpot, placed.pos2D);

                                    if (placed.clusterId == thisClusterId)
                                    {
                                        // Các bụi anh em trong cùng 1 cụm: cho phép đứng gần nhau (0.07m - 0.12m)
                                        if (d < siblingMinD)
                                        {
                                            validWithAll = false;
                                            break;
                                        }
                                        if (d < minSiblingDist) minSiblingDist = d;
                                    }
                                    else
                                    {
                                        // Với các prop ngoài cụm: giữ khoảng cách mềm
                                        if (d < externalMinD)
                                        {
                                            validWithAll = false;
                                            break;
                                        }
                                    }
                                }

                                if (validWithAll && minSiblingDist > bestDistToSibling)
                                {
                                    bestDistToSibling = minSiblingDist;
                                    bestSpotInCluster = candidateSpot;
                                    foundSpotInCluster = true;
                                }
                            }

                            if (foundSpotInCluster)
                            {
                                propPos2D = bestSpotInCluster;
                            }
                            else
                            {
                                continue; // Chỗ trong cụm đã hết, bỏ qua cây con này
                            }
                        }

                        // Tạo prop thực tế
                        SpawnPropInstance(selectedPrefab, propPos2D, rule, randomScale, habitatContainer.transform, centerWorldPos, $"{rule.groupName}_C{c}_{pIdx}", rng, isSettlementDecor);
                        placedProps.Add((propPos2D, Mathf.Max(0.12f, rule.minDistance * 0.65f), thisClusterId));

                        if (waitStagger != null)
                        {
                            yield return waitStagger;
                            if (tileTransform == null || habitatContainer == null) yield break;
                        }
                    }
                }
            }
            else
            {
                // =========================================================================
                // CHẾ ĐỘ 2: RẢI CÂY ĐƠN LẺ (SINGLE PROPS / PACKING)
                // Đưa thông số dư dả: cố gắng lấp đầy ô, chỗ nào hết chỗ thì bỏ qua
                // =========================================================================
                int targetCount = rng.Range(rule.countRange.x, rule.countRange.y + 1);
                if (targetCount <= 0) continue;

                int spawnedThisGroup = 0;
                int maxAttempts = 40;

                for (int i = 0; i < targetCount; i++)
                {
                    GameObject selectedPrefab = rule.prefabs[rng.Range(0, rule.prefabs.Count)];
                    if (selectedPrefab == null) continue;

                    float randomScale = rng.Range(rule.scaleRange.x, rule.scaleRange.y);
                    Vector2 candidatePos2D = Vector2.zero;

                    if (rule.placeAtCenter)
                    {
                        if (tileHasRiver || isSettlementDecor) continue; // Bỏ qua cây đại thụ ở tâm khi ô có suối hoặc Building!

                        bool centerOccupied = false;
                        foreach (var placed in placedProps)
                        {
                            if (Vector2.Distance(Vector2.zero, placed.pos2D) < Mathf.Max(rule.minDistance, placed.clearanceRadius))
                            {
                                centerOccupied = true;
                                break;
                            }
                        }

                        if (centerOccupied && placedProps.Count > 0)
                        {
                            continue;
                        }

                        candidatePos2D = Vector2.zero;
                    }
                    else
                    {
                        // Tự động trừ hao bán kính chân đế/tán cây (footprint) để cây to không bị thò rễ ra ngoài mép
                        float footprint = GetPrefabHorizontalFootprint(selectedPrefab, rule, randomScale);
                        float allowedRadius = Mathf.Max(0.12f, maxHexRadius - footprint);
                        // Cây đại thụ (Anchor Tree) được ưu tiên đứng gần trung tâm (lệch tối đa 18cm) để bố cục cân bằng tỏa đều các hướng
                        if (rule.groupName.IndexOf("Anchor", System.StringComparison.OrdinalIgnoreCase) >= 0 || (placedProps.Count == 0 && targetCount == 1))
                        {
                            allowedRadius = Mathf.Min(allowedRadius, 0.18f);
                        }
                        bool foundValidSpot = false;
                        Vector2 bestSpot = Vector2.zero;
                        float bestScore = -1f;

                        int attemptsForThisProp = tileHasRiver ? 60 : 40;
                        for (int trySample = 0; trySample < attemptsForThisProp; trySample++)
                        {
                            Vector2 sample = GetRandomPointInHexagon(allowedRadius, rng);
                            float minDist = float.MaxValue;
                            bool isFarEnough = true;

                            bool isHeavy = rule != null && (rule.minDistance > 0.40f || !rule.clusterAsPatch);
                            if (tileHasRiver && IsTooCloseToRiver(sample, riverSeg, false, isHeavy))
                            {
                                isFarEnough = false;
                            }

                            float minRequired = (trySample >= 30) ? Mathf.Max(0.12f, rule.minDistance * 0.65f) : rule.minDistance;

                            foreach (var placed in placedProps)
                            {
                                float d = Vector2.Distance(sample, placed.pos2D);
                                if (d < minDist) minDist = d;

                                float requiredDist = Mathf.Max(minRequired, placed.clearanceRadius * 0.75f);
                                if (d < requiredDist)
                                {
                                    isFarEnough = false;
                                    break;
                                }
                            }

                            if (isFarEnough && minDist > bestScore)
                            {
                                bestScore = minDist;
                                bestSpot = sample;
                                foundValidSpot = true;
                            }
                        }

                        if (foundValidSpot)
                        {
                            candidatePos2D = bestSpot;
                        }
                        else
                        {
                            // Ô đã kín chỗ theo khoảng cách minDistance -> Bỏ qua phần dư này
                            continue;
                        }
                    }

                    SpawnPropInstance(selectedPrefab, candidatePos2D, rule, randomScale, habitatContainer.transform, centerWorldPos, $"{selectedPrefab.name}_{spawnedThisGroup}", rng, isSettlementDecor);
                    placedProps.Add((candidatePos2D, rule.minDistance, -1));
                    spawnedThisGroup++;

                    if (waitStagger != null)
                    {
                        yield return waitStagger;
                        if (tileTransform == null || habitatContainer == null) yield break;
                    }
                }
            }
        }

        // Tự động kích hoạt RiverPropHarmonizer sau khi sinh xong để đảm bảo 100% không có hoa cỏ nào đè lên sông
        if (tileHasRiver && riverSeg != null)
        {
            if (tileTransform == null || habitatContainer == null) yield break;
            RiverPropHarmonizer.HarmonizePropsForRiver(
                tileTransform.gameObject,
                riverSeg.pieceType,
                riverSeg.currentRotationY,
                riverSeg.flowStep == 0 && (riverSeg.connectedPortsMask == 0),
                this,
                riverSeg
            );
        }

        if (!isSettlementDecor)
        {
            var settlementTile = tileTransform.GetComponent<SettlementTile>();
            if (settlementTile != null)
            {
                settlementTile.ReharmonizeBiomeDecor();
            }
        }

        onCompleted?.Invoke();
    }

    /// <summary>
    /// Kiểm tra xem một vị trí prop có bị lấn/đè vào hành lang sông suối hoặc hang nguồn hay không.
    /// Đảm bảo tất cả cây cối, bụi hoa chỉ mọc xung quanh bờ suối chứ tuyệt đối không đè lên sông.
    /// </summary>
    public static bool IsTooCloseToRiver(Vector2 localPos2D, RiverTileSegment seg, bool isClusterCenter, bool isHeavy)
    {
        if (seg == null) return false;

        // Bán kính vùng cấm xung quanh suối:
        // Đoạn mương đá có nửa bề rộng ~0.14m. Cỏ và hoa có thể mọc ven mép mương (0.18m).
        // Cụm hoa cần 0.26m để tâm cụm không quá sát đá. Cây lớn cần 0.38m để không che lòng suối.
        float reqDist = isClusterCenter ? 0.28f : (isHeavy ? 0.54f : 0.18f);

        if (seg.pieceType == RiverPieceType.SpringHead || seg.pieceType == RiverPieceType.PondBasin)
        {
            if (localPos2D.magnitude < (isHeavy ? 0.60f : 0.34f)) return true;
        }

        if (seg.CachedPaths != null && seg.CachedPaths.Count > 0)
        {
            for (int p = 0; p < seg.CachedPaths.Count; p++)
            {
                var path = seg.CachedPaths[p];
                for (int i = 0; i < path.Count; i++)
                {
                    float d = Vector2.Distance(localPos2D, new Vector2(path[i].position.x, path[i].position.z));
                    if (d < reqDist) return true;
                }
            }
        }
        else
        {
            for (int d = 0; d < 6; d++)
            {
                if (seg.HasPort(d))
                {
                    Vector3 portLocal = RiverSplinePath.GetEdgeMidpointLocal(d);
                    float distToPort = Vector2.Distance(localPos2D, new Vector2(portLocal.x, portLocal.z));
                    if (distToPort < reqDist) return true;
                }
            }

            if (localPos2D.magnitude < reqDist) return true;
        }

        return false;
    }

    /// <summary>
    /// Tạo instance của một prop, xử lý chân đế tiếp đất Y, xoay ngẫu nhiên, tắt collider và chạy hiệu ứng nảy Pop-in
    /// </summary>
    private GameObject SpawnPropInstance(
        GameObject selectedPrefab,
        Vector2 pos2D,
        CardData.HabitatPropRule rule,
        float randomScale,
        Transform container,
        Vector3 centerWorldPos,
        string instanceName,
        DecorRandom rng,
        bool isSettlementDecor = false)
    {
        float effectiveScale = randomScale;
        string finalName = instanceName;
        if (isSettlementDecor && selectedPrefab != null)
        {
            string lower = selectedPrefab.name.ToLowerInvariant();
            bool isRock = lower.Contains("stone") || lower.Contains("rock") || lower.Contains("boulder");
            bool isTree = lower.Contains("tree") || lower.Contains("pine") || lower.Contains("oak") || lower.Contains("willow");
            if (isRock)
            {
                effectiveScale *= 0.55f;
                finalName += "_scaled";
            }
            else if (isTree)
            {
                effectiveScale *= 0.72f;
                finalName += "_scaled";
            }
        }

        float yOffset = GetPrefabBottomYOffset(selectedPrefab, rule.customGroundEmbed) * effectiveScale;
        Vector3 worldSpawnPos = centerWorldPos + new Vector3(pos2D.x, yOffset, pos2D.y);

        float tiltAngle = Mathf.Max(0f, rule.maxTiltAngle);
        Quaternion randomRotation = Quaternion.Euler(
            rng.Range(-tiltAngle, tiltAngle),
            rng.Range(0f, 360f),
            rng.Range(-tiltAngle, tiltAngle)
        ) * selectedPrefab.transform.rotation;

        GameObject propInstance = Instantiate(selectedPrefab, worldSpawnPos, randomRotation, container);
        propInstance.name = finalName;

        Vector3 targetScale = selectedPrefab.transform.localScale * effectiveScale;
        propInstance.transform.localScale = targetScale;

        // Deterministically center off-center FBX pivots using MeshFilter geometry (safe in Frame 0 Start() too)
        CenterPropVisualXZ(propInstance, worldSpawnPos, centerWorldPos, HexMetrics.InnerRadius * 0.86f);

        propInstance.transform.localScale = Vector3.zero;

        // Tự động tắt Collider trên các props trang trí để giải phóng CPU Physics
        Collider[] propColliders = propInstance.GetComponentsInChildren<Collider>();
        for (int c = 0; c < propColliders.Length; c++)
        {
            propColliders[c].enabled = false;
        }

        // Tắt đổ bóng cho các prop nhỏ (cỏ, hoa, sỏi đá, bụi cụm) để tối ưu draw calls
        if (effectiveScale < 0.75f || rule.minDistance < 0.35f || rule.clusterAsPatch)
        {
            Renderer[] propRenderers = propInstance.GetComponentsInChildren<Renderer>();
            for (int r = 0; r < propRenderers.Length; r++)
            {
                propRenderers[r].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        StartCoroutine(AnimatePropPopIn(propInstance.transform, targetScale));
        return propInstance;
    }

    /// <summary>
    /// Tính ma trận biến đổi đầy đủ từ hệ toạ độ của MeshFilter (có thể nằm ở object con)
    /// về hệ toạ độ của Prefab Root (bao gồm cả góc xoay, vị trí và tỉ lệ scale của toàn bộ các cấp con).
    /// </summary>
    public static Matrix4x4 GetMeshToPrefabMatrix(GameObject prefab, Transform meshTransform)
    {
        if (prefab == null || meshTransform == null) return Matrix4x4.identity;

        Matrix4x4 localToRoot = Matrix4x4.identity;
        Transform curr = meshTransform;
        while (curr != null && curr != prefab.transform)
        {
            Matrix4x4 localMat = Matrix4x4.TRS(curr.localPosition, curr.localRotation, curr.localScale);
            localToRoot = localMat * localToRoot;
            curr = curr.parent;
        }

        Matrix4x4 rootMat = Matrix4x4.TRS(Vector3.zero, prefab.transform.localRotation, prefab.transform.localScale);
        return rootMat * localToRoot;
    }

    public static bool TryComputeWorldMeshBounds(GameObject instance, out Bounds worldBounds)
    {
        worldBounds = default;
        if (instance == null) return false;

        MeshFilter[] filters = instance.GetComponentsInChildren<MeshFilter>(true);
        bool hasBounds = false;
        if (filters != null)
        {
            foreach (var mf in filters)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                Matrix4x4 m = mf.transform.localToWorldMatrix;
                Bounds b = mf.sharedMesh.bounds;
                for (int x = 0; x <= 1; x++)
                {
                    for (int y = 0; y <= 1; y++)
                    {
                        for (int z = 0; z <= 1; z++)
                        {
                            Vector3 corner = new Vector3(
                                x == 0 ? b.min.x : b.max.x,
                                y == 0 ? b.min.y : b.max.y,
                                z == 0 ? b.min.z : b.max.z);
                            Vector3 worldPt = m.MultiplyPoint3x4(corner);
                            if (!hasBounds)
                            {
                                worldBounds = new Bounds(worldPt, Vector3.zero);
                                hasBounds = true;
                            }
                            else
                            {
                                worldBounds.Encapsulate(worldPt);
                            }
                        }
                    }
                }
            }
        }
        return hasBounds;
    }

    public static void CenterPropVisualXZ(GameObject instance, Vector3 targetWorldPos, Vector3 tileCenterWorldPos, float maxHexInnerRadius)
    {
        if (instance == null) return;
        if (!TryComputeWorldMeshBounds(instance, out Bounds worldBounds)) return;

        Vector2 currentPosXZ = new Vector2(instance.transform.position.x, instance.transform.position.z);
        Vector2 meshCenterXZ = new Vector2(worldBounds.center.x, worldBounds.center.z);
        Vector2 pivotToMeshXZ = meshCenterXZ - currentPosXZ;

        Vector2 desiredVisualXZ = new Vector2(targetWorldPos.x, targetWorldPos.z);
        if (maxHexInnerRadius > 0.001f)
        {
            Vector2 rel = desiredVisualXZ - new Vector2(tileCenterWorldPos.x, tileCenterWorldPos.z);
            if (!IsPointInHexagon(rel, maxHexInnerRadius))
            {
                float len = rel.magnitude;
                if (len > 0.0001f)
                {
                    desiredVisualXZ = new Vector2(tileCenterWorldPos.x, tileCenterWorldPos.z) + (rel / len) * (maxHexInnerRadius * 0.92f);
                }
                else
                {
                    desiredVisualXZ = new Vector2(tileCenterWorldPos.x, tileCenterWorldPos.z);
                }
            }
        }

        Vector2 newTransformXZ = desiredVisualXZ - pivotToMeshXZ;
        instance.transform.position = new Vector3(newTransformXZ.x, instance.transform.position.y, newTransformXZ.y);

        if (pivotToMeshXZ.sqrMagnitude > 1e-6f)
        {
            var marker = instance.GetComponent<HexPropPivotOffset>();
            if (marker == null) marker = instance.AddComponent<HexPropPivotOffset>();
            marker.OffsetXZ = pivotToMeshXZ;
        }
    }

    public static Vector2 GetVisualCenterXZ(Transform prop)
    {
        if (prop == null) return Vector2.zero;
        var marker = prop.GetComponent<HexPropPivotOffset>();
        if (marker != null)
        {
            return new Vector2(prop.position.x + marker.OffsetXZ.x, prop.position.z + marker.OffsetXZ.y);
        }
        if (prop.localScale.sqrMagnitude > 1e-6f && TryComputeWorldMeshBounds(prop.gameObject, out Bounds wb))
        {
            return new Vector2(wb.center.x, wb.center.z);
        }
        return new Vector2(prop.position.x, prop.position.z);
    }

    public static void MoveVisualToXZ(Transform prop, Vector2 targetVisualXZ)
    {
        if (prop == null) return;
        Vector2 curVisual = GetVisualCenterXZ(prop);
        Vector2 curPos = new Vector2(prop.position.x, prop.position.z);
        Vector2 offset = curVisual - curPos;
        prop.position = new Vector3(targetVisualXZ.x - offset.x, prop.position.y, targetVisualXZ.y - offset.y);
    }

    /// <summary>
    /// Tính bán kính chiếm dụng mặt đất (XZ footprint) của prefab sau khi xoay và scale.
    /// Dùng để tự động trừ hao vùng sinh (boundary setback), đảm bảo rễ cây xòe hoặc tán cây to không bao giờ bị thò ra mép vực.
    /// </summary>
    private float GetPrefabHorizontalFootprint(GameObject prefab, CardData.HabitatPropRule rule, float scale)
    {
        if (prefab == null) return 0.05f;

        float baseFootprint = (rule != null ? Mathf.Max(0.04f, rule.minDistance * 0.55f) : 0.05f);

        if (!_radiusCache.TryGetValue(prefab, out float meshFootprintUnscaled))
        {
            meshFootprintUnscaled = 0f;
            MeshFilter[] filters = prefab.GetComponentsInChildren<MeshFilter>();
            if (filters != null && filters.Length > 0)
            {
                float maxRadiusXZ = 0f;
                foreach (var mf in filters)
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    Matrix4x4 fullMat = GetMeshToPrefabMatrix(prefab, mf.transform);
                    Bounds b = mf.sharedMesh.bounds;

                    for (int x = 0; x <= 1; x++)
                    {
                        for (int y = 0; y <= 1; y++)
                        {
                            for (int z = 0; z <= 1; z++)
                            {
                                Vector3 corner = new Vector3(
                                    x == 0 ? b.min.x : b.max.x,
                                    y == 0 ? b.min.y : b.max.y,
                                    z == 0 ? b.min.z : b.max.z
                                );
                                Vector3 pt = fullMat.MultiplyPoint3x4(corner);
                                float distXZ = Mathf.Sqrt(pt.x * pt.x + pt.z * pt.z);
                                if (distXZ > maxRadiusXZ) maxRadiusXZ = distXZ;
                            }
                        }
                    }
                }

                // Với cây đại thụ (HeroOak), phần rễ bám đất xòe ra chiếm khoảng 60-70% bán kính tán lá
                meshFootprintUnscaled = maxRadiusXZ * 0.65f;
            }

            if (meshFootprintUnscaled <= 0.01f)
            {
                meshFootprintUnscaled = baseFootprint;
            }

            _radiusCache[prefab] = meshFootprintUnscaled;
        }

        float totalFootprint = Mathf.Max(baseFootprint, meshFootprintUnscaled * scale);
        return Mathf.Clamp(totalFootprint, 0.04f, 0.45f);
    }

    /// <summary>
    /// Tự động tính độ cao cần nâng lên để đáy mesh tiếp xúc đúng mặt cỏ (Y=0),
    /// cắm sâu thêm đối với hoa dạng bó (bouquet/stem) để giấu chân cành và hạ tỉ lệ hoa ngang bằng thảm cỏ.
    /// </summary>
    public static float GetPrefabBottomYOffset(GameObject prefab, float customEmbed = 0f)
    {
        if (prefab == null) return 0f;

        float offset = 0f;
        MeshFilter[] filters = prefab.GetComponentsInChildren<MeshFilter>();
        if (filters != null && filters.Length > 0)
        {
            float minY = float.MaxValue;
            float maxY = float.MinValue;
            bool hasMesh = false;

            foreach (var mf in filters)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                hasMesh = true;

                Matrix4x4 fullMat = GetMeshToPrefabMatrix(prefab, mf.transform);
                Bounds b = mf.sharedMesh.bounds;

                for (int x = 0; x <= 1; x++)
                {
                    for (int y = 0; y <= 1; y++)
                    {
                        for (int z = 0; z <= 1; z++)
                        {
                            Vector3 corner = new Vector3(
                                x == 0 ? b.min.x : b.max.x,
                                y == 0 ? b.min.y : b.max.y,
                                z == 0 ? b.min.z : b.max.z
                            );
                            float rotY = fullMat.MultiplyPoint3x4(corner).y;
                            if (rotY < minY) minY = rotY;
                            if (rotY > maxY) maxY = rotY;
                        }
                    }
                }
            }

            if (!hasMesh) return 0f;

            float totalHeight = Mathf.Max(0.01f, maxY - minY);
            float groundEmbed = 0.02f;
            float maxRatio = 0.25f;

            // 1. Ưu tiên số 1: customEmbed do quy tắc riêng trong CardData ghi đè (nếu designer cố tình nhập > 0)
            if (customEmbed > 0f)
            {
                groundEmbed = customEmbed;
            }
            // 2. Ưu tiên số 2: Lấy trực tiếp từ component HexPropConfig gắn trên chính Prefab đó
            else
            {
                HexPropConfig propConfig = prefab.GetComponent<HexPropConfig>();
                if (propConfig == null)
                {
                    propConfig = prefab.GetComponentInChildren<HexPropConfig>();
                }

                if (propConfig != null)
                {
                    groundEmbed = propConfig.GroundEmbed;
                    maxRatio = propConfig.MaxEmbedHeightRatio;
                }
                else
                {
                    // 3. Fallback mặc định an toàn: Tự động tính 5% theo chiều cao mô hình (tối đa 5cm)
                    groundEmbed = Mathf.Clamp(totalHeight * 0.05f, 0.005f, 0.05f);
                }
            }

            // Trần an toàn: Không bao giờ cho phép chìm quá tỉ lệ tối đa của chiều cao prefab (mặc định 25%)
            groundEmbed = Mathf.Min(groundEmbed, totalHeight * maxRatio);

            offset = -minY - groundEmbed;
        }

        return offset;
    }

    /// <summary>
    /// Kiểm tra xem điểm 2D có nằm bên trong lục giác đều Pointed-Top với bán kính trong innerRadius hay không.
    /// Đối với Pointed-Top hexagon:
    /// - Cạnh nhọn đỉnh trên/dưới ở Z = ±outerRadius = ±innerRadius * (2 / sqrt(3)) ~ ±innerRadius * 1.1547f
    /// - Hai cạnh thẳng đứng ở X = ±innerRadius
    /// - Phương trình 4 cạnh nghiêng: |x| * (1 / sqrt(3)) + |y| <= outerRadius
    /// </summary>
    public static bool IsPointInHexagon(Vector2 point, float innerRadius)
    {
        if (innerRadius <= 0.001f) return false;

        float absX = Mathf.Abs(point.x);
        float absY = Mathf.Abs(point.y);
        float outerRadius = innerRadius * 1.1547005f;

        return absX <= innerRadius && (absX * 0.5773503f + absY) <= outerRadius;
    }

    /// <summary>
    /// Sinh điểm 2D ngẫu nhiên phân bố ĐỀU (Uniform Distribution) phủ kín toàn bộ 100% diện tích lục giác Pointed-Top,
    /// lan tỏa ra tận 6 góc nhọn và các cạnh biên mà không bị cắt tỉa hình tròn.
    /// </summary>
    private Vector2 GetRandomPointInHexagon(float maxInnerRadius, DecorRandom rng)
    {
        if (maxInnerRadius <= 0.01f) return Vector2.zero;

        float maxOuterRadius = maxInnerRadius * 1.1547005f;

        // Bounding-box rejection sampling:
        // Diện tích lục giác đều chiếm chính xác 75% diện tích hình chữ nhật bao quanh [-R_in, R_in] x [-R_out, R_out].
        // Do đó tỉ lệ thành công là 75% ngay lần thử đầu tiên, đảm bảo phân bố hoàn toàn đồng đều ra tận 6 góc.
        for (int i = 0; i < 60; i++)
        {
            float rx = rng.Range(-maxInnerRadius, maxInnerRadius);
            float ry = rng.Range(-maxOuterRadius, maxOuterRadius);

            float absX = Mathf.Abs(rx);
            float absY = Mathf.Abs(ry);

            if ((absX * 0.5773503f + absY) <= maxOuterRadius)
            {
                return new Vector2(rx, ry);
            }
        }

        return Vector2.zero;
    }

    /// <summary>
    /// Hiệu ứng trồi lên nảy nhẹ (EaseOutBack overshoot) giống game Preserve
    /// </summary>
    private IEnumerator AnimatePropPopIn(Transform target, Vector3 finalScale)
    {
        if (target == null) yield break;

        float duration = Mathf.Max(0.05f, popDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            if (target == null) yield break;

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            // Công thức EaseOutBack tạo độ nảy đàn hồi
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float overshoot = 1f + c3 * Mathf.Pow(t - 1f, 3) + c1 * Mathf.Pow(t - 1f, 2);

            target.localScale = finalScale * overshoot;
            yield return null;
        }

        if (target != null)
        {
            target.localScale = finalScale;
        }
    }

}

public sealed class HexPropPivotOffset : MonoBehaviour
{
    public Vector2 OffsetXZ;
}
