using System.Collections.Generic;
using UnityEngine;

namespace LumiWorld.Acs
{
    /// <summary>Owns a generated lagoon and the native terrain it replaces until the layout is rebuilt.</summary>
    internal sealed class HabitatLagoon : MonoBehaviour
    {
        private readonly List<Renderer> hidden = new List<Renderer>();
        private readonly List<Collider> disabled = new List<Collider>();
        private readonly List<HexTileInfo> members = new List<HexTileInfo>();
        private BiomeSurface surface;
        private Mesh ground, water;
        private Texture2D lagoonMask;

        internal BiomeSurface Build(BiomeLayoutProfile profile, Dictionary<HexCoordinates, GameObject> tiles,
            Dictionary<HexCoordinates, Vector3> tops, HexCoordinates anchor, string habitatId)
        {
            // Follow an adjoining terrace when the habitat spans different heights.
            float elevation = tops[anchor].y;
            var footprint = new List<HexCoordinates> { anchor };
            for (int i = 0; i < footprint.Count; i++)
                for (int side = 0; side < 6; side++)
                {
                    var next = footprint[i].GetNeighbor(side);
                    if (tops.TryGetValue(next, out var top) && Mathf.Abs(top.y - elevation) < .03f && !footprint.Contains(next))
                        footprint.Add(next);
                }
            HexBiomeSurfaceMeshBuilder.ComputeClusterBoundsXZ(footprint, out var min, out var max, out var center);
            Vector3 focus = tops[anchor];
            const int resolution = 64;
            var mask = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false, true);
            lagoonMask = mask;
            var pixels = new Color32[resolution * resolution];
            float radius = Mathf.Min(.38f + .14f * (footprint.Count - 1), .78f);
            for (int y = 0; y < resolution; y++)
                for (int x = 0; x < resolution; x++)
                {
                    float dx = Mathf.Lerp(min.x, max.x, Mathf.InverseLerp(.12f, .88f, x / (resolution - 1f))) - focus.x;
                    float dz = Mathf.Lerp(min.y, max.y, Mathf.InverseLerp(.16f, .88f, y / (resolution - 1f))) - focus.z;
                    float distance = new Vector2(dx, dz * 1.17f).magnitude;
                    byte value = (byte)Mathf.RoundToInt(255f * Mathf.SmoothStep(0f, 1f, 1f - distance / radius));
                    pixels[y * resolution + x] = new Color32(value, value, value, 255);
                }
            mask.SetPixels32(pixels);
            mask.Apply();
            var settings = HexBiomeSurfaceSettings.CreateDefault();
            float baseY = tiles[anchor].transform.position.y;
            settings.tileHeight = elevation - baseY + .008f;
            settings.maxBasinDepth = .24f;
            settings.waterSurfaceDrop = .035f;
            ground = HexBiomeSurfaceMeshBuilder.BuildGroundClusterMesh("Oasis Basin", footprint, mask, settings);
            water = HexBiomeSurfaceMeshBuilder.BuildWaterSurfaceMesh("Oasis Lagoon", footprint, mask, settings);
            if (water.vertexCount == 0) return null;

            var visual = new GameObject("Lagoon Surface");
            visual.transform.SetParent(transform, true);
            visual.transform.position = new Vector3(center.x, baseY, center.z);
            var material = profile.lagoonGroundMaterial != null ? profile.lagoonGroundMaterial :
                tiles[anchor].GetComponentInChildren<MeshRenderer>()?.sharedMaterial;
            var groundRenderer = AddMesh(visual.transform, "Ground_Basin", ground, material);
            var properties = new MaterialPropertyBlock();
            properties.SetTexture("_WaterMask", mask);
            groundRenderer.SetPropertyBlock(properties);
            AddMesh(visual.transform, "Water_Surface", water, profile.lagoonWaterMaterial);
            surface = visual.AddComponent<BiomeSurface>();
            surface.Configure(0f, habitatId);
            foreach (var hex in footprint)
            {
                var tile = tiles[hex];
                foreach (var renderer in tile.GetComponentsInChildren<MeshRenderer>())
                    if (renderer.enabled && IsNative(renderer.transform, tile.transform))
                    {
                        renderer.enabled = false;
                        hidden.Add(renderer);
                    }
                foreach (var collider in tile.GetComponentsInChildren<Collider>())
                    if (collider.enabled && IsNative(collider.transform, tile.transform))
                    {
                        collider.enabled = false;
                        disabled.Add(collider);
                    }
                var info = tile.GetComponent<HexTileInfo>();
                if (info != null)
                {
                    info.biomeSurface = surface;
                    members.Add(info);
                }
            }
            return surface;
        }

        private static bool IsNative(Transform child, Transform tile)
        {
            for (var current = child; current != tile && current != null; current = current.parent)
                if (current.name.StartsWith("Habitat_") || current.GetComponent<PlacedCard>() != null) return false;
            return true;
        }

        private static MeshRenderer AddMesh(Transform parent, string name, Mesh mesh, Material material)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        private void OnDisable()
        {
            foreach (var renderer in hidden) if (renderer != null) renderer.enabled = true;
            foreach (var collider in disabled) if (collider != null) collider.enabled = true;
            foreach (var member in members)
                if (member != null && member.biomeSurface == surface) member.biomeSurface = null;
        }

        private void OnDestroy()
        {
            if (ground != null) Destroy(ground);
            if (water != null) Destroy(water);
            if (lagoonMask != null) Destroy(lagoonMask);
        }
    }
}
