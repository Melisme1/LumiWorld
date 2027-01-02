using System;
using System.Collections.Generic;
using UnityEngine;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Bộ điều phối trung tâm của hệ thống thiên tai/vật cản.
    ///
    /// Trách nhiệm:
    ///  - Sinh thiên tai/vật cản ngẫu nhiên mỗi 5–10 phút (theo DisasterBalance + IDisasterClock).
    ///  - Quản lý vòng đời: lan theo môi trường (cháy) hoặc bán kính (bão), đếm giờ, tự tắt.
    ///  - Đếm mật độ dùng mưa: 4 thẻ mưa trong 10 giây -> sinh bão.
    ///  - Cung cấp API cho thẻ mưa (áp mưa để dập), cho khai thác (hệ số), cho UI (danh sách highlight).
    ///
    /// KHÔNG tự ý sửa các hệ thống khác: mọi tương tác đều qua TileDisasterState + API công khai.
    /// Việc tô màu ô uỷ quyền hoàn toàn cho TileDisasterVisualTint (an toàn với asset material).
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-80)]
    public sealed partial class DisasterRuntimeManager : MonoBehaviour
    {
        private static DisasterRuntimeManager instance;

        public static DisasterRuntimeManager Instance
        {
            get
            {
                if (instance == null) instance = FindAnyObjectByType<DisasterRuntimeManager>();
                return instance;
            }
        }

        public static bool TryGetActive(out DisasterRuntimeManager manager)
        {
            manager = Instance;
            return manager != null && manager.isActiveAndEnabled;
        }

        [Header("Tham chiếu")]
        [SerializeField] private HexWorldGenerator worldGenerator;
        [Tooltip("Balance của hệ thống. Bắt buộc để chạy.")]
        [SerializeField] private DisasterBalance balance;
        [Tooltip("Đồng hồ dùng cho vòng đời. Trống = wall-clock thực.")]
        [SerializeField] private MonoBehaviour clockSource;

        [Header("Test Tools (chỉ dùng khi phát triển)")]
        [Tooltip("Bật để dùng phím tắt sinh thiên tai trong Play Mode: O=Vật cản, F=Cháy, C=Bão, D=Hạn, B=Khô cằn, G=Bão cát (Đảo 3), H=Sóng nhiệt (Đảo 3), V=Núi lửa (Đảo 3), R=Xóa hết.")]
        [SerializeField] private bool enableTestHotkeys = true;
        [Tooltip("Màu khối debug đánh dấu vật cản khi chưa gán obstaclePrefab.")]
        [SerializeField] private Color debugObstacleColor = new Color(0.35f, 0.36f, 0.40f, 1f);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [Tooltip("In log xác nhận chuỗi spawn -> state -> renderer/shader khi sinh thiên tai. Chỉ có trong Editor/Development Build.")]
        [SerializeField] private bool debugSpawnDiagnostics = true;
#endif

        private IDisasterClock clock;
        private readonly Dictionary<string, DisasterInstance> disasters = new Dictionary<string, DisasterInstance>();
        private readonly List<DisasterInstance> activeList = new List<DisasterInstance>();
        private readonly Dictionary<string, double> nextSpreadAt = new Dictionary<string, double>();
        private readonly Dictionary<string, List<HexCoordinates>> spreadFrontier = new Dictionary<string, List<HexCoordinates>>();
        private readonly Dictionary<string, double> lastTick = new Dictionary<string, double>();
        private readonly Dictionary<string, GameObject> spawnedVisuals = new Dictionary<string, GameObject>();

        // Ô đã được MƯA DẬP nhưng thiên tai vẫn đang cháy ở các ô khác.
        //
        // Cần riêng tập này vì: state.Clear(kind) chỉ gỡ Mark trên ô, nhưng ô vẫn có thể
        // là hàng xóm của một ô đang cháy khác -> SpreadDisaster sẽ bén lửa lại (xem nhánh
        // IsLushTile trong SpreadDisaster). Mưa phải mang nghĩa "ô này TẮT LỬA": không cháy,
        // không bén lại, và không truyền lửa đi tiếp cho tới khi thiên tai kết thúc hẳn.
        private readonly Dictionary<string, HashSet<HexCoordinates>> suppressedTiles =
            new Dictionary<string, HashSet<HexCoordinates>>();

        // Theo dõi component particle theo toạ độ ô để bật/tắt khói-lửa đúng trạng thái.
        // Key = toạ độ hex; value = component quản lý hiệu ứng của ô đó.
        private readonly Dictionary<HexCoordinates, TileDisasterParticles> tileParticles =
            new Dictionary<HexCoordinates, TileDisasterParticles>();

        // Ô nào đang được xử lý hiệu ứng khói/lửa thuộc instance nào (để dọn khi thiên tai kết thúc).
        // Key = instanceId; value = tập toạ độ ô đã/đang có hiệu ứng của instance đó.
        private readonly Dictionary<string, HashSet<HexCoordinates>> particleTilesByInstance =
            new Dictionary<string, HashSet<HexCoordinates>>();

        // Ô vừa bén lửa nhưng CHƯA bị phá ngay: chờ hết creationDelaySeconds mới thành ô cháy.
        // Nhờ vậy người chơi kịp thấy "ô này sắp cháy" và có thể dập bằng mưa.
        // Key = instanceId, value = fromTime (giây theo clock) -> danh sách ô.
        private readonly Dictionary<string, Dictionary<HexCoordinates, double>> pendingFire =
            new Dictionary<string, Dictionary<HexCoordinates, double>>();

        // Cửa sổ đếm mưa để kích hoạt bão.
        private readonly List<double> rainTimestamps = new List<double>();
        private bool rainTriggeredCyclonePending;

        private System.Random rng;
        private double nextSpawnAt;
        private double lastUpdateClockSeconds = double.NaN;
        private int instanceCounter;
        private bool runtimeReady;
        private readonly HashSet<string> appliedInboxObstacleIds = new HashSet<string>();

        public event Action<DisasterInstance> DisasterStarted;
        public event Action<DisasterInstance> DisasterEnded;
        /// <summary>Phát khi tập ô bị ảnh hưởng thay đổi (lan/tắt) để UI vẽ lại highlight.</summary>
        public event Action<DisasterInstance> DisasterChanged;
        /// <summary>Phát khi một Legend Hybrid chặn thành công thiên tai trong vùng phủ 1-Biome.</summary>
        public event Action<ActiveHybridEffectViewModel, DisasterKind, HexCoordinates> LegendBlockedDisaster;
        /// <summary>Phát khi người chơi dùng thẻ Mưa trên đảo của mình (dùng cho phơi nhiễm mưa lạnh ở Starter sau khi mở Đảo 4).</summary>
        public event Action<HexCoordinates, DisasterRainStrength> RainAppliedOnTile;

        public IReadOnlyList<DisasterInstance> ActiveDisasters => activeList;

        /// <summary>
        /// Clears active disasters on one island only (used by Island Guardians such as Tet 2026 Goat).
        /// </summary>
        public int ClearDisastersForGuardian(string islandId)
        {
            var targets = activeList.FindAll(d => IsGuardianTarget(d, islandId));
            foreach (var d in targets) EndDisaster(d);
            return targets.Count;
        }

        /// <summary>Thiên tai đầu tiên trên đảo mà Guardian cần dọn; null nếu không có.</summary>
        public DisasterInstance FindGuardianTarget(string islandId) => activeList.Find(d => IsGuardianTarget(d, islandId));

        // Vật cản có sẵn của đảo không phải thiên tai nên Guardian bỏ qua
        private static bool IsGuardianTarget(DisasterInstance d, string islandId) =>
            d != null && !(d.kind == DisasterKind.Obstacle && IsIslandStaticObstacleInstance(d.instanceId)) &&
            string.Equals(IslandIdAt(d.origin), islandId, StringComparison.OrdinalIgnoreCase);

        /// <summary>Đảo chứa ô này; không xác định được thì lấy đảo đang mở.</summary>
        private static string IslandIdAt(HexCoordinates hex)
        {
            var islands = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
            return (islands != null ? islands.IslandAt(hex) : null) ?? LumiWorld.Guardians.IslandGuardianManager.GetCurrentIslandId();
        }

        // Thời gian đàn thú hoang còn ở lại sau khi cháy rừng bùng lên, trước khi bỏ chạy.
        private const float WildPackFleeDelaySeconds = 10f;
        private Coroutine wildPackFleeRoutine;

        private System.Collections.IEnumerator WildPackFleeAfterDelay()
        {
            // Đếm theo thời gian chơi: tạm dừng khi game pause (timeScale = 0).
            yield return new WaitForSeconds(WildPackFleeDelaySeconds);
            wildPackFleeRoutine = null;
            // Lửa đã tắt trong 10 giây đó thì đàn thú ở lại.
            if (!HasActiveFire || !WildPackIncidentManager.HasActiveIncident || WildPackIncidentManager.Instance == null)
                yield break;
            WildPackIncidentManager.Instance.ResolveAllIncidents();
            Debug.Log("[LumiWorld Disaster] Cháy rừng: đàn thú hoang bỏ chạy khỏi đảo.");
        }

        /// <summary>Đang có cháy rừng trên đảo (thú hoang không xuất hiện trong lúc này).</summary>
        public static bool HasActiveFire
        {
            get
            {
                if (!TryGetActive(out var manager)) return false;
                foreach (var disaster in manager.activeList)
                    if (disaster != null && disaster.kind == DisasterKind.ForestFire) return true;
                return false;
            }
        }
        public DisasterBalance Balance => balance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        private void Awake()
        {
            instance = this;
            clock = ResolveClock();
            rng = new System.Random(Environment.TickCount);
        }

        // Coroutine dừng khi component bị tắt: bỏ dấu để lần cháy sau còn hẹn được giờ thú hoang bỏ chạy.
        private void OnDisable()
        {
            wildPackFleeRoutine = null;
            DisconnectSolumbraPhaseHook();
        }

        private void OnEnable()
        {
            // CỐ Ý KHÔNG ScheduleNextSpawn() ở đây: OnEnable chạy TRƯỚC Start, lúc đó balance
            // còn null nên lịch sẽ không được đặt và nextSpawnAt giữ nguyên 0 -> thiên tai spawn
            // ngay frame đầu. Lịch được đặt ở cuối Start() sau khi balance đã sẵn sàng.
        }

        private void Start()
        {
            if (worldGenerator == null) worldGenerator = FindAnyObjectByType<HexWorldGenerator>();
            if (balance == null) balance = Resources.Load<DisasterBalance>("DisasterBalance");
#if UNITY_EDITOR
            if (balance == null)
            {
                string[] guids = UnityEditor.AssetDatabase.FindAssets("t:DisasterBalance");
                if (guids.Length > 0)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]);
                    balance = UnityEditor.AssetDatabase.LoadAssetAtPath<DisasterBalance>(path);
                }
            }
#endif
            if (balance != null && !balance.IsValid(out string balanceError))
                Debug.LogWarning($"[LumiWorld Disaster] DisasterBalance chưa hợp lệ: {balanceError}", balance);

            if (balance == null)
            {
                Debug.LogError("[LumiWorld Disaster] Chưa gán DisasterBalance nên hệ thống thiên tai không chạy. " +
                    "Tạo asset (Create > LumiWorld > Disaster > Disaster Balance) rồi gán vào component này, " +
                    "hoặc đặt tại Resources/DisasterBalance.", this);
                enabled = false;
                return;
            }

            EnsureTileDisasterStates();
            DisasterWarningUI.AttachWhenReady(this);
            Island3DisasterVfxManager.AttachWhenReady(this);
            Island4FrostVfxManager.AttachWhenReady(this);
            Island4WeatherVfxManager.AttachWhenReady(this);
            RainCardVfxManager.AttachWhenReady(this);
            Island12WeatherVfxManager.AttachWhenReady(this);
            Island5SolumbraVfxManager.AttachWhenReady(this);
            IslandAtmosphericEdgeOverlayUI.AttachWhenReady(this);

            // Mọi thay đổi thiên tai đều đánh dấu cần lưu đảo (WorldSaveSystem tự bỏ qua khi đang thăm đảo)
            DisasterStarted += _ => WorldSaveSystem.MarkDirty();
            DisasterChanged += _ => WorldSaveSystem.MarkDirty();
            DisasterEnded += _ => WorldSaveSystem.MarkDirty();

            // Có thiên tai trong bản lưu thì dựng lại; không thì đặt lịch spawn ĐẦU TIÊN sau khi balance
            // đã chắc chắn sẵn sàng. Nhờ vậy lần sinh thiên tai đầu tiên cách thời điểm vào game đúng nhịp
            // minSpawnIntervalMinutes..maxSpawnIntervalMinutes, không còn nổ ngay frame 1.
            if (WorldLaunch.IsVisit) ApplyVisitBurnedTiles();
            else if (!TryRestoreFromSave())
            {
                ScheduleNextSpawn();
                InitializeFrostThermal();
            }

            ConnectSolumbraPhaseHook();
            runtimeReady = true;
        }

        /// <summary>
        /// Đang thăm đảo: tô đen và ẩn cây trên các ô cháy theo snapshot của chủ đảo.
        /// Chỉ để xem: không có thiên tai nào chạy, không lan, không ghi gì.
        /// </summary>
        private void ApplyVisitBurnedTiles()
        {
            if (worldGenerator == null) return;
            foreach (HexPointRecord point in VisitSession.BurnedTiles)
            {
                if (point == null) continue;
                var hex = new HexCoordinates(point.q, point.r);
                if (!worldGenerator.MapTiles.TryGetValue(hex, out var tileObj) || tileObj == null) continue;
                var state = TileDisasterState.Ensure(tileObj);
                if (state == null) continue;
                state.coordinates = hex;
                state.isBurned = true;
                state.health = 0f; // ô đã bị phá: VFX đổ nát (StormWreck đảo Wet) dựa vào HP 0
                SuppressHabitatOnTile(tileObj);
                state.RefreshVisual();
            }

            foreach (HexPointRecord point in VisitSession.FrozenRuinsTiles)
            {
                if (point == null) continue;
                var hex = new HexCoordinates(point.q, point.r);
                if (!worldGenerator.MapTiles.TryGetValue(hex, out var tileObj) || tileObj == null) continue;
                var state = TileDisasterState.Ensure(tileObj);
                if (state == null) continue;
                state.coordinates = hex;
                state.isFrozenRuins = true;
                state.health = 0f;
                SuppressHabitatOnTile(tileObj);
                state.RefreshVisual();
            }

            ApplyVisitDisasterTiles();
        }

        /// <summary>
        /// Đang thăm đảo: vẽ lại thiên tai đang chạy lúc chủ đảo Share (lửa, lốc, khối vật cản, màu hạn hán/khô cằn).
        /// Chỉ đánh dấu ô và hiệu ứng, không tạo DisasterInstance nên không có gì chạy, lan hay hết hạn.
        /// </summary>
        private void ApplyVisitDisasterTiles()
        {
            // Thiên tai phủ cụm (đảo 1–2 và Frostveil) do các VFX manager riêng vẽ theo DisasterInstance:
            // gom mỗi loại thành một instance chỉ để hiển thị (Update không chạy khi thăm nên không lan, không hết hạn).
            var visitGroups = new Dictionary<DisasterKind, HexCoordinates>();
            var visitSandstorm = new List<GameObject>();
            var visitHeatwave = new List<GameObject>();
            var visitVolcanic = new List<GameObject>();

            foreach (SnapshotDisasterTile shown in VisitSession.DisasterTiles)
            {
                if (shown == null) continue;
                var hex = new HexCoordinates(shown.q, shown.r);
                if (!worldGenerator.MapTiles.TryGetValue(hex, out var tileObj) || tileObj == null) continue;
                var state = TileDisasterState.Ensure(tileObj);
                if (state == null) continue;

                string visitId = $"visit-{shown.q}-{shown.r}";
                state.coordinates = hex;
                state.hasObstacle = shown.hasObstacle;
                state.isFrozenRuins = shown.isFrozenRuins;
                state.isSolumbraRuins = shown.isSolumbraRuins;
                state.aridity = Mathf.Clamp01(shown.aridity);
                if (shown.kinds != null)
                    foreach (string name in shown.kinds)
                    {
                        if (!Enum.TryParse(name, out DisasterKind kind)) continue;
                        bool grouped = IsIsland12ClusterWeatherKind(kind) || kind == DisasterKind.Drought || IsFrostDisasterKind(kind);
                        state.Mark(kind, grouped ? "visit_" + kind : visitId);
                        if (grouped && !visitGroups.ContainsKey(kind)) visitGroups[kind] = hex;
                        if (kind == DisasterKind.Sandstorm) visitSandstorm.Add(tileObj);
                        else if (kind == DisasterKind.Heatwave) visitHeatwave.Add(tileObj);
                        else if (kind == DisasterKind.VolcanicEruption) visitVolcanic.Add(tileObj);
                        if (kind == DisasterKind.ForestFire) ShowFireOnTile(visitId, tileObj);
                        else if (kind == DisasterKind.Cyclone && !ExternalIsland12VfxActive)
                        {
                            var fx = GetTileParticles(tileObj, hex);
                            if (fx != null) { fx.ShowCyclone(); TrackParticleTile(visitId, hex); }
                        }
                    }

                if (shown.hasObstacle)
                    SpawnObstacleVisual(new DisasterInstance { instanceId = visitId, kind = DisasterKind.Obstacle, origin = hex }, tileObj);
                state.RefreshVisual();
            }

            foreach (var group in visitGroups)
            {
                var instance = new DisasterInstance
                {
                    instanceId = "visit_" + group.Key,
                    kind = group.Key,
                    origin = group.Value,
                    totalSeconds = 1,
                    remainingSeconds = 1,
                    startedAtUnscaledTime = Time.unscaledTime
                };
                disasters[instance.instanceId] = instance;
                activeList.Add(instance);
                DisasterChanged?.Invoke(instance);
            }

            if (visitSandstorm.Count > 0 || visitHeatwave.Count > 0 || visitVolcanic.Count > 0)
            {
                var vfx = Island3DisasterVfxManager.AttachWhenReady(this);
                if (vfx != null)
                {
                    if (visitSandstorm.Count > 0) vfx.ShowVisitCluster("visit_sandstorm", DisasterKind.Sandstorm, visitSandstorm);
                    if (visitHeatwave.Count > 0) vfx.ShowVisitCluster("visit_heatwave", DisasterKind.Heatwave, visitHeatwave);
                    if (visitVolcanic.Count > 0) vfx.ShowVisitCluster("visit_volcanic", DisasterKind.VolcanicEruption, visitVolcanic);
                }
            }
        }

        // ------------------------------------------------------------------
        // Lưu / nạp (world_<id>.json, qua WorldSaveSystem)
        // ------------------------------------------------------------------

        /// <summary>
        /// Ghi dấu thiên tai trên ô và các thiên tai đang chạy. Thời gian ghi dạng "còn bao nhiêu giây"
        /// tại lúc lưu; WorldSaveSystem ghi kèm savedAtUtc.
        /// </summary>
        public void CaptureForSave(DisasterSaveData data)
        {
            data.tiles.Clear();
            data.active.Clear();
            data.saved = true;
            data.instanceCounter = instanceCounter;
            if (data.appliedInboxObstacleIds == null)
                data.appliedInboxObstacleIds = new List<string>();
            data.appliedInboxObstacleIds.Clear();
            data.appliedInboxObstacleIds.AddRange(appliedInboxObstacleIds);
            double now = clock.NowSeconds;
            data.windUseAges = windUses.ConvertAll(time => Math.Max(0, now - time));
            CaptureSolumbraForSave(data, now);
            data.nextSpawnInSeconds = nextSpawnAt >= double.MaxValue / 2 ? -1 : Math.Max(0, nextSpawnAt - now);
            CaptureFrostThermalForSave(data);

            foreach (var state in TileDisasterState.All)
            {
                if (state == null) continue;
                bool hasData = state.hasObstacle || state.isBurned || state.isFrozenRuins || state.isSolumbraRuins || state.aridity > 0f ||
                               state.hasReceivedWater || state.HasAnyDisaster || state.health < 99.5f ||
                               state.chillExposureSeconds > 0.01f || state.warmthShieldRemainingSeconds > 0.01f;
                if (!hasData) continue;
                var tile = new DisasterTileRecord { q = state.coordinates.Q, r = state.coordinates.R,
                    hasObstacle = state.hasObstacle, isBurned = state.isBurned, isFrozenRuins = state.isFrozenRuins,
                    isSolumbraRuins = state.isSolumbraRuins,
                    aridity = state.aridity, hasReceivedWater = state.hasReceivedWater, health = state.health,
                    chillExposureSeconds = state.chillExposureSeconds,
                    warmthShieldRemainingSeconds = state.warmthShieldRemainingSeconds };
                foreach (var mark in state.ActiveDisasters)
                    tile.marks.Add(new DisasterMarkRecord { kind = mark.Key.ToString(), instanceId = mark.Value });
                data.tiles.Add(tile);
            }

            foreach (var instance in activeList)
            {
                double elapsedSinceTick = Math.Max(0, now - GetLastTick(instance));
                var record = new DisasterRecord
                {
                    instanceId = instance.instanceId, kind = instance.kind.ToString(),
                    q = instance.origin.Q, r = instance.origin.R, originAffinity = (int)instance.originAffinity,
                    remainingSeconds = Math.Max(0, instance.remainingSeconds - elapsedSinceTick),
                    totalSeconds = instance.totalSeconds, rainApplied = instance.rainApplied,
                    destroyedCount = instance.destroyedCount,
                    isFromVisitor = instance.isFromVisitor,
                    spreadInSeconds = nextSpreadAt.TryGetValue(instance.instanceId, out var spreadAt) && spreadAt < double.MaxValue / 2
                        ? Math.Max(0, spreadAt - now) : -1
                };
                if (spreadFrontier.TryGetValue(instance.instanceId, out var frontier))
                    foreach (var hex in frontier) record.frontier.Add(new HexPointRecord { q = hex.Q, r = hex.R });
                if (suppressedTiles.TryGetValue(instance.instanceId, out var suppressed))
                    foreach (var hex in suppressed) record.suppressed.Add(new HexPointRecord { q = hex.Q, r = hex.R });
                if (pendingFire.TryGetValue(instance.instanceId, out var pending))
                    foreach (var pair in pending)
                        record.pendingFire.Add(new PendingFireRecord { q = pair.Key.Q, r = pair.Key.R,
                            elapsedSeconds = Math.Max(0, now - pair.Value) });
                data.active.Add(record);
            }
        }

        /// <summary>Dựng lại dấu và đồng hồ disaster từ save. Toàn bộ đồng hồ disaster đóng băng khi rời đảo.</summary>
        private bool TryRestoreFromSave()
        {
            if (WorldLaunch.IsVisit || worldGenerator == null) return false;
            WorldSaveSystem world = WorldSaveSystem.Instance;
            if (world == null || world.SavesBlocked || world.RestoredData == null) return false;
            DisasterSaveData data = world.RestoredData.disasters;
            if (data == null || !data.saved) return false;
            appliedInboxObstacleIds.Clear();
            if (data.appliedInboxObstacleIds != null)
            {
                foreach (string inboxId in data.appliedInboxObstacleIds)
                    if (!string.IsNullOrWhiteSpace(inboxId)) appliedInboxObstacleIds.Add(inboxId);
            }

            // Disaster time advances only while the owner's island is open. Remaining durations
            // and relative timers were captured when leaving, so menu/map/visit/offline time is excluded.
            const double offline = 0;
            double now = clock.NowSeconds;
            windUses.Clear();
            if (data.windUseAges != null)
                foreach (double age in data.windUseAges)
                    if (age >= 0 && age <= balance.sandstormWindWindowSeconds) windUses.Add(now - age);
            RestoreSolumbraFromSave(data, now);

            // 1. Dấu trên từng ô
            foreach (var tileRecord in data.tiles)
            {
                if (tileRecord == null) continue;
                var hex = new HexCoordinates(tileRecord.q, tileRecord.r);
                if (!worldGenerator.MapTiles.TryGetValue(hex, out var tileObj) || tileObj == null) continue;
                var state = TileDisasterState.Ensure(tileObj);
                if (state == null) continue;
                state.coordinates = hex;
                state.hasObstacle = tileRecord.hasObstacle;
                state.isBurned = tileRecord.isBurned;
                state.isFrozenRuins = tileRecord.isFrozenRuins;
                state.isSolumbraRuins = tileRecord.isSolumbraRuins;
                state.aridity = Mathf.Clamp01(tileRecord.aridity);
                state.hasReceivedWater = tileRecord.hasReceivedWater;
                state.health = tileRecord.health >= 0f
                    ? Mathf.Clamp(tileRecord.health, 0f, 100f)
                    : (state.IsDestroyed ? 0f : 100f);
                foreach (var mark in tileRecord.marks)
                    if (mark != null && Enum.TryParse(mark.kind, out DisasterKind markKind))
                        state.Mark(markKind, mark.instanceId);
                if (state.IsDestroyed) SuppressHabitatOnTile(tileObj);
                state.RefreshVisual();
            }
            HabitatRuntimeManager.NotifyWorldChanged();

            // 2. Thiên tai đang chạy
            int maxCounter = Math.Max(instanceCounter, data.instanceCounter);
            foreach (var record in data.active)
            {
                if (record == null || string.IsNullOrEmpty(record.instanceId) ||
                    !Enum.TryParse(record.kind, out DisasterKind kind)) continue;

                var instance = new DisasterInstance
                {
                    instanceId = record.instanceId, kind = kind,
                    origin = new HexCoordinates(record.q, record.r),
                    originAffinity = (BiomeAffinity)record.originAffinity,
                    totalSeconds = record.totalSeconds,
                    remainingSeconds = Math.Max(0, record.remainingSeconds - offline),
                    rainApplied = record.rainApplied, destroyedCount = record.destroyedCount,
                    isFromVisitor = record.isFromVisitor,
                    startedAtUnscaledTime = Time.unscaledTime
                };
                disasters[instance.instanceId] = instance;
                activeList.Add(instance);
                lastTick[instance.instanceId] = now;
                nextSpreadAt[instance.instanceId] = record.spreadInSeconds < 0 ? double.MaxValue : now + record.spreadInSeconds;

                var frontier = new List<HexCoordinates>();
                foreach (var point in record.frontier) if (point != null) frontier.Add(new HexCoordinates(point.q, point.r));
                spreadFrontier[instance.instanceId] = frontier;

                if (record.suppressed.Count > 0)
                {
                    EnsureSuppressedSet(instance.instanceId);
                    foreach (var point in record.suppressed)
                        if (point != null) suppressedTiles[instance.instanceId].Add(new HexCoordinates(point.q, point.r));
                }

                if (record.pendingFire.Count > 0)
                {
                    var queue = new Dictionary<HexCoordinates, double>();
                    foreach (var pending in record.pendingFire)
                    {
                        if (pending == null) continue;
                        var hex = new HexCoordinates(pending.q, pending.r);
                        queue[hex] = now - Math.Max(0, pending.elapsedSeconds); // đứng yên khi tắt game
                        ShowSmokeOnTile(instance.instanceId, hex);
                    }
                    pendingFire[instance.instanceId] = queue;
                }

                // Hình ảnh: khối vật cản ở ô gốc, lửa trên ô đang cháy, lốc trên ô bị bão
                if (worldGenerator.MapTiles.TryGetValue(instance.origin, out var originTile) && originTile != null &&
                    kind == DisasterKind.Obstacle)
                    SpawnObstacleVisual(instance, originTile);
                foreach (var state in TileDisasterState.All)
                {
                    if (state == null || !state.HasInstance(kind, instance.instanceId)) continue;
                    if (kind == DisasterKind.ForestFire) ShowFireOnTile(instance.instanceId, state.gameObject);
                    else if (kind == DisasterKind.Cyclone && !ExternalIsland12VfxActive)
                    {
                        var fx = GetTileParticles(state.gameObject, state.coordinates);
                        if (fx != null) { fx.ShowCyclone(); TrackParticleTile(instance.instanceId, state.coordinates); }
                    }
                }

                maxCounter = Math.Max(maxCounter, ParseCounter(instance.instanceId));
                DisasterChanged?.Invoke(instance);
            }
            instanceCounter = maxCounter;

            // 3. Lịch sinh thiên tai mới đứng yên khi tắt game
            if (data.nextSpawnInSeconds >= 0) nextSpawnAt = now + data.nextSpawnInSeconds;
            else ScheduleNextSpawn();

            RestoreFrostThermalFromSave(data);

            Debug.Log($"[LumiWorld Disaster] Đã dựng lại {activeList.Count} thiên tai và {data.tiles.Count} ô có dấu; đồng hồ được tiếp tục từ lúc rời đảo.", this);
            return true;
        }

        // Thẻ người khác gửi đang chờ chủ đảo trả lời dùng khiên. Chưa trả lời thì chưa xác nhận với server,
        // nên tắt game giữa chừng lần sau vẫn được hỏi lại.
        private readonly HashSet<string> askingShield = new HashSet<string>();
        private readonly Dictionary<string, bool> shieldDecisions = new Dictionary<string, bool>();
        private readonly HashSet<string> blockedInboxObstacleIds = new HashSet<string>();

        // Đã chặn: ghi id rồi báo "không có tác dụng" để bên gọi ack mà không hiện thông báo trúng thiên tai
        private bool MarkInboxBlocked(string obstacleId, out bool discard)
        {
            appliedInboxObstacleIds.Add(obstacleId);
            blockedInboxObstacleIds.Add(obstacleId);
            WorldSaveSystem.Instance?.SaveNow();
            discard = true;
            return false;
        }

        /// <summary>
        /// Applies an inbox obstacle on the owner's loaded island and commits both the effect
        /// and its deduplication id to the world save before the caller acknowledges the inbox.
        /// </summary>
        public bool ApplyInboxObstacle(ObstacleInboxPayload payload, string inboxItemId) =>
            ApplyInboxObstacle(payload, inboxItemId, out _);

        /// <summary>
        /// Áp chướng ngại người khác gửi. Trả false khi chưa áp; khi đó <paramref name="discard"/> = true nghĩa là
        /// mục này KHÔNG BAO GIỜ áp được (ô không còn, đã cháy, không phải ô Nature, ô chống cháy, kind lạ):
        /// bên gọi nên xác nhận (ack) để bỏ khỏi hộp thư, nếu không nó nằm mãi trên server và làm đầy hàng chờ.
        /// discard = false: lỗi tạm (chưa sẵn sàng, ô đang có cùng loại, lưu lỗi), giữ lại để thử lần sau.
        /// </summary>
        public bool ApplyInboxObstacle(ObstacleInboxPayload payload, string inboxItemId, out bool discard)
        {
            discard = false;
            if (!runtimeReady || WorldLaunch.IsVisit || payload == null || string.IsNullOrWhiteSpace(inboxItemId))
                return false;

            string obstacleId = string.IsNullOrWhiteSpace(payload.obstacleId) ? inboxItemId : payload.obstacleId;
            if (appliedInboxObstacleIds.Contains(obstacleId))
            {
                discard = blockedInboxObstacleIds.Contains(obstacleId);
                return !discard;
            }

            if (!Enum.TryParse(payload.kind, true, out DisasterKind kind) || !Enum.IsDefined(typeof(DisasterKind), kind))
            {
                Debug.LogWarning($"[LumiWorld Inbox] Obstacle {inboxItemId} có kind không hỗ trợ: '{payload.kind}'. Bỏ mục này.");
                discard = true;
                return false;
            }

            var target = new HexCoordinates(payload.q, payload.r);
            if (worldGenerator == null || !worldGenerator.MapTiles.TryGetValue(target, out GameObject tile) || tile == null)
            {
                Debug.LogWarning($"[LumiWorld Inbox] Không tìm thấy ô ({payload.q}, {payload.r}) cho obstacle {inboxItemId}. Bỏ mục này.");
                discard = true;
                return false;
            }

            var tileState = TileDisasterState.Ensure(tile);
            bool alreadyHasKind = tileState != null &&
                (kind == DisasterKind.Obstacle ? tileState.hasObstacle : tileState.Has(kind));
            if (tileState != null && tileState.isBurned)
            {
                // Ô đã cháy thành tro: không còn gì để tác động. Giữ lại thì mục này nằm mãi trên server.
                Debug.LogWarning($"[LumiWorld Inbox] Ô ({payload.q}, {payload.r}) đã cháy; bỏ obstacle {inboxItemId}.");
                discard = true;
                return false;
            }
            if (tileState == null || alreadyHasKind)
            {
                Debug.LogWarning($"[LumiWorld Inbox] Ô ({payload.q}, {payload.r}) đang có cùng loại tác động; giữ obstacle {inboxItemId} trên server để thử lại sau.");
                return false;
            }

            // Chỉ tốn Guardian/khiên khi thiên tai thật sự xảy ra được ở ô đó (Legend Ward chặn trước, không tốn gì)
            if (CanSpawnDisaster(kind, target, out _) &&
                !(HybridAuraResolver.TryGetActive(out var ward) && ward.TryBlockDisasterAtHex(kind, target, out _)))
            {
                string targetIslandId = IslandIdAt(target);
                string kindName = DisasterCatalog.DisplayName(kind);

                // 1) Guardian đang thức trên đảo của ô đích: chặn một thẻ rồi ngủ 3 giờ
                var guardians = LumiWorld.Guardians.IslandGuardianManager.Instance;
                if (guardians != null && guardians.TryInterceptVisitorSabotage(targetIslandId, kindName))
                    return MarkInboxBlocked(obstacleId, out discard);

                // 2) Khiên đang bật trên đảo của ô đích
                if (LumiWorld.Shields.DisasterShieldState.TryConsumeActiveShield(targetIslandId, kindName))
                    return MarkInboxBlocked(obstacleId, out discard);

                // 3) Khiên dự trữ: hỏi chủ đảo, từng thẻ một
                var shieldUi = LumiWorld.Shields.DisasterShieldUI.Instance;
                if (shieldDecisions.TryGetValue(obstacleId, out bool useReserve))
                {
                    if (useReserve && LumiWorld.Shields.DisasterShieldState.TryConsumeReserveShield(targetIslandId, kindName))
                        return MarkInboxBlocked(obstacleId, out discard);
                }
                else if (LumiWorld.Shields.DisasterShieldState.ReserveShields > 0 && shieldUi != null)
                {
                    if (askingShield.Add(obstacleId))
                        shieldUi.ShowPassiveBlockPrompt(kindName, use =>
                        {
                            if (this == null) return;
                            askingShield.Remove(obstacleId);
                            shieldDecisions[obstacleId] = use;
                            ApplyInboxObstacle(payload, inboxItemId);
                        });
                    return false;
                }
            }

            DisasterInstance instance = SpawnDisaster(kind, target);
            if (instance == null)
            {
                // Ô không phải ô Nature (đã thành nhà, sông, đất trống) hoặc Forest Fire gặp ô chống cháy (đảo Wet, nhà).
                Debug.LogWarning($"[LumiWorld Inbox] Ô ({payload.q}, {payload.r}) không nhận được {kind} (không phải ô Nature hoặc ô chống cháy); bỏ obstacle {inboxItemId}.");
                discard = true;
                return false;
            }

            double duration = payload.durationSeconds > 0
                ? payload.durationSeconds
                : balance.ResolveDuration(kind);
            instance.totalSeconds = duration;
            instance.remainingSeconds = duration;
            instance.isFromVisitor = true;
            lastTick[instance.instanceId] = clock.NowSeconds;

            appliedInboxObstacleIds.Add(obstacleId);
            WorldSaveSystem world = WorldSaveSystem.Instance;
            if (world != null && world.SaveNow())
            {
                Debug.Log($"[LumiWorld Inbox] Đã áp dụng obstacle {obstacleId} ({kind}) tại {target} trong {duration:0.#} giây và lưu world.");
                return true;
            }

            appliedInboxObstacleIds.Remove(obstacleId);
            EndDisaster(instance);
            Debug.LogWarning($"[LumiWorld Inbox] Không lưu được obstacle {obstacleId}; đã hoàn tác để inbox được thử lại.");
            return false;
        }

        // "ForestFire_0007" -> 7
        private static int ParseCounter(string instanceId)
        {
            int cut = instanceId != null ? instanceId.LastIndexOf('_') : -1;
            return cut >= 0 && int.TryParse(instanceId.Substring(cut + 1), out int value) ? value : 0;
        }

        private int CountActiveTimedDisasters()
        {
            int count = 0;
            for (int i = 0; i < activeList.Count; i++)
            {
                var inst = activeList[i];
                if (inst == null) continue;
                if (inst.kind == DisasterKind.Obstacle && IsIslandStaticObstacleInstance(inst.instanceId))
                    continue;
                count++;
            }
            return count;
        }

        /// <summary>Gắn TileDisasterState lên mọi ô hiện có để hệ thống khác truy vấn được ngay.</summary>
        private void EnsureTileDisasterStates()
        {
            if (worldGenerator == null || worldGenerator.MapTiles == null) return;
            foreach (var pair in worldGenerator.MapTiles)
            {
                if (pair.Value == null) continue;
                var state = TileDisasterState.Ensure(pair.Value);
                if (state == null) continue;

                // Ghi toạ độ ô vào state: SpreadDisaster/ApplyRain cần biết ô nằm ở đâu
                // để xử lý theo vị trí (mưa dập lửa tại ô, hàng đợi chờ bén lửa).
                state.coordinates = pair.Key;

                if (state.affinity == BiomeAffinity.None)
                    state.affinity = ResolveAffinity(pair.Value);

                // Chuẩn bị sẵn component particle cho mỗi ô (chưa bật hiệu ứng gì).
                var fx = TileDisasterParticles.Ensure(pair.Value);
                if (fx != null)
                {
                    fx.Configure(balance != null ? balance.smokeParticlePrefab : null,
                                 balance != null ? balance.fireParticlePrefab : null,
                                 balance != null ? balance.cycloneParticlePrefab : null,
                                 balance != null ? balance.cycloneRainParticlePrefab : null,
                                 balance != null ? balance.cycloneLightningParticlePrefab : null);
                    tileParticles[pair.Key] = fx;
                }
            }
        }

        private IDisasterClock ResolveClock()
        {
            if (clockSource is IDisasterClock provider) return provider;
            if (clockSource != null)
            {
                var property = clockSource.GetType().GetProperty("NowSeconds");
                if (property != null) return new ReflectionClock(clockSource);
            }
            return new SystemDisasterClock();
        }

        // ------------------------------------------------------------------
        // Sinh thiên tai
        // ------------------------------------------------------------------

        private void ScheduleNextSpawn()
        {
            if (balance == null)
            {
                // Không có balance thì không thể biết nhịp. Đẩy lịch ra vô cực để TickSpawn
                // KHÔNG hiểu nhầm nextSpawnAt = 0 là "đã tới hạn" mà spawn ngay frame đầu.
                nextSpawnAt = double.MaxValue;
                return;
            }
            float minMinutes = Mathf.Max(0f, balance.minSpawnIntervalMinutes);
            float maxMinutes = Mathf.Max(minMinutes, balance.maxSpawnIntervalMinutes);
            double seconds = Mathf.Lerp(minMinutes, maxMinutes, (float)rng.NextDouble()) * 60.0;
            // World Boss (Umbral Leviathan) aura: +20% disaster frequency on islands with Storm / Cyclone / Rain
            // Lịch chung nhanh hơn 20%, TickSpawn bỏ bớt loại khác nên chỉ Storm / Cyclone / Rain thật sự tăng.
            scheduledBossRate = LumiWorld.Events.WorldBoss.WorldBossState.GetDisasterFrequencyMultiplier();
            nextSpawnAt = clock.NowSeconds + seconds / scheduledBossRate;
        }

        private float scheduledBossRate = 1f;

        private void TickSpawn(double now)
        {
            if (!balance.enableAutoSpawn) return;
            if (!EconomyHUD.IsPlayerOnMainScreen) return;
            if (now < nextSpawnAt) return;

            // Đã có đàn thú hoang đang hoạt động -> không spawn thiên tai mới
            if (WildPackIncidentManager.HasActiveIncident)
            {
                ScheduleNextSpawn();
                return;
            }

            bool island3Unlocked = IsEmberDuneUnlocked();
            if (!balance.TryPickRandomKind(BiomeAffinity.None, rng, island3Unlocked, out DisasterKind kind))
            {
                ScheduleNextSpawn();
                return;
            }

            float bossRate = scheduledBossRate;
            ScheduleNextSpawn();
            if (bossRate > 1f && !LumiWorld.Events.WorldBoss.WorldBossState.IsBossAmplifiedDisaster(kind) &&
                rng.NextDouble() >= 1.0 / bossRate) return;

            if (CountActiveTimedDisasters() >= Mathf.Max(0, balance.maxConcurrentDisasters)) return;

            if (kind == DisasterKind.Heatwave || kind == DisasterKind.VolcanicEruption)
            {
                if (TryPickEmberDuneSpawnTile(kind, out HexCoordinates desertOrigin))
                    SpawnDisaster(kind, desertOrigin);
                return;
            }
            if (IsFrostDisasterKind(kind))
            {
                if (TryPickFrostveilSpawnTile(kind, out HexCoordinates frostOrigin))
                    SpawnDisaster(kind, frostOrigin);
                return;
            }
            if (IsSolumbraDisasterKind(kind))
            {
                if (TryPickSolumbraSpawnTile(kind, out HexCoordinates solOrigin))
                    SpawnDisaster(kind, solOrigin);
                return;
            }
            if (kind == DisasterKind.RainSquall || kind == DisasterKind.Drought)
            {
                if (TryPickStarterWeatherSpawnTile(kind, out HexCoordinates starterOrigin, allowBareFallback: false))
                    SpawnDisaster(kind, starterOrigin);
                return;
            }
            if (IsWetWeatherKind(kind))
            {
                if (TryPickWetWeatherSpawnTile(kind, out HexCoordinates wetOrigin, allowBareFallback: false))
                    SpawnDisaster(kind, wetOrigin);
                return;
            }

            // CHÁY RỪNG bắt buộc phải sinh trên ô Lush (đất tươi tốt) của đảo Starter — giống hệt TestSpawn.
            bool requireLush = kind == DisasterKind.ForestFire;

            if (TryPickSpawnTile(out HexCoordinates origin, out BiomeAffinity affinity, requireLushForFire: requireLush))
            {
                // Chọn loại theo môi trường của ô ĐÃ CHỌN THẬT, nếu không thì
                // rule restrictToBiomes (hạn hán/cháy) có thể bị áp lên môi trường không hợp lệ.
                if (requireLush || !BiomeRestrictsKind(kind, affinity))
                {
                    SpawnDisaster(kind, origin);
                }
                else
                {
                    if (balance.TryPickRandomKind(affinity, rng, island3Unlocked, out DisasterKind fallbackKind) &&
                        fallbackKind != DisasterKind.Heatwave && fallbackKind != DisasterKind.VolcanicEruption &&
                        !IsFrostDisasterKind(fallbackKind))
                        SpawnDisaster(fallbackKind, origin);
                }
            }
        }

        /// <summary>Loại thiên tai này có bị rule giới hạn môi trường và ô đích có nằm ngoài vùng cho phép không?</summary>
        private bool BiomeRestrictsKind(DisasterKind kind, BiomeAffinity affinity)
        {
            return balance != null && !balance.AffectsBiome(kind, affinity);
        }

        /// <summary>Chọn một ô đất liền đang trống làm điểm phát sinh.</summary>
        private bool TryPickSpawnTile(out HexCoordinates origin, out BiomeAffinity affinity)
        {
            return TryPickSpawnTile(out origin, out affinity, requireLushForFire: false);
        }

        /// <summary>
        /// Chọn điểm phát sinh. Với CHÁY RỪNG, chỉ chọn ô LUSH (đất tươi tốt có môi trường)
        /// vì đất thô Arid không có gì để cháy.
        /// </summary>
        private bool TryPickSpawnTile(out HexCoordinates origin, out BiomeAffinity affinity, bool requireLushForFire)
        {
            origin = default;
            affinity = BiomeAffinity.None;

            if (worldGenerator == null || worldGenerator.MapTiles == null || worldGenerator.MapTiles.Count == 0)
                return false;

            // Gom ô hợp lệ rồi bốc ngẫu nhiên (phân bố đều, không thiên vị ô đầu).
            // Thiên tai CHỈ áp dụng cho các ô Biome (loại trừ Building, sông/nước và đất trống chưa đặt Biome).
            var candidates = new List<KeyValuePair<HexCoordinates, GameObject>>();
            foreach (var pair in worldGenerator.MapTiles)
            {
                if (pair.Value == null) continue;
                if (OnEmberDune(pair.Key) || OnFrostveil(pair.Key) || OnSolumbra(pair.Key)) continue;
                if (!IsBiomeTile(pair.Key, pair.Value)) continue;

                var state = pair.Value.GetComponent<TileDisasterState>();
                // Đã có thiên tai, đã là vật cản, hoặc đã bị cháy thì bỏ qua để tránh chồng đè.
                if (state != null && (state.hasObstacle || state.HasAnyDisaster || state.isBurned)) continue;

                // CHÁY RỪNG: chỉ nhận ô CHẮC CHẮN Lush.
                if (requireLushForFire && (state == null || !state.IsLushTile)) continue;

                // Đảo Wet không có cháy rừng.
                if (requireLushForFire && IsFireProofTile(pair.Key, pair.Value)) continue;

                // ĐIỀU KIỆN SINH THÁI: Chỉ kích hoạt Cháy rừng khi cụm cây KHÔNG tiếp giáp ô Nước
                if (requireLushForFire && ClusterTouchesWater(pair.Key)) continue;

                candidates.Add(pair);
            }

            if (candidates.Count == 0) return false;

            var pick = candidates[rng.Next(candidates.Count)];
            origin = pick.Key;
            affinity = ResolveAffinity(pick.Value);
            return true;
        }

        /// <summary>
        /// Kiểm tra xem cụm cây (các ô Lush liền nhau CÙNG môi trường với ô này) có tiếp giáp ô Nước nào không.
        /// Cháy rừng chỉ có thể bùng phát khi cụm cây KHÔNG tiếp giáp ô Nước.
        /// Trước đây loang qua MỌI ô Lush bất kể môi trường: chỉ cần một ô sông trên đảo là cả đảo
        /// (Leafwood, Bloomfield, Windheath nối liền nhau) thành chống cháy, nên cháy rừng không bao giờ xảy ra.
        /// </summary>
        public bool ClusterTouchesWater(HexCoordinates startHex)
        {
            if (worldGenerator == null || worldGenerator.MapTiles == null) return false;
            BiomeAffinity clusterAffinity = worldGenerator.MapTiles.TryGetValue(startHex, out var startObj) && startObj != null
                ? ResolveAffinity(startObj)
                : BiomeAffinity.None;

            var visited = new HashSet<HexCoordinates>();
            var queue = new Queue<HexCoordinates>();
            queue.Enqueue(startHex);
            visited.Add(startHex);

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();

                for (int dir = 0; dir < 6; dir++)
                {
                    HexCoordinates neighborCoord = current.GetNeighbor(dir);

                    if (worldGenerator.MapTiles.TryGetValue(neighborCoord, out var neighborObj) && neighborObj != null)
                    {
                        if (IsWaterTile(neighborObj))
                        {
                            return true; // Cụm cây tiếp giáp với ô Nước!
                        }

                        // Nếu là ô cùng cụm môi trường cây xanh (Lush) và chưa duyệt qua thì mở rộng tìm kiếm
                        if (!visited.Contains(neighborCoord))
                        {
                            var neighborState = neighborObj.GetComponent<TileDisasterState>();
                            if (neighborState != null && neighborState.IsLushTile &&
                                (clusterAffinity == BiomeAffinity.None || ResolveAffinity(neighborObj) == clusterAffinity))
                            {
                                visited.Add(neighborCoord);
                                queue.Enqueue(neighborCoord);
                            }
                        }
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Cháy rừng CHỈ xuất hiện ở đảo Starter; mọi đảo khác (Wet, Ember Dune, Frost...) đều chống cháy rừng.
        /// </summary>
        public static bool IsFireFreeIslandTile(HexCoordinates hex)
        {
            var islands = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
            if (islands == null) return false;
            string region = islands.IslandAt(hex);
            return !string.IsNullOrEmpty(region) && !string.Equals(region, "starter", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Ô không bao giờ bị cháy rừng: ô của đảo Wet, hoặc ô có công trình (Building, Granary Post,
        /// Breeding Tower, làng...). Lửa không sinh ở đó, không lan vào (ô thành tường chắn) và không đốt ô đó.
        /// </summary>
        public static bool IsFireProofTile(HexCoordinates hex, GameObject tileObj)
        {
            return IsFireFreeIslandTile(hex) || HasBuilding(tileObj);
        }

        /// <summary>Ô đang có công trình hoặc công trình đang xây.</summary>
        public static bool HasBuilding(GameObject tileObj)
        {
            if (tileObj == null) return false;
            if (tileObj.GetComponentInChildren<SettlementTile>(true) != null) return true;
            if (tileObj.GetComponentInChildren<BuildingUnderConstructionVisual>(true) != null) return true;
            foreach (PlacedCard placed in tileObj.GetComponentsInChildren<PlacedCard>(true))
            {
                if (placed == null) continue;
                if (placed.CardType == CardType.Building) return true;
                if (placed.cardData != null && (placed.cardData.cardType == CardType.Building || placed.cardData.IsSettlementCard()))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Chỉ trả về true nếu ô thuộc một Biome thực sự (đã đặt thẻ Terrain/Habitat) và KHÔNG phải Building hay sông suối.
        /// </summary>
        public static bool IsBiomeTile(HexCoordinates hex, GameObject tileObj)
        {
            if (tileObj == null || HasBuilding(tileObj)) return false;
            if (tileObj.GetComponentInChildren<RiverTileSegment>(true) != null) return false;

            foreach (PlacedCard placed in tileObj.GetComponentsInChildren<PlacedCard>(true))
            {
                if (placed == null || placed.cardData == null) continue;
                if (placed.CardType == CardType.Terrain && !placed.cardData.isRiverCard && !placed.cardData.IsSettlementCard())
                    return true;
            }

            Transform tr = tileObj.transform;
            for (int i = 0; i < tr.childCount; i++)
            {
                Transform child = tr.GetChild(i);
                if (child != null && child.name.StartsWith("Habitat_", StringComparison.Ordinal))
                    return true;
            }

            if (HabitatRuntimeManager.TryGetActive(out var hm) && hm.Habitats != null)
            {
                for (int i = 0; i < hm.Habitats.Count; i++)
                {
                    var hab = hm.Habitats[i];
                    if (hab != null && hab.ContainsHex(hex)) return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Kiểm tra ô có phải ô Nước (River, Water, Lilywater, Streamstone...) hay không.
        /// </summary>
        public bool IsWaterTile(GameObject tileObj) => WaterReason(tileObj) != null;

        /// <summary>Lý do ô bị coi là nước (null = không phải nước). Dùng chung cho IsWaterTile và log chẩn đoán.</summary>
        public static string WaterReason(GameObject tileObj)
        {
            if (tileObj == null) return null;
            if (tileObj.GetComponentInChildren<RiverTileSegment>() != null) return "có RiverTileSegment (thẻ River)";

            string name = tileObj.name;
            foreach (string word in new[] { "water", "river", "ocean", "lake" })
                if (name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0) return $"tên ô chứa '{word}'";

            var state = tileObj.GetComponent<TileDisasterState>();
            if (state != null && (state.affinity == BiomeAffinity.Lilywater ||
                                  state.affinity == BiomeAffinity.Streamstone ||
                                  state.affinity == BiomeAffinity.Reedmarsh))
                return $"biome {state.affinity}";

            foreach (var pc in tileObj.GetComponentsInChildren<PlacedCard>())
            {
                string cName = pc != null && pc.cardData != null ? pc.cardData.cardName : null;
                if (string.IsNullOrEmpty(cName)) continue;
                foreach (string word in new[] { "water", "river", "lake", "stream" })
                    if (cName.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)
                        return $"thẻ '{cName}' trên ô (tên chứa '{word}')";
            }
            return null;
        }


        /// <summary>Suy ra môi trường của ô từ state, HabitatRuntimeManager, thẻ Terrain đặt trên ô, tên tile hoặc terrainTypeIndex (chỉ đảo Starter).</summary>
        public static BiomeAffinity ResolveAffinity(GameObject tileObj)
        {
            if (tileObj == null || HasBuilding(tileObj)) return BiomeAffinity.None;

            var state = tileObj.GetComponent<TileDisasterState>();
            if (state != null && state.affinity != BiomeAffinity.None) return state.affinity;

            var info = tileObj.GetComponent<HexTileInfo>();
            HexCoordinates hex = info != null ? info.coordinates : (state != null ? state.coordinates : default);
            if ((info != null || state != null) && HabitatRuntimeManager.TryGetActive(out var activeHabMgr))
            {
                var habitat = activeHabMgr.FindHabitatByHex(hex);
                if (habitat != null && habitat.affinity != BiomeAffinity.None)
                    return habitat.affinity;
            }

            foreach (PlacedCard placed in tileObj.GetComponentsInChildren<PlacedCard>(true))
            {
                if (placed == null || placed.cardData == null || placed.CardType != CardType.Terrain) continue;
                if (HabitatRuntimeManager.TryGetActive(out var hm) && hm.Catalog != null &&
                    hm.Catalog.TryGetHabitat(placed.CardID, out var def) && def != null && def.affinity != BiomeAffinity.None)
                {
                    return def.affinity;
                }
                BiomeAffinity fromCardId = ParseAffinityFromToken(placed.CardID);
                if (fromCardId != BiomeAffinity.None) return fromCardId;
            }

            BiomeAffinity fromName = ParseAffinityFromToken(tileObj.name);
            if (fromName != BiomeAffinity.None) return fromName;

            if (info != null)
            {
                var islands = Islands.IslandRuntimeManager.Instance;
                bool isStarterTile = islands == null || islands.IslandAt(info.coordinates) == "starter";
                if (isStarterTile && IsBiomeTile(info.coordinates, tileObj))
                {
                    switch (info.terrainTypeIndex)
                    {
                        case 0: return BiomeAffinity.Bloomfield;
                        case 1: return BiomeAffinity.Leafwood;
                        case 2: return BiomeAffinity.Windheath;
                    }
                }
            }
            return BiomeAffinity.None;
        }

        private static BiomeAffinity ParseAffinityFromToken(string token)
        {
            if (string.IsNullOrEmpty(token)) return BiomeAffinity.None;
            if (token.IndexOf("Bloomfield", StringComparison.OrdinalIgnoreCase) >= 0) return BiomeAffinity.Bloomfield;
            if (token.IndexOf("Leafwood", StringComparison.OrdinalIgnoreCase) >= 0 ||
                token.IndexOf("Forest", StringComparison.OrdinalIgnoreCase) >= 0) return BiomeAffinity.Leafwood;
            if (token.IndexOf("Windheath", StringComparison.OrdinalIgnoreCase) >= 0) return BiomeAffinity.Windheath;
            if (token.IndexOf("Reedmarsh", StringComparison.OrdinalIgnoreCase) >= 0) return BiomeAffinity.Reedmarsh;
            if (token.IndexOf("Lilywater", StringComparison.OrdinalIgnoreCase) >= 0) return BiomeAffinity.Lilywater;
            if (token.IndexOf("Streamstone", StringComparison.OrdinalIgnoreCase) >= 0) return BiomeAffinity.Streamstone;
            if (token.IndexOf("Rainleaf", StringComparison.OrdinalIgnoreCase) >= 0) return BiomeAffinity.Rainleaf;
            if (token.IndexOf("Sundunes", StringComparison.OrdinalIgnoreCase) >= 0) return BiomeAffinity.Sundunes;
            if (token.IndexOf("Savannah", StringComparison.OrdinalIgnoreCase) >= 0) return BiomeAffinity.Savannah;
            if (token.IndexOf("Oasis", StringComparison.OrdinalIgnoreCase) >= 0) return BiomeAffinity.Oasis;
            if (token.IndexOf("Ember", StringComparison.OrdinalIgnoreCase) >= 0 &&
                token.IndexOf("EmberDune", StringComparison.OrdinalIgnoreCase) < 0 &&
                token.IndexOf("Ember Dune", StringComparison.OrdinalIgnoreCase) < 0) return BiomeAffinity.Ember;
            return BiomeAffinity.None;
        }

        /// <summary>Sinh thiên tai. Gọi từ auto spawn hoặc từ test hotkey / ContextMenu.</summary>
        private const string ReclamationPrefix = "Reclamation_";

        public void SeedReclamationObstacle(HexCoordinates hex, HexCoordinates clusterCenter)
        {
            var islands = Islands.IslandRuntimeManager.Instance;
            if (islands != null && string.Equals(islands.IslandAt(hex), FrostIslandId, StringComparison.OrdinalIgnoreCase))
            {
                SeedFrostIceOnClusterExpansion(hex, clusterCenter);
                return;
            }
            if (WorldLaunch.IsVisit || clock == null || balance == null ||
                GetReclamationPrefab(hex) == null || hex.DistanceTo(clusterCenter) != 2 ||
                worldGenerator == null || !worldGenerator.MapTiles.TryGetValue(hex, out var tile)) return;
            var state = TileDisasterState.Ensure(tile);
            state.coordinates = hex;
            if (state.hasObstacle || state.HasAnyDisaster) return;
            if (((hex.Q - clusterCenter.Q) + 2 * (hex.R - clusterCenter.R)) % 3 != 0)
            {
                if ((hex.Q - clusterCenter.Q) % 2 != 0)
                {
                    state.aridity = 1f;
                    if (tile.TryGetComponent<HexTileInfo>(out var dryInfo)) dryInfo.hasLushEnvironment = false;
                    state.RefreshVisual();
                }
                return;
            }
            if (tile.TryGetComponent<HexTileInfo>(out var obsInfo)) obsInfo.hasLushEnvironment = false;
            var instance = new DisasterInstance
            {
                instanceId = $"{ReclamationPrefix}{hex.Q}_{hex.R}",
                kind = DisasterKind.Obstacle,
                origin = hex,
                startedAtUnscaledTime = Time.unscaledTime,
                totalSeconds = float.MaxValue,
                remainingSeconds = float.MaxValue
            };
            disasters[instance.instanceId] = instance;
            activeList.Add(instance);
            ApplyToTile(instance, tile);
            state.Mark(instance.kind, instance.instanceId);
        }

        private static GameObject GetReclamationPrefab(HexCoordinates hex)
        {
            var islands = Islands.IslandRuntimeManager.Instance;
            var palette = islands?.Catalog.Find(islands.IslandAt(hex))?.reclamationObstacles;
            if (palette == null || palette.Length == 0) return null;
            uint hash = unchecked((uint)(hex.Q * 73856093 ^ hex.R * 19349663));
            return palette[hash % (uint)palette.Length];
        }

        /// <summary>Ô này có nhận được loại thiên tai này không. Chỉ kiểm tra, không tác dụng phụ (chưa xét Legend Ward).</summary>
        private bool CanSpawnDisaster(DisasterKind kind, HexCoordinates origin, out GameObject originTile)
        {
            originTile = null;
            if (balance == null) return false;
            if (worldGenerator == null ||
                !worldGenerator.MapTiles.TryGetValue(origin, out originTile) || originTile == null)
            {
                return false;
            }
            if (kind == DisasterKind.Sandstorm)
            {
                if (!CanCoverWithSand(origin, originTile)) return false;
            }
            else if (kind == DisasterKind.Heatwave || kind == DisasterKind.VolcanicEruption)
            {
                if (!OnEmberDune(origin) || HasBuilding(originTile)) return false;
                if (kind == DisasterKind.VolcanicEruption && IsDesertVolcanoCenter(origin)) return false;
                var existingState = originTile.GetComponent<TileDisasterState>();
                if (existingState != null && (existingState.Has(kind) || existingState.hasObstacle || existingState.isBurned))
                    return false;
            }
            else if (IsFrostDisasterKind(kind))
            {
                if (!CanCoverFrostTile(kind, origin, originTile)) return false;
            }
            else if (IsSolumbraDisasterKind(kind))
            {
                if (!CanCoverSolumbraTile(kind, origin, originTile, checkLegendWard: false)) return false;
            }
            else if (kind == DisasterKind.RainSquall || kind == DisasterKind.Drought)
            {
                if (!CanCoverStarterWeatherTile(kind, origin, originTile, checkLegendWard: false)) return false;
            }
            else if (IsWetWeatherKind(kind))
            {
                if (!CanCoverWetWeatherTile(kind, origin, originTile, checkLegendWard: false)) return false;
            }
            else if (!IsBiomeTile(origin, originTile)) return false;
            if (kind == DisasterKind.ForestFire && (IsFireProofTile(origin, originTile) || OnFrostveil(origin) || OnSolumbra(origin))) return false;
            return kind != DisasterKind.BarrenLand || !(OnEmberDune(origin) || OnFrostveil(origin) || OnSolumbra(origin));
        }

        public DisasterInstance SpawnDisaster(DisasterKind kind, HexCoordinates origin)
        {
            if (!CanSpawnDisaster(kind, origin, out var originTile)) return null;

            if (HybridAuraResolver.TryGetActive(out var auraResolver) &&
                auraResolver.TryBlockDisasterAtHex(kind, origin, out ActiveHybridEffectViewModel blocker))
            {
                Debug.Log($"<color=#45D9C8>✦ [LumiWorld Legend Ward] {blocker.DisplayName} blocked {kind} at {origin}!</color>", originTile);
                LegendBlockedDisaster?.Invoke(blocker, kind, origin);
                LegendSummonAuraVfx.TryPlayReactiveBlockPulse(blocker, originTile.transform.position);
                return null;
            }

            var instance = new DisasterInstance
            {
                instanceId = kind + "_" + (++instanceCounter).ToString("D4"),
                kind = kind,
                origin = origin,
                // Chốt môi trường NGAY LÚC SINH (xem chú thích ở SpreadDisaster).
                // Với cháy rừng, đây là biome duy nhất được phép lan sang.
                originAffinity = ResolveAffinity(originTile),
                totalSeconds = balance.ResolveDuration(kind),
                startedAtUnscaledTime = Time.unscaledTime
            };
            instance.remainingSeconds = instance.totalSeconds;

            disasters[instance.instanceId] = instance;
            activeList.Add(instance);
            nextSpreadAt[instance.instanceId] = clock.NowSeconds + balance.ResolveSpreadInterval(kind);
            spreadFrontier[instance.instanceId] = new List<HexCoordinates> { origin };

            ApplyToTile(instance, originTile);
            if (kind == DisasterKind.Sandstorm)
            {
                lastTick[instance.instanceId] = clock.NowSeconds;
                CoverWithSand(instance);
            }
            else if (kind == DisasterKind.Heatwave)
            {
                lastTick[instance.instanceId] = clock.NowSeconds;
                CoverWithHeatwave(instance);
            }
            else if (kind == DisasterKind.VolcanicEruption)
            {
                lastTick[instance.instanceId] = clock.NowSeconds;
                CoverWithVolcanicEruption(instance);
            }
            else if (kind == DisasterKind.FrostGale || kind == DisasterKind.Blizzard)
            {
                lastTick[instance.instanceId] = clock.NowSeconds;
                CoverFrostCluster(instance);
                RebuildFrostChillAura();
            }
            else if (kind == DisasterKind.Hailstorm)
            {
                lastTick[instance.instanceId] = clock.NowSeconds;
                CoverWithHailstorm(instance);
                RebuildFrostChillAura();
            }
            else if (IsIsland12ClusterWeatherKind(kind))
            {
                lastTick[instance.instanceId] = clock.NowSeconds;
                CoverStarterOrWetCluster(instance);
            }
            else if (DisasterCatalog.IsSolumbraEclipse(kind))
            {
                lastTick[instance.instanceId] = clock.NowSeconds;
                CoverSolumbraEclipseAllMatchingBiomes(instance);
            }
            else if (kind == DisasterKind.SolarStorm || kind == DisasterKind.UmbralCorruption)
            {
                lastTick[instance.instanceId] = clock.NowSeconds;
                CoverSolumbraLocalCluster(instance);
            }

            // Ô gốc cũng trải qua thời gian khói báo trước như mọi ô lửa lan tới.
            // Chỉ sau FireCreationDelaySeconds mới chuyển thành ô cháy thật trong ResolvePendingFire.
            if (IsForestFire(instance)) EnqueuePendingFire(instance, origin);

            // Tô lại ngay lúc sinh để ô gốc đổi màu tức thì.
            // DestroyTile đã tự RefreshVisual() nên lần này chỉ là bước chốt an toàn.
            TileDisasterState.TryGet(originTile, out var originState);
            originState?.RefreshVisual();

            // CHẨN ĐOÁN: xác nhận chuỗi spawn -> state -> tô màu có chạy hết không.
            // Nếu dòng này in ra mà ô không đổi màu thì lỗi nằm ở khâu RENDERER/SHADER
            // (xem cảnh báo của TileDisasterVisualTint), không phải ở logic thiên tai.
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (debugSpawnDiagnostics && kind == DisasterKind.ForestFire)
            {
                var st = originState;
                var rends = originTile.GetComponentsInChildren<Renderer>(true);
                string shaders = string.Empty;
                int shown = 0;
                foreach (var rr in rends)
                {
                    if (rr == null || rr.sharedMaterial == null) continue;
                    if (shown++ >= 3) break;
                    var sh = rr.sharedMaterial.shader;
                    bool hasBase = rr.sharedMaterial.HasProperty(Shader.PropertyToID("_BaseColor"));
                    bool hasColor = rr.sharedMaterial.HasProperty(Shader.PropertyToID("_Color"));
                    shaders += $"\n      - '{rr.name}' shader={(sh != null ? sh.name : "?")} _BaseColor={hasBase} _Color={hasColor}";
                }

                Debug.Log(
                    $"[LumiWorld Disaster DIAG] Spawn cháy tại {origin} trên ô '{originTile.name}'\n" +
                    $"  • state: isBurned={(st != null && st.isBurned)} " +
                    $"Has(ForestFire)={(st != null && st.Has(DisasterKind.ForestFire))} " +
                    $"aridity={(st != null ? st.aridity : -1f)} IsLush={(st != null && st.IsLushTile)}\n" +
                    $"  • TileDisasterState trên: {(st != null ? st.gameObject.name : "(KHÔNG CÓ)")}\n" +
                    $"  • Renderer tìm được trong cây con: {rends.Length}{shaders}", originTile);
            }
#endif

            // Cháy rừng bùng lên: sau WildPackFleeDelaySeconds giây, đàn thú hoang đang có trên đảo bỏ chạy (không thưởng).
            if (kind == DisasterKind.ForestFire && WildPackIncidentManager.HasActiveIncident && wildPackFleeRoutine == null)
                wildPackFleeRoutine = StartCoroutine(WildPackFleeAfterDelay());

            DisasterStarted?.Invoke(instance);
            DisasterChanged?.Invoke(instance);
            return instance;
        }

        private void ApplyToTile(DisasterInstance instance, GameObject tileObj)
        {
            if (tileObj == null) return;

            var state = TileDisasterState.Ensure(tileObj);
            if (state == null) return;

            if (tileObj.TryGetComponent<HexTileInfo>(out var tileInfo)) state.coordinates = tileInfo.coordinates;
            // Rain/storm disasters naturally moisten the covered tile without recursively invoking Rain card cure logic.
            if (instance.kind == DisasterKind.Cyclone ||
                instance.kind == DisasterKind.RainSquall ||
                instance.kind == DisasterKind.MonsoonTempest)
            {
                state.hasReceivedWater = true;
            }

            if (instance.kind == DisasterKind.Obstacle) state.hasObstacle = true;
            else state.Mark(instance.kind, instance.instanceId);

            if (instance.kind == DisasterKind.BarrenLand) state.aridity = 1f;

            if (instance.kind == DisasterKind.Obstacle) SpawnObstacleVisual(instance, tileObj);

            if (instance.kind == DisasterKind.Cyclone && !ExternalIsland12VfxActive && TryResolveTileHex(tileObj, out var cycloneHex))
            {
                var fx = GetTileParticles(tileObj, cycloneHex);
                if (fx != null)
                {
                    fx.ShowCyclone();
                    TrackParticleTile(instance.instanceId, cycloneHex);
                }
            }

            // Tô màu ô để nhìn thấy hiệu quả bằng mắt (an toàn với asset material).
            state.RefreshVisual();
        }

        private void SpawnObstacleVisual(DisasterInstance instance, GameObject tileObj)
        {
            if (tileObj == null) return;

            GameObject visual;
            GameObject reclamation = GetReclamationPrefab(instance.origin);
            GameObject prefab = reclamation != null ? reclamation : balance != null ? balance.obstaclePrefab : null;
            if (prefab != null)
            {
                visual = Instantiate(prefab, tileObj.transform);
                // Neo vào ĐÚNG tâm ô: nếu prefab có gốc lệch, vật cản sẽ trôi ra ngoài mép hex.
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                if (reclamation != null)
                {
                    var (height, _, _) = HexBiomeClusterConnector.GetTileHeightLevels(tileObj);
                    var position = visual.transform.position;
                    visual.transform.position = new Vector3(position.x, height, position.z);
                }
                if (IsFrostIceInstance(instance.instanceId))
                {
                    visual.name = $"FrostIceVisual_{instance.instanceId}";
                    uint rotHash = unchecked((uint)(instance.origin.Q * 19349663 ^ instance.origin.R * 83492791));
                    visual.transform.rotation = Quaternion.Euler(0f, (rotHash % 6u) * 60f, 0f);
                }
            }
            else
            {
                // Khối tạm để vẫn nhìn thấy vật cản khi chưa gán prefab.
                visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visual.name = "ObstacleDebug";
                visual.transform.SetParent(tileObj.transform, false);
                visual.transform.localPosition = new Vector3(0f, 0.25f, 0f);
                visual.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);

                var renderer = visual.GetComponent<Renderer>();
                if (renderer != null)
                {
                    var material = new Material(Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default"))
                    {
                        color = debugObstacleColor
                    };
                    renderer.material = material;
                }
            }

            // Không để visual chặn raycast đặt thẻ.
            foreach (var collider in visual.GetComponentsInChildren<Collider>()) collider.enabled = false;
            DisasterVisualMarker.Mark(visual);

            spawnedVisuals[instance.instanceId] = visual;
        }

        private void ClearVisuals(DisasterInstance instance)
        {
            if (instance == null) return;
            if (spawnedVisuals.TryGetValue(instance.instanceId, out var visual) && visual != null)
                Destroy(visual);
            spawnedVisuals.Remove(instance.instanceId);
        }

        // ------------------------------------------------------------------
        // Vòng đời: lan + đếm giờ + tắt
        // ------------------------------------------------------------------

        private void TickLifecycle(double now)
        {
            for (int i = activeList.Count - 1; i >= 0; i--)
            {
                var instance = activeList[i];
                float delta = (float)Math.Max(0, now - GetLastTick(instance));
                instance.remainingSeconds -= delta;
                SetLastTick(instance, now);

                float spreadInterval = balance.ResolveSpreadInterval(instance.kind);
                double nextSpread = nextSpreadAt.TryGetValue(instance.instanceId, out var t) ? t : double.MaxValue;
                if (spreadInterval > 0f && now >= nextSpread)
                {
                    nextSpreadAt[instance.instanceId] = now + spreadInterval;
                    SpreadDisaster(instance);
                }

                // Nướng các ô đang chờ bén lửa tới hạn (cháy rừng).
                // Đặt SAU SpreadDisaster để ô vào hàng đợi ở nhịp này được đếm giờ ngay từ nhịp này.
                ResolvePendingFire(instance, now);

                // Cập nhật sinh lực Biome Health (Option B): trừ HP trên ô bị thiên tai và phá hủy khi về 0%.
                TickDisasterHealth(instance, now, delta);

                if (instance.IsExpired) EndDisaster(instance);
            }

            TickHealthyTileRecovery(now);
        }

        private double lastRecoveryTick = double.NaN;

        private void TickHealthyTileRecovery(double now)
        {
            if (double.IsNaN(lastRecoveryTick))
            {
                lastRecoveryTick = now;
                return;
            }
            float dt = (float)Math.Max(0, now - lastRecoveryTick);
            lastRecoveryTick = now;
            if (dt <= 0f) return;

            for (int i = 0; i < TileDisasterState.All.Count; i++)
            {
                var st = TileDisasterState.All[i];
                if (st == null) continue;
                if (st.IsDestroyed)
                {
                    st.health = 0f;
                    continue;
                }
                if (st.HasAnyDisaster || IsTilePendingFire(st.gameObject)) continue;
                if (st.health < 100f)
                    st.health = Mathf.MoveTowards(st.health, 100f, dt * 2.5f);
            }
        }

        private void TickDisasterHealth(DisasterInstance instance, double now, float delta)
        {
            if (instance == null || worldGenerator == null || delta <= 0f) return;

            if (instance.kind == DisasterKind.ForestFire)
            {
                // Đồng bộ thanh HP theo đúng tiến trình 5s bốc khói chờ bén lửa
                if (pendingFire.TryGetValue(instance.instanceId, out var queue))
                {
                    foreach (var pair in queue)
                    {
                        if (!worldGenerator.MapTiles.TryGetValue(pair.Key, out var tile) || tile == null) continue;
                        var st = tile.GetComponent<TileDisasterState>();
                        if (st == null || st.isBurned) continue;
                        float ratio = Mathf.Clamp01(1f - (float)((now - pair.Value) / FireCreationDelaySeconds));
                        st.health = ratio * 100f;
                    }
                }
                return;
            }

            float drainPerSec;
            float minHealthFloor;
            bool destroysAtZero;
            switch (instance.kind)
            {
                case DisasterKind.VolcanicEruption:
                    drainPerSec = 4.4f; // ~22.7s không dập bằng Mưa Lớn -> phá hủy ô thành miệng hố cháy xém!
                    minHealthFloor = 0f;
                    destroysAtZero = true;
                    break;
                case DisasterKind.Sandstorm:
                    drainPerSec = 3.6f; // ~27.8s không dập bằng Mưa Lớn -> bão cát vùi lấp/phá hủy ô!
                    minHealthFloor = 0f;
                    destroysAtZero = true;
                    break;
                case DisasterKind.RainSquall:
                    drainPerSec = 1.6f; // Mưa giông nhẹ Đảo 1 (Cấp 1): làm chậm sản xuất, sàn HP 25%, KHÔNG phá hủy ô
                    minHealthFloor = 25f;
                    destroysAtZero = false;
                    break;
                case DisasterKind.Drought:
                    drainPerSec = 2.2f; // Hạn hán Đảo 1 (Cấp 2 - Option B): ngưng sản xuất, sàn HP 25%, KHÔNG phá hủy ô
                    minHealthFloor = 25f;
                    destroysAtZero = false;
                    break;
                case DisasterKind.DampMist:
                    drainPerSec = 1.5f; // Sương ẩm Đảo 2 (Cấp 1): làm chậm sản xuất, sàn HP 25%, KHÔNG phá hủy ô
                    minHealthFloor = 25f;
                    destroysAtZero = false;
                    break;
                case DisasterKind.Cyclone:
                    drainPerSec = 2.4f; // Lốc xoáy Đảo 2 (Cấp 2 - Option B): ngưng sản xuất, sàn HP 25%, KHÔNG phá hủy ô
                    minHealthFloor = 25f;
                    destroysAtZero = false;
                    break;
                case DisasterKind.MonsoonTempest:
                    drainPerSec = 3.8f; // Giông bão nhiệt đới Đảo 2 (Cấp 3, ~26s): phá hủy ô về 0% nếu không giải bằng Rainbow Sunbreak
                    minHealthFloor = 0f;
                    destroysAtZero = true;
                    break;
                case DisasterKind.Heatwave:
                    drainPerSec = 2.2f; // Thiên tai nhẹ: giảm HP xuống sàn 25%, dừng sản xuất nhưng KHÔNG phá hủy ô
                    minHealthFloor = 25f;
                    destroysAtZero = false;
                    break;
                case DisasterKind.Hailstorm:
                    drainPerSec = 4.0f; // Mưa đá Đảo 4 (~25s): phá hủy ô về 0% thành Frozen Ruins -> Divine Revival
                    minHealthFloor = 0f;
                    destroysAtZero = true;
                    break;
                case DisasterKind.Blizzard:
                    drainPerSec = 3.2f; // Bão tuyết Đảo 4 (~31s): giảm mạnh HP & có thể phá ô thành Frozen Ruins nếu bỏ mặc
                    minHealthFloor = 0f;
                    destroysAtZero = true;
                    break;
                case DisasterKind.FrostGale:
                    drainPerSec = 2.0f; // Gió rét Đảo 4 (nhẹ): giảm HP xuống sàn 25%, KHÔNG phá hủy ô
                    minHealthFloor = 25f;
                    destroysAtZero = false;
                    break;
                case DisasterKind.SolarEclipse:
                case DisasterKind.LunarEclipse:
                    drainPerSec = 2.1f; // Nhật thực / Nguyệt thực Đảo 5 (Cấp 2): phủ toàn bộ cụm cùng pha, dừng sản xuất, sàn HP 25%, KHÔNG phá hủy ô
                    minHealthFloor = 25f;
                    destroysAtZero = false;
                    break;
                case DisasterKind.SolarStorm:
                case DisasterKind.UmbralCorruption:
                    drainPerSec = 3.9f; // Bão Mặt Trời / Bóng Tối Xâm Thực Đảo 5 (Cấp 3, ~25.6s): phá hủy cụm ô về 0% thành Solumbra Ruins -> Divine Revival Legend
                    minHealthFloor = 0f;
                    destroysAtZero = true;
                    break;
                default:
                    return;
            }

            List<GameObject> toDestroy = null;
            for (int i = 0; i < TileDisasterState.All.Count; i++)
            {
                var st = TileDisasterState.All[i];
                if (st == null || st.IsDestroyed || !st.HasInstance(instance.kind, instance.instanceId)) continue;

                st.health = Mathf.Max(minHealthFloor, st.health - drainPerSec * delta);
                if (destroysAtZero && st.health <= 0.01f)
                {
                    (toDestroy ??= new List<GameObject>()).Add(st.gameObject);
                }
            }

            if (toDestroy != null)
            {
                bool frostDestroy = IsFrostDisasterKind(instance.kind);
                bool solumbraDestroy = IsSolumbraDisasterKind(instance.kind);
                for (int i = 0; i < toDestroy.Count; i++)
                {
                    if (frostDestroy) DestroyTileByFrost(instance, toDestroy[i]);
                    else if (solumbraDestroy) DestroyTileBySolumbra(instance, toDestroy[i]);
                    else DestroyTileFromOptionB(instance, toDestroy[i]);
                }
            }
        }

        /// <summary>
        /// Option B: Khi HP của ô tụt về 0% do Núi lửa phun trào hoặc Sóng nhiệt/Hạn hán kéo dài,
        /// phá hủy/cháy xém ô đó (ẩn props biome giữ lại cho Divine Revival, hoàn thú về tay nếu vượt sức chứa).
        /// </summary>
        private void DestroyTileFromOptionB(DisasterInstance instance, GameObject tileObj)
        {
            if (instance == null || tileObj == null) return;
            WorldSaveSystem.MarkDirty();
            instance.destroyedCount++;

            var shrinkScope = new HashSet<HexCoordinates>();
            if (TryResolveTileHex(tileObj, out var hex) && HabitatRuntimeManager.TryGetActive(out var habitatsBefore))
            {
                var before = habitatsBefore.FindHabitatByHex(hex);
                if (before != null && before.members != null)
                    foreach (var member in before.members) shrinkScope.Add(member.hex);
            }

            ReturnCreaturesOnTile(tileObj);

            var state = TileDisasterState.Ensure(tileObj);
            if (state != null)
            {
                state.isBurned = true;
                state.health = 0f;
                state.aridity = 1f;
                state.RefreshVisual();
            }

            SuppressHabitatOnTile(tileObj);
            HabitatRuntimeManager.NotifyWorldChanged();
            if (HabitatRuntimeManager.TryGetActive(out var habitatsAfter)) habitatsAfter.RefreshNow();

            int excessReturned = CreatureRecall.ReturnExcessCreatures(shrinkScope);
            if (excessReturned > 0)
            {
                string cause = DisasterCatalog.DisplayName(instance.kind);
                HexPlacementPreviewHUD.ShowFeedbackToast(excessReturned == 1
                    ? $"{cause} destroyed a tile, returning 1 creature to your deck."
                    : $"{cause} destroyed a tile, returning {excessReturned} creatures to your deck.");
            }
            DisasterChanged?.Invoke(instance);
        }

        private double GetLastTick(DisasterInstance instance)
        {
            return lastTick.TryGetValue(instance.instanceId, out var t) ? t : clock.NowSeconds;
        }

        private void SetLastTick(DisasterInstance instance, double now)
        {
            lastTick[instance.instanceId] = now;
        }

        private void SpreadDisaster(DisasterInstance instance)
        {
            int maxTiles = balance.ResolveMaxTiles(instance.kind);
            if (worldGenerator == null) return;
            if (!spreadFrontier.TryGetValue(instance.instanceId, out var frontier)) return;

            var nextFrontier = new List<HexCoordinates>();

            EnsureSuppressedSet(instance.instanceId);

            // ĐẾM MỘT LẦN cho cả nhịp lan rồi tự tăng dần.
            //
            // Bản cũ gọi CountTiles() lại NGAY SAU mỗi lần DestroyTile. Nhưng DestroyTile chỉ
            // Mark thêm instanceId vào ô mới, còn ô gốc thì KHÔNG được Mark (ApplyToTile chỉ
            // Mark cho kind khác ForestFire) -> lần đếm đầu tiên trong nhịp này trả về 0,
            // khiến vòng lặp chạy thêm 1 nhịp nữa để đủ "maxTiles" => tổng số ô bị cháy luôn
            // HỤT ĐÚNG 1 so với maxTiles (đặt 10 thì chỉ thấy 9 ô).
            int count = CountTiles(instance.instanceId);

            // Ô ĐANG CHỜ BÉN LỬA cũng chiếm suất trong maxTiles: nếu không cộng vào,
            // mỗi nhịp lan sẽ nhồi thêm ô mới vượt trần trong khi các ô cũ còn trong hàng đợi.
            if (IsForestFire(instance)) count += CountPendingFire(instance.instanceId);

            // Ô GỐC nay cũng được DestroyTile (xem SpawnDisaster) nên nó ĐÃ nằm trong
            // CountTiles và trong CountPendingFire khi vào hàng đợi -> KHÔNG cộng +1 nữa,
            // nếu không trần maxTiles sẽ bị chặn sớm đúng 1 ô.

            if (count >= maxTiles) return;

            foreach (var hex in frontier)
            {
                // Ô đã được Rain dập có thể vẫn còn trong frontier từ nhịp lan trước,
                // dù hàng đợi bén lửa đã bị xóa. Không cho ô đó tiếp tục làm nguồn lan.
                if (IsSuppressed(instance.instanceId, hex)) continue;
                if (count >= maxTiles) break;

                for (int dir = 0; dir < 6; dir++)
                {
                    if (count >= maxTiles) break;

                    HexCoordinates neighbor = hex.GetNeighbor(dir);
                    if (!worldGenerator.MapTiles.TryGetValue(neighbor, out var neighborTile) || neighborTile == null) continue;
                    // Thiên tai chỉ lan sang các ô Biome; không bao giờ lan sang ô Building hay đất trống.
                    if (!IsBiomeTile(neighbor, neighborTile)) continue;

                    var neighborState = neighborTile.GetComponent<TileDisasterState>();
                    if (neighborState != null && neighborState.Has(instance.kind)) continue;
                    // Không lan vào ô đã có vật cản để tránh chồng state.
                    if (neighborState != null && neighborState.hasObstacle) continue;
                    // Ô đã bị MƯA DẬP: tắt lửa vĩnh viễn trong vụ này -> vừa không bén lại,
                    // vừa đóng vai trò "tường chắn" không cho lửa nhảy qua ô này.
                    if (IsSuppressed(instance.instanceId, neighbor)) continue;

                    if (HybridAuraResolver.TryGetActive(out var spreadAura) &&
                        spreadAura.TryBlockDisasterAtHex(instance.kind, neighbor, out ActiveHybridEffectViewModel spreadBlocker))
                    {
                        suppressedTiles[instance.instanceId].Add(neighbor);
                        Debug.Log($"<color=#45D9C8>✦ [LumiWorld Legend Ward] {spreadBlocker.DisplayName} shielded {neighbor} from {instance.kind}!</color>", neighborTile);
                        LegendBlockedDisaster?.Invoke(spreadBlocker, instance.kind, neighbor);
                        LegendSummonAuraVfx.TryPlayReactiveBlockPulse(spreadBlocker, neighborTile.transform.position);
                        continue;
                    }

                    if (instance.kind == DisasterKind.ForestFire)
                    {
                        // 1. CHỈ ô CÓ CÂY CỎ (môi trường sống thật) mới bắt lửa.
                        //    Ô đất trống không có gì để cháy -> chặn ngay, không tốn gì thêm.
                        //    IsLushTile nay đòi bằng chứng khẳng định (Habitat_* / thẻ Terrain),
                        //    nên cả ô Arid đã hứng mưa mà chưa trồng gì cũng không bắt lửa.
                        var neighborStateForFire = neighborState;
                        if (neighborStateForFire == null)
                        {
                            neighborStateForFire = neighborTile.GetComponent<TileDisasterState>();
                            if (neighborStateForFire == null) continue;
                        }
                        if (!neighborStateForFire.IsLushTile) continue;
                        // Đảo Wet không có cháy rừng: lửa không lan sang ô của đảo Wet.
                        if (IsFireProofTile(neighbor, neighborTile)) continue;
                        // Ô có suối (kể cả suối đặt lúc lửa đang cháy) là tường nước, lửa không lan vào.
                        if (IsWaterTile(neighborTile)) continue;

                        // 2. Chỉ lan trong CÙNG MỘT môi trường (Leafwood chỉ cháy sang Leafwood...).
                        //
                        // Môi trường gốc được CHỐT MỘT LẦN ở SpawnDisaster và lưu vào
                        // instance.originAffinity, KHÔNG đọc lại từ ô gốc mỗi nhịp lan.
                        // Lý do: ô gốc bị cháy sẽ mất dấu vết môi trường (props bị ẩn, tên có thể
                        // đổi khi TransformTile) nên suy lại sẽ ra None, và điều kiện
                        // "None != affinity" sẽ CHẶN SẠCH mọi ô kề -> lửa chết yểu ngay nhịp đầu.
                        // Chốt sẵn còn đảm bảo vùng cháy giữ nguyên một biome suốt vụ cháy.
                        BiomeAffinity originAffinity = instance.originAffinity;
                        if (originAffinity == BiomeAffinity.None) continue;
                        if (ResolveAffinity(neighborTile) != originAffinity) continue;
                    }
                    else if (!balance.AffectsBiome(instance.kind, ResolveAffinity(neighborTile)))
                    {
                        continue;
                    }

                    // ApplyToTile đã tự RefreshVisual() ở cuối; DestroyTile cũng vậy.
                    if (instance.kind == DisasterKind.ForestFire)
                    {
                        // CHÁY RỪNG: ô KHÔNG bị phá ngay mà vào HÀNG ĐỢI chờ bén lửa.
                        // Sau creationDelaySeconds (mặc định 5s) nó mới thực sự cháy.
                        // Trong khoảng đó người chơi có thể dập bằng mưa.
                        EnqueuePendingFire(instance, neighbor);
                    }
                    else
                    {
                        // Truyền GameObject của ô kề (neighbor chỉ là toạ độ).
                        ApplyToTile(instance, neighborTile);
                    }

                    // Cập nhật NGAY sau khi phủ xong ô, không đếm lại từ đầu.
                    // Với cháy rừng, ô đang chờ cũng tính vào trần maxTiles.
                    count++;

                    nextFrontier.Add(neighbor);
                }
            }

            frontier.Clear();
            frontier.AddRange(nextFrontier);
            DisasterChanged?.Invoke(instance);
        }

        private static bool IsForestFire(DisasterInstance instance)
        {
            return instance != null && instance.kind == DisasterKind.ForestFire;
        }

        // ------------------------------------------------------------------
        // Hiệu ứng Particle (khói / lửa) cho ô cháy rừng
        // ------------------------------------------------------------------

        /// <summary>
        /// Lấy toạ độ hex của một ô một cách chắc chắn:
        ///  1. Từ TileDisasterState.coordinates (đã ghi sẵn ở EnsureTileDisasterStates),
        ///  2. Nếu chưa có thì lấy từ HexTileInfo.coordinates (do HexWorldGenerator gán).
        /// Trả về false nếu không xác định được (khi đó bỏ qua hiệu ứng particle cho ô này).
        /// </summary>
        private static bool TryResolveTileHex(GameObject tileObj, out HexCoordinates hex)
        {
            hex = default;
            if (tileObj == null) return false;

            var state = tileObj.GetComponent<TileDisasterState>();
            if (state != null && (state.coordinates.Q != 0 || state.coordinates.R != 0))
            {
                hex = state.coordinates;
                return true;
            }

            var info = tileObj.GetComponent<HexTileInfo>();
            if (info != null)
            {
                hex = info.coordinates;
                return true;
            }

            if (state != null)
            {
                hex = state.coordinates;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Lấy component particle của ô, tự gắn nếu thiếu (trường hợp ô sinh sau khi
        /// EnsureTileDisasterStates đã chạy). Đồng thời nạp prefab từ balance nếu chưa có.
        /// </summary>
        private TileDisasterParticles GetTileParticles(GameObject tileObj, HexCoordinates hex)
        {
            if (tileObj == null) return null;

            if (tileParticles.TryGetValue(hex, out var fx) && fx != null) return fx;

            fx = TileDisasterParticles.Ensure(tileObj);
            if (fx != null)
            {
                fx.Configure(balance != null ? balance.smokeParticlePrefab : null,
                             balance != null ? balance.fireParticlePrefab : null,
                             balance != null ? balance.cycloneParticlePrefab : null,
                             balance != null ? balance.cycloneRainParticlePrefab : null,
                                 balance != null ? balance.cycloneLightningParticlePrefab : null);
                tileParticles[hex] = fx;
            }
            return fx;
        }

        /// <summary>Ghi nhận ô có hiệu ứng particle thuộc một instance để dọn khi kết thúc.</summary>
        private void TrackParticleTile(string instanceId, HexCoordinates hex)
        {
            if (string.IsNullOrEmpty(instanceId)) return;
            if (!particleTilesByInstance.TryGetValue(instanceId, out var set))
            {
                set = new HashSet<HexCoordinates>();
                particleTilesByInstance[instanceId] = set;
            }
            set.Add(hex);
        }

        /// <summary>
        /// Bật KHÓI cho ô "sắp cháy" (đang chờ bén lửa). Đúng kịch bản: khói xuất hiện
        /// TRƯỚC khi lửa bùng, báo hiệu cho người chơi kịp dùng mưa.
        /// </summary>
        private void ShowSmokeOnTile(string instanceId, HexCoordinates hex)
        {
            if (worldGenerator == null) return;
            if (!worldGenerator.MapTiles.TryGetValue(hex, out var tile) || tile == null) return;

            var fx = GetTileParticles(tile, hex);
            if (fx == null) return;

            fx.ShowSmokeOnly();
            TrackParticleTile(instanceId, hex);
        }

        /// <summary>Bật KHÓI + LỬA cho ô đã bén lửa thật (đã cháy).</summary>
        private void ShowFireOnTile(string instanceId, GameObject tileObj)
        {
            if (tileObj == null) return;
            if (!TryResolveTileHex(tileObj, out var hex)) return;

            var fx = GetTileParticles(tileObj, hex);
            if (fx == null) return;

            fx.ShowSmokeAndFire();
            TrackParticleTile(instanceId, hex);
        }

        /// <summary>Tắt và hủy hiệu ứng particle của một ô (mưa dập hoặc dọn dẹp).</summary>
        private void ClearParticlesOnTile(HexCoordinates hex)
        {
            if (tileParticles.TryGetValue(hex, out var fx) && fx != null)
                fx.ClearAll();
        }

        /// <summary>Tắt và hủy mọi hiệu ứng particle của một đám cháy (khi kết thúc).</summary>
        private void ClearParticlesForInstance(string instanceId)
        {
            if (particleTilesByInstance.TryGetValue(instanceId, out var set))
            {
                foreach (var hex in set) ClearParticlesOnTile(hex);
                particleTilesByInstance.Remove(instanceId);
            }
        }

        // ------------------------------------------------------------------
        // Ô chờ bén lửa + ô đã bị mưa dập (cháy rừng)
        // ------------------------------------------------------------------

        /// <summary>Số giây một ô nằm trong hàng đợi trước khi thực sự thành ô cháy.</summary>
        private const float FireCreationDelaySeconds = 5f;

        private void EnqueuePendingFire(DisasterInstance instance, HexCoordinates hex)
        {
            if (!pendingFire.TryGetValue(instance.instanceId, out var queue))
            {
                queue = new Dictionary<HexCoordinates, double>();
                pendingFire[instance.instanceId] = queue;
            }
            if (queue.ContainsKey(hex)) return;
            queue[hex] = clock.NowSeconds;

            // Ô "sắp cháy": bật KHÓI ngay (báo hiệu trước), chưa có lửa.
            // Đây là kịch bản cốt lõi: khói xuất hiện TRƯỚC khi lửa bùng.
            ShowSmokeOnTile(instance.instanceId, hex);
        }

        private int CountPendingFire(string instanceId)
        {
            return pendingFire.TryGetValue(instanceId, out var queue) ? queue.Count : 0;
        }

        /// <summary>Trả về true nếu ô đang trong giai đoạn khói báo trước của đám cháy.</summary>
        public bool IsTilePendingFire(GameObject tileObj)
        {
            if (!TryResolveTileHex(tileObj, out var hex)) return false;
            foreach (var queue in pendingFire.Values)
            {
                if (queue.ContainsKey(hex)) return true;
            }
            return false;
        }

        /// <summary>
        /// Biến các ô chờ đã hết hạn thành ô cháy thật (DestroyTile).
        /// Chỉ cháy rừng dùng cơ chế này.
        /// </summary>
        private void ResolvePendingFire(DisasterInstance instance, double now)
        {
            if (!IsForestFire(instance)) return;
            if (!pendingFire.TryGetValue(instance.instanceId, out var queue) || queue.Count == 0) return;
            if (worldGenerator == null) return;

            List<HexCoordinates> matured = null;
            foreach (var pair in queue)
            {
                if (now - pair.Value >= FireCreationDelaySeconds)
                {
                    (matured ??= new List<HexCoordinates>()).Add(pair.Key);
                }
            }
            if (matured == null) return;

            foreach (var hex in matured)
            {
                queue.Remove(hex);

                // Ô có thể đã bị mưa dập trong lúc chờ -> không đốt nữa.
                if (IsSuppressed(instance.instanceId, hex)) continue;
                if (!worldGenerator.MapTiles.TryGetValue(hex, out var tile) || tile == null) continue;

                // Ô thuộc đảo Wet: dập luôn, không đốt.
                if (IsFireProofTile(hex, tile)) { SuppressFireTile(instance.instanceId, hex); continue; }

                DestroyTile(instance, tile);
            }
        }

        private void EnsureSuppressedSet(string instanceId)
        {
            if (!suppressedTiles.ContainsKey(instanceId))
                suppressedTiles[instanceId] = new HashSet<HexCoordinates>();
        }

        private bool IsSuppressed(string instanceId, HexCoordinates hex)
        {
            return suppressedTiles.TryGetValue(instanceId, out var set) && set.Contains(hex);
        }

        /// <summary>
        /// Mưa dập lửa TẠI MỘT Ô: ô thành "đã tắt" — không cháy, không bén lại,
        /// không nhận chờ bén lửa, và là tường chắn không cho lửa nhảy qua.
        /// </summary>
        private void SuppressFireTile(string instanceId, HexCoordinates hex)
        {
            EnsureSuppressedSet(instanceId);
            suppressedTiles[instanceId].Add(hex);

            // Nếu ô đang trong hàng đợi chờ cháy -> rút ra luôn.
            if (pendingFire.TryGetValue(instanceId, out var queue)) queue.Remove(hex);

            // Ô khói đã có thể được đưa vào frontier ở nhịp lan trước đó. Gỡ nó khỏi
            // frontier để nó không thể bén lửa hoặc tiếp tục truyền lửa ở các nhịp sau.
            if (spreadFrontier.TryGetValue(instanceId, out var frontier))
                frontier.RemoveAll(candidate => candidate.Equals(hex));

            // Mưa dập: tắt và hủy hiệu ứng khói/lửa tại ô này.
            ClearParticlesOnTile(hex);

            // Nếu ô đã cháy -> hồi phục cờ trên ô, như bình thường khi cháy bị dập.
            if (worldGenerator != null && worldGenerator.MapTiles.TryGetValue(hex, out var tile) && tile != null)
            {
                if (TileDisasterState.TryGet(tile, out var st) && st != null)
                {
                    if (st.Clear(DisasterKind.ForestFire, instanceId))
                    {
                        st.isBurned = false;
                        st.aridity = 0f;
                        st.RefreshVisual();
                        if (tile.GetComponent<SettlementTile>() != null)
                        {
                            SettlementClusterManager.Instance?.RefreshSettlementAt(hex);
                        }
                        HexBiomeClusterConnector.Instance?.RestoreMissingBridges();
                    }
                }
            }
        }

        /// <summary>Có ô nào của đám cháy này đang chờ bén lửa hoặc đã bị mưa dập không.</summary>
        private bool HasFireTrackedTiles(string instanceId)
        {
            return CountPendingFire(instanceId) > 0 ||
                (suppressedTiles.TryGetValue(instanceId, out var set) && set.Count > 0);
        }

        /// <summary>
        /// Ô cháy rừng này còn "sống" không: đã bị đốt (còn Mark) hoặc đang chờ bén lửa.
        /// Dùng để quyết định đám cháy đã tắt hẳn hay chưa.
        /// </summary>
        private bool FireStillActive(DisasterInstance instance)
        {
            if (!IsForestFire(instance)) return true;
            return CountTiles(instance.instanceId) > 0 || CountPendingFire(instance.instanceId) > 0;
        }

        private int CountTiles(string instanceId)
        {
            int count = 0;
            foreach (var state in TileDisasterState.All)
            {
                if (state == null) continue;
                foreach (var pair in state.ActiveDisasters)
                {
                    if (pair.Value == instanceId) { count++; break; }
                }
            }
            return count;
        }

        /// <summary>Cháy rừng phá hủy ô: mất môi trường + hoàn lại thẻ Thú cho người chơi.</summary>
        private void DestroyTile(DisasterInstance instance, GameObject tileObj)
        {
            if (tileObj == null) return;
            // Ô vừa cháy: dấu trên ô và thẻ thú trả về tay phải vào bản lưu đảo
            WorldSaveSystem.MarkDirty();
            instance.destroyedCount++;

            // Nhớ các ô của biome chứa ô này TRƯỚC khi cháy: ô cháy rời khỏi biome nên biome có thể co lại.
            var shrinkScope = new HashSet<HexCoordinates>();
            if (TryResolveTileHex(tileObj, out var burnedHex) && HabitatRuntimeManager.TryGetActive(out var habitatsBefore))
            {
                var before = habitatsBefore.FindHabitatByHex(burnedHex);
                if (before != null && before.members != null)
                    foreach (var member in before.members) shrinkScope.Add(member.hex);
            }

            ReturnCreaturesOnTile(tileObj);

            var burned = TileDisasterState.Ensure(tileObj);
            if (burned != null)
            {
                // Ô đã cháy là BẤT KHẢ HỒI PHỤC cho tới khi người chơi dùng mưa hạ nhiệt:
                // vẫn ghi Mark để UI/tô màu biết ô nằm trong sự kiện cháy.
                burned.isBurned = true; // ô cháy không khai thác/môi trường nữa cho tới khi hồi phục
                burned.health = 0f;
                burned.Mark(DisasterKind.ForestFire, instance.instanceId);
                burned.aridity = 1f;

                // QUAN TRỌNG: tô màu SAU khi đã set xong isBurned/Mark/aridity.
                // Bản cũ gọi RefreshVisual() bên trong ApplyToTile ngay trước khi DestroyTile,
                // nên ô vừa bắt lửa vẫn giữ màu "chưa cháy" tới tận nhịp lan kế tiếp
                // (spreadIntervalSeconds = 4s) => nhìn như cháy rừng không đổi màu ô.
                burned.RefreshVisual();

                // Ô đã bén lửa thật: bật KHÓI + LỬA (khói đã bật từ lúc chờ, lửa mới xuất hiện).
                ShowFireOnTile(instance.instanceId, tileObj);
            }

            // Ẩn môi trường (props hệ sinh thái) của ô bị cháy.
            SuppressHabitatOnTile(tileObj);

            // Tính lại biome không còn ô cháy, rồi trả bớt thú nếu biome còn lại vượt sức chứa.
            HabitatRuntimeManager.NotifyWorldChanged();
            if (HabitatRuntimeManager.TryGetActive(out var habitatsAfter)) habitatsAfter.RefreshNow();
            int excessReturned = CreatureRecall.ReturnExcessCreatures(shrinkScope);
            if (excessReturned > 0)
                HexPlacementPreviewHUD.ShowFeedbackToast(excessReturned == 1
                    ? "Fire shrank the biome, so 1 creature returned to your deck."
                    : $"Fire shrank the biome, so {excessReturned} creatures returned to your deck.");
        }

        private void ReturnCreaturesOnTile(GameObject tileObj)
        {
            if (tileObj == null) return;
            var cards = tileObj.GetComponentsInChildren<PlacedCard>(true);
            foreach (var card in cards)
            {
                if (card == null || card.cardData == null) continue;
                if (card.CardType != CardType.Creature) continue;

                // Hoàn thẻ Thú về tay người chơi. Bỏ thú khỏi bản lưu đảo ngay trong frame này
                // (Destroy chỉ xóa object sau khi world đã ghi), để không vừa trên đảo vừa trên tay.
                WorldSaveSystem.ForgetPlacement(card);
                if (CardDeskController.Instance != null)
                    CardDeskController.Instance.AddRewardCard(card.cardData);
                // Tách khỏi ô và tắt ngay: Destroy chỉ xoá vào cuối frame, mà biome được tính lại ngay sau đây.
                card.transform.SetParent(null, true);
                card.gameObject.SetActive(false);
                Destroy(card.gameObject);
            }
        }

        /// <summary>
        /// Ẩn sạch thực vật/cầu nối trên ô vừa cháy (không xóa đất lục giác gốc).
        ///
        /// VÌ SAO PHẢI QUÉT THEO VỊ TRÍ, KHÔNG PHẢI THEO CÂY CON:
        ///  Cây cỏ của ô nằm trong container "Habitat_*" (con của ô), nhưng props viền nối
        ///  "ConnectorProp_*" lại do HexBiomeClusterConnector sinh ra dưới
        ///  "BiomeConnectionsContainer" (một GameObject riêng của connector, KHÔNG nằm trong ô).
        ///  Bản cũ chỉ duyệt con trực tiếp của ô nên KHÔNG BAO GIỜ thấy được ConnectorProp_*,
        ///  khiến trên ô cháy đen vẫn còn hoa cỏ mọc ở mép.
        ///
        /// Cách đúng: gom các prop Ở GẦN TÂM Ô theo khoảng cách trên mặt phẳng XZ. Bán kính dùng
        /// inner-radius của hex (1.0f) để không vơ sang prop của ô kề (tâm 2 ô cách nhau 2.0f).
        /// </summary>
        private const float HabitatSuppressRadius = 1.0f;

        private void SuppressHabitatOnTile(GameObject tileObj)
        {
            if (tileObj == null) return;

            Vector3 center = tileObj.transform.position;
            float radiusSqr = HabitatSuppressRadius * HabitatSuppressRadius;

            // 1. Container habitat nằm ngay trong ô (cây trồng từ thẻ Terrain).
            var own = tileObj.transform;
            for (int i = 0; i < own.childCount; i++)
            {
                Transform child = own.GetChild(i);
                if (child != null && child.name.StartsWith("Habitat_", StringComparison.Ordinal))
                    child.gameObject.SetActive(false);
            }

            // 2. Props/cầu nối nằm ngoài ô ("BiomeConnectionsContainer") -> lọc theo khoảng cách.
            //    Bắt luôn trường hợp connector chưa kịp tạo container (đang ở dưới transform của nó).
            var connector = HexBiomeClusterConnector.Instance;
            if (connector == null) return;

            bool isSettlementTile = tileObj.GetComponent<SettlementTile>() != null;
            TileDisasterState tileState = tileObj.GetComponent<TileDisasterState>();
            if (!isSettlementTile && tileState != null)
                connector.RemoveConnectionsForHex(tileState.coordinates);

            Transform container = connector.ConnectionsContainer;
            if (container == null) return;

            var props = container.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < props.Length; i++)
            {
                Transform prop = props[i];
                if (prop == null || prop == container) continue;
                // Không tắt nhầm SeamBridge/CornerFiller của các cạnh lân cận không cháy
                if (prop.name.StartsWith("SeamBridge_", StringComparison.Ordinal) ||
                    prop.name.StartsWith("CornerFiller_", StringComparison.Ordinal) ||
                    prop.name.StartsWith("EdgeBridge_", StringComparison.Ordinal))
                {
                    continue;
                }

                Vector3 delta = prop.position - center;
                float sqr = delta.x * delta.x + delta.z * delta.z;
                if (sqr > radiusSqr) continue;

                prop.gameObject.SetActive(false);
            }
        }

        private void EndDisaster(DisasterInstance instance)
        {
            // Dọn state trên ô thuộc thiên tai này. Duyệt qua TẤT CẢ ô đang có component
            // (kể cả ô không nằm trong danh sách active) để không bỏ sót ô đã bị ẩn.
            foreach (var state in TileDisasterState.All)
            {
                if (state == null) continue;

                // CHỈ dọn ô nào ĐANG giữ ĐÚNG instance này. Trước đây gỡ theo kind nên khi có 2
                // đám cháy song song, đám nào kết thúc trước cũng reset isBurned của tất cả ô
                // trên bản đồ — kể cả ô vẫn đang cháy do instance còn lại.
                if (!state.Clear(instance.kind, instance.instanceId))
                {
                    // Ô không liên quan tới instance này -> bỏ qua, KHÔNG chạm cờ của nó.
                    continue;
                }

                if (instance.kind == DisasterKind.Obstacle) state.hasObstacle = false;

                // SỬA ĐỔI: Khi đám cháy rừng kết thúc:
                // Nếu ô đã bị thiêu rụi (isBurned == true) mà chưa được dập bằng Mưa,
                // ô đó SẼ GIỮ NGUYÊN trạng thái isBurned = true vĩnh viễn (tro tàn),
                // cây cối bị ẩn/xóa sạch và chuyển sang màu đen tro tàn cho tới khi người chơi dùng thẻ Mưa!
                if (instance.kind == DisasterKind.ForestFire)
                {
                    if (state.isBurned)
                    {
                        // Giữ nguyên isBurned = true!
                        state.aridity = 1f;
                        SuppressHabitatOnTile(state.gameObject);
                    }
                }

                // BarrenLand: dọn aridity KHÔNG phụ thuộc rainApplied. Trước đây nếu thiên tai
                // tự hết hạn mà chưa hứng mưa nào thì aridity kẹt ở 1 -> ô khô vĩnh viễn.
                // Việc cứu bằng mưa đã được xử lý ngay trong ApplyRain (EndDisaster ngay khi đủ liều).
                if (instance.kind == DisasterKind.BarrenLand) state.aridity = 0f;

                state.RefreshVisual();
            }

            ClearVisuals(instance);
            ClearParticlesForInstance(instance.instanceId);

            disasters.Remove(instance.instanceId);
            activeList.Remove(instance);
            nextSpreadAt.Remove(instance.instanceId);
            spreadFrontier.Remove(instance.instanceId);
            lastTick.Remove(instance.instanceId);
            pendingFire.Remove(instance.instanceId);
            suppressedTiles.Remove(instance.instanceId);

            OnFrostIceInstanceEnded(instance);
            if (IsFrostDisasterKind(instance.kind)) RebuildFrostChillAura();
            DisasterEnded?.Invoke(instance);
        }

        // ------------------------------------------------------------------
        // Mưa: dập thiên tai + đếm mật độ -> bão
        // ------------------------------------------------------------------

        /// <summary>
        /// Người chơi dùng thẻ mưa lên thiên tai đang phủ ô.
        /// Trả về true nếu mưa được chấp nhận (đủ cường độ), false nếu bị từ chối.
        /// </summary>
        public bool ApplyRain(GameObject tileObj, DisasterRainStrength strength)
        {
            if (tileObj == null) return false;

            var state = tileObj.GetComponent<TileDisasterState>();
            if (state == null) return false;

            if (IsFrostIceBlock(state) || HasActiveFrostDisaster(state)) return false;
            if (HasActiveSunbreakCurableDisaster(state) &&
                !state.isBurned &&
                !state.Has(DisasterKind.ForestFire) &&
                !state.Has(DisasterKind.Drought) &&
                !state.IsArid)
            {
                return false;
            }

            if (IsReclamation(state))
            {
                // Vật cản cát bình thường phải dọn bằng Wind Sweep; riêng ô bị KẸT (vừa cháy vừa có vật cản)
                // cho phép Mưa Lớn (Heavy) dọn sạch cả vật cản lẫn tro cháy để tuyệt đối không bị khóa cứng.
                if (!state.isBurned || strength < DisasterRainStrength.Heavy) return false;
                if (state.ActiveDisasters.TryGetValue(DisasterKind.Obstacle, out var obsId) &&
                    disasters.TryGetValue(obsId, out var obsInst))
                {
                    EndDisaster(obsInst);
                }
                state.hasObstacle = false;
            }
            bool anyAccepted = false;

            // Ô đang bốc khói có thể chưa được Mark(ForestFire) cho tới khi hết thời gian chuẩn bị.
            // Vẫn cho phép thẻ mưa nhắm vào ô này để hủy hàng đợi bén lửa.
            if (TryResolveTileHex(tileObj, out var targetHex))
            {
                foreach (var pair in pendingFire)
                {
                    if (!pair.Value.ContainsKey(targetHex) ||
                        !disasters.TryGetValue(pair.Key, out var fireInstance) ||
                        !IsForestFire(fireInstance) ||
                        !balance.CanBeCuredByRain(DisasterKind.ForestFire) ||
                        !KindAcceptsRain(DisasterKind.ForestFire, strength))
                    {
                        continue;
                    }

                    fireInstance.rainApplied++;
                    SuppressFireTile(pair.Key, targetHex);
                    anyAccepted = true;

                    if (!FireStillActive(fireInstance))
                        EndDisaster(fireInstance);
                    else
                        DisasterChanged?.Invoke(fireInstance);
                    break;
                }
            }

            bool activeFireCannotBeCured = false;
            if (state.ActiveDisasters.TryGetValue(DisasterKind.ForestFire, out var activeFireId) &&
                disasters.TryGetValue(activeFireId, out var activeFire) &&
                !balance.CanBeCuredByRain(DisasterKind.ForestFire))
            {
                activeFireCannotBeCured = true;
            }

            // Rain có thể phục hồi tro tàn sau khi đám cháy đã kết thúc, dù rule không cho dập lửa khi đang chạy.
            if (state.isBurned && !activeFireCannotBeCured)
            {
                state.isBurned = false;
                state.health = 100f;
                state.aridity = 0f;
                state.hasReceivedWater = true;

                // Tắt hiệu ứng khói/lửa còn sót trên ô tro tàn.
                ClearParticlesOnTile(state.coordinates);

                // Dọn sạch hoàn toàn các container cây cối đã chết/cháy dở trên ô
                var own = tileObj.transform;
                for (int i = own.childCount - 1; i >= 0; i--)
                {
                    Transform child = own.GetChild(i);
                    if (child != null && (child.name.StartsWith("Habitat_", StringComparison.Ordinal) ||
                                          child.name.StartsWith("PlacedCard_", StringComparison.Ordinal)))
                    {
                        // Bỏ thẻ khỏi bản lưu đảo ngay (Destroy chỉ xóa object sau khi world đã ghi frame này),
                        // để mở lại game không hiện thẻ ma trên ô vừa hồi phục
                        foreach (var placed in child.GetComponentsInChildren<PlacedCard>(true))
                            WorldSaveSystem.ForgetPlacement(placed);
                        Destroy(child.gameObject);
                    }
                }

                var tileInfo = tileObj.GetComponent<HexTileInfo>();
                if (tileInfo != null && tileObj.GetComponent<SettlementTile>() == null)
                {
                    tileInfo.isOccupied = false;
                }

                if (tileObj.GetComponent<SettlementTile>() != null)
                {
                    SettlementClusterManager.Instance?.RefreshSettlementAt(state.coordinates);
                }
                HexBiomeClusterConnector.Instance?.RestoreMissingBridges();

                // Ô tro tàn đã hồi phục và thẻ trên ô đã bị dọn: ghi lại đảo
                WorldSaveSystem.MarkDirty();
                state.RefreshVisual();
                anyAccepted = true;
            }

            // 1. Khô cằn: BẮT BUỘC mưa lớn mới thấm.
            if (state.IsArid && balance.CanBeCuredByRain(DisasterKind.BarrenLand))
            {
                if (strength == DisasterRainStrength.Heavy)
                {
                    state.aridity = 0f;
                    state.hasReceivedWater = true;
                    anyAccepted = true;

                    // Cải tạo xong thì phải KẾT THÚC luôn instance BarrenLand, không chỉ gỡ mark
                    // trên ô. Trước đây chỉ Clear(BarrenLand) nên instance vẫn nằm trong
                    // disasters/activeList tới hết duration: vẫn chiếm slot maxConcurrentDisasters,
                    // vẫn tick lan, và khi hết hạn lại tô màu khô trở lại trên ô đã cải tạo.
                    if (state.ActiveDisasters.TryGetValue(DisasterKind.BarrenLand, out var barrenId) &&
                        disasters.TryGetValue(barrenId, out var barrenInstance))
                    {
                        barrenInstance.rainApplied++;
                        EndDisaster(barrenInstance);
                    }
                    else
                    {
                        // Ô khô không còn instance (thiên tai đã tự tắt trước đó) -> chỉ cần gỡ mark.
                        state.Clear(DisasterKind.BarrenLand);
                    }
                }
                else
                {
                    // Mưa nhỏ không thấm -> từ chối rõ ràng để UI báo "cần mưa lớn".
                    return false;
                }
            }

            // 2. Các thiên tai khác đang phủ: mưa đủ cường độ thì giảm / dập.
            //    Lưu ý: KHÔNG nhảy HP ngay về 100% khi dập xong — máu Biome sẽ hồi từ từ qua TickHealthyTileRecovery.
            bool hadActiveDisasters = state.ActiveDisasters.Count > 0;
            bool blockedByInsufficientRain = false;
            var kinds = new List<DisasterKind>(state.ActiveDisasters.Keys);
            foreach (var kind in kinds)
            {
                if (!state.ActiveDisasters.TryGetValue(kind, out var instanceId)) continue;
                if (!disasters.TryGetValue(instanceId, out var instance)) continue;
                if (!balance.CanBeCuredByRain(kind)) continue;
                if (!KindAcceptsRain(kind, strength))
                {
                    blockedByInsufficientRain = true;
                    continue;
                }

                instance.rainApplied++;
                anyAccepted = true;

                // CHÁY RỪNG: đủ 1 thẻ mưa là TẮT LỬA TẠI Ô NÀY ngay lập tức (không chờ gom
                // đủ rainToCure):
                //   - Rút ô khỏi hàng đợi chờ bén lửa (nếu đang chờ).
                //   - Hạ isBurned + gỡ Mark trên ô nếu đã cháy.
                //   - Ghi ô vào danh sách "đã dập" để KHÔNG bén lại và không cho lửa nhảy qua.
                //
                // Các ô ĐANG CHÁY KHÁC của cùng đám cháy vẫn tiếp tục cháy và lan bình thường
                // — mưa chỉ cứu được đúng vùng được tưới. Khi MỌI ô đã tắt thì đám cháy kết thúc.
                if (kind == DisasterKind.ForestFire)
                {
                    SuppressFireTile(instanceId, state.coordinates);

                    // Chỉ kết thúc khi KHÔNG còn ô cháy VÀ không còn ô nào đang chờ bén lửa.
                    // Nếu chỉ đếm ô đã cháy, một đám cháy đang có ô trong hàng đợi sẽ bị
                    // kết thúc oan, và hàng đợi treo lại (ô không bao giờ cháy).
                    if (!FireStillActive(instance))
                        EndDisaster(instance);
                    else
                        DisasterChanged?.Invoke(instance);

                    continue;
                }

                if (instance.rainApplied >= balance.ResolveRainToCure(kind))
                {
                    EndDisaster(instance);
                }
                else
                {
                    state.RefreshVisual();
                    DisasterChanged?.Invoke(instance);
                }
            }

            if (!anyAccepted && !blockedByInsufficientRain && !hadActiveDisasters && strength == DisasterRainStrength.Light)
                anyAccepted = true;
            if (anyAccepted)
            {
                state.hasReceivedWater = true;
                if (!WorldLaunch.IsVisit && TryResolveTileHex(tileObj, out var appliedHex))
                    RainAppliedOnTile?.Invoke(appliedHex, strength);
            }

            state.RefreshVisual();
            return anyAccepted;
        }

        private static bool KindAcceptsRain(DisasterKind kind, DisasterRainStrength strength)
        {
            return (int)strength >= DisasterCatalog.RequiredRainStrength(kind);
        }

        /// <summary>Áp mưa lên TOÀN BỘ ô trong bán kính (dùng cho mưa lớn nhiều ô để chữa bão/hạn).</summary>
        public int ApplyRainArea(HexCoordinates center, int radius, DisasterRainStrength strength)
        {
            int cured = 0;
            for (int q = -radius; q <= radius; q++)
            {
                int rMin = Mathf.Max(-radius, -q - radius);
                int rMax = Mathf.Min(radius, -q + radius);
                for (int r = rMin; r <= rMax; r++)
                {
                    HexCoordinates hex = new HexCoordinates(center.Q + q, center.R + r);
                    if (worldGenerator == null) continue;
                    if (!worldGenerator.MapTiles.TryGetValue(hex, out var tile) || tile == null) continue;
                    if (ApplyRain(tile, strength)) cured++;
                }
            }
            return cured;
        }

        private void RecordRainForCyclone()
        {
            rainTimestamps.Add(clock.NowSeconds);
        }

        /// <summary>Đếm một thẻ Rain đã được dùng thành công, dù thẻ chữa disaster hay cải tạo ô đất.</summary>
        public void RegisterRainCardUse()
        {
            var islands = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
            if (islands != null && !string.IsNullOrEmpty(islands.ActiveIslandId))
                lastRainIslandId = islands.ActiveIslandId;
            RecordRainForCyclone();
        }

        /// <summary>Đếm một thẻ Rain tại tọa độ cụ thể để thiên tai quá tải mưa (RainSquall / Cyclone) sinh đúng đảo.</summary>
        public void RegisterRainCardUse(HexCoordinates originHex)
        {
            var islands = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance;
            string region = islands != null ? islands.IslandAt(originHex) : null;
            if (!string.IsNullOrEmpty(region))
                lastRainIslandId = region;
            RecordRainForCyclone();
        }

        /// <summary>Thông báo một ô vừa nhận thẻ Mưa không qua nhánh ApplyRain (ví dụ cải tạo đất / tưới trực tiếp).</summary>
        public void NotifyRainTileImpact(HexCoordinates hex, DisasterRainStrength strength)
        {
            if (WorldLaunch.IsVisit) return;
            RainAppliedOnTile?.Invoke(hex, strength);
        }

        private void TickRainWindow(double now)
        {
            if (balance == null) return;
            double window = balance.cycloneRainWindowSeconds;
            rainTimestamps.RemoveAll(t => now - t > window);

            if (!balance.spawnCycloneOnRainOverdose) return;
            var cycloneRule = balance.GetRule(DisasterKind.Cyclone);
            var squallRule = balance.GetRule(DisasterKind.RainSquall);
            bool cycloneEnabled = cycloneRule != null && cycloneRule.enabled;
            bool squallEnabled = squallRule != null && squallRule.enabled;
            if (!cycloneEnabled && !squallEnabled) return;
            if (!rainTriggeredCyclonePending && rainTimestamps.Count >= balance.cycloneRainThreshold)
            {
                rainTimestamps.Clear();
                rainTriggeredCyclonePending = true;
            }
            if (!rainTriggeredCyclonePending) return;
            if (!EconomyHUD.IsPlayerOnMainScreen) return;
            if (WildPackIncidentManager.HasActiveIncident) return;
            if (CountActiveTimedDisasters() >= Mathf.Max(0, balance.maxConcurrentDisasters)) return;

            bool preferWet = string.Equals(lastRainIslandId, WetIslandId, StringComparison.OrdinalIgnoreCase) && IsWetIslandUnlocked();
            DisasterInstance spawned = null;
            if (preferWet && cycloneEnabled && TryPickWetWeatherSpawnTile(DisasterKind.Cyclone, out HexCoordinates wetOrigin, allowBareFallback: false))
            {
                spawned = SpawnDisaster(DisasterKind.Cyclone, wetOrigin);
            }
            else if (squallEnabled && TryPickStarterWeatherSpawnTile(DisasterKind.RainSquall, out HexCoordinates starterOrigin, allowBareFallback: false))
            {
                spawned = SpawnDisaster(DisasterKind.RainSquall, starterOrigin);
            }
            else if (cycloneEnabled && TryPickWetWeatherSpawnTile(DisasterKind.Cyclone, out HexCoordinates fallbackWetOrigin, allowBareFallback: false))
            {
                spawned = SpawnDisaster(DisasterKind.Cyclone, fallbackWetOrigin);
            }

            if (spawned != null)
            {
                rainTriggeredCyclonePending = false;
                Debug.Log($"<color=#5AB8FF>[LumiWorld Disaster] Mật độ mưa vượt ngưỡng — sinh {DisasterCatalog.DisplayName(spawned.kind)}!</color>");
            }
        }

        // ------------------------------------------------------------------
        // API cho hệ thống khác
        // ------------------------------------------------------------------

        /// <summary>Hệ số tốc độ khai thác của một ô (0 = dừng). Trả 1 nếu không có thiên tai.</summary>
        public float GetHarvestMultiplier(GameObject tileObj)
        {
            if (balance == null || tileObj == null) return 1f;
            var state = tileObj.GetComponent<TileDisasterState>();
            return state != null ? state.HarvestSpeedMultiplier(balance) : 1f;
        }

        /// <summary>Tên (tiếng Anh, hiện cho người chơi) của thứ làm chậm hoặc dừng khai thác nhiều nhất trên ô; null nếu không có.</summary>
        public string DescribeHarvestCause(GameObject tileObj)
        {
            if (balance == null || tileObj == null) return null;
            var state = tileObj.GetComponent<TileDisasterState>();
            if (state == null) return null;
            if (state.isFrozenRuins) return "Frozen Ruins";
            if (state.isBurned) return "Destroyed tile";
            if (state.hasObstacle) return DisasterCatalog.DisplayName(DisasterKind.Obstacle);

            string cause = null;
            float worst = 1f;
            foreach (var kind in state.ActiveDisasters.Keys)
            {
                float value = balance.ResolveHarvestMultiplier(kind);
                if (value >= worst) continue;
                worst = value;
                cause = DisasterCatalog.DisplayName(kind);
            }
            if (state.IsArid && balance.ResolveHarvestMultiplier(DisasterKind.BarrenLand) < worst)
            {
                worst = balance.ResolveHarvestMultiplier(DisasterKind.BarrenLand);
                cause = DisasterCatalog.DisplayName(DisasterKind.BarrenLand);
            }
            if (state.IsChilled && Mathf.Clamp01(balance.frostChillHarvestMultiplier) < worst) cause = "Ice chill";
            return cause;
        }

        /// <summary>Ô có bị chặn khai thác/đặt thẻ không.</summary>
        public bool IsTileBlocked(GameObject tileObj)
        {
            if (balance == null || tileObj == null) return false;
            var state = tileObj.GetComponent<TileDisasterState>();
            return state != null && state.BlocksHarvest(balance);
        }

        public bool TryGetInstance(string instanceId, out DisasterInstance instance)
        {
            return disasters.TryGetValue(instanceId, out instance);
        }

        /// <summary>Danh sách ô đang bị một thiên tai phủ (cho UI highlight).</summary>
        /// <remarks>Đây là API tiện lợi, mỗi lần gọi tạo List mới. Vòng Update của UI gọi mỗi frame
        /// nên dùng bản FillAffectedTiles (đổ vào list có sẵn) để không sinh rác GC.</remarks>
        public List<GameObject> GetAffectedTiles(DisasterInstance instance)
        {
            var result = new List<GameObject>();
            FillAffectedTiles(instance, result);
            return result;
        }

        public struct BiomeHealthSummary
        {
            public float AverageHealth;
            public float MinHealth;
            public bool HasActiveDisaster;
            public DisasterKind DominantDisaster;
            public int AffectedTileCount;
            public int TotalTileCount;
            public float RemainingSeconds;
            public float TotalSeconds;
            public float ProductionMultiplier;
            public string ActionHint;
        }

        /// <summary>
        /// Tổng hợp Biome Health (0-100%) và trạng thái thiên tai đang tác động lên 1 cụm Biome (mọi đảo).
        /// </summary>
        public BiomeHealthSummary GetHabitatHealthSummary(HabitatState habitat)
        {
            var summary = new BiomeHealthSummary
            {
                AverageHealth = 100f,
                MinHealth = 100f,
                ProductionMultiplier = 1f,
                ActionHint = string.Empty
            };
            if (habitat == null || habitat.members == null || habitat.members.Count == 0 || worldGenerator == null)
                return summary;

            float sumHealth = 0f;
            float minHealth = 100f;
            float minProdMult = 1f;
            int validTiles = 0;
            int affectedTiles = 0;
            int chilledTiles = 0;
            bool foundDisaster = false;
            DisasterKind bestKind = DisasterKind.Obstacle;
            DisasterInstance bestInstance = null;

            for (int i = 0; i < habitat.members.Count; i++)
            {
                var member = habitat.members[i];
                if (member == null || !worldGenerator.MapTiles.TryGetValue(member.hex, out var tile) || tile == null)
                    continue;

                validTiles++;
                var st = tile.GetComponent<TileDisasterState>();
                float h = st != null ? (st.isBurned ? 0f : Mathf.Clamp(st.health, 0f, 100f)) : 100f;
                sumHealth += h;
                if (h < minHealth) minHealth = h;

                bool tileAffected = false;
                if (st != null)
                {
                    if (st.IsChilled) chilledTiles++;
                    if (balance != null)
                        minProdMult = Mathf.Min(minProdMult, st.HarvestSpeedMultiplier(balance));

                    foreach (var pair in st.ActiveDisasters)
                    {
                        tileAffected = true;
                        if (!foundDisaster || pair.Key == DisasterKind.ForestFire ||
                            pair.Key == DisasterKind.VolcanicEruption ||
                            pair.Key == DisasterKind.MonsoonTempest ||
                            pair.Key == DisasterKind.Hailstorm ||
                            (int)pair.Key < (int)bestKind)
                        {
                            foundDisaster = true;
                            bestKind = pair.Key;
                            if (disasters.TryGetValue(pair.Value, out var inst)) bestInstance = inst;
                        }
                    }
                }

                if (!tileAffected && IsTilePendingFire(tile))
                {
                    tileAffected = true;
                    foundDisaster = true;
                    bestKind = DisasterKind.ForestFire;
                    foreach (var inst in activeList)
                    {
                        if (inst != null && inst.kind == DisasterKind.ForestFire) { bestInstance = inst; break; }
                    }
                }

                if (tileAffected) affectedTiles++;
            }

            if (validTiles == 0) return summary;

            summary.TotalTileCount = validTiles;
            summary.AffectedTileCount = affectedTiles;
            summary.AverageHealth = sumHealth / validTiles;
            summary.MinHealth = minHealth;
            summary.HasActiveDisaster = foundDisaster;
            summary.DominantDisaster = bestKind;
            summary.ProductionMultiplier = minProdMult;
            if (bestInstance != null && bestInstance.totalSeconds > 0 && bestInstance.totalSeconds < 1e6)
            {
                summary.RemainingSeconds = Mathf.Max(0f, (float)bestInstance.remainingSeconds);
                summary.TotalSeconds = (float)bestInstance.totalSeconds;
            }

            if (foundDisaster)
            {
                switch (bestKind)
                {
                    case DisasterKind.ForestFire:
                        summary.ActionHint = "Extinguish with Rain or Divine Revival!";
                        break;
                    case DisasterKind.VolcanicEruption:
                        summary.ActionHint = "Stop with Pouring Rain before HP hits 0%!";
                        break;
                    case DisasterKind.Sandstorm:
                        summary.ActionHint = "Stop with Pouring Rain before HP hits 0%!";
                        break;
                    case DisasterKind.Heatwave:
                        summary.ActionHint = "Cool down with Pouring Rain (Wet Island)";
                        break;
                    case DisasterKind.RainSquall:
                        summary.ActionHint = $"Clear with Rainbow Sunbreak or wait {Mathf.CeilToInt(summary.RemainingSeconds)}s";
                        break;
                    case DisasterKind.Drought:
                        summary.ActionHint = "Cool with Rain to resume production!";
                        break;
                    case DisasterKind.DampMist:
                        summary.ActionHint = "Clear mist with Rainbow Sunbreak!";
                        break;
                    case DisasterKind.Cyclone:
                        summary.ActionHint = "Dispel storm with Rainbow Sunbreak!";
                        break;
                    case DisasterKind.MonsoonTempest:
                        summary.ActionHint = "Stop with Rainbow Sunbreak before HP hits 0%!";
                        break;
                    case DisasterKind.Hailstorm:
                        summary.ActionHint = "Stop with Thermal Warmth before HP hits 0%!";
                        break;
                    case DisasterKind.Blizzard:
                        summary.ActionHint = "Break blizzard with Thermal Warmth!";
                        break;
                    case DisasterKind.FrostGale:
                        summary.ActionHint = "Warm biome with Thermal Warmth";
                        break;
                    case DisasterKind.SolarEclipse:
                        summary.ActionHint = "Dispel Solar Eclipse & shift phase with Solumbra Shift!";
                        break;
                    case DisasterKind.LunarEclipse:
                        summary.ActionHint = "Dispel Lunar Eclipse & shift phase with Solumbra Shift!";
                        break;
                    case DisasterKind.SolarStorm:
                        summary.ActionHint = "Stop Solar Storm with Solumbra Shift before HP hits 0%!";
                        break;
                    case DisasterKind.UmbralCorruption:
                        summary.ActionHint = "Cleanse Umbral Corruption with Solumbra Shift before HP hits 0%!";
                        break;
                    default:
                        summary.ActionHint = "Clear disaster to resume production";
                        break;
                }
            }
            else if (chilledTiles > 0)
            {
                summary.ActionHint = "Chilled by nearby ice — warm with Thermal Warmth!";
            }
            return summary;
        }

        private bool IsSingleTileRevivable(GameObject tile)
        {
            if (tile == null) return false;
            var state = tile.GetComponent<TileDisasterState>();
            if (IsTilePendingFire(tile)) return true;
            if (state == null) return false;
            return state.IsDamaged ||
                state.Has(DisasterKind.ForestFire) ||
                state.Has(DisasterKind.VolcanicEruption) ||
                state.Has(DisasterKind.Sandstorm) ||
                state.Has(DisasterKind.Heatwave) ||
                state.Has(DisasterKind.FrostGale) ||
                state.Has(DisasterKind.Blizzard) ||
                state.Has(DisasterKind.Hailstorm) ||
                state.Has(DisasterKind.RainSquall) ||
                state.Has(DisasterKind.DampMist) ||
                state.Has(DisasterKind.Cyclone) ||
                state.Has(DisasterKind.MonsoonTempest) ||
                state.Has(DisasterKind.Drought) ||
                state.Has(DisasterKind.BarrenLand) ||
                state.Has(DisasterKind.SolarEclipse) ||
                state.Has(DisasterKind.LunarEclipse) ||
                state.Has(DisasterKind.SolarStorm) ||
                state.Has(DisasterKind.UmbralCorruption);
        }

        /// <summary>Kiểm tra thẻ Divine Revival (Legend) có thể hồi nguyên cả cụm Biome (hoặc ô đơn lẻ) đang bị phá hủy/tổn hại không (áp dụng mọi đảo).</summary>
        public bool CanReviveTile(HexCoordinates hex, GameObject tile, out string reason)
        {
            reason = "Use Divine Revival on a destroyed, burned, or damaged biome.";
            if (!runtimeReady || WorldLaunch.IsVisit || SaveSync.SavesSuspended ||
                WorldSaveSystem.Instance?.SavesBlocked == true || tile == null ||
                worldGenerator == null || !worldGenerator.MapTiles.TryGetValue(hex, out var target) || target != tile)
            {
                return false;
            }

            var cluster = new List<(HexCoordinates hex, GameObject tile)>();
            CollectBiomeRevivalCluster(hex, tile, cluster);
            bool revivable = false;
            for (int i = 0; i < cluster.Count; i++)
            {
                if (IsSingleTileRevivable(cluster[i].tile))
                {
                    revivable = true;
                    break;
                }
            }

            if (!revivable) return false;
            reason = string.Empty;
            return true;
        }

        /// <summary>
        /// Thẻ Divine Revival (bậc Legend): hoàn nguyên TOÀN BỘ cụm Biome liên thông (hoặc ô đơn lẻ nếu không thuộc biome)
        /// trở lại 100% sinh lực trên cả 5 đảo kèm hiệu ứng ánh sáng thần thánh phủ trọn cụm.
        /// </summary>
        public bool TryReviveTile(HexCoordinates hex, GameObject tile, int fee)
        {
            if (!CanReviveTile(hex, tile, out _) ||
                (fee > 0 && (CurrencyWallet.Instance == null || !CurrencyWallet.Instance.TrySpend(fee, CoinReason.PlacementFee))))
            {
                return false;
            }

            var cluster = new List<(HexCoordinates hex, GameObject tile)>();
            CollectBiomeRevivalCluster(hex, tile, cluster);
            if (cluster.Count == 0) cluster.Add((hex, tile));

            HabitatRuntimeManager.PrepareForWorldChange();
            var revivedTiles = new List<GameObject>(cluster.Count);

            for (int c = 0; c < cluster.Count; c++)
            {
                HexCoordinates tileHex = cluster[c].hex;
                GameObject tileObj = cluster[c].tile;
                if (tileObj == null) continue;
                revivedTiles.Add(tileObj);

                var state = TileDisasterState.Ensure(tileObj);
                state.coordinates = tileHex;

                // 1. Dập sạch mọi thiên tai đang bám trên ô (hoặc đang chờ bén lửa)
                if (pendingFire.Count > 0)
                {
                    var fireIds = new List<string>(pendingFire.Keys);
                    for (int i = 0; i < fireIds.Count; i++)
                    {
                        string fid = fireIds[i];
                        if (pendingFire.TryGetValue(fid, out var q) && q.ContainsKey(tileHex))
                        {
                            SuppressFireTile(fid, tileHex);
                            if (disasters.TryGetValue(fid, out var fireInst) && !FireStillActive(fireInst))
                                EndDisaster(fireInst);
                        }
                    }
                }

                var activeKinds = new List<DisasterKind>(state.ActiveDisasters.Keys);
                for (int i = 0; i < activeKinds.Count; i++)
                {
                    DisasterKind kind = activeKinds[i];
                    if (!state.ActiveDisasters.TryGetValue(kind, out string instId)) continue;

                    if (kind == DisasterKind.ForestFire)
                    {
                        SuppressFireTile(instId, tileHex);
                        if (disasters.TryGetValue(instId, out var fireInst) && !FireStillActive(fireInst))
                            EndDisaster(fireInst);
                    }
                    else if (kind == DisasterKind.Obstacle)
                    {
                        if (disasters.TryGetValue(instId, out var obsInst))
                            EndDisaster(obsInst);
                        else
                            state.Clear(kind, instId);
                        state.hasObstacle = false;
                    }
                    else
                    {
                        state.Clear(kind, instId);
                        if (disasters.TryGetValue(instId, out var inst))
                        {
                            if (CountTiles(instId) == 0) EndDisaster(inst);
                            else DisasterChanged?.Invoke(inst);
                        }
                    }
                }

                ClearParticlesOnTile(tileHex);

                // 2. Hoàn nguyên trạng thái đất & toàn bộ props biome đã bị ẩn lúc phá hủy
                bool wasFrozenRuins = state.isFrozenRuins;
                bool wasSolumbraRuins = state.isSolumbraRuins;
                state.isBurned = false;
                state.isFrozenRuins = false;
                state.isSolumbraRuins = false;
                state.aridity = 0f;
                state.hasReceivedWater = true;
                state.health = 100f;
                if (wasFrozenRuins) FrostTileRestored?.Invoke(tileHex, tileObj);
                if (wasSolumbraRuins) SolumbraTileRestored?.Invoke(tileHex, tileObj);

                RestoreSuppressedHabitatOnTile(tileObj);

                if (tileObj.GetComponent<SettlementTile>() != null)
                    SettlementClusterManager.Instance?.RefreshSettlementAt(tileHex);
                state.RefreshVisual();
            }

            HexBiomeClusterConnector.Instance?.RestoreMissingBridges();
            DivineRevivalVfx.ShowCluster(revivedTiles);
            BiomeRevived?.Invoke(revivedTiles);

            HabitatRuntimeManager.NotifyWorldChanged();
            if (HabitatRuntimeManager.TryGetActive(out var hm)) hm.RefreshNow();
            WorldSaveSystem.MarkDirty();
            HexPlacementPreviewHUD.ShowFeedbackToast(revivedTiles.Count > 1
                ? $"Divine Revival restored the entire biome ({revivedTiles.Count} tiles) to full vitality!"
                : "Divine Revival restored the tile to full vitality!");
            return true;
        }

        private void RestoreSuppressedHabitatOnTile(GameObject tileObj)
        {
            if (tileObj == null) return;

            var own = tileObj.transform;
            for (int i = 0; i < own.childCount; i++)
            {
                Transform child = own.GetChild(i);
                if (child != null && child.name.StartsWith("Habitat_", StringComparison.Ordinal))
                    child.gameObject.SetActive(true);
            }

            var connector = HexBiomeClusterConnector.Instance;
            Transform container = connector != null ? connector.ConnectionsContainer : null;
            if (container == null) return;

            Vector3 center = tileObj.transform.position;
            float radiusSqr = HabitatSuppressRadius * HabitatSuppressRadius;
            var props = container.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < props.Length; i++)
            {
                Transform prop = props[i];
                if (prop == null || prop == container || prop.gameObject.activeSelf) continue;
                Vector3 delta = prop.position - center;
                if (delta.x * delta.x + delta.z * delta.z <= radiusSqr)
                    prop.gameObject.SetActive(true);
            }
        }

        /// <summary>Đổ danh sách ô thuộc đúng instanceId của một thiên tai (dùng cho VFX cụm theo từng instance).</summary>
        public void FillInstanceTiles(DisasterInstance instance, List<GameObject> result)
        {
            if (result == null) return;
            result.Clear();
            if (instance == null || worldGenerator == null) return;

            foreach (var pair in worldGenerator.MapTiles)
            {
                if (pair.Value == null) continue;
                var state = pair.Value.GetComponent<TileDisasterState>();
                if (state == null) continue;
                if (state.HasInstance(instance.kind, instance.instanceId))
                    result.Add(pair.Value);
            }
        }

        /// <summary>Đổ danh sách ô đang bị một thiên tai phủ vào buffer có sẵn (không cấp phát).</summary>
        public void FillAffectedTiles(DisasterInstance instance, List<GameObject> result)
        {
            if (result == null) return;
            result.Clear();
            if (instance == null || worldGenerator == null) return;

            foreach (var pair in worldGenerator.MapTiles)
            {
                if (pair.Value == null) continue;
                var state = pair.Value.GetComponent<TileDisasterState>();
                if (state == null) continue;
                if (state.hasObstacle && instance.kind == DisasterKind.Obstacle) { result.Add(pair.Value); continue; }
                if (state.Has(instance.kind)) result.Add(pair.Value);
            }

            // Ô ĐANG CHỜ BÉN LỬA chưa có Mark nên vòng lặp trên không thấy. Vẫn phải đưa vào
            // danh sách highlight: đây chính là cửa sổ để người chơi thấy "sắp cháy" và dập mưa.
            if (IsForestFire(instance) && pendingFire.TryGetValue(instance.instanceId, out var queue))
            {
                foreach (var hex in queue.Keys)
                {
                    if (worldGenerator.MapTiles.TryGetValue(hex, out var tile) && tile != null &&
                        !result.Contains(tile))
                    {
                        result.Add(tile);
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // Công cụ TEST (không ảnh hưởng gameplay thường)
        // ------------------------------------------------------------------

        [ContextMenu("Test: Spawn Obstacle Now")]
        public void TestSpawnObstacle() => TestSpawn(DisasterKind.Obstacle);

        [ContextMenu("Test: Spawn Forest Fire Now")]
        public void TestSpawnForestFire() => TestSpawn(DisasterKind.ForestFire);

        [ContextMenu("Test: Spawn Cyclone Now")]
        public void TestSpawnCyclone() => TestSpawn(DisasterKind.Cyclone);

        [ContextMenu("Test: Spawn Drought Now")]
        public void TestSpawnDrought() => TestSpawn(DisasterKind.Drought);

        [ContextMenu("Test: Spawn Barren Land Now")]
        public void TestSpawnBarrenLand() => TestSpawn(DisasterKind.BarrenLand);

        [ContextMenu("Test: Spawn Sandstorm Now (Ember Dune)")]
        public void TestSpawnSandstorm() => TestSpawn(DisasterKind.Sandstorm);

        [ContextMenu("Test: Spawn Heatwave Now (Ember Dune)")]
        public void TestSpawnHeatwave() => TestSpawn(DisasterKind.Heatwave);

        [ContextMenu("Test: Spawn Volcanic Eruption Now (Ember Dune)")]
        public void TestSpawnVolcanicEruption() => TestSpawn(DisasterKind.VolcanicEruption);

        [ContextMenu("Test: Spawn Frost Gale Now (Frostveil)")]
        public void TestSpawnFrostGale() => TestSpawn(DisasterKind.FrostGale);

        [ContextMenu("Test: Spawn Blizzard Now (Frostveil)")]
        public void TestSpawnBlizzard() => TestSpawn(DisasterKind.Blizzard);

        [ContextMenu("Test: Spawn Hailstorm Now (Frostveil)")]
        public void TestSpawnHailstorm() => TestSpawn(DisasterKind.Hailstorm);

        [ContextMenu("Test: Spawn Desert Obstacle Now (Ember Dune)")]
        public void TestSpawnDesertObstacle()
        {
            if (!Application.isPlaying) return;
            if (worldGenerator == null) worldGenerator = FindAnyObjectByType<HexWorldGenerator>();
            if (worldGenerator == null || worldGenerator.MapTiles == null) return;

            var candidates = new List<KeyValuePair<HexCoordinates, GameObject>>();
            foreach (var pair in worldGenerator.MapTiles)
            {
                if (pair.Value == null || !OnEmberDune(pair.Key) || IsDesertVolcanoCenter(pair.Key)) continue;
                if (HasBuilding(pair.Value) || pair.Value.GetComponentInChildren<PlacedCard>(true) != null) continue;
                if (GetReclamationPrefab(pair.Key) == null) continue;
                var st = pair.Value.GetComponent<TileDisasterState>();
                if (st != null && (st.hasObstacle || st.HasAnyDisaster || st.isBurned)) continue;
                candidates.Add(pair);
            }

            if (candidates.Count == 0)
            {
                Debug.LogWarning("[LumiWorld Disaster] Không tìm được ô trống trên Ember Dune để đặt vật cản cát (hãy mở khóa đảo Ember Dune trước).");
                return;
            }

            var pick = candidates[rng.Next(candidates.Count)];
            var tile = pick.Value;
            var hex = pick.Key;
            var state = TileDisasterState.Ensure(tile);
            state.coordinates = hex;

            var instance = new DisasterInstance
            {
                instanceId = $"{ReclamationPrefix}{hex.Q}_{hex.R}",
                kind = DisasterKind.Obstacle,
                origin = hex,
                originAffinity = ResolveAffinity(tile),
                startedAtUnscaledTime = Time.unscaledTime,
                totalSeconds = float.MaxValue,
                remainingSeconds = float.MaxValue
            };
            disasters[instance.instanceId] = instance;
            activeList.Add(instance);
            ApplyToTile(instance, tile);
            state.Mark(instance.kind, instance.instanceId);
            DisasterStarted?.Invoke(instance);
            DisasterChanged?.Invoke(instance);
            Debug.Log($"[LumiWorld Disaster] TEST spawn Desert Obstacle tại {hex} (dùng Wind Sweep để dọn).");
        }

        [ContextMenu("Test: Clear All Disasters")]
        public void TestClearAll()
        {
            var copy = new List<DisasterInstance>(activeList);
            foreach (var instance in copy) EndDisaster(instance);

            // Dọn thêm các map dùng chung (hàng đợi chờ bén lửa, ô đã dập) đề phòng instance
            // không còn trong activeList nhưng entry vẫn sót.
            pendingFire.Clear();
            suppressedTiles.Clear();

            // Tắt mọi hiệu ứng particle khói/lửa còn sót lại trên bản đồ.
            foreach (var fx in tileParticles.Values)
            {
                if (fx != null) fx.ClearAll();
            }
            particleTilesByInstance.Clear();
            Island3DisasterVfxManager.ClearAllActive();
            Island4FrostVfxManager.ClearAllActive();
            Island4WeatherVfxManager.ClearAllActive();
            GetComponent<RainCardVfxManager>()?.Clear();
            GetComponent<Island12WeatherVfxManager>()?.Clear();

            // Quét thêm mọi ô còn sót dấu vết (thiên tai đã tự tắt trước đó, hoặc ô đã bị ẩn)
            // để bấm R luôn trả bản đồ về trạng thái sạch.
            foreach (var state in FindObjectsByType<TileDisasterState>(FindObjectsInactive.Include))
            {
                if (state == null) continue;
                bool hadFrozenRuins = state.isFrozenRuins;
                state.ClearAll();
                state.hasObstacle = false;
                state.isBurned = false;
                state.isFrozenRuins = false;
                state.aridity = 0f;
                state.health = 100f;
                state.ClearThermalState();
                state.RefreshVisual();
                if (hadFrozenRuins)
                {
                    RestoreSuppressedHabitatOnTile(state.gameObject);
                    FrostTileRestored?.Invoke(state.coordinates, state.gameObject);
                }
            }
            ClearFrostThermal();

            Debug.Log("[LumiWorld Disaster] Đã xóa toàn bộ thiên tai/vật cản và khôi phục màu ô.");
        }

        /// <summary>Sinh thiên tai ở một ô đất liền ngẫu nhiên — bỏ qua nhịp chờ 5–10 phút.</summary>
        public void TestSpawn(DisasterKind kind)
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[LumiWorld Disaster] Test spawn chỉ chạy trong Play Mode.");
                return;
            }

            if (balance == null) balance = Resources.Load<DisasterBalance>("DisasterBalance");
            if (balance == null)
            {
                Debug.LogError("[LumiWorld Disaster] Chưa có DisasterBalance nên không spawn được.");
                return;
            }

            if (worldGenerator == null) worldGenerator = FindAnyObjectByType<HexWorldGenerator>();

            if (kind == DisasterKind.Sandstorm || kind == DisasterKind.Heatwave || kind == DisasterKind.VolcanicEruption)
            {
                if (!TryPickEmberDuneSpawnTile(kind, out HexCoordinates desertOrigin))
                {
                    Debug.LogWarning($"[LumiWorld Disaster] Không tìm được ô hợp lệ trên Ember Dune để test {DisasterCatalog.DisplayName(kind)} (hãy mở khóa đảo Ember Dune trước).");
                    return;
                }

                var desertInstance = SpawnDisaster(kind, desertOrigin);
                if (desertInstance != null)
                    Debug.Log($"[LumiWorld Disaster] TEST spawn {DisasterCatalog.DisplayName(kind)} tại {desertOrigin} (Ember Dune).");
                return;
            }

            if (IsFrostDisasterKind(kind))
            {
                if (!TryPickFrostveilSpawnTile(kind, out HexCoordinates frostOrigin))
                {
                    Debug.LogWarning($"[LumiWorld Disaster] Không tìm được ô hợp lệ trên Frostveil để test {DisasterCatalog.DisplayName(kind)} (hãy mở khóa đảo Frostveil trước).");
                    return;
                }

                var frostInstance = SpawnDisaster(kind, frostOrigin);
                if (frostInstance != null)
                    Debug.Log($"[LumiWorld Disaster] TEST spawn {DisasterCatalog.DisplayName(kind)} tại {frostOrigin} (Frostveil).");
                return;
            }

            if (kind == DisasterKind.RainSquall || kind == DisasterKind.Drought)
            {
                if (!TryPickStarterWeatherSpawnTile(kind, out HexCoordinates starterOrigin, allowBareFallback: true))
                {
                    Debug.LogWarning($"[LumiWorld Disaster] Không tìm được ô hợp lệ trên Starter để test {DisasterCatalog.DisplayName(kind)}.");
                    return;
                }

                var starterInstance = SpawnDisaster(kind, starterOrigin);
                if (starterInstance != null)
                    Debug.Log($"[LumiWorld Disaster] TEST spawn {DisasterCatalog.DisplayName(kind)} tại {starterOrigin} (Starter).");
                return;
            }

            if (IsWetWeatherKind(kind))
            {
                if (!TryPickWetWeatherSpawnTile(kind, out HexCoordinates wetOrigin, allowBareFallback: true))
                {
                    Debug.LogWarning($"[LumiWorld Disaster] Không tìm được ô hợp lệ trên Wet Island để test {DisasterCatalog.DisplayName(kind)} (hãy mở khóa Wet Island trước).");
                    return;
                }

                var wetInstance = SpawnDisaster(kind, wetOrigin);
                if (wetInstance != null)
                    Debug.Log($"[LumiWorld Disaster] TEST spawn {DisasterCatalog.DisplayName(kind)} tại {wetOrigin} (Wet Island).");
                return;
            }

            // Cháy rừng chỉ cháy được ô Lush, nên phải lọc ô phát sinh theo yêu cầu đó.
            bool requireLush = kind == DisasterKind.ForestFire;

            // Thu thập lý do để thông báo chính xác (trước đây báo "không tìm được ô trống"
            // kể cả khi bản đồ đầy đất Arid — thông báo sai hướng khiến khó chẩn đoán).
            if (!TryPickSpawnTile(out HexCoordinates origin, out _, requireLushForFire: requireLush))
            {
                if (!requireLush)
                {
                    Debug.LogWarning("[LumiWorld Disaster] Không tìm được ô trống để đặt thiên tai " +
                        "(mọi ô đều đã có thiên tai/vật cản).");
                    return;
                }

                Debug.LogWarning(BuildNoLushTilesMessage());
                return;
            }

            var instance = SpawnDisaster(kind, origin);
            if (instance != null)
                Debug.Log($"[LumiWorld Disaster] TEST spawn {DisasterCatalog.DisplayName(kind)} tại {origin}.");
        }

        /// <summary>
        /// Giải thích vì sao không có ô nào để cháy, kèm số liệu THỰC ĐO được trên bản đồ.
        /// Đây là thông báo hay gặp nhất: bản đồ còn toàn đất thô Arid (Tile_..._Arid) nên
        /// cháy rừng không thể bắt đầu ở đâu cả.
        /// </summary>
        private string BuildNoLushTilesMessage()
        {
            int total = 0;
            int lush = 0;
            int occupied = 0;
            int protectedByWater = 0;
            int missingState = 0;
            string sampleName = "(trống)";

            if (worldGenerator != null && worldGenerator.MapTiles != null)
            {
                foreach (var pair in worldGenerator.MapTiles)
                {
                    if (pair.Value == null) continue;
                    total++;
                    if (sampleName == "(trống)") sampleName = pair.Value.name;

                    var st = pair.Value.GetComponent<TileDisasterState>();

                    bool lushTile = st != null
                        ? st.IsLushTile
                        : HexBiomeClusterConnector.GetHabitatCardOnTile(pair.Value) != null;

                    if (lushTile)
                    {
                        lush++;
                        if (ClusterTouchesWater(pair.Key)) protectedByWater++;
                    }
                    if (st == null) missingState++;
                    if (st != null && (st.hasObstacle || st.HasAnyDisaster || st.isBurned)) occupied++;
                }
            }

            string waterNote = string.Empty;
            if (protectedByWater > 0)
            {
                waterNote = $"  • Số ô Lush được BẢO VỆ bởi nguồn Nước tiếp giáp: {protectedByWater} (không thể bén lửa theo quy tắc sinh thái)\n";
                int listed = 0, waterCount = 0;
                foreach (var pair in worldGenerator.MapTiles)
                {
                    string reason = WaterReason(pair.Value);
                    if (reason == null) continue;
                    waterCount++;
                    if (listed++ < 8) waterNote += $"      - Ô nước {pair.Key} '{pair.Value.name}': {reason}\n";
                }
                waterNote += $"  • Tổng số ô bị coi là NƯỚC: {waterCount}\n";
            }

            return "[LumiWorld Disaster] Cháy rừng không thể bắt đầu: không có ô LUSH nào hợp lệ để bùng phát.\n" +
                $"  • Tổng số ô trên bản đồ: {total}\n" +
                $"  • Số ô Lush (có cây cỏ / thẻ Terrain): {lush}   (ô đang bận/đã cháy: {occupied})\n" +
                waterNote +
                $"  • Số ô THIẾU TileDisasterState: {missingState}\n" +
                $"  • Ví dụ tên ô hiện tại: '{sampleName}'\n" +
                $"  • QUY TẮC: Cháy rừng chỉ bùng phát trên cụm cây khô ráo KHÔNG tiếp giáp với nguồn Nước.";
        }

        private void Update()
        {
            // Đảo đang xem của người khác: thiên tai đứng yên, không sinh mới
            if (balance == null || WorldLaunch.IsVisit) return;
            double now = clock.NowSeconds;

            // Chỉ chạy đồng hồ sinh mới và lan thiên tai khi người chơi đang ở trên màn hình chính
            if (!EconomyHUD.IsPlayerOnMainScreen)
            {
                if (!double.IsNaN(lastUpdateClockSeconds))
                {
                    ShiftClocksDuringPause(Math.Max(0, now - lastUpdateClockSeconds));
                }
                lastUpdateClockSeconds = now;
                return;
            }
            lastUpdateClockSeconds = now;

            TickSpawn(now);
            TickLifecycle(now);
            TickRainWindow(now);
            TickFrostThermal(Time.deltaTime);

            // Phím tắt thử thiên tai chỉ chạy trong Editor
#if UNITY_EDITOR
            if (enableTestHotkeys) HandleTestHotkeys();
#endif
        }

        private void ShiftClocksDuringPause(double pausedDelta)
        {
            if (pausedDelta <= 0) return;

            if (nextSpawnAt < double.MaxValue / 2)
                nextSpawnAt += pausedDelta;

            for (int i = 0; i < activeList.Count; i++)
            {
                string id = activeList[i].instanceId;
                if (lastTick.TryGetValue(id, out double lt))
                    lastTick[id] = lt + pausedDelta;
                if (nextSpreadAt.TryGetValue(id, out double ns) && ns < double.MaxValue / 2)
                    nextSpreadAt[id] = ns + pausedDelta;
            }

            foreach (var queue in pendingFire.Values)
            {
                if (queue == null || queue.Count == 0) continue;
                var keys = new List<HexCoordinates>(queue.Keys);
                for (int i = 0; i < keys.Count; i++)
                {
                    queue[keys[i]] += pausedDelta;
                }
            }

            for (int i = 0; i < windUses.Count; i++) windUses[i] += pausedDelta;
            ShiftSolumbraClocksDuringPause(pausedDelta);
            for (int i = 0; i < rainTimestamps.Count; i++)
            {
                rainTimestamps[i] += pausedDelta;
            }
        }

        private static bool IsDesertVolcanoCenter(HexCoordinates hex)
        {
            var islands = Islands.IslandRuntimeManager.Instance;
            var desert = islands?.Catalog?.Find("desert");
            return desert != null && desert.center.Equals(hex);
        }

        private bool CanCoverEmberTile(DisasterKind kind, HexCoordinates hex, GameObject tile)
        {
            if (tile == null || !OnEmberDune(hex) || HasBuilding(tile)) return false;
            if (kind == DisasterKind.VolcanicEruption && IsDesertVolcanoCenter(hex)) return false;
            if (tile.TryGetComponent<TileDisasterState>(out var state) &&
                (state.Has(kind) || state.hasObstacle || state.isBurned))
            {
                return false;
            }
            if (HybridAuraResolver.TryGetActive(out var aura) &&
                aura.TryBlockDisasterAtHex(kind, hex, out _))
            {
                return false;
            }
            return true;
        }

        private void CoverWithHeatwave(DisasterInstance heatwave)
        {
            if (worldGenerator == null || heatwave == null) return;
            int maxTiles = balance != null ? balance.ResolveMaxTiles(DisasterKind.Heatwave) : 10;
            int covered = 1;

            // Prefer wrapping the entire formed/placed biome cluster so the Solar Mirage Dome hugs the biome cleanly.
            if (HabitatRuntimeManager.TryGetActive(out var hm))
            {
                var habitat = hm.FindHabitatByHex(heatwave.origin);
                if (habitat != null && habitat.members != null && habitat.members.Count > 1)
                {
                    for (int i = 0; i < habitat.members.Count && covered < maxTiles; i++)
                    {
                        var member = habitat.members[i];
                        if (member == null || member.hex.Equals(heatwave.origin)) continue;
                        if (!worldGenerator.MapTiles.TryGetValue(member.hex, out var tile)) continue;
                        if (!CanCoverEmberTile(DisasterKind.Heatwave, member.hex, tile)) continue;
                        ApplyToTile(heatwave, tile);
                        covered++;
                    }
                    return;
                }
            }

            // Fallback (e.g. testing on bare Ember Dune land before placing biomes): cover immediate hex cluster.
            int fallbackLimit = Mathf.Min(maxTiles, 7);
            for (int dir = 0; dir < 6 && covered < fallbackLimit; dir++)
            {
                var neighbor = heatwave.origin.GetNeighbor(dir);
                if (IsDesertVolcanoCenter(neighbor)) continue;
                if (!worldGenerator.MapTiles.TryGetValue(neighbor, out var tile)) continue;
                if (!CanCoverEmberTile(DisasterKind.Heatwave, neighbor, tile)) continue;
                ApplyToTile(heatwave, tile);
                covered++;
            }
        }

        private void CoverWithVolcanicEruption(DisasterInstance eruption)
        {
            if (worldGenerator == null || eruption == null) return;
            int maxTiles = balance != null ? balance.ResolveMaxTiles(DisasterKind.VolcanicEruption) : 5;
            if (maxTiles <= 1) return;

            var islands = Islands.IslandRuntimeManager.Instance;
            HexCoordinates volcanoHex = islands?.Catalog?.Find("desert")?.center ?? eruption.origin;

            // Rải mục tiêu tự nhiên ra cả ô hex thường lẫn ô biome xung quanh núi lửa (KHÔNG luôn ép nhắm biome!)
            var mixedCandidates = new List<KeyValuePair<HexCoordinates, GameObject>>();
            foreach (var pair in worldGenerator.MapTiles)
            {
                if (pair.Key.Equals(eruption.origin) || pair.Value == null) continue;
                if (!CanCoverEmberTile(DisasterKind.VolcanicEruption, pair.Key, pair.Value)) continue;

                int distVolcano = pair.Key.DistanceTo(volcanoHex);
                if (distVolcano < 1 || distVolcano > 6) continue;

                // Tránh ưu tiên rơi thẳng vào mặt hồ Oasis nếu vẫn còn đủ đất liền/đá bazan quanh núi lửa
                if (pair.Value.TryGetComponent<HexTileInfo>(out var tInfo) && tInfo.biomeSurface != null && tInfo.biomeSurface.HasWaterSurface)
                    continue;

                mixedCandidates.Add(pair);
            }

            int covered = 1;
            var picked = new List<HexCoordinates> { eruption.origin };
            PickScatteredVolcanicTargets(eruption, mixedCandidates, picked, ref covered, maxTiles);
        }

        private void PickScatteredVolcanicTargets(
            DisasterInstance eruption,
            List<KeyValuePair<HexCoordinates, GameObject>> pool,
            List<HexCoordinates> picked,
            ref int covered,
            int maxTiles)
        {
            if (pool == null || pool.Count == 0 || covered >= maxTiles) return;

            // Shuffle pool deterministically with rng
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                var tmp = pool[i];
                pool[i] = pool[j];
                pool[j] = tmp;
            }

            // First pass: prefer tiles spaced >= 2 hexes apart for wide dramatic arcs
            for (int i = 0; i < pool.Count && covered < maxTiles; i++)
            {
                var item = pool[i];
                bool wellSpaced = true;
                for (int p = 0; p < picked.Count; p++)
                {
                    if (picked[p].DistanceTo(item.Key) < 2) { wellSpaced = false; break; }
                }
                if (!wellSpaced) continue;
                ApplyToTile(eruption, item.Value);
                picked.Add(item.Key);
                covered++;
            }

            // Second pass: fill remaining quota if island is compact
            for (int i = 0; i < pool.Count && covered < maxTiles; i++)
            {
                var item = pool[i];
                if (picked.Contains(item.Key)) continue;
                ApplyToTile(eruption, item.Value);
                picked.Add(item.Key);
                covered++;
            }
        }

        private bool TryPickEmberDuneSpawnTile(DisasterKind kind, out HexCoordinates origin)
        {
            origin = default;
            if (worldGenerator == null || worldGenerator.MapTiles == null) return false;

            var islands = Islands.IslandRuntimeManager.Instance;
            HexCoordinates volcanoHex = islands?.Catalog?.Find("desert")?.center ?? default;

            var biomeCandidates = new List<HexCoordinates>();
            var bareCandidates = new List<HexCoordinates>();

            foreach (var pair in worldGenerator.MapTiles)
            {
                if (pair.Value == null) continue;
                if (kind == DisasterKind.Sandstorm)
                {
                    if (!CanCoverWithSand(pair.Key, pair.Value)) continue;
                }
                else
                {
                    if (!CanCoverEmberTile(kind, pair.Key, pair.Value)) continue;
                }

                if (kind == DisasterKind.VolcanicEruption)
                {
                    int distV = pair.Key.DistanceTo(volcanoHex);
                    if (distV < 1 || distV > 6) continue;
                    if (pair.Value.TryGetComponent<HexTileInfo>(out var tInfo) && tInfo.biomeSurface != null && tInfo.biomeSurface.HasWaterSurface)
                        continue;
                }

                if (IsBiomeTile(pair.Key, pair.Value)) biomeCandidates.Add(pair.Key);
                else bareCandidates.Add(pair.Key);
            }

            // Núi lửa phun trào rải tự nhiên cả ô hex thường lẫn ô biome (không luôn ưu tiên riêng biome)
            if (kind == DisasterKind.VolcanicEruption)
            {
                var all = new List<HexCoordinates>(biomeCandidates.Count + bareCandidates.Count);
                all.AddRange(biomeCandidates);
                all.AddRange(bareCandidates);
                if (all.Count == 0) return false;
                origin = all[rng.Next(all.Count)];
                return true;
            }

            if (biomeCandidates.Count > 0)
            {
                origin = biomeCandidates[rng.Next(biomeCandidates.Count)];
                return true;
            }
            if (bareCandidates.Count > 0)
            {
                origin = bareCandidates[rng.Next(bareCandidates.Count)];
                return true;
            }
            return false;
        }

        private void HandleTestHotkeys()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return;

            if (kb.oKey.wasPressedThisFrame) TestSpawn(DisasterKind.Obstacle);
            else if (kb.fKey.wasPressedThisFrame) TestSpawn(DisasterKind.ForestFire);
            else if (kb.cKey.wasPressedThisFrame) TestSpawn(DisasterKind.Cyclone);
            else if (kb.dKey.wasPressedThisFrame) TestSpawn(DisasterKind.Drought);
            else if (kb.bKey.wasPressedThisFrame) TestSpawn(DisasterKind.BarrenLand);
            else if (kb.gKey.wasPressedThisFrame) TestSpawn(DisasterKind.Sandstorm);
            else if (kb.hKey.wasPressedThisFrame) TestSpawn(DisasterKind.Heatwave);
            else if (kb.vKey.wasPressedThisFrame) TestSpawn(DisasterKind.VolcanicEruption);
            else if (kb.rKey.wasPressedThisFrame) TestClearAll();
        }

        private sealed class ReflectionClock : IDisasterClock
        {
            private readonly object source;
            private readonly System.Reflection.PropertyInfo property;

            public ReflectionClock(object source)
            {
                this.source = source;
                property = source.GetType().GetProperty("NowSeconds");
            }

            public double NowSeconds
            {
                get
                {
                    if (property == null) return 0;
                    object value = property.GetValue(source);
                    return value is double d ? d : 0;
                }
            }
        }
    }
}
