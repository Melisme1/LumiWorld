using System;
using System.Collections.Generic;
using UnityEngine;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Computes active Epic/Legend hybrid effects across formed biomes, including 1-Biome Adjacency
    /// Aura coverage for Legend creatures, single-Apex-per-biome resolution, and clean query APIs
    /// for Disaster, Care, Production, Order Board, Biome HUD, and VFX.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HybridAuraResolver : MonoBehaviour, IHybridAuraQueryService
    {
        private static HybridAuraResolver instance;
        public static HybridAuraResolver Instance => instance != null ? instance : (instance = FindAnyObjectByType<HybridAuraResolver>());

        [SerializeField] private HabitatRuntimeManager habitatManager;
        [SerializeField] private HybridPassiveCatalog passiveCatalog;

        private readonly List<ActiveHybridEffectViewModel> allEffects = new List<ActiveHybridEffectViewModel>();
        private readonly Dictionary<string, BiomeHybridAuraSummary> summariesByHabitat = new Dictionary<string, BiomeHybridAuraSummary>(StringComparer.Ordinal);
        private readonly Dictionary<HexCoordinates, string> hexToFormedHabitatId = new Dictionary<HexCoordinates, string>();
        private readonly HashSet<string> activeRareDropResourceIds = new HashSet<string>(StringComparer.Ordinal);

        private float cachedVipOrderWeightBonus;
        private float cachedStarterOrderCoinBonus;
        private float cachedOrderRefillMultiplier = 1f;
        private bool subscribed;

        public event Action OnActiveHybridEffectsChanged;
        public IReadOnlyList<ActiveHybridEffectViewModel> AllEffects => allEffects;
        public HybridPassiveCatalog PassiveCatalog => passiveCatalog != null ? passiveCatalog : (passiveCatalog = HybridPassiveCatalog.LoadOrDefault());

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => instance = null;

        public static bool TryGetActive(out HybridAuraResolver resolver)
        {
            resolver = Instance;
            return resolver != null && resolver.isActiveAndEnabled;
        }

        public static HybridAuraResolver EnsureFor(HabitatRuntimeManager manager)
        {
            if (manager == null) return null;
            HybridAuraResolver resolver = manager.GetComponent<HybridAuraResolver>();
            if (resolver == null) resolver = manager.gameObject.AddComponent<HybridAuraResolver>();
            resolver.Bind(manager);
            return resolver;
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(this);
                return;
            }
            instance = this;
            if (habitatManager == null) habitatManager = GetComponent<HabitatRuntimeManager>();
            if (passiveCatalog == null) passiveCatalog = HybridPassiveCatalog.LoadOrDefault();
        }

        private void OnEnable()
        {
            if (!Application.isPlaying) return;
            instance = this;
            if (habitatManager == null) habitatManager = GetComponent<HabitatRuntimeManager>();
            Bind(habitatManager);
        }

        private void OnDisable()
        {
            if (subscribed && habitatManager != null)
            {
                habitatManager.HabitatsChanged -= RebuildNow;
            }
            subscribed = false;
        }

        private void OnDestroy()
        {
            if (subscribed && habitatManager != null)
            {
                habitatManager.HabitatsChanged -= RebuildNow;
            }
            subscribed = false;
            if (instance == this) instance = null;
        }

        public void Bind(HabitatRuntimeManager manager)
        {
            if (manager == null) return;
            if (habitatManager != manager && subscribed && habitatManager != null)
            {
                habitatManager.HabitatsChanged -= RebuildNow;
                subscribed = false;
            }

            habitatManager = manager;
            if (Application.isPlaying && !subscribed)
            {
                habitatManager.HabitatsChanged += RebuildNow;
                subscribed = true;
                RebuildNow();
            }
        }

        public void RebuildNow()
        {
            allEffects.Clear();
            summariesByHabitat.Clear();
            hexToFormedHabitatId.Clear();
            activeRareDropResourceIds.Clear();
            cachedVipOrderWeightBonus = 0f;
            cachedStarterOrderCoinBonus = 0f;
            cachedOrderRefillMultiplier = 1f;

            if (habitatManager == null || habitatManager.Habitats == null)
            {
                OnActiveHybridEffectsChanged?.Invoke();
                return;
            }

            HybridPassiveCatalog catalog = PassiveCatalog;
            HexWorldGenerator worldGen = FindAnyObjectByType<HexWorldGenerator>();

            // 1. Index all formed biomes by (islandId, hex) and initialize summaries.
            var formedById = new Dictionary<string, HabitatState>(StringComparer.Ordinal);
            var hexByIsland = new Dictionary<string, Dictionary<HexCoordinates, string>>(StringComparer.Ordinal);

            IReadOnlyList<HabitatState> habitats = habitatManager.Habitats;
            for (int i = 0; i < habitats.Count; i++)
            {
                HabitatState h = habitats[i];
                if (h == null || !h.IsFormedBiome || string.IsNullOrEmpty(h.habitatId)) continue;

                formedById[h.habitatId] = h;
                summariesByHabitat[h.habitatId] = new BiomeHybridAuraSummary { HabitatId = h.habitatId };

                string islandKey = h.islandId ?? string.Empty;
                if (!hexByIsland.TryGetValue(islandKey, out var map))
                {
                    map = new Dictionary<HexCoordinates, string>();
                    hexByIsland[islandKey] = map;
                }

                if (h.members == null) continue;
                for (int m = 0; m < h.members.Count; m++)
                {
                    HabitatHexMember member = h.members[m];
                    if (member == null) continue;
                    map[member.hex] = h.habitatId;
                    hexToFormedHabitatId[member.hex] = h.habitatId;
                }
            }

            // 2. Compute 1-Biome adjacency graph between formed biomes on the same island.
            var adjacentBiomes = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            foreach (var pair in formedById)
            {
                HabitatState h = pair.Value;
                var neighbors = new HashSet<string>(StringComparer.Ordinal);
                adjacentBiomes[h.habitatId] = neighbors;

                string islandKey = h.islandId ?? string.Empty;
                if (!hexByIsland.TryGetValue(islandKey, out var map) || h.members == null) continue;

                for (int m = 0; m < h.members.Count; m++)
                {
                    HabitatHexMember member = h.members[m];
                    if (member == null) continue;
                    for (int dir = 0; dir < 6; dir++)
                    {
                        HexCoordinates adjHex = member.hex.GetNeighbor(dir);
                        if (map.TryGetValue(adjHex, out string neighborHabId) &&
                            !string.IsNullOrEmpty(neighborHabId) &&
                            neighborHabId != h.habitatId)
                        {
                            neighbors.Add(neighborHabId);
                        }
                    }
                }
            }

            // 3. Evaluate Epic/Legend residents per formed biome (enforcing single active Apex per biome).
            foreach (var pair in formedById)
            {
                HabitatState h = pair.Value;
                if (h.residents == null || h.residents.Count == 0) continue;

                var apexCandidates = new List<(HabitatResident resident, HybridPassiveDefinition def, bool onPrimary)>();
                for (int r = 0; r < h.residents.Count; r++)
                {
                    HabitatResident resident = h.residents[r];
                    if (resident == null || string.IsNullOrEmpty(resident.speciesId)) continue;
                    if (!catalog.TryFind(resident.speciesId, out HybridPassiveDefinition def)) continue;
                    if (def.rarity != CardRarity.Epic && def.rarity != CardRarity.Legend) continue;

                    bool onPrimary = !def.requiresPrimaryBiome || h.affinity == def.primaryAffinity;
                    apexCandidates.Add((resident, def, onPrimary));
                }

                if (apexCandidates.Count == 0) continue;

                // Deterministic tie-break if a Starter merge combined two clusters: Legend > Epic, Primary > Secondary, earliest ID.
                apexCandidates.Sort((a, b) =>
                {
                    int cmp = ((int)b.def.rarity).CompareTo((int)a.def.rarity);
                    if (cmp != 0) return cmp;
                    cmp = b.onPrimary.CompareTo(a.onPrimary);
                    if (cmp != 0) return cmp;
                    return string.CompareOrdinal(a.resident.individualId, b.resident.individualId);
                });

                for (int idx = 0; idx < apexCandidates.Count; idx++)
                {
                    var item = apexCandidates[idx];
                    bool suppressed = idx > 0;
                    bool isActive = !suppressed && item.onPrimary;

                    var affectedIds = new List<string>();
                    if (isActive)
                    {
                        affectedIds.Add(h.habitatId);
                        if (item.def.affectsAdjacentBiomes && adjacentBiomes.TryGetValue(h.habitatId, out var neighbors))
                        {
                            foreach (string nId in neighbors) affectedIds.Add(nId);
                        }
                    }

                    var vm = new ActiveHybridEffectViewModel
                    {
                        IndividualId = item.resident.individualId,
                        SpeciesId = item.def.speciesId,
                        DisplayName = item.def.displayName,
                        Tier = item.def.rarity,
                        PrimaryAffinity = item.def.primaryAffinity,
                        HostHabitatId = h.habitatId,
                        HostAffinity = h.affinity,
                        IsEffectActive = isActive,
                        IsSuppressedByDuplicateApex = suppressed,
                        AffectedHabitatIds = affectedIds,
                        EffectTitle = item.def.effectTitle,
                        EffectShortDesc = item.def.effectShortDesc,
                        RareDropResourceId = item.def.rareDropResourceId,
                        RareDropDisplayName = item.def.rareDropDisplayName,
                        RareDropChance = item.def.rareDropChance,
                        Theme = item.def.vfxTheme,
                        HostWorldPosition = ResolveHabitatWorldCenter(h, item.resident.homeHex, worldGen)
                    };

                    allEffects.Add(vm);

                    // Primary resident entry shown in Host Biome HUD (even if inactive on Secondary, so HUD guides the player).
                    if (idx == 0 && summariesByHabitat.TryGetValue(h.habitatId, out BiomeHybridAuraSummary hostSummary))
                    {
                        hostSummary.ResidentEffect = vm;
                    }

                    if (!isActive) continue;

                    // Global / Island Order Board bonuses (non-stacking max per species effect).
                    if (item.def.vipOrderChanceBonus > 0f)
                        cachedVipOrderWeightBonus = Mathf.Max(cachedVipOrderWeightBonus, item.def.vipOrderChanceBonus);
                    if (item.def.starterOrderCoinBonus > 0f)
                        cachedStarterOrderCoinBonus = Mathf.Max(cachedStarterOrderCoinBonus, item.def.starterOrderCoinBonus);
                    if (item.def.orderRefillCooldownMultiplier > 0f && item.def.orderRefillCooldownMultiplier < 1f)
                        cachedOrderRefillMultiplier = Mathf.Min(cachedOrderRefillMultiplier, item.def.orderRefillCooldownMultiplier);
                    if (!string.IsNullOrEmpty(item.def.rareDropResourceId))
                        activeRareDropResourceIds.Add(item.def.rareDropResourceId);

                    // Apply biome effects across Host (+ 1-Biome Neighbors for Legend).
                    for (int a = 0; a < affectedIds.Count; a++)
                    {
                        string targetHabId = affectedIds[a];
                        if (!summariesByHabitat.TryGetValue(targetHabId, out BiomeHybridAuraSummary summary)) continue;

                        if (targetHabId != h.habitatId)
                        {
                            summary.NeighborLegendEffects.Add(vm);
                        }

                        if (item.def.blocksDisease) summary.BlocksDisease = true;
                        if (item.def.hungerDecayMultiplier > 0f && item.def.hungerDecayMultiplier < summary.HungerDecayMultiplier)
                            summary.HungerDecayMultiplier = item.def.hungerDecayMultiplier;

                        // Non-stacking highest bonus per effect type to prevent runaway economy scaling.
                        if (item.def.productionSpeedBonus > 0f)
                        {
                            float candidateMult = 1f + item.def.productionSpeedBonus;
                            if (candidateMult > summary.ProductionSpeedMultiplier)
                                summary.ProductionSpeedMultiplier = candidateMult;
                        }

                        if (item.def.doubleHarvestChance > summary.DoubleHarvestChance)
                            summary.DoubleHarvestChance = item.def.doubleHarvestChance;

                        if (item.def.blockedDisasters != null)
                        {
                            for (int d = 0; d < item.def.blockedDisasters.Count; d++)
                            {
                                DisasterKind dk = item.def.blockedDisasters[d];
                                if (!summary.BlockedDisasters.ContainsKey(dk))
                                    summary.BlockedDisasters[dk] = vm;
                            }
                        }

                        if (!string.IsNullOrEmpty(item.def.rareDropResourceId) && item.def.rareDropChance > 0f)
                        {
                            bool alreadyListed = false;
                            for (int rd = 0; rd < summary.RareDrops.Count; rd++)
                            {
                                if (string.Equals(summary.RareDrops[rd].ResourceId, item.def.rareDropResourceId, StringComparison.Ordinal))
                                {
                                    alreadyListed = true;
                                    break;
                                }
                            }
                            if (!alreadyListed)
                            {
                                summary.RareDrops.Add(new RareDropRule(
                                    item.def.rareDropResourceId,
                                    item.def.rareDropDisplayName,
                                    item.def.rareDropChance,
                                    item.def.displayName));
                            }
                        }
                    }
                }
            }

            OnActiveHybridEffectsChanged?.Invoke();
        }

        public BiomeHybridAuraSummary GetBiomeSummary(string habitatId)
        {
            if (string.IsNullOrEmpty(habitatId)) return null;
            return summariesByHabitat.TryGetValue(habitatId, out BiomeHybridAuraSummary summary) ? summary : null;
        }

        public BiomeHybridAuraSummary GetBiomeSummaryAtHex(HexCoordinates hex)
        {
            if (hexToFormedHabitatId.TryGetValue(hex, out string habitatId))
                return GetBiomeSummary(habitatId);
            return null;
        }

        public bool TryGetActiveBlocker(string habitatId, DisasterKind kind, out ActiveHybridEffectViewModel blocker)
        {
            blocker = null;
            BiomeHybridAuraSummary summary = GetBiomeSummary(habitatId);
            return summary != null && summary.BlockedDisasters.TryGetValue(kind, out blocker) && blocker != null;
        }

        public bool TryBlockDisasterAtHex(DisasterKind kind, HexCoordinates hex, out ActiveHybridEffectViewModel blocker)
        {
            blocker = null;
            if (!hexToFormedHabitatId.TryGetValue(hex, out string habitatId)) return false;
            return TryGetActiveBlocker(habitatId, kind, out blocker);
        }

        public float GetHungerDecayMultiplier(string habitatId)
        {
            BiomeHybridAuraSummary summary = GetBiomeSummary(habitatId);
            return summary != null ? Mathf.Clamp(summary.HungerDecayMultiplier, 0.25f, 1f) : 1f;
        }

        public float GetProductionSpeedMultiplier(string habitatId)
        {
            BiomeHybridAuraSummary summary = GetBiomeSummary(habitatId);
            return summary != null ? Mathf.Max(1f, summary.ProductionSpeedMultiplier) : 1f;
        }

        public float GetDoubleHarvestChance(string habitatId)
        {
            BiomeHybridAuraSummary summary = GetBiomeSummary(habitatId);
            return summary != null ? Mathf.Clamp01(summary.DoubleHarvestChance) : 0f;
        }

        public void GetActiveOrderBonuses(out float vipWeightBonus, out float starterCoinBonus, out float refillMultiplier)
        {
            vipWeightBonus = cachedVipOrderWeightBonus;
            starterCoinBonus = cachedStarterOrderCoinBonus;
            refillMultiplier = Mathf.Clamp(cachedOrderRefillMultiplier, 0.25f, 1f);
        }

        public IReadOnlyCollection<string> GetActiveRareDropResourceIds() => activeRareDropResourceIds;

        public bool TryGetDefinition(string speciesIdOrKey, out HybridPassiveDefinition def)
        {
            return PassiveCatalog.TryFind(speciesIdOrKey, out def);
        }

        public List<Vector3> GetAffectedBiomeTilePositions(string hostHabitatId)
        {
            var positions = new List<Vector3>();
            if (habitatManager == null || habitatManager.Habitats == null) return positions;
            HexWorldGenerator worldGen = FindAnyObjectByType<HexWorldGenerator>();
            if (worldGen == null || worldGen.MapTiles == null) return positions;

            ActiveHybridEffectViewModel hostEffect = null;
            for (int i = 0; i < allEffects.Count; i++)
            {
                if (allEffects[i].HostHabitatId == hostHabitatId && allEffects[i].IsEffectActive)
                {
                    hostEffect = allEffects[i];
                    break;
                }
            }
            if (hostEffect == null || hostEffect.AffectedHabitatIds == null) return positions;

            var targetSet = new HashSet<string>(hostEffect.AffectedHabitatIds, StringComparer.Ordinal);
            foreach (HabitatState h in habitatManager.Habitats)
            {
                if (h == null || !targetSet.Contains(h.habitatId) || h.members == null) continue;
                foreach (HabitatHexMember m in h.members)
                {
                    if (m != null && worldGen.MapTiles.TryGetValue(m.hex, out GameObject tile) && tile != null)
                    {
                        positions.Add(tile.transform.position);
                    }
                }
            }
            return positions;
        }

        public static bool IsEpicOrLegendCard(CardData card)
        {
            if (card == null) return false;
            if (card.rarity == CardRarity.Epic || card.rarity == CardRarity.Legend) return true;
            if (card.animalSpeciesData != null && HybridPassiveCatalog.LoadOrDefault().TryFind(card.animalSpeciesData.speciesID, out var def))
                return def.rarity == CardRarity.Epic || def.rarity == CardRarity.Legend;
            return false;
        }

        public static bool IsEpicOrLegendSpecies(string speciesId, SpeciesMappingRegistry registry = null)
        {
            if (string.IsNullOrWhiteSpace(speciesId)) return false;
            if (HybridPassiveCatalog.LoadOrDefault().TryFind(speciesId, out var def))
                return def.rarity == CardRarity.Epic || def.rarity == CardRarity.Legend;
            if (registry != null && registry.TryGetActiveBySpeciesId(speciesId, out var entry) && entry?.creatureCard != null)
                return entry.creatureCard.rarity == CardRarity.Epic || entry.creatureCard.rarity == CardRarity.Legend;
            return false;
        }

        private static Vector3 ResolveHabitatWorldCenter(HabitatState habitat, HexCoordinates residentHex, HexWorldGenerator worldGen)
        {
            if (worldGen != null && worldGen.MapTiles != null)
            {
                if (worldGen.MapTiles.TryGetValue(residentHex, out GameObject residentTile) && residentTile != null)
                    return residentTile.transform.position;

                if (habitat != null && habitat.members != null && habitat.members.Count > 0)
                {
                    Vector3 sum = Vector3.zero;
                    int count = 0;
                    for (int i = 0; i < habitat.members.Count; i++)
                    {
                        if (worldGen.MapTiles.TryGetValue(habitat.members[i].hex, out GameObject tile) && tile != null)
                        {
                            sum += tile.transform.position;
                            count++;
                        }
                    }
                    if (count > 0) return sum / count;
                }
            }
            return Vector3.zero;
        }
    }
}
