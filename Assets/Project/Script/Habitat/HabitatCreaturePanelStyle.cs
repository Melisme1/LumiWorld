using System;
using System.Collections.Generic;
using UnityEngine;
using LumiWorld.Acs;

/// <summary>
/// Resolves canonical creature names, official face portraits (Resources/UI/Production/Creatures),
/// 3D model prefabs (Resources/CreatureModels), and clean biome display names for P-05 / P-06.
/// </summary>
public static class HabitatCreaturePanelStyle
{
    private static readonly Dictionary<string, Sprite> creatureAvatarCache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, (string canonicalName, string englishName, string prefabName)> speciesMap =
        new Dictionary<string, (string, string, string)>(StringComparer.OrdinalIgnoreCase)
    {
        { "caterpillar", ("Petaluff", "Petaluff", "saubuom_anm") },
        { "saubuom", ("Petaluff", "Petaluff", "saubuom_anm") },
        { "petaluff", ("Petaluff", "Petaluff", "saubuom_anm") },

        { "deer", ("Bramblet", "Bramblet", "nai_anm") },
        { "nai", ("Bramblet", "Bramblet", "nai_anm") },
        { "bramblet", ("Bramblet", "Bramblet", "nai_anm") },

        { "flyingsquirrel", ("Spriglide", "Spriglide", "socbay_anm") },
        { "socbay", ("Spriglide", "Spriglide", "socbay_anm") },
        { "spriglide", ("Spriglide", "Spriglide", "socbay_anm") },

        { "grasshopper", ("Frondle", "Frondle", "chauchau_anm") },
        { "chauchau", ("Frondle", "Frondle", "chauchau_anm") },
        { "frondle", ("Frondle", "Frondle", "chauchau_anm") },

        { "flowerdog", ("Dandrift", "Dandrift", "chohoa_anm") },
        { "chohoa", ("Dandrift", "Dandrift", "chohoa_anm") },
        { "dandrift", ("Dandrift", "Dandrift", "chohoa_anm") },

        { "peacock", ("Galume", "Galume", "chimcong_anm") },
        { "chimcong", ("Galume", "Galume", "chimcong_anm") },
        { "galume", ("Galume", "Galume", "chimcong_anm") },

        { "highlandcow", ("Heathorn", "Heathorn", "bolongdai_anm") },
        { "bolongdai", ("Heathorn", "Heathorn", "bolongdai_anm") },
        { "heathorn", ("Heathorn", "Heathorn", "bolongdai_anm") },

        { "dragonfly", ("Iriwing", "Iriwing", "chuongchuong_anm") },
        { "chuongchuong", ("Iriwing", "Iriwing", "chuongchuong_anm") },
        { "iriwing", ("Iriwing", "Iriwing", "chuongchuong_anm") },

        { "otter", ("Rivlet", "Rivlet", "raica_anm") },
        { "raica", ("Rivlet", "Rivlet", "raica_anm") },
        { "rivlet", ("Rivlet", "Rivlet", "raica_anm") },

        { "capybara", ("Pebbara", "Pebbara", "capybara_anm") },
        { "pebbara", ("Pebbara", "Pebbara", "capybara_anm") },

        { "grassfox", ("Fernkin", "Fernkin", "caoco_anm") },
        { "caoco", ("Fernkin", "Fernkin", "caoco_anm") },
        { "fernkin", ("Fernkin", "Fernkin", "caoco_anm") },

        { "blossomfrog", ("Puddleaf", "Puddleaf", "echhoa_anm") },
        { "echhoa", ("Puddleaf", "Puddleaf", "echhoa_anm") },
        { "puddleaf", ("Puddleaf", "Puddleaf", "echhoa_anm") },

        { "parrot", ("Heliko", "Heliko", "chimvet7mau_anm") },
        { "chimvet7mau", ("Heliko", "Heliko", "chimvet7mau_anm") },
        { "heliko", ("Heliko", "Heliko", "chimvet7mau_anm") },

        { "cow", ("Heathorn", "Heathorn", "bo_anm") },
        { "bo", ("Heathorn", "Heathorn", "bo_anm") },

        { "fox", ("Fernkin", "Fernkin", "cao_anm") },
        { "cao", ("Fernkin", "Fernkin", "cao_anm") },

        { "reedle", ("Reedle", "Reedle", "echduoica_anm") },
        { "mudskipper", ("Reedle", "Reedle", "echduoica_anm") },
        { "echduoica", ("Reedle", "Reedle", "echduoica_anm") },
        { "mossycrab", ("Craggle", "Craggle", "mossycrab_anm") },
        { "cuareu", ("Craggle", "Craggle", "mossycrab_anm") },
        { "craggle", ("Craggle", "Craggle", "mossycrab_anm") },
        { "lotelle", ("Lotelle", "Lotelle", "thiennga_anm") },
        { "lotusswan", ("Lotelle", "Lotelle", "thiennga_anm") },
        { "thiennga", ("Lotelle", "Lotelle", "thiennga_anm") },

        // 12 Hybrids (Starter + Wet)
        { "florawisp",    ("Florawisp",    "Florawisp",    "Florawisp_anm") },
        { "breezehorn",   ("Breezehorn",   "Breezehorn",   "Breezehorn_anm") },
        { "silenepuff",   ("Silenepuff",   "Silenepuff",   "Silenepuff_anm") },
        { "prismagale",   ("Prismagale",   "Prismagale",   "Prismagale_anm") },
        { "pinepang",     ("Pinepang",     "Pinepang",     "Pinepang_anm") },
        { "sylvaegis",    ("Sylvaegis",    "Sylvaegis",    "Sylvaegis_anm") },
        { "rilljay",      ("Rilljay",      "Rilljay",      "Rilljay_anm") },
        { "karstshell",   ("Karstshell",   "Karstshell",   "Karstshell_anm") },
        { "koipetal",     ("Koipetal",     "Koipetal",     "Koipetal_anm") },
        { "seraphin",     ("Seraphin",     "Seraphin",     "Seraphin_anm") },
        { "quetzalcroak", ("Quetzalcroak", "Quetzalcroak", "Quetzalcroak_anm") },
        { "tropiflora",   ("Tropiflora",   "Tropiflora",   "Tropiflora_anm") }
    };

    // Island 3 has HUD art before playable species assets. Never substitute an unrelated model.
    private static readonly string[] EmberDuneSpecies =
    {
        "Sparkrunner", "Gildscarab", "Agavethorn", "Ambersting",
        "Mesamoth", "Pyrosable", "Sunquill", "Floradiloph",
        "Prismfin", "Vapormel", "Miraray", "Miragelynx",
        "Cinderlotl", "Ashplume", "Calderoise", "Pyrohawk"
    };

    // Island 4 (Frostveil) canonical roster mapping.
    private static readonly string[] FrostveilSpecies =
    {
        "Rimechime", "Glacistalk",
        "Narvelis", "Laprism",
        "Yukiveil", "Smilofrost",
        "Auroradon", "Cresselune"
    };

    static HabitatCreaturePanelStyle()
    {
        foreach (string name in EmberDuneSpecies)
            speciesMap[name] = (name, name, name + "_anm");
        foreach (string name in FrostveilSpecies)
            speciesMap[name] = (name, name, name + "_anm");
    }

    public static Sprite EmberDunePortrait(string speciesId)
    {
        if (string.IsNullOrWhiteSpace(speciesId)) return null;
        string key = HybridPassiveCatalog.NormalizeKey(NormalizeSpeciesName(speciesId));
        if (!speciesMap.TryGetValue(key, out var mapped) || Array.IndexOf(EmberDuneSpecies, mapped.canonicalName) < 0)
            return null;
        return LumiWorldUITheme.CreaturePortrait(mapped.canonicalName);
    }

    public static void ClearCache()
    {
        creatureAvatarCache.Clear();
    }

    public static (string displayName, string canonicalAvt, GameObject modelPrefab, Sprite cardSprite) ResolveCreatureData(string speciesId)
    {
        string raw = !string.IsNullOrEmpty(speciesId) ? speciesId.Trim() : "Unknown";
        string clean = NormalizeSpeciesName(raw);
        string hybridKey = HybridPassiveCatalog.NormalizeKey(raw);
        bool isHybrid = IsHybridRosterSpecies(hybridKey);
        if (isHybrid) clean = hybridKey;

        string canonical = clean;
        string dispName = clean;
        string pName = "saubuom_anm";

        bool hasMappedName = speciesMap.TryGetValue(clean, out var mapped)
                          || speciesMap.TryGetValue(hybridKey, out mapped);
        if (hasMappedName)
        {
            canonical = mapped.canonicalName;
            dispName = mapped.englishName;
            pName = mapped.prefabName;
        }

        GameObject prefab = Resources.Load<GameObject>("CreatureModels/" + pName);
        Sprite cardSprite = null;

        CardData[] allCards = Resources.FindObjectsOfTypeAll<CardData>();
        foreach (var c in allCards)
        {
            if (c == null) continue;
            bool match = string.Equals(c.cardID, raw, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(c.cardName, raw, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(c.cardID, "creature_" + clean, StringComparison.OrdinalIgnoreCase) ||
                         (c.animalSpeciesData != null && (
                             string.Equals(c.animalSpeciesData.speciesID, raw, StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(c.animalSpeciesData.speciesName, raw, StringComparison.OrdinalIgnoreCase)));

            if (match)
            {
                // Hybrid roster IDs provide stable display names and art keys for old saves.
                if (!hasMappedName && !isHybrid && !string.IsNullOrEmpty(c.cardName)) dispName = c.cardName;
                if (prefab == null && c.prefabToPlace != null) prefab = c.prefabToPlace;
                if (c.cardImage != null)
                {
                    cardSprite = c.cardImage;
                    if (hasMappedName) break;
                    string cImgName = NormalizeSpeciesName(c.cardImage.name);
                    if (speciesMap.TryGetValue(cImgName, out var fromCardImg))
                    {
                        canonical = fromCardImg.canonicalName;
                    }
                    else if (!string.IsNullOrEmpty(cImgName) && !cImgName.Contains("card"))
                    {
                        canonical = cImgName;
                    }
                }
                break;
            }
        }

        return (dispName, canonical, prefab, cardSprite);
    }

    private static bool IsHybridRosterSpecies(string key)
    {
        return key is "florawisp" or "breezehorn" or "silenepuff" or "prismagale" or "pinepang" or "sylvaegis"
            or "rilljay" or "karstshell" or "koipetal" or "seraphin" or "quetzalcroak" or "tropiflora";
    }

    public static Sprite GetCreatureAvatar(string speciesId, CreatureQualityRank rank)
    {
        var resolved = ResolveCreatureData(speciesId);
        string canonicalName = resolved.canonicalAvt;
        string cacheKey = "portrait_" + canonicalName;

        if (creatureAvatarCache.TryGetValue(cacheKey, out var cached) && cached != null)
        {
            return cached;
        }

        // Official close-up Non-background portrait for P-05 Resident cards (plus full fallback chain)
        Sprite avt = LumiWorldUITheme.CreaturePortrait(canonicalName)
                  ?? Resources.Load<Sprite>("CreatureAvatars/Avatar_" + canonicalName)
                  ?? Resources.Load<Sprite>("UI/Production/Creatures/Portraits/" + canonicalName)
                  ?? Resources.Load<Sprite>("UI/Production/Creatures/" + canonicalName)
                  ?? Resources.Load<Sprite>("CreatureAvatars/" + canonicalName)
                  ?? CreationLabUI.LoadSpriteSafe("CreatureAvatars/" + canonicalName)
                  ?? CreationLabUI.LoadSpriteSafe("CreatureAvatars/Avatar_" + canonicalName)
                  ?? CreationLabUI.LoadSpriteSafe("UI/Production/Creatures/Portraits/" + canonicalName)
                  ?? CreationLabUI.LoadSpriteSafe("UI/Production/Creatures/" + canonicalName)
                  ?? ResolveFromCreatureAvatarsFolder(canonicalName);

        if (avt != null)
        {
            creatureAvatarCache[cacheKey] = avt;
            return avt;
        }

        // NEVER return cardSprite (the full card with frame and background) for an avatar/portrait!
        Sprite fallback = LumiWorldUITheme.CreaturePortrait("Pinepang")
                       ?? LumiWorldUITheme.CreaturePortrait("Petaluff");
        if (fallback != null)
        {
            creatureAvatarCache[cacheKey] = fallback;
            return fallback;
        }

        return null;
    }

    public static Sprite GetCreatureDetailSprite(string speciesId)
    {
        var resolved = ResolveCreatureData(speciesId);
        string canonicalName = resolved.canonicalAvt;
        string cacheKey = "detail_" + canonicalName;
        if (creatureAvatarCache.TryGetValue(cacheKey, out var cached) && cached != null)
            return cached;

        // Full Non-background official creature artwork for P-06 Detail preview
        Sprite detailArt = LumiWorldUITheme.CreatureDetailArt(canonicalName)
                        ?? LumiWorldUITheme.CreaturePortrait(canonicalName)
                        ?? Resources.Load<Sprite>("CreatureAvatars/Avatar_" + canonicalName)
                        ?? Resources.Load<Sprite>("UI/Production/Creatures/" + canonicalName)
                        ?? Resources.Load<Sprite>("CreatureAvatars/" + canonicalName)
                        ?? CreationLabUI.LoadSpriteSafe("CreatureAvatars/" + canonicalName)
                        ?? CreationLabUI.LoadSpriteSafe("CreatureAvatars/Avatar_" + canonicalName)
                        ?? CreationLabUI.LoadSpriteSafe("UI/Production/Creatures/" + canonicalName)
                        ?? ResolveFromCreatureAvatarsFolder(canonicalName);
        if (detailArt != null)
        {
            creatureAvatarCache[cacheKey] = detailArt;
            return detailArt;
        }

        Sprite fallback = LumiWorldUITheme.CreatureDetailArt("Pinepang")
                       ?? LumiWorldUITheme.CreaturePortrait("Pinepang");
        if (fallback != null)
        {
            creatureAvatarCache[cacheKey] = fallback;
            return fallback;
        }

        return null;
    }

    private static Sprite ResolveFromCreatureAvatarsFolder(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        string clean = name.ToLowerInvariant();
        var all = Resources.LoadAll<Sprite>("CreatureAvatars");
        if (all != null)
        {
            foreach (var s in all)
            {
                if (s == null) continue;
                string sName = s.name.ToLowerInvariant();
                if (sName.EndsWith(clean) || sName.Contains(clean)) return s;
            }
        }
        var allTex = Resources.LoadAll<Texture2D>("CreatureAvatars");
        if (allTex != null)
        {
            foreach (var t in allTex)
            {
                if (t == null) continue;
                string tName = t.name.ToLowerInvariant();
                if (tName.EndsWith(clean) || tName.Contains(clean))
                {
                    return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
                }
            }
        }
        return null;
    }

    public static string NormalizeSpeciesName(string name)
    {
        if (string.IsNullOrEmpty(name)) return string.Empty;
        string s = name.Trim();

        if (s.StartsWith("creature_", StringComparison.OrdinalIgnoreCase))
        {
            s = s.Substring("creature_".Length);
        }

        int under = s.IndexOf('_');
        if (under > 0 && under < s.Length - 1 && char.IsDigit(s[0]))
        {
            s = s.Substring(under + 1);
        }

        if (s.StartsWith("Avatar_", StringComparison.OrdinalIgnoreCase))
        {
            s = s.Substring("Avatar_".Length);
        }

        string lower = s.ToLowerInvariant();
        if (lower.EndsWith("_good_card")) s = s.Substring(0, s.Length - "_good_card".Length);
        else if (lower.EndsWith("_epic_card")) s = s.Substring(0, s.Length - "_epic_card".Length);
        else if (lower.EndsWith("_legend_card")) s = s.Substring(0, s.Length - "_legend_card".Length);
        else if (lower.EndsWith("_card")) s = s.Substring(0, s.Length - "_card".Length);
        else if (lower.EndsWith("_anm")) s = s.Substring(0, s.Length - "_anm".Length);

        return s.Trim();
    }

    /// <summary>
    /// Returns the clean canonical biome name (without "Habitat", "Forest", "Plains", etc.) per P-05 spec.
    /// </summary>
    public static string GetAffinityDisplayName(BiomeAffinity affinity)
    {
        switch (affinity)
        {
            case BiomeAffinity.Leafwood: return "Leafwood";
            case BiomeAffinity.Bloomfield: return "Bloomfield";
            case BiomeAffinity.Windheath: return "Windheath";
            case BiomeAffinity.Reedmarsh: return "Reedmarsh";
            case BiomeAffinity.Lilywater: return "Lilywater";
            case BiomeAffinity.Streamstone: return "Streamstone";
            case BiomeAffinity.Rainleaf: return "Rainleaf";
            case BiomeAffinity.Sundunes: return "Sundunes";
            case BiomeAffinity.Savannah: return "Savannah";
            case BiomeAffinity.Oasis: return "Oasis";
            case BiomeAffinity.Ember: return "Ember";
            case BiomeAffinity.Crystalglade: return "Crystalglade";
            case BiomeAffinity.Frostspire: return "Frostspire";
            case BiomeAffinity.Driftfloe: return "Driftfloe";
            case BiomeAffinity.Aurorafield: return "Aurorafield";
            case BiomeAffinity.EdenDay: return "Eden (Day)";
            case BiomeAffinity.EdenNight: return "Eden (Night)";
            case BiomeAffinity.MothhavenDay: return "Mothhaven (Day)";
            case BiomeAffinity.MothhavenNight: return "Mothhaven (Night)";
            case BiomeAffinity.StarwellDay: return "Starwell (Day)";
            case BiomeAffinity.StarwellNight: return "Starwell (Night)";
            default: return "Leafwood";
        }
    }

    public static Sprite GetResourceDetailCardBackground(BiomeAffinity affinity)
    {
        return LumiWorldUITheme.SurfaceSprite;
    }
}
