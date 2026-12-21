using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using LumiWorld.Acs;

/// <summary>
/// Đưa một con thú đang ở habitat về bộ bài (Card Desk) và dựng lại đúng cá thể đó khi đặt lá bài xuống lần sau.
///
/// Con thú giữ nguyên placementId. Độ no, ngăn thức ăn, điểm chăm sóc và tên đặt đều lưu theo id này, nên chỉ cần
/// cất chúng cùng rank, sao và trait vào EconomySaveData.storedCreatures (cùng file với bài trên tay), rồi trả lại
/// khi đặt thẻ. Phí đặt thẻ không được hoàn.
/// </summary>
public static class CreatureRecall
{
    /// <summary>Kiểm tra có rút được con thú này lúc này không. reason là câu báo cho người chơi.</summary>
    public static bool CanRecall(string habitatId, string individualId, out string reason)
    {
        return TryFindCreature(habitatId, individualId, out _, out _, out reason);
    }

    /// <summary>
    /// Đưa con thú về bộ bài. Thành công thì lá bài của nó đã nằm trên tay, con thú đã rời đảo và bản lưu được đánh dấu cần ghi.
    /// </summary>
    public static bool TryRecall(string habitatId, string individualId, out CardData card, out string reason)
    {
        card = null;
        if (!TryFindCreature(habitatId, individualId, out PlacedCard placed, out HabitatPlacementIdentity identity, out reason))
            return false;

        card = placed.cardData;
        EconomySaveSystem save = EconomySaveSystem.Instance;
        StoredCreatureRecord record = CaptureIndividual(placed, identity);

        HabitatRuntimeManager.PrepareForWorldChange();
        if (!HandCards.AddWithoutSaving(card, 1))
        {
            HabitatRuntimeManager.NotifyWorldChanged();
            reason = "Your card deck is not ready. Please try again.";
            card = null;
            return false;
        }
        save.StoreCreature(record);

        RemoveFromWorld(placed);

        if (BiomeBuffVisualManager.Instance != null)
            BiomeBuffVisualManager.Instance.RefreshAllBuffs(UnityEngine.Object.FindAnyObjectByType<HexWorldGenerator>());
        if (ScoreCalculator.Instance != null) ScoreCalculator.Instance.RecalculateScore();
        HabitatRuntimeManager.NotifyWorldChanged();
        if (HabitatRuntimeManager.TryGetActive(out var habitats)) habitats.RefreshNow();

        WorldSaveSystem.MarkDirty();
        save.MarkDirty();
        reason = null;
        return true;
    }

    /// <summary>
    /// Sau khi môi trường bị thu nhỏ (ví dụ thẻ Return khôi phục một ô của biome), trả bớt thú về bộ bài
    /// để mỗi biome không chứa quá sức chứa. Chỉ xét thú có ô nhà nằm trong <paramref name="scope"/>
    /// (các ô của biome trước khi thay đổi). Biome không còn thành hình (dưới 3 ô) thì sức chứa là 0.
    /// Thú hạng thấp được trả trước, thú hạng cao được giữ lại. Trả về số thú đã đưa về bộ bài.
    /// </summary>
    public static int ReturnExcessCreatures(ICollection<HexCoordinates> scope)
    {
        if (scope == null || scope.Count == 0 || WorldLaunch.IsVisit) return 0;
        if (!HabitatRuntimeManager.TryGetActive(out var manager)) return 0;
        manager.RefreshNow();
        HexWorldGenerator world = UnityEngine.Object.FindAnyObjectByType<HexWorldGenerator>();
        if (world == null || world.MapTiles == null) return 0;

        // Gom thú theo biome hiện tại; thú không còn biome thành hình thì mỗi con là một nhóm sức chứa 0.
        var groups = new Dictionary<string, List<HabitatPlacementIdentity>>(StringComparer.Ordinal);
        var capacities = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (HabitatPlacementIdentity identity in UnityEngine.Object.FindObjectsByType<HabitatPlacementIdentity>(
                     FindObjectsInactive.Exclude))
        {
            if (identity == null || !scope.Contains(identity.HomeHex)) continue;
            PlacedCard placed = identity.GetComponent<PlacedCard>();
            if (placed == null || placed.cardData == null || placed.cardData.cardType != CardType.Creature) continue;
            // Bỏ qua thú đã được trả về trong cùng frame: Destroy chỉ xoá object vào cuối frame, và ô cũ
            // của nó có thể đã bị thay bằng ô mới (thẻ Return). Thú phải nằm trên đúng ô hiện tại của bản đồ.
            if (!world.MapTiles.TryGetValue(identity.HomeHex, out GameObject homeTile) || homeTile == null ||
                !placed.transform.IsChildOf(homeTile.transform)) continue;

            HabitatState habitat = manager.FindHabitatByHex(identity.HomeHex);
            bool formed = habitat != null && habitat.IsFormedBiome;
            string key = formed ? habitat.habitatId : "homeless:" + identity.PlacementId;
            if (!groups.TryGetValue(key, out var list))
            {
                list = new List<HabitatPlacementIdentity>();
                groups[key] = list;
                capacities[key] = formed ? habitat.CreatureCapacity : 0;
            }
            list.Add(identity);
        }

        var toReturn = new List<string>();
        foreach (var pair in groups)
        {
            int excess = pair.Value.Count - Mathf.Max(0, capacities[pair.Key]);
            if (excess <= 0) continue;
            pair.Value.Sort((a, b) =>
            {
                int order = ((int)a.QualityRank).CompareTo((int)b.QualityRank);
                return order != 0 ? order : string.CompareOrdinal(a.PlacementId, b.PlacementId);
            });
            for (int i = 0; i < excess; i++) toReturn.Add(pair.Value[i].PlacementId);
        }

        int returned = 0;
        foreach (string id in toReturn)
        {
            if (TryRecall(null, id, out _, out string reason)) returned++;
            else Debug.LogWarning($"[LumiWorld Habitat] Không trả được thú {id} về bộ bài khi biome bị thu nhỏ: {reason}");
        }
        return returned;
    }

    /// <summary>
    /// Gọi ngay sau khi đặt một lá thú xuống và đã gắn HabitatPlacementIdentity, trước khi habitat làm mới.
    /// Nếu lá này có con thú đã cất thì dựng lại đúng cá thể đó. Trả về true khi đã dựng lại.
    /// </summary>
    public static bool ApplyStoredIndividual(PlacedCard placed, GameObject tile)
    {
        if (placed == null || placed.cardData == null || placed.cardData.cardType != CardType.Creature) return false;
        if (WorldLaunch.IsVisit) return false;
        EconomySaveSystem save = EconomySaveSystem.Instance;
        if (save == null) return false;

        string key = CardDeskController.GetCardKey(placed.cardData);
        if (!save.TryTakeStoredCreature(key, out StoredCreatureRecord record)) return false;

        // Id đã có con khác dùng (bản lưu bị chép tay...) thì giữ id mới để hai con không chung trạng thái
        string placementId = record.placementId;
        if (IsPlacementIdInUse(placementId, placed)) placementId = null;

        CardData card = placed.cardData;
        AnimalIndividual animal = placed.GetComponent<AnimalIndividual>();
        if (animal != null && card.animalSpeciesData != null)
        {
            AnimalTrait? trait = record.animalStar > 0 && Enum.IsDefined(typeof(AnimalTrait), record.animalTrait)
                ? (AnimalTrait?)record.animalTrait : null;
            animal.RestoreSavedState(card.animalSpeciesData, tile, record.animalId, record.animalName, record.animalStar, trait);
        }

        HabitatPlacementIdentity identity = HabitatPlacementIdentity.BindPlacedCard(placed);
        identity.Restore(placementId, (CreatureQualityRank)record.qualityRank, placed);
        string id = identity.PlacementId;

        ResourceProductionRuntime production = ResourceProductionRuntime.Instance;
        if (production != null)
        {
            int restoredIllnessStatus = record.illnessStatus;
            int restoredIllnessKind = record.illnessKind;
            int restoredIllnessSeverity = record.illnessSeverity;
            double restoredRecoveryRem = record.illnessRecoveryRemaining;
            double restoredImmunityRem = record.illnessImmunityRemaining;
            double restoredContagionRem = record.illnessContagionRemaining;

            // Already-paid Recovering timers continue while the card is held; Ill NEVER auto-cures in hand.
            if (DateTime.TryParse(record.storedAtUtc, CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime storedUtc))
            {
                double elapsedInDeck = Math.Max(0d, (DateTime.UtcNow - storedUtc).TotalSeconds);
                if (elapsedInDeck > 0d)
                {
                    if (restoredIllnessStatus == (int)CreatureIllnessStatus.Recovering)
                    {
                        if (elapsedInDeck >= restoredRecoveryRem)
                        {
                            double postCureImmunity = production.IllnessSettings != null
                                ? Math.Max(0d, production.IllnessSettings.postCureImmunitySeconds)
                                : 240d;
                            double excess = elapsedInDeck - Math.Max(0d, restoredRecoveryRem);
                            restoredIllnessStatus = (int)CreatureIllnessStatus.Healthy;
                            restoredIllnessKind = (int)CreatureIllnessKind.None;
                            restoredIllnessSeverity = (int)CreatureIllnessSeverity.Normal;
                            restoredRecoveryRem = 0d;
                            restoredImmunityRem = Math.Max(0d, postCureImmunity - excess);
                            restoredContagionRem = 0d;
                        }
                        else
                        {
                            restoredRecoveryRem -= elapsedInDeck;
                        }
                    }
                    else if (restoredIllnessStatus == (int)CreatureIllnessStatus.Healthy && restoredImmunityRem > 0d)
                    {
                        restoredImmunityRem = Math.Max(0d, restoredImmunityRem - elapsedInDeck);
                    }
                }
            }

            production.RestoreCreature(new CreatureSaveRecord
            {
                individualId = id,
                qualityRank = record.qualityRank,
                satiety = record.satiety,
                status = record.status,
                foods = record.foods,
                illnessStatus = restoredIllnessStatus,
                illnessKind = restoredIllnessKind,
                illnessSeverity = restoredIllnessSeverity,
                illnessRecoveryRemaining = restoredRecoveryRem,
                illnessImmunityRemaining = restoredImmunityRem,
                illnessContagionRemaining = restoredContagionRem
            });
        }
        if (CreatureCareManager.HasInstance)
            CreatureCareManager.Instance.RestoreCreature(id, record.careProgress, record.customName);

        WorldSaveSystem.MarkDirty();
        save.MarkDirty();
        return true;
    }

    private static bool TryFindCreature(string habitatId, string individualId, out PlacedCard placed,
        out HabitatPlacementIdentity identity, out string reason)
    {
        placed = null;
        identity = null;

        if (WorldLaunch.IsVisit)
        {
            reason = "You can't return creatures while visiting another island.";
            return false;
        }
        if (WorldSaveSystem.Instance != null && WorldSaveSystem.Instance.SavesBlocked)
        {
            reason = "Saving is paused on this island, so creatures can't be returned right now.";
            return false;
        }
        if (EconomySaveSystem.Instance == null || CardDeskController.Instance == null || !CardDeskController.Instance.HandReady)
        {
            reason = "Your card deck is not ready. Please try again.";
            return false;
        }
        if (!string.IsNullOrEmpty(habitatId) && WildPackIncidentManager.Instance != null &&
            WildPackIncidentManager.Instance.IsHabitatDisrupted(habitatId))
        {
            reason = "Calm the Alpha creature before moving residents out of this biome.";
            return false;
        }

        if (!string.IsNullOrEmpty(individualId))
        {
            foreach (HabitatPlacementIdentity candidate in UnityEngine.Object.FindObjectsByType<HabitatPlacementIdentity>(
                         FindObjectsInactive.Exclude))
            {
                if (candidate == null || candidate.PlacementId != individualId) continue;
                PlacedCard card = candidate.GetComponent<PlacedCard>();
                if (card == null || card.cardData == null || card.cardData.cardType != CardType.Creature) continue;
                placed = card;
                identity = candidate;
                break;
            }
        }
        if (placed == null)
        {
            reason = "This creature is no longer on the island.";
            return false;
        }

        reason = null;
        return true;
    }

    private static StoredCreatureRecord CaptureIndividual(PlacedCard placed, HabitatPlacementIdentity identity)
    {
        string id = identity.PlacementId;
        CreatureQualityRank rank = identity.QualityRank;
        AnimalIndividual animal = placed.GetComponent<AnimalIndividual>();
        ResourceProductionRuntime production = ResourceProductionRuntime.Instance;
        CreatureSaveRecord care = production != null ? production.CaptureCreature(id, rank) : null;
        CreatureCareManager careManager = CreatureCareManager.HasInstance ? CreatureCareManager.Instance : null;

        var record = new StoredCreatureRecord
        {
            cardId = CardDeskController.GetCardKey(placed.cardData),
            placementId = id,
            qualityRank = (int)rank,
            animalId = animal != null ? animal.UniqueID : null,
            animalName = animal != null ? animal.IndividualName : null,
            animalStar = animal != null ? animal.StarLevel : 0,
            animalTrait = animal != null ? (int)animal.Trait : 0,
            satiety = care != null ? care.satiety : 100,
            status = care != null ? care.status : 0,
            careProgress = careManager != null ? careManager.GetCareProgress(id) : 0,
            customName = careManager != null ? careManager.GetCustomName(id) : null,
            storedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
            illnessStatus = care != null ? care.illnessStatus : 0,
            illnessKind = care != null ? care.illnessKind : 0,
            illnessSeverity = care != null ? care.illnessSeverity : 0,
            illnessRecoveryRemaining = care != null ? care.illnessRecoveryRemaining : 0d,
            illnessImmunityRemaining = care != null ? care.illnessImmunityRemaining : 0d,
            illnessContagionRemaining = care != null ? care.illnessContagionRemaining : 0d
        };
        if (care != null && care.foods != null) record.foods.AddRange(care.foods);
        return record;
    }

    private static void RemoveFromWorld(PlacedCard placed)
    {
        Transform tile = placed.transform.parent;
        CardData card = placed.cardData;

        WorldSaveSystem.ForgetPlacement(placed);

        // HabitatRuntimeManager đếm cả object đã tắt dưới ô, Destroy thì đến cuối frame mới xóa:
        // tách khỏi ô và tắt trước để lần làm mới ngay sau đây không còn thấy con thú.
        placed.transform.SetParent(null, true);
        placed.gameObject.SetActive(false);
        UnityEngine.Object.Destroy(placed.gameObject);

        if (tile == null || card == null || !card.occupiesTile) return;
        HexTileInfo info = tile.GetComponent<HexTileInfo>();
        if (info == null) return;
        bool stillOccupied = false;
        foreach (PlacedCard other in tile.GetComponentsInChildren<PlacedCard>(true))
            if (other != null && other.cardData != null && other.cardData.occupiesTile) { stillOccupied = true; break; }
        info.isOccupied = stillOccupied;
    }

    private static bool IsPlacementIdInUse(string placementId, PlacedCard except)
    {
        if (string.IsNullOrEmpty(placementId)) return false;
        foreach (HabitatPlacementIdentity identity in UnityEngine.Object.FindObjectsByType<HabitatPlacementIdentity>(
                     FindObjectsInactive.Include))
        {
            if (identity == null || identity.PlacementId != placementId) continue;
            if (except != null && identity.gameObject == except.gameObject) continue;
            return true;
        }
        return false;
    }
}
