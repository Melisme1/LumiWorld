using System;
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
            production.RestoreCreature(new CreatureSaveRecord
            {
                individualId = id,
                qualityRank = record.qualityRank,
                satiety = record.satiety,
                status = record.status,
                foods = record.foods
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
            storedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)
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
