using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Manages the state of a single incubation chamber (test tube slot).
/// Tracks which parents are selected, incubation timer, and completion state.
/// Pure data/logic – no Unity UI knowledge.
/// </summary>
[Serializable]
public class BreedingChamberState
{
    public enum Status { Empty, Incubating, Done }

    public Status status = Status.Empty;
    public CardData parentA;
    public CardData parentB;
    public BreedingRecipe recipe;
    public CardData rolledOffspring;
    public BreedingCatalystType catalystType = BreedingCatalystType.None;
    public bool hasRerolled;

    // Incubation progress (0–1)
    public float progress;
    public float totalSeconds;
    public float elapsedSeconds;

    public bool IsReady => status == Status.Done;
    public bool IsEmpty => status == Status.Empty;
    public bool IsBusy => status == Status.Incubating;
    public float RemainingSeconds => Mathf.Max(0f, totalSeconds - elapsedSeconds);

    public void StartIncubation(CardData a, CardData b, BreedingRecipe r, float durationMultiplier = 1f, BreedingCatalystType catalyst = BreedingCatalystType.None)
    {
        parentA = a;
        parentB = b;
        recipe = r;
        catalystType = catalyst;
        hasRerolled = false;
        float mult = Mathf.Clamp(durationMultiplier, 0.25f, 1f);
        if (r != null)
        {
            if (r.incubationSeconds > 0f && r.incubationSeconds < 600f)
            {
                r.incubationSeconds *= 60f;
            }
            int h = Mathf.FloorToInt(r.incubationSeconds / 3600f);
            int m = Mathf.FloorToInt((r.incubationSeconds % 3600f) / 60f);
            r.durationDisplay = $"{h:D2}h {m:D2}m";
            totalSeconds = Mathf.Max(1f, r.incubationSeconds * mult);
        }
        else
        {
            totalSeconds = Mathf.Max(1f, 6300f * mult); // 01h 45m default
        }
        elapsedSeconds = 0f;
        progress = 0f;
        status = Status.Incubating;
        rolledOffspring = r != null ? r.RollOffspring(catalyst) : null;
    }

    public void Tick(float deltaSeconds)
    {
        if (status != Status.Incubating) return;

        // Auto-heal active incubation only if started with legacy test seconds when total was < 600s and unscaled recipe was < 600s
        if (totalSeconds > 0f && totalSeconds < 600f && recipe != null && recipe.incubationSeconds < 600f)
        {
            recipe.incubationSeconds *= 60f;
            totalSeconds = recipe.incubationSeconds;
            elapsedSeconds = progress * totalSeconds;
        }

        elapsedSeconds = Mathf.Min(elapsedSeconds + deltaSeconds, totalSeconds);
        progress = totalSeconds > 0f ? elapsedSeconds / totalSeconds : 1f;
        if (progress >= 1f) status = Status.Done;
    }

    public void SpeedUp(float secondsToSkip)
    {
        if (status != Status.Incubating) return;
        Tick(secondsToSkip);
    }

    public void Reset()
    {
        status = Status.Empty;
        parentA = null;
        parentB = null;
        recipe = null;
        rolledOffspring = null;
        catalystType = BreedingCatalystType.None;
        hasRerolled = false;
        progress = 0f;
        totalSeconds = 0f;
        elapsedSeconds = 0f;
    }

    public string FormatTimeRemaining()
    {
        float remaining = Mathf.Max(0f, totalSeconds - elapsedSeconds);
        int hours = Mathf.FloorToInt(remaining / 3600f);
        int mins = Mathf.FloorToInt((remaining % 3600f) / 60f);
        int secs = Mathf.FloorToInt(remaining % 60f);
        if (hours > 0) return $"{hours:D2}h {mins:D2}m {secs:D2}s";
        if (mins > 0) return $"{mins:D2}m {secs:D2}s";
        return $"{secs:D2}s";
    }
}

/// <summary>
/// Runtime manager for the Creation Lab (Breeding System).
/// Governs 3 incubation chambers, recipe lookup, and reward delivery.
/// Unlocking chambers 2 & 3 is currently gated (future progression feature).
/// </summary>
public class BreedingManager : MonoBehaviour
{
    public static BreedingManager Instance { get; private set; }

    [Header("Recipes")]
    [Tooltip("All breeding recipes available in the game. Drag BreedingRecipe assets here.")]
    [SerializeField] private List<BreedingRecipe> recipes = new List<BreedingRecipe>();

    [Header("Chamber Settings")]
    [Tooltip("Total number of chambers. Currently only chamber 0 is unlocked.")]
    [SerializeField] private int totalChambers = 3;

    [Tooltip("How many chambers are unlocked at game start (3 = all three tubes active).")]
    [SerializeField] private int unlockedChambers = 3;

    [Header("Speed-Up Cost")]
    [Tooltip("Coin cost to instantly complete one incubation.")]
    [SerializeField] private int speedUpCoinCost = 300;

    // ---- State ----
    private BreedingChamberState[] chambers;

    private readonly struct HybridCardSpec
    {
        public readonly string key;
        public readonly string displayName;
        public readonly CardRarity rarity;
        public readonly string islandId;
        public readonly int baseScore;
        public readonly AnimalLocomotionType locomotion;

        public HybridCardSpec(string key, string displayName, CardRarity rarity, string islandId, int baseScore, AnimalLocomotionType locomotion)
        {
            this.key = key;
            this.displayName = displayName;
            this.rarity = rarity;
            this.islandId = islandId;
            this.baseScore = baseScore;
            this.locomotion = locomotion;
        }
    }

    private static readonly HybridCardSpec[] s_HybridSpecs = new[]
    {
        // Starter Island (6)
        new HybridCardSpec("florawisp",    "Florawisp",    CardRarity.Common, "starter",  8, AnimalLocomotionType.Flying),
        new HybridCardSpec("breezehorn",   "Breezehorn",   CardRarity.Epic,   "starter", 16, AnimalLocomotionType.Ground),
        new HybridCardSpec("silenepuff",   "Silenepuff",   CardRarity.Common, "starter",  8, AnimalLocomotionType.Ground),
        new HybridCardSpec("prismagale",   "Prismagale",   CardRarity.Legend, "starter", 24, AnimalLocomotionType.Flying),
        new HybridCardSpec("pinepang",     "Pinepang",     CardRarity.Common, "starter",  8, AnimalLocomotionType.Ground),
        new HybridCardSpec("sylvaegis",    "Sylvaegis",    CardRarity.Legend, "starter", 24, AnimalLocomotionType.Ground),
        // Wet Island (6)
        new HybridCardSpec("rilljay",      "Rilljay",      CardRarity.Common, "wet",      8, AnimalLocomotionType.Flying),
        new HybridCardSpec("karstshell",   "Karstshell",   CardRarity.Epic,   "wet",     16, AnimalLocomotionType.Amphibian),
        new HybridCardSpec("koipetal",     "Koipetal",     CardRarity.Common, "wet",      8, AnimalLocomotionType.Swimming),
        new HybridCardSpec("seraphin",     "Seraphin",     CardRarity.Legend, "wet",     24, AnimalLocomotionType.Amphibian),
        new HybridCardSpec("quetzalcroak", "Quetzalcroak", CardRarity.Common, "wet",      8, AnimalLocomotionType.Flying),
        new HybridCardSpec("tropiflora",   "Tropiflora",   CardRarity.Legend, "wet",     24, AnimalLocomotionType.Ground),
    };

    public static bool IsNewHybridKey(string rawNameOrId)
    {
        if (string.IsNullOrEmpty(rawNameOrId)) return false;
        string lower = rawNameOrId.ToLowerInvariant();
        for (int i = 0; i < s_HybridSpecs.Length; i++)
        {
            if (lower.Contains(s_HybridSpecs[i].key)) return true;
        }
        return false;
    }

    public static GameObject LoadPrefabSafe(string path)
    {
        var go = Resources.Load<GameObject>(path);
        // Đường dẫn "Assets/..." chỉ nạp được bằng AssetDatabase trong Editor.
        // Bản build tra model trong Resources/CreatureModelRegistry (Tools > LumiWorld > Liên kết model thú lai).
        if (go == null) go = CreatureModelRegistry.Find(path);
#if UNITY_EDITOR
        if (go == null) go = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
#endif
        return go;
    }

    private static readonly Dictionary<string, AnimalSpeciesData> s_HybridSpeciesCache = new Dictionary<string, AnimalSpeciesData>(StringComparer.OrdinalIgnoreCase);

    public static AnimalSpeciesData GetOrCreateHybridSpecies(string speciesKey, string displayName, AnimalLocomotionType loco = AnimalLocomotionType.Ground)
    {
        if (string.IsNullOrEmpty(speciesKey)) return null;
        string lk = speciesKey.ToLowerInvariant().Replace("creature_", "").Trim();
        if (s_HybridSpeciesCache.TryGetValue(lk, out var existing) && existing != null)
            return existing;

#if UNITY_EDITOR
        string assetSpecies = $"Assets/Data/Species/{displayName}Species.asset";
        var loaded = UnityEditor.AssetDatabase.LoadAssetAtPath<AnimalSpeciesData>(assetSpecies);
        if (loaded != null)
        {
            s_HybridSpeciesCache[lk] = loaded;
            return loaded;
        }
#endif

        var sp = ScriptableObject.CreateInstance<AnimalSpeciesData>();
        sp.name = $"{displayName ?? speciesKey}Species";
        sp.speciesID = lk;
        sp.speciesName = displayName ?? speciesKey;
        sp.description = $"{displayName} hybrid creature.";
        sp.locomotionType = loco;
        sp.baseWalkSpeed = 0.52f;
        sp.baseRunSpeed = 1.1f;
        sp.yOffset = 0f;
        sp.personalRadius = 0.36f;
        s_HybridSpeciesCache[lk] = sp;
        return sp;
    }

    private static void CopyMissingVisualsFromResourceCard(CardData card, string resourceCardName)
    {
        if (card == null || string.IsNullOrEmpty(resourceCardName)) return;
        var src = Resources.Load<CardData>($"Cards/{resourceCardName}");
        if (src == null || src == card) return;
        if (card.cardImage == null && src.cardImage != null) card.cardImage = src.cardImage;
        if (card.prefabToPlace == null && src.prefabToPlace != null) card.prefabToPlace = src.prefabToPlace;
        if (card.animalSpeciesData == null && src.animalSpeciesData != null) card.animalSpeciesData = src.animalSpeciesData;
        if ((card.allowedTilePrefabs == null || card.allowedTilePrefabs.Count == 0) && src.allowedTilePrefabs != null && src.allowedTilePrefabs.Count > 0)
            card.allowedTilePrefabs = new List<GameObject>(src.allowedTilePrefabs);
    }

    public static bool IsHybridCard(CardData card)
    {
        if (card == null) return false;
        if (card.IsTileTransformCard() || card.IsRiverCard() || card.IsSettlementCard() || card.isTerraformTool || card.replacesTile)
            return false;
        string id = (card.cardID ?? "").ToLowerInvariant();
        string nm = (card.cardName ?? card.name ?? "").ToLowerInvariant();
        return HasKnownHybridName(id, nm);
    }

    /// <summary>
    /// Khôi phục các thẻ không phải thú lai (như Rain, River, Terrain...) nếu từng bị ghi bẩn trên RAM.
    /// </summary>
    public static void SanitizeNonHybridCardIfCorrupted(CardData card)
    {
        if (card == null) return;
        string id = (card.cardID ?? "").ToLowerInvariant();
        string nm = (card.cardName ?? card.name ?? "").ToLowerInvariant();
        if (HasKnownHybridName(id, nm))
            return;

        if (card.replacesTile || card.isTriangleRain || (card.transformRules != null && card.transformRules.Count > 0) ||
            id == "rain" || id.StartsWith("rain.") || nm == "rain" || nm == "pouring rain")
        {
            card.cardType = CardType.Special;
            card.occupiesTile = false;
            card.animalSpeciesData = null;
            return;
        }

        if (card.isTerraformTool || id == "raise" || id == "lower")
        {
            card.cardType = CardType.Special;
            card.occupiesTile = false;
            card.animalSpeciesData = null;
            return;
        }

        if (card.isRiverCard || id == "river")
        {
            card.occupiesTile = false;
            card.animalSpeciesData = null;
            return;
        }

        if (card.isSettlementCard || id == "medieval_village" || id == "breeding_tower")
        {
            card.cardType = CardType.Building;
            card.animalSpeciesData = null;
            return;
        }

        if (id.StartsWith("leafwood") || id.StartsWith("bloomfield") || id.StartsWith("windheath"))
        {
            card.cardType = CardType.Terrain;
            card.occupiesTile = false;
            card.animalSpeciesData = null;
        }
    }

    public static void EnsureCardFullyConfigured(CardData card)
    {
        if (card == null) return;
        if (card.IsTileTransformCard() || card.IsRiverCard() || card.IsSettlementCard() || card.isTerraformTool || card.replacesTile)
            return;

        string id = (card.cardID ?? "").ToLowerInvariant();
        string nm = (card.cardName ?? card.name ?? "").ToLowerInvariant();
        string an = (card.name ?? "").ToLowerInvariant();

        if (id.Contains("peacock") || nm.Contains("galume") || id.Contains("galume") || nm.Contains("peacock"))
        {
            card.cardID = "creature_peacock";
            card.cardName = "Galume";
            card.cardType = CardType.Creature;
            card.occupiesTile = true;
            if (card.cardImage == null)
                card.cardImage = CreationLabUI.LoadSpriteSafe("CreatureAvatars/06_Galume")
                              ?? CreationLabUI.LoadSpriteSafe("CreatureAvatars/Galume");
            if (card.prefabToPlace == null)
                card.prefabToPlace = LoadPrefabSafe("CreatureModels/chimcong_anm")
                                  ?? LoadPrefabSafe("Assets/Zoo_model3d/model_anm/chimcong_anm.prefab")
                                  ?? LoadPrefabSafe("Assets/Project/Resources/CreatureModels/chimcong_anm.prefab")
                                  ?? LoadPrefabSafe("Assets/Zoo_model3d/animation/chimcong_anm.glb");
            return;
        }

        if (id.Contains("petaluff") || nm.Contains("petaluff") || id.Contains("caterpillar") || nm.Contains("caterpillar"))
        {
            CopyMissingVisualsFromResourceCard(card, "Caterpillar");
            card.cardID = "creature_caterpillar";
            card.cardName = "Petaluff";
            if (card.cardImage == null) card.cardImage = CreationLabUI.LoadSpriteSafe("CreatureAvatars/04_Petaluff");
            card.cardType = CardType.Creature;
            card.occupiesTile = true;
            return;
        }

        for (int i = 0; i < s_HybridSpecs.Length; i++)
        {
            HybridCardSpec spec = s_HybridSpecs[i];
            if (!id.Contains(spec.key) && !nm.Contains(spec.key) && !an.Contains(spec.key))
                continue;

            CopyMissingVisualsFromResourceCard(card, spec.displayName);
            card.cardID = $"creature_{spec.key}";
            card.cardName = spec.displayName;
            card.cardType = CardType.Creature;
            card.rarity = spec.rarity;
            card.islandId = spec.islandId;
            if (card.baseScore < spec.baseScore) card.baseScore = spec.baseScore;
            card.occupiesTile = true;
            if (card.allowedTilePrefabs == null) card.allowedTilePrefabs = new List<GameObject>();

            if (card.animalSpeciesData == null)
                card.animalSpeciesData = GetOrCreateHybridSpecies(spec.key, spec.displayName, spec.locomotion);
            if (card.cardImage == null)
                card.cardImage = CreationLabUI.LoadSpriteSafe($"UI_Breeding/Cards/{spec.key}_card")
                              ?? CreationLabUI.LoadSpriteSafe($"CreatureAvatars/Avatar_{spec.displayName}");
            if (card.prefabToPlace == null)
                card.prefabToPlace = LoadPrefabSafe($"CreatureModels/{spec.displayName}_anm")
                                  ?? LoadPrefabSafe($"Assets/Project/Resources/CreatureModels/{spec.displayName}_anm.prefab")
                                  ?? LoadPrefabSafe($"Assets/Zoo_model3d/animation/Hybrids/{spec.displayName}_anm.glb");
            return;
        }
    }

    /// <summary>Tên các thú lai cần cấu hình tự động; tách khỏi hàm để dùng cho kiểm tra catch-all.</summary>
    private static bool HasKnownHybridName(string id, string nm)
    {
        return IsNewHybridKey(id) || IsNewHybridKey(nm);
    }

    /// <summary>true nếu thẻ là thú lai mà BreedingManager tự cấu hình được.</summary>
    public static bool IsKnownHybridCard(CardData card)
    {
        if (card == null) return false;
        string id = (card.cardID ?? "").ToLowerInvariant();
        string nm = (card.cardName ?? card.name ?? "").ToLowerInvariant();
        return HasKnownHybridName(id, nm);
    }

    // ---- Events ----
    public event Action<int> OnChamberStateChanged;   // chamber index
    public event Action<int, CardData> OnBreedingComplete; // chamber index, offspring

    private EconomySaveSystem subscribedSaveSystem;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        chambers = new BreedingChamberState[totalChambers];
        for (int i = 0; i < totalChambers; i++)
            chambers[i] = new BreedingChamberState();

        // Auto-load recipes from Resources if list is empty
        if (recipes.Count == 0)
        {
            var loaded = Resources.LoadAll<BreedingRecipe>("Breeding");
            if (loaded != null && loaded.Length > 0)
            {
                recipes.AddRange(loaded);
            }
        }
        EnsureDefaultRecipes();
    }

    private void Start()
    {
        if (!WorldLaunch.IsVisit && !SaveSync.SavesSuspended)
        {
            LoadFromSave();
        }
    }

    private void OnDestroy()
    {
        if (subscribedSaveSystem != null)
        {
            subscribedSaveSystem.PreparingSave -= CaptureToSave;
            subscribedSaveSystem = null;
        }
        if (Instance == this) Instance = null;
    }

    public static CardData ResolveCardSafe(string cardName, params string[] searchKeys)
    {
        if (string.IsNullOrEmpty(cardName)) return null;

        // 1. Try main catalog first (WorldSaveSystem, Resources, or AssetDatabase)
        CardData fromCat = FindCardFromMainCatalog(cardName, searchKeys);
        if (fromCat != null) return fromCat;

        // 2. Try from any active CardUI in scene (matches whatever player has in hand!)
        var cardUIs = UnityEngine.Object.FindObjectsByType<CardUI>(FindObjectsInactive.Include);
        if (cardUIs != null && cardUIs.Length > 0)
        {
            string targetLower = cardName.ToLowerInvariant();
            foreach (var cui in cardUIs)
            {
                if (cui == null || cui.CardData == null) continue;
                var item = cui.CardData;
                string id = item.cardID?.ToLowerInvariant() ?? "";
                string nm = item.cardName?.ToLowerInvariant() ?? "";
                string fn = item.name.ToLowerInvariant();

                if (targetLower.Contains("fernkin") && (fn == "fox" || nm == "fox" || id == "creature_fox"))
                    continue;

                if (fn == targetLower || nm == targetLower || id == targetLower || id == $"creature_{targetLower}")
                    return item;

                if (searchKeys != null)
                {
                    foreach (var k in searchKeys)
                    {
                        if (string.IsNullOrEmpty(k)) continue;
                        string lk = k.ToLowerInvariant();
                        if (lk == "fox" && targetLower.Contains("fernkin")) continue;
                        if (id.Contains(lk) || nm.Contains(lk) || fn.Contains(lk))
                            return item;
                    }
                }
            }
        }

#if UNITY_EDITOR
        // 3. Search directly in Editor AssetDatabase
        string[] foundGuids = UnityEditor.AssetDatabase.FindAssets($"t:CardData {cardName}");
        if (foundGuids != null && foundGuids.Length > 0)
        {
            foreach (var guid in foundGuids)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                var loadedCard = UnityEditor.AssetDatabase.LoadAssetAtPath<CardData>(path);
                if (loadedCard != null) return loadedCard;
            }
        }
#endif

        CardData c = Resources.Load<CardData>($"Cards/{cardName}");
        if (c != null) return c;
        c = Resources.Load<CardData>($"Cards/Creature/{cardName}");
        if (c != null) return c;

        var all = Resources.LoadAll<CardData>("");
        string targetLower2 = cardName.ToLowerInvariant();

        // Pass 1: Exact matches
        foreach (var item in all)
        {
            if (item == null) continue;
            string id = item.cardID?.ToLowerInvariant() ?? "";
            string nm = item.cardName?.ToLowerInvariant() ?? "";
            string fn = item.name.ToLowerInvariant();
            if (fn == targetLower2 || nm == targetLower2 || id == targetLower2 || id == $"creature_{targetLower2}")
                return item;
        }

        // Pass 2: Search keys match (strictly never match Fox for Fernkin)
        foreach (var item in all)
        {
            if (item == null) continue;
            string id = item.cardID?.ToLowerInvariant() ?? "";
            string nm = item.cardName?.ToLowerInvariant() ?? "";
            string fn = item.name.ToLowerInvariant();

            if (targetLower2.Contains("fernkin") && (fn == "fox" || nm == "fox" || id == "creature_fox"))
                continue;

            foreach (var k in searchKeys)
            {
                if (string.IsNullOrEmpty(k)) continue;
                string lk = k.ToLowerInvariant();
                if (lk == "fox" && targetLower2.Contains("fernkin")) continue;

                if (id.Contains(lk) || nm.Contains(lk) || fn.Contains(lk))
                    return item;
            }
        }

        // 4. Fallback runtime instance so recipes are never empty
        var fallback = ScriptableObject.CreateInstance<CardData>();
        fallback.name = cardName;
        fallback.cardName = cardName;
        fallback.cardID = searchKeys != null && searchKeys.Length > 0 ? searchKeys[0] : $"creature_{cardName.ToLowerInvariant()}";
        fallback.cardType = CardType.Creature;
        EnsureCardFullyConfigured(fallback);
        return fallback;
    }

    /// <summary>
    /// Guarantees that the 6 symmetric multi-tier hybrid recipes (3 Starter + 3 Wet) exist.
    /// </summary>
    public void EnsureDefaultRecipes()
    {
        if (recipes == null) recipes = new List<BreedingRecipe>();

        // Assets/Data/Cards được ưu tiên cho thú lai; chỉ giữ một recipe cho mỗi cặp bố mẹ.
        RemoveDuplicateRecipes();

        // Remove any obsolete or legacy hybrid recipes
        recipes.RemoveAll(r => r == null ||
            r.name.Contains("Capybara_Deer") ||
            r.name.Contains("BlossomFrog_HighlandCow") ||
            r.name.Contains("BlossomFrog_Caterpillar") ||
            r.name.Contains("Bloomhorn") ||
            r.name.Contains("Featherglide") ||
            r.name.Contains("Fernbara") ||
            r.name.Contains("Lotriv") ||
            r.name.Contains("Mossgarg") ||
            r.name.Contains("Raincroak") ||
            r.name.Contains("Braluff") ||
            (r.name.Contains("Dandrift") && !r.name.Contains("Heathorn")) ||
            (r.name.Contains("Peacock") && !r.name.Contains("Squirrel") && !r.name.Contains("Spriglide")) ||
            (r.name.Contains("Galume") && !r.name.Contains("Squirrel") && !r.name.Contains("Spriglide")));

        // Resolve all 12 Base Parent Cards (6 Starter + 6 Wet, strictly never match wild Fox)
        CardData dandriftCard   = ResolveCardSafe("Dandrift", "creature_flowerdog", "flowerdog", "dandrift");
        CardData heathornCard   = ResolveCardSafe("Heathorn", "creature_highlandcow", "highlandcow", "heathorn");
        CardData galumeCard     = ResolveCardSafe("Galume", "creature_peacock", "peacock", "galume");
        CardData spriglideCard  = ResolveCardSafe("Spriglide", "creature_flyingsquirrel", "flyingsquirrel", "spriglide");
        CardData brambletCard   = ResolveCardSafe("Bramblet", "creature_deer", "deer", "bramblet");
        CardData petaluffCard   = ResolveCardSafe("Petaluff", "creature_caterpillar", "caterpillar", "petaluff");
        CardData fernkinCard    = ResolveCardSafe("Fernkin", "creature_grassfox", "grassfox", "fernkin");
        CardData pebbaraCard    = ResolveCardSafe("Pebbara", "creature_capybara", "capybara", "pebbara");
        CardData lotelleCard    = ResolveCardSafe("Lotelle", "creature_lotelle", "creature_lotusswan", "creature_swan", "lotelle", "swan");
        CardData rivletCard     = ResolveCardSafe("Rivlet", "creature_otter", "creature_mudskipper", "rivlet", "mudskipper", "otter");
        CardData puddleafCard   = ResolveCardSafe("Puddleaf", "creature_blossomfrog", "puddleaf", "blossomfrog");
        CardData helikoCard     = ResolveCardSafe("Heliko", "creature_parrot", "heliko", "parrot");

        // Resolve all 12 Hybrid Offspring Cards (6 Common + 2 Epic + 4 Legend)
        CardData florawispCard    = ResolveCardSafe("Florawisp", "florawisp");
        CardData breezehornCard   = ResolveCardSafe("Breezehorn", "breezehorn");
        CardData silenepuffCard   = ResolveCardSafe("Silenepuff", "silenepuff");
        CardData prismagaleCard   = ResolveCardSafe("Prismagale", "prismagale");
        CardData pinepangCard     = ResolveCardSafe("Pinepang", "pinepang");
        CardData sylvaegisCard    = ResolveCardSafe("Sylvaegis", "sylvaegis");
        CardData rilljayCard      = ResolveCardSafe("Rilljay", "rilljay");
        CardData karstshellCard   = ResolveCardSafe("Karstshell", "karstshell");
        CardData koipetalCard     = ResolveCardSafe("Koipetal", "koipetal");
        CardData seraphinCard     = ResolveCardSafe("Seraphin", "seraphin");
        CardData quetzalcroakCard = ResolveCardSafe("Quetzalcroak", "quetzalcroak");
        CardData tropifloraCard   = ResolveCardSafe("Tropiflora", "tropiflora");

        System.Action<string, CardData, CardData, CardData, CardData, CardData, float, float, float, float, int, string> ensureRecipe =
            (recName, pA, pB, goodOff, epicOff, legOff, gRate, eRate, lRate, sec, fee, dur) =>
        {
            if (pA == null || pB == null) return;
            var existing = recipes.Find(r => r != null && r.name == recName);
            if (existing == null)
            {
                existing = ScriptableObject.CreateInstance<BreedingRecipe>();
                existing.name = recName;
                recipes.Add(existing);
            }
            existing.parentA = pA;
            existing.parentB = pB;
            existing.offspring = goodOff;
            existing.epicOffspring = epicOff;
            existing.legendOffspring = legOff;
            existing.goodRate = gRate;
            existing.epicRate = eRate;
            existing.legendRate = lRate;
            existing.incubationSeconds = sec;
            existing.feeCoins = fee;
            existing.durationDisplay = dur;
        };

        // --- STARTER ISLAND (3 symmetric pairs) ---
        // Pair 1: Dandrift + Heathorn -> Florawisp (Common 98.5%) / Breezehorn (Epic 1.5%)
        ensureRecipe("Recipe_Dandrift_Heathorn_Florawisp", dandriftCard, heathornCard,
            florawispCard, breezehornCard, null, 0.985f, 0.015f, 0f, 6300f, 55, "01h 45m");

        // Pair 2: Galume + Spriglide -> Silenepuff (Common 99.5%) / Prismagale (Legend 0.5%)
        ensureRecipe("Recipe_Galume_Spriglide_Silenepuff", galumeCard, spriglideCard,
            silenepuffCard, null, prismagaleCard, 0.995f, 0f, 0.005f, 4800f, 50, "01h 20m");

        // Pair 3: Bramblet + Petaluff -> Pinepang (Common 99.5%) / Sylvaegis (Legend 0.5%)
        ensureRecipe("Recipe_Bramblet_Petaluff_Pinepang", brambletCard, petaluffCard,
            pinepangCard, null, sylvaegisCard, 0.995f, 0f, 0.005f, 5400f, 55, "01h 30m");

        // --- WET ISLAND (3 symmetric pairs) ---
        // Pair 4: Fernkin + Pebbara -> Rilljay (Common 98.5%) / Karstshell (Epic 1.5%)
        ensureRecipe("Recipe_Fernkin_Pebbara_Rilljay", fernkinCard, pebbaraCard,
            rilljayCard, karstshellCard, null, 0.985f, 0.015f, 0f, 8100f, 65, "02h 15m");

        // Pair 5: Lotelle + Rivlet -> Koipetal (Common 99.5%) / Seraphin (Legend 0.5%)
        ensureRecipe("Recipe_Lotelle_Rivlet_Koipetal", lotelleCard, rivletCard,
            koipetalCard, null, seraphinCard, 0.995f, 0f, 0.005f, 9900f, 75, "02h 45m");

        // Pair 6: Puddleaf + Heliko -> Quetzalcroak (Common 99.5%) / Tropiflora (Legend 0.5%)
        ensureRecipe("Recipe_Puddleaf_Heliko_Quetzalcroak", puddleafCard, helikoCard,
            quetzalcroakCard, null, tropifloraCard, 0.995f, 0f, 0.005f, 7200f, 60, "02h 00m");

        // Ensure all hybrid cards are fully configured
        foreach (var r in recipes)
        {
            if (r != null)
            {
                if (r.offspring != null) EnsureCardFullyConfigured(r.offspring);
                if (r.epicOffspring != null) EnsureCardFullyConfigured(r.epicOffspring);
                if (r.legendOffspring != null) EnsureCardFullyConfigured(r.legendOffspring);
            }
        }
    }

    /// <summary>
    /// Recipe do Awake nạp từ Resources/Breeding cộng recipe dựng trong EnsureDefaultRecipes có thể cùng cặp
    /// bố mẹ. Thẻ thú lai và bản sao recipe đã biến mất (không nằm trong Resources) sẽ để lại recipe trống;
    /// giữ bản có đủ thông tin nhất để ClaimOffspring không sinh ra thú lai không có model.
    /// </summary>
    private void RemoveDuplicateRecipes()
    {
        if (recipes == null) return;
        var kept = new List<BreedingRecipe>();
        for (int i = 0; i < recipes.Count; i++)
        {
            BreedingRecipe candidate = recipes[i];
            if (candidate == null) continue;
            if (candidate.parentA == null || candidate.parentB == null) { kept.Add(candidate); continue; }

            int same = kept.FindIndex(k => k != null && k.parentA != null && k.parentB != null && k.Matches(candidate.parentA, candidate.parentB));
            if (same < 0) { kept.Add(candidate); continue; }
            if (RecipeVarietyScore(candidate) > RecipeVarietyScore(kept[same])) kept[same] = candidate;
        }
        recipes = kept;
    }

    private static int RecipeVarietyScore(BreedingRecipe recipe)
    {
        if (recipe == null) return 0;
        int score = recipe.offspring != null ? 1 : 0;
        if (recipe.epicOffspring != null) score++;
        if (recipe.legendOffspring != null) score++;
        return score;
    }

    private static CardData FindCardFromMainCatalog(string exactId, params string[] keywords)
    {
        CardCatalog catalog = WorldSaveSystem.Instance != null ? WorldSaveSystem.Instance.Cards : null;
        if (catalog == null)
        {
            var wss = UnityEngine.Object.FindAnyObjectByType<WorldSaveSystem>();
            if (wss != null) catalog = wss.Cards;
        }
        if (catalog == null)
        {
            catalog = Resources.Load<CardCatalog>("CardCatalog");
        }
#if UNITY_EDITOR
        if (catalog == null)
        {
            catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<CardCatalog>("Assets/Project/Resources/CardCatalog.asset")
                   ?? UnityEditor.AssetDatabase.LoadAssetAtPath<CardCatalog>("Assets/Data/Save/CardCatalog.asset");
        }
#endif
        if (catalog == null) return null;

        if (!string.IsNullOrEmpty(exactId))
        {
            // Avoid CardCatalog.Find's fallback into this resolver, which would recurse.
            CardData exact = catalog.FindIndexed(exactId);
            if (exact != null)
            {
                EnsureCardFullyConfigured(exact);
                return exact;
            }
        }

        var all = catalog.AllCards;
        if (all == null || keywords == null || keywords.Length == 0) return null;

        // Pass 1: Exact matches
        for (int i = 0; i < all.Count; i++)
        {
            CardData c = all[i];
            if (c == null) continue;
            string id = c.cardID?.ToLowerInvariant() ?? "";
            string nm = c.cardName?.ToLowerInvariant() ?? "";
            string an = c.name?.ToLowerInvariant() ?? "";
            for (int k = 0; k < keywords.Length; k++)
            {
                string kw = keywords[k]?.ToLowerInvariant();
                if (string.IsNullOrEmpty(kw)) continue;
                if (exactId != null && exactId.ToLowerInvariant().Contains("fernkin") && (id == "creature_fox" || nm == "fox" || an == "fox")) continue;
                if (id == kw || nm == kw || an == kw || id == $"creature_{kw}")
                    return c;
            }
        }

        // Pass 2: Substring matches
        for (int i = 0; i < all.Count; i++)
        {
            CardData c = all[i];
            if (c == null) continue;
            string id = c.cardID?.ToLowerInvariant() ?? "";
            string nm = c.cardName?.ToLowerInvariant() ?? "";
            string an = c.name?.ToLowerInvariant() ?? "";
            for (int k = 0; k < keywords.Length; k++)
            {
                string kw = keywords[k]?.ToLowerInvariant();
                if (string.IsNullOrEmpty(kw)) continue;
                if (exactId != null && exactId.ToLowerInvariant().Contains("fernkin") && (id == "creature_fox" || nm == "fox" || an == "fox")) continue;
                if (id.Contains(kw) || nm.Contains(kw) || an.Contains(kw))
                    return c;
            }
        }

        return null;
    }

    /// <summary>Returns true if the card can be used as a parent in any active recipe.</summary>
    public bool HasRecipeWithParent(CardData card)
    {
        if (card == null) return false;
        EnsureDefaultRecipes();
        foreach (var r in recipes)
        {
            if (r != null && r.HasParent(card)) return true;
        }
        return false;
    }

    /// <summary>
    /// Finds a recipe that involves the specified parent card.
    /// Useful for auto-suggesting or previewing offspring when 1 parent is picked.
    /// </summary>
    public BreedingRecipe FindRecipeForParent(CardData parent)
    {
        if (parent == null) return null;
        EnsureDefaultRecipes();
        foreach (var r in recipes)
        {
            if (r != null && r.HasParent(parent)) return r;
        }
        return null;
    }

    private void Update()
    {
        if (chambers == null) return;
        bool anyCompleted = false;
        for (int i = 0; i < totalChambers; i++)
        {
            var ch = chambers[i];
            if (!ch.IsBusy) continue;
            ch.Tick(Time.deltaTime);
            OnChamberStateChanged?.Invoke(i);
            if (ch.IsReady)
            {
                anyCompleted = true;
                NotifyComplete(i);
            }
        }
        if (anyCompleted)
        {
            SaveToEconomy(writeImmediately: true);
        }
    }

    // =========================================================
    // SAVE / RESTORE (EconomySaveData -> SaveSync)
    // =========================================================

    private static string ResolveCardIdForSave(CardData card)
    {
        if (card == null) return string.Empty;
        return !string.IsNullOrEmpty(card.cardID) ? card.cardID : card.name;
    }

    private static CardData MatchRecipeOffspringById(BreedingRecipe recipe, string cardId)
    {
        if (recipe == null || string.IsNullOrEmpty(cardId)) return null;
        if (recipe.offspring != null && string.Equals(ResolveCardIdForSave(recipe.offspring), cardId, StringComparison.OrdinalIgnoreCase))
            return recipe.offspring;
        if (recipe.epicOffspring != null && string.Equals(ResolveCardIdForSave(recipe.epicOffspring), cardId, StringComparison.OrdinalIgnoreCase))
            return recipe.epicOffspring;
        if (recipe.legendOffspring != null && string.Equals(ResolveCardIdForSave(recipe.legendOffspring), cardId, StringComparison.OrdinalIgnoreCase))
            return recipe.legendOffspring;
        return null;
    }

    private BreedingRecipe ResolveRecipeFromSave(string recipeName, CardData parentA, CardData parentB)
    {
        EnsureDefaultRecipes();
        if (!string.IsNullOrEmpty(recipeName))
        {
            for (int i = 0; i < recipes.Count; i++)
            {
                var r = recipes[i];
                if (r != null && string.Equals(r.name, recipeName, StringComparison.OrdinalIgnoreCase))
                    return r;
            }
        }
        return (parentA != null && parentB != null) ? FindRecipe(parentA, parentB) : null;
    }

    public void LoadFromSave()
    {
        if (chambers == null || WorldLaunch.IsVisit || SaveSync.SavesSuspended) return;

        var save = EconomySaveSystem.Instance;
        if (save == null) return;

        if (subscribedSaveSystem != null && subscribedSaveSystem != save)
        {
            subscribedSaveSystem.PreparingSave -= CaptureToSave;
        }
        subscribedSaveSystem = save;
        subscribedSaveSystem.PreparingSave -= CaptureToSave;
        subscribedSaveSystem.PreparingSave += CaptureToSave;

        EconomySaveData saved = save.Progress;
        for (int i = 0; i < chambers.Length; i++)
        {
            chambers[i]?.Reset();
        }

        if (saved == null || saved.breedingChambers == null || saved.breedingChambers.Count == 0)
            return;

        if (!DateTime.TryParse(saved.savedAtUtc, CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime savedAtUtc))
        {
            savedAtUtc = DateTime.UtcNow;
        }
        DateTime now = DateTime.UtcNow;

        for (int rIdx = 0; rIdx < saved.breedingChambers.Count; rIdx++)
        {
            BreedingChamberSaveRecord rec = saved.breedingChambers[rIdx];
            if (rec == null || rec.chamberIndex < 0 || rec.chamberIndex >= chambers.Length) continue;
            if (rec.status == (int)BreedingChamberState.Status.Empty) continue;

            CardData parentA = !string.IsNullOrEmpty(rec.parentACardId) ? ResolveCardSafe(rec.parentACardId, rec.parentACardId) : null;
            CardData parentB = !string.IsNullOrEmpty(rec.parentBCardId) ? ResolveCardSafe(rec.parentBCardId, rec.parentBCardId) : null;
            BreedingRecipe recipe = ResolveRecipeFromSave(rec.recipeName, parentA, parentB);
            if (parentA == null && recipe != null && recipe.parentA != null &&
                string.Equals(ResolveCardIdForSave(recipe.parentA), rec.parentACardId, StringComparison.OrdinalIgnoreCase))
            {
                parentA = recipe.parentA;
            }
            if (parentB == null && recipe != null && recipe.parentB != null &&
                string.Equals(ResolveCardIdForSave(recipe.parentB), rec.parentBCardId, StringComparison.OrdinalIgnoreCase))
            {
                parentB = recipe.parentB;
            }

            CardData offspring = MatchRecipeOffspringById(recipe, rec.rolledOffspringCardId)
                ?? (!string.IsNullOrEmpty(rec.rolledOffspringCardId) ? ResolveCardSafe(rec.rolledOffspringCardId, rec.rolledOffspringCardId) : null)
                ?? recipe?.offspring;

            if (parentA == null && parentB == null && offspring == null) continue;
            if (offspring != null) EnsureCardFullyConfigured(offspring);

            var ch = chambers[rec.chamberIndex];
            ch.parentA = parentA;
            ch.parentB = parentB;
            ch.recipe = recipe;
            ch.rolledOffspring = offspring;
            ch.catalystType = Enum.IsDefined(typeof(BreedingCatalystType), rec.catalystType)
                ? (BreedingCatalystType)rec.catalystType
                : BreedingCatalystType.None;
            ch.hasRerolled = rec.hasRerolled;
            ch.totalSeconds = Mathf.Max(1f, rec.totalSeconds);

            bool wasIncubating = rec.status == (int)BreedingChamberState.Status.Incubating;
            if (!wasIncubating)
            {
                ch.elapsedSeconds = ch.totalSeconds;
                ch.progress = 1f;
                ch.status = BreedingChamberState.Status.Done;
            }
            else
            {
                double remaining = Math.Min(ch.totalSeconds, Math.Max(0d, ch.totalSeconds - rec.elapsedSeconds));
                if (now >= savedAtUtc &&
                    DateTime.TryParse(rec.completeAtUtc, CultureInfo.InvariantCulture,
                        DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime completeAtUtc))
                {
                    remaining = Math.Min(ch.totalSeconds, Math.Max(0d, (completeAtUtc - now).TotalSeconds));
                }

                ch.elapsedSeconds = Mathf.Clamp((float)(ch.totalSeconds - remaining), 0f, ch.totalSeconds);
                ch.progress = ch.elapsedSeconds / ch.totalSeconds;
                ch.status = remaining <= 0d ? BreedingChamberState.Status.Done : BreedingChamberState.Status.Incubating;
            }

            OnChamberStateChanged?.Invoke(rec.chamberIndex);
            if (wasIncubating && ch.IsReady)
            {
                NotifyComplete(rec.chamberIndex);
            }
        }
    }

    public void CaptureToSave()
    {
        if (chambers == null || WorldLaunch.IsVisit || SaveSync.SavesSuspended) return;

        var save = subscribedSaveSystem != null ? subscribedSaveSystem : EconomySaveSystem.Instance;
        if (save == null || save.Progress == null) return;

        var list = save.Progress.breedingChambers;
        if (list == null)
        {
            list = new List<BreedingChamberSaveRecord>();
            save.Progress.breedingChambers = list;
        }
        list.Clear();

        DateTime now = DateTime.UtcNow;
        for (int i = 0; i < chambers.Length; i++)
        {
            var ch = chambers[i];
            if (ch == null || ch.IsEmpty) continue;

            float remaining = ch.IsReady ? 0f : ch.RemainingSeconds;
            list.Add(new BreedingChamberSaveRecord
            {
                chamberIndex = i,
                status = (int)ch.status,
                parentACardId = ResolveCardIdForSave(ch.parentA),
                parentBCardId = ResolveCardIdForSave(ch.parentB),
                recipeName = ch.recipe != null ? ch.recipe.name : string.Empty,
                rolledOffspringCardId = ResolveCardIdForSave(ch.rolledOffspring ?? ch.recipe?.offspring),
                catalystType = (int)ch.catalystType,
                hasRerolled = ch.hasRerolled,
                totalSeconds = ch.totalSeconds,
                elapsedSeconds = ch.elapsedSeconds,
                completeAtUtc = now.AddSeconds(remaining).ToString("o", CultureInfo.InvariantCulture)
            });
        }
    }

    public void SaveToEconomy(bool writeImmediately = true)
    {
        if (chambers == null || WorldLaunch.IsVisit || SaveSync.SavesSuspended) return;

        var save = EconomySaveSystem.Instance;
        if (save == null) return;

        if (subscribedSaveSystem != save)
        {
            if (subscribedSaveSystem != null) subscribedSaveSystem.PreparingSave -= CaptureToSave;
            subscribedSaveSystem = save;
            subscribedSaveSystem.PreparingSave += CaptureToSave;
        }

        CaptureToSave();
        save.MarkDirty();
        if (writeImmediately) save.SaveNow();
    }

    // ---- Public API ----

    public int TotalChambers => totalChambers;

    public int GetActiveTowerLevel()
    {
        if (BuildingConstructionRuntime.HasInstance)
        {
            return BuildingConstructionRuntime.Instance.GetHighestCompletedLevel(BuildingFunctionKind.Breeding);
        }
        var mgr = FindAnyObjectByType<SettlementClusterManager>();
        if (mgr != null)
        {
            var towers = mgr.GetBreedingTowerClusters();
            int best = 0;
            for (int i = 0; i < towers.Count; i++)
            {
                if (towers[i] != null && towers[i].Level > best) best = towers[i].Level;
            }
            return best;
        }
        return unlockedChambers;
    }

    public int UnlockedChambers
    {
        get
        {
            if (FindAnyObjectByType<SettlementClusterManager>() != null || BuildingConstructionRuntime.HasInstance)
            {
                return Mathf.Clamp(BuildingRules.GetUnlockedBreedingChambers(GetActiveTowerLevel()), 0, totalChambers);
            }
            return Mathf.Clamp(unlockedChambers, 0, totalChambers);
        }
    }

    public float GetDurationMultiplier()
    {
        int lv = GetActiveTowerLevel();
        return lv >= 1 ? BuildingRules.GetBreedingDurationMultiplier(lv) : 1f;
    }

    /// <summary>
    /// Returns true while a Breeding Tower is actively constructing/upgrading
    /// and no completed non-upgrading Breeding Tower is available.
    /// Existing active incubations still tick normally in Update().
    /// </summary>
    public bool IsTowerUnderConstruction()
    {
        if (!BuildingConstructionRuntime.HasInstance || SettlementClusterManager.Instance == null)
            return false;

        var towers = SettlementClusterManager.Instance.GetBreedingTowerClusters();
        if (towers == null || towers.Count == 0)
            return false;

        for (int i = 0; i < towers.Count; i++)
        {
            var t = towers[i];
            if (t != null && t.IsOperational && !t.IsUnderConstruction)
                return false;
        }
        return true;
    }

    public int GetSpeedBonusPercent()
    {
        int lv = GetActiveTowerLevel();
        return lv >= 1 ? BuildingRules.GetBreedingSpeedBonusPercent(lv) : 0;
    }

    public const int UnlockChamber2GemCost = 150;
    public const int UnlockChamber3GemCost = 300;
    public const int RerollEggGemCost = 60;
    public const int MinSpeedUpGemCost = 5;
    public const float SecondsPerSpeedUpGem = 180f;

    public static int GetDynamicSpeedUpGemCost(float remainingSeconds)
    {
        return Mathf.Max(MinSpeedUpGemCost, Mathf.CeilToInt(Mathf.Max(0f, remainingSeconds) / SecondsPerSpeedUpGem));
    }

    public static int GetChamberUnlockGemCost(int chamberIndex)
    {
        if (chamberIndex == 1) return UnlockChamber2GemCost;
        if (chamberIndex == 2) return UnlockChamber3GemCost;
        return 0;
    }

    public static string GetCatalystCardId(BreedingCatalystType catalyst)
    {
        if (catalyst == BreedingCatalystType.Silver) return "catalyst_silver";
        if (catalyst == BreedingCatalystType.Gold) return "catalyst_gold";
        return null;
    }

    public static int GetOwnedCatalystCount(BreedingCatalystType catalyst)
    {
        string targetId = GetCatalystCardId(catalyst);
        if (string.IsNullOrEmpty(targetId)) return 0;

        int total = 0;
        var cardUIs = FindObjectsByType<CardUI>(FindObjectsInactive.Include);
        if (cardUIs != null)
        {
            for (int i = 0; i < cardUIs.Length; i++)
            {
                var cui = cardUIs[i];
                if (cui == null || cui.CardData == null || cui.Count <= 0) continue;
                if (string.Equals(cui.CardData.cardID, targetId, StringComparison.OrdinalIgnoreCase))
                {
                    total += cui.Count;
                }
            }
        }
        return total;
    }

    public BreedingChamberState GetChamber(int index) => (index >= 0 && index < chambers.Length) ? chambers[index] : null;

    public bool IsChamberUnlocked(int index)
    {
        if (index < 0 || index >= totalChambers) return false;
        if (index < UnlockedChambers) return true;

        var saveData = EconomySaveSystem.Instance != null ? EconomySaveSystem.Instance.Progress : null;
        if (saveData != null)
        {
            if (index == 1 && saveData.unlockedLabChamber2) return true;
            if (index == 2 && saveData.unlockedLabChamber3) return true;
        }
        return false;
    }

    /// <summary>
    /// Mở khóa sớm vĩnh viễn ô ấp thứ 2 (150 Gem) hoặc thứ 3 (300 Gem).
    /// </summary>
    public void UnlockChamberWithGems(int chamberIndex, Action<bool, string> done = null)
    {
        if (IsChamberUnlocked(chamberIndex))
        {
            done?.Invoke(true, null);
            return;
        }

        int cost = GetChamberUnlockGemCost(chamberIndex);
        if (cost <= 0)
        {
            done?.Invoke(false, "Invalid chamber index.");
            return;
        }

        if (!GemWallet.CanAfford(cost))
        {
            done?.Invoke(false, $"Need {cost} Gems to unlock Chamber {chamberIndex + 1}.");
            return;
        }

        GemWallet.Spend(cost, "lab_chamber_unlock", (ok, err) =>
        {
            if (!ok)
            {
                done?.Invoke(false, string.IsNullOrEmpty(err) ? "Gem payment failed." : err);
                return;
            }

            var saveSystem = EconomySaveSystem.Instance;
            if (saveSystem != null && saveSystem.Progress != null)
            {
                if (chamberIndex == 1) saveSystem.Progress.unlockedLabChamber2 = true;
                else if (chamberIndex == 2) saveSystem.Progress.unlockedLabChamber3 = true;
                saveSystem.MarkDirty();
                saveSystem.SaveNow();
            }

            OnChamberStateChanged?.Invoke(chamberIndex);
            done?.Invoke(true, null);
        });
    }

    /// <summary>
    /// Looks up a recipe matching parentA + parentB.
    /// Returns null if no recipe is found.
    /// </summary>
    public BreedingRecipe FindRecipe(CardData a, CardData b)
    {
        if (a == null || b == null) return null;
        EnsureDefaultRecipes();
        foreach (var r in recipes)
            if (r != null && r.Matches(a, b)) return r;

        return GetOrCreateRecipeForPair(a, b);
    }

    public BreedingRecipe GetOrCreateRecipeForPair(CardData a, CardData b)
    {
        if (a == null || b == null) return null;
        EnsureDefaultRecipes();

        string nameA = CreationLabUI.GetCreatureDisplayName(a);
        string nameB = CreationLabUI.GetCreatureDisplayName(b);

        // Find existing by Matches or name
        foreach (var r in recipes)
        {
            if (r == null) continue;
            string rName = r.name ?? "";
            if (rName.Contains(nameA) && rName.Contains(nameB)) return r;
            string rA = CreationLabUI.GetCreatureDisplayName(r.parentA);
            string rB = CreationLabUI.GetCreatureDisplayName(r.parentB);
            if ((rA == nameA && rB == nameB) || (rA == nameB && rB == nameA)) return r;
        }

        // Create fallback recipe for canonical pair
        string recName = "";
        CardData goodOff = null, epicOff = null, legOff = null;
        float gRate = 0.96f, eRate = 0.02f, lRate = 0.02f, sec = 3600f;
        int fee = 50;
        string dur = "01h 00m";

        if ((nameA == "Dandrift" && nameB == "Heathorn") || (nameA == "Heathorn" && nameB == "Dandrift"))
        {
            recName = "Recipe_Dandrift_Heathorn_Florawisp";
            goodOff = ResolveCardSafe("Florawisp", "florawisp");
            epicOff = ResolveCardSafe("Breezehorn", "breezehorn");
            legOff  = null;
            gRate = 0.985f; eRate = 0.015f; lRate = 0f;
            sec = 6300f; fee = 55; dur = "01h 45m";
        }
        else if ((nameA == "Galume" && nameB == "Spriglide") || (nameA == "Spriglide" && nameB == "Galume"))
        {
            recName = "Recipe_Galume_Spriglide_Silenepuff";
            goodOff = ResolveCardSafe("Silenepuff", "silenepuff");
            epicOff = null;
            legOff  = ResolveCardSafe("Prismagale", "prismagale");
            gRate = 0.995f; eRate = 0f; lRate = 0.005f;
            sec = 4800f; fee = 50; dur = "01h 20m";
        }
        else if ((nameA == "Bramblet" && nameB == "Petaluff") || (nameA == "Petaluff" && nameB == "Bramblet"))
        {
            recName = "Recipe_Bramblet_Petaluff_Pinepang";
            goodOff = ResolveCardSafe("Pinepang", "pinepang");
            epicOff = null;
            legOff  = ResolveCardSafe("Sylvaegis", "sylvaegis");
            gRate = 0.995f; eRate = 0f; lRate = 0.005f;
            sec = 5400f; fee = 55; dur = "01h 30m";
        }
        else if ((nameA == "Fernkin" && nameB == "Pebbara") || (nameA == "Pebbara" && nameB == "Fernkin"))
        {
            recName = "Recipe_Fernkin_Pebbara_Rilljay";
            goodOff = ResolveCardSafe("Rilljay", "rilljay");
            epicOff = ResolveCardSafe("Karstshell", "karstshell");
            legOff  = null;
            gRate = 0.985f; eRate = 0.015f; lRate = 0f;
            sec = 8100f; fee = 65; dur = "02h 15m";
        }
        else if ((nameA == "Lotelle" && nameB == "Rivlet") || (nameA == "Rivlet" && nameB == "Lotelle"))
        {
            recName = "Recipe_Lotelle_Rivlet_Koipetal";
            goodOff = ResolveCardSafe("Koipetal", "koipetal");
            epicOff = null;
            legOff  = ResolveCardSafe("Seraphin", "seraphin");
            gRate = 0.995f; eRate = 0f; lRate = 0.005f;
            sec = 9900f; fee = 75; dur = "02h 45m";
        }
        else if ((nameA == "Puddleaf" && nameB == "Heliko") || (nameA == "Heliko" && nameB == "Puddleaf"))
        {
            recName = "Recipe_Puddleaf_Heliko_Quetzalcroak";
            goodOff = ResolveCardSafe("Quetzalcroak", "quetzalcroak");
            epicOff = null;
            legOff  = ResolveCardSafe("Tropiflora", "tropiflora");
            gRate = 0.995f; eRate = 0f; lRate = 0.005f;
            sec = 7200f; fee = 60; dur = "02h 00m";
        }

        if (string.IsNullOrEmpty(recName)) return null;

        var rec = ScriptableObject.CreateInstance<BreedingRecipe>();
        rec.name = recName;
        rec.parentA = a;
        rec.parentB = b;
        rec.offspring = goodOff;
        rec.epicOffspring = epicOff;
        rec.legendOffspring = legOff;
        rec.goodRate = gRate;
        rec.epicRate = eRate;
        rec.legendRate = lRate;
        rec.incubationSeconds = sec;
        rec.feeCoins = fee;
        rec.durationDisplay = dur;

        if (rec.offspring != null) EnsureCardFullyConfigured(rec.offspring);
        if (rec.epicOffspring != null) EnsureCardFullyConfigured(rec.epicOffspring);
        if (rec.legendOffspring != null) EnsureCardFullyConfigured(rec.legendOffspring);

        recipes.Add(rec);
        return rec;
    }

    /// <summary>
    /// Starts incubation in the given chamber.
    /// Returns false if the chamber is locked, busy, missing catalyst card, or no recipe found.
    /// </summary>
    public bool StartBreeding(int chamberIndex, CardData parentA, CardData parentB, BreedingRecipe recipeOverride = null, BreedingCatalystType catalyst = BreedingCatalystType.None)
    {
        if (IsTowerUnderConstruction())
        {
            Debug.LogWarning("[BreedingManager] Breeding Tower is currently under construction or upgrading.");
            return false;
        }
        if (!IsChamberUnlocked(chamberIndex))
        {
            Debug.LogWarning($"[BreedingManager] Chamber {chamberIndex} is locked.");
            return false;
        }
        var ch = chambers[chamberIndex];
        if (!ch.IsEmpty)
        {
            Debug.LogWarning($"[BreedingManager] Chamber {chamberIndex} is already in use.");
            return false;
        }
        var recipe = recipeOverride ?? FindRecipe(parentA, parentB);
        if (recipe == null)
        {
            Debug.LogWarning($"[BreedingManager] No recipe found for {parentA?.cardName} + {parentB?.cardName}.");
            return false;
        }

        if (!recipe.HasMultiTierOffspring)
        {
            catalyst = BreedingCatalystType.None;
        }

        if (catalyst != BreedingCatalystType.None && GetOwnedCatalystCount(catalyst) <= 0)
        {
            Debug.LogWarning($"[BreedingManager] Missing catalyst card for {catalyst}.");
            return false;
        }

        // Consume 1 copy of each parent card from player's hand upon starting breeding
        ConsumeCardFromHand(parentA);
        ConsumeCardFromHand(parentB);
        if (catalyst != BreedingCatalystType.None)
        {
            ConsumeCatalystCardFromHand(catalyst);
        }

        ch.StartIncubation(parentA, parentB, recipe, GetDurationMultiplier(), catalyst);
        SaveToEconomy(writeImmediately: true);
        OnChamberStateChanged?.Invoke(chamberIndex);
        return true;
    }

    private static void ConsumeCatalystCardFromHand(BreedingCatalystType catalyst)
    {
        string targetId = GetCatalystCardId(catalyst);
        if (string.IsNullOrEmpty(targetId) || CardDeskController.Instance == null) return;

        var cardUIs = FindObjectsByType<CardUI>(FindObjectsInactive.Include);
        if (cardUIs != null)
        {
            for (int i = 0; i < cardUIs.Length; i++)
            {
                var cui = cardUIs[i];
                if (cui == null || cui.CardData == null || cui.Count <= 0) continue;
                if (string.Equals(cui.CardData.cardID, targetId, StringComparison.OrdinalIgnoreCase))
                {
                    CardDeskController.Instance.RemoveCard(cui.gameObject);
                    return;
                }
            }
        }
        CardDeskController.Instance.TakeCardsWithoutSaving(targetId, 1);
    }

    private static void ConsumeCardFromHand(CardData targetData)
    {
        if (targetData == null || CardDeskController.Instance == null) return;

        var cardUIs = FindObjectsByType<CardUI>(FindObjectsInactive.Include);
        if (cardUIs == null) return;

        bool matchDeer = CreationLabUI.IsDeer(targetData);
        bool matchCaterpillar = CreationLabUI.IsCaterpillar(targetData);

        foreach (var cui in cardUIs)
        {
            if (cui == null || cui.CardData == null || cui.Count <= 0) continue;

            bool isMatch = (cui.CardData == targetData)
                || (!string.IsNullOrEmpty(targetData.cardID) && string.Equals(cui.CardData.cardID, targetData.cardID, StringComparison.OrdinalIgnoreCase))
                || (!string.IsNullOrEmpty(targetData.cardName) && string.Equals(cui.CardData.cardName, targetData.cardName, StringComparison.OrdinalIgnoreCase))
                || (matchDeer && CreationLabUI.IsDeer(cui.CardData))
                || (matchCaterpillar && CreationLabUI.IsCaterpillar(cui.CardData));

            if (isMatch)
            {
                CardDeskController.Instance.RemoveCard(cui.gameObject);
                return;
            }
        }

        if (!string.IsNullOrEmpty(targetData.cardID) && CardDeskController.Instance.TakeCardsWithoutSaving(targetData.cardID, 1)) return;
        CardDeskController.Instance.TakeCardsWithoutSaving(targetData.name, 1);
    }

    /// <summary>
    /// Spends coins to finish incubation instantly.
    /// Returns false if not enough coins or chamber not incubating.
    /// </summary>
    public bool TrySpeedUpWithCoins(int chamberIndex)
    {
        var ch = GetChamber(chamberIndex);
        if (ch == null || !ch.IsBusy) return false;

        var wallet = CurrencyWallet.Instance;
        if (wallet == null || !wallet.CanAfford(speedUpCoinCost))
        {
            Debug.LogWarning("[BreedingManager] Not enough coins to speed up.");
            return false;
        }

        wallet.TrySpend(speedUpCoinCost, CoinReason.PlacementFee);
        ch.SpeedUp(ch.totalSeconds); // complete immediately
        SaveToEconomy(writeImmediately: true);
        OnChamberStateChanged?.Invoke(chamberIndex);
        if (ch.IsReady) NotifyComplete(chamberIndex);
        return true;
    }

    public void CompleteChamberByGemSpeedUp(int chamberIndex)
    {
        var ch = GetChamber(chamberIndex);
        if (ch == null || !ch.IsBusy) return;

        ch.SpeedUp(ch.totalSeconds);
        SaveToEconomy(writeImmediately: true);
        OnChamberStateChanged?.Invoke(chamberIndex);
        if (ch.IsReady) NotifyComplete(chamberIndex);
    }

    /// <summary>
    /// Simulates watching an ad to speed up (skips 30% of remaining time).
    /// Call this after the ad finishes in your ad integration.
    /// </summary>
    public void SpeedUpWithAd(int chamberIndex)
    {
        var ch = GetChamber(chamberIndex);
        if (ch == null || !ch.IsBusy) return;

        float skip = ch.totalSeconds * 0.3f;
        ch.SpeedUp(skip);
        SaveToEconomy(writeImmediately: true);
        OnChamberStateChanged?.Invoke(chamberIndex);
        if (ch.IsReady) NotifyComplete(chamberIndex);
    }

    /// <summary>
    /// Xem kết quả trứng đã ấp xong mà chưa xóa ô ấp (để người chơi có thể chọn Reroll 1 lần bằng 60 Gem trước khi nhận).
    /// </summary>
    public CardData PeekOffspring(int chamberIndex)
    {
        var ch = GetChamber(chamberIndex);
        if (ch == null || !ch.IsReady) return null;
        CardData offspring = ch.rolledOffspring ?? ch.recipe?.offspring;
        if (offspring != null) EnsureCardFullyConfigured(offspring);
        return offspring;
    }

    public bool CanRerollChamber(int chamberIndex)
    {
        var ch = GetChamber(chamberIndex);
        return ch != null && ch.IsReady && !ch.hasRerolled && ch.recipe != null && ch.recipe.HasMultiTierOffspring;
    }

    /// <summary>
    /// Reroll kết quả trứng 1 lần duy nhất trước khi nhận (60 Gem, lý do "lab_reroll").
    /// </summary>
    public void RerollOffspringWithGems(int chamberIndex, Action<bool, CardData, string> done)
    {
        var ch = GetChamber(chamberIndex);
        if (ch == null || !ch.IsReady || ch.recipe == null)
        {
            done?.Invoke(false, null, "No hatched egg ready to reroll.");
            return;
        }
        if (ch.hasRerolled)
        {
            done?.Invoke(false, ch.rolledOffspring, "This egg has already been rerolled once.");
            return;
        }
        if (!ch.recipe.HasMultiTierOffspring)
        {
            done?.Invoke(false, ch.rolledOffspring, "This recipe only has one possible outcome.");
            return;
        }
        if (!GemWallet.CanAfford(RerollEggGemCost))
        {
            done?.Invoke(false, ch.rolledOffspring, $"Need {RerollEggGemCost} Gems to reroll this egg.");
            return;
        }

        GemWallet.Spend(RerollEggGemCost, "lab_reroll", (ok, err) =>
        {
            if (!ok)
            {
                done?.Invoke(false, ch.rolledOffspring, string.IsNullOrEmpty(err) ? "Gem payment failed." : err);
                return;
            }

            ch.hasRerolled = true;
            ch.rolledOffspring = ch.recipe.RollOffspring(ch.catalystType);
            if (ch.rolledOffspring != null) EnsureCardFullyConfigured(ch.rolledOffspring);
            SaveToEconomy(writeImmediately: true);
            OnChamberStateChanged?.Invoke(chamberIndex);
            done?.Invoke(true, ch.rolledOffspring, null);
        });
    }

    /// <summary>
    /// Claims the completed offspring and grants it to the player's hand.
    /// </summary>
    public CardData ClaimOffspring(int chamberIndex)
    {
        var ch = GetChamber(chamberIndex);
        if (ch == null || !ch.IsReady) return null;

        CardData offspring = ch.rolledOffspring ?? ch.recipe?.offspring;
        ch.Reset();
        SaveToEconomy(writeImmediately: true);
        OnChamberStateChanged?.Invoke(chamberIndex);

        if (offspring != null)
        {
            EnsureCardFullyConfigured(offspring);
            CardDeskController.Instance?.AddRewardCard(offspring);
            CardRewardFlyFx.Play(offspring, 1, "NEW HYBRID HATCHED!");
        }

        return offspring;
    }

    // ---- Helpers ----

    private void NotifyComplete(int chamberIndex)
    {
        var ch = chambers[chamberIndex];
        OnBreedingComplete?.Invoke(chamberIndex, ch.recipe?.offspring);
    }

    public List<BreedingRecipe> GetAllRecipes() => recipes;

    public void SetRecipes(IEnumerable<BreedingRecipe> list)
    {
        recipes.Clear();
        if (list != null) recipes.AddRange(list);
    }

    public void AddRecipe(BreedingRecipe r)
    {
        if (r != null && !recipes.Contains(r)) recipes.Add(r);
    }

    /// <summary>
    /// Returns all recipes that include the given card as a parent.
    /// Used by the selection panel to highlight compatible partners.
    /// </summary>
    public List<BreedingRecipe> GetRecipesFor(CardData card)
    {
        var result = new List<BreedingRecipe>();
        foreach (var r in recipes)
            if (r != null && r.HasParent(card)) result.Add(r);
        return result;
    }
}
