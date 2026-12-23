using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace UnityEngine
{
    public class Object
    {
        public string name = string.Empty;
        public static T FindAnyObjectByType<T>() where T : class => null;
        public static void Destroy(Object value) { }
        public static void DontDestroyOnLoad(Object value) { }
    }

    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject, new() => new T();
    }

    public class MonoBehaviour : Object
    {
        public GameObject gameObject { get; internal set; }
    }

    public class Sprite : Object
    {
    }

    public class GameObject : Object
    {
        private readonly Dictionary<Type, object> components = new Dictionary<Type, object>();
        public GameObject() { }
        public GameObject(string name) { this.name = name; }

        public T AddComponent<T>() where T : new()
        {
            var inst = new T();
            if (inst is MonoBehaviour mb) mb.gameObject = this;
            components[typeof(T)] = inst;
            return inst;
        }

        public T GetComponent<T>() where T : class
        {
            return components.TryGetValue(typeof(T), out var inst) ? inst as T : null;
        }
    }

    public static class Application
    {
        public static bool isPlaying = true;
        public static string persistentDataPath = Path.Combine(Path.GetTempPath(), "lumi_test_saves");
    }

    public static class JsonUtility
    {
        private static readonly JsonSerializerOptions Opts = new JsonSerializerOptions { IncludeFields = true };
        public static string ToJson(object obj, bool prettyPrint = false) =>
            JsonSerializer.Serialize(obj, obj?.GetType() ?? typeof(object),
                new JsonSerializerOptions { IncludeFields = true, WriteIndented = prettyPrint });

        public static T FromJson<T>(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return default;
            try
            {
                return JsonSerializer.Deserialize<T>(json, Opts);
            }
            catch (JsonException ex)
            {
                throw new ArgumentException("Invalid JSON", ex);
            }
        }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
    }

    public struct Vector2
    {
        public float x, y;
        public static readonly Vector2 zero = new Vector2(0f, 0f);
        public Vector2(float x, float y) { this.x = x; this.y = y; }
    }

    public struct Vector2Int
    {
        public int x, y;
        public Vector2Int(int x, int y) { this.x = x; this.y = y; }
    }

    public struct Vector3
    {
        public float x, y, z;
        public static readonly Vector3 zero = new Vector3(0f, 0f, 0f);
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
    }

    public struct Rect
    {
        public float xMin, yMin, xMax, yMax;
        public float width => xMax - xMin;
        public float height => yMax - yMin;

        public static Rect MinMaxRect(float xmin, float ymin, float xmax, float ymax)
            => new Rect { xMin = xmin, yMin = ymin, xMax = xmax, yMax = ymax };
    }

    public struct RaycastHit
    {
        public Vector3 normal;
    }

    public static class Mathf
    {
        public static int Abs(int value) => Math.Abs(value);
        public static float Abs(float value) => Math.Abs(value);
        public static int Max(int a, int b) => Math.Max(a, b);
        public static int Min(int a, int b) => Math.Min(a, b);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);
        public static float Clamp01(float value) => value < 0f ? 0f : (value > 1f ? 1f : value);
        public static int CeilToInt(float value) => (int)Math.Ceiling(value);
        public static int FloorToInt(float value) => (int)Math.Floor(value);
        public static int RoundToInt(float value) => (int)Math.Round(value, MidpointRounding.ToEven);
    }

    public static class Random
    {
        public static float NextValue = 0.5f;
        public static float value => NextValue;
        public static int Range(int minInclusive, int maxExclusive) => minInclusive;
    }

    public static class Resources
    {
        public static Object[] Assets = Array.Empty<Object>();
        public static T[] LoadAll<T>(string path) where T : class
        {
            var list = new List<T>();
            foreach (var a in Assets) if (a is T t) list.Add(t);
            return list.ToArray();
        }
    }

    public static class Debug
    {
        public static void Log(object value, Object context = null) { }
        public static void LogWarning(object value, Object context = null) { }
        public static void LogError(object value, Object context = null) { }
    }

    public static class Time
    {
        public static float unscaledTime;
    }

    public static class PlayerPrefs
    {
        private static readonly Dictionary<string, int> Ints = new Dictionary<string, int>();
        public static bool HasKey(string key) => Ints.ContainsKey(key);
        public static void DeleteKey(string key) => Ints.Remove(key);
        public static int GetInt(string key, int def = 0) => Ints.TryGetValue(key, out int v) ? v : def;
        public static void SetInt(string key, int v) => Ints[key] = v;
        public static void Save() { }
    }

    public sealed class HeaderAttribute : Attribute { public HeaderAttribute(string value) { } }
    public sealed class TooltipAttribute : Attribute { public TooltipAttribute(string value) { } }
    public sealed class TextAreaAttribute : Attribute { public TextAreaAttribute(int min, int max) { } }
    public sealed class MinAttribute : Attribute { public MinAttribute(float value) { } }
    public sealed class SerializeField : Attribute { }
    public sealed class HideInInspectorAttribute : Attribute { }
    public sealed class RangeAttribute : Attribute
    {
        public RangeAttribute(float min, float max) { }
        public RangeAttribute(int min, int max) { }
    }
    public sealed class InspectorNameAttribute : Attribute { public InspectorNameAttribute(string value) { } }
    public sealed class CreateAssetMenuAttribute : Attribute
    {
        public string fileName;
        public string menuName;
        public int order;
    }
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute
    { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) { } }
}

namespace LumiWorld.Acs
{
    public enum EcologicalTemperament { Neutral = 0, Passive = 1, Aggressive = 2 }

    public class BiomeSurface { }
    public class HabitatCatalogEntryStub { public HabitatIsland island; public CardData natureCard; }
    public class ResourceCatalogEntryStub { public BiomeAffinity affinity; }
    public class SpeciesMappingEntry
    {
        public string gddKey;
        public AnimalSpeciesData species;
        public BiomeAffinity primaryAffinity;
        public bool IsActive => true;
    }
    public class SpeciesMappingRegistry
    {
        public List<SpeciesMappingEntry> entries = new List<SpeciesMappingEntry>();
        public bool TryGetActiveBySpeciesId(string speciesId, out SpeciesMappingEntry entry)
        {
            entry = entries.Find(e => e != null && e.IsActive && e.species != null && string.Equals(e.species.speciesID, speciesId, StringComparison.OrdinalIgnoreCase));
            return entry != null;
        }
    }
    public class HabitatCatalogStub
    {
        public readonly List<HabitatCatalogEntryStub> habitats = new List<HabitatCatalogEntryStub>();
        public SpeciesMappingRegistry speciesRegistry = new SpeciesMappingRegistry();
        public ResourceCatalogEntryStub FindResource(string id) => null;
    }
    public class HabitatRuntimeManager
    {
        public static HabitatRuntimeManager Active;
        public readonly List<HabitatState> Habitats = new List<HabitatState>();
        public readonly HabitatCatalogStub Catalog = new HabitatCatalogStub();
        public static bool TryGetActive(out HabitatRuntimeManager mgr) { mgr = Active; return mgr != null; }
    }
}

namespace LumiWorld.Acs.Islands
{
    public class IslandDefStub
    {
        public string id;
        public bool allowsRain;
        public HexCoordinates center;
        public int clusterRadius = 2;
    }

    public class IslandCatalogStub
    {
        public List<IslandDefStub> islands = new List<IslandDefStub>();
        public UnityEngine.GameObject TryResolveRainLushTile(UnityEngine.GameObject tile) => null;
        public bool IsRainTransformableDryTile(UnityEngine.GameObject tile) => false;
    }

    public class IslandRuntimeManager : UnityEngine.MonoBehaviour
    {
        public static IslandRuntimeManager Instance { get; set; }
        public IslandCatalogStub Catalog { get; set; }
        public readonly HashSet<string> UnlockedIslands = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public bool IsUnlocked(string islandId) => islandId == "starter" || UnlockedIslands.Contains(islandId);
    }
}

public static class CreationLabUI
{
    public static string GetCreatureDisplayName(CardData card) => card != null ? card.cardName : "Good";
}

public class ResourceData : UnityEngine.ScriptableObject
{
    public string resourceID;
    public string resourceName;
    public int baseValue = 5;
}

public enum CoinReason
{
    StarterKit,
    OrderReward,
    NpcSale,
    Milestone,
    CardPurchase,
    PlacementFee,
    IslandUnlock,
    DevCheat,
    MarketPurchase,
    MarketSale,
    MarketRefund,
    ObstacleSend,
    ObstacleRefund
}

public class CurrencyWallet : UnityEngine.MonoBehaviour
{
    public static CurrencyWallet Instance { get; set; }
    public int Balance { get; set; }
    public bool CanAfford(int amount) => Balance >= amount;
    public bool TrySpend(int amount, CoinReason reason)
    {
        if (Balance < amount) return false;
        Balance -= amount;
        return true;
    }
    public void Add(int amount, CoinReason reason) => Balance += amount;
}

public static class ResourceCatalog
{
    public static ResourceData Find(string id) => null;
}

public class ResourceInventory : UnityEngine.MonoBehaviour
{
    private static ResourceInventory _instance;
    public static ResourceInventory Instance
    {
        get => _instance ??= new ResourceInventory();
        set => _instance = value;
    }
    public readonly Dictionary<string, int> Amounts = new Dictionary<string, int>(StringComparer.Ordinal);
    public void Add(string id, int amount) => Amounts[id] = GetAmount(id) + amount;
    public int GetAmount(string id) => Amounts.TryGetValue(id, out int v) ? v : 0;
    public bool HasAll(IEnumerable<ResourceStack> stacks)
    {
        foreach (var s in stacks) if (GetAmount(s.resourceId) < s.amount) return false;
        return true;
    }
    public bool TryRemoveAll(IEnumerable<ResourceStack> stacks)
    {
        if (!HasAll(stacks)) return false;
        foreach (var s in stacks) Amounts[s.resourceId] = GetAmount(s.resourceId) - s.amount;
        return true;
    }
    public bool TryRemoveFromAccount(IEnumerable<ResourceStack> stacks) => TryRemoveAll(stacks);
}

public static class WorldLaunch
{
    public static bool IsVisit;
}

public class ShopCatalog : UnityEngine.ScriptableObject
{
    public bool useTestCardList;
    public int unpricedTestCardPrice = 10;
    public List<CardData> cards = new List<CardData>();
    public List<CardData> testCards = new List<CardData>();
}

// Stub: AchievementManager.AddHarmony cộng Harmony vào điểm đảo qua ScoreManager.
public class ScoreManager : UnityEngine.MonoBehaviour
{
    public static ScoreManager Instance { get; set; }
    public int BonusScore { get; private set; }
    public void AddBonusScore(int points) { if (points != 0) BonusScore = System.Math.Max(0, BonusScore + points); }
}

public class CardDeskController : UnityEngine.MonoBehaviour
{
    public static CardDeskController Instance { get; set; }
    public readonly Dictionary<string, int> Held = new Dictionary<string, int>(StringComparer.Ordinal);
    public readonly Dictionary<CardData, int> HeldSlots = new Dictionary<CardData, int>();
    public int GetHeldCount(string cardId) => cardId != null && Held.TryGetValue(cardId, out int c) ? c : 0;
    public void AddRewardCard(CardData card)
    {
        if (card == null) return;
        string key = !string.IsNullOrEmpty(card.cardID) ? card.cardID : card.cardName ?? string.Empty;
        Held[key] = GetHeldCount(key) + 1;
        HeldSlots[card] = HeldSlots.TryGetValue(card, out int n) ? n + 1 : 1;
    }
    public void AddCardsWithoutSaving(CardData card, int count)
    {
        for (int i = 0; i < count; i++) AddRewardCard(card);
    }
    public Dictionary<CardData, int> GetHeldCards() => HeldSlots;
}

public static class SaveSync { public static bool SavesSuspended; }
public static class GemWallet
{
    public static int SyncCalls;
    public static long Balance = 1000;
    public static void SyncAchievementRewards() { SyncCalls++; }
    public static bool CanAfford(long amount) => amount <= 0 || Balance >= amount;
    public static void Spend(long amount, string reason, Action<bool, string> done)
    {
        if (amount <= 0) { done?.Invoke(true, null); return; }
        if (Balance < amount) { done?.Invoke(false, "Not enough gems."); return; }
        Balance -= amount;
        done?.Invoke(true, null);
    }
}
public class PlacedCard { public CardData cardData; }
public class EconomySaveSystem
{
    public static EconomySaveSystem Instance { get; set; }
    public EconomySaveData Progress = new EconomySaveData();
    private readonly Dictionary<string, int> shopPurchaseCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> discoveredCreatures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public int GetShopPurchaseCount(string cardId) => !string.IsNullOrEmpty(cardId) && shopPurchaseCounts.TryGetValue(cardId, out int c) ? c : 0;
    public void RecordShopPurchase(string cardId, int qty = 1)
    {
        if (string.IsNullOrEmpty(cardId) || qty <= 0) return;
        shopPurchaseCounts[cardId] = GetShopPurchaseCount(cardId) + qty;
    }
    public bool IsCreatureDiscovered(string cardId) => !string.IsNullOrEmpty(cardId) && discoveredCreatures.Contains(cardId);
    public void MarkCreatureDiscovered(string cardId) { if (!string.IsNullOrEmpty(cardId)) discoveredCreatures.Add(cardId); }
    public void MarkDirty() { }
    public bool SaveNow() => true;
}

public static class BreedingManager
{
    public static bool IsNewHybridKey(string key) => false;
}

public static class HexPlacementController
{
    public static HexCoordinates[] GetSuperHexOffsets(int clusterRadius) => Array.Empty<HexCoordinates>();
}

public class SettlementClusterManager : UnityEngine.MonoBehaviour
{
    public static SettlementClusterManager Instance { get; set; }
    public int CountBuildingClustersOfType(string buildingTypeId) => 0;
}

public class HexWorldGenerator : UnityEngine.MonoBehaviour
{
    public readonly Dictionary<HexCoordinates, UnityEngine.GameObject> MapTiles = new Dictionary<HexCoordinates, UnityEngine.GameObject>();
}

public static class SaveSlot
{
    public const string GuestId = "guest";
}

public static class WorldShareService
{
    public const int MaxSnapshotBytes = 300 * 1024;
    public const int MapColumns = 10;
}

public class CardCatalog
{
    public static CardCatalog Instance { get; set; }
    private readonly Dictionary<string, CardData> map = new Dictionary<string, CardData>(StringComparer.Ordinal);
    public IEnumerable<CardData> AllCards => map.Values;
    public void Register(CardData card)
    {
        if (card != null && !string.IsNullOrEmpty(card.cardID)) map[card.cardID] = card;
    }
    public CardData Find(string id) => id != null && map.TryGetValue(id, out var card) ? card : null;
}

public class WorldSaveSystem
{
    public static readonly WorldSaveSystem Instance = new WorldSaveSystem();
    public readonly CardCatalog Cards = new CardCatalog();
    public bool IsWorldReady => true;
    public bool SavesBlocked => false;
}

public class CreatureCareManager
{
    public static bool HasInstance => false;
    public static CreatureCareManager Instance { get; set; }
    public event Action<string, LumiWorld.Acs.CreatureQualityRank> OnRankUpgraded;
}
