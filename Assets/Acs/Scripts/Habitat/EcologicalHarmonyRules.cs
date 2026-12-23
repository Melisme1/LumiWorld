using System;

namespace LumiWorld.Acs
{
    public enum EcologicalTemperament
    {
        Neutral = 0,
        Passive = 1,
        Aggressive = 2
    }

    public struct HabitatHarmonyEvaluation
    {
        public bool isDiscord;
        public int passiveCount;
        public int aggressiveCount;
        public EcologicalTemperament dominantTemperament;
        public string statusReason;
    }

    public static class EcologicalHarmonyRules
    {
        public const string DiscordReason = "Ecological Discord: separate Passive & Aggressive creatures (0%).";
        public const string PlacementWarning = "Conflict: mixes Passive & Aggressive (0% yield)";

        public static EcologicalTemperament ResolveTemperament(CardData card, ResourceProductionCatalog catalog = null)
        {
            if (card == null) return EcologicalTemperament.Neutral;
            if (card.animalSpeciesData != null) return card.animalSpeciesData.ecologicalTemperament;
            return ResolveTemperament(card.cardID, catalog);
        }

        public static EcologicalTemperament ResolveTemperament(string speciesId, ResourceProductionCatalog catalog = null)
        {
            var entries = catalog?.speciesRegistry?.entries;
            if (entries == null || string.IsNullOrWhiteSpace(speciesId)) return EcologicalTemperament.Neutral;

            // Read only. The registry's general lookup can synthesize hybrid assets on a miss.
            foreach (var entry in entries)
            {
                if (entry == null) continue;
                if (string.Equals(entry.SpeciesId, speciesId, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(entry.gddKey, speciesId, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(entry.creatureCard?.cardID, speciesId, StringComparison.OrdinalIgnoreCase))
                    return entry.ResolveTemperament();
            }
            return EcologicalTemperament.Neutral;
        }

        public static HabitatHarmonyEvaluation EvaluateHabitat(HabitatState habitat,
            Func<string, EcologicalTemperament> resolver)
        {
            var result = new HabitatHarmonyEvaluation();
            if (habitat?.residents != null && resolver != null)
            {
                foreach (var resident in habitat.residents)
                {
                    if (string.IsNullOrWhiteSpace(resident?.speciesId)) continue;
                    switch (resolver(resident.speciesId))
                    {
                        case EcologicalTemperament.Passive: result.passiveCount++; break;
                        case EcologicalTemperament.Aggressive: result.aggressiveCount++; break;
                    }
                }
            }

            result.isDiscord = result.passiveCount > 0 && result.aggressiveCount > 0;
            result.dominantTemperament = result.passiveCount == result.aggressiveCount
                ? EcologicalTemperament.Neutral
                : result.passiveCount > result.aggressiveCount ? EcologicalTemperament.Passive : EcologicalTemperament.Aggressive;
            result.statusReason = result.isDiscord ? DiscordReason : "Harmony";
            return result;
        }

        public static bool WouldPlacementCauseDiscord(HabitatState habitat, CardData card,
            ResourceProductionCatalog catalog, out string warningReason)
        {
            return WouldPlacementCauseDiscord(habitat, ResolveTemperament(card, catalog),
                id => ResolveTemperament(id, catalog), out warningReason);
        }

        public static bool WouldPlacementCauseDiscord(HabitatState habitat, EcologicalTemperament incoming,
            Func<string, EcologicalTemperament> resolver, out string warningReason)
        {
            warningReason = string.Empty;
            if (incoming == EcologicalTemperament.Neutral) return false;
            var existing = EvaluateHabitat(habitat, resolver);
            bool conflict = (incoming == EcologicalTemperament.Passive && existing.aggressiveCount > 0) ||
                            (incoming == EcologicalTemperament.Aggressive && existing.passiveCount > 0);
            if (conflict) warningReason = PlacementWarning;
            return conflict;
        }
    }
}
