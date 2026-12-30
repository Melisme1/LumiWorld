using System;
using System.Collections.Generic;
using UnityEngine;

namespace LumiWorld.Acs
{
    // Distance to the union of pointy-top hexes, in world units. Water only needs
    // the exterior distance. Taking the minimum also handles coves and islands joining.
    internal sealed class IslandShoreline : IDisposable
    {
        private const int Density = 10;
        private const float Reach = 6f;
        private const int Padding = 9;
        private readonly HashSet<HexCoordinates> occupied = new HashSet<HexCoordinates>();
        private readonly Vector4[] ripples = new Vector4[8];
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly Renderer ocean;
        private readonly Func<ICollection<HexCoordinates>> land; // null while there is no world
        private Texture2D field;
        private byte[] pixels;
        private byte[] stamp;
        private int radius, density, cursor;
        private Vector4 mapping;
        private double nextCheck;

        public IslandShoreline(Renderer ocean, HexWorldGenerator world)
            : this(ocean, () => world ? world.MapTiles.Keys : null) { }

        // Any set of hexes can have a coast, e.g. the small island on the splash screen.
        public IslandShoreline(Renderer ocean, Func<ICollection<HexCoordinates>> land)
        {
            this.ocean = ocean;
            this.land = land;
        }

        public void Update(double seconds)
        {
            if (!ocean) return;
            var tiles = land();
            if (tiles == null) return;
            if (tiles.Count == occupied.Count && seconds < nextCheck) return;
            nextCheck = seconds + .25;
            if (tiles.Count == occupied.Count && occupied.SetEquals(tiles)) return;

            Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
            bool animate = occupied.Count > 0;
            foreach (var hex in tiles)
            {
                var p = HexMetrics.HexToWorldPosition(hex);
                var xz = new Vector2(p.x, p.z);
                low = Vector2.Min(low, xz);
                high = Vector2.Max(high, xz);
                if (animate && !occupied.Contains(hex))
                    ripples[cursor++ % ripples.Length] = new Vector4(p.x, p.z, (float)seconds, 1);
            }
            occupied.Clear();
            occupied.UnionWith(tiles);
            if (tiles.Count > 0)
            {
                var size = high - low + Vector2.one * (2 * Padding);
                int limit = Mathf.Min(4096, SystemInfo.maxTextureSize);
                int scale = Mathf.Min(Density, Mathf.FloorToInt(limit / Mathf.Max(size.x, size.y)));
                if (scale > 0) Rebuild(low - Vector2.one * Padding, size, scale);
                else mapping = Vector4.zero;
            }
            else mapping = Vector4.zero;
            Bind();
        }

        private void Rebuild(Vector2 origin, Vector2 size, int scale)
        {
            int width = Mathf.CeilToInt(size.x * scale);
            int height = Mathf.CeilToInt(size.y * scale);
            if (!field || field.width != width || field.height != height)
            {
                Release(field);
                field = new Texture2D(width, height, TextureFormat.R8, false, true)
                {
                    name = "Runtime coastline", wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
                };
                pixels = new byte[width * height];
            }
            if (scale != density) BuildStamp(scale);
            Array.Fill(pixels, byte.MaxValue);
            int side = 2 * radius + 1;
            foreach (var hex in occupied)
            {
                var p = HexMetrics.HexToWorldPosition(hex);
                int x0 = Mathf.RoundToInt((p.x - origin.x) * scale) - radius;
                int y0 = Mathf.RoundToInt((p.z - origin.y) * scale) - radius;
                for (int y = 0; y < side; ++y)
                {
                    int offset = (y0 + y) * width + x0;
                    for (int x = 0; x < side; ++x)
                    {
                        byte value = stamp[y * side + x];
                        if (value < pixels[offset + x]) pixels[offset + x] = value;
                    }
                }
            }
            field.LoadRawTextureData(pixels);
            field.Apply(false, false);
            mapping = new Vector4(origin.x - .5f / scale, origin.y - .5f / scale,
                (float)scale / width, (float)scale / height);
        }

        private void BuildStamp(int scale)
        {
            density = scale;
            radius = Mathf.CeilToInt((Reach + HexMetrics.OuterRadius) * scale);
            int side = 2 * radius + 1;
            stamp = new byte[side * side];
            for (int y = -radius; y <= radius; y++)
            for (int x = -radius; x <= radius; x++)
            {
                // Fold onto the nearest vertical face, then clamp to its segment.
                float a = Mathf.Abs(x) / (float)scale, b = Mathf.Abs(y) / (float)scale;
                if (b > a * .57735027f)
                    (a, b) = (.5f * a + .8660254f * b, Mathf.Abs(.8660254f * a - .5f * b));
                float dx = Mathf.Max(0, a - HexMetrics.InnerRadius);
                float dz = Mathf.Max(0, b - HexMetrics.OuterRadius * .5f);
                float distance = Mathf.Sqrt(dx * dx + dz * dz);
                stamp[(y + radius) * side + x + radius] = (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(distance / Reach));
            }
        }

        private void Bind()
        {
            ocean.GetPropertyBlock(block);
            block.SetTexture("_LumiCoast", mapping.z > 0 && field ? field : Texture2D.whiteTexture);
            block.SetVector("_LumiCoastUV", mapping);
            block.SetVectorArray("_LumiRipples", ripples);
            ocean.SetPropertyBlock(block);
        }

        public void Dispose()
        {
            if (ocean)
            {
                mapping = Vector4.zero;
                Array.Clear(ripples, 0, ripples.Length);
                Bind();
            }
            Release(field);
        }

        private static void Release(Texture2D texture)
        {
            if (!texture) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(texture);
            else UnityEngine.Object.DestroyImmediate(texture); // editor previews
        }
    }
}
