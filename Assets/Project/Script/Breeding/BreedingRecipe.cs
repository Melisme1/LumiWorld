using System.Collections.Generic;
using UnityEngine;

public enum BreedingCatalystType
{
    None = 0,
    Silver = 1,
    Gold = 2
}

/// <summary>
/// Defines a breeding recipe: two parent CardData that produce a specific offspring CardData.
/// Offspring inherits affinities from both parents (union of their biome tags).
/// Created as a ScriptableObject so designers can configure parent/offspring in Inspector.
/// </summary>
[CreateAssetMenu(fileName = "NewBreedingRecipe", menuName = "LumiWorld/Breeding/Breeding Recipe")]
public class BreedingRecipe : ScriptableObject
{
    [Header("Parents (order does not matter)")]
    [Tooltip("First parent creature card")]
    public CardData parentA;

    [Tooltip("Second parent creature card")]
    public CardData parentB;

    [Header("Offspring & Multi-tier Probabilities")]
    [Tooltip("Primary Common hybrid offspring card (e.g. Rilljay)")]
    public CardData offspring;

    [Tooltip("Probability for Good hybrid (e.g. 0.96 = 96%)")]
    [Range(0f, 1f)]
    public float goodRate = 0.96f;

    [Tooltip("Optional Epic offspring card (e.g. Karstshell - Silver frame)")]
    public CardData epicOffspring;

    [Tooltip("Probability for Epic hybrid (e.g. 0.02 = 2%)")]
    [Range(0f, 1f)]
    public float epicRate = 0.02f;

    [Tooltip("Optional Legend offspring card (e.g. Prismagale - Gold frame)")]
    public CardData legendOffspring;

    [Tooltip("Probability for Legend hybrid (e.g. 0.02 = 2%)")]
    [Range(0f, 1f)]
    public float legendRate = 0.02f;

    [Tooltip("Base incubation duration in seconds (displayed as days/hours in UI)")]
    public float incubationSeconds = 6300f;

    [Header("Breeding Stats")]
    [Tooltip("Fixed success probability for this recipe (fallback if multi-tier not set)")]
    [Range(0f, 1f)]
    public float successRate = 0.85f;

    [Tooltip("Breeding fee in coins (e.g. 50 coins)")]
    public int feeCoins = 55;

    [Tooltip("Formatted duration text to display in Setup view (e.g. '01h 45m')")]
    public string durationDisplay = "01h 45m";

    public void SyncDuration()
    {
        if (incubationSeconds > 0f && incubationSeconds < 600f)
        {
            incubationSeconds *= 60f;
        }
        int h = Mathf.FloorToInt(incubationSeconds / 3600f);
        int m = Mathf.FloorToInt((incubationSeconds % 3600f) / 60f);
        durationDisplay = $"{h:D2}h {m:D2}m";
    }

    [Header("Biome Tags (auto-derived but can override)")]
    [Tooltip("Biome affinity icons to display on the offspring card. Leave empty to auto-derive from parents.")]
    public List<string> offspringBiomeTags = new List<string>();

    public bool HasMultiTierOffspring => epicOffspring != null || legendOffspring != null;

    /// <summary>
    /// Computes effective Good/Epic/Legend probabilities after applying an optional catalyst.
    /// rareBonus (vd. Guardian +0.05) cộng thẳng vào tỉ lệ Epic, hoặc Legend nếu công thức không có Epic.
    /// </summary>
    public void GetEffectiveRates(BreedingCatalystType catalyst, out float effectiveGood, out float effectiveEpic, out float effectiveLegend, float rareBonus = 0f)
    {
        float epicMult = (catalyst == BreedingCatalystType.Silver || catalyst == BreedingCatalystType.Gold) ? 3f : 1f;
        float legendMult = (catalyst == BreedingCatalystType.Gold) ? 3f : 1f;

        effectiveEpic = epicOffspring != null ? Mathf.Clamp01(epicRate * epicMult) : 0f;
        effectiveLegend = legendOffspring != null ? Mathf.Clamp01(legendRate * legendMult) : 0f;
        if (epicOffspring != null) effectiveEpic = Mathf.Clamp01(effectiveEpic + rareBonus);
        else if (legendOffspring != null) effectiveLegend = Mathf.Clamp01(effectiveLegend + rareBonus);

        if (effectiveEpic + effectiveLegend > 1f)
        {
            float scale = 1f / (effectiveEpic + effectiveLegend);
            effectiveEpic *= scale;
            effectiveLegend *= scale;
        }

        if (HasMultiTierOffspring)
        {
            effectiveGood = Mathf.Clamp01(1f - effectiveEpic - effectiveLegend);
        }
        else
        {
            effectiveGood = goodRate > 0f ? goodRate : successRate;
        }
    }

    /// <summary>Rolls an offspring based on the multi-tier probabilities.</summary>
    public CardData RollOffspring() => RollOffspring(BreedingCatalystType.None);

    /// <summary>Rolls an offspring with an optional Silver/Golden Essence catalyst multiplier.</summary>
    public CardData RollOffspring(BreedingCatalystType catalyst, float rareBonus = 0f)
    {
        GetEffectiveRates(catalyst, out _, out float effectiveEpic, out float effectiveLegend, rareBonus);
        float roll = Random.value;
        if (legendOffspring != null && roll >= (1f - effectiveLegend))
            return legendOffspring;
        if (epicOffspring != null && roll >= (1f - effectiveLegend - effectiveEpic))
            return epicOffspring;
        return offspring != null ? offspring : (epicOffspring ?? legendOffspring);
    }

    /// <summary>Formats the success rate display string for Setup view (e.g. '98.5% Florawisp' or '99.5% Pinepang').</summary>
    public string GetSuccessRateSummary(BreedingCatalystType catalyst = BreedingCatalystType.None, float rareBonus = 0f)
    {
        string goodName = offspring != null ? CreationLabUI.GetCreatureDisplayName(offspring) : "";
        if (string.IsNullOrEmpty(goodName) || goodName == "Good")
        {
            string n = name ?? "";
            // Tên recipe chuẩn có dạng Recipe_<BốA>_<BốB>_<ThúLaiCommon> (BreedingManager.CanonicalRecipes)
            int lastSep = n.LastIndexOf('_');
            if (n.StartsWith("Recipe_") && lastSep >= 0 && lastSep < n.Length - 1) goodName = n.Substring(lastSep + 1);
        }
        GetEffectiveRates(catalyst, out float effectiveGood, out _, out _, rareBonus);
        float pct = effectiveGood * 100f;
        if (!string.IsNullOrEmpty(goodName))
            return $"<b>{pct:0.#}%</b> {goodName}";
        return $"<b>{pct:0.#}%</b>";
    }

    /// <summary>Returns true if the two provided cards match this recipe (either order).</summary>
    public bool Matches(CardData a, CardData b)
    {
        if (a == null || b == null) return false;
        if ((parentA == a && parentB == b) || (parentA == b && parentB == a)) return true;

        // Direct canonical species matching without recursion
        string pA_canon = CreationLabUI.GetCreatureDisplayName(parentA);
        string pB_canon = CreationLabUI.GetCreatureDisplayName(parentB);
        string a_canon = CreationLabUI.GetCreatureDisplayName(a);
        string b_canon = CreationLabUI.GetCreatureDisplayName(b);
        if (!string.IsNullOrEmpty(pA_canon) && !string.IsNullOrEmpty(a_canon))
        {
            if ((pA_canon == a_canon && pB_canon == b_canon) || (pA_canon == b_canon && pB_canon == a_canon))
                return true;
        }

        // Fallback match by cardID, cardName, or asset name
        string idA = a.cardID?.ToLowerInvariant() ?? "";
        string nmA = a.cardName?.ToLowerInvariant() ?? "";
        string fnA = a.name?.ToLowerInvariant() ?? "";

        string idB = b.cardID?.ToLowerInvariant() ?? "";
        string nmB = b.cardName?.ToLowerInvariant() ?? "";
        string fnB = b.name?.ToLowerInvariant() ?? "";

        string pA_id = parentA?.cardID?.ToLowerInvariant() ?? "";
        string pA_nm = parentA?.cardName?.ToLowerInvariant() ?? "";
        string pA_fn = parentA?.name?.ToLowerInvariant() ?? "";

        string pB_id = parentB?.cardID?.ToLowerInvariant() ?? "";
        string pB_nm = parentB?.cardName?.ToLowerInvariant() ?? "";
        string pB_fn = parentB?.name?.ToLowerInvariant() ?? "";

        bool matchAtoA = IsCardMatch(idA, pA_id) || IsCardMatch(nmA, pA_nm) || IsCardMatch(fnA, pA_fn) || IsCardMatch(idA, pA_nm) || IsCardMatch(nmA, pA_id);
        bool matchBtoB = IsCardMatch(idB, pB_id) || IsCardMatch(nmB, pB_nm) || IsCardMatch(fnB, pB_fn) || IsCardMatch(idB, pB_nm) || IsCardMatch(nmB, pB_id);

        bool matchAtoB = IsCardMatch(idA, pB_id) || IsCardMatch(nmA, pB_nm) || IsCardMatch(fnA, pB_fn) || IsCardMatch(idA, pB_nm) || IsCardMatch(nmA, pB_id);
        bool matchBtoA = IsCardMatch(idB, pA_id) || IsCardMatch(nmB, pA_nm) || IsCardMatch(fnB, pA_fn) || IsCardMatch(idB, pA_nm) || IsCardMatch(nmB, pA_id);

        return (matchAtoA && matchBtoB) || (matchAtoB && matchBtoA);
    }

    /// <summary>Returns true if a card is one of this recipe's parents.</summary>
    public bool HasParent(CardData card)
    {
        if (card == null) return false;
        if (parentA == card || parentB == card) return true;

        string id = card.cardID?.ToLowerInvariant() ?? "";
        string nm = card.cardName?.ToLowerInvariant() ?? "";
        string fn = card.name?.ToLowerInvariant() ?? "";

        string pA_id = parentA?.cardID?.ToLowerInvariant() ?? "";
        string pA_nm = parentA?.cardName?.ToLowerInvariant() ?? "";
        string pA_fn = parentA?.name?.ToLowerInvariant() ?? "";

        string pB_id = parentB?.cardID?.ToLowerInvariant() ?? "";
        string pB_nm = parentB?.cardName?.ToLowerInvariant() ?? "";
        string pB_fn = parentB?.name?.ToLowerInvariant() ?? "";

        bool matchA = IsCardMatch(id, pA_id) || IsCardMatch(nm, pA_nm) || IsCardMatch(fn, pA_fn) || IsCardMatch(id, pA_nm) || IsCardMatch(nm, pA_id);
        bool matchB = IsCardMatch(id, pB_id) || IsCardMatch(nm, pB_nm) || IsCardMatch(fn, pB_fn) || IsCardMatch(id, pB_nm) || IsCardMatch(nm, pB_id);

        return matchA || matchB;
    }

    private static bool IsCardMatch(string id, string pattern)
    {
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(pattern)) return false;
        if (id == pattern) return true;

        string cleanId = id.StartsWith("creature_") ? id.Substring(9) : id;
        string cleanPattern = pattern.StartsWith("creature_") ? pattern.Substring(9) : pattern;
        if (cleanId == cleanPattern) return true;

        // Strict rejection: Fox is wild and has NO breeding recipe; NEVER match Fernkin / Grassfox!
        if ((cleanId == "fox" || cleanId.Contains("cáo")) && (cleanPattern.Contains("fernkin") || cleanPattern.Contains("grassfox"))) return false;
        if ((cleanPattern == "fox" || cleanPattern.Contains("cáo")) && (cleanId.Contains("fernkin") || cleanId.Contains("grassfox"))) return false;

        // Strict rejection: Normal Cow is NOT Highland Cow (Heathorn)!
        if (cleanId == "cow" && (cleanPattern.Contains("highlandcow") || cleanPattern.Contains("heathorn"))) return false;
        if (cleanPattern == "cow" && (cleanId.Contains("highlandcow") || cleanId.Contains("heathorn"))) return false;

        // Common aliases
        if ((id.Contains("capybara") || id.Contains("pebbara")) && (pattern.Contains("capybara") || pattern.Contains("pebbara"))) return true;
        if ((id.Contains("deer") || id.Contains("bramblet") || id.Contains("nai")) && (pattern.Contains("deer") || pattern.Contains("bramblet") || pattern.Contains("nai"))) return true;
        if ((id.Contains("swan") || id.Contains("lotelle") || id.Contains("lotusswan") || id.Contains("thien nga")) && (pattern.Contains("swan") || pattern.Contains("lotelle") || pattern.Contains("lotusswan") || pattern.Contains("thien nga"))) return true;
        if ((id.Contains("mudskipper") || id.Contains("rivlet") || id.Contains("otter") || id.Contains("thoi loi")) && (pattern.Contains("mudskipper") || pattern.Contains("rivlet") || pattern.Contains("otter") || pattern.Contains("thoi loi"))) return true;
        if ((id.Contains("frog") || id.Contains("reedle") || id.Contains("puddleaf") || id.Contains("blossomfrog") || id.Contains("ech")) && (pattern.Contains("frog") || pattern.Contains("reedle") || pattern.Contains("puddleaf") || pattern.Contains("blossomfrog") || pattern.Contains("ech"))) return true;
        if ((id.Contains("cow_1") || id.Contains("highlandcow") || id.Contains("heathorn") || id.Contains("bo long dai")) && (pattern.Contains("cow_1") || pattern.Contains("highlandcow") || pattern.Contains("heathorn") || pattern.Contains("bo long dai"))) return true;
        if ((id.Contains("caterpillar") || id.Contains("petaluff") || id.Contains("sau") || id.Contains("buom")) && (pattern.Contains("caterpillar") || pattern.Contains("petaluff") || pattern.Contains("sau") || pattern.Contains("buom"))) return true;
        if ((id.Contains("squirrel") || id.Contains("spriglide") || id.Contains("flyingsquirrel") || id.Contains("soc")) && (pattern.Contains("squirrel") || pattern.Contains("spriglide") || pattern.Contains("flyingsquirrel") || pattern.Contains("soc"))) return true;
        if ((id.Contains("peacock") || id.Contains("galume") || id.Contains("cong")) && (pattern.Contains("peacock") || pattern.Contains("galume") || pattern.Contains("cong"))) return true;
        if ((id.Contains("dandrift") || id.Contains("flowerdog") || id.Contains("cho hoa") || id.Contains("chó hoa")) && (pattern.Contains("dandrift") || pattern.Contains("flowerdog") || pattern.Contains("cho hoa") || pattern.Contains("chó hoa"))) return true;
        if ((id.Contains("fernkin") || id.Contains("grassfox")) && (pattern.Contains("fernkin") || pattern.Contains("grassfox"))) return true;
        if ((id.Contains("heliko") || id.Contains("parrot") || id.Contains("vet")) && (pattern.Contains("heliko") || pattern.Contains("parrot") || pattern.Contains("vet"))) return true;

        if (cleanId.Length > 3 && cleanPattern.Length > 3)
        {
            if (cleanId.Contains(cleanPattern) || cleanPattern.Contains(cleanId)) return true;
        }

        return false;
    }
}
