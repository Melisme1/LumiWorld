using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Data-driven World Visiting map region layout catalog.
/// Adding future islands (e.g. Island 3..6) only requires adding or unlocking entries here—no UI code changes.
/// </summary>
[CreateAssetMenu(menuName = "LumiWorld/WorldMap/Region Catalog", fileName = "WorldMapRegionCatalog")]
public sealed class WorldMapRegionCatalog : ScriptableObject
{
    public const string OceanPaperResourcePath = "UI/Production/WorldMap/WBG_paper_ocean";
    public const string MapHudIconResourcePath = "UI/Production/WorldMap/W00_map_hud_icon";
    public const string IslandOutlineShaderPath = "UI/Production/Shaders/LumiWorld_UI_IslandOutline";

    [Serializable]
    public sealed class RegionEntry
    {
        [Tooltip("Stable island ID matching IslandCatalog & WorldSnapshot.highestIslandId (e.g. 'starter', 'wet').")]
        public string regionId = "starter";
        public string displayName = "Starter Plain";
        public string spriteResourcePath = "UI/Production/WorldMap/W01_island_starter";
        public Sprite overrideSprite;

        [Tooltip("Normalized position (0..1, 0..1) on the unfolded paper map. Keep <0.48 for LeftLeaf or >0.52 for RightLeaf so bi-fold never cuts an island.")]
        public Vector2 normalizedPos = new Vector2(0.26f, 0.35f);

        [Tooltip("Diameter as a fraction of the map height (e.g. 0.40 = 40% of paper map height).")]
        public float heightRatio = 0.40f;

        [Tooltip("True for regions currently playable in this game build; false renders desaturated dark-gray Coming Soon.")]
        public bool isAvailableInGame = true;

        [Tooltip("Vertical offset of the region nameplate below island center, in fraction of island diameter.")]
        public float labelOffsetY = -0.50f;

        [Tooltip("Up to 6 non-overlapping local pin anchor offsets (in fraction of island diameter) around the island.")]
        public Vector2[] pinOffsets;

        public bool IsRightHalf => normalizedPos.x >= 0.5f;
    }

    [Serializable]
    public sealed class SeaRoute
    {
        public string fromRegionId;
        public string toRegionId;
        public bool activeRoute;
        public float curveBend = 0.08f;
    }

    public List<RegionEntry> regions = new List<RegionEntry>();
    public List<SeaRoute> routes = new List<SeaRoute>();

    private static WorldMapRegionCatalog s_CachedDefault;

    public static WorldMapRegionCatalog LoadOrDefault()
    {
        WorldMapRegionCatalog asset = Resources.Load<WorldMapRegionCatalog>("UI/Production/WorldMap/WorldMapRegionCatalog");
        if (asset != null && asset.regions != null && asset.regions.Count > 0)
            return asset;

        if (s_CachedDefault == null)
            s_CachedDefault = CreateDefaultRuntimeCatalog();
        return s_CachedDefault;
    }

    public RegionEntry FindRegion(string regionId)
    {
        if (string.IsNullOrEmpty(regionId) || regions == null) return null;
        for (int i = 0; i < regions.Count; i++)
        {
            if (regions[i] != null && string.Equals(regions[i].regionId, regionId, StringComparison.OrdinalIgnoreCase))
                return regions[i];
        }
        return null;
    }

    private static WorldMapRegionCatalog CreateDefaultRuntimeCatalog()
    {
        WorldMapRegionCatalog cat = CreateInstance<WorldMapRegionCatalog>();
        cat.hideFlags = HideFlags.HideAndDontSave;

        cat.regions = new List<RegionEntry>
        {
            new RegionEntry
            {
                regionId = "starter",
                displayName = "Starter Plain",
                spriteResourcePath = "UI/Production/WorldMap/W01_island_starter",
                normalizedPos = new Vector2(0.265f, 0.345f),
                heightRatio = 0.42f,
                isAvailableInGame = true,
                labelOffsetY = -0.50f,
                pinOffsets = new[]
                {
                    new Vector2(-0.37f,  0.34f),
                    new Vector2( 0.35f,  0.29f),
                    new Vector2(-0.46f, -0.14f),
                    new Vector2( 0.42f, -0.18f),
                    new Vector2(-0.02f,  0.48f),
                    new Vector2(-0.34f, -0.37f)
                }
            },
            new RegionEntry
            {
                regionId = "wet",
                displayName = "Wet Island",
                spriteResourcePath = "UI/Production/WorldMap/W02_island_wet",
                normalizedPos = new Vector2(0.628f, 0.495f),
                heightRatio = 0.39f,
                isAvailableInGame = true,
                labelOffsetY = -0.50f,
                pinOffsets = new[]
                {
                    new Vector2(-0.22f,  0.44f),
                    new Vector2( 0.36f, -0.02f),
                    new Vector2(-0.37f, -0.22f),
                    new Vector2( 0.25f,  0.39f),
                    new Vector2( 0.31f, -0.32f),
                    new Vector2(-0.42f,  0.14f)
                }
            },
            new RegionEntry
            {
                regionId = "desert",
                displayName = "Ember Dune",
                spriteResourcePath = "UI/Production/WorldMap/W03_island_desert",
                normalizedPos = new Vector2(0.265f, 0.775f),
                heightRatio = 0.35f,
                isAvailableInGame = true,
                labelOffsetY = -0.49f,
                pinOffsets = new[]
                {
                    new Vector2(-0.36f,  0.28f),
                    new Vector2( 0.36f,  0.24f),
                    new Vector2(-0.38f, -0.18f),
                    new Vector2( 0.38f, -0.18f)
                }
            },
            new RegionEntry
            {
                regionId = "frost",
                displayName = "Frostveil",
                spriteResourcePath = "UI/Production/WorldMap/W05_island_frost",
                normalizedPos = new Vector2(0.795f, 0.780f),
                heightRatio = 0.35f,
                isAvailableInGame = true,
                labelOffsetY = -0.49f,
                pinOffsets = new[]
                {
                    new Vector2(-0.36f,  0.28f),
                    new Vector2( 0.36f,  0.24f),
                    new Vector2(-0.38f, -0.18f),
                    new Vector2( 0.38f, -0.18f)
                }
            },
            new RegionEntry
            {
                regionId = "solumbra",
                displayName = "Solumbra",
                spriteResourcePath = "UI/Production/WorldMap/W06_island_solumbra",
                normalizedPos = new Vector2(0.790f, 0.268f),
                heightRatio = 0.35f,
                isAvailableInGame = true,
                labelOffsetY = -0.49f,
                pinOffsets = new[]
                {
                    new Vector2(-0.36f,  0.28f),
                    new Vector2( 0.36f,  0.24f),
                    new Vector2(-0.38f, -0.18f),
                    new Vector2( 0.38f, -0.18f)
                }
            },
            new RegionEntry
            {
                regionId = "coral",
                displayName = "Coral Deep",
                spriteResourcePath = "UI/Production/WorldMap/W04_island_coral",
                normalizedPos = new Vector2(0.585f, 0.825f),
                heightRatio = 0.28f,
                isAvailableInGame = false,
                labelOffsetY = -0.49f,
                pinOffsets = new[]
                {
                    new Vector2(-0.36f,  0.28f),
                    new Vector2( 0.36f,  0.24f),
                    new Vector2(-0.38f, -0.18f),
                    new Vector2( 0.38f, -0.18f)
                }
            }
        };

        cat.routes = new List<SeaRoute>
        {
            new SeaRoute { fromRegionId = "starter", toRegionId = "wet",      activeRoute = true,  curveBend = -0.07f },
            new SeaRoute { fromRegionId = "wet",     toRegionId = "desert",   activeRoute = true,  curveBend =  0.04f },
            new SeaRoute { fromRegionId = "desert",  toRegionId = "frost",    activeRoute = true,  curveBend = -0.05f },
            new SeaRoute { fromRegionId = "frost",   toRegionId = "solumbra", activeRoute = true,  curveBend =  0.06f },
            new SeaRoute { fromRegionId = "wet",     toRegionId = "coral",    activeRoute = false, curveBend =  0.04f }
        };

        return cat;
    }
}
