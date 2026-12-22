using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Quản lý vòng sáng highlight 3D dưới chân các ô bị thiên tai/vật cản ảnh hưởng.
    ///
    /// Ghi chú thiết kế (3B, 22/12/2026):
    /// - Đã loại bỏ hoàn toàn thẻ đen nổi trên màn hình (legacy DisasterWarningTag & DisasterUICanvas)
    ///   để tránh che/khuất sau nút chuyển đảo (IslandNavigationUI) và tránh đụng sortingOrder của Canvas HUD.
    /// - Toàn bộ thông báo thiên tai / vật cản tạm thời (Visitor) kèm nút "Locate" được hợp nhất
    ///   gọn vào nút Chuông Events trong CollapsibleHUDToolbar.
    /// - Chỉ ĐỌC dữ liệu từ DisasterRuntimeManager và vẽ vòng highlight 3D riêng, không đụng tới material ô hex.
    /// </summary>
    [DefaultExecutionOrder(-70)]
    public sealed class DisasterWarningUI : MonoBehaviour
    {
        private const double PermanentSecondsThreshold = 365d * 24d * 3600d;
        private const string ReclamationObstaclePrefix = "Reclamation_";

        [Header("Tham chiếu")]
        [SerializeField] private DisasterRuntimeManager manager;
        [SerializeField] private HexWorldGenerator worldGenerator;

        [Header("Vòng highlight")]
        [SerializeField] private float highlightRadius = 0.55f;
        [Tooltip("Độ cao vòng so với tâm ô. Tăng nếu vòng bị chìm dưới mặt khối hex.")]
        [SerializeField] private float highlightHeight = 0.08f;
        [Tooltip("Màu nền của vòng. Màu thiên tai được trộn lên trên màu này.")]
        [SerializeField] private Color highlightBaseColor = new Color(1f, 1f, 1f, 0.35f);
        [Tooltip("Bật để luôn vẽ vòng cho mọi ô bị ảnh hưởng (dễ quan sát khi phát triển).")]
        [SerializeField] private bool alwaysShowHighlights = true;

        private Material highlightMaterial;
        private Mesh highlightMesh;

        private readonly List<GameObject> tileBuffer = new List<GameObject>();
        private readonly List<Transform> highlightPool = new List<Transform>();

        /// <summary>
        /// Phân biệt vật cản cố định thuộc địa hình của đảo (khai hoang Đảo 3 "Reclamation_",
        /// khối băng Đảo 4 "FrostIce_", hoặc vật cản không hết hạn) với vật cản tạm thời do Visitor gửi.
        /// Dùng chung giữa DisasterWarningUI và CollapsibleHUDToolbar (Chuông Events).
        /// </summary>
        public static bool IsPermanentIslandObstacle(DisasterInstance instance)
        {
            if (instance == null) return true;
            if (instance.kind != DisasterKind.Obstacle) return false;

            string id = instance.instanceId;
            if (!string.IsNullOrEmpty(id) &&
                (id.StartsWith(ReclamationObstaclePrefix, StringComparison.Ordinal) ||
                 id.StartsWith(DisasterRuntimeManager.FrostIcePrefix, StringComparison.Ordinal)))
            {
                return true;
            }

            return instance.remainingSeconds >= PermanentSecondsThreshold ||
                   double.IsInfinity(instance.remainingSeconds) ||
                   double.IsNaN(instance.remainingSeconds);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Spawn();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (WorldLaunch.IsVisit || scene.name == VisitSession.VisitScene)
            {
                var visitUi = FindAnyObjectByType<DisasterWarningUI>(FindObjectsInactive.Include);
                if (visitUi != null) Destroy(visitUi.gameObject);
                return;
            }

            var runtimeManager = FindAnyObjectByType<DisasterRuntimeManager>();
            if (runtimeManager == null)
            {
                // Highlights belong to the world scene. Never leave them on World Map/menu scenes.
                var stale = FindAnyObjectByType<DisasterWarningUI>(FindObjectsInactive.Include);
                if (stale != null) Destroy(stale.gameObject);
                return;
            }
            Spawn();
        }

        private static void Spawn()
        {
            if (WorldLaunch.IsVisit || SceneManager.GetActiveScene().name == VisitSession.VisitScene) return;
            var runtimeManager = FindAnyObjectByType<DisasterRuntimeManager>();
            if (runtimeManager == null) return; // Manager sẽ tự gọi lại qua AttachWhenReady.

            var existing = FindAnyObjectByType<DisasterWarningUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                if (existing.manager == runtimeManager) return;
                existing.gameObject.SetActive(false);
                Destroy(existing.gameObject);
            }

            var go = new GameObject("DisasterWarningUI");
            var ui = go.AddComponent<DisasterWarningUI>();
            ui.manager = runtimeManager;
            ui.Build(runtimeManager);
        }

        /// <summary>Được DisasterRuntimeManager gọi khi nó sẵn sàng, tránh phụ thuộc thứ tự khởi tạo.</summary>
        public static void AttachWhenReady(DisasterRuntimeManager runtimeManager)
        {
            if (runtimeManager == null) return;
            if (WorldLaunch.IsVisit || SceneManager.GetActiveScene().name == VisitSession.VisitScene) return;
            var existing = FindAnyObjectByType<DisasterWarningUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                if (existing.manager == runtimeManager) return;
                existing.gameObject.SetActive(false);
                Destroy(existing.gameObject);
            }

            var go = new GameObject("DisasterWarningUI");
            var ui = go.AddComponent<DisasterWarningUI>();
            ui.manager = runtimeManager;
            ui.Build(runtimeManager);
        }

        private void Build(DisasterRuntimeManager disasterManager)
        {
            manager = disasterManager;
            worldGenerator = FindAnyObjectByType<HexWorldGenerator>();

            if (disasterManager != null)
            {
                disasterManager.DisasterStarted += OnDisasterChanged;
                disasterManager.DisasterChanged += OnDisasterChanged;
                disasterManager.DisasterEnded += OnDisasterChanged;
            }

            SyncHighlights();
        }

        private void OnDisasterChanged(DisasterInstance instance) => SyncHighlights();

        private void Update()
        {
            SyncHighlights();
        }

        private void SyncHighlights()
        {
            if (manager == null) manager = FindAnyObjectByType<DisasterRuntimeManager>();
            if (manager == null) return;
            if (worldGenerator == null) worldGenerator = FindAnyObjectByType<HexWorldGenerator>();
            if (worldGenerator == null) return;

            int used = 0;

            foreach (var instance in manager.ActiveDisasters)
            {
                if (instance == null) continue;
                if (DisasterRuntimeManager.IsFrostIceInstance(instance.instanceId)) continue;
                if (DisasterRuntimeManager.ExternalIsland12VfxActive &&
                    (DisasterRuntimeManager.IsSunbreakCurableKind(instance.kind) || instance.kind == DisasterKind.Drought)) continue;
                if (instance.kind == DisasterKind.Sandstorm ||
                    instance.kind == DisasterKind.Heatwave ||
                    instance.kind == DisasterKind.VolcanicEruption ||
                    instance.kind == DisasterKind.FrostGale ||
                    instance.kind == DisasterKind.Blizzard ||
                    instance.kind == DisasterKind.Hailstorm) continue;
                if (!alwaysShowHighlights &&
                    Time.unscaledTime - instance.startedAtUnscaledTime > 3f) continue;

                manager.FillAffectedTiles(instance, tileBuffer);
                foreach (var tile in tileBuffer)
                {
                    if (tile == null) continue;

                    Transform marker = GetHighlight(used++);
                    marker.gameObject.SetActive(true);
                    marker.position = new Vector3(tile.transform.position.x,
                        tile.transform.position.y + highlightHeight,
                        tile.transform.position.z);
                    marker.localScale = Vector3.one * (highlightRadius * 2f);

                    var renderer = marker.GetComponent<MeshRenderer>();
                    if (renderer != null)
                    {
                        Color accent = DisasterCatalog.AccentColor(instance.kind);
                        accent.a = 1f;
                        Color color = Color.Lerp(highlightBaseColor, accent, 0.75f);
                        color.a = Mathf.Max(0.6f, highlightBaseColor.a);
                        renderer.material.color = color;
                    }
                }
            }

            // Pool luôn được dùng theo thứ tự 0..used-1 nên mọi vòng từ used trở đi là vòng KHÔNG
            // còn ô nào dùng trong frame này -> phải tắt.
            for (int i = used; i < highlightPool.Count; i++)
            {
                var marker = highlightPool[i];
                if (marker != null) marker.gameObject.SetActive(false);
            }
        }

        private Transform GetHighlight(int index)
        {
            while (highlightPool.Count <= index)
            {
                var go = new GameObject("DisasterHighlight", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);

                go.GetComponent<MeshFilter>().sharedMesh = GetHighlightMesh();

                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = GetHighlightMaterial();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.allowOcclusionWhenDynamic = false;

                highlightPool.Add(go.transform);
            }
            return highlightPool[index];
        }

        private Mesh GetHighlightMesh()
        {
            if (highlightMesh != null) return highlightMesh;

            const int segments = 24;
            highlightMesh = new Mesh { name = "DisasterHighlightDisc" };

            var vertices = new Vector3[segments + 1];
            var triangles = new int[segments * 3];
            vertices[0] = Vector3.zero;

            for (int i = 0; i < segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                vertices[i + 1] = new Vector3(Mathf.Cos(angle) * 0.5f, 0f, Mathf.Sin(angle) * 0.5f);
            }
            for (int i = 0; i < segments; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = (i + 1) % segments + 1;
            }

            highlightMesh.vertices = vertices;
            highlightMesh.triangles = triangles;
            highlightMesh.RecalculateNormals();
            highlightMesh.RecalculateBounds();
            return highlightMesh;
        }

        private Material GetHighlightMaterial()
        {
            if (highlightMaterial != null) return highlightMaterial;

            // Material RIÊNG của UI này (không phải material của ô hex) nên được phép tạo và set màu.
            Shader shader = Shader.Find("Unlit/Color");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            highlightMaterial = new Material(shader) { name = "DisasterHighlightMat" };
            highlightMaterial.renderQueue = 3000; // Vẽ sau mặt đất để không bị khối hex che.
            return highlightMaterial;
        }

        private void OnDestroy()
        {
            if (manager != null)
            {
                manager.DisasterStarted -= OnDisasterChanged;
                manager.DisasterChanged -= OnDisasterChanged;
                manager.DisasterEnded -= OnDisasterChanged;
            }

            if (highlightMaterial != null) Destroy(highlightMaterial);
            if (highlightMesh != null) Destroy(highlightMesh);
        }
    }
}
