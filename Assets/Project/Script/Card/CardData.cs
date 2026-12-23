using System.Collections.Generic;
using UnityEngine;

public enum CardType
{
    Creature,
    Terrain,
    Building,
    Special
}

public enum CardRarity
{
    Common = 0,
    Epic = 1,
    Legend = 2
}

[CreateAssetMenu(
    fileName = "NewCard",
    menuName = "Card/Card Data"
)]
public class CardData : ScriptableObject
{
    [Header("Basic Information")]
    public string cardID;
    public string cardName;
    public Sprite cardImage;

    /// <summary>Canonical identifier used across hand, catalog, and collection persistence.</summary>
    public string EffectiveCardId => !string.IsNullOrEmpty(cardID) ? cardID : name;

    [Header("Type")]
    public CardType cardType;
    public CardRarity rarity = CardRarity.Common;

    [Header("Island deck")]
    public string islandId = "starter";
    [Tooltip("When enabled, this card is shared across every unlocked island with allowsRain = true instead of being locked to one islandId.")]
    public bool sharedAcrossRainIslands = false;
    [Tooltip("When enabled, this card belongs to every unlocked island regardless of islandId.")]
    public bool sharedAcrossUnlockedIslands = false;
    [Tooltip("When enabled (for Building cards), at most 1 instance can exist on each island.")]
    public bool onePerIsland = false;
    public bool reusable;
    [Range(-1, 1)] public int elevationChange;
    public bool isTriangleRain = false;
    public bool isTerraformTool = false;
    [Tooltip("Using this card restores the target hex to its original terrain and returns cards that occupy the hex.")]
    public bool isRestoreCard;

    [Header("Dual-Phase Nature Variant (Solumbra)")]
    [Tooltip("Opposite-phase placement CardData (e.g. EdenDay -> EdenNight). Shared hand/shop inventory lives on the primary card while the bottom-left flip button toggles which phase variant is previewed and placed.")]
    public CardData alternatePhaseCard;
    [Tooltip("Back-link from an alternate-phase card (e.g. EdenNight) to its shared inventory card (EdenDay) so Restore returns +1 to the shared stack.")]
    public CardData primaryPhaseCard;

    public bool HasAlternatePhaseCard => alternatePhaseCard != null;

    /// <summary>Returns the canonical shared inventory CardData (maps alternate-phase cards like EdenNight back to EdenDay).</summary>
    public CardData GetInventoryCard() => primaryPhaseCard != null ? primaryPhaseCard : this;

    [Header("Score")]
    public int baseScore = 1;

    [Tooltip("Nếu tích chọn: lá bài này LUÔN chỉ cộng baseScore, không bao giờ được nhân hệ số nhóm (dùng cho card Special như Rain với baseScore = 1).")]
    public bool alwaysBaseScore = false;

    [Header("Economy (Lumi Coin)")]
    [Tooltip("Giá mua lá bài này trong Shop (Coins). 0 = chưa đặt giá.")]
    [Min(0)]
    public int shopPrice = 0;

    [Tooltip("Giá mua lá bài này bằng Gem trong Shop. 0 = tự tính theo tỷ giá Coins (mặc định 6 Coins = 1 Gem).")]
    [Min(0)]
    public int shopGemPrice = 0;

    [Tooltip("Giá mua lá bài này trong Shop chỉ bằng Gem. > 0 thì bán bằng Gem thay vì Coins.")]
    [Min(0)]
    public int gemPrice = 0;

    [Tooltip("Mở mua sẵn trong Shop cho sinh vật mà không cần sở hữu trước (Phương án 3: 3 loài biome đầu của Starter).")]
    public bool unlockInShopByDefault = false;

    [Tooltip("Đánh dấu thẻ Xúc Tác Lai Tạo (không đặt lên bản đồ, chỉ dùng trong Creation Lab).")]
    public bool isBreedingCatalyst = false;

    [Tooltip("Phí trả mỗi lần đặt lá bài này lên bản đồ (Coins). Chỉ trừ khi đặt thành công. 0 = miễn phí.")]
    [Min(0)]
    public int placementFee = 0;

    public bool IsGemShopCard => gemPrice > 0;

    public bool IsBreedingCatalyst()
    {
        if (isBreedingCatalyst) return true;
        return string.Equals(cardID, "catalyst_silver", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(cardID, "catalyst_gold", System.StringComparison.OrdinalIgnoreCase);
    }

    [Header("Placement")]
    [Tooltip("Prefab to instantiate on the hex tile when played")]
    public GameObject prefabToPlace;

    [Header("Card Use Effect")]
    [Tooltip("Optional one-shot effect spawned in world space when this card is used successfully.")]
    public GameObject useEffectPrefab;

    [Tooltip("World-space offset from the card's target tile for the use effect.")]
    public Vector3 useEffectOffset = new Vector3(0f, 0.1f, 0f);

    [Tooltip("Scale multiplier applied to the one-shot use effect prefab.")]
    [Min(0.01f)]
    public float useEffectScale = 1f;

    [Tooltip("Local offset relative to tile surface")]
    public Vector3 placementOffset = Vector3.zero;

    [Tooltip("Nếu tích chọn: khi đặt bài, khối lục giác tại ô đó được BIẾN ĐỔI thành Prefab To Place (thay vì đặt lên trên). Dùng cho card Special như Rain.")]
    public bool replacesTile = false;

    [Tooltip("Nếu tích chọn, các prop/vật phẩm đã đặt trên khối gốc sẽ bị xóa khi biến đổi (thường đúng cho Rain). Nếu bỏ trống, prop được giữ lại và chuyển sang khối mới.")]
    public bool clearPropsOnTransform = true;

    [Tooltip("Nếu tích chọn (mặc định), đặt lá bài này sẽ CHIẾM ô: các card khác không đặt lên được nữa. Bỏ tích với card biến đổi địa hình như Rain để khối sau biến đổi vẫn trống, cho phép đặt card khác (ví dụ Forest) lên.")]
    public bool occupiesTile = true;

    [Header("River / Stream Integration")]
    [Tooltip("Nếu tích chọn: đây là lá bài Sông Suối (tạo rãnh suối uốn lượn nối các ô và bến nước cho thú)")]
    public bool isRiverCard = false;

    [Header("Settlement / Building Integration")]
    [Tooltip("Nếu tích chọn: đây là lá bài Building (đặt trên đất Lush chưa có Biome, sinh cảnh quan bản địa).")]
    public bool isSettlementCard = false;

    [Tooltip("Mã định danh loại Building (ví dụ: granary_post). Chỉ các ô cùng BuildingTypeId và dùng ClusterExpansion mới gộp cụm.")]
    public string buildingTypeId = "";

    [Tooltip("Tên hiển thị của loại Building trong UI/Tooltip.")]
    public string buildingDisplayName = "";

    [Tooltip("Phương thức nâng cấp: ClusterExpansion (đặt thêm thẻ cùng loại kế bên) hoặc DirectUpgrade (nâng cấp trực tiếp trong UI).")]
    public BuildingUpgradeMethod buildingUpgradeMethod = BuildingUpgradeMethod.ClusterExpansion;

    [Tooltip("Chức năng chính của loại Building.")]
    public BuildingFunctionKind buildingFunctionKind = BuildingFunctionKind.AutoFeeding;

    [Min(1)]
    [Tooltip("Cấp tối đa của loại Building này (mặc định 5 cho Granary Post).")]
    public int buildingMaxLevel = BuildingRules.GranaryPostMaxLevel;

    [Header("Animal Integration (For Creature Cards)")]
    [Tooltip("Dữ liệu thông số loài động vật nếu lá bài này là Creature (để sinh ra cá thể 1★-5★ với Trait riêng)")]
    public AnimalSpeciesData animalSpeciesData;

    [Header("Resource Production (For Terrain / Land)")]
    [Tooltip("Tài nguyên đặc trưng mà vùng đất này sản sinh khi có động vật sinh sống (ví dụ: Leafwood sản xuất Gỗ)")]
    public ResourceData producedResource;

    [Tooltip("Sản lượng tài nguyên thưởng thêm từ vùng đất này (mặc định = 0)")]
    public int landResourceBonus = 0;

    [Tooltip("Thời gian chu kỳ sản xuất của một mẻ thu hoạch trên vùng đất này (giây). Mặc định: 30s")]
    public float biomeCycleDuration = 30f;

    [Header("Biome Cluster Rules (Quy mô cụm Biome)")]
    [Tooltip("Ghi đè số ô tối đa cho cụm Biome của thẻ này (0 = dùng giới hạn chung trong Inspector [mặc định 6 ô], >0 = số ô riêng cho lá bài này).")]
    public int maxBiomeTilesOverride = 0;

    [Header("Tile Transformation Mapping (For Special Cards / Rain)")]
    [Tooltip("Danh sách các cặp biến đổi từ đất khô (Arid) sang đất tươi tốt (Lush) khi lá bài này được sử dụng")]
    public List<TileTransformPair> transformRules = new List<TileTransformPair>();

    [Header("Habitat Procedural Props (Preserve Style)")]
    [Tooltip("Tỉ lệ giới hạn vùng sinh bên trong ô lục giác: 0.85-0.88 cho rừng cây; 0.94-0.95 cho hoa cỏ phủ kín mặt phẳng mà không bị tràn vát mép; 1.0 là tràn ra tận mép ngoài cùng")]
    [Range(0.5f, 1.0f)]
    public float habitatSpawnMargin = 0.85f;

    [Tooltip("Danh sách các nhóm prop sẽ rải ngẫu nhiên khi đặt bài. Nếu danh sách này có dữ liệu, game sẽ tự động rải props thay vì chỉ đặt 1 prefabToPlace duy nhất.")]
    public List<HabitatPropRule> habitatProps = new List<HabitatPropRule>();

    [Header("Ground Cover / Cỏ phủ nền (FilledGround)")]
    [Tooltip("Prefab cỏ phủ nền: kéo prefab nào vào đây thì spawn đúng prefab đó (random trong danh sách), độc lập với Habitat Props. Để trống = không phủ cỏ cho lá bài này.")]
    public List<GameObject> groundCoverPrefabs = new List<GameObject>();

    [Tooltip("Số lượng cỏ phủ nền trên mỗi ô hex (random trong khoảng Min–Max).")]
    public Vector2Int groundCoverCountRange = new Vector2Int(80, 120);

    [Tooltip("Hệ số scale mỗi cây cỏ (nhân với scale gốc của prefab, random trong khoảng Min–Max).")]
    public Vector2 groundCoverScaleRange = new Vector2(0.9f, 1.3f);


    /// <summary>
    /// Kiểm tra lá bài này có phải thẻ Sông Suối hay không
    /// </summary>
    public bool IsRiverCard()
    {
        return isRiverCard || cardID == "River" || string.Equals(cardName, "River", System.StringComparison.OrdinalIgnoreCase);
    }

    public bool IsRestoreCard() => isRestoreCard;

    public bool TryGetOriginalTilePrefab(GameObject currentTile, out GameObject originalPrefab)
    {
        originalPrefab = null;
        HexTileInfo info = currentTile != null ? currentTile.GetComponent<HexTileInfo>() : null;
        if (info == null || transformRules == null || transformRules.Count == 0) return false;
        foreach (var rule in transformRules)
        {
            if (rule == null || rule.aridTilePrefab == null || rule.lushTilePrefab == null) continue;
            if (info.sourcePrefab != rule.lushTilePrefab) continue;
            originalPrefab = rule.aridTilePrefab;
            return true;
        }
        return false;
    }

    public bool IsTerraformTool()
    {
        return isTerraformTool || elevationChange != 0;
    }

    public bool IsWindSweep() => cardID == "WindSweep";

    public bool IsThermalWarmth() =>
        string.Equals(cardID, "ThermalWarmth", System.StringComparison.OrdinalIgnoreCase);

    public bool IsRainbowSunbreak() =>
        string.Equals(cardID, "RainbowSunbreak", System.StringComparison.OrdinalIgnoreCase);

    public bool IsDivineRevival() =>
        string.Equals(cardID, "DivineRevival", System.StringComparison.OrdinalIgnoreCase);

    public bool IsSolumbraShift() =>
        string.Equals(cardID, "SolumbraShift", System.StringComparison.OrdinalIgnoreCase);

    public bool IsPouringRainCard()
    {
        return isTriangleRain
            || string.Equals(cardID, "Rain.Wet.Pouring", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(cardName, "Pouring Rain", System.StringComparison.OrdinalIgnoreCase);
    }

    public bool IsRainCard()
    {
        return isTriangleRain
            || string.Equals(cardID, "Rain", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(cardID, "Rain.Wet", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(cardID, "Rain.Wet.Pouring", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(cardName, "Rain", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(cardName, "Pouring Rain", System.StringComparison.OrdinalIgnoreCase);
    }

    public bool IsSharedRainCard()
    {
        return sharedAcrossRainIslands ||
            (string.Equals(cardID, "Rain", System.StringComparison.OrdinalIgnoreCase) && !isTriangleRain);
    }
    /// <summary>
    /// Kiểm tra lá bài này có phải thẻ Building dùng hệ thống đất quy hoạch + aura hay không
    /// </summary>
    public bool IsSettlementCard()
    {
        return isSettlementCard || cardID == "Medieval_Village" ||
               (cardType == CardType.Building && (prefabToPlace == null || string.Equals(cardName, "Village", System.StringComparison.OrdinalIgnoreCase)));
    }

    public string GetBuildingTypeId()
    {
        if (!string.IsNullOrWhiteSpace(buildingTypeId)) return buildingTypeId.Trim();
        if (IsSettlementCard() && (string.Equals(cardID, "Medieval_Village", System.StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(cardID)))
            return BuildingRules.GranaryPostTypeId;
        return !string.IsNullOrWhiteSpace(cardID) ? cardID.Trim() : BuildingRules.GranaryPostTypeId;
    }

    public string GetBuildingDisplayName()
    {
        if (!string.IsNullOrWhiteSpace(buildingDisplayName)) return buildingDisplayName.Trim();
        string typeId = GetBuildingTypeId();
        if (string.Equals(typeId, BuildingRules.GranaryPostTypeId, System.StringComparison.OrdinalIgnoreCase))
            return BuildingRules.GranaryPostDisplayName;
        if (string.Equals(typeId, BuildingRules.BreedingTowerTypeId, System.StringComparison.OrdinalIgnoreCase))
            return BuildingRules.BreedingTowerDisplayName;
        return !string.IsNullOrWhiteSpace(cardName) ? cardName : typeId;
    }

    public BuildingUpgradeMethod GetBuildingUpgradeMethod() => buildingUpgradeMethod;

    public BuildingFunctionKind GetBuildingFunctionKind()
    {
        string typeId = GetBuildingTypeId();
        if (string.Equals(typeId, BuildingRules.GranaryPostTypeId, System.StringComparison.OrdinalIgnoreCase))
            return BuildingFunctionKind.AutoFeeding;
        if (string.Equals(typeId, BuildingRules.BreedingTowerTypeId, System.StringComparison.OrdinalIgnoreCase))
            return BuildingFunctionKind.Breeding;
        return buildingFunctionKind;
    }

    public bool IsBreedingTowerCard()
    {
        return IsSettlementCard() && GetBuildingFunctionKind() == BuildingFunctionKind.Breeding;
    }

    public int GetBuildingMaxLevel()
    {
        if (buildingMaxLevel >= 1) return buildingMaxLevel;
        string typeId = GetBuildingTypeId();
        if (string.Equals(typeId, BuildingRules.GranaryPostTypeId, System.StringComparison.OrdinalIgnoreCase))
            return BuildingRules.GranaryPostMaxLevel;
        if (string.Equals(typeId, BuildingRules.BreedingTowerTypeId, System.StringComparison.OrdinalIgnoreCase))
            return BuildingRules.BreedingTowerMaxLevel;
        return 1;
    }

    /// <summary>
    /// Kiểm tra lá bài này có phải dạng biến đổi khối lục giác hay không (card Special như Rain).
    /// Cần bật replacesTile VÀ (có transformRules HOẶC có prefabToPlace làm khối đích).
    /// </summary>
    public bool IsTileTransformCard()
    {
        return replacesTile && ((transformRules != null && transformRules.Count > 0) || prefabToPlace != null);
    }

    /// <summary>
    /// Lấy tile tươi tốt (Lush) tương ứng với tile khô (Arid) hiện tại
    /// </summary>
    public GameObject GetTransformedPrefab(GameObject currentTileObj)
    {
        if (currentTileObj == null) return prefabToPlace;

        HexTileInfo tileInfo = currentTileObj.GetComponent<HexTileInfo>();
        GameObject sourcePrefab = tileInfo != null ? tileInfo.sourcePrefab : null;
        string cleanTileName = currentTileObj.name.Replace("(Clone)", "").Trim();

        if (transformRules != null && transformRules.Count > 0)
        {
            foreach (var rule in transformRules)
            {
                if (rule == null || rule.aridTilePrefab == null || rule.lushTilePrefab == null) continue;

                // 1. So khớp trực tiếp sourcePrefab
                if (sourcePrefab != null && sourcePrefab == rule.aridTilePrefab)
                {
                    return rule.lushTilePrefab;
                }

                // 2. So khớp theo tên sourcePrefab
                string cleanAridName = rule.aridTilePrefab.name.Replace("(Clone)", "").Trim();
                if (sourcePrefab != null)
                {
                    string cleanSourcePrefabName = sourcePrefab.name.Replace("(Clone)", "").Trim();
                    if (string.Equals(cleanSourcePrefabName, cleanAridName, System.StringComparison.OrdinalIgnoreCase))
                    {
                        return rule.lushTilePrefab;
                    }
                }

                // 3. So khớp theo tên GameObject tile trong map (ví dụ: Hex_0_0_[Tile_Bloomfield_Arid]_Type0)
                if (cleanTileName.IndexOf($"[{cleanAridName}]", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cleanTileName.IndexOf(cleanAridName, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return rule.lushTilePrefab;
                }
            }
        }

        if (IsRainCard() &&
            LumiWorld.Acs.Islands.IslandRuntimeManager.Instance != null &&
            LumiWorld.Acs.Islands.IslandRuntimeManager.Instance.Catalog != null)
        {
            GameObject catalogLush = LumiWorld.Acs.Islands.IslandRuntimeManager.Instance.Catalog.TryResolveRainLushTile(currentTileObj);
            if (catalogLush != null) return catalogLush;
        }

        return prefabToPlace;
    }

    /// <summary>
    /// Kiểm tra xem một tile có phải là tile khô nguồn hợp lệ trong transformRules không
    /// </summary>
    public bool IsTransformSourceTile(GameObject tileObj)
    {
        if (tileObj == null) return false;

        HexTileInfo tileInfo = tileObj.GetComponent<HexTileInfo>();
        GameObject sourcePrefab = tileInfo != null ? tileInfo.sourcePrefab : null;
        string cleanTileName = tileObj.name.Replace("(Clone)", "").Trim();

        if (transformRules != null && transformRules.Count > 0)
        {
            foreach (var rule in transformRules)
            {
                if (rule == null || rule.aridTilePrefab == null) continue;

                if (sourcePrefab != null && sourcePrefab == rule.aridTilePrefab) return true;

                string cleanAridName = rule.aridTilePrefab.name.Replace("(Clone)", "").Trim();
                if (sourcePrefab != null)
                {
                    string cleanSourcePrefabName = sourcePrefab.name.Replace("(Clone)", "").Trim();
                    if (string.Equals(cleanSourcePrefabName, cleanAridName, System.StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }

                if (cleanTileName.IndexOf($"[{cleanAridName}]", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cleanTileName.IndexOf(cleanAridName, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
        }

        if (IsRainCard() &&
            LumiWorld.Acs.Islands.IslandRuntimeManager.Instance != null &&
            LumiWorld.Acs.Islands.IslandRuntimeManager.Instance.Catalog != null)
        {
            return LumiWorld.Acs.Islands.IslandRuntimeManager.Instance.Catalog.IsRainTransformableDryTile(tileObj);
        }

        return false;
    }


    /// <summary>
    /// Kiểm tra xem lá bài này có cấu hình rải props hệ sinh thái hay không
    /// </summary>
    public bool HasHabitatProps()
    {
        if (habitatProps == null || habitatProps.Count == 0) return false;
        foreach (var rule in habitatProps)
        {
            if (rule != null && rule.prefabs != null && rule.prefabs.Count > 0 && rule.countRange.y > 0)
                return true;
        }
        return false;
    }

[System.Serializable]
public class TileTransformPair
{
    [Tooltip("Khối lục giác khô trước khi tưới (Arid tile)")]
    public GameObject aridTilePrefab;

    [Tooltip("Khối lục giác tươi tốt sau khi tưới (Lush tile)")]
    public GameObject lushTilePrefab;
}

[System.Serializable]
public class HabitatPropRule
{
    public string groupName = "Trees";

    [Tooltip("Danh sách các model prefab biến thể để bốc ngẫu nhiên (Ví dụ: Tree_1, Tree_2, Tree_3...)")]
    public List<GameObject> prefabs = new List<GameObject>();

    [Tooltip("TÍCH CHỌN: Sinh thành CỤM/BẦY (countRange = Số Cụm trên ô hex).\nBỎ CHỌN: Rải ĐƠN LẺ cách đều (countRange = Số Cây đơn lẻ).")]
    public bool clusterAsPatch = false;

    [Tooltip("Số lượng xuất hiện trên ô hex (Min - Max):\n• Nếu KHÔNG tích cụm: Số lượng cây đơn lẻ.\n• Nếu CÓ tích cụm: Số lượng CỤM/BẦY trên ô hex.")]
    public Vector2Int countRange = new Vector2Int(1, 2);

    [Tooltip("Số lượng cây/bụi tụ lại bên trong MỖI CỤM (Min - Max). Chỉ có tác dụng khi tích chọn clusterAsPatch.")]
    public Vector2Int propsPerClusterRange = new Vector2Int(2, 3);

    [Tooltip("Bán kính cụm (mét): Bán kính quây tụ của các cây trong cụm. Càng nhỏ thì các cây trong cụm càng ôm sát nhau.")]
    [Range(0.12f, 0.45f)]
    public float clusterRadius = 0.25f;

    [Tooltip("Khoảng cách tối thiểu giữa các prop (hoặc giữa các cụm) để chống đè lấn / dính chùm")]
    public float minDistance = 0.35f;

    [Tooltip("Độ to nhỏ ngẫu nhiên (Min - Max scale)")]
    public Vector2 scaleRange = new Vector2(0.85f, 1.2f);

    [Tooltip("Góc nghiêng ngẫu nhiên nhẹ (độ) để cây cối trông tự nhiên")]
    public float maxTiltAngle = 2.5f;

    [Tooltip("Độ cắm sâu thêm xuống đất (mét). Mặc định = 0 (Hệ thống tự động: hoa dạng bó cắm sâu 0.30m để giấu chân cành và hạ độ cao ngang thảm cỏ).")]
    public float customGroundEmbed = 0f;

    [Tooltip("Nếu tích chọn, prop sẽ luôn được đặt ở tâm ô (0,0) kèm xoay ngẫu nhiên.")]
    public bool placeAtCenter = false;
}

    [Header("Placement Rules")]
    [Tooltip("Danh sách các Prefab khối lục giác hợp lệ mà lá bài này có thể đặt lên. Để trống = Cho phép đặt lên mọi ô.")]
    public List<GameObject> allowedTilePrefabs = new List<GameObject>();

    /// <summary>
    /// Kiểm tra xem khối lục giác này có hợp lệ với quy tắc đặt của lá bài không.
    /// CHỈ cho phép đặt lên đúng những hex prefab mà bạn kéo vào trong Inspector (allowedTilePrefabs / transformRules).
    /// </summary>
    public bool IsTileAllowed(GameObject tileObj, HexWorldGenerator worldGen = null)
    {
        if (tileObj == null) return false;

        // TRƯỜNG HỢP 1: THẺ BIẾN ĐỔI ĐỊA HÌNH (như Rain)
        // Bắt buộc ô này phải là ô khô nguồn hợp lệ (Arid) mà bạn đã kéo vào transformRules hoặc allowedTilePrefabs
        if (IsTileTransformCard())
        {
            if (IsSharedRainCard())
            {
                return IsTransformSourceTile(tileObj);
            }

            bool hasTransformRules = transformRules != null && transformRules.Count > 0;
            bool hasAllowedPrefabs = allowedTilePrefabs != null && allowedTilePrefabs.Count > 0;

            if (hasTransformRules && !IsTransformSourceTile(tileObj))
            {
                return false;
            }

            if (hasAllowedPrefabs && !MatchesAnyAllowedPrefab(tileObj))
            {
                return false;
            }

            return hasTransformRules || hasAllowedPrefabs;
        }

        // TRƯỜNG HỢP 2: THẺ THƯỜNG (Forest, Mountain, Bloomfield, Props...)
        // Nếu không kéo prefab nào vào allowedTilePrefabs -> Cho phép đặt lên mọi ô
        if (allowedTilePrefabs == null || allowedTilePrefabs.Count == 0)
        {
            return true;
        }

        // Nếu có kéo prefab vào -> CHỈ cho phép đặt lên đúng các hex khớp với prefab đã kéo vào
        return MatchesAnyAllowedPrefab(tileObj);
    }

    /// <summary>
    /// Kiểm tra xem GameObject ô lục giác có khớp với bất kỳ prefab nào trong allowedTilePrefabs không
    /// (So khớp trực tiếp Prefab gốc hoặc tên Prefab, không phụ thuộc vào thứ tự tầng)
    /// </summary>
    public bool MatchesAnyAllowedPrefab(GameObject tileObj)
    {
        if (tileObj == null || allowedTilePrefabs == null || allowedTilePrefabs.Count == 0)
            return false;

        HexTileInfo tileInfo = tileObj.GetComponent<HexTileInfo>();
        GameObject sourcePrefab = tileInfo != null ? tileInfo.sourcePrefab : null;
        string cleanTileName = tileObj.name.Replace("(Clone)", "").Trim();

        foreach (var allowed in allowedTilePrefabs)
        {
            if (allowed == null) continue;

            // 1. So khớp trực tiếp Prefab gốc tham chiếu
            if (sourcePrefab != null && sourcePrefab == allowed)
            {
                return true;
            }

            string cleanAllowedName = allowed.name.Replace("(Clone)", "").Trim();

            // 2. So khớp theo tên sourcePrefab
            if (sourcePrefab != null)
            {
                string cleanSourcePrefabName = sourcePrefab.name.Replace("(Clone)", "").Trim();
                if (string.Equals(cleanSourcePrefabName, cleanAllowedName, System.StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            // 3. So khớp theo tên GameObject trong scene (ví dụ: Hex_0_0_[Tile_Bloomfield_Arid]_Type0)
            if (cleanTileName.IndexOf($"[{cleanAllowedName}]", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                string.Equals(cleanTileName, cleanAllowedName, System.StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
