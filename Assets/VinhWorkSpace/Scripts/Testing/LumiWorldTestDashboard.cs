using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using LumiWorld.Economy.Crafting.Testing;
using LumiWorld.WildIncident.Testing;
using LumiWorld.WildIncident;
using LumiWorld.Acs;
using LumiWorld.Acs.TimeSystem;

namespace LumiWorld.Testing
{
    /// <summary>
    /// Bảng điều khiển kiểm thử hợp nhất (Unified Test & Debug Dashboard) cho LumiWorld.
    /// Thay vì dùng nhiều phím tắt riêng lẻ gây rối (F4, F5, F6, F7, F8, F9, F10, F11...),
    /// chỉ dùng DUY NHẤT 1 phím tắt (F1 hoặc dấu ngã ~) để bật/tắt toàn bộ menu test.
    /// </summary>
    [DisallowMultipleComponent]
    public class LumiWorldTestDashboard : MonoBehaviour
    {
        private static LumiWorldTestDashboard _instance;
        public static LumiWorldTestDashboard Instance => _instance;

        [Header("Cấu hình phím tắt bật/tắt")]
        [Tooltip("Phím tắt duy nhất để bật/tắt Test Dashboard (mặc định F1)")]
        [SerializeField] private Key toggleKey = Key.F1;
        [SerializeField] private bool allowBackquoteKey = true; // Phím ~ (Backquote)

        [Header("Trạng thái giao diện")]
        [SerializeField] private bool isOpen = false;

        private Rect windowRect = new Rect(20, 40, 700, 580);
        private int selectedTab = 0;
        private readonly string[] tabNames = new string[]
        {
            "📦 Kho",
            "🐺 Thú",
            "🌪️ Thiên Tai",
            "🩺 Bệnh",
            "💰 Tiền & Giờ",
            "⭐ Score",
            "🃏 Thẻ Bài"
        };

        private Vector2 resourceScrollPos;
        private Vector2 disasterScrollPos;
        private Vector2 illnessScrollPos;
        private Vector2 cardScrollPos;
        private string cardSearchText = "";
        private string scoreInput = "";
        private bool illnessBypassIslandGate = false;
        private string lastIllnessCheatMsg = "";
        private GUIStyle windowStyle;
        private GUIStyle headerStyle;
        private GUIStyle sectionStyle;
        private GUIStyle btnNormal;
        private GUIStyle btnGreen;
        private GUIStyle btnOrange;
        private GUIStyle btnRed;
        private GUIStyle btnPurple;
        private GUIStyle statusStyle;
        private bool stylesInitialized = false;

        // Công cụ test tự gắn trong Editor hoặc bản Development Build để test
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoAttach()
        {
            if (_instance == null && FindAnyObjectByType<LumiWorldTestDashboard>() == null)
            {
                GameObject go = new GameObject("[LumiWorld_TestDashboard]");
                go.AddComponent<LumiWorldTestDashboard>();
                DontDestroyOnLoad(go);
            }
        }
#endif

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            // Phím tắt duy nhất để Bật/Tắt Test UI
            bool togglePressed = false;
            if (toggleKey == Key.F1 && kb.f1Key.wasPressedThisFrame) togglePressed = true;
            else if (toggleKey == Key.F2 && kb.f2Key.wasPressedThisFrame) togglePressed = true;
            else if (toggleKey == Key.F3 && kb.f3Key.wasPressedThisFrame) togglePressed = true;
            else if (toggleKey == Key.F4 && kb.f4Key.wasPressedThisFrame) togglePressed = true;
            else if (toggleKey == Key.F12 && kb.f12Key.wasPressedThisFrame) togglePressed = true;

            if (allowBackquoteKey && kb.backquoteKey.wasPressedThisFrame) togglePressed = true;

            if (togglePressed)
            {
                isOpen = !isOpen;
            }

            // Phím tắt nhanh khi đang chơi game: F5 để thêm ngay +1 Thẻ Làng (Medieval_Village)
            if (kb.f5Key.wasPressedThisFrame)
            {
                GiveCardById("Medieval_Village", 1);
            }
        }

        private void InitStyles()
        {
            if (stylesInitialized) return;

            windowStyle = new GUIStyle(GUI.skin.window);
            windowStyle.fontSize = 13;
            windowStyle.fontStyle = FontStyle.Bold;

            headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            sectionStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(8, 8, 8, 8),
                margin = new RectOffset(0, 0, 4, 4)
            };

            btnNormal = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                fixedHeight = 32
            };

            btnGreen = new GUIStyle(btnNormal);
            btnGreen.normal.textColor = new Color(0.3f, 0.9f, 0.4f);

            btnOrange = new GUIStyle(btnNormal);
            btnOrange.normal.textColor = new Color(1f, 0.7f, 0.2f);

            btnRed = new GUIStyle(btnNormal);
            btnRed.normal.textColor = new Color(1f, 0.4f, 0.4f);

            btnPurple = new GUIStyle(btnNormal);
            btnPurple.normal.textColor = new Color(0.8f, 0.6f, 1f);

            statusStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Normal,
                wordWrap = true
            };

            stylesInitialized = true;
        }

        private void OnGUI()
        {
            if (!isOpen) return;

            InitStyles();
            windowRect = GUI.Window(999901, windowRect, DrawDashboardWindow, "🛠️ LUMIWORLD DEV DASHBOARD (Phím F1 hoặc ~ để tắt)");
        }

        private void DrawDashboardWindow(int windowId)
        {
            // Nút đóng góc trên
            if (GUI.Button(new Rect(windowRect.width - 32, 4, 28, 20), "✕"))
            {
                isOpen = false;
            }

            GUILayout.Space(8);

            // Thanh chọn Tab
            selectedTab = GUILayout.Toolbar(selectedTab, tabNames, GUILayout.Height(30));

            GUILayout.Space(8);

            switch (selectedTab)
            {
                case 0:
                    DrawResourceTab();
                    break;
                case 1:
                    DrawWildIncidentTab();
                    break;
                case 2:
                    DrawDisasterTab();
                    break;
                case 3:
                    DrawIllnessTab();
                    break;
                case 4:
                    DrawTimeAndMoneyTab();
                    break;
                case 5:
                    DrawScoreTab();
                    break;
                case 6:
                    DrawCardsTab();
                    break;
            }

            // Cho phép kéo thả cửa sổ
            GUI.DragWindow(new Rect(0, 0, windowRect.width, 24));
        }

        // ====================================================================
        // TAB 1: TÀI NGUYÊN & KHO ĐỒ
        // ====================================================================
        private void DrawResourceTab()
        {
            GUILayout.BeginVertical(sectionStyle);
            GUILayout.Label("<b>⚡ THAO TÁC NHANH KHO ĐỒ</b>", headerStyle);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("🌿 +50 Toàn Bộ Nguyên Liệu Thô", btnGreen))
            {
                CraftingInventoryTestTool.AddAllRawMaterials(50);
            }
            if (GUILayout.Button("🍲 +20 Toàn Bộ Thành Phẩm", btnOrange))
            {
                CraftingInventoryTestTool.AddAllProducts(20);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("⭐ +100 Tất Cả Tài Nguyên", btnPurple))
            {
                CraftingInventoryTestTool.AddAll(100);
            }
            if (GUILayout.Button("🗑️ Dọn Sạch Kho (0)", btnRed))
            {
                CraftingInventoryTestTool.ClearInventory();
            }
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();

            GUILayout.Space(4);

            // Nạp từng món cụ thể
            GUILayout.BeginVertical(sectionStyle);
            GUILayout.Label("<b>📋 NẠP LẺ TỪNG MÓN PHỔ BIẾN</b>", headerStyle);

            resourceScrollPos = GUILayout.BeginScrollView(resourceScrollPos, GUILayout.Height(250));

            DrawQuickResourceRow("resource.leafwood.raspberries", "Mâm Xôi (Thức ăn thú)");
            DrawQuickResourceRow("resource.leafwood.tender_leaves", "Lá Non Rừng Leafwood");
            DrawQuickResourceRow("resource.leafwood.acorns", "Quả Sồi");
            DrawQuickResourceRow("resource.leafwood.oak_wood", "Gỗ Sồi");
            DrawQuickResourceRow("resource.bloomfield.dandelion_flowers", "Hoa Bồ Công Anh");
            DrawQuickResourceRow("resource.bloomfield.wild_daisies", "Cúc Dại");
            DrawQuickResourceRow("resource.bloomfield.nectar", "Mật Hoa Nectar");
            DrawQuickResourceRow("resource.windheath.mountain_blueberries", "Việt Quất Núi");
            DrawQuickResourceRow("resource.plain.wheat", "Lúa Mì");
            DrawQuickResourceRow("resource.leafwood.bark_paper", "Giấy Vỏ Cây");
            DrawQuickResourceRow("resource.plain.wheat_flour", "Bột Mì");
            DrawQuickResourceRow("resource.food.wild_berry_nut_cake", "Bánh Hạt Quả Rừng");

            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        private void DrawQuickResourceRow(string resourceId, string displayName)
        {
            GUILayout.BeginHorizontal(GUI.skin.box);
            GUILayout.Label(displayName, GUILayout.Width(240));

            if (GUILayout.Button("+10", GUILayout.Width(55), GUILayout.Height(24)))
            {
                CraftingInventoryTestTool.AddResource(resourceId, 10);
            }
            if (GUILayout.Button("+50", GUILayout.Width(55), GUILayout.Height(24)))
            {
                CraftingInventoryTestTool.AddResource(resourceId, 50);
            }
            if (GUILayout.Button("+100", GUILayout.Width(60), GUILayout.Height(24)))
            {
                CraftingInventoryTestTool.AddResource(resourceId, 100);
            }
            GUILayout.EndHorizontal();
        }

        // ====================================================================
        // TAB 2: THÚ HOANG & SỰ CỐ
        // ====================================================================
        private void DrawWildIncidentTab()
        {
            GUILayout.BeginVertical(sectionStyle);
            GUILayout.Label("<b>🐺 ĐIỀU KHIỂN SỰ CỐ THÚ HOANG</b>", headerStyle);

            var mgr = WildPackIncidentManager.Instance;
            bool hasIncidents = mgr != null && mgr.ActiveIncidents != null && mgr.ActiveIncidents.Count > 0;
            string status = mgr != null ? (hasIncidents ? $"🔴 ĐANG CÓ BẦY THÚ ({mgr.ActiveIncidents.Count} sự cố)" : "🟢 Bản đồ yên bình (Không có sự cố)") : "⚠️ Chưa tìm thấy WildPackIncidentManager trong Scene";
            GUILayout.Label($"<b>Trạng thái:</b> {status}", statusStyle);

            GUILayout.Space(6);

            if (GUILayout.Button("⚡ Ép Sinh Bầy Thú Hoang Ngay (Force Spawn)", btnOrange))
            {
                WildIncidentTestTool.ForceSpawnImmediate();
            }

            GUILayout.Space(4);

            if (GUILayout.Button("🕊️ Dẹp Toàn Bộ Thú Hoang (Resolve All)", btnGreen))
            {
                WildIncidentTestTool.ResolveAllImmediate();
            }

            GUILayout.Space(4);

            if (GUILayout.Button("⏯️ Bật / Tạm Dừng Tự Động Sinh Sự Cố", btnNormal))
            {
                WildIncidentTestTool.ToggleAutoSpawn();
            }

            GUILayout.EndVertical();
        }

        // ====================================================================
        // TAB 3: THIÊN TAI & VẬT CẢN
        // ====================================================================
        private void DrawDisasterTab()
        {
            disasterScrollPos = GUILayout.BeginScrollView(disasterScrollPos, GUILayout.Height(485));

            GUILayout.BeginVertical(sectionStyle);
            GUILayout.Label("<b>🌪️ ĐIỀU KHIỂN THIÊN TAI (DISASTERS)</b>", headerStyle);

            var mgr = DisasterRuntimeManager.Instance;
            if (mgr == null)
            {
                GUILayout.Label("⚠️ DisasterRuntimeManager chưa có trong Scene hiện tại.", statusStyle);
            }

            GUILayout.Space(4);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("🪨 Sinh Vật Cản (Obstacle)", btnNormal))
            {
                DisasterRuntimeManager.Instance?.TestSpawn(DisasterKind.Obstacle);
            }
            if (GUILayout.Button("🔥 Sinh Cháy Rừng (Fire)", btnRed))
            {
                DisasterRuntimeManager.Instance?.TestSpawn(DisasterKind.ForestFire);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("🌦️ Mưa Giông (Rain Squall · I1)", btnNormal))
            {
                DisasterRuntimeManager.Instance?.TestSpawn(DisasterKind.RainSquall);
            }
            if (GUILayout.Button("☀️ Hạn Hán (Drought · I1)", btnOrange))
            {
                DisasterRuntimeManager.Instance?.TestSpawn(DisasterKind.Drought);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("🌫️ Sương Ẩm (Damp Mist · I2)", btnNormal))
            {
                DisasterRuntimeManager.Instance?.TestSpawn(DisasterKind.DampMist);
            }
            if (GUILayout.Button("🌪️ Lốc Xoáy (Cyclone · I2)", btnNormal))
            {
                DisasterRuntimeManager.Instance?.TestSpawn(DisasterKind.Cyclone);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("⛈️ Giông Nhiệt Đới (Monsoon · I2)", btnRed))
            {
                DisasterRuntimeManager.Instance?.TestSpawn(DisasterKind.MonsoonTempest);
            }
            if (GUILayout.Button("🌈 +5 Rainbow Sunbreak (I1/I2)", btnGreen))
            {
                GiveCardById("RainbowSunbreak", 5);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("🍂 Sinh Đất Cằn (Barren)", btnNormal))
            {
                DisasterRuntimeManager.Instance?.TestSpawn(DisasterKind.BarrenLand);
            }
            if (GUILayout.Button("🧹 Dọn Sạch Thiên Tai (Clear)", btnGreen))
            {
                DisasterRuntimeManager.Instance?.TestClearAll();
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("✨ +5 Divine Revival (Mọi Đảo)", btnPurple))
            {
                GiveCardById("DivineRevival", 5);
            }
            if (GUILayout.Button("🌧️ +5 Mưa Lớn (Pouring Rain)", btnNormal))
            {
                GiveCardById("Rain.Wet.Pouring", 5);
            }
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();

            GUILayout.Space(6);

            GUILayout.BeginVertical(sectionStyle);
            GUILayout.Label("<b>🏜️ THIÊN TAI & VẬT CẢN ĐẢO 3 (EMBER DUNE)</b>", headerStyle);

            var islandMgr = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
            string activeIsland = islandMgr != null ? islandMgr.ActiveIslandId : "unknown";
            bool desertUnlocked = islandMgr != null && islandMgr.IsUnlocked("desert");
            GUILayout.Label(
                $"<b>Đảo đang xem:</b> {activeIsland}  |  <b>Ember Dune:</b> {(desertUnlocked ? "Đã mở khóa" : "Chưa mở khóa")}  (Phím nhanh: G / H / V / R)",
                statusStyle);

            if (islandMgr != null && desertUnlocked && activeIsland != "desert")
            {
                if (GUILayout.Button("🧭 Bay Camera Tới Đảo 3 (Ember Dune)", btnPurple))
                {
                    islandMgr.FocusIsland("desert");
                }
            }

            GUILayout.Space(4);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("🌪️ Bão Cát (Sandstorm · G)", btnOrange))
            {
                DisasterRuntimeManager.Instance?.TestSpawn(DisasterKind.Sandstorm);
            }
            if (GUILayout.Button("🌡️ Sóng Nhiệt (Heatwave · H)", btnOrange))
            {
                DisasterRuntimeManager.Instance?.TestSpawn(DisasterKind.Heatwave);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("🌋 Núi Lửa Phun Trào (Volcano · V)", btnRed))
            {
                DisasterRuntimeManager.Instance?.TestSpawn(DisasterKind.VolcanicEruption);
            }
            if (GUILayout.Button("🌵 Vật Cản Cát (Wind Sweep)", btnNormal))
            {
                DisasterRuntimeManager.Instance?.TestSpawnDesertObstacle();
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUILayout.Label("<b>✨ Xem Nhanh Hiệu Ứng Viền Màn Hình Động (2.85s):</b>", statusStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Viền Bão Cát", btnOrange))
            {
                IslandAtmosphericEdgeOverlayUI.TryPreviewOverlay(DisasterKind.Sandstorm);
            }
            if (GUILayout.Button("Viền Sóng Nhiệt", btnOrange))
            {
                IslandAtmosphericEdgeOverlayUI.TryPreviewOverlay(DisasterKind.Heatwave);
            }
            if (GUILayout.Button("Viền Núi Lửa", btnRed))
            {
                IslandAtmosphericEdgeOverlayUI.TryPreviewOverlay(DisasterKind.VolcanicEruption);
            }
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();

            GUILayout.Space(6);

            GUILayout.BeginVertical(sectionStyle);
            GUILayout.Label("<b>❄️ THIÊN TAI & BĂNG ĐẢO 4 (FROSTVEIL)</b>", headerStyle);

            bool frostUnlocked = islandMgr != null && islandMgr.IsUnlocked("frost");
            int activeIce = mgr != null ? mgr.ActiveFrostIceCount : 0;
            GUILayout.Label(
                $"<b>Frostveil:</b> {(frostUnlocked ? "Đã mở khóa" : "Chưa mở khóa")}  |  <b>Khối băng mọc:</b> {activeIce}/6",
                statusStyle);

            GUILayout.BeginHorizontal();
            if (islandMgr != null && frostUnlocked && activeIsland != "frost")
            {
                if (GUILayout.Button("🧭 Bay Tới Đảo 4 (Frostveil)", btnPurple))
                {
                    islandMgr.FocusIsland("frost");
                }
            }
            if (GUILayout.Button("🔥 +5 Thermal Warmth", btnOrange))
            {
                GiveCardById("ThermalWarmth", 5);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("🧊 Mọc Khối Băng (Ice Block)", btnNormal))
            {
                DisasterRuntimeManager.Instance?.TestSpawnFrostIceBlock();
            }
            if (GUILayout.Button("☀️ Dọn Hết Băng & Hàn Khí", btnGreen))
            {
                DisasterRuntimeManager.Instance?.TestClearFrostIceBlocks();
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("🌬️ Gió Rét (Frost Gale)", btnNormal))
            {
                DisasterRuntimeManager.Instance?.TestSpawnFrostGale();
            }
            if (GUILayout.Button("❄️ Bão Tuyết (Blizzard)", btnOrange))
            {
                DisasterRuntimeManager.Instance?.TestSpawnBlizzard();
            }
            if (GUILayout.Button("🧊 Mưa Đá (Hailstorm)", btnRed))
            {
                DisasterRuntimeManager.Instance?.TestSpawnHailstorm();
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUILayout.Label("<b>✨ Xem Nhanh Viền Màn Hình Động Đảo 4:</b>", statusStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Viền Gió Rét", btnNormal))
            {
                IslandAtmosphericEdgeOverlayUI.TryPreviewOverlay(DisasterKind.FrostGale);
            }
            if (GUILayout.Button("Viền Bão Tuyết", btnOrange))
            {
                IslandAtmosphericEdgeOverlayUI.TryPreviewOverlay(DisasterKind.Blizzard);
            }
            if (GUILayout.Button("Viền Mưa Đá", btnRed))
            {
                IslandAtmosphericEdgeOverlayUI.TryPreviewOverlay(DisasterKind.Hailstorm);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(8);
            int instab = DisasterRuntimeManager.Instance != null ? DisasterRuntimeManager.Instance.GetSolumbraInstabilityCount() : 0;
            int overflipLimit = DisasterRuntimeManager.Instance?.Balance != null ? DisasterRuntimeManager.Instance.Balance.solumbraOverflipThreshold : 3;
            GUILayout.Label($"<b>🌗 THIÊN TAI ĐẢO 5 — SOLUMBRA (Bất ổn Overflip: {instab}/{overflipLimit}):</b>", headerStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("🌑 Nhật Thực (All Ngày)", btnOrange))
            {
                DisasterRuntimeManager.Instance?.TestSpawnSolumbraDisaster(DisasterKind.SolarEclipse);
            }
            if (GUILayout.Button("🩸 Nguyệt Thực (All Đêm)", btnPurple))
            {
                DisasterRuntimeManager.Instance?.TestSpawnSolumbraDisaster(DisasterKind.LunarEclipse);
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("☄️ Bão Mặt Trời (1 Cụm Ngày)", btnRed))
            {
                DisasterRuntimeManager.Instance?.TestSpawnSolumbraDisaster(DisasterKind.SolarStorm);
            }
            if (GUILayout.Button("🕳️ Bóng Tối Xâm Thực (1 Cụm Đêm)", btnPurple))
            {
                DisasterRuntimeManager.Instance?.TestSpawnSolumbraDisaster(DisasterKind.UmbralCorruption);
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("🃏 +3 SolumbraShift", btnGreen))
            {
                GiveCardById("SolumbraShift", 3);
            }
            if (GUILayout.Button("✨ +3 Divine Revival (Legend)", btnGreen))
            {
                GiveCardById("DivineRevival", 3);
            }
            GUILayout.EndHorizontal();

            GUILayout.Label("Xem nhanh viền màn hình động Đảo 5", headerStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Viền Nhật Thực", btnOrange))
                IslandAtmosphericEdgeOverlayUI.TryPreviewOverlay(DisasterKind.SolarEclipse);
            if (GUILayout.Button("Viền Nguyệt Thực", btnPurple))
                IslandAtmosphericEdgeOverlayUI.TryPreviewOverlay(DisasterKind.LunarEclipse);
            if (GUILayout.Button("Viền Bão Mặt Trời", btnRed))
                IslandAtmosphericEdgeOverlayUI.TryPreviewOverlay(DisasterKind.SolarStorm);
            if (GUILayout.Button("Viền Bóng Tối", btnPurple))
                IslandAtmosphericEdgeOverlayUI.TryPreviewOverlay(DisasterKind.UmbralCorruption);
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
        }

        // ====================================================================
        // TAB 4: BỆNH SINH VẬT (PHASE 5C — 4 ĐẢO)
        // ====================================================================
        private void DrawIllnessTab()
        {
            illnessScrollPos = GUILayout.BeginScrollView(illnessScrollPos, GUILayout.Height(485));

            var prod = ResourceProductionRuntime.Instance;
            bool heatUnlocked = ResourceProductionRuntime.IsHeatFeverUnlocked();
            bool frostUnlocked = ResourceProductionRuntime.IsFrostColdUnlocked();
            bool solumbraUnlocked = ResourceProductionRuntime.IsSolumbraIllnessUnlocked();

            GUILayout.BeginVertical(sectionStyle);
            GUILayout.Label("<b>🩺 BỆNH SINH VẬT 5 ĐẢO</b>", headerStyle);

            if (prod == null)
            {
                GUILayout.Label("⚠️ ResourceProductionRuntime chưa hoạt động trong Scene hiện tại.", statusStyle);
                GUILayout.EndVertical();
                GUILayout.EndScrollView();
                return;
            }

            GUILayout.Label(
                $"<b>Cổng mở bệnh:</b>  Sốt nóng (I3): {(heatUnlocked ? "<color=#4ADE80>MỞ</color>" : "<color=#F87171>KHÓA</color>")} | " +
                $"Cảm lạnh (I4): {(frostUnlocked ? "<color=#4ADE80>MỞ</color>" : "<color=#F87171>KHÓA</color>")} | " +
                $"Bệnh Nhật Thực (I5): {(solumbraUnlocked ? "<color=#4ADE80>MỞ</color>" : "<color=#F87171>KHÓA</color>")}",
                statusStyle);

            illnessBypassIslandGate = GUILayout.Toggle(
                illnessBypassIslandGate,
                " Bỏ qua khóa Đảo 3 / Đảo 4 khi bấm gây bệnh thử (chỉ dùng để test nhanh)");

            if (!string.IsNullOrEmpty(lastIllnessCheatMsg))
            {
                GUILayout.Label($"<color=#FDE047>▸ {lastIllnessCheatMsg}</color>", statusStyle);
            }

            GUILayout.Space(4);
            GUILayout.Label("<b>🦠 Gây bệnh thử 1 con ngẫu nhiên (Patient Zero · Legend miễn dịch):</b>", statusStyle);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("🥶 Cảm Lạnh NẶNG (Đảo 4)", btnRed))
            {
                TriggerCheatInfect(prod, CreatureIllnessKind.FrostCold, CreatureIllnessSeverity.Severe, HabitatIsland.Frost);
            }
            if (GUILayout.Button("❄️ Cảm Lạnh Thường (Starter)", btnNormal))
            {
                TriggerCheatInfect(prod, CreatureIllnessKind.FrostCold, CreatureIllnessSeverity.Normal, HabitatIsland.Starter);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("🔥 Sốt Nóng (Đảo 3)", btnOrange))
            {
                TriggerCheatInfect(prod, CreatureIllnessKind.HeatFever, CreatureIllnessSeverity.Normal, HabitatIsland.Arid);
            }
            if (GUILayout.Button("🌧️ Ốm Ẩm / Cảm Thường (Đảo 1-2)", btnNormal))
            {
                TriggerCheatInfect(prod, CreatureIllnessKind.GeneralDamp, CreatureIllnessSeverity.Normal, HabitatIsland.Starter);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("🌘 Bệnh Nhật Thực (EclipseSickness · Đảo 5)", btnPurple))
            {
                TriggerCheatInfect(prod, CreatureIllnessKind.EclipseSickness, CreatureIllnessSeverity.Severe, HabitatIsland.Solumbra);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("⚡ Ép 1 Nhịp Lây Lan Biome", btnPurple))
            {
                int spread = prod.TestForceContagionStep();
                lastIllnessCheatMsg = spread > 0
                    ? $"Đã lây thêm {spread} sinh vật trong các biome đang có bệnh."
                    : "Chưa lây thêm con nào (chưa có con bệnh hoặc các con còn lại đã bệnh / miễn dịch / Legend).";
            }
            if (GUILayout.Button("💚 Chữa Hết & Xóa Miễn Dịch", btnGreen))
            {
                int healed = prod.TestHealAllIllnesses(clearImmunity: true);
                lastIllnessCheatMsg = $"Đã reset khỏe mạnh cho {healed} sinh vật (kèm xóa miễn dịch tạm để test lại).";
            }
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();

            GUILayout.Space(4);

            // Cấp thuốc chữa bệnh nhanh
            GUILayout.BeginVertical(sectionStyle);
            GUILayout.Label("<b>🧪 CẤP THUỐC CHỮA BỆNH VÀO KHO (HERBAL)</b>", headerStyle);

            if (GUILayout.Button("✨ +5 TẤT CẢ 8 LOẠI THUỐC HERBAL (ĐẢO 1 → 4)", btnGreen))
            {
                int count = GrantAllCheatMedicines(5);
                lastIllnessCheatMsg = $"Đã cộng +5 mỗi loại cho {count}/8 thuốc Herbal vào Warehouse.";
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+5 F6 (Trị Lạnh)", btnOrange))
            {
                GrantSingleCheatMedicine(CreatureIllnessSettings.HearthBellWarmingTonicId, 5, "Hearth-Bell Warming Tonic (F6)");
            }
            if (GUILayout.Button("+5 F7 (Panacea 0s)", btnPurple))
            {
                GrantSingleCheatMedicine(CreatureIllnessSettings.AuroraPanaceaElixirId, 5, "Aurora Panacea Elixir (F7)");
            }
            if (GUILayout.Button("+5 Saffron (Sốt)", btnOrange))
            {
                GrantSingleCheatMedicine(CreatureIllnessSettings.SaffronCactusElixirId, 5, "Saffron Cactus Elixir");
            }
            if (GUILayout.Button("+5 Forest Syrup", btnNormal))
            {
                GrantSingleCheatMedicine(CreatureIllnessSettings.ForestHerbalSyrupId, 5, "Forest Herbal Syrup");
            }
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();

            GUILayout.Space(4);

            // Danh sách trạng thái trực tiếp
            GUILayout.BeginVertical(sectionStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>📋 TRẠNG THÁI HIỆN TẠI TRÊN BẢN ĐỒ</b>", headerStyle);
            if (GUILayout.Button("Log Console", GUILayout.Width(95), GUILayout.Height(24)))
            {
                Debug.Log(prod.BuildIllnessDiagnosticSummary());
                lastIllnessCheatMsg = "Đã in bảng chẩn đoán bệnh 4 đảo ra Unity Console.";
            }
            GUILayout.EndHorizontal();

            GUILayout.Label(prod.BuildIllnessDiagnosticSummary(), statusStyle);
            GUILayout.EndVertical();

            GUILayout.EndScrollView();
        }

        private void TriggerCheatInfect(
            ResourceProductionRuntime prod,
            CreatureIllnessKind kind,
            CreatureIllnessSeverity severity,
            HabitatIsland island)
        {
            bool ok = prod.TestInfectRandomResident(
                kind,
                severity,
                island,
                out _,
                out string msg,
                ignoreIslandUnlockGate: illnessBypassIslandGate);
            lastIllnessCheatMsg = msg;
            if (ok) Debug.Log($"[Illness Cheat] {msg}");
            else Debug.LogWarning($"[Illness Cheat] {msg}");
        }

        private int GrantAllCheatMedicines(int amount)
        {
            var inv = ResourceInventory.Instance;
            if (inv == null) return 0;

            string[] medIds =
            {
                CreatureIllnessSettings.HerbalFlowerPowderId,
                CreatureIllnessSettings.ForestHerbalSyrupId,
                CreatureIllnessSettings.LotusMintTeaId,
                CreatureIllnessSettings.SylvanElixirId,
                CreatureIllnessSettings.SaffronCactusElixirId,
                CreatureIllnessSettings.DesertMyrrhIncenseId,
                CreatureIllnessSettings.HearthBellWarmingTonicId,
                CreatureIllnessSettings.AuroraPanaceaElixirId
            };

            int addedTypes = 0;
            foreach (string id in medIds)
            {
                ResourceData res = ResourceCatalog.Find(id) ?? LumiWorld.Economy.Crafting.CraftingCatalog.GetResource(id);
                if (res != null && inv.Add(res, amount) > 0) addedTypes++;
            }
            EconomySaveSystem.Instance?.SaveNow();
            HexPlacementPreviewHUD.ShowFeedbackToast($"[Cheat] +{amount} all {addedTypes} Herbal medicines");
            return addedTypes;
        }

        private void GrantSingleCheatMedicine(string resourceId, int amount, string label)
        {
            var inv = ResourceInventory.Instance;
            if (inv == null) { lastIllnessCheatMsg = "Chưa tìm thấy ResourceInventory."; return; }
            ResourceData res = ResourceCatalog.Find(resourceId) ?? LumiWorld.Economy.Crafting.CraftingCatalog.GetResource(resourceId);
            if (res == null) { lastIllnessCheatMsg = $"Không tìm thấy ResourceData: {resourceId}"; return; }
            inv.Add(res, amount);
            EconomySaveSystem.Instance?.SaveNow();
            lastIllnessCheatMsg = $"Đã cộng +{amount} {label} vào Warehouse.";
            HexPlacementPreviewHUD.ShowFeedbackToast($"[Cheat] +{amount} {label}");
        }

        // ====================================================================
        // TAB 4: TIỀN VÀNG & THỜI GIAN
        // ====================================================================
        private void DrawTimeAndMoneyTab()
        {
            // Phần 1: Tiền xu / Vàng
            GUILayout.BeginVertical(sectionStyle);
            GUILayout.Label("<b>💰 VÍ TIỀN LUMI COIN</b>", headerStyle);

            int currentCoins = CurrencyWallet.HasInstance ? CurrencyWallet.Instance.Balance : -1;
            GUILayout.Label($"<b>Số dư hiện tại:</b> {(currentCoins >= 0 ? $"{currentCoins:N0} Coins" : "Chưa nạp ví")}", statusStyle);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("💵 +500 Coins", btnGreen))
            {
                CurrencyWallet.Instance?.Add(500, CoinReason.DevCheat);
            }
            if (GUILayout.Button("💰 +2,000 Coins", btnGreen))
            {
                CurrencyWallet.Instance?.Add(2000, CoinReason.DevCheat);
            }
            if (GUILayout.Button("💎 +10,000 Coins", btnGreen))
            {
                CurrencyWallet.Instance?.Add(10000, CoinReason.DevCheat);
            }
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();

            GUILayout.Space(8);

            // Phần 2: Thời gian gameplay
            GUILayout.BeginVertical(sectionStyle);
            GUILayout.Label("<b>⏱️ ĐỒNG HỒ & THỜI GIAN GAMEPLAY</b>", headerStyle);

            bool isPaused = GameTimeRuntime.Instance != null && GameTimeRuntime.Instance.IsPaused;
            GUILayout.Label($"<b>Trạng thái đồng hồ:</b> {(isPaused ? "⏸️ ĐANG TẠM DỪNG (PAUSED)" : "▶️ ĐANG CHẠY BÌNH THƯỜNG")}", statusStyle);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(isPaused ? "▶️ Tiếp Tục Chạy (Resume)" : "⏸️ Tạm Dừng (Pause)", isPaused ? btnGreen : btnOrange))
            {
                GameTimeRuntime.Instance?.TogglePause();
            }
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUILayout.Space(8);
            DrawDayNightControls();
        }

        private void DrawDayNightControls()
        {
            var cycle = GlobalDayNightRuntime.Instance;
            if (cycle == null) return;
            GUILayout.BeginVertical(sectionStyle);
            GUILayout.Label("<b>Global Day/Night (Solumbra)</b>", headerStyle);
            GUILayout.Label($"Phase: {cycle.CurrentPhase}    Remaining: {cycle.RemainingSeconds:F1}s    NightBlend: {cycle.NightBlend:F2}", statusStyle);
            GUILayout.Label($"IsPaused: {cycle.IsPaused}    IsVisit: {cycle.IsVisit}", statusStyle);
            bool enabledBefore = GUI.enabled;
            GUI.enabled = enabledBefore && !cycle.IsPaused && !cycle.IsVisit;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Flip Day ⇄ Night", btnGreen)) cycle.TryManualFlip(out _);
            if (GUILayout.Button("+30s", btnGreen) && cycle.TryDebugAdvance(30, out _)) WorldSaveSystem.MarkDirty();
            if (GUILayout.Button("+60s", btnGreen) && cycle.TryDebugAdvance(60, out _)) WorldSaveSystem.MarkDirty();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Jump Near Transition (5s left)", btnOrange) &&
                cycle.TryDebugAdvance(System.Math.Max(0, cycle.RemainingSeconds - 5), out _)) WorldSaveSystem.MarkDirty();
            if (GUILayout.Button("Reset Day", btnOrange) && cycle.TryResetDay(out _)) WorldSaveSystem.MarkDirty();
            GUILayout.EndHorizontal();
            var sun = RenderSettings.sun;
            if (sun && sun.TryGetComponent<GlobalDayNightLightingController>(out var lighting))
            {
                var moment = lighting.Preview ?? WorldLightingPalette.Moment(cycle.IsNight, cycle.PhaseProgress01);
                GUILayout.Label($"Sky: {moment}  ·  {(lighting.Preview.HasValue ? "Preview only" : "Live")}", statusStyle);
                GUILayout.BeginHorizontal();
                for (int i = 0; i <= (int)SkyMoment.Moonlight; ++i)
                    if (GUILayout.Button(((SkyMoment)i).ToString())) lighting.Preview = (SkyMoment)i;
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Live sky")) { lighting.Preview = null; lighting.PreviewAurora = false; }
                lighting.PreviewAurora = GUILayout.Toggle(lighting.PreviewAurora, "Preview Solumbra · Soft Aurora");
                GUILayout.EndHorizontal();
            }
            GUI.enabled = enabledBefore;

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
#if UNITY_EDITOR
            if (GUILayout.Button("🌙 Discover Solumbra", btnPurple))
            {
                LumiWorld.Acs.Islands.IslandRuntimeManager.Instance?.DiscoverForEditor("solumbra");
            }
#endif
            if (GUILayout.Button("🃏 +6 Solumbra Natures", btnGreen))
            {
                GiveCardById("eden_day_001", 6);
                GiveCardById("mothhaven_day_001", 6);
                GiveCardById("starwell_day_001", 6);
                GiveCardById("SolumbraShift", 3);
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        // ====================================================================
        // TAB 5: SCORE CHEAT
        // ====================================================================
        private void DrawScoreTab()
        {
            GUILayout.BeginVertical(sectionStyle);
            GUILayout.Label("<b>⭐ ĐIỂM SCORE</b>", headerStyle);

            ScoreManager scoreManager = ScoreManager.Instance;
            if (scoreManager == null)
            {
                GUILayout.Label("⚠️ ScoreManager chưa có trong Scene hiện tại.", statusStyle);
                GUILayout.EndVertical();
                return;
            }

            GUILayout.Label($"<b>Điểm hiện tại:</b> {scoreManager.CurrentScore:N0}", statusStyle);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+10", btnGreen)) scoreManager.AddBonusScore(10);
            if (GUILayout.Button("+50", btnGreen)) scoreManager.AddBonusScore(50);
            if (GUILayout.Button("+100", btnGreen)) scoreManager.AddBonusScore(100);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Đặt điểm:", GUILayout.Width(75));
            scoreInput = GUILayout.TextField(scoreInput);
            if (GUILayout.Button("Áp dụng", btnOrange, GUILayout.Width(90)) &&
                int.TryParse(scoreInput, out int targetScore))
            {
                scoreManager.SetScore(targetScore);
            }
            GUILayout.EndHorizontal();

            if (GUILayout.Button("Reset Score (0)", btnRed))
            {
                scoreManager.ResetScore();
                scoreInput = "0";
            }

            GUILayout.EndVertical();
        }

        // ====================================================================
        // TAB 6: THẺ BÀI (CARD CHEAT)
        // ====================================================================
        private void DrawCardsTab()
        {
            // Phần 1: Phím tắt & Thao tác nhanh
            GUILayout.BeginVertical(sectionStyle);
            GUILayout.Label("<b>⚡ THAO TÁC NHANH THẺ BÀI (Phím F5: +1 Thẻ Làng)</b>", headerStyle);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("🏰 +1 Thẻ Làng (Village)", btnGreen))
            {
                GiveCardById("Medieval_Village", 1);
            }
            if (GUILayout.Button("🏰 +5 Thẻ Làng (Test Cụm)", btnGreen))
            {
                GiveCardById("Medieval_Village", 5);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("🌧️ +1 Thẻ Mưa (Rain)", btnNormal))
            {
                GiveCardById("Rain", 1);
            }
            if (GUILayout.Button("🔥 +5 Thermal Warmth", btnOrange))
            {
                GiveCardById("ThermalWarmth", 5);
            }
            if (GUILayout.Button("🌊 +1 Thẻ Sông (River)", btnNormal))
            {
                GiveCardById("River", 1);
            }
            if (GUILayout.Button("🌲 +1 Thẻ Rừng (Leafwood)", btnNormal))
            {
                GiveCardById("Leafwood", 1);
            }
            GUILayout.EndHorizontal();

            if (GUILayout.Button("Cấp đủ Hybrid Epic + Legendary", btnPurple))
            {
                GrantRareHybridSet();
            }

            GUILayout.EndVertical();

            GUILayout.Space(6);

            // Phần 2: Toàn bộ danh mục thẻ bài trong game
            GUILayout.BeginVertical(sectionStyle);
            GUILayout.Label("<b>📚 DANH MỤC TẤT CẢ THẺ BÀI TRONG GAME</b>", headerStyle);

            GUILayout.BeginHorizontal();
            GUILayout.Label("🔍 Tìm thẻ:", GUILayout.Width(75));
            cardSearchText = GUILayout.TextField(cardSearchText);
            if (!string.IsNullOrEmpty(cardSearchText) && GUILayout.Button("✕", GUILayout.Width(25)))
            {
                cardSearchText = "";
            }
            GUILayout.EndHorizontal();

            List<CardData> allCards = GetAllAvailableCards();

            cardScrollPos = GUILayout.BeginScrollView(cardScrollPos, GUILayout.Height(240));

            int count = 0;
            foreach (var card in allCards)
            {
                if (card == null) continue;

                if (!string.IsNullOrEmpty(cardSearchText))
                {
                    bool matchName = card.cardName != null && card.cardName.IndexOf(cardSearchText, System.StringComparison.OrdinalIgnoreCase) >= 0;
                    bool matchId = card.cardID != null && card.cardID.IndexOf(cardSearchText, System.StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!matchName && !matchId) continue;
                }

                count++;
                GUILayout.BeginHorizontal(GUI.skin.box);

                string typeIcon = card.cardType switch
                {
                    CardType.Building => "🏰",
                    CardType.Terrain => "🌲",
                    CardType.Creature => "🦊",
                    CardType.Special => "✨",
                    _ => "🃏"
                };

                GUILayout.Label($"<b>{typeIcon} {card.cardName}</b> <color=#94A3B8>({card.cardID})</color>", GUILayout.Width(260));

                if (GUILayout.Button("+1 Vào Tay", btnGreen, GUILayout.Width(95), GUILayout.Height(24)))
                {
                    GiveCard(card, 1);
                }
                if (GUILayout.Button("+3", btnOrange, GUILayout.Width(45), GUILayout.Height(24)))
                {
                    GiveCard(card, 3);
                }

                GUILayout.EndHorizontal();
            }

            if (count == 0)
            {
                GUILayout.Label("<i>Không tìm thấy thẻ bài nào khớp với từ khóa tìm kiếm.</i>");
            }

            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        private static List<CardData> GetRareHybridCards()
        {
            var cards = new List<CardData>();
            foreach (var card in Resources.LoadAll<CardData>("Cards"))
            {
                if (card.cardType == CardType.Creature &&
                    (card.rarity == CardRarity.Epic || card.rarity == CardRarity.Legend) &&
                    BreedingManager.IsNewHybridKey(card.EffectiveCardId))
                {
                    cards.Add(card);
                }
            }
            return cards;
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Tools/LumiWorld/Cheats/Cấp đủ Hybrid Epic + Legendary")]
#endif
        private static void GrantRareHybridSet()
        {
            var desk = CardDeskController.Instance;
            if (!Application.isPlaying || WorldLaunch.IsVisit || desk == null || !desk.HandReady)
            {
                Debug.LogWarning("[Card Cheat] Mở đảo của bạn trong Play Mode và chờ tay bài tải xong.");
                return;
            }

            var cards = GetRareHybridCards();
            if (cards.Count == 0)
            {
                Debug.LogWarning("[Card Cheat] Không tìm thấy Hybrid Epic hoặc Legendary.");
                return;
            }

            int added = 0;
            foreach (var card in cards)
            {
                string id = card.EffectiveCardId;
                if (desk.GetHeldCount(id) > 0) continue;
                desk.AddRewardCard(card);
                if (desk.GetHeldCount(id) > 0) added++;
            }

            int held = cards.FindAll(card => desk.GetHeldCount(card.EffectiveCardId) > 0).Count;
            string message = $"Hybrid Epic + Legendary: {held}/{cards.Count} loại trên tay, thêm {added} lá.";
            Debug.Log($"[Card Cheat] {message}");
            HexPlacementPreviewHUD.ShowFeedbackToast(message);
        }

        public static void GiveCard(CardData card, int count = 1)
        {
            if (card == null || count <= 0) return;

            if (CardDeskController.Instance != null && CardDeskController.Instance.HandReady)
            {
                for (int i = 0; i < count; i++)
                {
                    CardDeskController.Instance.AddRewardCard(card);
                }
                Debug.Log($"<color=#10B981>[Card Cheat] Đã thêm {count} lá '{card.cardName}' ({card.cardID}) vào bộ bài trên tay!</color>");
                if (HexPlacementPreviewHUD.Instance != null)
                {
                    HexPlacementPreviewHUD.ShowFeedbackToast($"[Cheat] +{count} {card.cardName}");
                }
            }
            else
            {
                HandCards.AddWithoutSaving(card, count);
                Debug.Log($"<color=#10B981>[Card Cheat] Đã thêm {count} lá '{card.cardName}' vào kho bài lưu!</color>");
            }
        }

        public static void GiveCardById(string cardId, int count = 1)
        {
            CardData card = FindCardById(cardId);
            if (card != null)
            {
                GiveCard(card, count);
            }
            else
            {
                Debug.LogWarning($"<color=#F59E0B>[Card Cheat] Không tìm thấy CardData nào có ID '{cardId}'!</color>");
            }
        }

        public static CardData FindCardById(string cardId)
        {
            if (string.IsNullOrEmpty(cardId)) return null;

            if (WorldSaveSystem.Instance != null && WorldSaveSystem.Instance.Cards != null)
            {
                CardData found = WorldSaveSystem.Instance.Cards.Find(cardId);
                if (found != null) return found;
            }

            CardData[] loadedCards = Resources.FindObjectsOfTypeAll<CardData>();
            if (loadedCards != null)
            {
                foreach (var c in loadedCards)
                {
                    if (c != null && (c.cardID == cardId || c.name == cardId)) return c;
                }
            }

#if UNITY_EDITOR
            string[] guids = UnityEditor.AssetDatabase.FindAssets("t:CardData");
            if (guids != null)
            {
                foreach (var g in guids)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(g);
                    CardData c = UnityEditor.AssetDatabase.LoadAssetAtPath<CardData>(path);
                    if (c != null && (c.cardID == cardId || c.name == cardId)) return c;
                }
            }
#endif
            return null;
        }

        private static List<CardData> GetAllAvailableCards()
        {
            List<CardData> result = new List<CardData>();
            HashSet<string> seenIds = new HashSet<string>();

            if (WorldSaveSystem.Instance != null && WorldSaveSystem.Instance.Cards != null)
            {
                foreach (var c in WorldSaveSystem.Instance.Cards.All)
                {
                    if (c != null && !seenIds.Contains(c.cardID))
                    {
                        seenIds.Add(c.cardID);
                        result.Add(c);
                    }
                }
            }

            CardData[] loadedCards = Resources.FindObjectsOfTypeAll<CardData>();
            if (loadedCards != null)
            {
                foreach (var c in loadedCards)
                {
                    if (c != null && !string.IsNullOrEmpty(c.cardID) && !seenIds.Contains(c.cardID))
                    {
                        seenIds.Add(c.cardID);
                        result.Add(c);
                    }
                }
            }

#if UNITY_EDITOR
            string[] guids = UnityEditor.AssetDatabase.FindAssets("t:CardData");
            if (guids != null)
            {
                foreach (var g in guids)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(g);
                    CardData c = UnityEditor.AssetDatabase.LoadAssetAtPath<CardData>(path);
                    if (c != null && !string.IsNullOrEmpty(c.cardID) && !seenIds.Contains(c.cardID))
                    {
                        seenIds.Add(c.cardID);
                        result.Add(c);
                    }
                }
            }
#endif

            result.Sort((a, b) =>
            {
                int typeCmp = a.cardType.CompareTo(b.cardType);
                if (typeCmp != 0) return typeCmp;
                return string.Compare(a.cardName, b.cardName, System.StringComparison.Ordinal);
            });

            return result;
        }
    }
}
