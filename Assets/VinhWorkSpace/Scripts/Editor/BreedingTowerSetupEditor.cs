using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class BreedingTowerSetupEditor
{
    private const string GlbPath = "Assets/Acs/Art/Buildings/BreedingTower/StylizedGuardTower_ArcaneMagic.glb";
    private const string CardArtPath = "Assets/Acs/UI Cards/Environment/Breeding_Tower.jpg";
    private const string CardAssetPath = "Assets/Data/Cards/Breeding_Tower.asset";
    private const string ConfigAssetPath = "Assets/Resources/SettlementAssetConfig.asset";
    private const string ShopCatalogPath = "Assets/Data/Resources/Shop/ShopCatalog.asset";
    private static readonly string[] SaveCatalogPaths =
    {
        "Assets/Data/Save/CardCatalog.asset",
        "Assets/Project/Resources/CardCatalog.asset"
    };

    static BreedingTowerSetupEditor()
    {
        EditorApplication.delayCall += EnsureConfiguredIfMissing;
    }

    private static void EnsureConfiguredIfMissing()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        CardData card = AssetDatabase.LoadAssetAtPath<CardData>(CardAssetPath);
        SettlementAssetConfig cfg = AssetDatabase.LoadAssetAtPath<SettlementAssetConfig>(ConfigAssetPath);
        bool needsRun = card == null || card.cardImage == null || (cfg != null && cfg.breedingTowerPrefab == null);
        if (needsRun)
        {
            ConfigureBreedingTowerAssets();
        }
    }

    [MenuItem("LumiWorld/Settlement Setup/Configure Breeding Tower & Shop", priority = 20)]
    public static void ConfigureBreedingTowerAssets()
    {
        bool dirtyAny = false;

        // 1. Ensure card sprite importer is Sprite
        TextureImporter importer = AssetImporter.GetAtPath(CardArtPath) as TextureImporter;
        if (importer != null && importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            dirtyAny = true;
        }
        Sprite cardSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CardArtPath);

        // 2. Wire GLB prefab into SettlementAssetConfig
        GameObject glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GlbPath);
        SettlementAssetConfig config = AssetDatabase.LoadAssetAtPath<SettlementAssetConfig>(ConfigAssetPath);
        if (config != null && glbPrefab != null && config.breedingTowerPrefab != glbPrefab)
        {
            config.breedingTowerPrefab = glbPrefab;
            EditorUtility.SetDirty(config);
            dirtyAny = true;
        }

        // 3. Create or update Breeding_Tower.asset CardData
        if (!AssetDatabase.IsValidFolder("Assets/Data/Cards"))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Data")) AssetDatabase.CreateFolder("Assets", "Data");
            AssetDatabase.CreateFolder("Assets/Data", "Cards");
        }

        CardData card = AssetDatabase.LoadAssetAtPath<CardData>(CardAssetPath);
        if (card == null)
        {
            card = ScriptableObject.CreateInstance<CardData>();
            AssetDatabase.CreateAsset(card, CardAssetPath);
            dirtyAny = true;
        }

        card.cardID = "Breeding_Tower";
        card.cardName = BuildingRules.BreedingTowerDisplayName;
        card.cardType = CardType.Building;
        card.rarity = CardRarity.Common;
        card.islandId = "starter";
        card.sharedAcrossUnlockedIslands = true;
        card.onePerIsland = true;
        card.reusable = false;
        card.isSettlementCard = true;
        card.occupiesTile = true;
        card.buildingTypeId = BuildingRules.BreedingTowerTypeId;
        card.buildingDisplayName = BuildingRules.BreedingTowerDisplayName;
        card.buildingUpgradeMethod = BuildingUpgradeMethod.DirectUpgrade;
        card.buildingFunctionKind = BuildingFunctionKind.Breeding;
        card.buildingMaxLevel = BuildingRules.BreedingTowerMaxLevel;
        card.baseScore = 10;
        card.shopPrice = 100;
        card.placementFee = 20;
        if (cardSprite != null) card.cardImage = cardSprite;
        EditorUtility.SetDirty(card);
        dirtyAny = true;

        // 4. Register in CardCatalog assets
        for (int i = 0; i < SaveCatalogPaths.Length; i++)
        {
            CardCatalog cat = AssetDatabase.LoadAssetAtPath<CardCatalog>(SaveCatalogPaths[i]);
            if (cat == null) continue;
            var field = typeof(CardCatalog).GetField("cards", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var list = field?.GetValue(cat) as List<CardData>;
            if (list != null && !list.Contains(card))
            {
                list.Add(card);
                cat.SetCards(list);
                EditorUtility.SetDirty(cat);
                dirtyAny = true;
            }
        }

        // 5. Register in ShopCatalog
        ShopCatalog shop = AssetDatabase.LoadAssetAtPath<ShopCatalog>(ShopCatalogPath);
        if (shop != null)
        {
            if (shop.cards != null && !shop.cards.Contains(card))
            {
                shop.cards.Add(card);
                EditorUtility.SetDirty(shop);
                dirtyAny = true;
            }
            if (shop.testCards != null && !shop.testCards.Contains(card))
            {
                shop.testCards.Add(card);
                EditorUtility.SetDirty(shop);
                dirtyAny = true;
            }
        }

        if (dirtyAny)
        {
            AssetDatabase.SaveAssets();
            Debug.Log("[LumiWorld Building] Configured Breeding_Tower.asset, SettlementAssetConfig.breedingTowerPrefab, CardCatalog, and ShopCatalog.");
        }
    }
}
