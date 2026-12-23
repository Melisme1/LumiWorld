using System.Collections;
using System.Collections.Generic;
using LumiWorld.Acs.Thermal;
using UnityEngine;
using UnityEngine.Rendering;
using Layer = LumiWorld.Acs.Island4FrostVfxVisuals.Layer;

namespace LumiWorld.Acs
{
    public sealed class Island4FrostVfxManager : MonoBehaviour
    {
        private sealed class Ice
        {
            public Transform root;
            public Transform visual;
            public Vector3 scale;
            public float age;
            public bool ended;
            public GameObject meltTile;

            public void FinishGrowth()
            {
                if (visual != null && age < GrowthTime) visual.localScale = scale;
                age = GrowthTime;
            }
        }

        private sealed class Aura
        {
            public Transform root;
            public MeshRenderer rim;
            public ParticleSystemRenderer sparks;
            public bool warm;
            public float intensity;
            public float target;
            public float delay;
        }

        private const float GrowthTime = .45f;
        private const float FallTime = .38f;
        private const float FractureTime = .14f;
        private static Island4FrostVfxManager active;
        private DisasterRuntimeManager manager;
        private Island4FrostVfxVisuals visuals;
        private HexWorldGenerator world;
        private readonly Dictionary<HexCoordinates, Ice> ice = new();
        private readonly Dictionary<HexCoordinates, Aura> auras = new();
        private readonly List<HexCoordinates> expired = new();
        private readonly List<GameObject> tiles = new();
        private float refreshIn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => active = null;

        public static void AttachWhenReady(DisasterRuntimeManager source)
        {
            if (source == null || !Application.isPlaying || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return;
            if (active != null)
            {
                if (active.manager == source) return;
                active.Unbind();
                Destroy(active.gameObject);
            }

            var shader = Resources.Load<Shader>("VFX/LumiWorld_FrostveilVfx");
            if (shader == null || !shader.isSupported) return;
            active = new GameObject(nameof(Island4FrostVfxManager)).AddComponent<Island4FrostVfxManager>();
            active.visuals = new Island4FrostVfxVisuals(shader);
            active.Bind(source);
        }

        private void Bind(DisasterRuntimeManager source)
        {
            manager = source;
            world = FindAnyObjectByType<HexWorldGenerator>();
            manager.FrostIceBlockSpawned += Spawn;
            manager.FrostIceBlockMelted += Melt;
            manager.TileChillStateChanged += ThermalChanged;
            manager.ThermalWarmthApplied += Warm;
            manager.DisasterEnded += Ended;

            var blocks = new List<HexCoordinates>();
            manager.FillActiveFrostIceBlocks(blocks);
            foreach (var hex in blocks)
            {
                if (world == null || !world.MapTiles.TryGetValue(hex, out var tile)) continue;
                manager.TryGetFrostIceVisual(hex, out var visual);
                Spawn(hex, tile, visual, true);
            }
            RestoreAuras();
        }

        private void RestoreAuras()
        {
            manager.FillChilledTiles(tiles);
            foreach (var tile in tiles) RefreshTile(tile);
            manager.FillWarmthShieldedTiles(tiles);
            foreach (var tile in tiles) RefreshTile(tile);
            tiles.Clear();
        }

        private void Start()
        {
            // DisasterRuntimeManager attaches us before it imports shield-only save records.
            if (manager != null) RestoreAuras();
        }

        private void RefreshTile(GameObject tile)
        {
            if (tile == null || !tile.TryGetComponent<HexTileInfo>(out var info)) return;
            manager.TryGetTileThermalSnapshot(info.coordinates, out var snapshot);
            ThermalChanged(info.coordinates, tile, snapshot);
        }

        private static Vector3 Surface(GameObject tile)
        {
            Vector3 position = tile.transform.position;
            position.y = HexBiomeClusterConnector.GetTileHeightLevels(tile).topY + .035f;
            return position;
        }

        private Transform CreateRoot(string label, GameObject tile)
        {
            var root = new GameObject(label).transform;
            root.SetParent(transform, false);
            root.position = Surface(tile);
            return root;
        }

        private void Spawn(HexCoordinates hex, GameObject tile, GameObject visual, bool restored)
        {
            if (tile == null) return;
            RemoveIce(hex);
            var block = new Ice
            {
                root = CreateRoot("IceFoot", tile),
                visual = visual != null ? visual.transform : null,
                scale = visual != null ? visual.transform.localScale : Vector3.one,
                age = restored ? GrowthTime : 0f
            };
            ice.Add(hex, block);
            visuals.Ambient(block.root, Layer.Mist, .7f);
            visuals.Ambient(block.root, Layer.Snow, .79f);
            if (restored) return;

            Grow(block);
            var burst = CreateRoot("IceEmerge", tile);
            visuals.IceBurst(burst, false);
            Destroy(burst.gameObject, .56f);
        }

        private static void Grow(Ice block)
        {
            if (block.visual == null) return;
            float t = block.age / GrowthTime;
            float height = t < .76f ? Mathf.SmoothStep(.035f, 1.045f, t / .76f)
                                    : Mathf.SmoothStep(1.045f, 1f, (t - .76f) / .24f);
            float width = Mathf.SmoothStep(.53f, 1f, t / .84f);
            block.visual.localScale = Vector3.Scale(block.scale, new Vector3(width, height, width));
        }

        private void Ended(DisasterInstance instance)
        {
            // Ended, Melt and Warm fire synchronously. Keep the outgoing mesh available
            // through the cast, then flush any non-card removals in LateUpdate.
            if (instance != null && DisasterRuntimeManager.IsFrostIceInstance(instance.instanceId)
                && ice.TryGetValue(instance.origin, out var block))
                block.ended = true;
        }

        private void RemoveIce(HexCoordinates hex)
        {
            if (!ice.Remove(hex, out var block)) return;
            block.FinishGrowth();
            if (block.root != null) Destroy(block.root.gameObject);
        }

        private void Melt(HexCoordinates hex, GameObject tile)
        {
            // A standalone melt is resolved after the synchronous card event, if any.
            if (!ice.TryGetValue(hex, out var block))
                ice.Add(hex, block = new Ice());
            block.ended = true;
            block.meltTile = tile;
        }

        private void PlayMelt(GameObject tile)
        {
            if (tile == null) return;
            var root = CreateRoot("IceMelt", tile);
            visuals.IceBurst(root, true);
            StartCoroutine(Wave(root, new[] { visuals.Ground(root) }, Layer.Melt, 1.09f, .85f));
        }

        private void ThermalChanged(HexCoordinates hex, GameObject tile, TileThermalSnapshot snapshot)
        {
            bool warm = snapshot.IsWarmthShielded;
            bool visible = tile != null && (warm || snapshot.IsChilled);
            auras.TryGetValue(hex, out var aura);
            if (aura != null && (!visible || aura.warm != warm))
            {
                aura.target = 0f;
                if (!visible) return;
                auras.Remove(hex);
                StartCoroutine(FadePrevious(aura));
                aura = null;
            }
            if (!visible) return;
            if (aura == null)
            {
                var root = CreateRoot(warm ? "WarmthShield" : "ChillAura", tile);
                aura = new Aura
                {
                    root = root,
                    warm = warm,
                    rim = visuals.Ground(root),
                    sparks = visuals.Ambient(root, warm ? Layer.Ember : Layer.Snow, .94f)
                };
                auras.Add(hex, aura);
                PaintAura(aura);
            }
            aura.target = warm ? 1f : snapshot.ChillIntensity;
        }

        private void PaintAura(Aura aura)
        {
            visuals.Paint(aura.rim, aura.warm ? Layer.Shield : Layer.Chill, aura.intensity * .88f);
            visuals.Paint(aura.sparks, aura.warm ? Layer.Ember : Layer.Snow, aura.intensity);
        }

        private IEnumerator FadePrevious(Aura aura)
        {
            while (aura.intensity > 0f)
            {
                aura.intensity = Mathf.MoveTowards(aura.intensity, 0, Time.deltaTime * 4f);
                PaintAura(aura);
                yield return null;
            }
            Destroy(aura.root.gameObject);
        }

        private void Warm(HexCoordinates origin, GameObject tile, IReadOnlyList<GameObject> warmed,
            bool meltedIce, float shieldSeconds)
        {
            if (tile == null) return;
            var root = CreateRoot("HearthPulse", tile);
            MeshRenderer shell = null;
            if (meltedIce && ice.TryGetValue(origin, out var block))
            {
                shell = visuals.IceShell(root, block.visual);
                RemoveIce(origin);
            }
            float impact = shell != null ? FallTime + FractureTime : FallTime;
            float reach = HexMetrics.OuterRadius;
            var patches = new List<MeshRenderer>(warmed.Count);
            foreach (var target in warmed)
            {
                if (target == null) continue;
                // Rebuilding cold coverage can coalesce the per-tile change notifications.
                RefreshTile(target);
                var patch = visuals.Ground(root);
                patch.enabled = false;
                patch.transform.position = Surface(target) + Vector3.up * .012f;
                patches.Add(patch);
                float distance = DistanceXZ(root.position, patch.transform.position);
                reach = Mathf.Max(reach, distance + HexMetrics.OuterRadius);
                if (target.TryGetComponent<HexTileInfo>(out var info)
                    && auras.TryGetValue(info.coordinates, out var shield) && shield.warm && shield.intensity == 0)
                    shield.delay = impact + Mathf.Min(distance * .12f, .48f);
            }
            StartCoroutine(Strike(root, patches, reach, shell, meltedIce, impact));
        }

        private IEnumerator Strike(Transform root, List<MeshRenderer> patches, float reach,
            MeshRenderer shell, bool meltedIce, float impact)
        {
            var beam = visuals.HeatRay(root);
            var flare = visuals.Ground(root);
            float height = shell != null ? Mathf.Max(.1f, (shell.bounds.max.y - root.position.y) * .85f) : .12f;
            var scale = shell != null ? shell.transform.localScale : Vector3.one;
            for (float age = 0; age < impact; age += Time.deltaTime)
            {
                float fall = Mathf.Clamp01(age / FallTime);
                float heat = Mathf.Clamp01((age - FallTime) / FractureTime);
                float tip = Mathf.Lerp(4.35f, height, fall) - heat * height * .24f;
                visuals.AnimateRay(beam, flare, tip, age, 1f + .34f * heat, 1f);
                if (shell != null)
                {
                    shell.transform.localScale = Vector3.Scale(scale, new Vector3(1, 1 - heat * .24f, 1));
                    visuals.Paint(shell, Layer.Fissure, heat, new Vector4(root.position.x, root.position.z, 1, heat));
                }
                yield return null;
            }
            if (shell != null) Destroy(shell.gameObject);
            if (meltedIce) visuals.IceBurst(root, true, withMist: false);
            visuals.Steam(root, meltedIce);
            foreach (var patch in patches)
            {
                patch.enabled = true;
                float distance = DistanceXZ(root.position, patch.transform.position);
                visuals.Sparks(patch.transform, .62f * distance / reach, distance < .01f);
            }
            StartCoroutine(Wave(root, patches, Layer.Pulse, reach, 1.22f));
            var ring = visuals.Ground(root);
            ring.transform.localPosition = Vector3.up * .085f;
            for (float age = 0; age < .78f; age += Time.deltaTime)
            {
                float t = age / .78f;
                float tail = 1f - Mathf.SmoothStep(0, 1, age / .4f);
                visuals.AnimateRay(beam, flare, .1f + .57f * height * Mathf.Max(0, 1 - age / .1f),
                    impact + age, 1.45f * tail, tail);
                ring.transform.localScale = Vector3.one * (.51f + 2.1f * t * (2f - t));
                visuals.Paint(ring, Layer.VaporRing, 1f - t, new Vector4(0, 0, 0, t));
                yield return null;
            }
            ring.enabled = false;
        }

        private static float DistanceXZ(Vector3 a, Vector3 b)
        {
            return new Vector2(a.x - b.x, a.z - b.z).magnitude;
        }

        private IEnumerator Wave(Transform root, IReadOnlyList<MeshRenderer> patches, Layer layer,
            float reach, float duration)
        {
            var silk = layer == Layer.Pulse ? visuals.Silk(root) : null;
            for (float age = 0; age < duration; age += Time.deltaTime)
            {
                float progress = age / duration;
                var wave = new Vector4(root.position.x, root.position.z, reach, progress);
                foreach (var patch in patches) visuals.Paint(patch, layer, 1, wave);
                visuals.AnimateSilk(silk, progress);
                yield return null;
            }
            Destroy(root.gameObject);
        }

        private void LateUpdate()
        {
            if (manager == null)
            {
                Destroy(gameObject);
                return;
            }

            // Re-anchor after terrain replacement without inspecting tile meshes on every frame.
            refreshIn -= Time.deltaTime;
            bool refresh = refreshIn <= 0f;
            if (refresh) refreshIn = .5f;

            foreach (var pair in ice)
            {
                var block = pair.Value;
                if (block.ended)
                {
                    PlayMelt(block.meltTile);
                    expired.Add(pair.Key);
                    continue;
                }
                if (block.age < GrowthTime)
                {
                    if (block.age + Time.deltaTime >= GrowthTime) block.FinishGrowth();
                    else
                    {
                        block.age += Time.deltaTime;
                        Grow(block);
                    }
                }
                if (refresh) Anchor(block.root, pair.Key);
            }
            foreach (var hex in expired) RemoveIce(hex);
            expired.Clear();
            foreach (var pair in auras)
            {
                var aura = pair.Value;
                if (refresh && !Anchor(aura.root, pair.Key)) aura.target = 0f;
                if (aura.delay > 0 && aura.target > 0)
                {
                    aura.delay -= Time.deltaTime;
                    continue;
                }
                if (aura.intensity != aura.target)
                {
                    aura.intensity = Mathf.MoveTowards(aura.intensity, aura.target, Time.deltaTime * 3f);
                    PaintAura(aura);
                }
                if (aura.intensity == 0f && aura.target == 0f)
                {
                    Destroy(aura.root.gameObject);
                    expired.Add(pair.Key);
                }
            }
            foreach (var hex in expired) auras.Remove(hex);
            expired.Clear();
        }

        private bool Anchor(Transform root, HexCoordinates hex)
        {
            if (world == null || !world.MapTiles.TryGetValue(hex, out var tile) || tile == null) return false;
            root.position = Surface(tile);
            return true;
        }

        public static void ClearAllActive()
        {
            if (active != null) active.Clear();
        }

        private void Clear()
        {
            StopAllCoroutines();
            foreach (var block in ice.Values) block.FinishGrowth();
            ice.Clear();
            auras.Clear();
            foreach (Transform child in transform)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }

        private void Unbind()
        {
            if (manager == null) return;
            manager.FrostIceBlockSpawned -= Spawn;
            manager.FrostIceBlockMelted -= Melt;
            manager.TileChillStateChanged -= ThermalChanged;
            manager.ThermalWarmthApplied -= Warm;
            manager.DisasterEnded -= Ended;
            manager = null;
            Clear();
        }

        private void OnDestroy()
        {
            Unbind();
            visuals?.Release();
            if (active == this) active = null;
        }
    }
}
