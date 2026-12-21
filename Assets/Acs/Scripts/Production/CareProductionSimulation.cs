using System;
using System.Collections.Generic;

namespace LumiWorld.Acs
{
    // Coordinates existing ledger and time-based care at the exact next gameplay boundary.
    // Unity supplies GameClock.GameSeconds. No UI, Unity clock or inventory mutation here.
    public sealed class CareProductionSimulation
    {
        public ProductionLedger Ledger { get; }
        public CreatureCareService Care { get; }
        public CreatureFoodStore Food { get; } = new CreatureFoodStore();
        public CreatureFoodRules FoodRules { get; private set; }
        public event Action<string, string, string, int> FoodConsumed;
        public bool AutoFeedingEnabled { get; set; } = true;
        private CreatureCareRules rules;
        private List<HabitatState> habitats = new List<HabitatState>();
        private Func<HabitatState, List<ProductionSlotRate>> buildRates;
        private Func<string, bool> externalCanProduce;
        private Func<double> externalNextBoundarySeconds;
        private Action<double> externalAdvanceTo;
        private Func<long> externalRevision;
        private readonly Dictionary<string, string> manualFeedFoodByIndividual = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly HashSet<string> manualFeedRequested = new HashSet<string>(StringComparer.Ordinal);
        private bool producing;
        public bool IsRunning => producing;
        public CareProductionSimulation(ProductionLedger ledger, double gameSeconds)
        { Ledger = ledger ?? throw new ArgumentNullException(nameof(ledger)); Care = new CreatureCareService(gameSeconds); }

        /// <summary>
        /// Optional decoupled production/boundary gate (e.g. CreatureIllnessService) so recovery boundaries
        /// split production ledger settlement accurately without coupling CareProductionSimulation to illness rules.
        /// </summary>
        public void ConfigureExternalStatusGate(
            Func<string, bool> canProduce,
            Func<double> nextBoundarySeconds,
            Action<double> advanceTo,
            Func<long> revision)
        {
            externalCanProduce = canProduce;
            externalNextBoundarySeconds = nextBoundarySeconds;
            externalAdvanceTo = advanceTo;
            externalRevision = revision;
        }

        public void Synchronize(IReadOnlyList<HabitatState> current, CreatureCareRules rules,
            Func<HabitatState, List<ProductionSlotRate>> rateFactory, double gameSeconds, CreatureFoodRules foods = null,
            Func<string, double> hungerDecayResolver = null)
        {
            AdvanceTo(gameSeconds); // Previous topology, ranks, config and cached rates.
            habitats = CopyHabitats(current);
            this.rules = rules;
            FoodRules = foods;
            Food.Synchronize(habitats);
            foreach (var habitat in habitats)
            {
                double decayMultiplier = hungerDecayResolver != null ? hungerDecayResolver(habitat.habitatId) : 1d;
                foreach (var resident in habitat.residents)
                    Care.Register(resident.individualId, resident.qualityRank, rules, resident.speciesId, decayMultiplier);
            }
            buildRates = rateFactory; producing = true;
            PrepareEating(); RefreshRates();
        }
        public void Stop(double gameSeconds)
        { AdvanceTo(gameSeconds); producing = false; Ledger.Stop(gameSeconds); }
        public void RefreshRates()
        {
            if (producing) Ledger.Synchronize(habitats, buildRates, Care.GameSeconds);
            else Ledger.Stop(Care.GameSeconds);
        }
        public bool IsWorking(string id) => WorkingIndividuals(out _).Contains(id);

        public CreatureFeedPreview PreviewFeed(string habitatId, string individualId, string preferredFoodId = null, bool allowDisliked = false)
        {
            var resident = FindResident(habitatId, individualId);
            var choice = resident == null ? null : ChooseFood(resident, preferredFoodId, allowDisliked);
            return CreatureFeedingService.Preview(resident == null ? null : Care.Read(individualId), choice,
                choice == null ? 0 : Food.GetAmount(individualId, choice.ResourceId), rules?.FoodUnitsPerSecond ?? 10);
        }
        public bool TryFeed(string habitatId, string individualId, out string reason, string preferredFoodId = null, bool allowDisliked = false)
        {
            var preview = PreviewFeed(habitatId, individualId, preferredFoodId, allowDisliked); reason = preview.Reason;
            if (!producing || !AutoFeedingEnabled)
            { reason = "Hệ thống cho ăn đang dừng."; return false; }
            if (!preview.CanFeed) return false;
            manualFeedRequested.Add(individualId);
            if (!string.IsNullOrEmpty(preferredFoodId))
                manualFeedFoodByIndividual[individualId] = preferredFoodId;
            RefreshActivity(); reason = "Đã cho ăn từ ngăn thức ăn riêng."; return true;
        }
        public void RefreshActivity()
        {
            long revision = Care.Revision;
            PrepareEating();
            // Explicit commands may already have changed a resident's status before this call.
            if (producing || revision != Care.Revision) RefreshRates();
        }
        private HabitatResident FindResident(string habitatId, string id)
        { return habitats.Find(h => h.habitatId == habitatId)?.residents.Find(r => r.individualId == id); }
        private CreatureFoodChoice ChooseFood(HabitatResident resident, string preferredFoodId = null, bool allowDislikedFallback = false)
            => FoodRules?.Choose(resident.speciesId, id => Food.GetAmount(resident.individualId, id), preferredFoodId, allowDislikedFallback);

        private void PrepareEating()
        {
            if (!producing || !AutoFeedingEnabled || FoodRules == null) return;
            foreach (var habitat in habitats)
            {
                foreach (var resident in habitat.residents)
                {
                    string id = resident.individualId;
                    bool isManual = manualFeedRequested.Remove(id);
                    manualFeedFoodByIndividual.TryGetValue(id, out string manualFoodId);
                    manualFeedFoodByIndividual.Remove(id);

                    var state = Care.Read(id);
                    if (state == null || state.Satiety >= 100 - 1e-8) continue;
                    if (!isManual && state.Status == CreatureHungerStatus.Healthy && state.Satiety > rules.AutoFeedAtSatiety + 1e-8) continue;

                    Dictionary<string, int> consumed = null;
                    while (state != null && state.Satiety < 100 - 1e-8)
                    {
                        var food = ChooseFood(resident, isManual ? manualFoodId : null, allowDislikedFallback: isManual);
                        if (food == null) break;
                        if (!Food.TryTake(id, food.ResourceId, 1)) break;
                        try
                        {
                            if (!Care.ApplyFoodNutrition(id, food.SatietyPerUnit))
                            {
                                Food.TryAdd(id, food.ResourceId, 1);
                                break;
                            }
                            consumed ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                            consumed[food.ResourceId] = (consumed.TryGetValue(food.ResourceId, out int count) ? count : 0) + 1;
                        }
                        catch { Food.TryAdd(id, food.ResourceId, 1); throw; }
                        state = Care.Read(id);
                    }

                    if (consumed != null && FoodConsumed != null)
                    {
                        foreach (var kvp in consumed)
                            FoodConsumed.Invoke(id, resident.speciesId, kvp.Key, kvp.Value);
                    }
                }
            }
        }

        private double SecondsToAutoFeed(ISet<string> workers)
        {
            double result = double.PositiveInfinity;
            if (!producing || !AutoFeedingEnabled || FoodRules == null) return result;
            foreach (var habitat in habitats)
                foreach (var resident in habitat.residents)
                {
                    if (!workers.Contains(resident.individualId) || ChooseFood(resident) == null) continue;
                    var state = Care.Read(resident.individualId);
                    if (state.Status == CreatureHungerStatus.Healthy && state.Satiety > rules.AutoFeedAtSatiety)
                        result = Math.Min(result, (state.Satiety - rules.AutoFeedAtSatiety) * state.HungerThresholdSeconds / 100);
                }
            return result;
        }

        public void AdvanceTo(double gameSeconds)
        {
            if (double.IsNaN(gameSeconds) || double.IsInfinity(gameSeconds) || gameSeconds < Care.GameSeconds)
                throw new ArgumentOutOfRangeException(nameof(gameSeconds));
            long initialRevision = Care.Revision;
            long initialExtRevision = externalRevision != null ? externalRevision() : 0;
            externalAdvanceTo?.Invoke(Care.GameSeconds);
            PrepareEating();
            if (Care.Revision != initialRevision || (externalRevision != null && externalRevision() != initialExtRevision)) RefreshRates();
            while (Care.GameSeconds < gameSeconds)
            {
                var workers = WorkingIndividuals(out double toCapacity);
                double extBoundary = externalNextBoundarySeconds != null ? externalNextBoundarySeconds() : double.PositiveInfinity;
                double seconds = Math.Min(gameSeconds - Care.GameSeconds,
                    Math.Min(extBoundary, Math.Min(SecondsToAutoFeed(workers), Math.Min(toCapacity, Care.SecondsToNextBoundary(workers)))));
                // Numerical tolerance only; prevents a sub-ulp boundary from stalling the loop.
                double next = Math.Min(gameSeconds, Care.GameSeconds + Math.Max(seconds, 1e-8));
                long revision = Care.Revision;
                long extRevision = externalRevision != null ? externalRevision() : 0;
                Ledger.Settle(next); // Accrue old rates BEFORE applying hunger/recovery.
                Care.AdvanceTo(next, workers);
                externalAdvanceTo?.Invoke(next);
                PrepareEating();
                if (Care.Revision != revision || (externalRevision != null && externalRevision() != extRevision)) RefreshRates();
            }
        }
        private HashSet<string> WorkingIndividuals(out double toCapacity)
        {
            var workers = new HashSet<string>(StringComparer.Ordinal);
            toCapacity = double.PositiveInfinity;
            foreach (var state in Ledger.States)
            {
                if (state.isRecovery) continue;
                foreach (var rate in state.rates)
                {
                    if (rate.unitsPerMinute <= 0 || rate.bufferCap <= 0) continue;
                    var buffer = state.FindBuffer(rate.resourceId);
                    double room = rate.bufferCap - (buffer?.amount ?? 0) - (buffer?.fractionalCarry ?? 0);
                    if (room <= 0) continue;
                    toCapacity = Math.Min(toCapacity, room * 60 / rate.unitsPerMinute);
                    foreach (string id in rate.contributingIndividualIds)
                        if (Care.CanProduce(id) && (externalCanProduce == null || externalCanProduce(id))) workers.Add(id);
                }
            }
            return workers;
        }
        private static List<HabitatState> CopyHabitats(IReadOnlyList<HabitatState> source)
        {
            var result = new List<HabitatState>();
            if (source == null) return result;
            foreach (var h in source)
            {
                // confirmedFormation phải được chép: biome đảo Wet chỉ mở ô khai thác khi đã ghép (IsFormedBiome).
                // Thiếu cờ này thì mọi ô của đảo Wet báo "Slot is locked by hex count." và không sản xuất.
                var copy = new HabitatState { habitatId = h.habitatId, islandId = h.islandId,
                    natureCardId = h.natureCardId, affinity = h.affinity, island = h.island,
                    confirmedFormation = h.confirmedFormation };
                foreach (var m in h.members) copy.members.Add(new HabitatHexMember { placementId = m.placementId,
                    hex = m.hex, islandId = m.islandId, natureCardId = m.natureCardId, affinity = m.affinity,
                    island = m.island, connectionClusterId = m.connectionClusterId, elevationLevel = m.elevationLevel });
                foreach (var r in h.residents) copy.residents.Add(new HabitatResident { individualId = r.individualId,
                    speciesId = r.speciesId, homeHex = r.homeHex, role = r.role, qualityRank = r.qualityRank });
                foreach (var s in h.slots) copy.slots.Add(new HabitatResourceSlot { tier = s.tier, index = s.index, selectedResourceId = s.selectedResourceId });
                result.Add(copy);
            }
            return result;
        }
    }
}
