using System;
using System.Collections.Generic;

/// <summary>
/// Bản "Remaster hybrid creatures" (Acs, 07/12/2026) xoá 7 thú lai cũ. Save cũ của người chơi vẫn có thể còn
/// thẻ trên tay, thú đã đặt, thú cất trong bộ bài hoặc kết quả ấp của 7 loài này. Khi nạp save, đổi chúng sang
/// thú lai mới của cùng cặp bố mẹ (cùng bậc) để người chơi không mất thú và không sinh ra thẻ không có model.
///
/// Không đụng tới pendingMarketOps / pendingTradeOps: các thao tác đó đang chờ server xác nhận theo đúng cardId cũ.
/// </summary>
public static class ObsoleteHybridMigration
{
    // Thú cũ -> thú mới cùng cặp bố mẹ (BreedingManager.CanonicalRecipes)
    private static readonly Dictionary<string, string> s_Remap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "bloomhorn",    "florawisp" },     // Dandrift + Heathorn
        { "featherglide", "silenepuff" },    // Galume + Spriglide
        { "braluff",      "pinepang" },      // Bramblet + Petaluff
        { "fernbara",     "rilljay" },       // Fernkin + Pebbara
        { "lotriv",       "koipetal" },      // Lotelle + Rivlet
        { "raincroak",    "quetzalcroak" },  // Puddleaf + Heliko
        { "mossgarg",     "karstshell" },    // Epic cũ -> Epic mới
    };

    private const string CreaturePrefix = "creature_";

    // Thẻ "Lower Land" cũ: thẻ "Raise / Lower Land" đã đổi được cả hai hướng, nên gộp chồng Lower vào chồng Raise.
    private const string LowerLandCardId = "terraform.lower";
    private const string RaiseLowerCardId = "terraform.raise";

    // Hai thẻ sinh vật bản cũ trùng ID với bản chính thức: tự gộp sang bản chính thức khi nạp save.
    private const string LegacyCowCardId = "cow_1";
    private const string CanonicalHeathornCardId = "creature_highlandcow";
    private const string LegacyCraggleCardId = "creature_craggle";
    private const string CanonicalCraggleCardId = "creature_mossycrab";
    // Reedle bản cũ (MudskipperSpecies, Ground) trùng với Reedle chính thức trong SpeciesMappingRegistry.
    private const string LegacyReedleCardId = "creature_mudskipper";
    private const string CanonicalReedleCardId = "creature_reedle";

    /// <summary>Đổi cardID thẻ thú cũ/trùng sang bản chính thức (vd creature_mudskipper -> creature_reedle). Không đổi thì trả về nguyên ID.</summary>
    public static string CanonicalCreatureCardId(string cardId)
    {
        if (string.IsNullOrEmpty(cardId) || string.Equals(cardId, LowerLandCardId, StringComparison.OrdinalIgnoreCase))
            return cardId;
        return TryRemapLegacyCardId(cardId, out string remapped) ? remapped : cardId;
    }

    private static bool TryRemapLegacyCardId(string cardId, out string remapped)
    {
        if (TryRemap(cardId, out remapped)) return true;
        if (string.Equals(cardId, LowerLandCardId, StringComparison.OrdinalIgnoreCase))
        {
            remapped = RaiseLowerCardId;
            return true;
        }
        if (string.Equals(cardId, LegacyCowCardId, StringComparison.OrdinalIgnoreCase))
        {
            remapped = CanonicalHeathornCardId;
            return true;
        }
        if (string.Equals(cardId, LegacyCraggleCardId, StringComparison.OrdinalIgnoreCase))
        {
            remapped = CanonicalCraggleCardId;
            return true;
        }
        if (string.Equals(cardId, LegacyReedleCardId, StringComparison.OrdinalIgnoreCase))
        {
            remapped = CanonicalReedleCardId;
            return true;
        }
        remapped = cardId;
        return false;
    }

    public static bool IsObsolete(string cardOrSpeciesId) => TryRemap(cardOrSpeciesId, out _);

    /// <summary>Đổi "creature_bloomhorn" -> "creature_florawisp", "bloomhorn" -> "florawisp". Trả về false nếu không phải thú đã xoá.</summary>
    public static bool TryRemap(string cardOrSpeciesId, out string remapped)
    {
        remapped = cardOrSpeciesId;
        if (string.IsNullOrWhiteSpace(cardOrSpeciesId)) return false;

        string trimmed = cardOrSpeciesId.Trim();
        bool hasPrefix = trimmed.StartsWith(CreaturePrefix, StringComparison.OrdinalIgnoreCase);
        string key = hasPrefix ? trimmed.Substring(CreaturePrefix.Length) : trimmed;
        if (!s_Remap.TryGetValue(key, out string newKey)) return false;

        remapped = hasPrefix ? CreaturePrefix + newKey : newKey;
        return true;
    }

    /// <summary>Đổi ID trong save kinh tế (bộ bài, thú cất, sổ thú, buồng ấp). Trả về true nếu có thay đổi.</summary>
    public static bool Migrate(EconomySaveData data)
    {
        if (data == null) return false;
        bool changed = false;

        if (data.hand != null)
        {
            var merged = new List<HandCardStack>(data.hand.Count);
            var byId = new Dictionary<string, HandCardStack>(StringComparer.OrdinalIgnoreCase);
            foreach (var stack in data.hand)
            {
                if (stack == null) continue;
                if (TryRemapLegacyCardId(stack.cardId, out string id))
                {
                    stack.cardId = id;
                    changed = true;
                }
                if (!string.IsNullOrEmpty(stack.cardId) && byId.TryGetValue(stack.cardId, out HandCardStack existing))
                {
                    existing.count += stack.count;   // gộp với chồng thẻ mới đã có sẵn
                    changed = true;
                    continue;
                }
                if (!string.IsNullOrEmpty(stack.cardId)) byId[stack.cardId] = stack;
                merged.Add(stack);
            }
            data.hand = merged;
        }

        if (data.storedCreatures != null)
        {
            foreach (var stored in data.storedCreatures)
            {
                if (stored != null && TryRemapLegacyCardId(stored.cardId, out string id))
                {
                    stored.cardId = id;
                    changed = true;
                }
            }
        }

        if (data.discoveredCreatureIds != null)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var kept = new List<string>(data.discoveredCreatureIds.Count);
            foreach (string raw in data.discoveredCreatureIds)
            {
                string id = raw;
                if (TryRemapLegacyCardId(raw, out string remapped)) { id = remapped; changed = true; }
                if (string.IsNullOrEmpty(id) || !seen.Add(id)) { changed |= !string.IsNullOrEmpty(id); continue; }
                kept.Add(id);
            }
            data.discoveredCreatureIds = kept;
        }

        if (data.breedingChambers != null)
        {
            foreach (var chamber in data.breedingChambers)
            {
                if (chamber == null) continue;
                if (TryRemap(chamber.rolledOffspringCardId, out string offspring))
                {
                    chamber.rolledOffspringCardId = offspring;
                    changed = true;
                }
                if (ContainsObsoleteName(chamber.recipeName))
                {
                    // Để trống: BreedingManager.ResolveRecipeFromSave sẽ tìm công thức mới theo cặp bố mẹ.
                    chamber.recipeName = string.Empty;
                    changed = true;
                }
            }
        }

        return changed;
    }

    /// <summary>Đổi ID thẻ của thú đã đặt trên đảo. Trả về true nếu có thay đổi.</summary>
    public static bool Migrate(WorldSaveData data)
    {
        if (data == null || data.placements == null) return false;
        bool changed = false;
        foreach (var placement in data.placements)
        {
            if (placement != null && TryRemap(placement.cardID, out string id))
            {
                placement.cardID = id;
                changed = true;
            }
        }
        return changed;
    }

    /// <summary>True nếu chuỗi (cardID, tên thẻ, tên recipe…) chứa tên một trong 7 thú lai cũ.</summary>
    public static bool ContainsObsoleteHybridName(string text) => ContainsObsoleteName(text);

    private static bool ContainsObsoleteName(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        foreach (string oldKey in s_Remap.Keys)
            if (text.IndexOf(oldKey, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }
}
