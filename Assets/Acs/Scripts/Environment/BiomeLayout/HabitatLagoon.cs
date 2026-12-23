using System.Collections.Generic;
using UnityEngine;

namespace LumiWorld.Acs
{
    /// <summary>Owns a generated lagoon and the native terrain it replaces until the layout is rebuilt.</summary>
    internal sealed class HabitatLagoon : MonoBehaviour
    {
        private const int MaskResolution = 128;

        private static readonly Vector2Int[] ClockwiseNeighborOffsets =
        {
            new Vector2Int(0, 1),   // 0: NE
            new Vector2Int(1, 0),   // 1: E
            new Vector2Int(1, -1),  // 2: SE
            new Vector2Int(0, -1),  // 3: SW
            new Vector2Int(-1, 0),  // 4: W
            new Vector2Int(-1, 1),  // 5: NW
        };

        private static readonly Vector2[] PointyHexCornersXZ =
        {
            new Vector2(0f, HexMetrics.OuterRadius),
            new Vector2(HexMetrics.InnerRadius, 0.5f * HexMetrics.OuterRadius),
            new Vector2(HexMetrics.InnerRadius, -0.5f * HexMetrics.OuterRadius),
            new Vector2(0f, -HexMetrics.OuterRadius),
            new Vector2(-HexMetrics.InnerRadius, -0.5f * HexMetrics.OuterRadius),
            new Vector2(-HexMetrics.InnerRadius, 0.5f * HexMetrics.OuterRadius),
        };

        private readonly List<Renderer> hidden = new List<Renderer>();
        private readonly List<Collider> disabled = new List<Collider>();
        private readonly List<HexTileInfo> members = new List<HexTileInfo>();
        private readonly HashSet<HexCoordinates> footprintSet = new HashSet<HexCoordinates>();
        private readonly List<Vector2> waterEdgePoints = new List<Vector2>();

        private BiomeSurface surface;
        private Mesh ground, water;
        private Texture2D lagoonMask;
        private Vector2 boundsMinXZ, boundsMaxXZ;
        private float baseWorldY;
        private HexBiomeSurfaceSettings surfaceSettings;

        /// <summary>
        /// Selects the largest connected same-elevation terrace in tiles so the lagoon spans the full cluster.
        /// </summary>
        internal static List<HexCoordinates> SelectLargestTerrace(
            Dictionary<HexCoordinates, Vector3> tops,
            HexCoordinates preferredAnchor)
        {
            var visited = new HashSet<HexCoordinates>();
            List<HexCoordinates> best = null;
            bool bestContainsPreferred = false;

            foreach (var pair in tops)
            {
                if (!visited.Add(pair.Key)) continue;
                float elevation = pair.Value.y;
                var component = new List<HexCoordinates> { pair.Key };
                bool containsPreferred = pair.Key == preferredAnchor;

                for (int i = 0; i < component.Count; i++)
                {
                    HexCoordinates current = component[i];
                    for (int side = 0; side < 6; side++)
                    {
                        HexCoordinates next = current.GetNeighbor(side);
                        if (tops.TryGetValue(next, out var top) &&
                            Mathf.Abs(top.y - elevation) < .03f &&
                            visited.Add(next))
                        {
                            component.Add(next);
                            if (next == preferredAnchor) containsPreferred = true;
                        }
                    }
                }

                if (best == null ||
                    component.Count > best.Count ||
                    (component.Count == best.Count && containsPreferred && !bestContainsPreferred))
                {
                    best = component;
                    bestContainsPreferred = containsPreferred;
                }
            }

            return best ?? new List<HexCoordinates> { preferredAnchor };
        }

        internal BiomeSurface Build(
            BiomeLayoutProfile profile,
            Dictionary<HexCoordinates, GameObject> tiles,
            Dictionary<HexCoordinates, Vector3> tops,
            List<HexCoordinates> footprint,
            string habitatId,
            out HashSet<HexCoordinates> coveredHexes)
        {
            coveredHexes = new HashSet<HexCoordinates>();
            if (footprint == null || footprint.Count == 0) return null;

            HexCoordinates anchor = footprint[0];
            float elevation = tops[anchor].y;
            footprintSet.Clear();
            foreach (var hex in footprint) footprintSet.Add(hex);

            HexBiomeSurfaceMeshBuilder.ComputeClusterBoundsXZ(footprint, out boundsMinXZ, out boundsMaxXZ, out var center);
            var outerEdges = CollectOuterPerimeterEdges(footprint, footprintSet);
            var hexCenters = new Vector2[footprint.Count];
            for (int i = 0; i < footprint.Count; i++)
            {
                Vector3 c = HexMetrics.HexToWorldPosition(footprint[i], 0f);
                hexCenters[i] = new Vector2(c.x, c.z);
            }

            // First pass: measure exact interior distance field so the lagoon adapts cleanly to any 3..10 hex shape.
            var signedDist = new float[MaskResolution * MaskResolution];
            float maxInteriorDist = 0.01f;
            float spanZ = Mathf.Max(1.0f, boundsMaxXZ.y - boundsMinXZ.y);

            for (int y = 0; y < MaskResolution; y++)
            {
                float tz = Mathf.InverseLerp(.16f, .88f, y / (MaskResolution - 1f));
                float wz = Mathf.Lerp(boundsMinXZ.y, boundsMaxXZ.y, tz);
                for (int x = 0; x < MaskResolution; x++)
                {
                    float tx = Mathf.InverseLerp(.12f, .88f, x / (MaskResolution - 1f));
                    float wx = Mathf.Lerp(boundsMinXZ.x, boundsMaxXZ.x, tx);
                    Vector2 p = new Vector2(wx, wz);

                    bool inside = IsPointInsideFootprint(p, hexCenters);
                    float edgeDist = MinDistanceToSegments(p, outerEdges);
                    float sd = inside ? edgeDist : -edgeDist;
                    signedDist[y * MaskResolution + x] = sd;
                    if (inside && edgeDist > maxInteriorDist) maxInteriorDist = edgeDist;
                }
            }

            // Calibrated to match Desert Oasis Lagoon Growth Study:
            // Keeps a generous dry ivory-sand beach (~0.55..0.75m) around the outer rim for palms, ferns & camels
            // while carving an inviting turquoise pool (~35..48% area) that expands naturally from 3 -> 6 -> 10 hexes.
            float shoreStartDist = Mathf.Clamp(maxInteriorDist * 0.27f, 0.26f, 0.42f);
            float fullDeepDist = Mathf.Clamp(maxInteriorDist * 0.80f, shoreStartDist + 0.36f, shoreStartDist + 0.94f);

            var mask = new Texture2D(MaskResolution, MaskResolution, TextureFormat.RGBA32, false, true);
            mask.wrapMode = TextureWrapMode.Clamp;
            lagoonMask = mask;
            var pixels = new Color32[MaskResolution * MaskResolution];
            var wetGrid = new bool[MaskResolution * MaskResolution];

            var settings = HexBiomeSurfaceSettings.CreateDefault();
            baseWorldY = tiles[anchor].transform.position.y;
            settings.tileHeight = elevation - baseWorldY + .008f;
            settings.dryInteriorSeamDepth = 0f;
            settings.dryInteriorSeamWidth = 0f;
            settings.shoreStartMask = .04f;
            settings.waterThresholdMask = .32f;
            settings.maxBasinDepth = .34f;
            settings.waterSurfaceDrop = .045f;
            surfaceSettings = settings;

            for (int y = 0; y < MaskResolution; y++)
            {
                float tz = Mathf.InverseLerp(.16f, .88f, y / (MaskResolution - 1f));
                float wz = Mathf.Lerp(boundsMinXZ.y, boundsMaxXZ.y, tz);
                for (int x = 0; x < MaskResolution; x++)
                {
                    float tx = Mathf.InverseLerp(.12f, .88f, x / (MaskResolution - 1f));
                    float wx = Mathf.Lerp(boundsMinXZ.x, boundsMaxXZ.x, tx);

                    int idx = y * MaskResolution + x;
                    float sd = signedDist[idx];
                    float value01 = 0f;
                    if (sd > 0f)
                    {
                        // Gentle organic shoreline curve + subtle northern palm-grove beach widening
                        float wobble = 0.065f * Mathf.Sin(wx * 1.95f + wz * 1.35f) +
                                       0.042f * Mathf.Cos(wx * 1.25f - wz * 2.25f);
                        float northBias = -0.10f * Mathf.Clamp01((wz - center.z) / (spanZ * 0.5f));
                        float shaped = sd + wobble + northBias;
                        float t = Mathf.Clamp01((shaped - shoreStartDist) / Mathf.Max(0.05f, fullDeepDist - shoreStartDist));
                        value01 = t * t * (3f - 2f * t);
                    }

                    byte encoded = (byte)Mathf.RoundToInt(255f * value01);
                    pixels[idx] = new Color32(encoded, encoded, encoded, 255);
                    wetGrid[idx] = value01 >= settings.waterThresholdMask;
                }
            }

            mask.SetPixels32(pixels);
            mask.Apply();

            // Cache shoreline contour world points so DioramaPlan gets exact shore distance & waterward palm angle.
            waterEdgePoints.Clear();
            for (int y = 1; y < MaskResolution - 1; y++)
            {
                for (int x = 1; x < MaskResolution - 1; x++)
                {
                    int idx = y * MaskResolution + x;
                    if (!wetGrid[idx]) continue;
                    if (wetGrid[idx - 1] && wetGrid[idx + 1] && wetGrid[idx - MaskResolution] && wetGrid[idx + MaskResolution])
                        continue;

                    float tx = Mathf.InverseLerp(.12f, .88f, x / (MaskResolution - 1f));
                    float tz = Mathf.InverseLerp(.16f, .88f, y / (MaskResolution - 1f));
                    waterEdgePoints.Add(new Vector2(
                        Mathf.Lerp(boundsMinXZ.x, boundsMaxXZ.x, tx),
                        Mathf.Lerp(boundsMinXZ.y, boundsMaxXZ.y, tz)));
                }
            }

            ground = HexBiomeSurfaceMeshBuilder.BuildGroundClusterMesh("Oasis Basin", footprint, mask, settings);
            water = HexBiomeSurfaceMeshBuilder.BuildWaterSurfaceMesh("Oasis Lagoon", footprint, mask, settings);
            if (water.vertexCount == 0) return null;

            var visual = new GameObject("Lagoon Surface");
            visual.layer = tiles[anchor].layer;
            visual.transform.SetParent(transform, true);
            visual.transform.position = new Vector3(center.x, baseWorldY, center.z);
            var material = profile.lagoonGroundMaterial != null ? profile.lagoonGroundMaterial :
                tiles[anchor].GetComponentInChildren<MeshRenderer>()?.sharedMaterial;
            var groundRenderer = AddMesh(visual.transform, "Ground_Basin", ground, material);
            groundRenderer.gameObject.layer = tiles[anchor].layer;
            var properties = new MaterialPropertyBlock();
            properties.SetTexture("_WaterMask", mask);
            groundRenderer.SetPropertyBlock(properties);
            var waterRenderer = AddMesh(visual.transform, "Water_Surface", water, profile.lagoonWaterMaterial);
            waterRenderer.gameObject.layer = tiles[anchor].layer;
            surface = visual.AddComponent<BiomeSurface>();
            surface.Configure(0f, habitatId);

            foreach (var hex in footprint)
            {
                coveredHexes.Add(hex);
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

        /// <summary>
        /// Enriches HabitatDiorama surface cells with exact lagoon wetness, basin ground height,
        /// shoreline distance, and waterward angle so Bank &amp; Waterward rules place palms and ferns along the shore.
        /// </summary>
        internal void PopulateSurfaceCells(
            List<DioramaPlan.Cell> cells,
            Dictionary<HexCoordinates, List<DioramaPlan.Cell>> cellsByTile = null)
        {
            if (cells == null || lagoonMask == null) return;

            for (int i = 0; i < cells.Count; i++)
                cells[i] = EnrichCell(cells[i]);

            if (cellsByTile != null)
            {
                foreach (var tileCells in cellsByTile.Values)
                {
                    if (tileCells == null) continue;
                    for (int i = 0; i < tileCells.Count; i++)
                        tileCells[i] = EnrichCell(tileCells[i]);
                }
            }
        }

        private DioramaPlan.Cell EnrichCell(DioramaPlan.Cell cell)
        {
            HexCoordinates hex = HexMetrics.WorldToHex(new Vector3(cell.x, 0f, cell.z));
            if (!footprintSet.Contains(hex))
            {
                cell.wet = false;
                cell.shore = 10f;
                return cell;
            }

            Vector2 uv = HexBiomeSurfaceMeshBuilder.WorldXZToMaskUV(cell.x, cell.z, boundsMinXZ, boundsMaxXZ);
            float maskVal = HexBiomeSurfaceMeshBuilder.SampleWaterMaskBilinear(lagoonMask, uv);
            bool wet = maskVal >= surfaceSettings.waterThresholdMask;
            cell.wet = wet;
            cell.groundY = baseWorldY + HexBiomeSurfaceMeshBuilder.EvaluateGroundBasinY(maskVal, uv, in surfaceSettings);
            cell.waterY = baseWorldY + HexBiomeSurfaceMeshBuilder.EvaluateWaterSurfaceY(uv, in surfaceSettings);

            if (waterEdgePoints.Count > 0)
            {
                float bestDistSq = float.PositiveInfinity;
                Vector2 nearest = default;
                for (int p = 0; p < waterEdgePoints.Count; p++)
                {
                    float dx = waterEdgePoints[p].x - cell.x;
                    float dz = waterEdgePoints[p].y - cell.z;
                    float dSq = dx * dx + dz * dz;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        nearest = waterEdgePoints[p];
                    }
                }

                cell.shore = Mathf.Sqrt(bestDistSq);
                float toWaterX = nearest.x - cell.x;
                float toWaterZ = nearest.y - cell.z;
                if (toWaterX * toWaterX + toWaterZ * toWaterZ > 1e-6f)
                    cell.waterAngle = Mathf.Atan2(-toWaterZ, toWaterX) * Mathf.Rad2Deg;
            }
            else
            {
                cell.shore = 10f;
            }

            return cell;
        }

        private static List<(Vector2 a, Vector2 b)> CollectOuterPerimeterEdges(
            List<HexCoordinates> footprint,
            HashSet<HexCoordinates> set)
        {
            var edges = new List<(Vector2 a, Vector2 b)>(footprint.Count * 4);
            for (int i = 0; i < footprint.Count; i++)
            {
                HexCoordinates hc = footprint[i];
                Vector3 c3 = HexMetrics.HexToWorldPosition(hc, 0f);
                Vector2 c = new Vector2(c3.x, c3.z);

                for (int dir = 0; dir < 6; dir++)
                {
                    HexCoordinates nb = new HexCoordinates(
                        hc.Q + ClockwiseNeighborOffsets[dir].x,
                        hc.R + ClockwiseNeighborOffsets[dir].y);
                    if (set.Contains(nb)) continue;

                    Vector2 pA = c + PointyHexCornersXZ[dir];
                    Vector2 pB = c + PointyHexCornersXZ[(dir + 1) % 6];
                    edges.Add((pA, pB));
                }
            }
            return edges;
        }

        private static bool IsPointInsideFootprint(Vector2 p, Vector2[] hexCenters)
        {
            for (int i = 0; i < hexCenters.Length; i++)
            {
                Vector2 rel = p - hexCenters[i];
                if (rel.sqrMagnitude > HexMetrics.OuterRadius * HexMetrics.OuterRadius) continue;
                if (HexHabitatSpawner.IsPointInHexagon(rel, HexMetrics.InnerRadius + 0.005f))
                    return true;
            }
            return false;
        }

        private static float MinDistanceToSegments(Vector2 p, List<(Vector2 a, Vector2 b)> segments)
        {
            float best = float.MaxValue;
            for (int i = 0; i < segments.Count; i++)
            {
                Vector2 a = segments[i].a;
                Vector2 b = segments[i].b;
                Vector2 ab = b - a;
                float lenSq = ab.sqrMagnitude;
                float t = lenSq > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq) : 0f;
                float d = Vector2.Distance(p, a + ab * t);
                if (d < best) best = d;
            }
            return best;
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
