using System;
using System.Collections.Generic;
using UnityEngine;

public enum BuildingUpgradeMethod
{
    ClusterExpansion = 0,
    DirectUpgrade = 1
}

public enum BuildingFunctionKind
{
    None = 0,
    AutoFeeding = 1,
    Breeding = 2
}

/// <summary>
/// Internal 3D layout preset for multi-tile / leveled Building procedural meshes.
/// Visual-only; does not affect gameplay rules or UI display.
/// </summary>
public enum BuildingVisualPreset
{
    Standard = 0,
    Market = 1,
    Production = 2,
    LandmarkCore = 3,
    WatchPost = 4
}

/// <summary>
/// Pure C# rules for the unified Building system (BuildingTypeId + UpgradeMethod + Level).
/// Shared across placement, construction timers, cluster management, aura calculation, Auto-Feed, Breeding, and UI.
/// </summary>
public sealed class BuildingUpgradeRequirement
{
    public readonly int TargetLevel;
    public readonly float DurationSeconds;
    public readonly int Coins;
    public readonly List<ResourceStack> Resources = new List<ResourceStack>();

    public BuildingUpgradeRequirement(int targetLevel, float durationSeconds, int coins, params (string id, int amount)[] costs)
    {
        TargetLevel = targetLevel;
        DurationSeconds = Mathf.Max(0f, durationSeconds);
        Coins = Mathf.Max(0, coins);
        if (costs != null)
        {
            for (int i = 0; i < costs.Length; i++)
            {
                if (!string.IsNullOrEmpty(costs[i].id) && costs[i].amount > 0)
                {
                    Resources.Add(new ResourceStack { resourceId = costs[i].id, amount = costs[i].amount });
                }
            }
        }
    }
}

public static class BuildingRules
{
    public const string GranaryPostTypeId = "granary_post";
    public const string GranaryPostDisplayName = "Granary Post";
    public const int GranaryPostMaxLevel = 5;

    public const string BreedingTowerTypeId = "breeding_tower";
    public const string BreedingTowerDisplayName = "Breeding Tower";
    public const int BreedingTowerMaxLevel = 5;

    private static readonly int[] GranaryAuraByLevel = { 1, 1, 2, 2, 3 };
    private static readonly int[] GranaryFoodSlotsByLevel = { 1, 2, 2, 3, 3 };

    private static readonly int[] BreedingChambersByLevel = { 1, 1, 2, 2, 3 };
    private static readonly float[] BreedingDurationMultiplierByLevel = { 1.00f, 0.90f, 0.85f, 0.78f, 0.70f };
    private static readonly int[] BreedingSpeedBonusPercentByLevel = { 0, 10, 15, 22, 30 };

    public static int GetLevelForClusterSize(int tileCount, int maxLevel)
    {
        int cap = Mathf.Max(1, maxLevel);
        return Mathf.Clamp(Mathf.Max(1, tileCount), 1, cap);
    }

    public static int GetAuraRadius(string buildingTypeId, int level)
    {
        if (string.Equals(buildingTypeId, GranaryPostTypeId, StringComparison.OrdinalIgnoreCase))
        {
            int idx = Mathf.Clamp(level, 1, GranaryAuraByLevel.Length) - 1;
            return GranaryAuraByLevel[idx];
        }
        if (string.Equals(buildingTypeId, BreedingTowerTypeId, StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        // Default fallback for future building types until their own curve is configured
        return Mathf.Clamp(level, 1, 3);
    }

    public static int GetUnlockedFoodSlots(string buildingTypeId, int level)
    {
        if (string.Equals(buildingTypeId, GranaryPostTypeId, StringComparison.OrdinalIgnoreCase))
        {
            int idx = Mathf.Clamp(level, 1, GranaryFoodSlotsByLevel.Length) - 1;
            return GranaryFoodSlotsByLevel[idx];
        }

        return 0;
    }

    public static int GetUnlockedBreedingChambers(int level)
    {
        if (level <= 0) return 0;
        int idx = Mathf.Clamp(level, 1, BreedingChambersByLevel.Length) - 1;
        return BreedingChambersByLevel[idx];
    }

    public static int GetRequiredLevelForBreedingChamber(int chamberIndex)
    {
        switch (chamberIndex)
        {
            case 0: return 1;
            case 1: return 3;
            case 2: return 5;
            default: return 1;
        }
    }

    public static float GetBreedingDurationMultiplier(int level)
    {
        int idx = Mathf.Clamp(level, 1, BreedingDurationMultiplierByLevel.Length) - 1;
        return BreedingDurationMultiplierByLevel[idx];
    }

    public static int GetBreedingSpeedBonusPercent(int level)
    {
        int idx = Mathf.Clamp(level, 1, BreedingSpeedBonusPercentByLevel.Length) - 1;
        return BreedingSpeedBonusPercentByLevel[idx];
    }

    public static BuildingUpgradeRequirement GetConstructionRequirement(string buildingTypeId, int targetLevel, int maxLevel = 5)
    {
        int lv = Mathf.Clamp(targetLevel, 1, Mathf.Max(1, maxLevel));
        if (string.Equals(buildingTypeId, BreedingTowerTypeId, StringComparison.OrdinalIgnoreCase))
        {
            switch (lv)
            {
                case 1:
                    // Mở khóa Creation Lab ở mốc 6 hex + đã biết Crafting & 3 vùng starter
                    return new BuildingUpgradeRequirement(1, 35f, 60,
                        ("resource.leafwood.oak_wood", 8),
                        ("resource.leafwood.raspberries", 4),
                        ("resource.bloomfield.herbal_flower_powder", 4),
                        ("resource.windheath.lichen", 6));
                case 2:
                    return new BuildingUpgradeRequirement(2, 55f, 110,
                        ("resource.leafwood.sticks", 10),
                        ("resource.leafwood.dried_raspberries", 4),
                        ("resource.bloomfield.nectar_essence", 3),
                        ("resource.windheath.rosemary", 6));
                case 3:
                    return new BuildingUpgradeRequirement(3, 80f, 170,
                        ("resource.leafwood.acorns", 8),
                        ("resource.bloomfield.wheat", 6),
                        ("resource.windheath.juniper_berries", 6),
                        ("resource.forest.wild_herbal_syrup", 2));
                case 4:
                    return new BuildingUpgradeRequirement(4, 110f, 240,
                        ("resource.leafwood.acorns", 10),
                        ("resource.bloomfield.lavender_sprigs", 8),
                        ("resource.windheath.flax_stalks", 8),
                        ("resource.food.dried_wild_berries_mix", 3));
                default:
                    return new BuildingUpgradeRequirement(5, 150f, 340,
                        ("resource.leafwood.acorns", 12),
                        ("resource.windheath.mountain_blueberries", 10),
                        ("resource.bloomfield.lavender_sprigs", 10),
                        ("resource.forest.wild_herbal_syrup", 3));
            }
        }

        // Granary Post (Auto Feeding): mở sau khi đủ 3 vùng T1 + đã chế biến thức ăn cơ bản
        switch (lv)
        {
            case 1:
                return new BuildingUpgradeRequirement(1, 30f, 40,
                    ("resource.leafwood.sticks", 6),
                    ("resource.bloomfield.wild_daisies", 6),
                    ("resource.windheath.lichen", 4),
                    ("resource.leafwood.tender_leaves_crispy", 2));
            case 2:
                return new BuildingUpgradeRequirement(2, 45f, 75,
                    ("resource.leafwood.oak_wood", 8),
                    ("resource.bloomfield.dried_dandelion", 4),
                    ("resource.windheath.foxtail_plumes", 6));
            case 3:
                return new BuildingUpgradeRequirement(3, 65f, 120,
                    ("resource.leafwood.raspberries", 6),
                    ("resource.bloomfield.nectar", 6),
                    ("resource.windheath.rosemary", 6));
            case 4:
                return new BuildingUpgradeRequirement(4, 90f, 180,
                    ("resource.leafwood.acorns", 8),
                    ("resource.bloomfield.wheat", 8),
                    ("resource.windheath.juniper_berries", 6),
                    ("resource.bloomfield.herbal_flower_powder", 3));
            default:
                return new BuildingUpgradeRequirement(5, 120f, 260,
                    ("resource.leafwood.acorns", 10),
                    ("resource.bloomfield.lavender_sprigs", 8),
                    ("resource.windheath.flax_stalks", 8),
                    ("resource.forest.wild_herbal_syrup", 2));
        }
    }

    public static bool CanAffordRequirement(BuildingUpgradeRequirement req, int additionalCoins, out string failureReason)
    {
        failureReason = string.Empty;
        if (req == null) return true;

        int totalCoins = Mathf.Max(0, req.Coins) + Mathf.Max(0, additionalCoins);
        if (totalCoins > 0)
        {
            var wallet = CurrencyWallet.Instance;
            if (wallet == null || !wallet.CanAfford(totalCoins))
            {
                int have = wallet != null ? wallet.Balance : 0;
                failureReason = $"Need {totalCoins} Coins (have {have}).";
                return false;
            }
        }

        if (req.Resources.Count > 0)
        {
            var inv = ResourceInventory.Instance;
            if (inv == null || !inv.HasAll(req.Resources))
            {
                for (int i = 0; i < req.Resources.Count; i++)
                {
                    var stack = req.Resources[i];
                    int have = inv != null ? inv.GetAmount(stack.resourceId) : 0;
                    if (have < stack.amount)
                    {
                        var resData = ResourceCatalog.Find(stack.resourceId);
                        string resName = resData != null && !string.IsNullOrEmpty(resData.resourceName) ? resData.resourceName : stack.resourceId;
                        failureReason = $"Need {stack.amount} {resName} (have {have}).";
                        return false;
                    }
                }
                failureReason = "Not enough construction resources.";
                return false;
            }
        }

        return true;
    }

    public static bool TryPayRequirement(BuildingUpgradeRequirement req, int additionalCoins, out string failureReason)
    {
        if (!CanAffordRequirement(req, additionalCoins, out failureReason))
            return false;

        int totalCoins = (req != null ? Mathf.Max(0, req.Coins) : 0) + Mathf.Max(0, additionalCoins);
        if (totalCoins > 0 && !CurrencyWallet.Instance.TrySpend(totalCoins, CoinReason.PlacementFee))
        {
            failureReason = $"Need {totalCoins} Coins.";
            return false;
        }

        if (req != null && req.Resources.Count > 0)
        {
            if (!ResourceInventory.Instance.TryRemoveFromAccount(req.Resources))
            {
                if (totalCoins > 0) CurrencyWallet.Instance.Add(totalCoins, CoinReason.MarketRefund);
                failureReason = "Not enough construction resources.";
                return false;
            }
        }

        return true;
    }

    public static string FormatRequirementSummary(BuildingUpgradeRequirement req)
    {
        if (req == null) return string.Empty;
        var parts = new List<string>();
        if (req.Coins > 0) parts.Add($"{req.Coins} Coins");
        for (int i = 0; i < req.Resources.Count; i++)
        {
            var stack = req.Resources[i];
            var resData = ResourceCatalog.Find(stack.resourceId);
            string resName = resData != null && !string.IsNullOrEmpty(resData.resourceName) ? resData.resourceName : stack.resourceId;
            parts.Add($"{stack.amount} {resName}");
        }
        return string.Join(" · ", parts);
    }

    public static string FormatDurationCompact(double seconds)
    {
        int total = Mathf.Max(0, Mathf.CeilToInt((float)seconds));
        int h = total / 3600;
        int m = (total % 3600) / 60;
        int s = total % 60;
        if (h > 0) return $"{h:D2}h {m:D2}m";
        if (m > 0) return $"{m:D2}m {s:D2}s";
        return $"{s}s";
    }

    public static int GetRequiredLevelForFoodSlot(int slotIndex)
    {
        switch (slotIndex)
        {
            case 0: return 1;
            case 1: return 2;
            case 2: return 4;
            default: return 1;
        }
    }

    /// <summary>
    /// Builds a deterministic cluster key from the building type and the minimum (Q, R) hex in the cluster.
    /// </summary>
    public static string BuildClusterKey(string buildingTypeId, IReadOnlyList<HexCoordinates> hexes)
    {
        string typeKey = string.IsNullOrWhiteSpace(buildingTypeId) ? GranaryPostTypeId : buildingTypeId.Trim().ToLowerInvariant();
        if (hexes == null || hexes.Count == 0) return typeKey + ":0,0";

        HexCoordinates anchor = hexes[0];
        for (int i = 1; i < hexes.Count; i++)
        {
            HexCoordinates h = hexes[i];
            if (h.Q < anchor.Q || (h.Q == anchor.Q && h.R < anchor.R))
            {
                anchor = h;
            }
        }

        return $"{typeKey}:{anchor.Q},{anchor.R}";
    }
}
