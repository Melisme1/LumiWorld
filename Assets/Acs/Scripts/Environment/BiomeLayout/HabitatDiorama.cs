using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace LumiWorld.Acs
{
    /// <summary>Builds configured biome decoration from the current habitat footprint and tile heights.</summary>
    internal sealed class HabitatDiorama
    {
        private const float GridStep = .08f;
        private static readonly Dictionary<string, BiomeLayoutProfile> Profiles = new Dictionary<string, BiomeLayoutProfile>();

        private readonly Dictionary<string, Dictionary<HexCoordinates, GameObject>> layouts =
            new Dictionary<string, Dictionary<HexCoordinates, GameObject>>();
        private readonly Dictionary<(BiomeLayoutProfile, int), PreparedBiomeLayer[]> palettes =
            new Dictionary<(BiomeLayoutProfile, int), PreparedBiomeLayer[]>();

        private static BiomeLayoutProfile GetProfile(string cardId)
        {
            if (HabitatRuntimeManager.TryGetActive(out var manager) &&
                manager.Catalog.TryGetHabitat(cardId, out var definition) && definition.layoutProfile != null)
                return definition.layoutProfile;

            string name;
            switch (cardId)
            {
                case "leafwood_001": name = "Leafwood"; break;
                case "bloomfield_001": name = "Bloomfield"; break;
                case "windheath_001": name = "Windheath"; break;
                default: return null;
            }
            if (!Profiles.TryGetValue(cardId, out var profile) || profile == null)
                Profiles[cardId] = profile = Resources.Load<BiomeLayoutProfile>("BiomeLayouts/" + name);
            return profile;
        }

        internal static bool UsesClusterLayout(CardData card) =>
            card != null && GetProfile(card.cardID) != null;

        internal void Refresh(HexWorldGenerator world, IReadOnlyList<HabitatState> habitats)
        {
            var keep = new HashSet<string>();
            var pending = new List<(string signature, BiomeLayoutProfile profile,
                Dictionary<HexCoordinates, GameObject> tiles, Dictionary<HexCoordinates, RiverTileSegment> riverSegments,
                int seed, string habitatId)>();
            foreach (HabitatState habitat in habitats)
            {
                BiomeLayoutProfile profile = GetProfile(habitat.natureCardId);
                if (profile == null) continue;
                var tiles = new Dictionary<HexCoordinates, GameObject>();
                var riverSegments = new Dictionary<HexCoordinates, RiverTileSegment>();
                var key = new StringBuilder(habitat.natureCardId).Append('|');
                int seed = 17;
                foreach (HabitatHexMember member in habitat.members)
                {
                    HexCoordinates hex = member.hex;
                    if (!world.MapTiles.TryGetValue(hex, out GameObject tile) || tile == null) continue;
                    // The disaster system owns burned surfaces.
                    if (TileDisasterState.TryGet(tile, out var state) && state.isBurned) continue;
                    tiles.Add(hex, tile);
                    RiverTileSegment riverSeg = RiverNetworkManager.Instance != null ? RiverNetworkManager.Instance.GetRiver(hex) : null;
                    if (riverSeg != null) riverSegments[hex] = riverSeg;
                    unchecked { seed = (seed * 31 + hex.Q) * 31 + hex.R; }
                    key.Append(hex.Q).Append(',').Append(hex.R).Append(':')
                        .Append(tile.GetEntityId().ToString()).Append(':').Append(member.elevationLevel);
                    if (riverSeg != null)
                        key.Append(":R").Append((int)riverSeg.pieceType).Append('.').Append(riverSeg.connectedPortsMask);
                    key.Append(';');
                }
                if (tiles.Count == 0) continue;

                string signature = key.ToString();
                keep.Add(signature);
                if (!layouts.ContainsKey(signature))
                    pending.Add((signature, profile, tiles, riverSegments, seed, habitat.habitatId));
            }

            var obsolete = new List<string>();
            foreach (var layout in layouts)
                if (!keep.Contains(layout.Key))
                {
                    Remove(layout.Value);
                    obsolete.Add(layout.Key);
                }
            foreach (string key in obsolete) layouts.Remove(key);
            foreach (var entry in pending)
                layouts.Add(entry.signature, Build(entry.profile, entry.tiles, entry.riverSegments, entry.seed, entry.habitatId));
        }

        internal void Clear()
        {
            foreach (var layout in layouts.Values) Remove(layout);
            layouts.Clear();
        }

        private Dictionary<HexCoordinates, GameObject> Build(BiomeLayoutProfile profile,
            Dictionary<HexCoordinates, GameObject> tiles, Dictionary<HexCoordinates, RiverTileSegment> riverSegments,
            int seed, string habitatId)
        {
            var roots = new Dictionary<HexCoordinates, GameObject>();
            try
            {
                int tier = tiles.Count >= 10 ? 10 : tiles.Count >= 6 ? 6 : tiles.Count >= 3 ? 3 : 1;
                if (!palettes.TryGetValue((profile, tier), out var layers))
                    palettes[(profile, tier)] = layers = BiomeLayoutPreparation.Prepare(profile, tier);

                var surfaces = GetTileSurfaces(tiles);
                var surface = Sample(surfaces, profile.dryCorridorWidth, out var cellsByTile, out var decorClearance);
                BiomeSurface lagoon = null;
                HabitatLagoon lagoonComponent = null;
                var coveredGroundHexes = new HashSet<HexCoordinates>();
                int lagoonThreshold = Mathf.Max(1, profile.lagoonMinHexCount);
                if (profile.lagoonWaterMaterial != null && tiles.Count >= lagoonThreshold)
                {
                    var preferred = PickClearing(surfaces);
                    var terrace = HabitatLagoon.SelectLargestTerrace(surfaces, preferred);
                    var anchor = terrace[0];
                    var root = new GameObject("Habitat_" + profile.name + "_Diorama");
                    root.transform.SetParent(tiles[anchor].transform, true);
                    roots.Add(anchor, root);
                    lagoonComponent = root.AddComponent<HabitatLagoon>();
                    lagoon = lagoonComponent.Build(profile, tiles, surfaces, terrace, habitatId, out var lagoonHexes);
                    if (lagoon != null)
                    {
                        foreach (var lh in lagoonHexes) coveredGroundHexes.Add(lh);
                        lagoonComponent.PopulateSurfaceCells(surface.cells, cellsByTile);
                    }
                }
                int seamlessThreshold = Mathf.Max(2, profile.seamlessGroundMinHexCount);
                if (tiles.Count >= seamlessThreshold)
                {
                    var dryTerraces = HabitatSeamlessGround.CollectSameElevationTerraces(surfaces, coveredGroundHexes);
                    for (int t = 0; t < dryTerraces.Count; t++)
                    {
                        var dryTerrace = dryTerraces[t];
                        var anchor = dryTerrace[0];
                        if (!roots.TryGetValue(anchor, out GameObject terraceRoot))
                        {
                            terraceRoot = new GameObject("Habitat_" + profile.name + "_Diorama");
                            terraceRoot.SetActive(false);
                            terraceRoot.transform.SetParent(tiles[anchor].transform, true);
                            roots.Add(anchor, terraceRoot);
                        }
                        var seamless = terraceRoot.GetComponent<HabitatSeamlessGround>() ?? terraceRoot.AddComponent<HabitatSeamlessGround>();
                        seamless.BuildTerrace(profile, tiles, surfaces, dryTerrace, habitatId, coveredGroundHexes);
                    }
                }
                if (profile.tileSurfacePrefabs != null && profile.tileSurfacePrefabs.Length > 0)
                {
                    HexCoordinates surfaceAnchor = PickClearing(surfaces);
                    if (!roots.TryGetValue(surfaceAnchor, out GameObject surfaceRoot))
                    {
                        surfaceRoot = new GameObject("Habitat_" + profile.name + "_Diorama");
                        surfaceRoot.SetActive(false);
                        surfaceRoot.transform.SetParent(tiles[surfaceAnchor].transform, true);
                        roots.Add(surfaceAnchor, surfaceRoot);
                    }
                    surfaceRoot.AddComponent<HabitatTileSurfaceOverride>().Apply(profile, tiles, surfaces, coveredGroundHexes);
                }
                bool Fits(DioramaPlan.Cell cell, float obstacleRadius, float visualRadius)
                {
                    if (cell.wet) return false;
                    if (lagoon != null && lagoon.TrySampleSurface(new Vector3(cell.x, 0f, cell.z),
                        out _, out _, out bool wet, out _) && wet) return false;
                    if (riverSegments != null && riverSegments.Count > 0)
                    {
                        var cellHex = HexMetrics.WorldToHex(new Vector3(cell.x, 0f, cell.z));
                        if (riverSegments.TryGetValue(cellHex, out var riverSeg) && riverSeg != null &&
                            surfaces.TryGetValue(cellHex, out var tileCenter))
                        {
                            var localPos2D = new Vector2(cell.x - tileCenter.x, cell.z - tileCenter.z);
                            if (HexHabitatSpawner.IsTooCloseToRiver(localPos2D, riverSeg, false, obstacleRadius > 0f))
                                return false;
                        }
                    }
                    // Treetops can join across shared edges and overhang the reserved route.
                    float clearance = decorClearance[new Vector2(cell.x, cell.z)];
                    float margin = Mathf.Max(obstacleRadius, visualRadius * (lagoon != null ? .42f : .52f));
                    return cell.edge >= margin && (obstacleRadius > 0f
                        ? clearance >= Mathf.Max(.14f, obstacleRadius)
                        : clearance >= visualRadius * .45f - .52f);
                }
                var poses = DioramaPlan.Place(surface, GetRules(profile, layers, tier, tiles.Count),
                    Array.ConvertAll(layers, layer => layer.Variants), tier, seed, new List<DioramaPlan.Prop>(), Fits);
                poses = CoverSparseTiles(profile, layers, cellsByTile, surfaces, poses, tier, seed, Fits);

                foreach (DioramaPlan.Prop pose in poses)
                {
                    var hex = GetHex(pose);
                    if (!roots.TryGetValue(hex, out GameObject root))
                    {
                        root = new GameObject("Habitat_" + profile.name + "_Diorama");
                        root.SetActive(false);
                        root.transform.SetParent(tiles[hex].transform, true);
                        roots.Add(hex, root);
                    }

                    var layer = Array.Find(layers, item => item.Rule.roleId == pose.role);
                    var source = layer.Assets[pose.variant];
                    var prop = UnityEngine.Object.Instantiate(source, root.transform);
                    prop.name = source.name + "_" + (pose.slot + 1);
                    BiomeLayoutPreparation.ApplyPose(prop.transform, source, layer.Bounds[pose.variant], layer.Rule, pose);
                    var config = prop.GetComponent<HexPropConfig>();
                    if (config == null) config = prop.AddComponent<HexPropConfig>();
                    config.ObstacleMode = pose.radius > 0 ? PropObstacleMode.SolidObstacle : PropObstacleMode.Passable;
                    config.CustomObstacleRadius = pose.radius;
                    if (pose.radius == 0f)
                        foreach (Collider collider in prop.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                }

                foreach (var pair in roots)
                {
                    pair.Value.SetActive(true);
                    AnimalObstacleScanner.InvalidateObstacleCache(pair.Key);
                }
                return roots;
            }
            catch (Exception error)
            {
                Remove(roots);
                Debug.LogException(error);
                return new Dictionary<HexCoordinates, GameObject>();
            }
        }

        private static HexCoordinates GetHex(DioramaPlan.Prop prop) =>
            HexMetrics.WorldToHex(new Vector3(prop.x, 0f, prop.z));

        private static List<DioramaPlan.Prop> CoverSparseTiles(BiomeLayoutProfile profile, PreparedBiomeLayer[] layers,
            Dictionary<HexCoordinates, List<DioramaPlan.Cell>> cellsByTile, Dictionary<HexCoordinates, Vector3> surfaces,
            List<DioramaPlan.Prop> poses, int tier, int seed, Func<DioramaPlan.Cell, float, float, bool> fits)
        {
            var cover = Array.Find(layers, layer => layer.Rule.roleId == profile.tileCoverRole);
            if (cover == null || cover.Variants.Length == 0 || cover.Rule.obstacleRadius > 0f) return poses;
            var occupied = new HashSet<HexCoordinates>(poses.ConvertAll(GetHex));
            var detail = cover.Rule.CopyForCount(1);
            detail.roleId += "_TileCover";
            detail.clusterAroundParentRole = null;
            detail.guides = new[] { new CompositionPoint { u = .5f, v = .5f } };
            int nextSlot = 0;
            foreach (var pose in poses)
                if (pose.role == cover.Rule.roleId) nextSlot = Mathf.Max(nextSlot, pose.slot + 1);
            foreach (var pair in cellsByTile)
            {
                Vector3 center = surfaces[pair.Key];
                int tileSeed;
                unchecked { tileSeed = (seed * 31 + pair.Key.Q) * 31 + pair.Key.R; }
                int limit = tier == 1 ? 1 : 3;
                for (int attempt = 0; attempt < limit; attempt++)
                {
                    bool hasDetail = attempt > 0 || occupied.Contains(pair.Key);
                    if (hasDetail && (tier == 1 || EstimateCoverage(pair.Value, poses) >= profile.minimumTileCoverage)) break;
                    Vector2 target = PickGroundDetail(pair.Value, center, poses);
                    var tile = new DioramaPlan.Surface { cells = pair.Value, minX = target.x, minZ = target.y };
                    int count = poses.Count;
                    poses = DioramaPlan.Place(tile, new[] { detail }, new[] { cover.Variants }, tier, tileSeed + attempt, poses, fits);
                    if (poses.Count == count) break;
                    poses[count].role = cover.Rule.roleId;
                    poses[count].slot = nextSlot++;
                }
            }
            return poses;
        }

        private static float EstimateCoverage(List<DioramaPlan.Cell> cells, List<DioramaPlan.Prop> poses)
        {
            int covered = 0;
            int sampled = 0;
            for (int index = 0; index < cells.Count; index += 4)
            {
                DioramaPlan.Cell cell = cells[index];
                sampled++;
                foreach (var pose in poses)
                {
                    float x = cell.x - pose.x;
                    float z = cell.z - pose.z;
                    if (x * x + z * z > pose.visualRadius * pose.visualRadius) continue;
                    covered++;
                    break;
                }
            }
            return sampled > 0 ? (float)covered / sampled : 0f;
        }

        private static Vector2 PickGroundDetail(List<DioramaPlan.Cell> cells, Vector3 center, List<DioramaPlan.Prop> poses)
        {
            Vector2 target = new Vector2(center.x, center.z);
            float best = float.NegativeInfinity;
            foreach (var cell in cells)
            {
                float distanceToCenter = Vector2.Distance(new Vector2(cell.x, cell.z), new Vector2(center.x, center.z));
                if (cell.edge < .22f || distanceToCenter > .74f) continue;
                float available = .65f;
                foreach (var pose in poses)
                    available = Mathf.Min(available, (float)DioramaPlan.Dist(cell.x, cell.z, pose.x, pose.z) - pose.visualRadius);
                float score = available - distanceToCenter * .42f;
                if (score <= best) continue;
                best = score;
                target = new Vector2(cell.x, cell.z);
            }
            return target;
        }

        private static DioramaRule[] GetRules(BiomeLayoutProfile profile, PreparedBiomeLayer[] layers, int tier, int tileCount)
        {
            var rules = Array.ConvertAll(layers, layer => layer.Rule);
            if (tier == 1)
            {
                if (tileCount == 2 && Array.Exists(rules, rule => rule.roleId != profile.tileCoverRole && rule.count1 > 0))
                {
                    int cover = Array.FindIndex(rules, rule => rule.roleId == profile.tileCoverRole);
                    if (cover >= 0) rules[cover] = rules[cover].CopyForCount(0);
                }
                return rules;
            }
            if (tier == 10 || tileCount == tier) return rules;

            // Grow the prop budgets continuously between the two authored palettes.
            // Keep the current palette's silhouette and measurements until the next tier.
            int nextTier = tier == 3 ? 6 : 10;
            float growth = Mathf.InverseLerp(tier, nextTier, tileCount);
            for (int index = 0; index < rules.Length; index++)
            {
                if (layers[index].Variants.Length == 0) continue;
                BiomePropTier next = profile.layers[index].GetTier(nextTier);
                int count = Mathf.RoundToInt(Mathf.Lerp(rules[index].count1, next.enabled ? next.count : 0, growth));
                rules[index] = rules[index].CopyForCount(count);
            }
            return rules;
        }

        private static Dictionary<HexCoordinates, Vector3> GetTileSurfaces(Dictionary<HexCoordinates, GameObject> tiles)
        {
            var surfaces = new Dictionary<HexCoordinates, Vector3>();
            foreach (var pair in tiles)
            {
                var (height, _, _) = HexBiomeClusterConnector.GetTileHeightLevels(pair.Value);
                surfaces.Add(pair.Key, HexMetrics.HexToWorldPosition(pair.Key, height));
            }
            return surfaces;
        }

        private static DioramaPlan.Surface Sample(Dictionary<HexCoordinates, Vector3> surfaces, float corridorWidth,
            out Dictionary<HexCoordinates, List<DioramaPlan.Cell>> cellsByTile, out Dictionary<Vector2, float> decorClearance)
        {
            var cells = new List<DioramaPlan.Cell>();
            cellsByTile = new Dictionary<HexCoordinates, List<DioramaPlan.Cell>>();
            decorClearance = new Dictionary<Vector2, float>();
            var bounds = new Bounds();
            bool first = true;
            float halfWidth = corridorWidth * (surfaces.Count < 3 ? .35f : .5f);
            HexCoordinates clearing = PickClearing(surfaces);
            var exitsByTile = ConnectClearings(surfaces, clearing);

            foreach (var pair in surfaces)
            {
                var center = new Vector2(pair.Value.x, pair.Value.z);
                var waypoint = center + new Vector2(.28f, -.23f);
                var tileCells = new List<DioramaPlan.Cell>();
                cellsByTile.Add(pair.Key, tileCells);
                var outerEdges = new List<Vector2>();
                for (int direction = 0; direction < 6; direction++)
                {
                    HexCoordinates neighbor = pair.Key.GetNeighbor(direction);
                    if (surfaces.TryGetValue(neighbor, out var top) && Mathf.Abs(top.y - pair.Value.y) < .03f) continue;
                    Vector3 across = HexMetrics.HexToWorldPosition(neighbor) - pair.Value;
                    outerEdges.Add(new Vector2(across.x, across.z).normalized);
                }
                int range = Mathf.CeilToInt(HexMetrics.OuterRadius / GridStep);
                for (int dx = -range; dx <= range; dx++)
                for (int dz = -range; dz <= range; dz++)
                {
                    var offset = new Vector2(dx * GridStep, dz * GridStep);
                    if (!HexHabitatSpawner.IsPointInHexagon(offset, HexMetrics.InnerRadius - .02f)) continue;
                    var point = center + offset;
                    float edge = float.PositiveInfinity;
                    foreach (Vector2 normal in outerEdges)
                        edge = Mathf.Min(edge, HexMetrics.InnerRadius - Vector2.Dot(normal, offset));
                    float free = Vector2.Distance(point, waypoint) - (pair.Key == clearing ? halfWidth * 1.25f : halfWidth);
                    foreach (Vector2 exit in exitsByTile[pair.Key])
                        free = Mathf.Min(free, DistanceToSegment(point, waypoint, (center + exit) * .5f) - halfWidth);
                    decorClearance.Add(point, free);
                    var cell = new DioramaPlan.Cell { x = point.x, z = point.y, groundY = pair.Value.y, edge = edge };
                    cells.Add(cell);
                    tileCells.Add(cell);
                    var worldPoint = new Vector3(point.x, pair.Value.y, point.y);
                    if (first) { bounds = new Bounds(worldPoint, Vector3.zero); first = false; }
                    else bounds.Encapsulate(worldPoint);
                }
            }
            return new DioramaPlan.Surface
            {
                cells = cells, minX = bounds.min.x, minZ = bounds.min.z, width = bounds.size.x, length = bounds.size.z
            };
        }

        // A connected route needs only one link into each tile. A third link in a triangle
        // would reserve another strip through the decoration without opening another clearing.
        private static Dictionary<HexCoordinates, List<Vector2>> ConnectClearings(
            Dictionary<HexCoordinates, Vector3> surfaces, HexCoordinates clearing)
        {
            var exits = new Dictionary<HexCoordinates, List<Vector2>>();
            var remaining = new HashSet<HexCoordinates>(surfaces.Keys);
            var pending = new Queue<HexCoordinates>();
            var seeds = new List<HexCoordinates> { clearing };
            seeds.AddRange(surfaces.Keys);
            foreach (HexCoordinates seed in seeds)
            {
                if (!remaining.Remove(seed)) continue;
                exits.Add(seed, new List<Vector2>());
                pending.Enqueue(seed);
                while (pending.Count > 0)
                {
                    HexCoordinates hex = pending.Dequeue();
                    for (int direction = 0; direction < 6; direction++)
                    {
                        HexCoordinates neighbor = hex.GetNeighbor(direction);
                        if (!remaining.Remove(neighbor)) continue;
                        Vector3 from = surfaces[hex], to = surfaces[neighbor];
                        exits[hex].Add(new Vector2(to.x, to.z));
                        exits.Add(neighbor, new List<Vector2> { new Vector2(from.x, from.z) });
                        pending.Enqueue(neighbor);
                    }
                }
            }
            return exits;
        }

        private static HexCoordinates PickClearing(Dictionary<HexCoordinates, Vector3> surfaces)
        {
            Vector3 center = Vector3.zero;
            foreach (Vector3 position in surfaces.Values) center += position;
            center /= surfaces.Count;
            center += new Vector3(.42f, 0f, -.48f);
            HexCoordinates clearing = default;
            float best = float.PositiveInfinity;
            foreach (var pair in surfaces)
            {
                float distance = (new Vector2(pair.Value.x - center.x, pair.Value.z - center.z)).sqrMagnitude;
                if (distance >= best) continue;
                clearing = pair.Key;
                best = distance;
            }
            return clearing;
        }

        private static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
        {
            Vector2 axis = end - start;
            return Vector2.Distance(point, start + axis * Mathf.Clamp01(Vector2.Dot(point - start, axis) / axis.sqrMagnitude));
        }

        private static void Remove(Dictionary<HexCoordinates, GameObject> roots)
        {
            foreach (var pair in roots)
            {
                if (pair.Value != null)
                {
                    pair.Value.SetActive(false);
                    // Detach now so obstacle scans cannot see props pending end-of-frame destruction.
                    pair.Value.transform.SetParent(null);
                    if (Application.isPlaying) UnityEngine.Object.Destroy(pair.Value);
                    else UnityEngine.Object.DestroyImmediate(pair.Value);
                }
                AnimalObstacleScanner.InvalidateObstacleCache(pair.Key);
            }
        }
    }
}
