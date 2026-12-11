// Managed stand-ins only: no Unity scene lifecycle, asset loading or player save access.
using System;
using System.Collections.Generic;
namespace UnityEngine
{
    public class Object
    {
        public string name;
        public static void DontDestroyOnLoad(Object value) { }
    }
    public class ScriptableObject : Object { }
    public class MonoBehaviour : Object
    {
        public GameObject gameObject = new GameObject("care");
        protected static T FindAnyObjectByType<T>() where T : class => null;
        protected static void Destroy(Object value) { }
    }
    public class GameObject : Object { public GameObject(string name) { this.name = name; } public T AddComponent<T>() where T : new() => new T(); }
    public static class Application { public static bool isPlaying = true; }
    public sealed class TooltipAttribute : Attribute { public TooltipAttribute(string text) { } }
    public sealed class MinAttribute : Attribute { public MinAttribute(float value) { } }
    public sealed class RangeAttribute : Attribute { public RangeAttribute(float min, float max) { } }
    public sealed class CreateAssetMenuAttribute : Attribute { public string fileName, menuName; }
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute
    { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) { } }
    public static class Mathf
    {
        public static int Max(int a, int b) => Math.Max(a, b);
        public static int Min(int a, int b) => Math.Min(a, b);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static int Clamp(int v, int lo, int hi) => v < lo ? lo : (v > hi ? hi : v);
        public static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);
        public static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        public static float Round(float v) => (float)Math.Round(v);
        public static int RoundToInt(float v) => (int)Math.Round(v);
        public static int CeilToInt(float v) => (int)Math.Ceiling(v);
        public static int FloorToInt(float v) => (int)Math.Floor(v);
    }
    public static class Random { public static float value => 0.5f; }
    public static class Debug
    {
        public static int Exceptions;
        public static void LogError(string message, Object context) => throw new Exception(message);
        public static void LogException(Exception error, Object context) { Exceptions++; }
    }
}
namespace UnityEngine.Serialization
{ public sealed class FormerlySerializedAsAttribute : Attribute { public FormerlySerializedAsAttribute(string name) { } } }
public readonly struct HexCoordinates : IEquatable<HexCoordinates>
{
    private readonly int x;
    public HexCoordinates(int x) { this.x = x; }
    public bool Equals(HexCoordinates other) => x == other.x;
    public override bool Equals(object other) => other is HexCoordinates hex && Equals(hex);
    public override int GetHashCode() => x;
    public static bool operator ==(HexCoordinates a, HexCoordinates b) => a.Equals(b);
    public static bool operator !=(HexCoordinates a, HexCoordinates b) => !a.Equals(b);
}
public enum CardRarity { Common = 0, Epic = 1, Legend = 2 }
public enum AnimalLocomotionType { Ground = 0, Flying = 1, Swimming = 2, Amphibian = 3 }
public class ResourceData : UnityEngine.Object { public string resourceID; public string resourceName = "Wood"; public int maxStackSize = 10000; }
public class AnimalSpeciesData { public string speciesID; }
public class CardData
{
    public string cardID;
    public string cardName;
    public CardRarity rarity = CardRarity.Common;
    public AnimalSpeciesData animalSpeciesData;
}
public class PlacedCard { public CardData cardData; }
public class ResourceStack { public string resourceId; public int amount; }
public enum CoinReason { CardPurchase, StarterKit }
public class CurrencyWallet
{
    public static CurrencyWallet Instance { get; set; } = new CurrencyWallet();
    public int Balance { get; set; } = 1000;
    public bool CanAfford(int amount) => Balance >= amount;
    public void Add(int amount, CoinReason reason) => Balance += amount;
    public bool TrySpend(int amount, CoinReason reason)
    {
        if (Balance < amount) return false;
        Balance -= amount;
        return true;
    }
}
public class AnimalIndividual
{
    public string UniqueID = string.Empty;
    public AnimalSpeciesData SpeciesData;
    public LumiWorld.Acs.HabitatPlacementIdentity Identity;
    public T GetComponentInParent<T>() where T : class => Identity as T;
}
public static class WorldSaveSystem
{
    public static void MarkDirty() { }
}
public static class HabitatRuntimeManager
{
    public static void NotifyWorldChanged() { }
}
public class EconomySaveSystem
{
    public static EconomySaveSystem Instance = new EconomySaveSystem();
    public static bool HasInstance => Instance != null;
    public readonly Dictionary<string, int> StoredCreatures = new Dictionary<string, int>(StringComparer.Ordinal);
    public void Attach(ResourceInventory inventory) { }
    public int CountStoredCreatures(string cardKey) => cardKey != null && StoredCreatures.TryGetValue(cardKey, out int c) ? c : 0;
    public bool SaveNow() => true;
}
public static class CardDeskController
{
    public static string GetCardKey(CardData card) => card != null ? (card.cardID ?? card.cardName ?? string.Empty) : string.Empty;
}
public static class HandCards
{
    public static bool Available = true;
    public static readonly Dictionary<string, (CardData card, int count)> Held = new Dictionary<string, (CardData, int)>(StringComparer.Ordinal);
    public static int Count(string key) => key != null && Held.TryGetValue(key, out var e) ? e.count : 0;
    public static IEnumerable<KeyValuePair<CardData, int>> Creatures()
    {
        foreach (var kv in Held) yield return new KeyValuePair<CardData, int>(kv.Value.card, kv.Value.count);
    }
    public static bool TakeWithoutSaving(string key, int count)
    {
        if (!Held.TryGetValue(key, out var e) || e.count < count) return false;
        Held[key] = (e.card, e.count - count);
        return true;
    }
    public static bool AddWithoutSaving(CardData card, int count)
    {
        string k = CardDeskController.GetCardKey(card);
        if (string.IsNullOrEmpty(k)) return false;
        Held[k] = Held.TryGetValue(k, out var e) ? (card, e.count + count) : (card, count);
        return true;
    }
}
public static class WorldLaunch { public static bool IsVisit; }
public static class BreedingManager
{
    public static AnimalSpeciesData GetOrCreateBraluffSpecies() => new AnimalSpeciesData { speciesID = "braluff" };
    public static CardData GetOrCreateBraluffCard() => new CardData { cardID = "creature_braluff", cardName = "Braluff" };
    public static AnimalSpeciesData GetOrCreateHybridSpecies(string key, string name, AnimalLocomotionType loco = AnimalLocomotionType.Ground) => new AnimalSpeciesData { speciesID = key };
    public static CardData ResolveCardSafe(string name, params string[] searchKeys) => new CardData { cardID = name, cardName = name };
}
namespace LumiWorld.Acs
{
    public class HabitatPlacementIdentity
    {
        public string PlacementId;
        public CreatureQualityRank QualityRank = CreatureQualityRank.RankI;
        public PlacedCard PlacedCard;
        public bool TrySetQualityRank(CreatureQualityRank next) { QualityRank = next; return true; }
        public T GetComponent<T>() where T : class => PlacedCard as T;
    }
    public class ResourceProductionCatalog
    { public SpeciesMappingRegistry speciesRegistry = new SpeciesMappingRegistry(); public List<ResourceProductionDefinition> resources = new List<ResourceProductionDefinition>(); }
    public static class HabitatTopologyService { public const int MaximumHexCount = 6; }
    public sealed class HybridPassiveDefinition { public CardRarity rarity = CardRarity.Common; }
    public sealed class HybridPassiveCatalog
    {
        private static readonly HybridPassiveCatalog Instance = new HybridPassiveCatalog();
        public static HybridPassiveCatalog LoadOrDefault() => Instance;
        public bool TryFind(string speciesId, out HybridPassiveDefinition def) { def = null; return false; }
    }
}
