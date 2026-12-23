Shader "LumiWorld/Solumbra/HexClusterGround_Solumbra"
{
    Properties
    {
        [Header(Dual Phase Control)]
        _NightBlend("Night Phase Blend (0=Day, 1=Night)", Range(0.0, 1.0)) = 0.0
        _DormantBlend("Dormant Slumber Blend (0=Active, 1=Sleeping)", Range(0.0, 1.0)) = 0.0
        _UseGlobalNightBlend("Use Global Solumbra Night Blend (0=Local, 1=Global)", Float) = 0.0
        _SolumbraMode("Biome Mode (0=Generic, 1=Eden, 2=Mothhaven, 3=Starwell)", Float) = 0.0

        [Header(Top Ground Surface Day and Night)]
        _DayTopTex("Day Top Texture", 2D) = "white" {}
        _NightTopTex("Night Top Texture", 2D) = "white" {}
        _DayTopNormal("Day Top Normal", 2D) = "bump" {}
        _NightTopNormal("Night Top Normal", 2D) = "bump" {}
        _TopNormalScale("Top Normal Strength", Range(0.0, 2.0)) = 0.55
        _TopTiling("Top Texture Tiling", Float) = 0.55
        _DayTopTint("Day Top Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _NightTopTint("Night Top Tint", Color) = (1.0, 1.0, 1.0, 1.0)

        [Header(Mothhaven Quiet Moss Rim Layer)]
        _UseMossRim("Enable Moss Rim Blend (0=Off, 1=On)", Float) = 0.0
        _MossRimMask("Moss Rim Mask (R: 1=Moss, 0=Clearing)", 2D) = "black" {}
        _DayMossTex("Day Quiet Moss Texture", 2D) = "white" {}
        _NightMossTex("Night Quiet Moss Texture", 2D) = "white" {}
        _MossTiling("Moss Texture Tiling", Float) = 0.55
        _MossEdgeWobble("Moss Organic Edge Breakup", Range(0.0, 0.15)) = 0.045
        _MothhavenMossNightGlow("Night Moss Bioluminescent Rim", Range(0.0, 0.6)) = 0.14
        _MothhavenMossGlowColor("Night Moss Glow Color", Color) = (0.28, 0.85, 0.88, 1.0)

        [Header(Side Cliff Wall Day and Night)]
        _DaySideTex("Day Side Cliff Texture", 2D) = "white" {}
        _NightSideTex("Night Side Cliff Texture", 2D) = "white" {}
        _DaySideNormal("Day Side Normal", 2D) = "bump" {}
        _NightSideNormal("Night Side Normal", 2D) = "bump" {}
        _SideNormalScale("Side Normal Strength", Range(0.0, 2.0)) = 0.55
        _SideTilingX("Side Horizontal Tiling", Float) = 0.50
        _DaySideTint("Day Side Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _NightSideTint("Night Side Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _BevelEdge1("Bevel Blend Min NormalY", Range(0.0, 1.0)) = 0.45
        _BevelEdge2("Bevel Blend Max NormalY", Range(0.0, 1.0)) = 0.86
        _SeamCreaseTint("Dry Hex Seam Darkening", Range(0.0, 0.4)) = 0.14
        _BevelRimHighlight("Top Bevel Highlight", Range(0.0, 0.3)) = 0.08
        _DisasterTint("Disaster Tint (MPB)", Color) = (1.0, 1.0, 1.0, 1.0)

        [Header(Eden Day Stained Glass and Night Shadow Lantern Gobo)]
        _EdenDayGoboTex("Eden Day Stained Glass Gobo (sRGB)", 2D) = "black" {}
        _EdenDayGoboOffset("Eden Day Gobo UV Offset (xy)", Vector) = (0.0, -0.06, 0.0, 0.0)
        _EdenDayGoboScale("Eden Day Gobo UV Scale (xy)", Vector) = (0.94, 1.12, 1.0, 1.0)
        _EdenDayGoboBoost("Eden Day Stained Glass Intensity", Range(0.0, 2.5)) = 1.15
        _EdenNightGoboTex("Eden Night Shadow Lantern Gobo (Linear RG)", 2D) = "black" {}
        _EdenNightGoboOffset("Eden Night Gobo UV Offset (xy)", Vector) = (0.0, 0.0, 0.0, 0.0)
        _EdenNightGoboScale("Eden Night Gobo UV Scale (xy)", Vector) = (1.0, 1.0, 1.0, 1.0)
        _EdenNightShadowColor("Eden Night Cast Shadow Tint", Color) = (0.14, 0.17, 0.36, 1.0)
        _EdenNightShadowStrength("Eden Night Cast Shadow Strength", Range(0.0, 1.0)) = 0.78
        [HDR] _EdenNightGlowColor("Eden Night Warm Lantern Pool Color", Color) = (1.35, 0.92, 0.48, 1.0)
        _EdenNightGlowIntensity("Eden Night Lantern Glow Intensity", Range(0.0, 2.5)) = 0.95

        [Header(Mothhaven Dappled Sunlight and Night Clearing)]
        _MothhavenSunGoboTex("Mothhaven Dappled Sun Gobo (Linear)", 2D) = "black" {}
        [HDR] _MothhavenSunColor("Mothhaven Dappled Sun Tint", Color) = (1.35, 1.08, 0.56, 1.0)
        _MothhavenSunIntensity("Mothhaven Dappled Sun Intensity", Range(0.0, 2.0)) = 0.85
        _MothhavenNightMistColor("Mothhaven Night Clearing Mist Tint", Color) = (0.58, 0.56, 0.88, 1.0)
        _MothhavenNightMistIntensity("Mothhaven Night Clearing Mist Strength", Range(0.0, 1.0)) = 0.22

        [Header(Starwell Water Basin and Shore Compass Relief)]
        _WaterMask("Starwell 2-Lobe Water Mask (R)", 2D) = "black" {}
        _ShoreStart("Shore Transition Start (Mask)", Range(0.0, 0.6)) = 0.04
        _WaterThreshold("Waterline Mask Value", Range(0.1, 0.8)) = 0.34
        _DayShoreCopingColor("Day Coping Lip Color", Color) = (0.94, 0.86, 0.70, 1.0)
        _NightShoreCopingColor("Night Coping Lip Color", Color) = (0.44, 0.46, 0.68, 1.0)
        _DayBedShallowColor("Day Basin Shallow Bed", Color) = (0.52, 0.80, 0.70, 1.0)
        _DayBedDeepColor("Day Basin Deep Bed", Color) = (0.16, 0.54, 0.56, 1.0)
        _NightBedColor("Night Cosmic Basin Bed", Color) = (0.047, 0.075, 0.239, 1.0)
        _CausticsTex("Day Bed Caustics Texture", 2D) = "black" {}
        _BedCausticColor("Day Bed Caustic Tint", Color) = (1.0, 0.90, 0.58, 1.0)
        _BedCausticStrength("Day Bed Caustic Strength", Range(0.0, 1.5)) = 0.45

        _StarwellCompassTex("Starwell Shore Compass Mask (Linear R=Day, G=Night)", 2D) = "black" {}
        [HDR] _CompassDayColor("Compass Day Gold Color", Color) = (1.12, 0.82, 0.32, 1.0)
        [HDR] _CompassNightColor("Compass Night Moon-Silver Color", Color) = (1.28, 1.24, 1.12, 1.0)
        _CompassStrength("Compass Inlay Opacity", Range(0.0, 1.5)) = 0.95
        _CompassNightEmissive("Compass Night Subtle Glow", Range(0.0, 1.2)) = 0.32

        [Header(Dual Phase Stylized Lighting)]
        _DiffuseWrap("Soft Diffuse Wrap", Range(0.0, 0.6)) = 0.28
        _ShadowStrength("Day Shadow Darkness", Range(0.0, 1.0)) = 0.42
        _DayAmbientScale("Day Ambient Scale", Range(0.1, 1.2)) = 0.46
        _NightDirectScale("Night Moon Direct Light Scale", Range(0.05, 1.0)) = 0.34
        _NightDirectTint("Night Moon Direct Color", Color) = (0.64, 0.74, 1.05, 1.0)
        _NightSkyAmbient("Night Sky Ambient Color", Color) = (0.28, 0.34, 0.58, 1.0)
        _NightGroundAmbient("Night Ground Ambient Color", Color) = (0.14, 0.16, 0.32, 1.0)
        _NightRimColor("Night Bevel Moon Rim Color", Color) = (0.55, 0.68, 1.0, 1.0)
        _NightRimStrength("Night Bevel Moon Rim Strength", Range(0.0, 0.6)) = 0.16
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _LIGHT_LAYERS
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float _SolumbraGlobalNightBlend;
            float _SolumbraGlobalNightActive;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uvTop      : TEXCOORD0;
                float2 uvMask     : TEXCOORD1;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float2 uvTop       : TEXCOORD2;
                float2 uvMask      : TEXCOORD3;
                float4 color       : TEXCOORD4;
                float4 shadowCoord : TEXCOORD5;
                float  fogFactor   : TEXCOORD6;
            };

            // 4 shared samplers (well under D3D11 ps_4_0 16-sampler limit!) matching exact wrap/aniso/mip modes:
            //   - sampler_DayTopTex          : Repeat U & V (top tops, normals, quiet moss, caustics)
            //   - sampler_DaySideTex         : Repeat U, Clamp V (all 4 side cliff strips + normals)
            //   - sampler_WaterMask          : Clamp U & V (water mask, moss mask, Eden/Mothhaven gobos)
            //   - sampler_StarwellCompassTex : Clamp U & V + Aniso 4 + MipBias -0.5 (razor-sharp shore compass)
            TEXTURE2D(_DayTopTex);          SAMPLER(sampler_DayTopTex);
            TEXTURE2D(_NightTopTex);
            TEXTURE2D(_DayTopNormal);
            TEXTURE2D(_NightTopNormal);

            TEXTURE2D(_MossRimMask);
            TEXTURE2D(_DayMossTex);
            TEXTURE2D(_NightMossTex);

            TEXTURE2D(_DaySideTex);         SAMPLER(sampler_DaySideTex);
            TEXTURE2D(_NightSideTex);
            TEXTURE2D(_DaySideNormal);
            TEXTURE2D(_NightSideNormal);

            TEXTURE2D(_EdenDayGoboTex);
            TEXTURE2D(_EdenNightGoboTex);
            TEXTURE2D(_MothhavenSunGoboTex);

            TEXTURE2D(_WaterMask);          SAMPLER(sampler_WaterMask);
            TEXTURE2D(_CausticsTex);
            TEXTURE2D(_StarwellCompassTex); SAMPLER(sampler_StarwellCompassTex);

            CBUFFER_START(UnityPerMaterial)
                float _NightBlend;
                float _DormantBlend;
                float _UseGlobalNightBlend;
                float _SolumbraMode;

                float _TopNormalScale;
                float _TopTiling;
                half4 _DayTopTint;
                half4 _NightTopTint;

                float _UseMossRim;
                float _MossTiling;
                float _MossEdgeWobble;
                float _MothhavenMossNightGlow;
                half4 _MothhavenMossGlowColor;

                float _SideNormalScale;
                float _SideTilingX;
                half4 _DaySideTint;
                half4 _NightSideTint;
                float _BevelEdge1;
                float _BevelEdge2;
                float _SeamCreaseTint;
                float _BevelRimHighlight;
                half4 _DisasterTint;

                float4 _EdenDayGoboOffset;
                float4 _EdenDayGoboScale;
                float _EdenDayGoboBoost;
                float4 _EdenNightGoboOffset;
                float4 _EdenNightGoboScale;
                half4 _EdenNightShadowColor;
                float _EdenNightShadowStrength;
                half4 _EdenNightGlowColor;
                float _EdenNightGlowIntensity;

                half4 _MothhavenSunColor;
                float _MothhavenSunIntensity;
                half4 _MothhavenNightMistColor;
                float _MothhavenNightMistIntensity;

                float _ShoreStart;
                float _WaterThreshold;
                half4 _DayShoreCopingColor;
                half4 _NightShoreCopingColor;
                half4 _DayBedShallowColor;
                half4 _DayBedDeepColor;
                half4 _NightBedColor;
                half4 _BedCausticColor;
                float _BedCausticStrength;

                half4 _CompassDayColor;
                half4 _CompassNightColor;
                float _CompassStrength;
                float _CompassNightEmissive;

                float _DiffuseWrap;
                float _ShadowStrength;
                float _DayAmbientScale;
                float _NightDirectScale;
                half4 _NightDirectTint;
                half4 _NightSkyAmbient;
                half4 _NightGroundAmbient;
                half4 _NightRimColor;
                float _NightRimStrength;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = posInputs.positionCS;
                o.positionWS = posInputs.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uvTop = input.uvTop;
                o.uvMask = input.uvMask;
                o.color = input.color;
                o.shadowCoord = GetShadowCoord(posInputs);
                o.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half nightT = saturate((half)((_UseGlobalNightBlend > 0.5 && _SolumbraGlobalNightActive > 0.5)
                    ? _SolumbraGlobalNightBlend
                    : _NightBlend));
                half dayT = 1.0h - nightT;

                half3 geomN = normalize((half3)i.normalWS);

                // Un-padded cluster UV q in [0..1] (x: left->right, y: 0=front -> 1=back apex)
                float2 q = (i.uvMask - float2(0.12, 0.16)) / float2(0.76, 0.72);
                float inQ = step(0.001, q.x) * step(q.x, 0.999) * step(0.001, q.y) * step(q.y, 0.999);

                // 1. Dual-phase Top Ground Albedo & subtle top normal perturbation
                float2 groundUV = i.uvTop * _TopTiling;
                half3 dayTop = SAMPLE_TEXTURE2D(_DayTopTex, sampler_DayTopTex, groundUV).rgb * _DayTopTint.rgb;
                half3 nightTop = SAMPLE_TEXTURE2D(_NightTopTex, sampler_DayTopTex, groundUV).rgb * _NightTopTint.rgb;
                half3 topAlbedo = lerp(dayTop, nightTop, nightT);

                half3 nTopD = UnpackNormalScale(SAMPLE_TEXTURE2D(_DayTopNormal, sampler_DayTopTex, groundUV), (half)_TopNormalScale);
                half3 nTopN = UnpackNormalScale(SAMPLE_TEXTURE2D(_NightTopNormal, sampler_DayTopTex, groundUV), (half)_TopNormalScale);
                half3 nTopTS = normalize(lerp(nTopD, nTopN, nightT));
                half3 topN = normalize(half3(geomN.x + nTopTS.x * 0.45h, geomN.y, geomN.z + nTopTS.y * 0.45h));

                // 2. Mothhaven Quiet Moss Rim Layer (Blends Calm Ground Clearing <-> Quiet Velvety Moss)
                half mossFactor = 0.0h;
                if (_UseMossRim > 0.5)
                {
                    float rawMoss = SAMPLE_TEXTURE2D(_MossRimMask, sampler_WaterMask, i.uvMask).r;
                    float edgeNoise = (ValueNoise(i.positionWS.xz * 2.4) - 0.5) * _MossEdgeWobble
                                    + (ValueNoise(i.positionWS.xz * 6.2) - 0.5) * (_MossEdgeWobble * 0.45);
                    mossFactor = (half)smoothstep(0.32, 0.68, rawMoss + edgeNoise);

                    float2 mossUV = i.uvTop * _MossTiling;
                    half3 dayMoss = SAMPLE_TEXTURE2D(_DayMossTex, sampler_DayTopTex, mossUV).rgb;
                    half3 nightMoss = SAMPLE_TEXTURE2D(_NightMossTex, sampler_DayTopTex, mossUV).rgb;
                    half3 mossCol = lerp(dayMoss, nightMoss, nightT);
                    topAlbedo = lerp(topAlbedo, mossCol, mossFactor);
                }

                // 3. Water Mask (Starwell 2-Lobe Basin) & Dry-Shore Mask
                float maskVal = (_SolumbraMode > 2.5)
                    ? SAMPLE_TEXTURE2D(_WaterMask, sampler_WaterMask, i.uvMask).r
                    : 0.0;
                float dryMask = 1.0 - smoothstep(_ShoreStart * 0.35, _WaterThreshold * 0.72, maskVal);

                // Subtle dry interior hex seam & top bevel edge highlight
                half seamCrease = saturate((half)(i.color.r * dryMask)) * (half)_SeamCreaseTint;
                topAlbedo = lerp(topAlbedo, topAlbedo * lerp(half3(0.62h, 0.56h, 0.48h), half3(0.46h, 0.48h, 0.66h), nightT), seamCrease);

                half bevelRim = saturate((half)(i.color.r * 0.45 + (1.0 - geomN.y) * 1.8)) * (half)(dryMask * _BevelRimHighlight);
                topAlbedo += lerp(half3(0.98h, 0.94h, 0.84h), half3(0.68h, 0.78h, 1.0h), nightT) * bevelRim;

                // 4. Biome-Specific Cluster Projections (Additive/Emissive Accents accumulated separately!)
                half3 surfaceEmissive = half3(0.0h, 0.0h, 0.0h);
                half goboShadowDampen = 1.0h;

                // --- MODE 1: EDEN (Day Stained Glass Caustics + Night Radial Shadow Lantern & Bird) ---
                if (_SolumbraMode > 0.5 && _SolumbraMode < 1.5)
                {
                    if (dayT > 0.005h)
                    {
                        float2 sgUV = (q - float2(0.5, 0.5) - _EdenDayGoboOffset.xy) / max(_EdenDayGoboScale.xy, float2(0.1, 0.1)) + float2(0.5, 0.5);
                        float inSG = step(0.002, sgUV.x) * step(sgUV.x, 0.998) * step(0.002, sgUV.y) * step(sgUV.y, 0.998);
                        half3 sgRGB = SAMPLE_TEXTURE2D(_EdenDayGoboTex, sampler_WaterMask, saturate(sgUV)).rgb * (half)inSG;
                        half sgLum = dot(sgRGB, half3(0.299h, 0.587h, 0.114h));
                        half sgMask = saturate(smoothstep(0.04h, 0.52h, sgLum) * (half)_EdenDayGoboBoost);
                        // True optical stained-glass light filtering: richly tints sunlit marble rose/coral/amber without washing to white!
                        half3 jewelColor = saturate(sgRGB * 1.18h);
                        half3 filteredMarble = topAlbedo * lerp(half3(1.0h, 1.0h, 1.0h), jewelColor * 1.10h + half3(0.10h, 0.03h, 0.05h), sgMask * 0.88h);
                        topAlbedo = lerp(topAlbedo, filteredMarble, dayT);
                        // Gentle warm sunlit core lift on brightest stained-glass flower petals
                        half hotCore = smoothstep(0.45h, 0.95h, sgLum);
                        surfaceEmissive += jewelColor * (hotCore * (half)(_EdenDayGoboBoost * 0.24)) * dayT;
                    }

                    if (nightT > 0.005h)
                    {
                        float2 nlUV = (q - float2(0.5, 0.5) - _EdenNightGoboOffset.xy) / max(_EdenNightGoboScale.xy, float2(0.1, 0.1)) + float2(0.5, 0.5);
                        float inNL = step(0.002, nlUV.x) * step(nlUV.x, 0.998) * step(0.002, nlUV.y) * step(nlUV.y, 0.998);
                        half2 nlRG = SAMPLE_TEXTURE2D(_EdenNightGoboTex, sampler_WaterMask, saturate(nlUV)).rg * (half)inNL;
                        half shMask = nlRG.r;
                        // G is ALREADY multiplied by (1 - R) in QA02 texture -> never double multiply!
                        half glowPool = nlRG.g;

                        // Cool cast shadow of vine trellis + soaring front-left bird
                        half shAmt = saturate(shMask * (half)_EdenNightShadowStrength) * nightT;
                        topAlbedo = lerp(topAlbedo, topAlbedo * _EdenNightShadowColor.rgb, shAmt);
                        goboShadowDampen = lerp(1.0h, 0.36h, shAmt);

                        // Warm golden-amber candlelight pool shining through open dome filigree onto lavender marble!
                        half3 warmCandle = lerp(topAlbedo, half3(0.88h, 0.68h, 0.48h), 0.55h) * _EdenNightGlowColor.rgb;
                        surfaceEmissive += warmCandle * (glowPool * (half)_EdenNightGlowIntensity * nightT * 0.72h);
                    }
                }
                // --- MODE 2: MOTHHAVEN (Day Dappled Canopy Sun + Night Mist Clearing & Moss Biolum) ---
                else if (_SolumbraMode > 1.5 && _SolumbraMode < 2.5)
                {
                    if (dayT > 0.005h)
                    {
                        half sunPatch = SAMPLE_TEXTURE2D(_MothhavenSunGoboTex, sampler_WaterMask, saturate(q)).r * (half)inQ;
                        // Subtle canopy shade contrast outside sunlit dapples so warm golden patches pop across the Y-clearing!
                        half shadeDip = lerp(0.84h, 1.04h, smoothstep(0.08h, 0.55h, sunPatch));
                        topAlbedo = lerp(topAlbedo, topAlbedo * shadeDip, (1.0h - mossFactor * 0.65h) * dayT);
                        surfaceEmissive += topAlbedo * _MothhavenSunColor.rgb * (sunPatch * (half)_MothhavenSunIntensity * dayT * 0.54h);
                    }
                    if (nightT > 0.005h)
                    {
                        half clearingMask = 1.0h - mossFactor;
                        half sunArea = SAMPLE_TEXTURE2D(_MothhavenSunGoboTex, sampler_WaterMask, saturate(q)).r * (half)inQ;
                        surfaceEmissive += topAlbedo * _MothhavenNightMistColor.rgb * (saturate(clearingMask * 0.38h + sunArea * 0.50h) * (half)_MothhavenNightMistIntensity * nightT);
                        // Optional soft moss glow (disabled when _MothhavenMossNightGlow == 0 to avoid outline banding)
                        if (_MothhavenMossNightGlow > 0.001)
                        {
                            half mossEdge = smoothstep(0.25h, 0.65h, mossFactor) * (1.0h - smoothstep(0.65h, 0.95h, mossFactor));
                            surfaceEmissive += _MothhavenMossGlowColor.rgb * (mossEdge * (half)_MothhavenMossNightGlow * nightT);
                        }
                    }
                }
                // --- MODE 3: STARWELL (Dry Shore Compass Gold/Silver Relief + 2-Lobe Coping & Basin Bed) ---
                else if (_SolumbraMode > 2.5)
                {
                    // Crisp anti-shimmer Compass & Orbital Arcs strictly on dry stone shore (0 water bleed!)
                    half2 compRG = SAMPLE_TEXTURE2D(_StarwellCompassTex, sampler_StarwellCompassTex, saturate(q)).rg * (half)inQ;
                    half rawComp = lerp(compRG.r, compRG.g, nightT);
                    half compassMask = smoothstep(0.12h, 0.62h, rawComp) * (half)saturate(dryMask * 1.15) * (half)_CompassStrength;
                    half3 compassCol = lerp(_CompassDayColor.rgb, _CompassNightColor.rgb, nightT);
                    topAlbedo = lerp(topAlbedo, compassCol, saturate(compassMask));
                    // Day: burnished antique bronze-gold inlay relies on rich dark-gold contrast (no pale white washout!); Night: crisp silver gleam!
                    surfaceEmissive += compassCol * (compassMask * lerp(0.02h, (half)_CompassNightEmissive, nightT));

                    // Raised sculpted stone coping band bordering the 2-lobe basin
                    float copingBand = smoothstep(0.01, _ShoreStart + 0.06, maskVal) * (1.0 - smoothstep(_ShoreStart + 0.06, _WaterThreshold - 0.02, maskVal));
                    half3 copingCol = lerp(_DayShoreCopingColor.rgb, _NightShoreCopingColor.rgb, nightT);
                    topAlbedo = lerp(topAlbedo, copingCol, (half)(copingBand * 0.55));

                    // Submerged 2-lobe basin bed (Day sunlit turquoise-sand + caustics | Night deep cosmic indigo)
                    float shoreT = smoothstep(_ShoreStart, _WaterThreshold, maskVal);
                    float deepT = saturate((maskVal - _WaterThreshold) / max(0.08, 1.0 - _WaterThreshold));
                    half3 dayBed = lerp(_DayBedShallowColor.rgb, _DayBedDeepColor.rgb, (half)smoothstep(0.0, 0.85, deepT));

                    float subMask = smoothstep(_WaterThreshold - 0.02, _WaterThreshold + 0.06, maskVal);
                    if (subMask > 0.001 && dayT > 0.01h && _BedCausticStrength > 0.001)
                    {
                        float t = _Time.y * 0.065;
                        float2 cUV1 = i.uvTop * 0.42 + float2(t, t * 0.55);
                        float2 cUV2 = i.uvTop * 0.54 + float2(-t * 0.72 + 0.31, -t * 0.44 + 0.67);
                        half c1 = dot(SAMPLE_TEXTURE2D(_CausticsTex, sampler_DayTopTex, cUV1).rgb, half3(0.33h, 0.34h, 0.33h));
                        half c2 = dot(SAMPLE_TEXTURE2D(_CausticsTex, sampler_DayTopTex, cUV2).rgb, half3(0.33h, 0.34h, 0.33h));
                        half cVal = smoothstep(0.45h, 0.88h, (c1 + c2) * 0.65h);
                        dayBed += _BedCausticColor.rgb * cVal * (half)(subMask * _BedCausticStrength) * dayT;
                    }

                    half3 basinBed = lerp(dayBed, _NightBedColor.rgb, nightT);
                    topAlbedo = lerp(topAlbedo, basinBed, (half)shoreT);
                }

                // 5. Outer Cliff Wall vs Top Cap Blend (Hand-Painted Day & Night Cliff Strips!)
                half wallMask = saturate((half)i.color.g);
                half normalTopMask = smoothstep((half)_BevelEdge1, (half)_BevelEdge2, geomN.y);
                half isTop = saturate(normalTopMask * (1.0h - wallMask * 0.92h));

                half heightGrad = saturate((half)i.color.b);
                float2 sideUV = float2(i.uvTop.x * _SideTilingX, (float)heightGrad);
                half3 daySide = SAMPLE_TEXTURE2D(_DaySideTex, sampler_DaySideTex, sideUV).rgb * _DaySideTint.rgb;
                half3 nightSide = SAMPLE_TEXTURE2D(_NightSideTex, sampler_DaySideTex, sideUV).rgb * _NightSideTint.rgb;
                half3 sideAlbedo = lerp(daySide, nightSide, nightT);

                // Side subtle normal relief
                half3 nSideD = UnpackNormalScale(SAMPLE_TEXTURE2D(_DaySideNormal, sampler_DaySideTex, sideUV), (half)_SideNormalScale);
                half3 nSideN = UnpackNormalScale(SAMPLE_TEXTURE2D(_NightSideNormal, sampler_DaySideTex, sideUV), (half)_SideNormalScale);
                half3 nSideTS = normalize(lerp(nSideD, nSideN, nightT));
                half3 sideTangent = normalize(cross(half3(0.0h, 1.0h, 0.0h), geomN) + half3(0.0001h, 0.0h, 0.0h));
                half3 sideN = normalize(geomN + sideTangent * (nSideTS.x * 0.35h) + half3(0.0h, nSideTS.y * 0.35h, 0.0h));

                half3 albedo = lerp(sideAlbedo, topAlbedo, isTop) * _DisasterTint.rgb;
                half3 N = normalize(lerp(sideN, topN, isTop));
                surfaceEmissive *= isTop;

                // 6. Isolated Dual-Phase Stylized Lighting (ZERO HexClusterGround warm-day clamp!)
                float4 shadowCoord = i.shadowCoord;
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                Light mainLight = GetMainLight(shadowCoord);

                half3 lightDir = normalize((half3)mainLight.direction + half3(0.001h, 0.001h, 0.001h));
                half lightLum = dot((half3)mainLight.color, half3(0.299h, 0.587h, 0.114h));
                half3 daySunColor = lightLum > 0.05h ? (half3)mainLight.color : half3(1.02h, 0.96h, 0.86h);
                if (lightLum <= 0.05h)
                {
                    lightDir = normalize(half3(-0.45h, 0.78h, -0.42h));
                }

                half3 directColor = lerp(daySunColor, _NightDirectTint.rgb * (half)_NightDirectScale, nightT);
                half NdotL = dot(N, lightDir);
                half wrapped = saturate((NdotL + (half)_DiffuseWrap) / (1.0h + (half)_DiffuseWrap));
                half effShadowStr = lerp((half)_ShadowStrength, (half)_ShadowStrength * 0.55h, nightT);
                half shadowFactor = lerp(1.0h - effShadowStr, 1.0h, (half)mainLight.shadowAttenuation);

                // Day SH ambient vs Rich Twilight Night Ambient (completely decoupled from global sky!)
                half3 dayAmbient = max(SampleSH(N), lerp(half3(0.30h, 0.27h, 0.24h), half3(0.44h, 0.45h, 0.50h), saturate(N.y * 0.5h + 0.5h)));
                half3 nightAmbient = lerp(_NightGroundAmbient.rgb, _NightSkyAmbient.rgb, saturate(N.y * 0.5h + 0.5h));
                half3 indirect = lerp(dayAmbient * (half)_DayAmbientScale, nightAmbient, nightT);

                half3 litRGB = albedo * (directColor * wrapped * shadowFactor * 0.88h * goboShadowDampen + indirect);

                // URP Additional Lights (e.g. ED-01B isolated warm lantern Point Light with Light Layers!)
                #ifdef _ADDITIONAL_LIGHTS
                uint additionalCount = GetAdditionalLightsCount();
                #ifdef _LIGHT_LAYERS
                uint meshRenderingLayers = GetMeshRenderingLayer();
                #endif
                for (uint li = 0u; li < additionalCount; ++li)
                {
                    Light addLight = GetAdditionalLight(li, i.positionWS);
                    #ifdef _LIGHT_LAYERS
                    if (IsMatchingLightLayer(addLight.layerMask, meshRenderingLayers))
                    #endif
                    {
                        half addNdotL = saturate((dot(N, (half3)addLight.direction) + (half)_DiffuseWrap) / (1.0h + (half)_DiffuseWrap));
                        litRGB += albedo * (half3)addLight.color * (addNdotL * (half)(addLight.distanceAttenuation * addLight.shadowAttenuation) * goboShadowDampen);
                    }
                }
                #endif

                // Soft moonlit Fresnel bevel rim at night so hex silhouettes pop crisply
                if (nightT > 0.01h && _NightRimStrength > 0.001)
                {
                    half3 V = normalize((half3)(GetCameraPositionWS() - i.positionWS));
                    half rim = pow(1.0h - saturate(dot(N, V)), 3.2h) * (half)_NightRimStrength * nightT;
                    litRGB += _NightRimColor.rgb * rim * (0.45h + 0.55h * isTop);
                }

                half dormantT = saturate((half)_DormantBlend);
                half3 finalRGB = litRGB + surfaceEmissive * (1.0h - dormantT * 0.78h);
                if (dormantT > 0.001h)
                {
                    half luma = dot(finalRGB, half3(0.299h, 0.587h, 0.114h));
                    half3 slumberTint = lerp(half3(0.86h, 0.90h, 1.02h), half3(0.92h, 0.90h, 0.96h), nightT);
                    half3 muted = lerp(finalRGB, half3(luma, luma, luma) * slumberTint, dormantT * 0.34h);
                    finalRGB = lerp(finalRGB, muted * 0.74h, dormantT);
                }
                finalRGB = MixFog(finalRGB, i.fogFactor);
                return half4(finalRGB, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    o.positionCS.z = min(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    o.positionCS.z = max(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return o;
            }

            half4 ShadowPassFragment(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings DepthVert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }

            half DepthFrag(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex DepthNormVert
            #pragma fragment DepthNormFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
            };

            Varyings DepthNormVert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 DepthNormFrag(Varyings i) : SV_Target
            {
                return half4(normalize(i.normalWS), 0.0h);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
