using System;
using System.Collections.Generic;
using UnityEngine;
using LumiWorld.Acs;

/// <summary>
/// Quản lý dữ liệu Tiến trình Chăm sóc (Care Progress 0..100) và Cường hóa Nâng Rank (Rank I -> Rank V) cho từng cá thể sinh vật:
/// - Care tăng từ Món Yêu Thích / Đồ ăn Chế Biến (Crafted Food) và Thảo dược Herbal (Treat).
/// - Đủ 100 Care -> Có thể cường hóa Rank (FC Online style) dùng 1–5 phôi thẻ thú trên tay + Coins + Nguyên liệu.
/// - Thất bại không mất thú chính và không tụt Rank, nhưng Care reset về 0.
/// </summary>
public class CreatureCareManager : MonoBehaviour
{
    private static CreatureCareManager instance;
    private static bool isApplicationQuitting = false;

    public static bool HasInstance => instance != null && !isApplicationQuitting;

    public static CreatureCareManager Instance
    {
        get
        {
            if (isApplicationQuitting) return null;

            if (instance == null)
            {
                instance = FindAnyObjectByType<CreatureCareManager>();
                if (instance == null)
                {
                    if (!Application.isPlaying || isApplicationQuitting)
                        return null;

                    GameObject go = new GameObject("CreatureCareManager");
                    instance = go.AddComponent<CreatureCareManager>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
    }

    private readonly Dictionary<string, int> creatureCareProgress = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    public event Action<string, int> OnCareProgressChanged;
    public event Action<string, CreatureQualityRank> OnRankUpgraded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        instance = null;
        isApplicationQuitting = false;
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        isApplicationQuitting = false;
        DontDestroyOnLoad(gameObject);
    }

    private void OnApplicationQuit()
    {
        isApplicationQuitting = true;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    public int GetCareProgress(string individualId)
    {
        if (string.IsNullOrEmpty(individualId)) return 0;
        return creatureCareProgress.TryGetValue(individualId, out int care) ? care : 0;
    }

    // Tên người chơi đặt cho từng sinh vật, theo placementId; lưu trong bản lưu đảo
    private readonly Dictionary<string, string> customNames = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    /// Khóa dùng chung cho điểm chăm sóc và tên: placementId của thẻ sinh vật (giống HabitatResident.individualId).
    /// Chỉ khi chưa có HabitatPlacementIdentity mới dùng UniqueID của AnimalIndividual.
    /// </summary>
    public static string KeyOf(AnimalIndividual animal, HabitatPlacementIdentity identity)
    {
        if (identity == null && animal != null) identity = animal.GetComponentInParent<HabitatPlacementIdentity>();
        if (identity != null && !string.IsNullOrEmpty(identity.PlacementId)) return identity.PlacementId;
        return animal != null ? animal.UniqueID : string.Empty;
    }

    public string GetCustomName(string individualId) =>
        !string.IsNullOrEmpty(individualId) && customNames.TryGetValue(individualId, out string name) ? name : null;

    /// <summary>Đặt tên cho sinh vật và đánh dấu cần lưu đảo.</summary>
    public void SetCustomName(string individualId, string name)
    {
        if (string.IsNullOrEmpty(individualId) || WorldLaunch.IsVisit) return;
        if (string.IsNullOrWhiteSpace(name)) customNames.Remove(individualId);
        else customNames[individualId] = name;
        WorldSaveSystem.MarkDirty();
    }

    /// <summary>Nạp điểm chăm sóc và tên từ bản lưu đảo (không phát sự kiện, không ghi save).</summary>
    public void RestoreCreature(string individualId, int careProgress, string customName)
    {
        if (string.IsNullOrEmpty(individualId)) return;
        if (careProgress > 0) creatureCareProgress[individualId] = Mathf.Clamp(careProgress, 0, 100);
        else creatureCareProgress.Remove(individualId);
        if (!string.IsNullOrEmpty(customName)) customNames[individualId] = customName;
    }

    /// <summary>
    /// Chăm sóc tăng Care Progress bằng Coins; không tác động đến độ no hay kho thức ăn.
    /// </summary>
    public bool CareCreature(string individualId, out string feedback)
    {
        feedback = string.Empty;
        // Đảo đang xem của người khác: không chăm sóc, không trừ Coins
        if (WorldLaunch.IsVisit)
        {
            feedback = "Không thể chăm sóc sinh vật trên đảo người khác.";
            return false;
        }
        if (string.IsNullOrEmpty(individualId))
        {
            feedback = "Creature not found.";
            return false;
        }

        const int feedCostCoins = 2;
        if (CurrencyWallet.Instance != null && !CurrencyWallet.Instance.CanAfford(feedCostCoins))
        {
            feedback = $"Not enough Coins to care! Need {feedCostCoins} Coins.";
            return false;
        }

        int current = GetCareProgress(individualId);
        if (current >= 100)
        {
            feedback = "Care bar is full 100%! Click Rank Up.";
            return false;
        }

        // Trừ phí cho ăn; trừ không được thì không chăm (trước đây bỏ qua kết quả nên chăm miễn phí)
        if (CurrencyWallet.Instance != null && !CurrencyWallet.Instance.TrySpend(feedCostCoins, CoinReason.CardPurchase))
        {
            feedback = $"Không đủ Coins để chăm sóc! Cần {feedCostCoins} Coins.";
            return false;
        }

        int newCare = Mathf.Min(100, current + 25);
        creatureCareProgress[individualId] = newCare;
        WorldSaveSystem.MarkDirty();
        OnCareProgressChanged?.Invoke(individualId, newCare);

        feedback = $"Cared! Care: {newCare}/100 (+25)";
        return true;
    }

    /// <summary>
    /// Tăng Care Progress từ hoạt động cho ăn thực tế (Favorite Food / Crafted Food).
    /// Món thường không yêu thích và món không thích trả 0 Care.
    /// </summary>
    public int GrantCareFromFeeding(
        string individualId,
        string speciesId,
        string foodId,
        CreatureFoodPreference preference,
        int unitsFed,
        CardRarity fallbackCardRarity = CardRarity.Common)
    {
        if (WorldLaunch.IsVisit || string.IsNullOrEmpty(individualId) || unitsFed <= 0)
            return 0;

        int gain = CreatureEnhancementRules.GetCareGainFromFood(speciesId, foodId, preference, unitsFed, fallbackCardRarity);
        if (gain <= 0)
            return 0;

        int current = GetCareProgress(individualId);
        int next = Mathf.Min(CreatureEnhancementRules.CareRequiredForEnhancement, current + gain);
        int actual = next - current;
        if (actual <= 0)
            return 0;

        creatureCareProgress[individualId] = next;
        WorldSaveSystem.MarkDirty();
        OnCareProgressChanged?.Invoke(individualId, next);
        return actual;
    }

    /// <summary>
    /// Cộng trực tiếp Care Progress (ví dụ phần thưởng từ thuốc linh dược F7 Aurora Panacea Elixir).
    /// Tự động scale theo độ hiếm sinh vật, chặn ở 100 và không chạy khi đang thăm đảo người khác.
    /// </summary>
    public int GrantCareBonus(
        string individualId,
        string speciesId,
        int baseBonus,
        CardRarity fallbackCardRarity = CardRarity.Common)
    {
        if (WorldLaunch.IsVisit || string.IsNullOrEmpty(individualId) || baseBonus <= 0)
            return 0;

        float mult = CreatureEnhancementRules.GetCareGainMultiplier(speciesId, fallbackCardRarity);
        int gain = Mathf.Max(1, Mathf.RoundToInt(baseBonus * mult));
        int current = GetCareProgress(individualId);
        int next = Mathf.Min(CreatureEnhancementRules.CareRequiredForEnhancement, current + gain);
        int actual = next - current;
        if (actual <= 0)
            return 0;

        creatureCareProgress[individualId] = next;
        WorldSaveSystem.MarkDirty();
        OnCareProgressChanged?.Invoke(individualId, next);
        return actual;
    }

    /// <summary>
    /// Dùng Thảo dược Herbal (Herbal Flower Powder / Forest Herbal Syrup) từ nút Treat để tăng Care ngay cả khi thú đang no.
    /// </summary>
    public bool TreatWithHerbal(
        string individualId,
        string speciesId,
        string herbalResourceId,
        out int actualCareGain,
        out string feedback,
        CardRarity fallbackCardRarity = CardRarity.Common)
    {
        actualCareGain = 0;
        feedback = string.Empty;

        if (WorldLaunch.IsVisit)
        {
            feedback = "Cannot treat creatures on another island.";
            return false;
        }
        if (string.IsNullOrEmpty(individualId))
        {
            feedback = "Creature not found.";
            return false;
        }
        if (!CreatureEnhancementRules.TryGetHerbalCareGain(herbalResourceId, speciesId, out int gain, out string herbalName, fallbackCardRarity))
        {
            feedback = "Invalid herbal treat item.";
            return false;
        }

        int current = GetCareProgress(individualId);
        if (current >= CreatureEnhancementRules.CareRequiredForEnhancement)
        {
            feedback = "Care is already 100%! Ready to Enhance Rank.";
            return false;
        }

        ResourceInventory inventory = ResourceInventory.Instance;
        if (inventory == null || inventory.GetAmount(herbalResourceId) < 1)
        {
            feedback = $"Out of {herbalName} in Warehouse.";
            return false;
        }

        var cost = new[] { new ResourceStack { resourceId = herbalResourceId, amount = 1 } };
        if (!inventory.TryRemoveAll(cost))
        {
            feedback = $"Out of {herbalName} in Warehouse.";
            return false;
        }

        EconomySaveSystem.Instance?.SaveNow();

        int next = Mathf.Min(CreatureEnhancementRules.CareRequiredForEnhancement, current + gain);
        actualCareGain = next - current;
        creatureCareProgress[individualId] = next;
        WorldSaveSystem.MarkDirty();
        OnCareProgressChanged?.Invoke(individualId, next);

        feedback = $"Used {herbalName}! +{actualCareGain} Care ({next}/100)";
        return true;
    }

    /// <summary>
    /// Trả về SpeciesId dùng cho rule Care/Enhancement từ CardData.
    /// </summary>
    public static string ResolveCardSpeciesId(CardData card)
    {
        if (card == null) return string.Empty;
        if (card.animalSpeciesData != null && !string.IsNullOrEmpty(card.animalSpeciesData.speciesID))
            return card.animalSpeciesData.speciesID;
        return card.cardID ?? string.Empty;
    }

    /// <summary>
    /// Số thẻ mới (chưa từng thu hồi từ đảo) có thể dùng làm phôi cường hóa cho cardKey.
    /// Loại trừ các cá thể đang lưu metadata trong EconomySaveSystem.storedCreatures.
    /// </summary>
    public static int GetAvailableFodderCount(string cardKey)
    {
        if (string.IsNullOrEmpty(cardKey) || !HandCards.Available) return 0;
        int held = HandCards.Count(cardKey);
        int recalled = EconomySaveSystem.HasInstance ? EconomySaveSystem.Instance.CountStoredCreatures(cardKey) : 0;
        return Mathf.Max(0, held - recalled);
    }

    /// <summary>
    /// Danh sách thẻ thú mới trên tay (không bao gồm thú đã thu hồi từ đảo) có thể chọn làm phôi.
    /// </summary>
    public static List<(CardData card, int availableCount)> GetAvailableFodderCards()
    {
        var result = new List<(CardData card, int availableCount)>();
        if (!HandCards.Available) return result;

        var seenKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (KeyValuePair<CardData, int> pair in HandCards.Creatures())
        {
            CardData card = pair.Key;
            if (card == null) continue;
            string key = CardDeskController.GetCardKey(card);
            if (string.IsNullOrEmpty(key) || !seenKeys.Add(key)) continue;

            int recalled = EconomySaveSystem.HasInstance ? EconomySaveSystem.Instance.CountStoredCreatures(key) : 0;
            int avail = Mathf.Max(0, pair.Value - recalled);
            if (avail > 0)
                result.Add((card, avail));
        }
        return result;
    }

    /// <summary>
    /// Cường hóa Rank kiểu FC Online (1–5 phôi thẻ + Coins + Nguyên liệu khi Care >= 100):
    /// - Thú chính & Rank hiện tại an toàn 100% dù thất bại.
    /// - Không bảo hiểm; thành công hay thất bại đều reset Care về 0 và tiêu hao phôi + Coins + nguyên liệu.
    /// </summary>
    public bool TryEnhanceRank(
        AnimalIndividual animal,
        HabitatPlacementIdentity identity,
        string speciesId,
        IReadOnlyList<CardData> fodderCards,
        out bool succeeded,
        out EnhancementEvaluation evaluation,
        out string resultInfo,
        CardRarity fallbackTargetRarity = CardRarity.Common,
        Func<double> rollProvider = null)
    {
        succeeded = false;
        resultInfo = string.Empty;
        evaluation = default;

        if (WorldLaunch.IsVisit)
        {
            resultInfo = "Cannot enhance creatures on another island.";
            return false;
        }

        if (identity == null && animal != null) identity = animal.GetComponentInParent<HabitatPlacementIdentity>();
        string id = KeyOf(animal, identity);
        if (string.IsNullOrEmpty(id))
        {
            resultInfo = "Missing creature identity.";
            return false;
        }

        string effectiveSpecies = speciesId;
        if (string.IsNullOrEmpty(effectiveSpecies) && animal != null && animal.SpeciesData != null)
            effectiveSpecies = animal.SpeciesData.speciesID;
        if (string.IsNullOrEmpty(effectiveSpecies) && identity != null)
        {
            var placed = identity.GetComponent<PlacedCard>();
            if (placed != null)
                effectiveSpecies = ResolveCardSpeciesId(placed.cardData);
        }
        effectiveSpecies ??= string.Empty;

        CreatureQualityRank currentRank = identity != null ? identity.QualityRank : CreatureQualityRank.RankI;
        int currentCare = GetCareProgress(id);

        var fodderInputs = new List<FodderCardInput>();
        if (fodderCards != null)
        {
            for (int i = 0; i < fodderCards.Count; i++)
            {
                CardData card = fodderCards[i];
                if (card == null) continue;
                string cardKey = CardDeskController.GetCardKey(card);
                fodderInputs.Add(new FodderCardInput(cardKey, ResolveCardSpeciesId(card), card.rarity));
            }
        }

        evaluation = CreatureEnhancementRules.EvaluateEnhancement(
            effectiveSpecies, currentRank, currentCare, fodderInputs, fallbackTargetRarity);

        if (!evaluation.CanAttempt)
        {
            resultInfo = evaluation.BlockReason;
            return false;
        }

        // Validate distinct fodder card availability in Hand (excluding recalled creatures).
        var requiredByKey = new Dictionary<string, (CardData card, int count)>(StringComparer.Ordinal);
        for (int i = 0; i < fodderCards.Count; i++)
        {
            CardData card = fodderCards[i];
            if (card == null)
            {
                resultInfo = "Invalid fodder card slot.";
                return false;
            }
            string cardKey = CardDeskController.GetCardKey(card);
            if (string.IsNullOrEmpty(cardKey))
            {
                resultInfo = "Invalid fodder card key.";
                return false;
            }
            if (requiredByKey.TryGetValue(cardKey, out var entry))
                requiredByKey[cardKey] = (entry.card, entry.count + 1);
            else
                requiredByKey[cardKey] = (card, 1);
        }

        if (!HandCards.Available)
        {
            resultInfo = "Hand cards are not ready yet.";
            return false;
        }

        foreach (var kvp in requiredByKey)
        {
            int available = GetAvailableFodderCount(kvp.Key);
            if (available < kvp.Value.count)
            {
                resultInfo = $"Not enough fresh {kvp.Value.card.cardName} cards in Hand ({available}/{kvp.Value.count}; recalled creatures cannot be used as fodder).";
                return false;
            }
        }

        CurrencyWallet wallet = CurrencyWallet.Instance;
        if (wallet != null && evaluation.CoinsCost > 0 && !wallet.CanAfford(evaluation.CoinsCost))
        {
            resultInfo = $"Not enough Coins! Need {evaluation.CoinsCost} Coins.";
            return false;
        }

        ResourceInventory inventory = ResourceInventory.Instance;
        var materialList = new List<ResourceStack>(evaluation.Materials.Count);
        for (int i = 0; i < evaluation.Materials.Count; i++)
            materialList.Add(evaluation.Materials[i]);

        if (materialList.Count > 0 && (inventory == null || !inventory.HasAll(materialList)))
        {
            resultInfo = "Not enough crafted materials in Warehouse.";
            return false;
        }

        // Atomic consumption: fodder cards -> coins -> materials
        var takenFodders = new List<(string key, CardData card, int count)>();
        foreach (var kvp in requiredByKey)
        {
            if (!HandCards.TakeWithoutSaving(kvp.Key, kvp.Value.count))
            {
                foreach (var rollback in takenFodders)
                    HandCards.AddWithoutSaving(rollback.card, rollback.count);
                resultInfo = $"Failed to consume fodder card {kvp.Value.card.cardName}.";
                return false;
            }
            takenFodders.Add((kvp.Key, kvp.Value.card, kvp.Value.count));
        }

        if (wallet != null && evaluation.CoinsCost > 0 && !wallet.TrySpend(evaluation.CoinsCost, CoinReason.CardPurchase))
        {
            foreach (var rollback in takenFodders)
                HandCards.AddWithoutSaving(rollback.card, rollback.count);
            resultInfo = $"Not enough Coins! Need {evaluation.CoinsCost} Coins.";
            return false;
        }

        if (materialList.Count > 0 && !inventory.TryRemoveAll(materialList))
        {
            foreach (var rollback in takenFodders)
                HandCards.AddWithoutSaving(rollback.card, rollback.count);
            if (wallet != null && evaluation.CoinsCost > 0)
                wallet.Add(evaluation.CoinsCost, CoinReason.CardPurchase);
            resultInfo = "Failed to consume required Warehouse materials.";
            return false;
        }

        EconomySaveSystem.Instance?.SaveNow();

        // Roll enhancement chance [0, 100)
        double roll = rollProvider != null ? rollProvider() : UnityEngine.Random.value;
        roll = Math.Max(0.0, Math.Min(0.9999999, roll));
        double rollPct = roll * 100.0;
        succeeded = evaluation.SuccessChancePct >= 99.999f || rollPct < evaluation.SuccessChancePct;

        // Care ALWAYS resets to 0 after enhancement attempt (success or failure).
        creatureCareProgress[id] = 0;
        OnCareProgressChanged?.Invoke(id, 0);

        if (succeeded)
        {
            if (identity != null)
            {
                identity.TrySetQualityRank(evaluation.TargetRank);
                HabitatRuntimeManager.NotifyWorldChanged();
            }
            WorldSaveSystem.MarkDirty();
            OnRankUpgraded?.Invoke(id, evaluation.TargetRank);

            resultInfo = $"Enhancement SUCCESS! Promoted to Rank {CreatureEnhancementRules.GetRankRoman(evaluation.TargetRank)} ({evaluation.SuccessChancePct:0.#}% chance).";
        }
        else
        {
            WorldSaveSystem.MarkDirty();
            resultInfo = $"Enhancement FAILED ({evaluation.SuccessChancePct:0.#}% chance). Creature & Rank {CreatureEnhancementRules.GetRankRoman(evaluation.CurrentRank)} remain safe; Care reset to 0%.";
        }

        return true;
    }

    /// <summary>
    /// Nâng Rank cho sinh vật (Rank I -> Rank V) khi Care đạt 100% (legacy direct coin upgrade kept for automated checks).
    /// </summary>
    public bool TryRankUp(AnimalIndividual animal, HabitatPlacementIdentity identity, out string resultInfo)
    {
        resultInfo = string.Empty;
        // Đảo đang xem của người khác: không nâng Rank, không trừ Coins
        if (WorldLaunch.IsVisit)
        {
            resultInfo = "Không thể nâng Rank sinh vật trên đảo người khác.";
            return false;
        }

        if (identity == null && animal != null) identity = animal.GetComponentInParent<HabitatPlacementIdentity>();
        string id = KeyOf(animal, identity);
        if (string.IsNullOrEmpty(id))
        {
            resultInfo = "Missing creature identity.";
            return false;
        }

        int currentCare = GetCareProgress(id);
        if (currentCare < 100)
        {
            resultInfo = $"Not enough Care points! Current: {currentCare}/100.";
            return false;
        }

        CreatureQualityRank currentRank = identity != null ? identity.QualityRank : CreatureQualityRank.RankI;
        if (currentRank >= CreatureQualityRank.RankV)
        {
            resultInfo = "Creature has reached maximum Rank (Rank V)!";
            return false;
        }

        CreatureQualityRank nextRank = (CreatureQualityRank)((int)currentRank + 1);
        int upgradeCost = nextRank switch
        {
            CreatureQualityRank.RankII => 15,
            CreatureQualityRank.RankIII => 30,
            CreatureQualityRank.RankIV => 60,
            CreatureQualityRank.RankV => 120,
            _ => 15,
        };

        if (CurrencyWallet.Instance != null && !CurrencyWallet.Instance.CanAfford(upgradeCost))
        {
            resultInfo = $"Not enough Coins to rank up! Need {upgradeCost} Coins.";
            return false;
        }

        if (CurrencyWallet.Instance != null && !CurrencyWallet.Instance.TrySpend(upgradeCost, CoinReason.CardPurchase))
        {
            resultInfo = $"Không đủ Coins để nâng Rank! Cần {upgradeCost} Coins.";
            return false;
        }

        // Cập nhật Rank trên identity
        if (identity != null)
        {
            identity.TrySetQualityRank(nextRank);
            HabitatRuntimeManager.NotifyWorldChanged();
        }

        // Reset thanh Care về 0 để tiếp tục chu kỳ chăm sóc tiếp theo; rank (qualityRank) và care cùng vào bản lưu đảo
        creatureCareProgress[id] = 0;
        WorldSaveSystem.MarkDirty();
        OnCareProgressChanged?.Invoke(id, 0);
        OnRankUpgraded?.Invoke(id, nextRank);

        resultInfo = $"Congratulations! Upgraded to {nextRank} (Greatly boosts production!)";
        return true;
    }
}
