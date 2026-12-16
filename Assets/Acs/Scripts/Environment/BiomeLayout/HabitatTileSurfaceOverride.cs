using System.Collections.Generic;
using UnityEngine;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Temporarily overrides a tile's native hex mesh/material with elevation-matched biome visuals
    /// without mutating HexTileInfo.sourcePrefab, save data, or MaterialPropertyBlock disaster tints.
    /// Restores exact original visuals cleanly in OnDisable.
    /// </summary>
    internal sealed class HabitatTileSurfaceOverride : MonoBehaviour
    {
        private struct SwappedTile
        {
            public MeshFilter filter;
            public Mesh originalMesh;
            public MeshRenderer renderer;
            public Material[] originalMaterials;
            public MeshCollider collider;
            public Mesh originalColliderMesh;
        }

        private readonly List<SwappedTile> swapped = new List<SwappedTile>();

        internal void Apply(
            BiomeLayoutProfile profile,
            Dictionary<HexCoordinates, GameObject> tiles,
            Dictionary<HexCoordinates, Vector3> tops,
            HashSet<HexCoordinates> skipHexes)
        {
            if (profile == null || profile.tileSurfacePrefabs == null || profile.tileSurfacePrefabs.Length == 0 || tiles == null)
                return;

            foreach (var pair in tiles)
            {
                if (skipHexes != null && skipHexes.Contains(pair.Key)) continue;
                GameObject tile = pair.Value;
                if (tile == null) continue;

                int level = ResolveElevationLevel(tile, tops != null && tops.TryGetValue(pair.Key, out var top) ? top.y : tile.transform.position.y + 1f);
                GameObject sourcePrefab = ResolvePrefabForLevel(profile.tileSurfacePrefabs, level);
                if (sourcePrefab == null) continue;

                MeshFilter sourceFilter = sourcePrefab.GetComponentInChildren<MeshFilter>(true);
                MeshRenderer sourceRenderer = sourcePrefab.GetComponentInChildren<MeshRenderer>(true);
                Mesh targetMesh = sourceFilter != null ? sourceFilter.sharedMesh : null;
                Material targetMaterial = profile.tileSurfaceMaterialOverride != null
                    ? profile.tileSurfaceMaterialOverride
                    : (sourceRenderer != null ? sourceRenderer.sharedMaterial : null);
                if (targetMesh == null && targetMaterial == null) continue;

                MeshFilter nativeFilter = FindNativeComponent<MeshFilter>(tile);
                MeshRenderer nativeRenderer = FindNativeComponent<MeshRenderer>(tile);
                MeshCollider nativeCollider = FindNativeComponent<MeshCollider>(tile);
                if (nativeFilter == null && nativeRenderer == null) continue;

                var record = new SwappedTile
                {
                    filter = nativeFilter,
                    originalMesh = nativeFilter != null ? nativeFilter.sharedMesh : null,
                    renderer = nativeRenderer,
                    originalMaterials = nativeRenderer != null ? nativeRenderer.sharedMaterials : null,
                    collider = nativeCollider,
                    originalColliderMesh = nativeCollider != null ? nativeCollider.sharedMesh : null
                };

                if (nativeFilter != null && targetMesh != null)
                    nativeFilter.sharedMesh = targetMesh;

                if (nativeRenderer != null && targetMaterial != null)
                    nativeRenderer.sharedMaterial = targetMaterial;

                if (nativeCollider != null && targetMesh != null)
                    nativeCollider.sharedMesh = targetMesh;

                swapped.Add(record);
            }
        }

        private static GameObject ResolvePrefabForLevel(GameObject[] prefabs, int level)
        {
            if (prefabs == null || prefabs.Length == 0) return null;
            int idx = Mathf.Clamp(level, 0, prefabs.Length - 1);
            if (prefabs[idx] != null) return prefabs[idx];
            for (int i = 0; i < prefabs.Length; i++)
                if (prefabs[i] != null) return prefabs[i];
            return null;
        }

        private static int ResolveElevationLevel(GameObject tile, float worldTopY)
        {
            HexTileInfo info = tile.GetComponent<HexTileInfo>();
            if (info != null && info.ElevationLevel >= 0)
                return Mathf.Clamp(info.ElevationLevel, 0, 2);

            float localHeight = worldTopY - tile.transform.position.y;
            if (localHeight >= 2.2f) return 2;
            if (localHeight >= 1.4f) return 1;
            return 0;
        }

        private static T FindNativeComponent<T>(GameObject tile) where T : Component
        {
            foreach (T comp in tile.GetComponentsInChildren<T>(true))
            {
                if (comp != null && IsNative(comp.transform, tile.transform))
                    return comp;
            }
            return null;
        }

        private static bool IsNative(Transform child, Transform tile)
        {
            for (Transform current = child; current != tile && current != null; current = current.parent)
            {
                if (current.name.StartsWith("Habitat_") || current.GetComponent<PlacedCard>() != null)
                    return false;
            }
            return true;
        }

        private void OnDisable() => Restore();

        private void OnDestroy() => Restore();

        private void Restore()
        {
            for (int i = swapped.Count - 1; i >= 0; i--)
            {
                SwappedTile entry = swapped[i];
                if (entry.filter != null && entry.originalMesh != null)
                    entry.filter.sharedMesh = entry.originalMesh;
                if (entry.renderer != null && entry.originalMaterials != null)
                    entry.renderer.sharedMaterials = entry.originalMaterials;
                if (entry.collider != null && entry.originalColliderMesh != null)
                    entry.collider.sharedMesh = entry.originalColliderMesh;
            }
            swapped.Clear();
        }
    }
}
