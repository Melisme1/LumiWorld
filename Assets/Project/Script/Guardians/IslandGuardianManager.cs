using System;
using System.Collections.Generic;
using UnityEngine;
using LumiWorld.Acs;
using LumiWorld.Acs.Islands;
using LumiWorld.Acs.TimeSystem;
using LumiWorld.Guardians.Core;

namespace LumiWorld.Guardians
{
    /// <summary>
    /// Central runtime manager for all Island Guardians (starting with Tet 2026 Goat, extensible for future seasonal guardians).
    /// Handles ownership, island assignment, 1h auto-care sweeps, 1-time visitor sabotage blocking -> 3h Sleep,
    /// passive island buffs, and spawning the flying/sleeping 3D guardian on the active island.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public sealed class IslandGuardianManager : MonoBehaviour
    {
        public const string GoatGuardianId = "guardian.tet2026.goat";

        private static IslandGuardianManager instance;
        private static bool isQuitting;

        public static bool HasInstance => instance != null && !isQuitting;
        public static IslandGuardianManager Instance
        {
            get
            {
                if (isQuitting) return null;
                if (instance == null)
                {
                    instance = FindAnyObjectByType<IslandGuardianManager>();
                    if (instance == null && Application.isPlaying)
                    {
                        var go = new GameObject("IslandGuardianManager");
                        instance = go.AddComponent<IslandGuardianManager>();
                        DontDestroyOnLoad(go);
                    }
                }
                if (instance != null) instance.EnsureAccount();
                return instance;
            }
        }

        private readonly Dictionary<string, IslandGuardianConfig> registry = new Dictionary<string, IslandGuardianConfig>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, CardData> runtimeCards = new Dictionary<string, CardData>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> ownedGuardians = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, IslandGuardianStateMachine> activeByGuardianId = new Dictionary<string, IslandGuardianStateMachine>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, IslandGuardianFlightController> spawnedControllers = new Dictionary<string, IslandGuardianFlightController>(StringComparer.OrdinalIgnoreCase);

        private float nextTickTime;
        private string lastKnownIslandId;
        private int lastKnownTileCount = -1;
        private string loadedOwner;
        private GameTimeRuntime timeRuntime;
        private double sessionEpoch;

        private static bool IsVisiting => WorldLaunch.IsVisit || VisitSession.Active;

        // Manager sống qua các scene nên phải tự nạp lại khi đổi tài khoản
        private void EnsureAccount()
        {
            if (loadedOwner == null || loadedOwner == SaveSlot.PlayerId) return;
            SavePausedDeadlines();
            LoadState();
            StateChanged?.Invoke();
        }

        public event Action StateChanged;
        public event Action<string, string> GuardianNotification;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            isQuitting = false;
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            isQuitting = false;
            DontDestroyOnLoad(gameObject);

            RegisterDefaultGuardians();
            timeRuntime = GameTimeRuntime.Instance;
            timeRuntime.PauseChanged += HandlePauseChanged;
            LoadState();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void HandleSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m)
        {
            EnsureAccount();
            RefreshSpawnedGuardians();
        }

        private void HandlePauseChanged(bool paused)
        {
            // Khi tiếp tục, ghi lại hạn UTC đã dời theo thời gian tạm dừng.
            if (!paused && activeByGuardianId.Count > 0) SaveState();
        }

        private void SavePausedDeadlines()
        {
            if (timeRuntime != null && timeRuntime.IsPaused && activeByGuardianId.Count > 0) SaveState();
        }

        private void OnApplicationPause(bool suspended)
        {
            if (suspended) SavePausedDeadlines();
        }

        private void OnApplicationQuit()
        {
            SavePausedDeadlines();
            isQuitting = true;
        }

        private void OnDestroy()
        {
            if (timeRuntime != null) timeRuntime.PauseChanged -= HandlePauseChanged;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (instance == this) instance = null;
        }

        private void RegisterDefaultGuardians()
        {
            RegisterDefinition(new IslandGuardianConfig
            {
                GuardianId = GoatGuardianId,
                DisplayName = "Goat",
                Title = "Tet 2026 Celestial Guardian",
                ModelResourcePath = "Guardians/Goat_Tet2026_Animated",
                PortraitResourcePath = "Guardians/Goat_Portrait",
                WorldDiameter = 2.15f, // ~1 full hex tile diameter
                CareIntervalSeconds = 3600.0,   // 1 hour check
                SleepDurationSeconds = 10800.0, // 3 hours sleep
                ProductionSpeedBonus = 0.15f,
                HungerDecayReduction = 0.20f,
                BreedingSuccessBonus = 0.05f,
                CanBlockVisitorSabotage = true
            });
        }

        public void RegisterDefinition(IslandGuardianConfig config)
        {
            if (config == null || string.IsNullOrWhiteSpace(config.GuardianId)) return;
            registry[config.GuardianId] = config;
        }

        public IslandGuardianConfig GetDefinition(string guardianId)
        {
            return !string.IsNullOrEmpty(guardianId) && registry.TryGetValue(guardianId, out var cfg) ? cfg : null;
        }

        public bool OwnsGuardian(string guardianId) => !string.IsNullOrEmpty(guardianId) && ownedGuardians.Contains(guardianId);

        public void UnlockGuardian(string guardianId, bool autoAssignToCurrentIsland = true)
        {
            if (string.IsNullOrWhiteSpace(guardianId) || !registry.ContainsKey(guardianId)) return;
            bool isNew = ownedGuardians.Add(guardianId);
            EnsureGuardianCardInHand(guardianId);
            if (autoAssignToCurrentIsland)
            {
                string islandId = GetCurrentIslandId();
                AssignGuardianToIsland(guardianId, islandId);
            }
            SaveState();
            if (isNew)
                GuardianNotification?.Invoke(guardianId, $"{registry[guardianId].DisplayName} has joined your island!");
            StateChanged?.Invoke();
        }

        /// <summary>
        /// Creates a reusable Prismatic Guardian CardData and grants it into the player's HandCards
        /// so the player sees the sparkling 7-color GOAT card in hand and can drag it onto any island.
        /// </summary>
        public void EnsureGuardianCardInHand(string guardianId)
        {
            if (string.IsNullOrWhiteSpace(guardianId) || !registry.TryGetValue(guardianId, out var cfg)) return;
            if (!HandCards.Available) return;
            if (HandCards.Count(guardianId) > 0) return;

            HandCards.AddWithoutSaving(GetGuardianCard(cfg), 1);
        }

        /// <summary>Thẻ Guardian thật theo id; null nếu id không có trong danh sách Guardian.</summary>
        public static CardData ResolveGuardianCard(string guardianId)
        {
            var mgr = Instance;
            var cfg = mgr != null ? mgr.GetDefinition(guardianId) : null;
            return cfg != null ? mgr.GetGuardianCard(cfg) : null;
        }

        private CardData GetGuardianCard(IslandGuardianConfig cfg)
        {
            if (!runtimeCards.TryGetValue(cfg.GuardianId, out var card) || card == null)
            {
                card = ScriptableObject.CreateInstance<CardData>();
                card.name = $"Card_{cfg.DisplayName}_Guardian";
                card.cardID = cfg.GuardianId;
                card.cardName = cfg.DisplayName;
                card.cardType = CardType.Special;
                card.rarity = CardRarity.Legend;
                card.sharedAcrossUnlockedIslands = true;
                card.reusable = true;
                card.cardImage = Resources.Load<Sprite>("Guardians/Goat_CardArt") ?? Resources.Load<Sprite>(cfg.PortraitResourcePath);
                card.hideFlags = HideFlags.HideAndDontSave;
                runtimeCards[cfg.GuardianId] = card;
            }
            return card;
        }

        public bool AssignGuardianToIsland(string guardianId, string islandId)
        {
            if (!OwnsGuardian(guardianId) || !registry.TryGetValue(guardianId, out var cfg)) return false;
            if (string.IsNullOrWhiteSpace(islandId)) islandId = "starter";

            // Ensure only 1 guardian manages a given island at a time
            foreach (var kv in activeByGuardianId)
            {
                if (!string.Equals(kv.Key, guardianId, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(kv.Value.AssignedIslandId, islandId, StringComparison.OrdinalIgnoreCase))
                {
                    kv.Value.AssignIsland(string.Empty, NowUtc());
                }
            }

            if (!activeByGuardianId.TryGetValue(guardianId, out var sm))
            {
                sm = new IslandGuardianStateMachine(cfg, islandId, NowUtc());
                sm.PhaseChanged += HandlePhaseChanged;
                activeByGuardianId[guardianId] = sm;
            }
            else
            {
                sm.AssignIsland(islandId, NowUtc()); // đang ngủ thì ngủ tiếp cho đủ giờ, đổi đảo không đánh thức
            }

            SaveState();
            RefreshSpawnedGuardians();
            StateChanged?.Invoke();
            return true;
        }

        public void ForceWakeGuardian(string guardianId)
        {
            if (string.IsNullOrEmpty(guardianId) || !activeByGuardianId.TryGetValue(guardianId, out var sm)) return;
            sm.ForceWake(NowUtc());
            SaveState();
            RefreshSpawnedGuardians();
            StateChanged?.Invoke();
        }

        public void ToggleWakeSleepForTesting(string guardianId)
        {
            if (string.IsNullOrEmpty(guardianId) || !activeByGuardianId.TryGetValue(guardianId, out var sm)) return;
            if (sm.IsSleeping) sm.ForceWake(NowUtc());
            else sm.EnterSleep(NowUtc());
            SaveState();
            RefreshSpawnedGuardians();
            StateChanged?.Invoke();
        }

        public IslandGuardianStateMachine GetGuardianForIsland(string islandId)
        {
            if (string.IsNullOrWhiteSpace(islandId)) islandId = GetCurrentIslandId();
            foreach (var sm in activeByGuardianId.Values)
            {
                if (string.Equals(sm.AssignedIslandId, islandId, StringComparison.OrdinalIgnoreCase))
                    return sm;
            }
            return null;
        }

        public IslandGuardianStateMachine GetGuardianState(string guardianId)
        {
            return !string.IsNullOrEmpty(guardianId) && activeByGuardianId.TryGetValue(guardianId, out var sm) ? sm : null;
        }

        // Guardian đang thức trên đúng đảo đó của chính mình; đang thăm đảo người khác thì không có buff
        private IslandGuardianStateMachine AwakeGuardianOn(string islandId)
        {
            var sm = IsVisiting ? null : GetGuardianForIsland(islandId);
            return sm != null && sm.IsAwake ? sm : null;
        }

        /// <summary>Passive buff multipliers while an Awake Guardian is assigned to the island.</summary>
        public float GetProductionMultiplier(string islandId)
        {
            var sm = AwakeGuardianOn(islandId);
            return sm != null ? 1f + sm.Config.ProductionSpeedBonus : 1f;
        }

        public float GetHungerDecayMultiplier(string islandId)
        {
            var sm = AwakeGuardianOn(islandId);
            return sm != null ? Mathf.Clamp(1f - sm.Config.HungerDecayReduction, 0.25f, 1f) : 1f;
        }

        public float GetBreedingSuccessBonus(string islandId)
        {
            var sm = AwakeGuardianOn(islandId);
            return sm != null ? sm.Config.BreedingSuccessBonus : 0f;
        }

        /// <summary>
        /// Called by DisasterRuntimeManager.ApplyInboxObstacle when another player drops a disaster card on this island.
        /// If an Awake Guardian is protecting this island, blocks it once and immediately enters 3h Sleep.
        /// </summary>
        public bool TryInterceptVisitorSabotage(string islandId, string disasterKindName)
        {
            var sm = GetGuardianForIsland(islandId);
            if (sm == null) return false;
            if (!sm.TryBlockVisitorSabotage(NowUtc())) return false;

            SaveState();
            RefreshSpawnedGuardians();
            Notify(sm, $"{sm.Config.DisplayName} blocked {disasterKindName} from a visitor and is now resting for 3 hours.");
            StateChanged?.Invoke();
            return true;
        }

        private void Notify(IslandGuardianStateMachine sm, string msg)
        {
            Debug.Log($"[IslandGuardian] {msg}");
            LumiWorld.Shields.DisasterShieldUI.Instance?.ShowToast(msg, new Color(0.18f, 0.72f, 0.45f, 0.96f), 4.2f);
            GuardianNotification?.Invoke(sm.Config.GuardianId, msg);
        }

        private void Update()
        {
            if (Time.unscaledTime < nextTickTime) return;
            nextTickTime = Time.unscaledTime + 1.0f;
            EnsureAccount();

            if (!IsVisiting)
                foreach (string ownedId in ownedGuardians)
                    EnsureGuardianCardInHand(ownedId);

            string currentIsland = GetCurrentIslandId();
            var worldGen = FindAnyObjectByType<HexWorldGenerator>();
            int tileCount = worldGen != null && worldGen.MapTiles != null ? worldGen.MapTiles.Count : 0;
            if (!string.Equals(currentIsland, lastKnownIslandId, StringComparison.OrdinalIgnoreCase) || tileCount != lastKnownTileCount)
            {
                lastKnownIslandId = currentIsland;
                lastKnownTileCount = tileCount;
                RefreshSpawnedGuardians();
            }

            // Đang thăm đảo người khác: chỉ hiển thị, không dọn, không cho ăn, không đổi trạng thái
            if (IsVisiting || timeRuntime.IsPaused) return;

            double now = NowUtc();
            bool anyChanged = false;
            foreach (var sm in new List<IslandGuardianStateMachine>(activeByGuardianId.Values))
            {
                if (string.IsNullOrEmpty(sm.AssignedIslandId)) continue;
                bool isOnLoadedIsland = string.Equals(sm.AssignedIslandId, currentIsland, StringComparison.OrdinalIgnoreCase);

                // If Goat is Awake on this island and a disaster breaks out ON THIS SAME ISLAND, fly there & cleanse it!
                if (isOnLoadedIsland && sm.IsAwake &&
                    DisasterRuntimeManager.TryGetActive(out var dMgr) &&
                    spawnedControllers.TryGetValue(sm.Config.GuardianId, out var ctrl) && ctrl != null && !ctrl.IsBusyCleansing)
                {
                    DisasterInstance localDisaster = dMgr.FindGuardianTarget(sm.AssignedIslandId);
                    if (localDisaster != null)
                    {
                        Vector3 disasterPos = HexMetrics.HexToWorldPosition(localDisaster.origin, 0f);
                        GameAudioManager.Instance?.PlayGoatBleat();
                        ctrl.CommandCleanseDisaster(disasterPos, () =>
                        {
                            // Trong lúc bay có thể đã ngủ (chặn thẻ), đổi tài khoản hoặc sang thăm đảo khác
                            if (IsVisiting || !sm.IsAwake || GetGuardianState(sm.Config.GuardianId) != sm) return;
                            PerformIslandWideCare(sm);
                            sm.EnterSleep(NowUtc());
                            SaveState();
                            RefreshSpawnedGuardians();
                            StateChanged?.Invoke();
                        });
                        continue;
                    }
                }

                double previousCheck = sm.NextCareCheckAtUtc;
                bool cared = sm.Advance(
                    now,
                    hasIslandNeed: () => isOnLoadedIsland && CheckIslandNeedsCare(sm.AssignedIslandId),
                    performIslandCare: () => PerformIslandWideCare(sm));

                if (cared || previousCheck != sm.NextCareCheckAtUtc) anyChanged = true;
            }

            if (anyChanged)
            {
                SaveState();
                RefreshSpawnedGuardians();
                StateChanged?.Invoke();
            }
        }

        private static bool CheckIslandNeedsCare(string islandId)
        {
            if (DisasterRuntimeManager.TryGetActive(out var disasterMgr) && disasterMgr.FindGuardianTarget(islandId) != null)
                return true;

            var prod = ResourceProductionRuntime.Instance;
            if (prod != null && prod.HasAnyHungryCreatureOnIsland(islandId))
                return true;

            return false;
        }

        private void PerformIslandWideCare(IslandGuardianStateMachine sm)
        {
            int clearedDisasters = 0;
            if (DisasterRuntimeManager.TryGetActive(out var disasterMgr))
                clearedDisasters = disasterMgr.ClearDisastersForGuardian(sm.AssignedIslandId);

            int fedCreatures = 0;
            var prod = ResourceProductionRuntime.Instance;
            if (prod != null)
                fedCreatures = prod.RestoreSatietyForGuardian(sm.AssignedIslandId);

            Notify(sm, $"{sm.Config.DisplayName} cared for the island ({clearedDisasters} disasters cleared, {fedCreatures} creatures fed) and is now resting for 3 hours.");
        }

        private void HandlePhaseChanged(IslandGuardianStateMachine sm, IslandGuardianPhase nextPhase)
        {
            if (spawnedControllers.TryGetValue(sm.Config.GuardianId, out var ctrl) && ctrl != null)
                ctrl.SetSleeping(nextPhase == IslandGuardianPhase.Sleeping);
            SaveState();
            StateChanged?.Invoke();
        }

        public void RefreshSpawnedGuardians()
        {
            bool isVisit = WorldLaunch.IsVisit || VisitSession.Active;
            bool isVisitingOtherPlayer = isVisit &&
                !string.IsNullOrEmpty(VisitSession.OwnerId) &&
                !string.Equals(VisitSession.OwnerId, SaveSlot.PlayerId, StringComparison.OrdinalIgnoreCase);

            if (!isVisit)
            {
                foreach (string ownedId in ownedGuardians)
                    EnsureGuardianCardInHand(ownedId);
            }

            string currentIsland = GetCurrentIslandId();

            foreach (var kv in activeByGuardianId)
            {
                string id = kv.Key;
                var sm = kv.Value;

                bool shouldBeVisible;
                if (isVisitingOtherPlayer)
                {
                    // Multiplayer rule: NEVER show local player's own GOAT on another player's island!
                    // Only show GOAT if the visited player's snapshot ACTUALLY has a placed GOAT card.
                    shouldBeVisible = VisitedSnapshotHasGuardian(id);
                }
                else
                {
                    // Own island: strictly lock Guardian to its assigned home island ONLY
                    shouldBeVisible = !string.IsNullOrEmpty(sm.AssignedIslandId) &&
                                      string.Equals(sm.AssignedIslandId, currentIsland, StringComparison.OrdinalIgnoreCase);
                }

                spawnedControllers.TryGetValue(id, out var ctrl);
                if (!shouldBeVisible)
                {
                    if (ctrl != null) ctrl.gameObject.SetActive(false);
                    continue;
                }

                string targetIsland = isVisitingOtherPlayer ? currentIsland : sm.AssignedIslandId;
                var homeTiles = new List<Vector3>();
                ComputeIslandBoundsForId(targetIsland, out Vector3 center, out float rx, out float rz, homeTiles);

                if (ctrl == null)
                {
                    var go = new GameObject($"IslandGuardian_{sm.Config.DisplayName}");
                    ctrl = go.AddComponent<IslandGuardianFlightController>();
                    ctrl.Initialize(sm.Config, center, rx, rz);
                    ctrl.SetHomeIslandTiles(homeTiles);
                    spawnedControllers[id] = ctrl;
                }
                else
                {
                    ctrl.gameObject.SetActive(true);
                    ctrl.UpdateIslandBounds(center, rx, rz);
                    ctrl.SetHomeIslandTiles(homeTiles);
                    // Keep Guardian safely anchored over its true home island center so it NEVER drifts into ocean!
                    if (Vector2.Distance(new Vector2(ctrl.transform.position.x, ctrl.transform.position.z), new Vector2(center.x, center.z)) > 10f)
                        ctrl.transform.position = center + new Vector3(0f, 2.2f, 0f);
                }

                ctrl.SetSleeping(isVisitingOtherPlayer ? false : sm.IsSleeping);
            }
        }

        private static bool VisitedSnapshotHasGuardian(string guardianId)
        {
            if (!VisitSession.Active || VisitSession.Snapshot == null || VisitSession.Snapshot.placements == null)
                return false;
            var placements = VisitSession.Snapshot.placements;
            for (int i = 0; i < placements.Count; i++)
            {
                var p = placements[i];
                if (p == null || string.IsNullOrEmpty(p.cardID)) continue;
                if (string.Equals(p.cardID, guardianId, StringComparison.OrdinalIgnoreCase) ||
                    p.cardID.IndexOf("goat", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static Vector3 ResolveTrueIslandCenter(string islandId)
        {
            var mgr = IslandRuntimeManager.Instance;
            if (mgr != null && mgr.Catalog != null && !string.IsNullOrEmpty(islandId))
            {
                var island = mgr.Catalog.Find(islandId);
                if (island != null)
                    return HexMetrics.HexToWorldPosition(island.center, 0f);
            }
            return Vector3.zero;
        }

        private static void ComputeIslandBoundsForId(string islandId, out Vector3 center, out float radiusX, out float radiusZ, List<Vector3> outTiles = null)
        {
            center = ResolveTrueIslandCenter(islandId);
            radiusX = 3.2f;
            radiusZ = 2.8f;

            var gen = FindAnyObjectByType<HexWorldGenerator>();
            if (gen == null || gen.MapTiles == null || gen.MapTiles.Count == 0)
                return;

            // Collect ALL real tiles belonging to this island (auto-expands as player unlocks more land!),
            // strictly excluding any tile closer to another island's catalog center!
            var otherCenters = new List<Vector2>();
            var iMgr = IslandRuntimeManager.Instance;
            if (iMgr != null && iMgr.Catalog != null && iMgr.Catalog.islands != null)
            {
                for (int i = 0; i < iMgr.Catalog.islands.Count; i++)
                {
                    var isl = iMgr.Catalog.islands[i];
                    if (isl == null || string.Equals(isl.id, islandId, StringComparison.OrdinalIgnoreCase)) continue;
                    Vector3 oc = HexMetrics.HexToWorldPosition(isl.center, 0f);
                    otherCenters.Add(new Vector2(oc.x, oc.z));
                }
            }

            Vector2 home2D = new Vector2(center.x, center.z);
            float sumX = 0f, sumZ = 0f;
            float minX = float.MaxValue, maxX = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;
            int count = 0;
            foreach (var kv in gen.MapTiles)
            {
                if (kv.Value == null) continue;
                Vector3 p = kv.Value.transform.position;
                Vector2 p2 = new Vector2(p.x, p.z);
                float distHome = Vector2.Distance(p2, home2D);
                if (distHome > 26f) continue;

                bool closerToOther = false;
                for (int oi = 0; oi < otherCenters.Count; oi++)
                {
                    if (Vector2.Distance(p2, otherCenters[oi]) < distHome)
                    {
                        closerToOther = true;
                        break;
                    }
                }
                if (closerToOther) continue;

                sumX += p.x;
                sumZ += p.z;
                if (p.x < minX) minX = p.x;
                if (p.x > maxX) maxX = p.x;
                if (p.z < minZ) minZ = p.z;
                if (p.z > maxZ) maxZ = p.z;
                outTiles?.Add(p);
                count++;
            }

            if (count > 0)
            {
                center = new Vector3(sumX / count, 0f, sumZ / count);
                radiusX = Mathf.Max(3.0f, (maxX - minX) * 0.45f);
                radiusZ = Mathf.Max(2.8f, (maxZ - minZ) * 0.45f);
            }
        }

        public static string GetCurrentIslandId()
        {
            var mgr = IslandRuntimeManager.Instance;
            return mgr != null && !string.IsNullOrEmpty(mgr.ActiveIslandId) ? mgr.ActiveIslandId : "starter";
        }

        // Trong phiên dùng cùng đồng hồ gameplay cho chăm sóc, nghỉ và thời gian trên tooltip.
        public static double NowUtc() => instance != null && instance.timeRuntime != null
            ? instance.sessionEpoch + instance.timeRuntime.Clock.Read().GameSeconds
            : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000d;

        private string PrefKey => "LumiWorld_IslandGuardians_v1";

        [Serializable]
        private sealed class SaveWrapper
        {
            public List<string> Owned = new List<string>();
            public List<IslandGuardianSnapshot> Active = new List<IslandGuardianSnapshot>();
        }

        private void SaveState()
        {
            var w = new SaveWrapper();
            foreach (string id in ownedGuardians) w.Owned.Add(id);
            // Chỉ chuyển mốc trong bản lưu sang UTC thực để thời gian offline vẫn được tính.
            var reading = timeRuntime.Clock.Read();
            double offset = reading.UtcSeconds - (sessionEpoch + reading.GameSeconds);
            foreach (var sm in activeByGuardianId.Values)
            {
                var snap = sm.CaptureSnapshot();
                snap.NextCareCheckAtUtc += offset;
                if (snap.SleepEndsAtUtc > 0) snap.SleepEndsAtUtc += offset;
                w.Active.Add(snap);
            }
            PlayerPrefs.SetString(LumiWorld.Events.EventClock.AccountKey(PrefKey, loadedOwner), JsonUtility.ToJson(w));
            PlayerPrefs.Save();
        }

        private void LoadState()
        {
            var reading = timeRuntime.Clock.Read();
            sessionEpoch = reading.UtcSeconds - reading.GameSeconds;
            loadedOwner = SaveSlot.PlayerId;
            ownedGuardians.Clear();
            foreach (var old in activeByGuardianId.Values) old.PhaseChanged -= HandlePhaseChanged;
            activeByGuardianId.Clear();
            foreach (var ctrl in spawnedControllers.Values) if (ctrl != null) Destroy(ctrl.gameObject);
            spawnedControllers.Clear();
            lastKnownTileCount = -1; // tick kế tiếp dựng lại Guardian của tài khoản mới
            string json = PlayerPrefs.GetString(LumiWorld.Events.EventClock.AccountKey(PrefKey, loadedOwner), string.Empty);
            if (string.IsNullOrEmpty(json)) return;

            try
            {
                var w = JsonUtility.FromJson<SaveWrapper>(json);
                if (w == null) return;
                if (w.Owned != null)
                    foreach (string id in w.Owned)
                        if (registry.ContainsKey(id)) ownedGuardians.Add(id);

                double now = NowUtc();
                if (w.Active != null)
                {
                    foreach (var snap in w.Active)
                    {
                        if (snap == null || !registry.TryGetValue(snap.GuardianId, out var cfg)) continue;
                        var sm = new IslandGuardianStateMachine(cfg, snap.AssignedIslandId, now);
                        sm.RestoreSnapshot(snap, now);
                        sm.PhaseChanged += HandlePhaseChanged;
                        activeByGuardianId[snap.GuardianId] = sm;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[IslandGuardian] Failed to load state: {ex.Message}");
            }
        }
    }
}
