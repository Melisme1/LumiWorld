using System;
using System.Collections.Generic;
using UnityEngine;

namespace LumiWorld.Acs
{
    [Serializable]
    public sealed class SpeciesMappingEntry
    {
        [Tooltip("Key GDD viết thường, ví dụ frondle. Không điền animal alias leafbug.")]
        public string gddKey;
        public string displayName;
        public AnimalSpeciesData species;
        public CardData creatureCard;
        public BiomeAffinity primaryAffinity;
        public BiomeAffinity secondaryAffinity;
        public BiomeAffinity tertiaryAffinity;
        public SpeciesIntegrationStatus integrationStatus;
        public EcologicalTemperament ecologicalTemperament = EcologicalTemperament.Neutral;

        public EcologicalTemperament ResolveTemperament() =>
            species != null ? species.ecologicalTemperament : ecologicalTemperament;

        public string SpeciesId => species != null ? species.speciesID : string.Empty;
        public bool IsActive => integrationStatus == SpeciesIntegrationStatus.Active;

        public AffinityRole GetRole(BiomeAffinity affinity)
        {
            if (!IsActive || affinity == BiomeAffinity.None) return AffinityRole.None;
            if (affinity == primaryAffinity) return AffinityRole.Primary;
            if (affinity == secondaryAffinity || affinity == tertiaryAffinity) return AffinityRole.Secondary;
            return AffinityRole.None;
        }
    }

    [CreateAssetMenu(fileName = "SpeciesMappingRegistry", menuName = "LumiWorld/Resources/Species Mapping Registry")]
    public sealed class SpeciesMappingRegistry : ScriptableObject
    {
        public List<SpeciesMappingEntry> entries = new List<SpeciesMappingEntry>();

        private static readonly (string key, string name, BiomeAffinity pri, BiomeAffinity sec, AnimalLocomotionType loco)[] s_HybridDefs = new[]
        {
            // Starter Island (6): 3 Common (1 Affinity only), 1 Epic, 2 Legend
            ("florawisp",    "Florawisp",    BiomeAffinity.Bloomfield,  BiomeAffinity.None,        AnimalLocomotionType.Flying),
            ("breezehorn",   "Breezehorn",   BiomeAffinity.Bloomfield,  BiomeAffinity.Windheath,   AnimalLocomotionType.Ground),
            ("silenepuff",   "Silenepuff",   BiomeAffinity.Windheath,   BiomeAffinity.None,        AnimalLocomotionType.Ground),
            ("prismagale",   "Prismagale",   BiomeAffinity.Windheath,   BiomeAffinity.Bloomfield,  AnimalLocomotionType.Flying),
            ("pinepang",     "Pinepang",     BiomeAffinity.Leafwood,    BiomeAffinity.None,        AnimalLocomotionType.Ground),
            ("sylvaegis",    "Sylvaegis",    BiomeAffinity.Leafwood,    BiomeAffinity.Windheath,   AnimalLocomotionType.Ground),

            // Wet Island (6): 3 Common (1 Affinity only), 1 Epic, 2 Legend
            ("rilljay",      "Rilljay",      BiomeAffinity.Streamstone, BiomeAffinity.None,        AnimalLocomotionType.Flying),
            ("karstshell",   "Karstshell",   BiomeAffinity.Streamstone, BiomeAffinity.Reedmarsh,   AnimalLocomotionType.Amphibian),
            ("koipetal",     "Koipetal",     BiomeAffinity.Lilywater,   BiomeAffinity.None,        AnimalLocomotionType.Swimming),
            ("seraphin",     "Seraphin",     BiomeAffinity.Lilywater,   BiomeAffinity.Streamstone, AnimalLocomotionType.Amphibian),
            ("quetzalcroak", "Quetzalcroak", BiomeAffinity.Rainleaf,    BiomeAffinity.None,        AnimalLocomotionType.Flying),
            ("tropiflora",   "Tropiflora",   BiomeAffinity.Rainleaf,    BiomeAffinity.Streamstone, AnimalLocomotionType.Ground),
        };

        private SpeciesMappingEntry EnsureHybridEntry(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return null;
            if (entries == null) entries = new List<SpeciesMappingEntry>();

            string lk = key.ToLowerInvariant().Replace("creature_", "").Trim();
            foreach (var def in s_HybridDefs)
            {
                if (string.Equals(lk, def.key, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(lk, def.name, StringComparison.OrdinalIgnoreCase) ||
                    (lk.Length >= 5 && (lk.Contains(def.key) || def.key.Contains(lk))))
                {
                    foreach (var e in entries)
                    {
                        if (e != null && (string.Equals(e.gddKey, def.key, StringComparison.OrdinalIgnoreCase) ||
                                          string.Equals(e.SpeciesId, def.key, StringComparison.OrdinalIgnoreCase)))
                        {
                            e.primaryAffinity = def.pri;
                            e.secondaryAffinity = def.sec;
                            e.tertiaryAffinity = BiomeAffinity.None;
                            e.integrationStatus = SpeciesIntegrationStatus.Active;
                            if (e.species == null) e.species = BreedingManager.GetOrCreateHybridSpecies(def.key, def.name, def.loco);
                            if (e.creatureCard == null) e.creatureCard = BreedingManager.ResolveCardSafe(def.name, def.key);
                            return e;
                        }
                    }

                    var newEntry = new SpeciesMappingEntry
                    {
                        gddKey = def.key,
                        displayName = def.name,
                        species = BreedingManager.GetOrCreateHybridSpecies(def.key, def.name, def.loco),
                        creatureCard = BreedingManager.ResolveCardSafe(def.name, def.key),
                        primaryAffinity = def.pri,
                        secondaryAffinity = def.sec,
                        tertiaryAffinity = BiomeAffinity.None,
                        integrationStatus = SpeciesIntegrationStatus.Active
                    };
                    entries.Add(newEntry);
                    return newEntry;
                }
            }
            return null;
        }

        // Resolve serialized entries first; auto-synthesize hybrid entry when missing.
        public bool TryGetByGddKey(string key, out SpeciesMappingEntry entry)
        {
            entry = null;
            if (string.IsNullOrWhiteSpace(key)) return false;

            if (entries != null)
            {
                foreach (SpeciesMappingEntry candidate in entries)
                {
                    if (candidate != null &&
                        (string.Equals(candidate.gddKey, key, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(candidate.displayName, key, StringComparison.OrdinalIgnoreCase)))
                    {
                        entry = candidate;
                        return true;
                    }
                }
            }

            var h = EnsureHybridEntry(key);
            if (h != null)
            {
                entry = h;
                return true;
            }
            return false;
        }

        public bool TryGetActiveBySpeciesId(string speciesId, out SpeciesMappingEntry entry)
        {
            entry = null;
            if (string.IsNullOrEmpty(speciesId)) return false;

            if (entries != null)
            {
                foreach (SpeciesMappingEntry candidate in entries)
                {
                    if (candidate != null && candidate.IsActive &&
                        string.Equals(candidate.SpeciesId, speciesId, StringComparison.OrdinalIgnoreCase))
                    {
                        entry = candidate;
                        return true;
                    }
                }
            }

            var h = EnsureHybridEntry(speciesId);
            if (h != null)
            {
                entry = h;
                return true;
            }
            return false;
        }
    }
}
