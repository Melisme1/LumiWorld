using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using LumiWorld.Acs.TimeSystem;

namespace LumiWorld.Acs
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HabitatRuntimeManager))]
    [DefaultExecutionOrder(-90)]
    public sealed partial class ResourceProductionRuntime : MonoBehaviour
    {
        private static ResourceProductionRuntime instance;
        public static ResourceProductionRuntime Instance => instance != null ? instance : (instance = FindAnyObjectByType<ResourceProductionRuntime>());
        [SerializeField] private HabitatRuntimeManager habitatManager = null;
        [Tooltip("Balance chạy thực tế của map này. Chỉnh trên Hierarchy; component không ghi đè SO ProductionBalance.")]
        [SerializeField] private ProductionRuntimeSettings settings = new ProductionRuntimeSettings();
        [SerializeField] private CreatureCareSettings creatureCare = new CreatureCareSettings();
        [SerializeField] private CreatureIllnessSettings creatureIllness = new CreatureIllnessSettings();
        [Tooltip("Chu kỳ cập nhật số hiển thị; sản lượng dùng đồng hồ gameplay chung, loại trừ quãng pause.")]
        [Min(0.1f)] [SerializeField] private float displayRefreshSeconds = 0.5f;
        [Tooltip("Tăng năng suất cho toàn cụm Biome tiếp giáp suối (0.20 = +20%).")]
        [Range(0f, 2f)] [SerializeField] private float riverProductivityBonus = 0.20f;
        [Tooltip("Kho dùng cho Collect. Có thể để trống để dùng ResourceInventory hiện có của game.")]
        [SerializeField] private ResourceInventory inventory = null;

        private ProductionLedger ledger;
        private CareProductionSimulation simulation;
        private GameTimeRuntime timeRuntime;
        private GlobalDayNightRuntime dayNightRuntime;
        private GameClock clock;
        private double ProductionSeconds => clock.Read().GameSeconds;
        private string settingsFingerprint;
        private string disasterFingerprint;
        private HexWorldGenerator worldGenerator;
        private string careFingerprint;
        private float nextDisplayRefresh;
        private bool subscribed;
        private bool applyingSettings;
        private bool collecting;
        private bool feeding;
        private readonly ResourceCollectionService collectionService = new ResourceCollectionService();
        // Keep a resolvable asset for withdrawing food after its diet/config entry is removed.
        private readonly Dictionary<string, ResourceData> knownFoodResources = new Dictionary<string, ResourceData>(StringComparer.Ordinal);
        public HabitatRuntimeManager HabitatManager => habitatManager;
        public ProductionRuntimeSettings Settings => settings;
        public CreatureCareSettings CareSettings => creatureCare;
        public float RiverProductivityBonus => Mathf.Max(0f, riverProductivityBonus);
        public static float ActiveRiverProductivityBonus => instance != null ? instance.RiverProductivityBonus : 0.20f;
        public ResourceInventory Inventory => inventory != null ? inventory : (inventory = ResourceInventory.Instance);
        public IReadOnlyList<HabitatProductionState> States => ledger != null ? ledger.States : Array.Empty<HabitatProductionState>();
        private string status = "Not running yet.";
        public string Status
        {
            get => clock != null && clock.IsPaused ? "The game is paused." : status;
            private set => status = value;
        }
        public event Action ProductionChanged;
        // Includes residency/status/progress changes; callers read snapshots rather than mutate state.
        public event Action ResidentsChanged;
        public ResourceCollectionReceipt LastCollection { get; private set; }
        public event Action<ResourceCollectionReceipt> ResourcesCollected;
        public int LastFeedCareGained { get; private set; }
        private bool trackingManualFeedCare;
        public event Action<string, ResourceData, int, string> RareDropAwarded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetInstance() { instance = null; cachedRiverMgr = null; cachedWildMgr = null; nextRiverFind = 0f; nextWildFind = 0f; }

        // FindAnyObjectByType scans the scene; these managers are looked up at most once per 2s.
        private static RiverNetworkManager cachedRiverMgr;
        private static WildPackIncidentManager cachedWildMgr;
        private static float nextRiverFind, nextWildFind;
        private static RiverNetworkManager RiverMgr()
        {
            if (cachedRiverMgr == null && Time.unscaledTime >= nextRiverFind)
            { cachedRiverMgr = FindAnyObjectByType<RiverNetworkManager>(); nextRiverFind = Time.unscaledTime + 2f; }
            return cachedRiverMgr;
        }
        private static WildPackIncidentManager WildMgr()
        {
            if (cachedWildMgr == null && Time.unscaledTime >= nextWildFind)
            { cachedWildMgr = FindAnyObjectByType<WildPackIncidentManager>(); nextWildFind = Time.unscaledTime + 2f; }
            return cachedWildMgr;
        }

        // Ownership suppresses seed production even when new settings are paused/invalid.
        public static bool ClaimsWorld
        {
            get
            {
                if (instance == null) instance = FindAnyObjectByType<ResourceProductionRuntime>();
                if (instance == null || !instance.isActiveAndEnabled) return false;
                var habitat = instance.habitatManager != null ? instance.habitatManager : instance.GetComponent<HabitatRuntimeManager>();
                return habitat != null;
            }
        }

        private void OnEnable()
        {
            if (!Application.isPlaying) return;
            if (instance != null && instance != this && instance.isActiveAndEnabled)
            { Debug.LogError("[LumiWorld Production] Chỉ dùng một ResourceProductionRuntime trong map.", this); enabled = false; return; }
            instance = this;
            timeRuntime = GameTimeRuntime.Instance;
            clock = timeRuntime.Clock;
            timeRuntime.PauseChanged += OnPauseChanged;
            dayNightRuntime = GlobalDayNightRuntime.Instance;
            if (dayNightRuntime != null)
            {
                dayNightRuntime.PhaseChanged -= OnGlobalDayNightPhaseChanged;
                dayNightRuntime.PhaseChanged += OnGlobalDayNightPhaseChanged;
            }
            if (habitatManager == null) habitatManager = GetComponent<HabitatRuntimeManager>();
            worldGenerator = FindAnyObjectByType<HexWorldGenerator>();
            if (ledger == null) ledger = new ProductionLedger();
            double initialSeconds = ProductionSeconds;
            if (simulation == null) simulation = new CareProductionSimulation(ledger, initialSeconds);
            InitializeIllnessService(simulation.Care.GameSeconds);
            simulation.FoodConsumed -= OnFoodConsumed;
            simulation.FoodConsumed += OnFoodConsumed;
            simulation.AutoFeedingEnabled = !clock.IsPaused;
            if (habitatManager == null) return;
            habitatManager.BeforeStateChanged += BeforeHabitatChange;
            habitatManager.HabitatsChanged += Synchronize;
            subscribed = true;
            Synchronize();
        }

        private void Start()
        {
            if (habitatManager == null || !habitatManager.IsConfigured)
                Debug.LogError("[LumiWorld Production] Gán Habitat Manager có Catalog trước khi Play.", this);
            if (habitatManager != null) habitatManager.RefreshNow();
        }

        private void LateUpdate()
        {
            if (ledger == null || habitatManager == null) return;
            if (!habitatManager.isActiveAndEnabled || !habitatManager.IsConfigured)
            {
                simulation.Stop(ProductionSeconds);
                Status = "Biomes are not ready yet.";
                settingsFingerprint = null;
                return;
            }
            TickIllnessRuntime();
            if (Time.unscaledTime < nextDisplayRefresh) return;
            nextDisplayRefresh = Time.unscaledTime + Mathf.Max(0.1f, displayRefreshSeconds);
            // Serializing both settings objects allocates strings; do it on the refresh tick, not every frame.
            if (SettingsChanged()) ApplySettingsChange();

            string currentDisasterFingerprint = BuildDisasterFingerprint();
            if (!string.Equals(currentDisasterFingerprint, disasterFingerprint, StringComparison.Ordinal))
            {
                // Settle elapsed time at the previous rates before applying new disaster penalties.
                simulation.AdvanceTo(ProductionSeconds);
                Synchronize();
                disasterFingerprint = currentDisasterFingerprint;
                return;
            }

            SettleNow();
        }

        // Called by the custom Inspector immediately after editing runtime fields.
        public void ApplySettingsChange()
        {
            if (!Application.isPlaying || !isActiveAndEnabled || applyingSettings || ledger == null) return;
            applyingSettings = true;
            try
            {
                simulation.AdvanceTo(ProductionSeconds); // Cached old rates/ranks until this instant.
                if (habitatManager != null) habitatManager.RefreshNow();
                Synchronize();
            }
            finally { applyingSettings = false; }
        }

        private bool SettingsChanged() =>
            settingsFingerprint != JsonUtility.ToJson(settings) ||
            careFingerprint != JsonUtility.ToJson(creatureCare) ||
            illnessFingerprint != JsonUtility.ToJson(creatureIllness);
        private void BeforeHabitatChange(IReadOnlyList<HabitatState> previous) => simulation?.AdvanceTo(ProductionSeconds);

        private void Synchronize()
        {
            if (ledger == null || habitatManager == null) return;
            string reason = "Production settings are missing.";
            if (settings != null) settings.TryValidate(out reason);
            if (!habitatManager.IsConfigured || !habitatManager.isActiveAndEnabled)
            {
                simulation.Stop(ProductionSeconds);
                Status = "Biomes are not ready yet.";
                return;
            }
            Status = reason;
            if (creatureCare == null || !creatureCare.TryGetRules(out var careRules, out _))
            { simulation.Stop(ProductionSeconds); Status = "Invalid hunger settings."; return; }
            var activeSpeciesIds = new List<string>();
            if (habitatManager.Catalog?.speciesRegistry?.entries != null)
                foreach (var sp in habitatManager.Catalog.speciesRegistry.entries)
                    if (sp != null && sp.IsActive && !string.IsNullOrEmpty(sp.SpeciesId))
                        activeSpeciesIds.Add(sp.SpeciesId);
            if (!creatureCare.TryGetFoodRules(out var foodRules, out var foodReason, activeSpeciesIds))
            { simulation.Stop(ProductionSeconds); Status = "Food settings: " + foodReason; return; }
            foreach (var diet in creatureCare.speciesDiets ?? new List<SpeciesDietSettings>())
                if (!habitatManager.Catalog.speciesRegistry.TryGetActiveBySpeciesId(diet.speciesId, out _))
                { simulation.Stop(ProductionSeconds); Status = "Diet uses an inactive species: " + diet.speciesId; return; }
            foreach (var foodRule in foodRules.Foods)
            {
                var resource = ResolveResource(foodRule.ResourceId);
                if (resource == null)
                { simulation.Stop(ProductionSeconds); Status = "Missing data for food " + foodRule.ResourceId; return; }
                knownFoodResources[foodRule.ResourceId] = resource;
            }
            // Immutable copy protects settlement from live Inspector edits before their boundary.
            var rateSettings = settings == null ? null : JsonUtility.FromJson<ProductionRuntimeSettings>(JsonUtility.ToJson(settings));
            SyncIllnessResidents(habitatManager.Habitats);
            simulation.Synchronize(habitatManager.Habitats, careRules,
                h => ApplyHybridProductionBonuses(h, ApplyDisasterProductivity(h,
                    ProductionRateCalculator.Calculate(h, habitatManager.Catalog, rateSettings, CanIndividualProduce))),
                ProductionSeconds, foodRules,
                hId => (HybridAuraResolver.TryGetActive(out var aura) ? aura.GetHungerDecayMultiplier(hId) : 1d) * GuardianHungerMultiplier(hId));
            settingsFingerprint = JsonUtility.ToJson(settings);
            careFingerprint = JsonUtility.ToJson(creatureCare);
            disasterFingerprint = BuildDisasterFingerprint();
            PublishState();
        }

        public static bool HabitatHasRiverBuff(HabitatState habitat)
        {
            if (habitat == null || !habitat.IsFormedBiome || habitat.members == null || habitat.members.Count == 0)
                return false;

            var riverMgr = RiverMgr();
            if (riverMgr == null) return false;

            var habHexes = new List<HexCoordinates>(habitat.members.Count);
            for (int i = 0; i < habitat.members.Count; i++)
            {
                if (habitat.members[i] != null) habHexes.Add(habitat.members[i].hex);
            }
            return BiomeBuffCalculator.EvaluateRiverBuffForCluster(habHexes, h => riverMgr.HasRiver(h), null) != RiverBuffTier.None;
        }

        private EcologicalTemperament ResolveResidentTemperament(string speciesId) =>
            EcologicalHarmonyRules.ResolveTemperament(speciesId, habitatManager.Catalog);

        private List<ProductionSlotRate> ApplyDisasterProductivity(HabitatState habitat, List<ProductionSlotRate> rates)
        {
            if (rates == null || habitat == null) return rates;

            var harmony = EcologicalHarmonyRules.EvaluateHabitat(habitat, ResolveResidentTemperament);
            var wildMgr = WildMgr();
            if (harmony.isDiscord || (wildMgr != null && wildMgr.IsHabitatDisrupted(habitat.habitatId)))
            {
                foreach (ProductionSlotRate rate in rates)
                {
                    if (rate == null) continue;
                    rate.unitsPerMinute = 0;
                    rate.reason = harmony.isDiscord ? harmony.statusReason : "Occupied by a wild pack!";
                }
                return rates;
            }

            float phaseMultiplier = 1f;
            bool isSolumbraActivePhase = false;
            if (habitat.island == HabitatIsland.Solumbra)
            {
                if (dayNightRuntime == null) dayNightRuntime = GlobalDayNightRuntime.Instance;
                bool isNight = dayNightRuntime != null && dayNightRuntime.IsNight;
                phaseMultiplier = HabitatDataRules.GetPhaseProductivityMultiplier(habitat.affinity, isNight);
                if (phaseMultiplier <= 0.0001f)
                {
                    string sleepReason = isNight ? "Sleeping · Active during Day." : "Sleeping · Active during Night.";
                    foreach (ProductionSlotRate rate in rates)
                    {
                        if (rate == null) continue;
                        rate.unitsPerMinute = 0;
                        rate.reason = sleepReason;
                    }
                    return rates;
                }
                isSolumbraActivePhase = phaseMultiplier > 1.001f;
            }

            float multiplier = 1f;
            string cause = null;
            if (habitat.members != null && worldGenerator != null &&
                DisasterRuntimeManager.TryGetActive(out var disasterManager))
            {
                foreach (HabitatHexMember member in habitat.members)
                {
                    if (member == null || !worldGenerator.MapTiles.TryGetValue(member.hex, out GameObject tile) || tile == null)
                        continue;

                    float tileMultiplier = disasterManager.GetHarvestMultiplier(tile);
                    if (tileMultiplier >= multiplier) continue;
                    multiplier = tileMultiplier;
                    cause = disasterManager.DescribeHarvestCause(tile);
                }
            }

            bool hasRiverBuff = RiverProductivityBonus > 0f && HabitatHasRiverBuff(habitat);
            float riverFactor = hasRiverBuff ? (1f + RiverProductivityBonus) : 1f;
            float effectiveMultiplier = multiplier * riverFactor * phaseMultiplier;

            if (Mathf.Abs(effectiveMultiplier - 1f) < 0.001f) return rates;
            foreach (ProductionSlotRate rate in rates)
            {
                if (rate == null) continue;
                bool wasProducing = rate.unitsPerMinute > 0;
                rate.unitsPerMinute *= effectiveMultiplier;
                // Thiên tai dừng hẳn khai thác: phải đổi lý do, nếu không UI vẫn ghi "Producing" dù sản lượng bằng 0.
                if (wasProducing && multiplier < 0.001f)
                {
                    rate.unitsPerMinute = 0;
                    rate.reason = "Stopped: " + (cause ?? "Disaster") + ".";
                }
                else if (rate.unitsPerMinute > 0)
                {
                    if (multiplier < 0.999f)
                    {
                        rate.reason = "Slowed to " + (effectiveMultiplier * 100f).ToString("0.#", CultureInfo.InvariantCulture) +
                            "%: " + (cause ?? "Disaster") + ".";
                    }
                    else if (isSolumbraActivePhase && hasRiverBuff)
                    {
                        rate.reason = "Active phase (+30%) + Stream boost (+" +
                            (RiverProductivityBonus * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%).";
                    }
                    else if (isSolumbraActivePhase)
                    {
                        rate.reason = "Active phase (+30%).";
                    }
                    else if (hasRiverBuff)
                    {
                        rate.reason = "Stream boost (+" +
                            (RiverProductivityBonus * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%).";
                    }
                }
            }
            return rates;
        }

        private List<ProductionSlotRate> ApplyHybridProductionBonuses(HabitatState habitat, List<ProductionSlotRate> rates)
        {
            if (rates == null || habitat == null) return rates;
            float speedMult = HybridAuraResolver.TryGetActive(out var aura) ? aura.GetProductionSpeedMultiplier(habitat.habitatId) : 1f;
            var guardians = LumiWorld.Guardians.IslandGuardianManager.Instance;
            if (guardians != null) speedMult *= guardians.GetProductionMultiplier(CatalogIslandId(habitat.island));
            if (speedMult <= 1.001f) return rates;

            foreach (ProductionSlotRate rate in rates)
            {
                if (rate == null || rate.unitsPerMinute <= 0) continue;
                rate.unitsPerMinute *= speedMult;
            }
            return rates;
        }

        // Id đảo trong IslandCatalog, dùng cho Guardian (habitat.islandId là khóa lưu, không phải id này)
        private static string CatalogIslandId(HabitatIsland island)
        {
            switch (island)
            {
                case HabitatIsland.Wet: return "wet";
                case HabitatIsland.Arid: return "desert";
                case HabitatIsland.Frost: return "frost";
                case HabitatIsland.Solumbra: return "solumbra";
                default: return "starter";
            }
        }

        private double GuardianHungerMultiplier(string habitatId)
        {
            var guardians = LumiWorld.Guardians.IslandGuardianManager.Instance;
            var habitat = guardians != null && habitatManager != null ? habitatManager.FindHabitat(habitatId) : null;
            return habitat != null ? guardians.GetHungerDecayMultiplier(CatalogIslandId(habitat.island)) : 1d;
        }

        private string BuildDisasterFingerprint()
        {
            if (habitatManager == null) return string.Empty;

            var wildMgr = WildMgr();
            DisasterRuntimeManager disasterManager = null;
            bool hasDisasterMgr = worldGenerator != null && DisasterRuntimeManager.TryGetActive(out disasterManager);
            var riverMgr = RiverMgr();

            var fingerprint = new StringBuilder();
            fingerprint.Append("RB=").Append(Mathf.RoundToInt(RiverProductivityBonus * 1000f)).Append(';');
            bool isNightNow = (dayNightRuntime ?? GlobalDayNightRuntime.Instance)?.IsNight == true;
            fingerprint.Append("GN=").Append(isNightNow ? '1' : '0').Append(';');
            // Guardian thức/ngủ hoặc đổi đảo làm đổi tốc độ, nên phải tính lại
            var guardians = LumiWorld.Guardians.IslandGuardianManager.Instance;
            if (guardians != null)
                for (var isl = HabitatIsland.Starter; isl <= HabitatIsland.Solumbra; isl++)
                    if (guardians.GetProductionMultiplier(CatalogIslandId(isl)) > 1f) fingerprint.Append("G=").Append((int)isl).Append(';');
            foreach (HabitatState habitat in habitatManager.Habitats)
            {
                if (habitat == null || habitat.members == null) continue;
                fingerprint.Append(habitat.habitatId).Append(':');
                if (EcologicalHarmonyRules.EvaluateHabitat(habitat, ResolveResidentTemperament).isDiscord)
                    fingerprint.Append("D=1;");
                if (wildMgr != null && wildMgr.IsHabitatDisrupted(habitat.habitatId))
                {
                    fingerprint.Append("W=1;");
                }
                if (riverMgr != null && HabitatHasRiverBuff(habitat))
                {
                    fingerprint.Append("R=1;");
                }
                if (hasDisasterMgr)
                {
                    foreach (HabitatHexMember member in habitat.members)
                    {
                        if (member == null || !worldGenerator.MapTiles.TryGetValue(member.hex, out GameObject tile) || tile == null)
                            continue;
                        fingerprint.Append(member.hex.Q).Append(',').Append(member.hex.R).Append('=')
                            .Append(Mathf.RoundToInt(disasterManager.GetHarvestMultiplier(tile) * 1000f)).Append(';');
                    }
                }
            }
            return fingerprint.ToString();
        }

        [ContextMenu("Settle Production Now")]
        public void SettleNow()
        {
            if (!Application.isPlaying || ledger == null) return;
            simulation.AdvanceTo(ProductionSeconds);
            PublishState();
        }

        public HabitatProductionState FindState(string habitatId) => ledger?.Find(habitatId);

        // =========================================================
        // LƯU / NẠP (world_<id>.json, qua WorldSaveSystem)
        // =========================================================

        // Hàng vừa chuyển từ buffer (bản lưu đảo) sang kho (bản lưu kinh tế): ghi cả hai ngay trong frame này.
        // Ghi đảo trước: nếu game tắt giữa hai lần ghi thì chỉ mất lượt hàng đó, không bao giờ nhân đôi.
        private static void PersistAfterCollect()
        {
            WorldSaveSystem world = WorldSaveSystem.Instance;
            if (world != null) world.SaveNow();
            EconomySaveSystem economy = EconomySaveSystem.HasInstance ? EconomySaveSystem.Instance : null;
            if (economy != null) economy.SaveNow();
        }

        /// <summary>Sản lượng tắt game được cộng tối đa 8 giờ.</summary>
        public const double MaxOfflineProductionSeconds = 8 * 3600;

        /// <summary>Ghi hàng chưa thu của từng habitat và độ no, thức ăn của từng sinh vật (đã settle tới giờ hiện tại).</summary>
        public void CaptureForSave(List<ProductionSaveRecord> production, List<CreatureSaveRecord> creatures)
        {
            production.Clear();
            creatures.Clear();
            if (ledger == null || simulation == null) return;
            if (Application.isPlaying) simulation.AdvanceTo(ProductionSeconds);

            foreach (var state in ledger.States)
            {
                if (state == null || string.IsNullOrEmpty(state.habitatId)) continue;
                var record = new ProductionSaveRecord { habitatId = state.habitatId, islandId = state.islandId,
                    natureCardId = state.natureCardId, isRecovery = state.isRecovery,
                    memberIds = new List<string>(state.memberIds) };
                foreach (var buffer in state.buffers)
                    if (buffer != null && (buffer.amount > 0 || buffer.fractionalCarry > 0))
                        record.buffers.Add(new ProductionBufferRecord { resourceId = buffer.resourceId, tier = (int)buffer.tier,
                            amount = buffer.amount, fractionalCarry = buffer.fractionalCarry });
                production.Add(record);
            }

            if (habitatManager == null) return;
            foreach (var habitat in habitatManager.Habitats)
                foreach (var resident in habitat.residents)
                {
                    var view = simulation.Care.Read(resident.individualId);
                    var record = new CreatureSaveRecord { individualId = resident.individualId,
                        qualityRank = (int)resident.qualityRank,
                        satiety = view != null ? view.Satiety : 100, status = view != null ? (int)view.Status : 0 };
                    foreach (var stock in simulation.Food.Read(resident.individualId))
                        record.foods.Add(new FoodAmountRecord { resourceId = stock.ResourceId, amount = stock.Amount });
                    PopulateIllnessSaveFields(record);
                    creatures.Add(record);
                }
        }

        /// <summary>
        /// Nạp hàng chưa thu, độ no và thức ăn đã lưu trước khi đảo dựng lại thẻ (trước lần đồng bộ habitat đầu tiên),
        /// để ledger giữ đúng buffer theo id habitat và sinh vật không bị reset về no 100.
        /// </summary>
        public void SeedFromSave(List<ProductionSaveRecord> production, List<CreatureSaveRecord> creatures)
        {
            if (ledger == null || simulation == null) return;
            double now = ProductionSeconds;
            if (production != null)
                foreach (var record in production)
                {
                    if (record == null || string.IsNullOrEmpty(record.habitatId)) continue;
                    var state = new HabitatProductionState { habitatId = record.habitatId, islandId = record.islandId,
                        natureCardId = record.natureCardId, isRecovery = record.isRecovery,
                        memberIds = record.memberIds != null ? new List<string>(record.memberIds) : new List<string>() };
                    foreach (var buffer in record.buffers)
                        if (buffer != null && !string.IsNullOrEmpty(buffer.resourceId))
                            state.buffers.Add(new ResourceProductionBuffer { resourceId = buffer.resourceId,
                                tier = (ResourceTier)buffer.tier, amount = Math.Max(0, buffer.amount),
                                fractionalCarry = Math.Max(0, buffer.fractionalCarry) });
                    ledger.RestoreState(state, now);
                }

            if (creatures == null || creatureCare == null || !creatureCare.TryGetRules(out var careRules, out _)) return;
            foreach (var record in creatures) RestoreCreatureState(record, careRules);
        }

        /// <summary>
        /// Chụp độ no và ngăn thức ăn hiện tại của một sinh vật, ví dụ khi đưa thú về bộ bài.
        /// Trả về null khi hệ thống chăm sóc chưa chạy.
        /// </summary>
        public CreatureSaveRecord CaptureCreature(string individualId, CreatureQualityRank rank)
        {
            if (string.IsNullOrEmpty(individualId) || simulation == null) return null;
            if (Application.isPlaying) simulation.AdvanceTo(ProductionSeconds);
            var view = simulation.Care.Read(individualId);
            var record = new CreatureSaveRecord { individualId = individualId, qualityRank = (int)rank,
                satiety = view != null ? view.Satiety : 100, status = view != null ? (int)view.Status : 0 };
            foreach (var stock in simulation.Food.Read(individualId))
                record.foods.Add(new FoodAmountRecord { resourceId = stock.ResourceId, amount = stock.Amount });
            PopulateIllnessSaveFields(record);
            return record;
        }

        /// <summary>
        /// Nạp lại độ no và thức ăn đã chụp bằng CaptureCreature, trước lần đồng bộ habitat kế tiếp.
        /// Sinh vật còn trạng thái trong phiên này thì giữ nguyên (CreatureCareService bỏ qua id đã có).
        /// </summary>
        public void RestoreCreature(CreatureSaveRecord record)
        {
            if (record == null || simulation == null || creatureCare == null ||
                !creatureCare.TryGetRules(out var careRules, out _)) return;
            RestoreCreatureState(record, careRules);
        }

        private void RestoreCreatureState(CreatureSaveRecord record, CreatureCareRules careRules)
        {
            if (record == null || string.IsNullOrEmpty(record.individualId)) return;
            var rank = Enum.IsDefined(typeof(CreatureQualityRank), record.qualityRank)
                ? (CreatureQualityRank)record.qualityRank : CreatureQualityRank.RankI;
            var status = Enum.IsDefined(typeof(CreatureHungerStatus), record.status)
                ? (CreatureHungerStatus)record.status : CreatureHungerStatus.Healthy;
            simulation.Care.RestoreState(record.individualId, rank, careRules, record.satiety, status);
            RestoreIllnessFromSaveRecord(record);
            if (record.foods == null) return;
            foreach (var food in record.foods)
                if (food != null) simulation.Food.RestoreAmount(record.individualId, food.resourceId, food.amount);
        }

        /// <summary>
        /// Cộng sản lượng cho quãng tắt game (giờ thật, tối đa 8 giờ) theo tỉ lệ sau khi đảo đã dựng xong.
        /// Độ no đứng yên khi tắt game, nên chỉ cộng hàng, không trừ no.
        /// </summary>
        public void AccrueOffline(double offlineSeconds)
        {
            if (ledger == null || simulation == null || !simulation.IsRunning) return;
            double seconds = Math.Min(MaxOfflineProductionSeconds, Math.Max(0, offlineSeconds));
            if (seconds <= 0) return;
            double now = ProductionSeconds;
            simulation.AdvanceTo(now);

            // Split offline production at active recovery milestones so creatures that finish Recovering
            // mid-offline contribute only AFTER recovery completes (0 new illness/contagion offline).
            double remaining = seconds;
            int safety = 0;
            while (remaining > 1e-6 && safety++ < 16)
            {
                double nextRecovery = illnessService != null ? illnessService.SecondsToNextRecoveryBoundary() : double.PositiveInfinity;
                double slice = Math.Min(remaining, nextRecovery);
                if (slice > 1e-6)
                    ledger.AccrueOffline(slice, now);

                bool anyRecovered = illnessService != null && illnessService.AdvanceOffline(slice);
                remaining -= slice;
                if (anyRecovered)
                {
                    simulation.RefreshRates();
                    WorldSaveSystem.MarkDirty();
                }
                else
                {
                    break;
                }
            }

            Debug.Log($"[LumiWorld Production] Đã cộng sản lượng cho {seconds / 60:0} phút tắt game.", this);
            PublishState();
        }

        public ResourceCollectionReceipt CollectHabitat(string habitatId) => string.IsNullOrWhiteSpace(habitatId) ?
            ResourceCollectionService.Failure(ResourceCollectionStatus.Unavailable, "Missing habitat ID.") : Collect(habitatId, null);
        public ResourceCollectionReceipt CollectResource(string habitatId, string resourceId) =>
            string.IsNullOrWhiteSpace(habitatId) || string.IsNullOrWhiteSpace(resourceId) ?
            ResourceCollectionService.Failure(ResourceCollectionStatus.Unavailable, "Missing habitat or resource ID.") : Collect(habitatId, resourceId);
        public ResourceCollectionReceipt CollectAll() => Collect(null, null);
        public ResourceCollectionReceipt CollectRecovery() => Collect(null, null, true);

        // Void entry point for a future Unity Button; all callers share the same command.
        [ContextMenu("Collect All To Inventory")]
        public void CollectAllToInventory() => CollectAll();

        private ResourceCollectionReceipt Collect(string habitatId, string resourceId, bool recoveryOnly = false)
        {
            if (collecting || feeding) return ResourceCollectionService.Failure(ResourceCollectionStatus.Busy, "Another action is in progress.");
            if (!Application.isPlaying || ledger == null || !isActiveAndEnabled)
                return ResourceCollectionService.Failure(ResourceCollectionStatus.Unavailable, "Resource collection is currently unavailable.");
            if (clock.IsPaused)
                return ResourceCollectionService.Failure(ResourceCollectionStatus.Unavailable, "Game is paused. Resume before collecting.");
            collecting = true;
            try
            {
                // Observe edits/topology first. Cached old rates settle before each mutation.
                if (SettingsChanged()) ApplySettingsChange();
                if (habitatManager != null && habitatManager.isActiveAndEnabled && habitatManager.IsConfigured)
                    habitatManager.RefreshNow();
                else simulation.Stop(ProductionSeconds);
                simulation.AdvanceTo(ProductionSeconds);
                if (inventory == null) inventory = ResourceInventory.Instance;
                IReadOnlyList<HabitatProductionState> sources = States;
                if (recoveryOnly)
                {
                    var recovery = new List<HabitatProductionState>();
                    foreach (var state in States) if (state.isRecovery) recovery.Add(state);
                    sources = recovery;
                }
                LastCollection = collectionService.Collect(sources, inventory, ResolveResource, habitatId, resourceId);
                Debug.Log("[LumiWorld Collect] " + LastCollection.Message + " Nhận " + LastCollection.TotalTransferred +
                    "; còn chờ " + LastCollection.TotalRemaining + ". Action=" + LastCollection.ActionId, this);
                foreach (var item in LastCollection.Items)
                    Debug.Log("[LumiWorld Collect] " + item.ResourceName + ": +" + item.Transferred +
                        "; còn " + item.Remaining + "; " + item.Reason, this);
                // Events see both final stock and final source buffers.
                if (LastCollection.TotalTransferred > 0)
                {
                    ApplyHybridHarvestBonuses(LastCollection, inventory);
                }
                PublishState();
                if (LastCollection.TotalTransferred > 0)
                {
                    AchievementManager.Instance?.ReportHarvest(LastCollection);
                    PersistAfterCollect();
                }
                var listeners = ResourcesCollected;
                if (listeners != null)
                    foreach (Action<ResourceCollectionReceipt> listener in listeners.GetInvocationList())
                        try { listener(LastCollection); }
                        catch (Exception exception) { Debug.LogException(exception, this); }
                return LastCollection;
            }
            finally { collecting = false; }
        }

        private void ApplyHybridHarvestBonuses(ResourceCollectionReceipt receipt, ResourceInventory targetInventory)
        {
            if (receipt == null || targetInventory == null || receipt.Items == null || receipt.Items.Count == 0) return;
            if (!HybridAuraResolver.TryGetActive(out var aura)) return;

            var harvestedHabitats = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < receipt.Items.Count; i++)
            {
                ResourceCollectionItem item = receipt.Items[i];
                if (item == null || item.Transferred <= 0 || string.IsNullOrEmpty(item.HabitatId)) continue;
                harvestedHabitats.Add(item.HabitatId);

                // Tropiflora Bountiful Harvest (x2 yield chance)
                float doubleChance = aura.GetDoubleHarvestChance(item.HabitatId);
                if (doubleChance > 0f && UnityEngine.Random.value < doubleChance)
                {
                    ResourceData baseRes = ResolveResource(item.ResourceId);
                    if (baseRes != null)
                    {
                        int extra = targetInventory.Add(baseRes, item.Transferred);
                        if (extra > 0)
                        {
                            Debug.Log($"<color=#9CE848>✦ [LumiWorld Bountiful Harvest] Tropiflora doubled {baseRes.resourceName} (+{extra})!</color>", this);
                        }
                    }
                }
            }

            // Epic & Legend Rare Harvest Drops (once per harvested biome)
            foreach (string habId in harvestedHabitats)
            {
                BiomeHybridAuraSummary summary = aura.GetBiomeSummary(habId);
                if (summary == null || summary.RareDrops == null || summary.RareDrops.Count == 0) continue;

                for (int r = 0; r < summary.RareDrops.Count; r++)
                {
                    RareDropRule rule = summary.RareDrops[r];
                    if (rule == null || string.IsNullOrEmpty(rule.ResourceId) || rule.Chance <= 0f) continue;
                    if (UnityEngine.Random.value >= rule.Chance) continue;

                    ResourceData rareRes = ResourceCatalog.Find(rule.ResourceId) ?? ResolveResource(rule.ResourceId);
                    if (rareRes == null) continue;

                    int added = targetInventory.Add(rareRes, 1);
                    if (added > 0)
                    {
                        Debug.Log($"<color=#FACC15>✦ [LumiWorld Rare Drop] {rule.SourceSpeciesName} granted +{added} {rareRes.resourceName}!</color>", this);
                        var rareListeners = RareDropAwarded;
                        if (rareListeners != null)
                            foreach (Action<string, ResourceData, int, string> listener in rareListeners.GetInvocationList())
                                try { listener(habId, rareRes, added, rule.SourceSpeciesName); }
                                catch (Exception ex) { Debug.LogException(ex, this); }
                    }
                }
            }
        }

        private ResourceData ResolveResource(string id)
        {
            if (creatureCare != null)
            {
                if (creatureCare.food != null && creatureCare.food.resourceID == id) return creatureCare.food;
                foreach (var food in creatureCare.additionalFoods ?? new List<CreatureFoodSettings>())
                    if (food?.resource != null && food.ResourceId == id) return food.resource;
            }
            var definition = HabitatEligibilityService.FindDefinition(habitatManager != null ? habitatManager.Catalog : null, id);
            var resource = definition != null && definition.resource != null ? definition.resource : ResourceCatalog.Find(id);
            if (resource == null && id != null) knownFoodResources.TryGetValue(id, out resource);
            return resource;
        }

        private void PublishState() { PublishSafely(ProductionChanged); PublishSafely(ResidentsChanged); }

        public CreatureCareView GetCareState(string individualId) => simulation?.Care.Read(individualId);

        /// <summary>
        /// Checks whether any creature on the loaded island currently has satiety below 99% (used by Island Guardians).
        /// </summary>
        public bool HasAnyHungryCreatureOnIsland(string catalogIslandId)
        {
            if (habitatManager == null || simulation == null || habitatManager.Habitats == null) return false;
            foreach (var habitat in habitatManager.Habitats)
            {
                if (habitat?.residents == null || CatalogIslandId(habitat.island) != catalogIslandId) continue;
                foreach (var resident in habitat.residents)
                {
                    if (resident == null || string.IsNullOrEmpty(resident.individualId)) continue;
                    var view = simulation.Care.Read(resident.individualId);
                    if (view != null && view.Satiety < 99.0) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Restores satiety to 100% for all creatures on one island (used by Island Guardians).
        /// </summary>
        public int RestoreSatietyForGuardian(string catalogIslandId)
        {
            if (habitatManager == null || simulation == null || habitatManager.Habitats == null) return 0;
            int restored = 0;
            foreach (var habitat in habitatManager.Habitats)
            {
                if (habitat?.residents == null || CatalogIslandId(habitat.island) != catalogIslandId) continue;
                foreach (var resident in habitat.residents)
                {
                    if (resident == null || string.IsNullOrEmpty(resident.individualId)) continue;
                    var view = simulation.Care.Read(resident.individualId);
                    if (view != null && view.Satiety < 99.5)
                    {
                        if (simulation.Care.ApplyFoodNutrition(resident.individualId, 100.0))
                            restored++;
                    }
                }
            }
            if (restored > 0) PublishState();
            return restored;
        }

        public IReadOnlyList<CreatureResidentView> GetResidents(string habitatId)
        {
            var result = new List<CreatureResidentView>();
            var habitat = habitatManager != null ? habitatManager.FindHabitat(habitatId) : null;
            if (habitat == null || simulation == null) return result;
            foreach (var resident in habitat.residents)
            {
                SpeciesMappingEntry mapping = null;
                habitatManager.Catalog?.speciesRegistry?.TryGetActiveBySpeciesId(resident.speciesId, out mapping);
                result.Add(new CreatureResidentView { HabitatId = habitatId, IndividualId = resident.individualId,
                    SpeciesId = resident.speciesId, Name = mapping?.displayName ?? resident.speciesId,
                    Avatar = mapping?.creatureCard != null ? mapping.creatureCard.cardImage : null,
                    Role = resident.role, Care = simulation.Care.Read(resident.individualId),
                    Illness = GetIllnessState(resident.individualId),
                    IsWorking = !clock.IsPaused && simulation.IsWorking(resident.individualId) });
            }
            return result;
        }

        public CreatureFeedPreview PreviewFeed(string habitatId, string individualId)
        {
            var preview = simulation?.PreviewFeed(habitatId, individualId) ?? new CreatureFeedPreview();
            var habitat = habitatManager != null ? habitatManager.FindHabitat(habitatId) : null;
            if (!Application.isPlaying || !isActiveAndEnabled || simulation == null)
            { preview.CanFeed = false; preview.Reason = "Production is not running."; }
            else if (habitatManager == null || !habitatManager.isActiveAndEnabled || !habitatManager.IsConfigured)
            { preview.CanFeed = false; preview.Reason = "Biomes are not ready yet."; }
            else if (!simulation.IsRunning) { preview.CanFeed = false; preview.Reason = Status; }
            else if (creatureCare == null || !creatureCare.TryGetRules(out _, out _) || !creatureCare.TryGetFoodRules(out _, out _))
            { preview.CanFeed = false; preview.Reason = "Invalid food settings."; }
            else if (clock.IsPaused) { preview.CanFeed = false; preview.Reason = "The game is paused."; }
            else if (habitat == null || !habitat.residents.Exists(r => r.individualId == individualId))
            { preview.CanFeed = false; preview.Reason = "This creature is no longer in this biome."; }
            return preview;
        }

        public bool TryFeed(string habitatId, string individualId, out string reason)
        {
            reason = "Another action is in progress.";
            if (feeding || collecting || applyingSettings) return false;
            if (!Application.isPlaying || !isActiveAndEnabled || simulation == null || habitatManager == null)
            { reason = "Production is not running."; return false; }
            feeding = true;
            try
            {
                if (SettingsChanged()) ApplySettingsChange();
                habitatManager.RefreshNow(); simulation.AdvanceTo(ProductionSeconds);
                var preview = PreviewFeed(habitatId, individualId);
                reason = preview.Reason; if (!preview.CanFeed) return false;
                bool fed = simulation.TryFeed(habitatId, individualId, out reason);
                if (fed)
                {
                    simulation.RefreshRates(); PublishState();
                    Debug.Log("[LumiWorld Care] " + individualId + ": " + reason, this);
                }
                return fed;
            }
            finally { feeding = false; }
        }

        // Explicit creature names avoid silently accepting old habitat IDs as pantry owners.
        public IReadOnlyList<CreatureFoodStock> GetCreatureFoodStocks(string individualId)
            => string.IsNullOrWhiteSpace(individualId) ? Array.Empty<CreatureFoodStock>() :
                simulation?.Food.Read(individualId) ?? Array.Empty<CreatureFoodStock>();
        public IReadOnlyList<CreatureFoodStock> GetAllCreatureFoodStocks()
            => simulation?.Food.Read() ?? Array.Empty<CreatureFoodStock>();
        public long GetCreatureFoodAmount(string individualId, string resourceId)
            => simulation?.Food.GetAmount(individualId, resourceId) ?? 0;
        public IReadOnlyList<CreatureFoodRule> FoodTypes => simulation?.FoodRules?.Foods ?? Array.Empty<CreatureFoodRule>();

        public CreatureFoodPreference GetFoodPreference(string speciesId, string foodId)
            => simulation?.FoodRules != null ? simulation.FoodRules.GetPreference(speciesId, foodId) : CreatureFoodPreference.Normal;

        public CreatureFoodChoice EvaluateFoodForSpecies(string speciesId, string foodId)
            => simulation?.FoodRules?.EvaluateFood(speciesId, foodId);

        public float FeedWarningThreshold => creatureCare != null ? creatureCare.autoFeedAtSatiety : 20f;

        public bool CanManualFeedState(CreatureCareView careState)
        {
            return careState != null && careState.Satiety < 99.99;
        }

        public bool TryManualFeed(string habitatId, string individualId, string foodId, out int unitsUsed, out CreatureFoodChoice choice, out string reason,
            int maxInventoryUnits = int.MaxValue)
        {
            unitsUsed = 0;
            choice = null;
            if (WorldLaunch.IsVisit)
            {
                reason = "Cannot feed creatures on another island.";
                return false;
            }
            if (!PrepareFoodCommand(out reason)) return false;
            feeding = true;
            try
            {
                SettleFoodCommand();
                var habitat = habitatManager.FindHabitat(habitatId);
                var resident = habitat?.residents?.Find(r => r.individualId == individualId);
                if (!simulation.IsRunning || creatureCare == null || simulation.FoodRules == null || habitat == null || resident == null)
                {
                    reason = "Creature or food rules unavailable.";
                    return false;
                }

                choice = simulation.FoodRules.EvaluateFood(resident.speciesId, foodId);
                if (choice == null)
                {
                    reason = "This creature cannot eat that food.";
                    return false;
                }

                var careState = simulation.Care.Read(individualId);
                if (careState == null || careState.Satiety >= 99.99)
                {
                    reason = "Already full (100 / 100).";
                    return false;
                }

                double deficit = Math.Max(0, 100.0 - careState.Satiety);
                int requiredUnits = (int)Math.Max(1, Math.Ceiling(deficit / choice.SatietyPerUnit - 1e-9));
                long existingPantry = simulation.Food.GetAmount(individualId, foodId);
                int depositNeeded = (int)Math.Max(0, requiredUnits - existingPantry);
                int inventoryStock = Inventory != null ? Inventory.GetAmount(foodId) : 0;
                int depositAmount = Math.Min(depositNeeded, Math.Min(inventoryStock, Math.Max(0, maxInventoryUnits)));

                if (existingPantry <= 0 && depositAmount <= 0)
                {
                    reason = "Out of food in Inventory.";
                    return false;
                }

                if (depositAmount > 0)
                {
                    if (!CreatureFoodTransferService.Deposit(Inventory, simulation.Food, simulation.FoodRules,
                        habitatId, individualId, foodId, depositAmount, out reason))
                    {
                        return false;
                    }
                    unitsUsed = (int)Math.Min(requiredUnits, existingPantry + depositAmount);
                }
                else
                {
                    unitsUsed = (int)Math.Min(existingPantry, requiredUnits);
                }

                LastFeedCareGained = 0;
                trackingManualFeedCare = true;
                bool started;
                try
                {
                    started = simulation.TryFeed(habitatId, individualId, out _, foodId, allowDisliked: true);
                }
                finally
                {
                    trackingManualFeedCare = false;
                }
                if (started)
                {
                    PublishState();
                }

                string careSuffix = LastFeedCareGained > 0 ? $" (+{LastFeedCareGained} Care)" : string.Empty;
                reason = choice.Preference == CreatureFoodPreference.Favorite
                    ? $"Loves it! Fed {unitsUsed}{careSuffix}"
                    : choice.Preference == CreatureFoodPreference.Disliked
                        ? $"Dislikes it (0.5x). Fed {unitsUsed}"
                        : $"Fed {unitsUsed}{careSuffix}";
                return true;
            }
            finally { feeding = false; }
        }

        // Deposit is all-or-nothing; withdrawal returns as much as Warehouse can accept.
        public bool DepositCreatureFood(string habitatId, string individualId, string resourceId, int amount, out string reason)
        {
            // Đảo đang xem của người khác: không cho thú của họ ăn bằng kho của người xem
            if (WorldLaunch.IsVisit)
            {
                reason = "You can't feed creatures on another player's island.";
                return false;
            }
            if (!PrepareFoodCommand(out reason)) return false;
            feeding = true;
            try
            {
                SettleFoodCommand();
                if (!simulation.IsRunning || creatureCare == null || !creatureCare.TryGetFoodRules(out _, out _) ||
                    !habitatManager.isActiveAndEnabled || habitatManager.FindHabitat(habitatId) == null)
                { reason = "Food or biome is unavailable."; return false; }
                bool done = CreatureFoodTransferService.Deposit(Inventory, simulation.Food, simulation.FoodRules,
                    habitatId, individualId, resourceId, amount, out reason);
                if (done) { simulation.RefreshActivity(); PublishState(); }
                return done;
            }
            finally { feeding = false; }
        }
        // Ownership is enough to withdraw, including stock whose creature has left the map.
        public int WithdrawCreatureFood(string individualId, string resourceId, int amount, out string reason)
        {
            if (!PrepareFoodCommand(out reason)) return 0;
            feeding = true;
            try
            {
                SettleFoodCommand();
                int transferred = CreatureFoodTransferService.Withdraw(Inventory, simulation.Food,
                    ResolveResource(resourceId), individualId, amount, out reason);
                if (transferred > 0) PublishState();
                return transferred;
            }
            finally { feeding = false; }
        }
        private bool PrepareFoodCommand(out string reason)
        {
            reason = "Another action is in progress.";
            if (feeding || collecting || applyingSettings) return false;
            if (!Application.isPlaying || !isActiveAndEnabled || simulation == null || habitatManager == null)
            { reason = "Production is not running."; return false; }
            if (clock.IsPaused) { reason = "The game is paused."; return false; }
            return true;
        }
        private void SettleFoodCommand()
        {
            if (SettingsChanged()) ApplySettingsChange();
            habitatManager.RefreshNow(); simulation.AdvanceTo(ProductionSeconds);
        }

        private void PublishSafely(Action listeners)
        {
            if (listeners == null) return;
            foreach (Action listener in listeners.GetInvocationList())
                try { listener(); }
                catch (Exception exception) { Debug.LogException(exception, this); }
        }

        [ContextMenu("Log Production Summary")]
        public void LogSummary()
        {
            SettleNow();
            Debug.Log("[LumiWorld Production] " + Status, this);
            foreach (var state in States)
            {
                Debug.Log("[LumiWorld Production] Habitat " + state.habitatId + (state.isRecovery ? " (recovery)" : ""), this);
                foreach (var rate in state.rates)
                    Debug.Log("[LumiWorld Production] " + rate.resourceId + ": " + rate.unitsPerMinute.ToString("0.###") +
                        "/phút; " + rate.reason, this);
                foreach (var buffer in state.buffers)
                    Debug.Log("[LumiWorld Production] Buffer " + buffer.resourceId + ": " + buffer.amount +
                        "; phần lẻ=" + buffer.fractionalCarry.ToString("0.###"), this);
            }
        }

        private void OnApplicationPause(bool paused) { if (ledger != null) SettleNow(); }
        private void OnApplicationFocus(bool focused) { if (ledger != null) SettleNow(); }
        private void OnPauseChanged(bool paused)
        {
            // Settle the last active segment first, then prevent new bites while paused.
            SettleNow();
            if (simulation != null)
            {
                simulation.AutoFeedingEnabled = !paused;
                if (!paused) { simulation.RefreshActivity(); PublishState(); }
            }
        }

        private void OnGlobalDayNightPhaseChanged(DayNightPhase previous, DayNightPhase current, bool manual)
        {
            if (!Application.isPlaying || ledger == null || simulation == null || habitatManager == null) return;
            // Settle elapsed production at the previous phase rates before toggling Solumbra Active/Dormant multipliers.
            simulation.AdvanceTo(ProductionSeconds);
            Synchronize();
        }

        private void OnFoodConsumed(string individualId, string speciesId, string foodId, int unitsConsumed)
        {
            if (!Application.isPlaying || WorldLaunch.IsVisit || unitsConsumed <= 0) return;
            if (!CreatureCareManager.HasInstance && CreatureCareManager.Instance == null) return;

            var choice = simulation?.FoodRules?.EvaluateFood(speciesId, foodId);
            CreatureFoodPreference preference = choice != null ? choice.Preference : CreatureFoodPreference.Normal;
            int gained = CreatureCareManager.Instance.GrantCareFromFeeding(individualId, speciesId, foodId, preference, unitsConsumed);
            if (trackingManualFeedCare && gained > 0)
                LastFeedCareGained += gained;
        }

        private void OnDisable()
        {
            TeardownIllnessService();
            if (simulation != null) simulation.FoodConsumed -= OnFoodConsumed;
            if (Application.isPlaying && clock != null) simulation?.Stop(ProductionSeconds);
            if (timeRuntime != null) timeRuntime.PauseChanged -= OnPauseChanged;
            if (dayNightRuntime != null)
            {
                dayNightRuntime.PhaseChanged -= OnGlobalDayNightPhaseChanged;
                dayNightRuntime = null;
            }
            if (subscribed && habitatManager != null)
            {
                habitatManager.BeforeStateChanged -= BeforeHabitatChange;
                habitatManager.HabitatsChanged -= Synchronize;
            }
            subscribed = false;
            if (instance == this) instance = null;
        }
    }
}
