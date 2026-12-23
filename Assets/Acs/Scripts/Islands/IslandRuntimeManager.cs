using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LumiWorld.Acs.Islands
{
    /// <summary>Owns island access and region selection; terrain, cards and dialogs retain their own owners.</summary>
    [DefaultExecutionOrder(100)]
    public sealed class IslandRuntimeManager : MonoBehaviour
    {
        public static IslandRuntimeManager Instance { get; private set; }
        [SerializeField] private IslandCatalog catalog;
        private HexWorldGenerator world;
        private HexCameraController cameraController;
        private HabitatRuntimeManager habitats;
        private IslandAccessService access;
        private readonly Dictionary<string, IslandClusterBoundary> boundaries = new Dictionary<string, IslandClusterBoundary>();
        private float nextCheck;
        private bool ready;
        /// <summary>Đã đọc xong quyền mở đảo của người chơi (trước đó IsUnlocked luôn trả false cho đảo ngoài Starter).</summary>
        public bool IsReady => ready;
        private bool grantingInitialContent;
        private readonly HashSet<string> landmarkIds = new HashSet<string>();
        private string pendingDiscovery;
        private bool visitMode;
        public string ActiveIslandId { get; private set; } = "starter";
        public IslandCatalog Catalog => catalog;
        public event Action<string> ActiveIslandChanged;
        public event Action<string> AccessChanged;
        public event Action AccessReady;

        private void Awake()
        {
            Instance = this;
            foreach (var island in catalog.islands) boundaries.Add(island.id, island.CreateBoundary());
        }

        private IEnumerator Start()
        {
            world = FindAnyObjectByType<HexWorldGenerator>();
            cameraController = FindAnyObjectByType<HexCameraController>();
            while (WorldSaveSystem.Instance != null && !WorldSaveSystem.Instance.IsWorldReady) yield return null;
            if (world == null) yield break;
            if (WorldLaunch.IsVisit)
            {
                // Đảo người khác: chỉ dựng mốc trung tâm (núi lửa Ember Dune...) của các đảo có đất trong snapshot.
                foreach (var island in catalog.islands)
                    if (island != null && island.id != "starter") EnsureLandmark(island);
                // Vẫn theo dõi đảo dưới camera để HUD thăm đảo (nút chuyển đảo, bài thiên tai) biết đang xem đảo nào.
                visitMode = true;
                yield break;
            }
            HabitatRuntimeManager.TryGetActive(out habitats);
            access = new IslandAccessService(new EconomyIslandAccessStore(EconomySaveSystem.Instance, CurrencyWallet.Instance));
            access.Changed += OnAccessChanged;
            if (cameraController != null) cameraController.FocusFinished += OnFocusFinished;
            ready = true;
            AccessReady?.Invoke();
        }

        private void OnDestroy()
        {
            if (access != null) access.Changed -= OnAccessChanged;
            if (cameraController != null) cameraController.FocusFinished -= OnFocusFinished;
            if (Instance == this) Instance = null;
        }

        public bool IsUnlocked(string id) => id == "starter" || (access != null && access.GetStage(id) == IslandAccessStage.Unlocked);
        public IslandAccessStage Stage(string id) => id == "starter" ? IslandAccessStage.Unlocked : access?.GetStage(id) ?? IslandAccessStage.Hidden;
        public string IslandAt(HexCoordinates hex)
        {
            foreach (var pair in boundaries) if (pair.Value.AllowsLandHex(hex)) return pair.Key;
            return null;
        }
        public bool AllowsExpansion(HexCoordinates center)
        {
            return IsUnlocked(ActiveIslandId) && boundaries[ActiveIslandId].AllowsClusterCenter(center);
        }
        public GameObject[] ActiveTerrain => catalog.Find(ActiveIslandId)?.dryTiles;

        /// <summary>Đảo có đất trong world đang mở (khi thăm: các đảo chủ đảo đã mở), theo thứ tự catalog.</summary>
        public List<IslandDefinition> IslandsWithLand()
        {
            var result = new List<IslandDefinition>();
            if (catalog == null || catalog.islands == null) return result;
            foreach (var island in catalog.islands)
                if (island != null && (island.id == "starter" || (world != null && world.MapTiles.ContainsKey(island.center))))
                    result.Add(island);
            return result;
        }

        /// <summary>Đưa camera tới tâm một đảo đang có đất, không xét quyền mở (dùng khi thăm đảo người khác).</summary>
        public void FocusIslandInVisit(string id)
        {
            var island = catalog != null ? catalog.Find(id) : null;
            if (island == null || cameraController == null || cameraController.IsCardDragging) return;
            cameraController.FocusOnTarget(HexMetrics.HexToWorldPosition(island.center, 0), 12f, 1.1f);
        }

        private void TrackIslandUnderCamera(bool switchDeck)
        {
            if (cameraController == null || cameraController.IsCardDragging || cameraController.IsFocusing ||
                !cameraController.TryGetGroundFocus(out var focus)) return;
            string region = IslandAt(HexMetrics.WorldToHex(focus));
            // Keep the current deck across the sea; switch only inside the next island's land boundary.
            if (region == null || region == ActiveIslandId) return;
            ActiveIslandId = region;
            if (switchDeck) CardDeskController.Instance?.SelectIsland(region);
            ActiveIslandChanged?.Invoke(region);
        }

        private void Update()
        {
            if (visitMode)
            {
                TrackIslandUnderCamera(false);
                return;
            }
            if (!ready || SaveSync.SavesSuspended || (WorldSaveSystem.Instance != null && WorldSaveSystem.Instance.SavesBlocked)) return;
            if (cameraController != null && !cameraController.IsCardDragging && !cameraController.IsFocusing &&
                !(HexPlacementController.Instance != null && HexPlacementController.Instance.IsInPlacementMode) &&
                cameraController.TryGetGroundFocus(out var focus))
            {
                string region = IslandAt(HexMetrics.WorldToHex(focus));
                // Keep the current deck across the sea; switch only inside the next island's land boundary.
                if (region != null && region != ActiveIslandId)
                {
                    ActiveIslandId = region;
                    CardDeskController.Instance?.SelectIsland(region);
                    ActiveIslandChanged?.Invoke(region);
                }
            }
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + .5f;
            foreach (var island in catalog.islands)
            {
                if (island.id == "starter") continue;
                if (IsUnlocked(island.id))
                {
                    EnsureInitialContent(island);
                    EnsureLandmark(island);
                }
                else if (Stage(island.id) == IslandAccessStage.Hidden && CanDiscover(island) &&
                    !GameDialogUI.IsAnyOpen && !EconomyHUD.IsWindowOpen &&
                    !(cameraController != null && (cameraController.IsCardDragging || cameraController.IsFocusing)))
                    access.Discover(island.id);
            }
        }

        public bool CanDiscover(IslandDefinition island)
        {
            if (habitats == null) return false;
            var predecessor = catalog.Find(island.prerequisiteIsland);
            if (predecessor == null || !IsUnlocked(predecessor.id)) return false;
            var groups = habitats.Habitats.Where(h => h.island == predecessor.habitatIsland).ToList();
            return island.discoveryBiomes != null && island.discoveryBiomes.All(a => groups.Any(h => h.affinity == a && h.HexCount >= 3)) &&
                groups.Sum(h => h.residents.Count) >= island.discoveryCreatures;
        }

        private void OnAccessChanged(string id, IslandAccessStage stage)
        {
            AccessChanged?.Invoke(id);
            if (stage != IslandAccessStage.Discovered) return;
            pendingDiscovery = id;
            FocusIsland(id);
        }

        public void FocusIsland(string id)
        {
            var island = catalog.Find(id);
            if (island == null || Stage(id) == IslandAccessStage.Hidden ||
                (cameraController != null && cameraController.IsCardDragging)) return;
            if (pendingDiscovery != id) pendingDiscovery = null;
            if (cameraController != null) cameraController.FocusOnTarget(HexMetrics.HexToWorldPosition(island.center, 0), 12f, 1.5f);
            else OnFocusFinished(true);
        }

        private void OnFocusFinished(bool arrived)
        {
            string id = pendingDiscovery;
            pendingDiscovery = null;
            if (arrived && id != null) RequestUnlock(id);
        }

        public void RequestUnlock(string id)
        {
            var island = catalog.Find(id);
            if (!ready || island == null || Stage(id) != IslandAccessStage.Discovered || GameDialogUI.IsAnyOpen) return;
            GameDialogUI.ShowConfirm($"Open {island.displayName} for {island.unlockCoins} Coins?\nYou can return to Starter and open it later.",
                () => {
                    var result = access.Unlock(id, island.unlockCoins);
                    if (result == IslandUnlockResult.Success) EnsureInitialContent(island);
                    else if (result != IslandUnlockResult.AlreadyUnlocked)
                        GameDialogUI.ShowNotice(result == IslandUnlockResult.InsufficientCoins ? "Not enough Coins. Your island remains discovered." : "Unable to save the purchase. Please try again.");
                }, title: island.displayName, confirmText: $"Open · {island.unlockCoins} Coins", cancelText: "Later");
        }

#if UNITY_EDITOR
        public bool DiscoverForEditor(string id) => ready && catalog.Find(id) != null && access.Discover(id);
#endif

        private void EnsureLandmark(IslandDefinition island)
        {
            if (island.centerLandmark == null || landmarkIds.Contains(island.id) ||
                !world.MapTiles.TryGetValue(island.center, out var tile)) return;
            var marker = Instantiate(island.centerLandmark, world.transform);
            var (y, _, _) = HexBiomeClusterConnector.GetTileHeightLevels(tile);
            marker.transform.position = new Vector3(tile.transform.position.x, y, tile.transform.position.z);
            marker.name = island.centerLandmark.name;
            foreach (var collider in marker.GetComponentsInChildren<Collider>()) collider.enabled = false;
            landmarkIds.Add(island.id);
        }

        private void EnsureInitialContent(IslandDefinition island)
        {
            if (grantingInitialContent) return;
            grantingInitialContent = true;
            try { GrantInitialContent(island); }
            finally { grantingInitialContent = false; }
        }

        private void GrantInitialContent(IslandDefinition island)
        {
            var hand = CardDeskController.Instance;
            if (hand == null || !hand.HandReady || island.startingNature == null || island.startingNature.Length == 0) return;
            var save = EconomySaveSystem.Instance;
            var record = save.Progress.islandAccess.Find(r => r.islandId == island.id);
            if (record == null) return;
            var kitNature = island.startingKitNature?.Where(c => c != null).ToList();
            bool hasKit = kitNature != null && kitNature.Count > 0 && !island.grantAllStartingNature;
            if (string.IsNullOrEmpty(record.startingNatureId))
            {
                record.startingNatureId = hasKit ? kitNature[0].cardID
                    : island.startingNature[UnityEngine.Random.Range(0, island.startingNature.Length)].cardID;
                save.MarkDirty();
                if (!save.SaveNow()) { record.startingNatureId = null; save.MarkDirty(); return; }
            }
            var nature = island.startingNature.Concat(hasKit ? kitNature : Enumerable.Empty<CardData>())
                .FirstOrDefault(c => c != null && c.cardID == record.startingNatureId)
                ?? island.startingNature.FirstOrDefault(c => c != null);
            if (nature == null) return;
            // Self-heal unlocked islands whose initial center tile was never saved (e.g. unlocked before TileCatalog had this island's tiles).
            bool missingCenterTile = world != null && !world.MapTiles.ContainsKey(island.center);
            if (!record.initialLandCreated || missingCenterTile)
            {
                int elevation = 0;
                if (habitats != null && habitats.Catalog.TryGetHabitat(nature.cardID, out var definition))
                {
                    elevation = (definition.affinity == BiomeAffinity.Streamstone
                              || definition.affinity == BiomeAffinity.Frostspire
                              || definition.affinity == BiomeAffinity.EdenDay
                              || definition.affinity == BiomeAffinity.EdenNight)
                        ? 2
                        : ((definition.affinity == BiomeAffinity.Rainleaf
                         || definition.affinity == BiomeAffinity.Crystalglade
                         || definition.affinity == BiomeAffinity.MothhavenDay
                         || definition.affinity == BiomeAffinity.MothhavenNight) ? 1 : 0);
                }
                world.CreateIslandCenter(island.center, island.clusterRadius, island.dryTiles, elevation, island.terrainZones?.Length > 0 ? island.TerrainAt : null, initialLush: !island.allowsRain);
                HexPlacementController.Instance?.RegisterClusterCenter(island.center);
                if (string.Equals(island.id, "frost", StringComparison.OrdinalIgnoreCase))
                    DisasterRuntimeManager.Instance?.SeedInitialFrostIceBlocks(island.center, island.clusterRadius);
                WorldSaveSystem.MarkDirty();
                // Persist land before marking completion; replay creates only missing hexes.
                if (WorldSaveSystem.Instance != null && !WorldSaveSystem.Instance.SaveNow()) return;
                record.initialLandCreated = true;
                save.MarkDirty();
            }
            // Earlier Ember Dune saves received Pouring Rain. Grant only the missing tool once.
            if (record.initialHandGranted && (record.windKitGranted || !island.grantAllStartingNature)) return;
            if (island.grantAllStartingNature)
            {
                bool supplement = record.initialHandGranted;
                var wind = island.startingTools?.FirstOrDefault(c => c != null && c.IsWindSweep());
                if (supplement && wind == null) return;
                var rewards = island.startingNature.Where(c => !supplement && c != null).Select(c => (card: c, count: 3)).ToList();
                if (supplement) rewards.Add((wind, island.startingRain));
                else if (island.startingTools != null)
                    rewards.AddRange(island.startingTools.Where(c => c != null).Select(c => (card: c, count: island.startingRain)));
                // Đếm theo khóa thẻ trên tay (CardDeskController.GetCardKey) và để AddCardsWithoutSaving tự xác nhận:
                // thẻ reusable (Raise / Lower) đã có sẵn từ đảo khác thì số lượng không tăng nhưng vẫn là phát thành công.
                var before = new Dictionary<string, int>();
                foreach (var reward in rewards)
                {
                    string key = CardDeskController.GetCardKey(reward.card);
                    if (!before.ContainsKey(key)) before[key] = hand.GetHeldCount(key);
                }
                bool allGranted = true;
                foreach (var reward in rewards) allGranted &= hand.AddCardsWithoutSaving(reward.card, reward.count);
                record.initialHandGranted = allGranted;
                record.windKitGranted = wind != null && record.initialHandGranted;
                save.MarkDirty();
                if (!record.initialHandGranted || !save.SaveNow())
                {
                    record.initialHandGranted = supplement;
                    record.windKitGranted = false;
                    foreach (var pair in before)
                    {
                        int added = hand.GetHeldCount(pair.Key) - pair.Value;
                        if (added > 0) hand.TakeCardsWithoutSaving(pair.Key, added);
                    }
                    save.MarkDirty();
                }
                return;
            }
            // Bộ quà mở đảo: 1 Nature ngẫu nhiên (cũ), hoặc các Nature cố định kèm 1 thú cho mỗi môi trường (startingKitNature).
            var kit = new List<(CardData card, int count)>();
            if (hasKit)
            {
                foreach (var kitCard in kitNature)
                {
                    kit.Add((kitCard, 3));
                    var resident = PickResidentCreature(kitCard);
                    if (resident != null) kit.Add((resident, 1));
                    else Debug.LogWarning($"[LumiWorld Islands] Không tìm thấy thú thường sống chính ở {kitCard.cardID} để tặng khi mở {island.id}.");
                }
            }
            else kit.Add((nature, 3));
            if (island.allowsRain && island.rainCard != null && island.startingRain > 0) kit.Add((island.rainCard, island.startingRain));
            if (island.startingTools != null)
            {
                foreach (var tool in island.startingTools)
                {
                    if (tool == null || tool.IsTerraformTool()) continue;
                    int qty = tool.IsRainbowSunbreak() ? 3 : Math.Max(1, island.startingRain);
                    kit.Add((tool, qty));
                }
            }

            var heldBefore = new Dictionary<string, int>();
            foreach (var gift in kit)
            {
                string key = CardDeskController.GetCardKey(gift.card);
                if (!heldBefore.ContainsKey(key)) heldBefore[key] = hand.GetHeldCount(key);
            }
            bool granted = true;
            foreach (var gift in kit) granted &= hand.AddCardsWithoutSaving(gift.card, gift.count);
            record.initialHandGranted = granted;
            save.MarkDirty();
            if (!record.initialHandGranted || !save.SaveNow())
            {
                record.initialHandGranted = false;
                foreach (var pair in heldBefore)
                {
                    int added = hand.GetHeldCount(pair.Key) - pair.Value;
                    if (added > 0) hand.TakeCardsWithoutSaving(pair.Key, added);
                }
                save.MarkDirty();
            }
        }

        /// <summary>Thú thường (không phải thú lai) ngẫu nhiên có môi trường chính là Nature này.</summary>
        private CardData PickResidentCreature(CardData natureCard)
        {
            var productionCatalog = habitats != null ? habitats.Catalog : null;
            if (natureCard == null || productionCatalog == null || productionCatalog.speciesRegistry == null ||
                !productionCatalog.TryGetHabitat(natureCard.cardID, out var definition)) return null;
            var candidates = productionCatalog.speciesRegistry.entries
                .Where(e => e != null && e.IsActive && e.creatureCard != null && e.primaryAffinity == definition.affinity &&
                            !BreedingManager.IsKnownHybridCard(e.creatureCard))
                .Select(e => e.creatureCard)
                .Distinct()
                .ToList();
            return candidates.Count > 0 ? candidates[UnityEngine.Random.Range(0, candidates.Count)] : null;
        }
    }
}
