using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public class Object
    {
        public string name = string.Empty;
        public static void Destroy(Object value) { }
    }

    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject, new() => new T();
    }

    public class MonoBehaviour : Object
    {
    }

    public class Sprite : Object
    {
    }

    public class Transform
    {
        public object rotation;
        public void SetParent(Transform parent, bool worldPositionStays) { }
    }

    public class GameObject : Object
    {
        private readonly Dictionary<Type, object> components = new Dictionary<Type, object>();
        private readonly List<object> childComponents = new List<object>();
        public readonly Transform transform = new Transform();
        public void SetActive(bool value) { }

        public T AddComponent<T>() where T : new()
        {
            var inst = new T();
            components[typeof(T)] = inst;
            childComponents.Add(inst);
            return inst;
        }

        public T GetComponent<T>() where T : class
        {
            return components.TryGetValue(typeof(T), out var inst) ? inst as T : null;
        }

        public T[] GetComponentsInChildren<T>(bool includeInactive = false) where T : class
        {
            var list = new List<T>();
            foreach (var c in childComponents) if (c is T t) list.Add(t);
            return list.ToArray();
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
        public float x;
        public float y;
        public float z;

        public static readonly Vector3 zero = new Vector3(0f, 0f, 0f);
        public static readonly Vector3 one = new Vector3(1f, 1f, 1f);

        public float sqrMagnitude => x * x + y * y + z * z;

        public Vector3(float x, float y, float z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
        }

        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);

        public static float Distance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dy = a.y - b.y;
            float dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }

    public struct RaycastHit
    {
        public Vector3 normal;
    }

    public static class Mathf
    {
        public const float Rad2Deg = 57.29578f;

        public static int Abs(int value) => Math.Abs(value);
        public static float Abs(float value) => Math.Abs(value);
        public static int Max(int a, int b) => Math.Max(a, b);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);
        public static int CeilToInt(float value) => (int)Math.Ceiling(value);
        public static int RoundToInt(float value) => (int)Math.Round(value, MidpointRounding.ToEven);
        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static float Repeat(float t, float length) => t - (float)Math.Floor(t / length) * length;

        public static float DeltaAngle(float current, float target)
        {
            float num = Repeat(target - current, 360f);
            if (num > 180f) num -= 360f;
            return num;
        }

        public static float LerpAngle(float a, float b, float t)
        {
            float delta = Repeat(b - a, 360f);
            if (delta > 180f) delta -= 360f;
            float clamped = t < 0f ? 0f : (t > 1f ? 1f : t);
            return a + delta * clamped;
        }
    }

    public static class Random
    {
        private static readonly System.Random Rng = new System.Random(42);
        public static int Range(int minInclusive, int maxExclusive) => Rng.Next(minInclusive, maxExclusive);
        public static float Range(float minInclusive, float maxInclusive)
            => minInclusive + (float)Rng.NextDouble() * (maxInclusive - minInclusive);
    }

    public static class Debug
    {
        public static readonly List<string> Warnings = new List<string>();
        public static void LogWarning(object value, Object context = null) => Warnings.Add(value?.ToString() ?? string.Empty);
        public static void Log(object value, Object context = null) { }
        public static void LogError(object value, Object context = null) { }
    }

    public sealed class SerializeField : Attribute { }
    public sealed class HideInInspectorAttribute : Attribute { }
    public sealed class Header : Attribute { public Header(string value) { } }
    public sealed class Tooltip : Attribute { public Tooltip(string value) { } }
    public sealed class TextArea : Attribute { public TextArea(int min, int max) { } }
    public sealed class MinAttribute : Attribute { public MinAttribute(float value) { } }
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
}

namespace LumiWorld.Acs
{
    public enum EcologicalTemperament { Neutral = 0, Passive = 1, Aggressive = 2 }

    public class SpeciesMappingEntry
    {
        public string gddKey;
        public AnimalSpeciesData species;
        public CardData creatureCard;
        public SpeciesIntegrationStatus integrationStatus = SpeciesIntegrationStatus.Active;
        public bool IsActive => integrationStatus == SpeciesIntegrationStatus.Active;
        public AffinityRole GetRole(BiomeAffinity affinity) => AffinityRole.Primary;
    }

    public class SpeciesMappingRegistry : UnityEngine.ScriptableObject
    {
        public List<SpeciesMappingEntry> entries = new List<SpeciesMappingEntry>();
        public bool TryGetActiveBySpeciesId(string speciesId, out SpeciesMappingEntry entry)
        {
            entry = entries.Find(e => e != null && e.IsActive && e.species != null && string.Equals(e.species.speciesID, speciesId, StringComparison.OrdinalIgnoreCase));
            return entry != null;
        }
    }

    public class BiomeSurface { }
    public enum DisasterKind
    {
        None = 0, Drought = 1, ForestFire = 2, Flood = 3, BarrenLand = 4,
        Cyclone = 5, Sandstorm = 6, Heatwave = 7, VolcanicEruption = 8,
        Blizzard = 9, Frostbite = 10
    }

    public class TileDisasterState
    {
        public bool HasAnyDisaster;
        public bool isBurned;
        public bool hasObstacle;
        public bool isFrozenRuins;
        public bool isSolumbraRuins;
        public bool isChilled;
        public int chillSourceCount;
        public float chillIntensity;
        public float chillExposureSeconds;
        public float warmthShieldRemainingSeconds;
        public float aridity;
        public bool hasReceivedWater;
        public BiomeAffinity affinity;
        public HexCoordinates coordinates;
        public bool IsArid => aridity > 0.01f;
        public bool Has(DisasterKind kind) => false;
        public void RefreshVisual() { }
        public static TileDisasterState Ensure(UnityEngine.GameObject go) => go.GetComponent<TileDisasterState>() ?? go.AddComponent<TileDisasterState>();
    }

    public static class DisasterRuntimeManager
    {
        public static bool IsReclamation(TileDisasterState state) => false;
        public static bool IsFrostIceBlock(TileDisasterState state) => false;
        public static bool HasActiveSunbreakCurableDisaster(TileDisasterState state) => false;
        public static bool HasActiveFrostDisaster(TileDisasterState state) => false;
        public static bool HasActiveSolumbraDisaster(TileDisasterState state) => false;
    }
    public class HabitatDefStub { public BiomeAffinity affinity; public HabitatIsland island = HabitatIsland.Wet; }
    public class HabitatCatalogStub
    {
        public readonly Dictionary<string, HabitatDefStub> Map = new Dictionary<string, HabitatDefStub>(StringComparer.Ordinal);
        public SpeciesMappingRegistry speciesRegistry = new SpeciesMappingRegistry();
        public bool TryGetHabitat(string cardId, out HabitatDefStub def) => Map.TryGetValue(cardId ?? string.Empty, out def);
    }
    public class HabitatRuntimeManager
    {
        public static HabitatRuntimeManager Active;
        public HabitatCatalogStub Catalog = new HabitatCatalogStub();
        public static bool TryGetActive(out HabitatRuntimeManager mgr) { mgr = Active; return mgr != null; }
        public static void PrepareForWorldChange() { }
        public static void NotifyWorldChanged() { }
    }
}

namespace LumiWorld.Acs.Islands
{
    public class IslandDefStub
    {
        public string id;
        public bool allowsRain;
        public bool allowsTerraform;
        public bool allowsSharedSettlements;
        public CardData[] startingTools = Array.Empty<CardData>();
        public object[] terrainZones = Array.Empty<object>();
        public UnityEngine.GameObject[] TerrainAt(HexCoordinates hex) => dryTiles;
        public UnityEngine.GameObject[] dryTiles = new UnityEngine.GameObject[3];
        public UnityEngine.GameObject[] lushTiles = new UnityEngine.GameObject[3];
    }

    public class IslandCatalogStub
    {
        public readonly List<IslandDefStub> islands = new List<IslandDefStub>();
        public UnityEngine.GameObject TryResolveRainLushTile(UnityEngine.GameObject tile) => null;
        public bool IsRainTransformableDryTile(UnityEngine.GameObject tile) => false;
        public bool AllowsRain(string id) => islands.Exists(i => i.id == id && i.allowsRain);
        public IslandDefStub Find(string id) => islands.Find(i => i.id == id);
    }

    public class IslandRuntimeManager : UnityEngine.MonoBehaviour
    {
        public static IslandRuntimeManager Instance { get; set; }
        public IslandCatalogStub Catalog { get; set; }
        public readonly Dictionary<HexCoordinates, string> RegionMap = new Dictionary<HexCoordinates, string>();
        public readonly HashSet<string> Unlocked = new HashSet<string>(StringComparer.Ordinal);
        public string IslandAt(HexCoordinates hex) => RegionMap.TryGetValue(hex, out var id) ? id : "starter";
        public bool IsUnlocked(string id) => id == "starter" || Unlocked.Contains(id);
    }
}

public class ResourceData : UnityEngine.ScriptableObject
{
    public string resourceID;
    public string resourceName;
}

public class ResourceStack
{
    public string resourceId;
    public int amount;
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
    public static ResourceInventory Instance { get; set; }
    public int GetAmount(string id) => 0;
    public bool HasAll(IEnumerable<ResourceStack> stacks) => true;
    public bool TryRemoveFromAccount(IEnumerable<ResourceStack> stacks) => true;
}

public class HexWorldGenerator : UnityEngine.MonoBehaviour
{
    public readonly Dictionary<HexCoordinates, UnityEngine.GameObject> MapTiles = new Dictionary<HexCoordinates, UnityEngine.GameObject>();
    public UnityEngine.GameObject CreateTile(HexCoordinates hex, UnityEngine.GameObject prefab, int level, bool lush, object rot) => new UnityEngine.GameObject();
}

public class PlacedCard
{
    public CardType CardType;
    public CardData cardData;
    public readonly UnityEngine.Transform transform = new UnityEngine.Transform();
}

public class RiverNetworkManager
{
    public static RiverNetworkManager Instance { get; set; }
    public readonly HashSet<HexCoordinates> Rivers = new HashSet<HexCoordinates>();
    public bool HasRiver(HexCoordinates hex) => Rivers.Contains(hex);
}

public static class WorldLaunch { public static bool IsVisit; }
public static class SaveSync { public static bool SavesSuspended; }
public class WorldSaveSystem
{
    public static WorldSaveSystem Instance = new WorldSaveSystem();
    public bool SavesBlocked;
    public static void MarkDirty() { }
}
