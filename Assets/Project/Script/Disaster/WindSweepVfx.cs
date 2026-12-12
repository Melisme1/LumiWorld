using UnityEngine;
using UnityEngine.Rendering;

namespace LumiWorld.Acs
{
    // World-space ribbons stay outside the tile hierarchy so bounds and click tests cannot include the FX.
    internal sealed class WindSweepVfx : MonoBehaviour
    {
        private readonly LineRenderer[] ribbons = new LineRenderer[3];
        private TileDisasterState owner;
        private bool storm;
        private float elapsed;
        private Material material;

        internal static void Show(GameObject tile, bool sandstorm)
        {
            if (!Application.isPlaying || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            var root = new GameObject(sandstorm ? "Sandstorm" : "Wind Sweep");
            var (height, _, _) = HexBiomeClusterConnector.GetTileHeightLevels(tile);
            var pos = tile.transform.position;
            root.transform.position = new Vector3(pos.x, height + .12f, pos.z);
            var fx = root.AddComponent<WindSweepVfx>();
            fx.owner = tile.GetComponent<TileDisasterState>();
            fx.storm = sandstorm;
            fx.material = new Material(shader);
            for (int i = 0; i < fx.ribbons.Length; i++)
            {
                var line = new GameObject("Gust").AddComponent<LineRenderer>();
                line.transform.SetParent(root.transform, false);
                line.sharedMaterial = fx.material;
                line.useWorldSpace = false;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.numCapVertices = 3;
                line.positionCount = 22;
                line.widthCurve = new AnimationCurve(new Keyframe(0, 0), new Keyframe(.55f, 1), new Keyframe(1, 0));
                fx.ribbons[i] = line;
            }
        }

        private void Update()
        {
            if (owner == null || (storm ? !owner.Has(DisasterKind.Sandstorm) : elapsed >= .85f))
            {
                Destroy(gameObject);
                return;
            }
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / .85f);
            for (int i = 0; i < ribbons.Length; i++)
            {
                var line = ribbons[i];
                line.widthMultiplier = storm ? .085f : .095f * Mathf.Sin(t * Mathf.PI);
                line.startColor = storm ? new Color(1f, .52f, .1f, .35f) : new Color(.3f, .94f, 1f, .7f);
                line.endColor = storm ? new Color(1f, .82f, .37f, .9f) : Color.white;
                for (int p = 0; p < line.positionCount; p++)
                {
                    float u = p / (line.positionCount - 1f);
                    float a = elapsed * 4f + i * 2.1f + u * 3.5f;
                    var point = storm
                        ? new Vector3(.86f * Mathf.Cos(a), .17f * i + .2f * u, .86f * Mathf.Sin(a))
                        : new Vector3(2.6f * t + 1.25f * u - 1.92f, .13f * i + .18f * u, .23f * (i - 1) + .12f * Mathf.Sin(a));
                    line.SetPosition(p, point);
                }
            }
        }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
        }
    }
}
