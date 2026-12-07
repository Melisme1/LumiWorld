using UnityEngine;

/// <summary>
/// Bộ sinh tài nguyên đồ họa 2D độ phân giải cao (High-Res Procedural Storybook Art)
/// cho RunnerMinigameView (cả chế độ Khủng Long trên cạn & Jetpack Thú Bay trên trời):
/// - Nền bầu trời chuyển sắc, các dải đồi/rừng/biển mây parallax lặp vô tận mượt mà.
/// - Chướng ngại vật sắc nét có viền tối storybook, đổ bóng khối, highlight và chi tiết tự nhiên.
/// - Phụ kiện Jetpack, quầng sáng SoftGlow, hạt bụi DustPuff và vệt gió SpeedStreak.
/// </summary>
public static class RunnerProceduralSprites
{
    private static Texture2D groundSkyTex;
    private static Texture2D skyModeSkyTex;
    private static Texture2D groundFarRidgeTex;
    private static Texture2D groundMidHillsTex;
    private static Texture2D skyFarRidgeTex;
    private static Texture2D skyMidCloudsTex;
    private static Texture2D groundFloorTex;
    private static Texture2D skyFloorTex;

    private static Sprite fluffyCloudSprite;
    private static Sprite flowerTuftSprite;
    private static Sprite mossyRockSprite;
    private static Sprite tallSpireSprite;
    private static Sprite flowerBushSprite;
    private static Sprite mossyLogSprite;
    private static Sprite rollingBoulderSprite;
    private static Sprite hoppingShroomSprite;
    private static Sprite skySwooperSprite;
    private static Sprite stormCloudSprite;
    private static Sprite highBranchSprite;
    private static Sprite zapperBeamSprite;
    private static Sprite zapperAuraSprite;
    private static Sprite skyMissileSprite;
    private static Sprite jetpackGearSprite;
    private static Sprite softGlowSprite;
    private static Sprite dustPuffSprite;
    private static Sprite speedStreakSprite;
    private static Sprite edgeVignetteSprite;

    public static Texture2D GroundSkyTex => groundSkyTex ??= CreateVerticalGradientTex(4, 256,
        new Color(0.56f, 0.85f, 0.96f, 1f),
        new Color(0.82f, 0.95f, 0.93f, 1f),
        new Color(0.98f, 0.97f, 0.88f, 1f));

    public static Texture2D SkyModeSkyTex => skyModeSkyTex ??= CreateVerticalGradientTex(4, 256,
        new Color(0.24f, 0.56f, 0.88f, 1f),
        new Color(0.50f, 0.80f, 0.97f, 1f),
        new Color(0.96f, 0.92f, 0.84f, 1f));

    public static Texture2D GroundFarRidgeTex => groundFarRidgeTex ??= CreateSeamlessHillTex(512, 160,
        new Color(0.52f, 0.77f, 0.68f, 0.82f),
        new Color(0.68f, 0.88f, 0.76f, 0.92f),
        ampA: 34f, ampB: 16f, baseH: 72f, addPines: true);

    public static Texture2D GroundMidHillsTex => groundMidHillsTex ??= CreateSeamlessHillTex(512, 136,
        new Color(0.38f, 0.66f, 0.44f, 0.95f),
        new Color(0.54f, 0.80f, 0.48f, 1f),
        ampA: 24f, ampB: 12f, baseH: 52f, addPines: false);

    public static Texture2D SkyFarRidgeTex => skyFarRidgeTex ??= CreateSeamlessCloudBankTex(512, 150,
        new Color(0.76f, 0.89f, 0.98f, 0.65f),
        new Color(0.96f, 0.98f, 1f, 0.85f),
        baseH: 60f, bumpScale: 26f);

    public static Texture2D SkyMidCloudsTex => skyMidCloudsTex ??= CreateSeamlessCloudBankTex(512, 128,
        new Color(0.84f, 0.93f, 0.99f, 0.82f),
        new Color(1f, 1f, 1f, 0.95f),
        baseH: 48f, bumpScale: 20f);

    public static Texture2D GroundFloorTex => groundFloorTex ??= CreateGroundFloorTex(256, 80);
    public static Texture2D SkyFloorTex => skyFloorTex ??= CreateSkyFloorTex(256, 80);

    public static Sprite FluffyCloud => fluffyCloudSprite ??= CreateFluffyCloudSprite(256, 112);
    public static Sprite FlowerTuft => flowerTuftSprite ??= CreateFlowerTuftSprite(96, 64);
    public static Sprite MossyRock => mossyRockSprite ??= CreateMossyRockSprite(128, 128);
    public static Sprite TallSpire => tallSpireSprite ??= CreateTallSpireSprite(128, 176);
    public static Sprite FlowerBush => flowerBushSprite ??= CreateFlowerBushSprite(160, 128);
    public static Sprite MossyLog => mossyLogSprite ??= CreateMossyLogSprite(192, 112);
    public static Sprite RollingBoulder => rollingBoulderSprite ??= CreateRollingBoulderSprite(128, 128);
    public static Sprite HoppingShroom => hoppingShroomSprite ??= CreateHoppingShroomSprite(128, 128);
    public static Sprite SkySwooper => skySwooperSprite ??= CreateSkySwooperSprite(144, 96);
    public static Sprite StormCloud => stormCloudSprite ??= CreateStormCloudSprite(192, 128);
    public static Sprite HighBranch => highBranchSprite ??= CreateHighBranchSprite(160, 160);
    public static Sprite ZapperBeam => zapperBeamSprite ??= CreateZapperBeamSprite(256, 64);
    public static Sprite ZapperAura => zapperAuraSprite ??= CreateZapperAuraSprite(256, 64);
    public static Sprite SkyMissile => skyMissileSprite ??= CreateSkyMissileSprite(192, 72);
    public static Sprite JetpackGear => jetpackGearSprite ??= CreateJetpackGearSprite(96, 96);
    public static Sprite SoftGlow => softGlowSprite ??= CreateSoftGlowSprite(96, 96);
    public static Sprite DustPuff => dustPuffSprite ??= CreateDustPuffSprite(64, 64);
    public static Sprite SpeedStreak => speedStreakSprite ??= CreateSpeedStreakSprite(128, 24);
    public static Sprite EdgeVignette => edgeVignetteSprite ??= CreateEdgeVignetteSprite(128, 128);

    public static void EnsureLoaded()
    {
        _ = GroundSkyTex;
        _ = SkyModeSkyTex;
        _ = GroundFarRidgeTex;
        _ = GroundMidHillsTex;
        _ = SkyFarRidgeTex;
        _ = SkyMidCloudsTex;
        _ = GroundFloorTex;
        _ = SkyFloorTex;
        _ = FluffyCloud;
        _ = FlowerTuft;
        _ = MossyRock;
        _ = TallSpire;
        _ = FlowerBush;
        _ = MossyLog;
        _ = RollingBoulder;
        _ = HoppingShroom;
        _ = SkySwooper;
        _ = StormCloud;
        _ = HighBranch;
        _ = ZapperBeam;
        _ = ZapperAura;
        _ = SkyMissile;
        _ = JetpackGear;
        _ = SoftGlow;
        _ = DustPuff;
        _ = SpeedStreak;
        _ = EdgeVignette;
    }

    public static Sprite GetObstacleSprite(RunnerObstacleKind kind) => kind switch
    {
        RunnerObstacleKind.Rock => MossyRock,
        RunnerObstacleKind.TallSpire => TallSpire,
        RunnerObstacleKind.ThornBush => FlowerBush,
        RunnerObstacleKind.FallenLog => MossyLog,
        RunnerObstacleKind.RollingBoulder => RollingBoulder,
        RunnerObstacleKind.HoppingShroom => HoppingShroom,
        RunnerObstacleKind.SkySwooper => SkySwooper,
        RunnerObstacleKind.StormCloud => StormCloud,
        RunnerObstacleKind.HighBranch => HighBranch,
        RunnerObstacleKind.ZapperBeam => ZapperBeam,
        RunnerObstacleKind.SkyMissile => SkyMissile,
        _ => MossyRock
    };

    #region Parallax & Environment Textures

    private static Texture2D CreateVerticalGradientTex(int w, int h, Color top, Color mid, Color bottom)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        Color[] cols = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float t = (float)y / (h - 1);
            Color c = t < 0.45f
                ? Color.Lerp(bottom, mid, t / 0.45f)
                : Color.Lerp(mid, top, (t - 0.45f) / 0.55f);
            for (int x = 0; x < w; x++) cols[y * w + x] = c;
        }
        tex.SetPixels(cols);
        tex.Apply();
        return tex;
    }

    private static Texture2D CreateSeamlessHillTex(int w, int h, Color body, Color rimHi, float ampA, float ampB, float baseH, bool addPines)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Repeat
        };
        Color[] cols = new Color[w * h];
        float twoPi = Mathf.PI * 2f;

        for (int x = 0; x < w; x++)
        {
            float u = (float)x / w;
            float ridgeY = baseH
                         + Mathf.Sin(u * twoPi * 2f + 0.4f) * ampA
                         + Mathf.Sin(u * twoPi * 5f + 1.2f) * ampB;
            if (addPines)
            {
                float treeWave = Mathf.Abs(Mathf.Sin(u * twoPi * 16f));
                ridgeY += treeWave * 11f;
            }

            for (int y = 0; y < h; y++)
            {
                float d = ridgeY - y;
                if (d < -1.5f)
                {
                    cols[y * w + x] = Color.clear;
                }
                else
                {
                    float aa = Mathf.Clamp01((d + 1.5f) / 2.5f);
                    float rimT = Mathf.Clamp01(1f - Mathf.Max(0f, d) / 14f);
                    Color c = Color.Lerp(body, rimHi, rimT * 0.85f);
                    c.a *= aa;
                    cols[y * w + x] = c;
                }
            }
        }
        tex.SetPixels(cols);
        tex.Apply();
        return tex;
    }

    private static Texture2D CreateSeamlessCloudBankTex(int w, int h, Color bottomCol, Color topCol, float baseH, float bumpScale)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Repeat
        };
        Color[] cols = new Color[w * h];
        float twoPi = Mathf.PI * 2f;

        for (int x = 0; x < w; x++)
        {
            float u = (float)x / w;
            float dome = Mathf.Abs(Mathf.Sin(u * twoPi * 4f)) * bumpScale
                       + Mathf.Abs(Mathf.Sin(u * twoPi * 7f + 0.8f)) * (bumpScale * 0.45f);
            float topY = baseH + dome;

            for (int y = 0; y < h; y++)
            {
                float d = topY - y;
                if (d < -1.5f)
                {
                    cols[y * w + x] = Color.clear;
                }
                else
                {
                    float aa = Mathf.Clamp01((d + 1.5f) / 3f);
                    float grad = Mathf.Clamp01((float)y / Mathf.Max(1f, topY));
                    Color c = Color.Lerp(bottomCol, topCol, grad);
                    c.a *= aa;
                    cols[y * w + x] = c;
                }
            }
        }
        tex.SetPixels(cols);
        tex.Apply();
        return tex;
    }

    private static Texture2D CreateGroundFloorTex(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Repeat
        };
        Color[] cols = new Color[w * h];
        Color soilDark = new Color(0.36f, 0.25f, 0.16f, 1f);
        Color soilWarm = new Color(0.47f, 0.33f, 0.21f, 1f);
        Color grassDeep = new Color(0.32f, 0.59f, 0.26f, 1f);
        Color grassMid = new Color(0.48f, 0.77f, 0.34f, 1f);
        Color grassSun = new Color(0.68f, 0.90f, 0.44f, 1f);
        Color pebble = new Color(0.56f, 0.45f, 0.34f, 0.75f);

        float twoPi = Mathf.PI * 2f;
        for (int x = 0; x < w; x++)
        {
            float u = (float)x / w;
            float grassBottom = h * 0.56f + Mathf.Sin(u * twoPi * 4f) * 3.5f + Mathf.Sin(u * twoPi * 9f) * 1.5f;
            float topWave = h - 2f - Mathf.Abs(Mathf.Sin(u * twoPi * 8f)) * 2.5f;

            for (int y = 0; y < h; y++)
            {
                Color c;
                if (y > topWave)
                {
                    c = Color.clear;
                }
                else if (y >= grassBottom)
                {
                    float gt = (y - grassBottom) / Mathf.Max(1f, h - grassBottom);
                    c = gt > 0.72f ? grassSun : Color.Lerp(grassDeep, grassMid, gt);
                }
                else
                {
                    float st = (float)y / Mathf.Max(1f, grassBottom);
                    c = Color.Lerp(soilDark, soilWarm, st);
                    // Vài hạt sỏi trang trí lặp liền mạch
                    float p1 = Mathf.Sin(u * twoPi * 3f + 0.5f) * Mathf.Cos(y * 0.28f);
                    if (p1 > 0.86f) c = Color.Lerp(c, pebble, 0.5f);
                }
                cols[y * w + x] = c;
            }
        }
        tex.SetPixels(cols);
        tex.Apply();
        return tex;
    }

    private static Texture2D CreateSkyFloorTex(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Repeat
        };
        Color[] cols = new Color[w * h];
        Color cloudShade = new Color(0.74f, 0.87f, 0.97f, 1f);
        Color cloudMid = new Color(0.90f, 0.96f, 1f, 1f);
        Color cloudSun = new Color(1f, 0.99f, 0.95f, 1f);

        float twoPi = Mathf.PI * 2f;
        for (int x = 0; x < w; x++)
        {
            float u = (float)x / w;
            float puffTop = h - 4f - Mathf.Abs(Mathf.Sin(u * twoPi * 3f)) * 7f - Mathf.Abs(Mathf.Cos(u * twoPi * 6f)) * 3f;
            float shadeLine = h * 0.45f + Mathf.Sin(u * twoPi * 4f + 1.1f) * 5f;

            for (int y = 0; y < h; y++)
            {
                if (y > puffTop + 1.5f)
                {
                    cols[y * w + x] = Color.clear;
                }
                else
                {
                    float aa = Mathf.Clamp01((puffTop + 1.5f - y) / 2.5f);
                    Color c = y > h * 0.72f
                        ? cloudSun
                        : Color.Lerp(cloudShade, cloudMid, Mathf.Clamp01((y - shadeLine * 0.4f) / (h * 0.55f)));
                    c.a = aa;
                    cols[y * w + x] = c;
                }
            }
        }
        tex.SetPixels(cols);
        tex.Apply();
        return tex;
    }

    #endregion

    #region Decor & VFX Sprites

    private static Sprite CreateFluffyCloudSprite(int w, int h)
    {
        Texture2D tex = NewTex(w, h);
        Color[] cols = new Color[w * h];
        Vector3[] puffs =
        {
            new Vector3(w * 0.24f, h * 0.36f, h * 0.26f),
            new Vector3(w * 0.42f, h * 0.54f, h * 0.36f),
            new Vector3(w * 0.62f, h * 0.50f, h * 0.32f),
            new Vector3(w * 0.78f, h * 0.36f, h * 0.24f),
            new Vector3(w * 0.50f, h * 0.32f, h * 0.28f)
        };
        Color shade = new Color(0.84f, 0.92f, 0.99f, 1f);
        Color white = new Color(1f, 0.995f, 0.98f, 1f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float maxDist = -999f;
                for (int i = 0; i < puffs.Length; i++)
                {
                    float d = puffs[i].z - Vector2.Distance(new Vector2(x, y), new Vector2(puffs[i].x, puffs[i].y));
                    if (d > maxDist) maxDist = d;
                }
                float bottomCut = y - h * 0.18f;
                float sdf = Mathf.Min(maxDist, bottomCut);
                float a = Mathf.Clamp01((sdf + 1.5f) / 3f);
                Color c = Color.Lerp(shade, white, Mathf.Clamp01((y - h * 0.20f) / (h * 0.55f)));
                c.a = a;
                cols[y * w + x] = c;
            }
        }
        return FinalizeSprite(tex, cols, w, h);
    }

    private static Sprite CreateFlowerTuftSprite(int w, int h)
    {
        Texture2D tex = NewTex(w, h);
        Color[] cols = new Color[w * h];
        Color bladeDark = new Color(0.20f, 0.50f, 0.22f, 1f);
        Color bladeLight = new Color(0.42f, 0.78f, 0.34f, 1f);
        Color petalPink = new Color(1f, 0.68f, 0.76f, 1f);
        Color petalWhite = new Color(1f, 0.97f, 0.88f, 1f);
        Color coreGold = new Color(1f, 0.85f, 0.24f, 1f);

        Vector2[] blades =
        {
            new Vector2(w * 0.26f, -0.35f),
            new Vector2(w * 0.44f, 0.05f),
            new Vector2(w * 0.58f, -0.10f),
            new Vector2(w * 0.74f, 0.35f)
        };

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = Color.clear;
                float ny = (float)y / h;
                if (ny >= 0.08f && ny <= 0.68f)
                {
                    for (int i = 0; i < blades.Length; i++)
                    {
                        float cx = blades[i].x + ny * ny * blades[i].y * 18f;
                        float halfW = Mathf.Lerp(4.2f, 0.8f, ny / 0.68f);
                        float d = halfW - Mathf.Abs(x - cx);
                        if (d > -1f)
                        {
                            float a = Mathf.Clamp01(d + 1f);
                            c = Color.Lerp(bladeDark, bladeLight, ny);
                            c.a = a;
                        }
                    }
                }

                // 2 bông hoa nhỏ 5 cánh đáng yêu
                c = PaintTinyBloom(c, x, y, w * 0.28f, h * 0.62f, 7.5f, petalWhite, coreGold);
                c = PaintTinyBloom(c, x, y, w * 0.72f, h * 0.58f, 6.5f, petalPink, coreGold);
                cols[y * w + x] = c;
            }
        }
        return FinalizeSprite(tex, cols, w, h);
    }

    private static Color PaintTinyBloom(Color baseCol, float x, float y, float cx, float cy, float r, Color petal, Color core)
    {
        float dx = x - cx;
        float dy = y - cy;
        float dist = Mathf.Sqrt(dx * dx + dy * dy);
        if (dist < r * 0.40f) return core;
        float ang = Mathf.Atan2(dy, dx);
        float petalR = r * (0.76f + 0.24f * Mathf.Cos(ang * 5f));
        if (dist <= petalR + 1f)
        {
            float a = Mathf.Clamp01(petalR + 1f - dist);
            Color p = petal;
            p.a = a;
            return AlphaBlend(baseCol, p);
        }
        return baseCol;
    }

    private static Sprite CreateJetpackGearSprite(int w, int h)
    {
        // Cozy feathered forest wing (hinged near right edge so rotation looks like real flapping)
        Texture2D tex = NewTex(w, h);
        Color[] cols = new Color[w * h];
        Color outline = new Color(0.28f, 0.20f, 0.13f, 1f);
        Color featherTop = new Color(0.99f, 0.96f, 0.86f, 1f);
        Color featherMid = new Color(0.95f, 0.85f, 0.56f, 1f);
        Color featherTip = new Color(0.42f, 0.78f, 0.54f, 1f);
        Color ridgeGold = new Color(0.88f, 0.65f, 0.24f, 1f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = Color.clear;
                float nx = (float)x / w; // 0 = wingtip (left), 1 = root (right)
                float ny = (float)y / h;

                // Swept wing silhouette + 3 layered scalloped primary feathers
                float upperEdge = 0.74f - Mathf.Pow(1f - nx, 1.35f) * 0.22f + Mathf.Sin(nx * Mathf.PI) * 0.14f;
                float scallop = Mathf.Sin(nx * Mathf.PI * 3.5f) * 0.045f * (1f - nx * 0.6f);
                float lowerEdge = Mathf.Lerp(0.18f, 0.36f, nx) + scallop;

                if (nx >= 0.06f && nx <= 0.92f && ny >= lowerEdge && ny <= upperEdge)
                {
                    float distToEdge = Mathf.Min(
                        Mathf.Min(ny - lowerEdge, upperEdge - ny),
                        Mathf.Min(nx - 0.06f, 0.92f - nx) * 0.8f);

                    float alpha = Mathf.Clamp01(distToEdge * 28f);
                    if (distToEdge < 0.042f)
                    {
                        c = outline;
                    }
                    else
                    {
                        float t = Mathf.Clamp01((ny - lowerEdge) / Mathf.Max(0.05f, upperEdge - lowerEdge));
                        c = nx < 0.34f
                            ? Color.Lerp(featherTip, featherMid, nx / 0.34f)
                            : Color.Lerp(featherMid, featherTop, t);
                        if (t > 0.72f && nx > 0.42f)
                            c = Color.Lerp(c, ridgeGold, 0.35f);

                        // Subtle feather vein lines
                        float vein = Mathf.Abs(Mathf.Sin((nx * 10f + ny * 3f) * Mathf.PI));
                        if (vein < 0.08f && t < 0.65f)
                            c = Color.Lerp(c, outline, 0.22f);
                    }
                    c.a = alpha;
                }

                cols[y * w + x] = c;
            }
        }
        tex.SetPixels(cols);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.86f, 0.46f));
    }

    private static Sprite CreateSoftGlowSprite(int w, int h)
    {
        Texture2D tex = NewTex(w, h);
        Color[] cols = new Color[w * h];
        float cx = w * 0.5f, cy = h * 0.5f, r = w * 0.48f;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy)) / r;
                float a = d >= 1f ? 0f : Mathf.Pow(1f - d, 2.1f);
                cols[y * w + x] = new Color(1f, 1f, 1f, a);
            }
        }
        return FinalizeSprite(tex, cols, w, h);
    }

    private static Sprite CreateDustPuffSprite(int w, int h)
    {
        Texture2D tex = NewTex(w, h);
        Color[] cols = new Color[w * h];
        Vector3[] blobs =
        {
            new Vector3(w * 0.38f, h * 0.48f, w * 0.24f),
            new Vector3(w * 0.58f, h * 0.54f, w * 0.26f),
            new Vector3(w * 0.48f, h * 0.38f, w * 0.22f)
        };
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float a = 0f;
                for (int i = 0; i < blobs.Length; i++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(blobs[i].x, blobs[i].y));
                    a = Mathf.Max(a, Mathf.Clamp01((blobs[i].z - d) / 4f));
                }
                cols[y * w + x] = new Color(1f, 1f, 1f, a);
            }
        }
        return FinalizeSprite(tex, cols, w, h);
    }

    private static Sprite CreateSpeedStreakSprite(int w, int h)
    {
        Texture2D tex = NewTex(w, h);
        Color[] cols = new Color[w * h];
        float cy = h * 0.5f;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float nx = (float)x / w;
                float taper = Mathf.Sin(nx * Mathf.PI);
                float maxDy = (h * 0.38f) * taper;
                float dy = Mathf.Abs(y - cy);
                float a = dy <= maxDy ? Mathf.Clamp01(1f - dy / Mathf.Max(0.5f, maxDy)) * taper : 0f;
                cols[y * w + x] = new Color(1f, 1f, 1f, a);
            }
        }
        return FinalizeSprite(tex, cols, w, h);
    }

    private static Sprite CreateEdgeVignetteSprite(int w, int h)
    {
        Texture2D tex = NewTex(w, h);
        Color[] cols = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float ny = Mathf.Abs((float)y / (h - 1) * 2f - 1f);
            for (int x = 0; x < w; x++)
            {
                float nx = Mathf.Abs((float)x / (w - 1) * 2f - 1f);
                float edge = Mathf.Max(nx, ny);
                float a = edge > 0.68f ? Mathf.Pow((edge - 0.68f) / 0.32f, 1.8f) : 0f;
                cols[y * w + x] = new Color(1f, 1f, 1f, a);
            }
        }
        return FinalizeSprite(tex, cols, w, h);
    }

    #endregion

    #region Obstacle Sprites (Storybook High-Res)

    private static Sprite CreateMossyRockSprite(int w, int h)
    {
        Texture2D tex = NewTex(w, h);
        Color[] cols = new Color[w * h];
        Color outline = new Color(0.20f, 0.17f, 0.16f, 1f);
        Color rockDark = new Color(0.39f, 0.36f, 0.34f, 1f);
        Color rockMid = new Color(0.59f, 0.56f, 0.52f, 1f);
        Color rockHi = new Color(0.79f, 0.77f, 0.71f, 1f);
        Color moss = new Color(0.34f, 0.70f, 0.32f, 1f);
        Color mossHi = new Color(0.54f, 0.86f, 0.42f, 1f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float nx = (x - w * 0.5f) / (w * 0.43f);
                float ny = (y - h * 0.08f) / (h * 0.74f);
                float bump = Mathf.Sin(nx * 3.8f) * 0.06f;
                float d = nx * nx + (ny - bump) * (ny - bump);
                Color c = Color.clear;
                if (ny >= -0.05f && d <= 1.06f)
                {
                    float aa = Mathf.Clamp01((1.06f - d) * 14f) * Mathf.Clamp01((ny + 0.05f) * 14f);
                    if (d > 0.84f || ny < 0.02f) c = outline;
                    else
                    {
                        float shade = (ny * 0.7f - nx * 0.35f);
                        c = shade > 0.32f ? rockHi : (shade < 0.08f ? rockDark : rockMid);
                        float mossEdge = 0.56f + Mathf.Sin(nx * 5.2f) * 0.10f;
                        if (ny > mossEdge)
                        {
                            c = ny > mossEdge + 0.14f ? mossHi : moss;
                        }
                    }
                    c.a = aa;
                }
                cols[y * w + x] = c;
            }
        }
        return FinalizeSprite(tex, cols, w, h);
    }

    private static Sprite CreateTallSpireSprite(int w, int h)
    {
        Texture2D tex = NewTex(w, h);
        Color[] cols = new Color[w * h];
        Color outline = new Color(0.18f, 0.17f, 0.22f, 1f);
        Color stoneDark = new Color(0.34f, 0.36f, 0.42f, 1f);
        Color stoneMid = new Color(0.54f, 0.56f, 0.62f, 1f);
        Color stoneHi = new Color(0.76f, 0.79f, 0.84f, 1f);
        Color crystal = new Color(0.24f, 0.84f, 0.78f, 1f);
        Color crystalHi = new Color(0.70f, 0.98f, 0.94f, 1f);
        Color moss = new Color(0.36f, 0.72f, 0.34f, 1f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float ny = (float)y / h;
                float halfW = Mathf.Lerp(w * 0.36f, w * 0.14f, ny);
                float dx = Mathf.Abs(x - w * 0.5f);
                Color c = Color.clear;

                if (ny >= 0.02f && ny <= 0.94f && dx <= halfW + 3f)
                {
                    float aa = Mathf.Clamp01((halfW + 3f - dx) * 0.7f);
                    if (dx > halfW - 3.5f || ny < 0.05f || ny > 0.90f)
                    {
                        c = outline;
                    }
                    else
                    {
                        c = (x < w * 0.44f) ? stoneHi : ((x > w * 0.58f) ? stoneDark : stoneMid);
                        // Viên pha lê sáng ở đỉnh cột
                        if (ny > 0.66f && dx < halfW * 0.65f)
                        {
                            c = x < w * 0.50f ? crystalHi : crystal;
                        }
                        // Dải rêu quấn quanh gốc cột
                        if (ny < 0.26f + Mathf.Sin(x * 0.18f) * 0.05f)
                        {
                            c = moss;
                        }
                    }
                    c.a = aa;
                }
                cols[y * w + x] = c;
            }
        }
        return FinalizeSprite(tex, cols, w, h);
    }

    private static Sprite CreateFlowerBushSprite(int w, int h)
    {
        Texture2D tex = NewTex(w, h);
        Color[] cols = new Color[w * h];
        Color outline = new Color(0.11f, 0.26f, 0.12f, 1f);
        Color leafDark = new Color(0.18f, 0.48f, 0.22f, 1f);
        Color leafMid = new Color(0.30f, 0.66f, 0.30f, 1f);
        Color leafHi = new Color(0.48f, 0.82f, 0.38f, 1f);
        Color berry = new Color(1f, 0.42f, 0.54f, 1f);
        Color berryHi = new Color(1f, 0.86f, 0.38f, 1f);

        Vector3[] puffs =
        {
            new Vector3(w * 0.24f, h * 0.30f, h * 0.27f),
            new Vector3(w * 0.50f, h * 0.54f, h * 0.37f),
            new Vector3(w * 0.76f, h * 0.30f, h * 0.27f),
            new Vector3(w * 0.38f, h * 0.36f, h * 0.30f),
            new Vector3(w * 0.62f, h * 0.36f, h * 0.30f)
        };
        Vector2[] blooms =
        {
            new Vector2(w * 0.28f, h * 0.38f),
            new Vector2(w * 0.52f, h * 0.62f),
            new Vector2(w * 0.68f, h * 0.34f),
            new Vector2(w * 0.45f, h * 0.26f)
        };

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float sdf = -999f;
                for (int i = 0; i < puffs.Length; i++)
                {
                    float d = puffs[i].z - Vector2.Distance(new Vector2(x, y), new Vector2(puffs[i].x, puffs[i].y));
                    if (d > sdf) sdf = d;
                }
                sdf = Mathf.Min(sdf, y - h * 0.04f);

                Color c = Color.clear;
                if (sdf > -2.5f)
                {
                    float aa = Mathf.Clamp01((sdf + 2.5f) / 3f);
                    if (sdf < 2.5f)
                    {
                        c = outline;
                    }
                    else
                    {
                        float ny = (float)y / h;
                        c = ny > 0.56f ? leafHi : (ny < 0.24f ? leafDark : leafMid);
                        for (int b = 0; b < blooms.Length; b++)
                        {
                            c = PaintTinyBloom(c, x, y, blooms[b].x, blooms[b].y, 8f, berry, berryHi);
                        }
                    }
                    c.a = aa;
                }
                cols[y * w + x] = c;
            }
        }
        return FinalizeSprite(tex, cols, w, h);
    }

    private static Sprite CreateMossyLogSprite(int w, int h)
    {
        Texture2D tex = NewTex(w, h);
        Color[] cols = new Color[w * h];
        Color outline = new Color(0.22f, 0.12f, 0.06f, 1f);
        Color barkDark = new Color(0.36f, 0.20f, 0.10f, 1f);
        Color bark = new Color(0.55f, 0.34f, 0.18f, 1f);
        Color barkHi = new Color(0.72f, 0.50f, 0.28f, 1f);
        Color cutWood = new Color(0.92f, 0.78f, 0.54f, 1f);
        Color cutRing = new Color(0.70f, 0.48f, 0.26f, 1f);
        Color moss = new Color(0.38f, 0.76f, 0.34f, 1f);

        float bodyHalfW = w * 0.44f;
        float bodyHalfH = h * 0.32f;
        float cy = h * 0.36f;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = Color.clear;
                float dBox = SdfRoundedBox(x - w * 0.50f, y - cy, bodyHalfW, bodyHalfH, 16f);
                if (dBox < 2.2f)
                {
                    float aa = Mathf.Clamp01(2.2f - dBox);
                    if (dBox > -2.5f) c = outline;
                    else
                    {
                        float ny = (y - (cy - bodyHalfH)) / (bodyHalfH * 2f);
                        c = ny > 0.68f ? barkHi : (ny < 0.22f ? barkDark : bark);
                        // Vết vân gỗ ngang
                        if (Mathf.Abs(Mathf.Sin(y * 0.38f + x * 0.04f)) > 0.92f) c = Color.Lerp(c, barkDark, 0.35f);
                        // Mặt cắt gỗ bên phải
                        float cutD = Vector2.Distance(new Vector2(x, y), new Vector2(w * 0.80f, cy));
                        if (cutD < bodyHalfH * 0.92f)
                        {
                            bool ring = (cutD > bodyHalfH * 0.32f && cutD < bodyHalfH * 0.45f)
                                     || (cutD > bodyHalfH * 0.62f && cutD < bodyHalfH * 0.72f);
                            c = ring ? cutRing : cutWood;
                        }
                    }
                    c.a = aa;
                }

                // Chòm rêu & chồi lá mọc trên thân khúc gỗ
                float dMoss = Vector2.Distance(new Vector2(x, y), new Vector2(w * 0.38f, h * 0.70f));
                float dMoss2 = Vector2.Distance(new Vector2(x, y), new Vector2(w * 0.47f, h * 0.74f));
                float dm = Mathf.Min(dMoss, dMoss2);
                if (dm < 14f)
                {
                    Color mc = dm > 11.2f ? outline : moss;
                    mc.a = Mathf.Clamp01(14f - dm);
                    c = AlphaBlend(c, mc);
                }

                cols[y * w + x] = c;
            }
        }
        return FinalizeSprite(tex, cols, w, h);
    }

    private static Sprite CreateRollingBoulderSprite(int w, int h)
    {
        Texture2D tex = NewTex(w, h);
        Color[] cols = new Color[w * h];
        Color outline = new Color(0.22f, 0.16f, 0.12f, 1f);
        Color baseStone = new Color(0.56f, 0.46f, 0.36f, 1f);
        Color stoneHi = new Color(0.80f, 0.70f, 0.56f, 1f);
        Color stoneDark = new Color(0.38f, 0.30f, 0.22f, 1f);
        Color moss = new Color(0.36f, 0.72f, 0.34f, 1f);

        float cx = w * 0.5f, cy = h * 0.5f, radius = w * 0.43f;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = x - cx, dy = y - cy;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                float bumpyR = radius * (0.94f + 0.06f * Mathf.Cos(ang * 5f));

                Color c = Color.clear;
                if (dist <= bumpyR + 2f)
                {
                    float aa = Mathf.Clamp01(bumpyR + 2f - dist);
                    if (dist > bumpyR - 3.5f)
                    {
                        c = outline;
                    }
                    else
                    {
                        // Đổ bóng khối + rãnh xoắn ốc để nhìn thấy rõ đang lăn tròn
                        float light = (-dx + dy) / (radius * 1.4f);
                        c = light > 0.25f ? stoneHi : (light < -0.25f ? stoneDark : baseStone);

                        float spiral = Mathf.Sin(ang * 3f + dist * 0.16f);
                        if (spiral > 0.72f && dist > radius * 0.22f)
                        {
                            c = Color.Lerp(c, stoneDark, 0.55f);
                        }
                        if (Mathf.Sin(ang * 2f + 0.8f) > 0.55f && dist > radius * 0.52f)
                        {
                            c = moss;
                        }
                    }
                    c.a = aa;
                }
                cols[y * w + x] = c;
            }
        }
        return FinalizeSprite(tex, cols, w, h);
    }

    private static Sprite CreateHoppingShroomSprite(int w, int h)
    {
        Texture2D tex = NewTex(w, h);
        Color[] cols = new Color[w * h];
        Color outline = new Color(0.28f, 0.12f, 0.10f, 1f);
        Color stem = new Color(0.96f, 0.92f, 0.82f, 1f);
        Color stemShade = new Color(0.84f, 0.78f, 0.66f, 1f);
        Color capRed = new Color(0.94f, 0.34f, 0.28f, 1f);
        Color capHi = new Color(1f, 0.58f, 0.42f, 1f);
        Color spot = new Color(1f, 0.96f, 0.84f, 1f);

        Vector2[] spots =
        {
            new Vector2(w * 0.32f, h * 0.66f),
            new Vector2(w * 0.54f, h * 0.74f),
            new Vector2(w * 0.72f, h * 0.62f)
        };

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = Color.clear;

                // Thân nấm mập tròn phía dưới
                float dStem = SdfRoundedBox(x - w * 0.50f, y - h * 0.30f, w * 0.18f, h * 0.24f, 14f);
                if (dStem < 2f)
                {
                    Color sc = dStem > -2.5f ? outline : (x > w * 0.56f ? stemShade : stem);
                    sc.a = Mathf.Clamp01(2f - dStem);
                    c = sc;
                }

                // Mũ nấm cong tròn phía trên
                float nx = (x - w * 0.50f) / (w * 0.42f);
                float ny = (y - h * 0.48f) / (h * 0.40f);
                float dCap = nx * nx + ny * ny;
                if (ny >= -0.05f && dCap <= 1.06f)
                {
                    float aa = Mathf.Clamp01((1.06f - dCap) * 14f) * Mathf.Clamp01((ny + 0.05f) * 14f);
                    Color cc;
                    if (dCap > 0.84f || ny < 0.03f) cc = outline;
                    else
                    {
                        cc = (ny > 0.45f && nx < 0.25f) ? capHi : capRed;
                        for (int i = 0; i < spots.Length; i++)
                        {
                            float sd = Vector2.Distance(new Vector2(x, y), spots[i]);
                            if (sd < 8.5f) cc = Color.Lerp(cc, spot, Mathf.Clamp01(8.5f - sd));
                        }
                    }
                    cc.a = aa;
                    c = AlphaBlend(c, cc);
                }

                cols[y * w + x] = c;
            }
        }
        return FinalizeSprite(tex, cols, w, h);
    }

    private static Sprite CreateSkySwooperSprite(int w, int h)
    {
        // Chim rừng / ưng gió bay hướng sang trái với sải cánh rõ nét, mỏ vàng và mào lông
        Texture2D tex = NewTex(w, h);
        Color[] cols = new Color[w * h];
        Color outline = new Color(0.18f, 0.14f, 0.22f, 1f);
        Color body = new Color(0.32f, 0.44f, 0.72f, 1f);
        Color belly = new Color(0.86f, 0.92f, 0.98f, 1f);
        Color wing = new Color(0.24f, 0.34f, 0.60f, 1f);
        Color beak = new Color(1f, 0.76f, 0.20f, 1f);
        Color eye = new Color(1f, 0.96f, 0.80f, 1f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float nx = (float)x / w;
                float ny = (float)y / h;
                Color c = Color.clear;

                // Thân bầu dục (nx: 0.22..0.78, ny: 0.28..0.64)
                float bx = (nx - 0.50f) / 0.28f;
                float by = (ny - 0.44f) / 0.18f;
                float dBody = bx * bx + by * by;
                if (dBody <= 1.12f)
                {
                    float aa = Mathf.Clamp01((1.12f - dBody) * 8f);
                    c = dBody > 0.82f ? outline : (by < -0.10f ? belly : body);
                    c.a = aa;
                }

                // Mỏ nhọn bên trái (nx: 0.06..0.24)
                if (nx >= 0.06f && nx <= 0.25f)
                {
                    float maxDy = Mathf.Lerp(0.01f, 0.10f, (nx - 0.06f) / 0.19f);
                    float dy = Mathf.Abs(ny - 0.44f);
                    if (dy <= maxDy + 0.02f)
                    {
                        Color bc = dy > maxDy - 0.02f ? outline : beak;
                        bc.a = Mathf.Clamp01((maxDy + 0.02f - dy) * 35f);
                        c = AlphaBlend(c, bc);
                    }
                }

                // Cánh vươn lên trên & ra sau (nx: 0.42..0.82, ny: 0.48..0.92)
                float wx = (nx - 0.62f) / 0.22f;
                float wy = (ny - 0.68f + (nx - 0.50f) * 0.35f) / 0.26f;
                float dWing = wx * wx + wy * wy;
                if (ny >= 0.48f && dWing <= 1.10f)
                {
                    Color wc = dWing > 0.78f ? outline : wing;
                    wc.a = Mathf.Clamp01((1.10f - dWing) * 8f);
                    c = AlphaBlend(c, wc);
                }

                // Đuôi nhọn bên phải (nx: 0.74..0.94)
                if (nx >= 0.74f && nx <= 0.94f)
                {
                    float maxDy = Mathf.Lerp(0.11f, 0.02f, (nx - 0.74f) / 0.20f);
                    float dy = Mathf.Abs(ny - 0.48f);
                    if (dy <= maxDy)
                    {
                        Color tc = wing;
                        c = AlphaBlend(c, tc);
                    }
                }

                // Mắt sáng sắc nét
                float eyeD = Vector2.Distance(new Vector2(x, y), new Vector2(w * 0.30f, h * 0.48f));
                if (eyeD < 4.5f)
                {
                    c = eyeD < 2.2f ? outline : eye;
                }

                cols[y * w + x] = c;
            }
        }
        return FinalizeSprite(tex, cols, w, h);
    }

    private static Sprite CreateStormCloudSprite(int w, int h)
    {
        Texture2D tex = NewTex(w, h);
        Color[] cols = new Color[w * h];
        Color outline = new Color(0.18f, 0.20f, 0.30f, 1f);
        Color darkCloud = new Color(0.32f, 0.36f, 0.50f, 1f);
        Color topCloud = new Color(0.56f, 0.62f, 0.76f, 1f);
        Color boltGold = new Color(1f, 0.86f, 0.22f, 1f);

        Vector3[] puffs =
        {
            new Vector3(w * 0.26f, h * 0.52f, h * 0.27f),
            new Vector3(w * 0.50f, h * 0.66f, h * 0.34f),
            new Vector3(w * 0.74f, h * 0.52f, h * 0.27f),
            new Vector3(w * 0.48f, h * 0.46f, h * 0.26f)
        };

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = Color.clear;
                // Tia sét nhỏ thò xuống dưới bụng mây
                float ny = (float)y / h;
                if (ny >= 0.06f && ny <= 0.44f)
                {
                    float boltCenter = w * 0.50f + (ny > 0.24f ? -6f : 5f) - (ny - 0.06f) * 26f;
                    float halfBolt = Mathf.Lerp(2f, 7f, ny / 0.44f);
                    if (Mathf.Abs(x - boltCenter) <= halfBolt)
                    {
                        c = boltGold;
                    }
                }

                float sdf = -999f;
                for (int i = 0; i < puffs.Length; i++)
                {
                    float d = puffs[i].z - Vector2.Distance(new Vector2(x, y), new Vector2(puffs[i].x, puffs[i].y));
                    if (d > sdf) sdf = d;
                }
                if (sdf > -2.5f)
                {
                    float aa = Mathf.Clamp01((sdf + 2.5f) / 3f);
                    Color cc = sdf < 2.5f ? outline : (y > h * 0.60f ? topCloud : darkCloud);
                    cc.a = aa;
                    c = AlphaBlend(c, cc);
                }
                cols[y * w + x] = c;
            }
        }
        return FinalizeSprite(tex, cols, w, h);
    }

    private static Sprite CreateHighBranchSprite(int w, int h)
    {
        Texture2D tex = NewTex(w, h);
        Color[] cols = new Color[w * h];
        Color outline = new Color(0.18f, 0.12f, 0.08f, 1f);
        Color wood = new Color(0.48f, 0.30f, 0.16f, 1f);
        Color woodHi = new Color(0.64f, 0.44f, 0.24f, 1f);
        Color leafDark = new Color(0.18f, 0.48f, 0.22f, 1f);
        Color leafHi = new Color(0.40f, 0.76f, 0.34f, 1f);
        Color podGlow = new Color(1f, 0.74f, 0.24f, 1f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = Color.clear;
                float ny = (float)y / h;

                // Cành gỗ rủ cong từ mép trên xuống
                if (ny >= 0.32f)
                {
                    float swayX = w * 0.50f + Mathf.Sin(ny * 4f) * 10f;
                    float halfW = Mathf.Lerp(w * 0.09f, w * 0.15f, ny);
                    float dx = Mathf.Abs(x - swayX);
                    if (dx <= halfW + 2f)
                    {
                        c = dx > halfW - 2.5f ? outline : (x < swayX ? woodHi : wood);
                        c.a = Mathf.Clamp01((halfW + 2f - dx) * 0.7f);
                    }
                }

                // Tán lá rủ sum suê
                float l1 = w * 0.28f - Vector2.Distance(new Vector2(x, y), new Vector2(w * 0.42f, h * 0.46f));
                float l2 = w * 0.26f - Vector2.Distance(new Vector2(x, y), new Vector2(w * 0.62f, h * 0.42f));
                float l3 = w * 0.22f - Vector2.Distance(new Vector2(x, y), new Vector2(w * 0.50f, h * 0.62f));
                float lsdf = Mathf.Max(l1, Mathf.Max(l2, l3));
                if (lsdf > -2f)
                {
                    Color lc = lsdf < 2.2f ? outline : (ny > 0.50f ? leafHi : leafDark);
                    lc.a = Mathf.Clamp01((lsdf + 2f) / 3f);
                    c = AlphaBlend(c, lc);
                }

                // Quả thông / kén ong phát sáng treo dưới cành để người chơi nhận diện tức thì
                float dPod = Vector2.Distance(new Vector2(x, y), new Vector2(w * 0.50f, h * 0.22f));
                if (dPod < 15f)
                {
                    Color pc = dPod > 12f ? outline : podGlow;
                    pc.a = Mathf.Clamp01(15f - dPod);
                    c = AlphaBlend(c, pc);
                }

                cols[y * w + x] = c;
            }
        }
        return FinalizeSprite(tex, cols, w, h);
    }

    private static Sprite CreateZapperBeamSprite(int w, int h)
    {
        // Floating thorny forest bramble vine with mossy wood knots & amber pollen buds
        Texture2D tex = NewTex(w, h);
        Color[] cols = new Color[w * h];
        Color barkDark = new Color(0.26f, 0.16f, 0.09f, 1f);
        Color barkMid = new Color(0.48f, 0.30f, 0.17f, 1f);
        Color vineGreen = new Color(0.26f, 0.56f, 0.28f, 1f);
        Color vineHi = new Color(0.48f, 0.78f, 0.38f, 1f);
        Color thornCol = new Color(0.68f, 0.22f, 0.18f, 1f);
        Color mossCore = new Color(0.44f, 0.76f, 0.36f, 1f);
        Color pollenGold = new Color(0.99f, 0.84f, 0.32f, 1f);

        float cy = h * 0.5f;
        float capR = h * 0.43f;
        float leftCapX = capR + 3f;
        float rightCapX = w - capR - 3f;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = Color.clear;

                if (x >= leftCapX && x <= rightCapX)
                {
                    float tSpan = (x - leftCapX) / Mathf.Max(1f, rightCapX - leftCapX);
                    float wave1 = Mathf.Sin(tSpan * Mathf.PI * 5f) * (h * 0.14f);
                    float wave2 = Mathf.Sin(tSpan * Mathf.PI * 5f + 2.6f) * (h * 0.10f);
                    float d1 = Mathf.Abs(y - (cy + wave1));
                    float d2 = Mathf.Abs(y - (cy + wave2));

                    // Main woody vine strand
                    if (d1 < h * 0.18f)
                    {
                        float t = 1f - d1 / (h * 0.18f);
                        c = d1 > h * 0.13f ? barkDark : Color.Lerp(barkMid, vineGreen, t);
                        c.a = Mathf.Clamp01(t * 2.2f);
                    }

                    // Intertwined leafy vine strand
                    if (d2 < h * 0.14f)
                    {
                        float t2 = 1f - d2 / (h * 0.14f);
                        Color vc = d2 > h * 0.10f ? barkDark : Color.Lerp(vineGreen, vineHi, t2);
                        vc.a = Mathf.Clamp01(t2 * 2.1f);
                        c = AlphaBlend(c, vc);
                    }

                    // Alternating sharp thorns sticking up & down along the vine
                    float thornPhase = (x - leftCapX) % 28f;
                    if (thornPhase < 10f)
                    {
                        int idx = Mathf.FloorToInt((x - leftCapX) / 28f);
                        float dir = (idx % 2 == 0) ? 1f : -1f;
                        float baseVineY = cy + wave1;
                        float tipY = baseVineY + dir * (h * 0.34f);
                        float localT = (y - baseVineY) / Mathf.Max(0.01f, tipY - baseVineY);
                        if (localT >= 0.15f && localT <= 1f)
                        {
                            float halfThornW = Mathf.Lerp(5.5f, 0.6f, localT);
                            if (Mathf.Abs(thornPhase - 5f) <= halfThornW)
                            {
                                Color tc = Color.Lerp(barkDark, thornCol, localT);
                                tc.a = 1f;
                                c = AlphaBlend(c, tc);
                            }
                        }
                    }

                    // Glowing amber pollen berries every ~44px
                    float berryMod = (x - leftCapX + 12f) % 44f - 22f;
                    float bd = Vector2.Distance(new Vector2(berryMod, y - cy), Vector2.zero);
                    if (bd < 5.5f)
                    {
                        Color bc = bd > 4.0f ? barkDark : pollenGold;
                        bc.a = Mathf.Clamp01((5.5f - bd) * 1.4f);
                        c = AlphaBlend(c, bc);
                    }
                }

                // Floating mossy bark knots at both ends
                float dL = Vector2.Distance(new Vector2(x, y), new Vector2(leftCapX, cy));
                float dR = Vector2.Distance(new Vector2(x, y), new Vector2(rightCapX, cy));
                float dCap = Mathf.Min(dL, dR);
                if (dCap <= capR + 1.5f)
                {
                    float aa = Mathf.Clamp01(capR + 1.5f - dCap);
                    Color capC = dCap > capR * 0.78f ? barkDark : (dCap > capR * 0.44f ? barkMid : (y > cy ? mossCore : pollenGold));
                    capC.a = aa;
                    c = AlphaBlend(c, capC);
                }

                cols[y * w + x] = c;
            }
        }
        return FinalizeSprite(tex, cols, w, h);
    }

    private static Sprite CreateZapperAuraSprite(int w, int h)
    {
        Texture2D tex = NewTex(w, h);
        Color[] cols = new Color[w * h];
        float cy = h * 0.5f;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float nx = (float)x / w;
                float endFade = Mathf.Clamp01(Mathf.Min(nx, 1f - nx) * 8f);
                float dy = Mathf.Abs(y - cy) / (h * 0.5f);
                float a = dy < 1f ? Mathf.Pow(1f - dy, 2.0f) * endFade * 0.40f : 0f;
                cols[y * w + x] = new Color(0.62f, 0.88f, 0.42f, a);
            }
        }
        return FinalizeSprite(tex, cols, w, h);
    }

    private static Sprite CreateSkyMissileSprite(int w, int h)
    {
        // Swooping Storm Falcon / Gale Hawk facing left (replaces mechanical missile)
        Texture2D tex = NewTex(w, h);
        Color[] cols = new Color[w * h];
        Color outline = new Color(0.24f, 0.16f, 0.11f, 1f);
        Color wingBrown = new Color(0.56f, 0.36f, 0.22f, 1f);
        Color backSlate = new Color(0.36f, 0.46f, 0.56f, 1f);
        Color bellyCream = new Color(0.95f, 0.89f, 0.74f, 1f);
        Color beakGold = new Color(0.96f, 0.72f, 0.20f, 1f);
        Color galeTeal = new Color(0.45f, 0.88f, 0.78f, 1f);

        float cy = h * 0.5f;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = Color.clear;
                float nx = (float)x / w;
                float ny = (y - cy) / (h * 0.5f);
                float dy = Mathf.Abs(ny);

                // Hooked beak on left (nx 0.04..0.16)
                if (nx >= 0.04f && nx < 0.17f)
                {
                    float t = (nx - 0.04f) / 0.13f;
                    float topY = Mathf.Lerp(-0.08f, 0.18f, t);
                    float botY = Mathf.Lerp(-0.18f, -0.10f, t);
                    if (ny >= botY && ny <= topY)
                    {
                        bool rim = ny > topY - 0.08f || ny < botY + 0.08f || nx < 0.06f;
                        c = rim ? outline : beakGold;
                    }
                }

                // Sleek bird head & aerodynamic body (nx 0.15..0.68)
                if (nx >= 0.14f && nx <= 0.70f)
                {
                    float bodyT = (nx - 0.14f) / 0.56f;
                    float maxDy = Mathf.Sin(bodyT * Mathf.PI * 0.88f + 0.25f) * 0.42f;
                    if (dy <= maxDy + 0.04f)
                    {
                        float aa = Mathf.Clamp01((maxDy + 0.04f - dy) * 20f);
                        bool rim = dy > maxDy - 0.10f;
                        Color bc = rim ? outline : (ny > 0.04f ? backSlate : bellyCream);
                        bc.a = aa;
                        c = AlphaBlend(c, bc);
                    }
                }

                // Fierce eye spot
                float eyeD = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.22f, 0.10f));
                if (eyeD < 0.07f)
                {
                    Color ec = eyeD < 0.032f ? new Color(1f, 0.92f, 0.35f, 1f) : outline;
                    c = AlphaBlend(c, ec);
                }

                // Swept falcon wing arcing upward-back (nx 0.28..0.66)
                if (nx >= 0.28f && nx <= 0.68f)
                {
                    float wt = (nx - 0.28f) / 0.40f;
                    float wingTop = Mathf.Lerp(0.18f, 0.92f, Mathf.Sin(wt * Mathf.PI * 0.65f));
                    float wingBot = Mathf.Lerp(0.06f, 0.48f, wt);
                    if (ny >= wingBot && ny <= wingTop)
                    {
                        bool rim = ny > wingTop - 0.09f || ny < wingBot + 0.08f || nx > 0.64f;
                        Color wc = rim ? outline : Color.Lerp(wingBrown, backSlate, wt * 0.5f);
                        c = AlphaBlend(c, wc);
                    }
                }

                // Sweeping tail & gale wind ribbons (nx 0.66..0.97)
                if (nx > 0.64f && nx <= 0.97f)
                {
                    float tt = (nx - 0.64f) / 0.33f;
                    float tailMax = Mathf.Lerp(0.26f, 0.46f, tt);
                    float ribbon1 = Mathf.Abs(ny - Mathf.Sin(tt * 4f) * 0.12f);
                    if (dy <= tailMax && tt < 0.52f)
                    {
                        Color tc = dy > tailMax - 0.09f ? outline : wingBrown;
                        tc.a = 1f - tt * 0.6f;
                        c = AlphaBlend(c, tc);
                    }
                    else if (ribbon1 < 0.14f)
                    {
                        Color rc = galeTeal;
                        rc.a = Mathf.Clamp01((1f - tt) * (1f - ribbon1 / 0.14f) * 1.4f);
                        c = AlphaBlend(c, rc);
                    }
                }

                cols[y * w + x] = c;
            }
        }
        return FinalizeSprite(tex, cols, w, h);
    }

    #endregion

    #region Pixel Helpers

    private static Texture2D NewTex(int w, int h) =>
        new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

    private static Sprite FinalizeSprite(Texture2D tex, Color[] cols, int w, int h)
    {
        tex.SetPixels(cols);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    }

    private static float SdfRoundedBox(float px, float py, float halfW, float halfH, float r)
    {
        float qx = Mathf.Abs(px) - halfW + r;
        float qy = Mathf.Abs(py) - halfH + r;
        return Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
             + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    private static Color AlphaBlend(Color dst, Color src)
    {
        float a = src.a + dst.a * (1f - src.a);
        if (a <= 0.0001f) return Color.clear;
        return new Color(
            (src.r * src.a + dst.r * dst.a * (1f - src.a)) / a,
            (src.g * src.a + dst.g * dst.a * (1f - src.a)) / a,
            (src.b * src.a + dst.b * dst.a * (1f - src.a)) / a,
            a);
    }

    #endregion
}
