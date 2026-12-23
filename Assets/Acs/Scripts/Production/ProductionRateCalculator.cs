using System;
using System.Collections.Generic;

namespace LumiWorld.Acs
{
    // Configurable trial policy: share each individual's contribution over its eligible selections.
    // A capped buffer stays selected/eligible; reaching cap does not reallocate its contribution.
    public static class ProductionRateCalculator
    {
        private sealed class EligibleSlot
        {
            public ProductionSlotRate rate;
            public ResourceProductionDefinition definition;
            public Dictionary<string, AffinityRole> requiredSpecies = new Dictionary<string, AffinityRole>(StringComparer.Ordinal);
            public Dictionary<string, double> contributions = new Dictionary<string, double>(StringComparer.Ordinal);
        }

        public static List<ProductionSlotRate> Calculate(HabitatState habitat, ResourceProductionCatalog catalog,
            ProductionRuntimeSettings settings, Func<string, bool> canProduce = null)
        {
            var result = new List<ProductionSlotRate>();
            if (habitat == null || habitat.slots == null) return result;
            string configReason = "Production settings are missing.";
            bool configured = settings != null && settings.TryValidate(out configReason);
            var active = new List<EligibleSlot>();
            foreach (var slot in habitat.slots)
            {
                if (slot == null) continue;
                var rate = new ProductionSlotRate { tier = slot.tier, index = slot.index,
                    resourceId = slot.selectedResourceId, bufferCap = settings == null ? 0 :
                        slot.tier == ResourceTier.Tier1 ? settings.tier1BufferCap : settings.tier2BufferCap };
                result.Add(rate);
                var eligibility = HabitatEligibilityService.EvaluateSelection(habitat, slot.tier, slot.index,
                    slot.selectedResourceId, catalog, canProduce);
                rate.reason = configured ? eligibility.Reason : configReason;
                if (!configured || !eligibility.IsEligible) continue;
                var eligible = new EligibleSlot { rate = rate,
                    definition = HabitatEligibilityService.FindDefinition(catalog, slot.selectedResourceId) };
                foreach (var requirement in eligible.definition.requirements)
                {
                    catalog.speciesRegistry.TryGetByGddKey(requirement.gddSpeciesKey, out var mapping);
                    eligible.requiredSpecies.Add(mapping.SpeciesId, requirement.role);
                    eligible.contributions.Add(mapping.SpeciesId, 0d);
                }
                active.Add(eligible);
            }
            if (!configured || active.Count == 0 || habitat.residents == null) return result;

            foreach (var resident in habitat.residents)
            {
                if (resident == null || string.IsNullOrEmpty(resident.speciesId) || !habitat.ContainsHex(resident.homeHex)) continue;
                if (canProduce != null && !canProduce(resident.individualId)) continue;

                var matchingSlots = new List<(EligibleSlot slot, List<string> satisfiedSpecies)>();
                foreach (var s in active)
                {
                    var satisfied = new List<string>();
                    foreach (var pair in s.requiredSpecies)
                    {
                        string reqSpecies = pair.Key;
                        AffinityRole reqRole = pair.Value;
                        if ((resident.speciesId == reqSpecies && resident.role == reqRole) ||
                            HybridCreatureTraitService.CanSatisfySpecies(resident.speciesId, reqSpecies))
                        {
                            satisfied.Add(reqSpecies);
                        }
                    }
                    if (satisfied.Count > 0)
                    {
                        matchingSlots.Add((s, satisfied));
                    }
                }

                if (matchingSlots.Count == 0) continue;
                double contribution = settings.GetContribution(resident.qualityRank);
                if (contribution <= 0)
                {
                    foreach (var rate in result) { rate.unitsPerMinute = 0; rate.reason = "A resident has an invalid rank."; }
                    return result;
                }

                // Mục 2: Tăng hệ số năng suất theo bậc hiếm thú lai (Good ×1.5, Epic ×2.0, Legendary ×3.0)
                contribution *= HybridCreatureTraitService.GetProductionMultiplier(resident.speciesId);

                double share = contribution / matchingSlots.Count;
                foreach (var match in matchingSlots)
                {
                    foreach (var reqSpeciesKey in match.satisfiedSpecies)
                    {
                        match.slot.contributions[reqSpeciesKey] += share;
                    }
                    match.slot.rate.contributingIndividualIds.Add(resident.individualId);
                }
            }

            // Mục 4: Hào quang (Aura) buff cho cả cụm Biome (Good +5%, Epic +15%, Legendary +30%)
            double auraMultiplier = HybridCreatureTraitService.CalculateBiomeAuraMultiplier(habitat.residents, out string auraDesc);

            foreach (var slot in active)
            {
                double contribution = double.MaxValue;
                foreach (double speciesTotal in slot.contributions.Values) contribution = Math.Min(contribution, speciesTotal);
                double baseRate = contribution * (slot.rate.tier == ResourceTier.Tier1 ?
                    settings.Tier1UnitsPerMinute : settings.Tier2UnitsPerMinute);

                slot.rate.unitsPerMinute = baseRate * auraMultiplier;
                if (slot.rate.unitsPerMinute > 0)
                {
                    slot.rate.reason = string.IsNullOrEmpty(auraDesc)
                        ? "Producing."
                        : $"Producing ({auraDesc}).";
                }
                else
                {
                    slot.rate.reason = "No working creature for this resource.";
                }
            }
            return result;
        }
    }
}
