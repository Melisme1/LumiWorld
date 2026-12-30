// Managed stand-ins for lifecycle/adapter checks. These are outside Assets and never ship.
// They do not simulate Unity rendering, native object lifetime or engine serialization.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace UnityEngine
{
    public enum FindObjectsInactive { Exclude, Include }
    public class Object
    {
        public string name;
        public static T FindAnyObjectByType<T>() where T : class => null;
        public static T[] FindObjectsByType<T>(FindObjectsInactive inactive = FindObjectsInactive.Exclude) where T : class => Array.Empty<T>();
        public static void Destroy(Object value) { }
        public static void DontDestroyOnLoad(Object value) { }
    }
    public static class JsonUtility
    {
        private static readonly JsonSerializerOptions Opts = new JsonSerializerOptions { IncludeFields = true };
        public static string ToJson(object obj, bool prettyPrint = false) => JsonSerializer.Serialize(obj, obj?.GetType() ?? typeof(object), Opts);
        public static T FromJson<T>(string json) => string.IsNullOrWhiteSpace(json) ? default : JsonSerializer.Deserialize<T>(json, Opts);
    }
    public class MonoBehaviour : Object
    {
        public Transform transform = new Transform();
        public GameObject gameObject = new GameObject("test");
    }
    public class Transform
    {
        public Transform parent;
        public T[] GetComponentsInChildren<T>() => Array.Empty<T>();
    }
    public class GameObject : Object
    {
        public GameObject(string value) { name = value; }
        public T AddComponent<T>() => throw new InvalidOperationException("Unexpected auto-bootstrap in test: " + typeof(T));
    }
    public static class Application { public static bool isPlaying = true, runInBackground; }
    public static class Time { public static float timeScale = 1, unscaledTime; }
    public static class Debug
    {
        public static int ExceptionCount;
        public static void Log(object value, Object context = null) { }
        public static void LogWarning(object value, Object context = null) { }
        public static void LogException(Exception value, Object context = null) { ExceptionCount++; }
    }
    public static class Mathf
    {
        public static int Max(int a, int b) => Math.Max(a, b);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static int FloorToInt(float value) => (int)Math.Floor(value);
        public static int RoundToInt(float value) => (int)Math.Round(value, MidpointRounding.ToEven);
    }
    public static class Random { public static int Range(int min, int max) => min; public static float Range(float min, float max) => min; }
    public static class Resources
    {
        public static Object[] Assets = Array.Empty<Object>();
        public static T[] LoadAll<T>(string path) => Assets.OfType<T>().ToArray();
    }
    public sealed class DefaultExecutionOrder : Attribute { public DefaultExecutionOrder(int order) { } }
    public sealed class DisallowMultipleComponent : Attribute { }
    public sealed class SerializeField : Attribute { }
    public sealed class Tooltip : Attribute { public Tooltip(string value) { } }
    public sealed class Min : Attribute { public Min(float value) { } }
    public sealed class ContextMenu : Attribute { public ContextMenu(string value) { } }
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public sealed class RuntimeInitializeOnLoadMethod : Attribute
    { public RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType type) { } }
}

public enum CoinReason { StarterKit, OrderReward, MarketSale, MarketRefund, CardPurchase, IslandUnlock }
public class CurrencyWallet
{
    public static CurrencyWallet Instance = new CurrencyWallet();
    public int StarterCoins = 100, Balance;
    public event Action<int, int, CoinReason> OnBalanceChanged;
    public void RestoreBalance(int amount) => Balance = amount;
    public void Add(int amount, CoinReason reason) { Balance += amount; OnBalanceChanged?.Invoke(Balance, amount, reason); }
    public bool TrySpend(int amount, CoinReason reason)
    {
        if (Balance < amount) return false;
        Balance -= amount;
        OnBalanceChanged?.Invoke(Balance, -amount, reason);
        return true;
    }
}
public class ResourceInventory
{
    public static ResourceInventory Instance = new ResourceInventory();
    public int Amount = 1000;
    public event Action<string, int, int> OnInventoryChanged;
    public void RestoreAmounts(List<ResourceStack> stacks) { }
    public int GetAmount(string id) => Amount;
    public int GetFreeSpace(ResourceData res) => 999;
    public int AddFromAccount(ResourceData res, int amount) { Amount += amount; return amount; }
    public bool TryRemoveFromAccount(IList<ResourceStack> stacks) => TryRemoveAll(stacks);
    public bool HasAll(List<ResourceStack> stacks) => stacks.All(s => s.amount <= Amount);
    public bool TryRemoveAll(IList<ResourceStack> stacks)
    {
        if (!stacks.All(s => s.amount <= Amount)) return false;
        foreach (var stack in stacks) { Amount -= stack.amount; OnInventoryChanged?.Invoke(stack.resourceId, Amount, -stack.amount); }
        return true;
    }
}
public class ResourceData { public string resourceID = "wood", resourceName = "Wood"; public int baseValue = 2; }
public static class ResourceCatalog
{
    public static ResourceData Wood = new ResourceData();
    public static ResourceData Find(string id) => id == "wood" ? Wood : null;
}
public class OrderRequirement { public ResourceData resource; public int minAmount = 1, maxAmount = 1; }
public enum OrderDifficulty { Easy, Medium, Hard, Vip }
// These fixtures have no obsolete hybrids and only use starter resources.
public static class ObsoleteHybridMigration
{
    public static bool Migrate(EconomySaveData data) => false;
}
namespace LumiWorld.Acs.Islands
{
    public sealed class IslandRuntimeManager
    {
        public static IslandRuntimeManager Instance => null;
        public bool IsUnlocked(string id) => id == "starter";
    }
}
public class OrderTemplate : UnityEngine.Object
{
    public string templateId = "baseline", customerName = "Test";
    public bool isBaseline = true;
    public bool isVipOrder;
    public OrderDifficulty EffectiveDifficulty => isVipOrder ? OrderDifficulty.Vip : OrderDifficulty.Easy;
    public float rewardMultiplier = 1;
    public int minScoreRequired;
    public List<OrderRequirement> requirements = new List<OrderRequirement>();
}
public class ScoreManager
{
    public static ScoreManager Instance = new ScoreManager();
    public int CurrentScore;
}
public class BiomeHarvestManager : UnityEngine.Object { public List<BiomeHarvestCluster> Clusters = new List<BiomeHarvestCluster>(); }
public class BiomeHarvestCluster { public ResourceData ResourceData; public List<object> Animals = new List<object>(); }
public enum CardType { Creature, Terrain, Building, Special }
public class PlacedCard { public CardData cardData; }
public class AnimalIndividual : UnityEngine.MonoBehaviour { public AnimalSpeciesData speciesData; }
public class AnimalSpeciesData { public string speciesID; }
public static class WorldLaunch { public static bool IsVisit; }
public static class SaveSlot { public const string GuestId = "guest"; public static string PlayerId = "test"; public static bool IsAccount => true; }
public static class SaveSync { public static bool SavesSuspended; public static void MarkEconomyDirty() { } public static void QueueUpload() { } }
namespace LumiWorld.Acs
{
    public sealed class HybridAuraResolver
    {
        public static bool TryGetActive(out HybridAuraResolver resolver) { resolver = null; return false; }
        public void GetActiveOrderBonuses(out float vipBonus, out float starterCoinBonus, out float refillMult)
        { vipBonus = 0f; starterCoinBonus = 0f; refillMult = 1f; }
        public IEnumerable<string> GetActiveRareDropResourceIds() => Array.Empty<string>();
    }
}
public class FoodAmountRecord { public string resourceId; public long amount; }
public class CardData { public string cardID; public string cardName; public CardType cardType; public ResourceData producedResource; }
public static class CardTradeIds
{
    public static bool IsCardId(string id) => id != null && id.StartsWith("card.", StringComparison.Ordinal);
    public static CardData Find(string id) => null;
}
public static class HandCards { public static bool Available => false; public static bool AddWithoutSaving(CardData c, int count) => false; public static bool TakeWithoutSaving(string cardId, int count) => false; }
public static class GemWallet
{
    public static int Balance = 1000;
    public static bool CanAfford(int amount) => Balance >= amount;
    public static void Spend(int amount, string reason, Action<bool, string> done) => done?.Invoke(CanAfford(amount), null);
    public static void NotifyPurchased(GemsPurchasedPayload payload) { }
}
public static class TradeSync { public static void NotifyOffered(TradeOfferedPayload p) { } }
public static class GameDialogUI { public static void ShowNotice(string msg, string title = null) { } }
public class CoinsFromSalePayload { public int coins; }
public class TradeOfferedPayload { public string offerId; public string fromUsername; }
public class GemsPurchasedPayload { public int gems; }
public class ItemsPayload { public string resourceId; public int amount; }
public class ObstacleInboxPayload { public string obstacleId; public string kind; public int q; public int r; public string senderName; }

namespace LumiWorld.Acs
{
    public enum DisasterKind { ForestFire, Cyclone, Drought, BarrenLand, Obstacle }
    public static class DisasterCatalog { public static string DisplayName(DisasterKind kind) => kind.ToString(); }
    public class DisasterRuntimeManager
    {
        public static DisasterRuntimeManager Instance;
        public static bool TryGetActive(out DisasterRuntimeManager mgr) { mgr = null; return false; }
        public bool ApplyInboxObstacle(ObstacleInboxPayload payload, string itemId) => true;
        public bool ApplyInboxObstacle(ObstacleInboxPayload payload, string itemId, out bool discard) { discard = false; return true; }
    }
    public class ProductionSlotRate { public string resourceId; public double unitsPerMinute; }
    public class HabitatProductionState { public List<ProductionSlotRate> rates = new List<ProductionSlotRate>(); }
    public class HabitatResourceSlot { public string selectedResourceId; }
    public class HabitatResident { public string speciesId; }
    public class HabitatState { public List<HabitatResident> residents = new List<HabitatResident>(); public List<HabitatResourceSlot> slots = new List<HabitatResourceSlot>(); }
    public class ResourceProductionRuntime
    {
        public List<HabitatProductionState> States = new List<HabitatProductionState>();
    }
    public class HabitatRuntimeManager
    {
        public List<HabitatState> Habitats = new List<HabitatState>();
        public static bool TryGetActive(out HabitatRuntimeManager mgr) { mgr = null; return false; }
    }
}

public interface IEconomySaveStore { EconomySaveData Load(); bool Save(EconomySaveData data); }
public sealed class LocalEconomySaveStore : IEconomySaveStore
{
    public bool SavingDisabled { get; set; }
    public LocalEconomySaveStore(string playerId) => throw new InvalidOperationException("Test must not open a player profile.");
    public EconomySaveData Load() => throw new InvalidOperationException();
    public bool Save(EconomySaveData data) => throw new InvalidOperationException();
}
internal sealed class MemoryEconomyStore : IEconomySaveStore
{
    private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { IncludeFields = true };
    public EconomySaveData Saved;
    public bool Fail;
    public int Writes;
    public EconomySaveData Load() => Saved;
    public bool Save(EconomySaveData data)
    {
        Writes++;
        if (Fail) return false;
        Saved = JsonSerializer.Deserialize<EconomySaveData>(JsonSerializer.Serialize(data, Json), Json);
        return true;
    }
}
