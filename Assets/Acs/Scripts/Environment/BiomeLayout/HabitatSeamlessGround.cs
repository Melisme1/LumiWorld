using System;
using System.Collections.Generic;
using UnityEngine;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Replaces individual beveled hex tile meshes on formed same-elevation dry biome terraces
    /// with a single watertight, seam-free welded cluster ground mesh (preserving hand-painted
    /// outer cliff walls, exact tile elevation, river overlays, disaster tints, and click/walk colliders).
    /// Restores native tiles cleanly on OnDisable/OnDestroy without mutating save data or source prefabs.
    /// </summary>
    internal sealed class HabitatSeamlessGround : MonoBehaviour
    {
        private readonly List<Renderer> hidden = new List<Renderer>();
        private readonly List<Collider> disabled = new List<Collider>();
        private readonly List<HexTileInfo> members = new List<HexTileInfo>();
        private readonly List<Mesh> ownedMeshes = new List<Mesh>();
        private readonly List<Material> ownedMaterials = new List<Material>();
        private readonly List<BiomeSurface> surfacesOwned = new List<BiomeSurface>();

        /// <summary>
        /// Splits the candidate hexes into connected same-elevation terraces of size >= 2.
        /// </summary>
        internal static List<List<HexCoordinates>> CollectSameElevationTerraces(
            Dictionary<HexCoordinates, Vector3> tops,
            HashSet<HexCoordinates> excluded)
        {
            var result = new List<List<HexCoordinates>>();
            if (tops == null || tops.Count < 2) return result;

            var visited = new HashSet<HexCoordinates>();
            foreach (var pair in tops)
            {
                if (excluded != null && excluded.Contains(pair.Key)) continue;
                if (!visited.Add(pair.Key)) continue;

                float elevation = pair.Value.y;
                var component = new List<HexCoordinates> { pair.Key };
                for (int i = 0; i < component.Count; i++)
                {
                    HexCoordinates current = component[i];
                    for (int side = 0; side < 6; side++)
                    {
                        HexCoordinates next = current.GetNeighbor(side);
                        if (excluded != null && excluded.Contains(next)) continue;
                        if (tops.TryGetValue(next, out var nextTop) &&
                            Mathf.Abs(nextTop.y - elevation) < 0.03f &&
                            visited.Add(next))
                        {
                            component.Add(next);
                        }
                    }
                }

                if (component.Count >= 2)
                    result.Add(component);
            }

            return result;
        }

        internal bool BuildTerrace(
            BiomeLayoutProfile profile,
            Dictionary<HexCoordinates, GameObject> tiles,
            Dictionary<HexCoordinates, Vector3> tops,
            List<HexCoordinates> footprint,
            string habitatId,
            HashSet<HexCoordinates> coveredHexes)
        {
            if (profile == null || tiles == null || tops == null || footprint == null || footprint.Count < 2)
                return false;

            HexCoordinates anchor = footprint[0];
            if (!tiles.TryGetValue(anchor, out GameObject anchorTile) || anchorTile == null)
                return false;
            if (!tops.TryGetValue(anchor, out Vector3 anchorTop))
                return false;

            Material groundMaterial = ResolveGroundMaterial(profile, anchorTile, out bool ownsMaterial);
            if (groundMaterial == null)
                return false;

            float baseWorldY = anchorTile.transform.position.y;
            float tileHeight = Mathf.Max(0.2f, anchorTop.y - baseWorldY);

            var settings = HexBiomeSurfaceSettings.CreateDefault();
            settings.tileHeight = tileHeight;
            settings.outerBevelWidth = 0.068f;
            settings.outerBevelDrop = 0.044f;
            settings.dryInteriorSeamDepth = 0f;
            settings.dryInteriorSeamWidth = 0f;
            settings.maxBasinDepth = 0f;
            settings.waterSurfaceDrop = 0f;
            settings.streamSlopeDrop = 0f;
            // Lower radial subdivision for flat dry terraces keeps triangle count light while remaining crisp at corners.
            settings.radialSubdivisions = 8;

            Mesh groundMesh = HexBiomeSurfaceMeshBuilder.BuildGroundClusterMesh(
                $"SeamlessGround_{profile.name}",
                footprint,
                waterMask: null,
                settings);
            if (groundMesh == null || groundMesh.vertexCount == 0)
            {
                if (ownsMaterial) DestroyOwnedObject(groundMaterial);
                return false;
            }

            ownedMeshes.Add(groundMesh);
            if (ownsMaterial) ownedMaterials.Add(groundMaterial);

            HexBiomeSurfaceMeshBuilder.ComputeClusterBoundsXZ(footprint, out _, out _, out Vector3 center);

            var visual = new GameObject("Seamless_Ground_Surface");
            visual.layer = anchorTile.layer;
            visual.transform.SetParent(transform, true);
            visual.transform.position = new Vector3(center.x, baseWorldY, center.z);

            var meshObj = new GameObject("Ground_Basin");
            meshObj.layer = anchorTile.layer;
            meshObj.transform.SetParent(visual.transform, false);
            meshObj.AddComponent<MeshFilter>().sharedMesh = groundMesh;
            var renderer = meshObj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = groundMaterial;

            var surface = visual.AddComponent<BiomeSurface>();
            surface.Configure(0f, habitatId);
            surfacesOwned.Add(surface);

            for (int i = 0; i < footprint.Count; i++)
            {
                HexCoordinates hex = footprint[i];
                if (!tiles.TryGetValue(hex, out GameObject tile) || tile == null) continue;
                coveredHexes?.Add(hex);

                foreach (var r in tile.GetComponentsInChildren<MeshRenderer>())
                {
                    if (r != null && r.enabled && IsNativeTerrain(r.transform, tile.transform))
                    {
                        r.enabled = false;
                        hidden.Add(r);
                    }
                }

                foreach (var c in tile.GetComponentsInChildren<Collider>())
                {
                    if (c != null && c.enabled && IsNativeTerrain(c.transform, tile.transform))
                    {
                        c.enabled = false;
                        disabled.Add(c);
                    }
                }

                var info = tile.GetComponent<HexTileInfo>();
                if (info != null)
                {
                    info.biomeSurface = surface;
                    members.Add(info);
                }
            }

            return true;
        }

        private static Material ResolveGroundMaterial(BiomeLayoutProfile profile, GameObject anchorTile, out bool ownsMaterial)
        {
            ownsMaterial = false;
            if (profile.seamlessGroundMaterial != null)
                return profile.seamlessGroundMaterial;

            Shader shader = Shader.Find("LumiWorld/HexClusterGround");
            if (shader == null) return null;

            Material sourceMat = profile.tileSurfaceMaterialOverride;
            if (sourceMat == null)
            {
                foreach (var r in anchorTile.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r != null && r.sharedMaterial != null && IsNativeTerrain(r.transform, anchorTile.transform))
                    {
                        sourceMat = r.sharedMaterial;
                        break;
                    }
                }
            }
            if (sourceMat == null) return null;

            Texture baseTex = sourceMat.HasProperty("_BaseMap")
                ? sourceMat.GetTexture("_BaseMap")
                : (sourceMat.HasProperty("_MainTex") ? sourceMat.GetTexture("_MainTex") : null);
            if (baseTex == null) return null;

            var mat = new Material(shader)
            {
                name = $"RuntimeSeamless_{profile.name}"
            };
            mat.SetTexture("_TopTex", baseTex);
            mat.SetFloat("_TopTiling", 0.45f);
            mat.SetColor("_TopTint", Color.white);
            mat.SetVector("_TopAtlasRect", new Vector4(0f, 0f, 0.5f, 0.5f));
            mat.SetTexture("_SideTex", baseTex);
            mat.SetFloat("_SideUseTex", 1f);
            mat.SetVector("_SideAtlasRect", new Vector4(0f, 0.5f, 1f, 0.5f));
            mat.SetColor("_SideTint", Color.white);
            mat.SetFloat("_SeamCreaseTint", 0f);
            mat.SetFloat("_BevelRimHighlight", 0.05f);
            mat.SetFloat("_DiffuseWrap", 0.30f);
            mat.SetFloat("_ShadowStrength", 0.38f);
            mat.SetColor("_DisasterTint", Color.white);
            ownsMaterial = true;
            return mat;
        }

        private static bool IsNativeTerrain(Transform child, Transform tile)
        {
            for (Transform current = child; current != tile && current != null; current = current.parent)
            {
                string n = current.name;
                if (n.StartsWith("Habitat_", StringComparison.Ordinal) ||
                    n.StartsWith("River_", StringComparison.Ordinal) ||
                    n.StartsWith("FrostIceVisual_", StringComparison.Ordinal) ||
                    n.StartsWith("PlacedCard_", StringComparison.Ordinal) ||
                    n.StartsWith("PlacedSettlement_", StringComparison.Ordinal) ||
                    n.StartsWith("Settlement_", StringComparison.Ordinal) ||
                    current.GetComponent<PlacedCard>() != null ||
                    current.GetComponent<ParticleSystem>() != null)
                {
                    return false;
                }
            }
            return true;
        }

        private void OnDisable() => Restore();

        private void OnDestroy()
        {
            Restore();
            for (int i = 0; i < ownedMeshes.Count; i++) DestroyOwnedObject(ownedMeshes[i]);
            ownedMeshes.Clear();
            for (int i = 0; i < ownedMaterials.Count; i++) DestroyOwnedObject(ownedMaterials[i]);
            ownedMaterials.Clear();
        }

        private void Restore()
        {
            for (int i = 0; i < hidden.Count; i++)
                if (hidden[i] != null) hidden[i].enabled = true;
            hidden.Clear();

            for (int i = 0; i < disabled.Count; i++)
                if (disabled[i] != null) disabled[i].enabled = true;
            disabled.Clear();

            for (int i = 0; i < members.Count; i++)
            {
                if (members[i] != null && surfacesOwned.Contains(members[i].biomeSurface))
                    members[i].biomeSurface = null;
            }
            members.Clear();
        }

        private static void DestroyOwnedObject(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
