Shader "LumiWorld/UI/AtmosphericEdgeOverlay"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _SandstormTex ("Sandstorm Painted Frame (RGBA)", 2D) = "black" {}
        _HeatwaveTex ("Heatwave Painted Frame (RGBA)", 2D) = "black" {}
        _VolcanicTex ("Volcanic Painted Basalt Frame (RGBA)", 2D) = "black" {}
        _VolcanicEmissiveTex ("Volcanic Magma Veins Mask (RGB)", 2D) = "black" {}
        _FrostGaleTex ("FrostGale Painted Frame (RGBA)", 2D) = "black" {}
        _BlizzardTex ("Blizzard Painted Frame (RGBA)", 2D) = "black" {}
        _HailstormTex ("Hailstorm Painted Glacier Frame (RGBA)", 2D) = "black" {}
        _HailstormEmissiveTex ("Hailstorm Cryo Veins Mask (RGB)", 2D) = "black" {}
        _Island12FrameTex ("Island 1-2 Active Painted Frame (RGBA)", 2D) = "black" {}
        _Island12EmissiveTex ("Island 1-2 Active Emissive Mask (RGB)", 2D) = "black" {}

        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Mode ("Mode (0-2 IS3, 3-5 IS4, 6=RainSquall, 7=Drought, 8=DampMist, 9=Cyclone, 10=Monsoon)", Float) = 0
        _Intensity ("Envelope Intensity", Range(0, 1)) = 0
        _AnimTime ("Unscaled Animation Time", Float) = 0
        _Aspect ("Viewport Aspect (W/H)", Float) = 1.7778
        _EdgeScale ("Border Intensity Scale", Range(0.5, 1.5)) = 1.0

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "AtmosphericEdgeOverlayPass"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);            SAMPLER(sampler_MainTex);
            TEXTURE2D(_SandstormTex);       SAMPLER(sampler_SandstormTex);
            TEXTURE2D(_HeatwaveTex);        SAMPLER(sampler_HeatwaveTex);
            TEXTURE2D(_VolcanicTex);        SAMPLER(sampler_VolcanicTex);
            TEXTURE2D(_VolcanicEmissiveTex); SAMPLER(sampler_VolcanicEmissiveTex);
            TEXTURE2D(_FrostGaleTex);       SAMPLER(sampler_FrostGaleTex);
            TEXTURE2D(_BlizzardTex);        SAMPLER(sampler_BlizzardTex);
            TEXTURE2D(_HailstormTex);       SAMPLER(sampler_HailstormTex);
            TEXTURE2D(_HailstormEmissiveTex); SAMPLER(sampler_HailstormEmissiveTex);
            TEXTURE2D(_Island12FrameTex);   SAMPLER(sampler_Island12FrameTex);
            TEXTURE2D(_Island12EmissiveTex); SAMPLER(sampler_Island12EmissiveTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float _Mode;
                float _Intensity;
                float _AnimTime;
                float _Aspect;
                float _EdgeScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            float2 Hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color * _Color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                if (_Intensity <= 0.001) return half4(0, 0, 0, 0);

                float2 uv = IN.uv;
                float t = _AnimTime;
                float aspect = max(0.5, _Aspect);
                float2 centered = uv - 0.5;
                float2 aspectP = float2(centered.x * aspect, centered.y);
                float angle = atan2(centered.y, centered.x + 1e-5);
                float edgePin = smoothstep(0.0, 0.055, min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y)));
                float radialDist = length(centered);

                half3 outRgb = half3(0, 0, 0);
                float outAlpha = 0.0;

                if (_Mode < 0.5)
                {
                    // ================================================================
                    // MODE 0: SANDSTORM — Painted silky sand ribbons + flowing wind wave & flying dust sparkles
                    // ================================================================
                    // Subtle dynamic inward swell + organic billowing wind distortion pinned at screen edges
                    float swell = lerp(1.07, 1.00, _Intensity) + sin(t * 2.3) * 0.012;
                    float2 baseUV = (uv - 0.5) * swell + 0.5;
                    float2 windWarp = float2(
                        sin(uv.y * 10.0 - t * 3.4 + uv.x * 4.0) * 0.012,
                        cos(uv.x * 8.5 - t * 2.8) * 0.010
                    ) * edgePin;

                    float2 sampleUV1 = saturate(baseUV + windWarp);
                    float2 sampleUV2 = saturate(baseUV - windWarp * 0.75 + float2(sin(t * 2.0) * 0.006, cos(t * 1.7) * 0.005) * edgePin);

                    half4 frameA = SAMPLE_TEXTURE2D(_SandstormTex, sampler_SandstormTex, sampleUV1);
                    half4 frameB = SAMPLE_TEXTURE2D(_SandstormTex, sampler_SandstormTex, sampleUV2);

                    // Flowing golden shimmer highlight sweeping clockwise around the ribbons
                    float sweep = 0.5 + 0.5 * sin(angle * 2.0 - t * 3.6 + radialDist * 6.0);
                    half3 sandCol = lerp(frameA.rgb, frameB.rgb, 0.35);
                    sandCol *= lerp(0.95, 1.24, sweep * 0.75);
                    sandCol += half3(1.0, 0.92, 0.72) * (sweep * frameA.a * 0.16);

                    // Fast-moving sunlit sand sparkles zipping across the painted border ribbons
                    float2 sparkUV = aspectP * 24.0 + float2(-t * 7.5, -t * 2.1);
                    float2 sCell = floor(sparkUV);
                    float2 sFrac = frac(sparkUV) - 0.5;
                    float sRnd = Hash22(sCell + 13.7).x;
                    float sDot = step(0.84, sRnd) * smoothstep(0.24, 0.03, length(sFrac)) *
                                 (0.55 + 0.45 * sin(t * 14.0 + sRnd * 32.0));
                    float sparkMask = smoothstep(0.06, 0.42, frameA.a);
                    float spark = sDot * sparkMask;

                    outRgb = sandCol + half3(1.0, 0.97, 0.85) * spark * 1.15;
                    outAlpha = saturate(max(frameA.a, frameB.a * 0.85) * 0.96 + spark * 0.75);
                }
                else if (_Mode < 1.5)
                {
                    // ================================================================
                    // MODE 1: HEATWAVE — Painted coral-amber curling heatwaves + rising shimmer ripples
                    // ================================================================
                    float breath = lerp(1.06, 1.00, _Intensity) + sin(t * 2.8) * 0.015;
                    float2 baseUV = (uv - 0.5) * breath + 0.5;

                    // Vertical rising thermal mirage ripple distortion along border flames
                    float2 heatWarp = float2(
                        sin(uv.y * 16.0 - t * 5.2 + uv.x * 5.0) * 0.011,
                        cos(uv.x * 12.0 - t * 3.9) * 0.013
                    ) * edgePin;

                    half4 heatA = SAMPLE_TEXTURE2D(_HeatwaveTex, sampler_HeatwaveTex, saturate(baseUV + heatWarp));
                    half4 heatB = SAMPLE_TEXTURE2D(_HeatwaveTex, sampler_HeatwaveTex, saturate(baseUV - heatWarp * 0.65));

                    float wavePulse = 0.5 + 0.5 * sin(uv.y * 14.0 - t * 5.4 + uv.x * 6.0);
                    half3 heatCol = lerp(heatA.rgb, heatB.rgb, 0.35);
                    heatCol *= lerp(0.96, 1.28, wavePulse * 0.72);
                    heatCol += half3(1.0, 0.78, 0.40) * (wavePulse * heatA.a * 0.18);

                    // Subtle rising hot-air sun sparks along the fiery perimeter
                    float2 sparkUV = aspectP * 20.0 + float2(sin(t * 2.1 + aspectP.y * 4.0) * 0.35, -t * 4.2);
                    float2 sCell = floor(sparkUV);
                    float2 sFrac = frac(sparkUV) - 0.5;
                    float sRnd = Hash22(sCell + 29.1).x;
                    float spark = step(0.87, sRnd) * smoothstep(0.22, 0.03, length(sFrac)) *
                                  (0.5 + 0.5 * sin(t * 11.0 + sRnd * 25.0)) * smoothstep(0.08, 0.45, heatA.a);

                    outRgb = heatCol + half3(1.0, 0.92, 0.68) * spark * 1.1;
                    outAlpha = saturate(max(heatA.a, heatB.a * 0.85) * 0.94 + spark * 0.7);
                }
                else if (_Mode < 2.5)
                {
                    // ================================================================
                    // MODE 2: VOLCANIC ERUPTION — Painted angular basalt rock corners + pulsing flowing magma veins & rising embers
                    // ================================================================
                    // Rock plates creep smoothly inward from corners during ease-in and retract during ease-out!
                    float creepScale = lerp(1.11, 1.00, _Intensity);
                    float tremor = sin(t * 26.0) * 0.0018 * _Intensity * edgePin;
                    float2 rockUV = (uv - 0.5) * creepScale + 0.5 + float2(tremor, -tremor * 0.6);

                    bool inBounds = rockUV.x >= 0.0 && rockUV.x <= 1.0 && rockUV.y >= 0.0 && rockUV.y <= 1.0;
                    float2 clampedUV = saturate(rockUV);
                    half4 rockSample = SAMPLE_TEXTURE2D(_VolcanicTex, sampler_VolcanicTex, clampedUV);
                    half3 magmaSample = SAMPLE_TEXTURE2D(_VolcanicEmissiveTex, sampler_VolcanicEmissiveTex, clampedUV).rgb;

                    // Travelling molten magma surge waves flowing actively through ONLY the painted lava cracks!
                    float veinSurgeA = 0.5 + 0.5 * sin(t * 5.2 - radialDist * 16.0 + angle * 2.0);
                    float veinSurgeB = 0.5 + 0.5 * cos(t * 3.8 + uv.x * 12.0 - uv.y * 10.0);
                    float magmaBoost = lerp(0.55, 1.95, saturate(veinSurgeA * 0.65 + veinSurgeB * 0.35));

                    // Warm fiery ambient glow radiating gently inward from the rocky corners
                    float cornerHalo = smoothstep(0.42, 0.72, radialDist) * (0.22 + 0.14 * veinSurgeA);

                    // Animated rising volcanic ember sparks drifting up from all 4 rocky corners
                    float2 emberUV = aspectP * 18.0 + float2(sin(t * 1.9 + aspectP.y * 4.5) * 0.45, -t * 3.8);
                    float2 eCell = floor(emberUV);
                    float2 eFrac = frac(emberUV) - 0.5;
                    float eRnd = Hash22(eCell + 53.4).x;
                    float ember = step(0.85, eRnd) * smoothstep(0.22, 0.03, length(eFrac)) *
                                  (0.55 + 0.45 * sin(t * 12.0 + eRnd * 30.0)) * smoothstep(0.32, 0.64, radialDist);

                    half3 rockCol = rockSample.rgb + magmaSample * magmaBoost;
                    half3 haloCol = lerp(half3(0.95, 0.28, 0.05), half3(1.0, 0.72, 0.22), veinSurgeA);

                    float rockA = inBounds ? rockSample.a : 0.0;
                    outRgb = lerp(haloCol, rockCol, rockA);
                    outRgb += half3(1.0, 0.85, 0.38) * ember * 1.45;
                    outAlpha = saturate(max(rockA * 0.98, cornerHalo) + ember * 0.92);
                }
                else if (_Mode < 3.5)
                {
                    // ================================================================
                    // MODE 3: FROST GALE (Tier 1 Light) — Delicate snow-white/pale-blue drifting wind mist & diamond-dust glints
                    // ================================================================
                    float breath = lerp(1.06, 1.00, _Intensity) + sin(t * 2.2) * 0.010;
                    float2 baseUV = (uv - 0.5) * breath + 0.5;
                    float2 windWarp = float2(
                        sin(uv.y * 11.0 - t * 3.8 + uv.x * 4.5) * 0.010,
                        cos(uv.x * 9.0 - t * 2.4) * 0.007
                    ) * edgePin;

                    half4 frostA = SAMPLE_TEXTURE2D(_FrostGaleTex, sampler_FrostGaleTex, saturate(baseUV + windWarp));
                    half4 frostB = SAMPLE_TEXTURE2D(_FrostGaleTex, sampler_FrostGaleTex, saturate(baseUV - windWarp * 0.6));

                    float shimmer = 0.5 + 0.5 * sin(uv.x * 10.0 - t * 4.4 + uv.y * 5.0);
                    half3 frostCol = lerp(frostA.rgb, frostB.rgb, 0.35);
                    frostCol *= lerp(0.94, 1.16, shimmer * 0.65);

                    float2 glintUV = aspectP * 24.0 + float2(-t * 6.8, -t * 1.2);
                    float2 gCell = floor(glintUV);
                    float2 gFrac = frac(glintUV) - 0.5;
                    float gRnd = Hash22(gCell + 41.3).x;
                    float glint = step(0.88, gRnd) * smoothstep(0.20, 0.02, length(gFrac)) *
                                  (0.5 + 0.5 * sin(t * 13.0 + gRnd * 28.0)) * smoothstep(0.08, 0.40, frostA.a);

                    outRgb = frostCol + half3(0.92, 0.98, 1.0) * glint * 0.95;
                    outAlpha = saturate(max(frostA.a, frostB.a * 0.85) * 0.90 + glint * 0.60);
                }
                else if (_Mode < 4.5)
                {
                    // ================================================================
                    // MODE 4: BLIZZARD (Tier 2 Medium) — Sweeping clockwise snow-white & glacial-blue blizzard ribbons + snow flecks
                    // ================================================================
                    float swell = lerp(1.07, 1.00, _Intensity) + sin(t * 2.6) * 0.013;
                    float2 baseUV = (uv - 0.5) * swell + 0.5;
                    float2 swirlWarp = float2(
                        sin(uv.y * 11.0 - t * 4.2 + uv.x * 4.5) * 0.013,
                        cos(uv.x * 9.5 - t * 3.4) * 0.011
                    ) * edgePin;

                    half4 blizA = SAMPLE_TEXTURE2D(_BlizzardTex, sampler_BlizzardTex, saturate(baseUV + swirlWarp));
                    half4 blizB = SAMPLE_TEXTURE2D(_BlizzardTex, sampler_BlizzardTex, saturate(baseUV - swirlWarp * 0.72 + float2(sin(t * 2.2) * 0.006, cos(t * 1.9) * 0.005) * edgePin));

                    float sweep = 0.5 + 0.5 * sin(angle * 2.0 - t * 4.2 + radialDist * 6.5);
                    half3 blizCol = lerp(blizA.rgb, blizB.rgb, 0.35);
                    blizCol *= lerp(0.94, 1.18, sweep * 0.70);
                    blizCol += half3(0.84, 0.95, 1.0) * (sweep * blizA.a * 0.14);

                    float2 snowUV = aspectP * 22.0 + float2(-t * 8.2, -t * 3.2);
                    float2 sCell = floor(snowUV);
                    float2 sFrac = frac(snowUV) - 0.5;
                    float sRnd = Hash22(sCell + 71.9).x;
                    float flake = step(0.84, sRnd) * smoothstep(0.24, 0.03, length(sFrac)) *
                                  (0.55 + 0.45 * sin(t * 14.0 + sRnd * 32.0)) * smoothstep(0.06, 0.40, blizA.a);

                    outRgb = blizCol + half3(0.94, 0.98, 1.0) * flake * 1.05;
                    outAlpha = saturate(max(blizA.a, blizB.a * 0.85) * 0.94 + flake * 0.72);
                }
                else if (_Mode < 5.5)
                {
                    // ================================================================
                    // MODE 5: HAILSTORM (Tier 3 Heavy) — Dark Frostspire slate-ice corners + pulsing cryogenic cyan cracks & frost shards
                    // ================================================================
                    float creepScale = lerp(1.11, 1.00, _Intensity);
                    float tremor = sin(t * 24.0) * 0.0016 * _Intensity * edgePin;
                    float2 iceUV = (uv - 0.5) * creepScale + 0.5 + float2(tremor, -tremor * 0.6);

                    bool inBounds = iceUV.x >= 0.0 && iceUV.x <= 1.0 && iceUV.y >= 0.0 && iceUV.y <= 1.0;
                    float2 clampedUV = saturate(iceUV);
                    half4 frameSample = SAMPLE_TEXTURE2D(_HailstormTex, sampler_HailstormTex, clampedUV);
                    half3 cryoSample = SAMPLE_TEXTURE2D(_HailstormEmissiveTex, sampler_HailstormEmissiveTex, clampedUV).rgb;

                    float veinSurgeA = 0.5 + 0.5 * sin(t * 5.4 - radialDist * 16.0 + angle * 2.0);
                    float veinSurgeB = 0.5 + 0.5 * cos(t * 4.0 + uv.x * 12.0 - uv.y * 10.0);
                    float cryoBoost = lerp(0.50, 1.85, saturate(veinSurgeA * 0.65 + veinSurgeB * 0.35));

                    float cornerHalo = smoothstep(0.44, 0.74, radialDist) * (0.20 + 0.12 * veinSurgeA);

                    float2 shardUV = aspectP * 19.0 + float2(-t * 3.0, t * 5.2);
                    float2 cCell = floor(shardUV);
                    float2 cFrac = frac(shardUV) - 0.5;
                    float cRnd = Hash22(cCell + 89.2).x;
                    float crystalGlint = step(0.86, cRnd) * smoothstep(0.22, 0.03, length(cFrac)) *
                                         (0.55 + 0.45 * sin(t * 13.0 + cRnd * 30.0)) * smoothstep(0.32, 0.64, radialDist);

                    half3 iceCol = frameSample.rgb + cryoSample * cryoBoost;
                    half3 haloCol = lerp(half3(0.14, 0.48, 0.76), half3(0.45, 0.88, 1.0), veinSurgeA);

                    float frameA = inBounds ? frameSample.a : 0.0;
                    outRgb = lerp(haloCol, iceCol, frameA);
                    outRgb += half3(0.75, 0.96, 1.0) * crystalGlint * 1.35;
                    outAlpha = saturate(max(frameA * 0.98, cornerHalo) + crystalGlint * 0.85);
                }
                else if (_Mode < 6.5)
                {
                    // ================================================================
                    // MODE 6: RAIN SQUALL (Starter T1) — Cool rain-sky mist curls + slanted fine rain glints
                    // ================================================================
                    float breath = lerp(1.06, 1.00, _Intensity) + sin(t * 2.4) * 0.010;
                    float2 baseUV = (uv - 0.5) * breath + 0.5;
                    float2 rainWarp = float2(
                        sin(uv.y * 11.0 - t * 3.6 + uv.x * 4.0) * 0.009,
                        cos(uv.x * 9.0 + t * 3.2) * 0.008
                    ) * edgePin;

                    half4 rA = SAMPLE_TEXTURE2D(_Island12FrameTex, sampler_Island12FrameTex, saturate(baseUV + rainWarp));
                    half4 rB = SAMPLE_TEXTURE2D(_Island12FrameTex, sampler_Island12FrameTex, saturate(baseUV - rainWarp * 0.55));

                    float sheen = 0.5 + 0.5 * sin(uv.x * 9.0 - uv.y * 6.0 - t * 4.2);
                    half3 rainCol = lerp(rA.rgb, rB.rgb, 0.35) * lerp(0.95, 1.15, sheen * 0.65);

                    float2 dropUV = aspectP * 24.0 + float2(-t * 2.2, t * 7.8);
                    float2 dCell = floor(dropUV);
                    float2 dFrac = frac(dropUV) - 0.5;
                    float dRnd = Hash22(dCell + 19.3).x;
                    float droplet = step(0.87, dRnd) * smoothstep(0.20, 0.02, length(dFrac * float2(1.8, 0.7))) *
                                    (0.55 + 0.45 * sin(t * 12.0 + dRnd * 24.0)) * smoothstep(0.08, 0.42, rA.a);

                    outRgb = rainCol + half3(0.86, 0.95, 1.0) * droplet * 0.95;
                    outAlpha = saturate(max(rA.a, rB.a * 0.85) * 0.90 + droplet * 0.60);
                }
                else if (_Mode < 7.5)
                {
                    // ================================================================
                    // MODE 7: DROUGHT (Starter T2) — Parched golden-straw tendrils + lazy dry air shimmer & dust flecks
                    // ================================================================
                    float breath = lerp(1.06, 1.00, _Intensity) + sin(t * 2.0) * 0.011;
                    float2 baseUV = (uv - 0.5) * breath + 0.5;
                    float2 dryWarp = float2(
                        sin(uv.y * 13.0 - t * 3.1 + uv.x * 4.5) * 0.008,
                        cos(uv.x * 10.0 - t * 2.4) * 0.009
                    ) * edgePin;

                    half4 dA = SAMPLE_TEXTURE2D(_Island12FrameTex, sampler_Island12FrameTex, saturate(baseUV + dryWarp));
                    half4 dB = SAMPLE_TEXTURE2D(_Island12FrameTex, sampler_Island12FrameTex, saturate(baseUV - dryWarp * 0.6));

                    float dryWave = 0.5 + 0.5 * sin(uv.y * 10.0 - t * 3.4 + uv.x * 5.0);
                    half3 dryCol = lerp(dA.rgb, dB.rgb, 0.35) * lerp(0.95, 1.18, dryWave * 0.65);

                    float2 dustUV = aspectP * 21.0 + float2(-t * 3.2, -t * 1.4);
                    float2 sCell = floor(dustUV);
                    float2 sFrac = frac(dustUV) - 0.5;
                    float sRnd = Hash22(sCell + 37.9).x;
                    float mote = step(0.87, sRnd) * smoothstep(0.22, 0.03, length(sFrac)) *
                                 (0.55 + 0.45 * sin(t * 9.0 + sRnd * 26.0)) * smoothstep(0.08, 0.44, dA.a);

                    outRgb = dryCol + half3(1.0, 0.92, 0.72) * mote * 0.90;
                    outAlpha = saturate(max(dA.a, dB.a * 0.85) * 0.92 + mote * 0.55);
                }
                else if (_Mode < 8.5)
                {
                    // ================================================================
                    // MODE 8: DAMP MIST (Wet T1) — Dreamy lush jade-teal marsh mist + softly pulsing dew spores
                    // ================================================================
                    float breath = lerp(1.05, 1.00, _Intensity) + sin(t * 1.7) * 0.012;
                    float2 baseUV = (uv - 0.5) * breath + 0.5;
                    float2 mistWarp = float2(
                        sin(uv.y * 8.0 - t * 2.1 + uv.x * 3.5) * 0.011,
                        cos(uv.x * 7.5 - t * 1.6) * 0.008
                    ) * edgePin;

                    half4 mA = SAMPLE_TEXTURE2D(_Island12FrameTex, sampler_Island12FrameTex, saturate(baseUV + mistWarp));
                    half4 mB = SAMPLE_TEXTURE2D(_Island12FrameTex, sampler_Island12FrameTex, saturate(baseUV - mistWarp * 0.65));

                    float drift = 0.5 + 0.5 * sin(angle * 2.0 + t * 2.1 + radialDist * 4.5);
                    half3 mistCol = lerp(mA.rgb, mB.rgb, 0.40) * lerp(0.95, 1.14, drift * 0.60);

                    float2 sporeUV = aspectP * 18.0 + float2(sin(t * 1.2 + aspectP.y * 3.0) * 0.35, -t * 1.8);
                    float2 spCell = floor(sporeUV);
                    float2 spFrac = frac(sporeUV) - 0.5;
                    float spRnd = Hash22(spCell + 61.5).x;
                    float spore = step(0.89, spRnd) * smoothstep(0.24, 0.03, length(spFrac)) *
                                  (0.45 + 0.55 * sin(t * 6.5 + spRnd * 22.0)) * smoothstep(0.08, 0.42, mA.a);

                    outRgb = mistCol + half3(0.76, 1.0, 0.92) * spore * 1.05;
                    outAlpha = saturate(max(mA.a, mB.a * 0.85) * 0.90 + spore * 0.65);
                }
                else if (_Mode < 9.5)
                {
                    // ================================================================
                    // MODE 9: CYCLONE (Wet T2) — Sweeping clockwise turquoise-teal gale ribbons + leaf-whipped spray
                    // ================================================================
                    float swell = lerp(1.07, 1.00, _Intensity) + sin(t * 2.8) * 0.013;
                    float2 baseUV = (uv - 0.5) * swell + 0.5;
                    float2 swirlWarp = float2(
                        sin(uv.y * 11.5 - t * 4.6 + uv.x * 4.5) * 0.013,
                        cos(uv.x * 9.5 - t * 3.8) * 0.011
                    ) * edgePin;

                    half4 cA = SAMPLE_TEXTURE2D(_Island12FrameTex, sampler_Island12FrameTex, saturate(baseUV + swirlWarp));
                    half4 cB = SAMPLE_TEXTURE2D(_Island12FrameTex, sampler_Island12FrameTex, saturate(baseUV - swirlWarp * 0.72 + float2(sin(t * 2.4) * 0.006, cos(t * 2.0) * 0.005) * edgePin));

                    float sweep = 0.5 + 0.5 * sin(angle * 2.0 - t * 4.5 + radialDist * 6.5);
                    half3 cycCol = lerp(cA.rgb, cB.rgb, 0.35);
                    cycCol *= lerp(0.94, 1.20, sweep * 0.70);
                    cycCol += half3(0.72, 0.96, 0.98) * (sweep * cA.a * 0.14);

                    float2 sprayUV = aspectP * 22.0 + float2(-t * 8.4, -t * 2.6);
                    float2 sCell = floor(sprayUV);
                    float2 sFrac = frac(sprayUV) - 0.5;
                    float sRnd = Hash22(sCell + 77.3).x;
                    float spray = step(0.85, sRnd) * smoothstep(0.22, 0.03, length(sFrac)) *
                                  (0.55 + 0.45 * sin(t * 14.0 + sRnd * 30.0)) * smoothstep(0.06, 0.42, cA.a);

                    outRgb = cycCol + half3(0.88, 0.99, 1.0) * spray * 1.05;
                    outAlpha = saturate(max(cA.a, cB.a * 0.85) * 0.94 + spray * 0.70);
                }
                else if (_Mode < 10.5)
                {
                    // ================================================================
                    // MODE 10: MONSOON TEMPEST (Wet T3 Boss) — Dark thunderclouds + torrential rain + crackling cyan lightning pulses
                    // ================================================================
                    float creepScale = lerp(1.10, 1.00, _Intensity);
                    float tremor = sin(t * 28.0) * 0.0018 * _Intensity * edgePin;
                    float2 stormUV = (uv - 0.5) * creepScale + 0.5 + float2(tremor, -tremor * 0.6);

                    bool inBounds = stormUV.x >= 0.0 && stormUV.x <= 1.0 && stormUV.y >= 0.0 && stormUV.y <= 1.0;
                    float2 clampedUV = saturate(stormUV);
                    half4 frameSample = SAMPLE_TEXTURE2D(_Island12FrameTex, sampler_Island12FrameTex, clampedUV);
                    half3 boltSample = SAMPLE_TEXTURE2D(_Island12EmissiveTex, sampler_Island12EmissiveTex, clampedUV).rgb;

                    // Crisp stepped storm-lightning flash cadence (double-flicker bursts like real thunderheads)
                    float flashPulse = saturate(pow(0.5 + 0.5 * sin(t * 7.4 + angle * 1.5), 4.0) +
                                                0.65 * pow(0.5 + 0.5 * cos(t * 11.2 - radialDist * 10.0), 6.0));
                    float boltBoost = lerp(0.45, 2.25, flashPulse);
                    float cornerHalo = smoothstep(0.42, 0.74, radialDist) * (0.20 + 0.16 * flashPulse);

                    float2 rainUV = aspectP * 20.0 + float2(-t * 4.5, t * 9.5);
                    float2 rCell = floor(rainUV);
                    float2 rFrac = frac(rainUV) - 0.5;
                    float rRnd = Hash22(rCell + 95.1).x;
                    float rainFlash = step(0.85, rRnd) * smoothstep(0.24, 0.02, length(rFrac * float2(2.2, 0.55))) *
                                      (0.45 + 0.55 * flashPulse) * smoothstep(0.30, 0.64, radialDist);

                    half3 stormCol = frameSample.rgb + boltSample * boltBoost;
                    half3 haloCol = lerp(half3(0.08, 0.16, 0.30), half3(0.38, 0.86, 1.0), flashPulse * 0.75);

                    float frameA = inBounds ? frameSample.a : 0.0;
                    outRgb = lerp(haloCol, stormCol, frameA);
                    outRgb += half3(0.70, 0.95, 1.0) * rainFlash * 1.30;
                    outAlpha = saturate(max(frameA * 0.98, cornerHalo) + rainFlash * 0.80);
                }

                else
                {
                    // Solumbra shares the dynamic texture pair with modes 6..10.
                    bool boss = _Mode > 12.5;
                    bool solar = _Mode < 11.5 || (_Mode > 12.5 && _Mode < 13.5);
                    float scale = boss ? lerp(1.09, 1.00, _Intensity) : lerp(1.04, 1.00, _Intensity);
                    float pulse = 0.5 + 0.5 * sin(angle * 4.0 - t * (solar ? 1.5 : 0.85));
                    float drift = boss && solar ? sin(t * 26.0) * 0.0013 : (pulse - 0.5) * 0.007;
                    float2 p = saturate(centered * scale + 0.5 + float2(drift, -drift) * edgePin);
                    half4 paint = SAMPLE_TEXTURE2D(_Island12FrameTex, sampler_Island12FrameTex, p);
                    half3 energy = SAMPLE_TEXTURE2D(_Island12EmissiveTex, sampler_Island12EmissiveTex, p).rgb;

                    float flarePulse = pow(saturate(0.5 + 0.5 * sin(t * 7.2 + angle * 2.0)), 3.0);
                    float breathPulse = 0.5 + 0.5 * cos(t * 2.65 + angle * 3.0);
                    float boost = solar ? lerp(0.50, 2.15, flarePulse) : lerp(0.45, 2.05, breathPulse);
                    half3 hue = solar ? half3(1,0.54,0.12) :
                        (boss ? half3(0.61,0.22,1.0) : half3(1,0.52,0.72));
                    float2 flow = aspectP * (boss ? 17.0 : 23.0);
                    if (boss && solar) flow = float2(flow.x + 0.87 * flow.y, flow.y);
                    flow += (boss && solar) ? float2(0,t*6.5) : float2(-t*0.23, t*0.51);
                    float2 seed = Hash22(floor(flow));
                    float2 d = frac(flow) - 0.25 - 0.5*seed;
                    if (boss && solar) d *= float2(2.4,0.37);
                    float speck = (1.0-smoothstep(0.008,boss ? 0.12 : 0.074,length(d))) *
                        step(boss ? 0.61 : 0.78,seed.x) * (0.52+0.48*sin(6.28*seed.y + t*3.5));
                    speck *= smoothstep(0.34,0.48,max(abs(centered.x),abs(centered.y)));
                    outRgb = paint.rgb * (0.87 + 0.24*pulse);
                    outRgb += boss ? energy * boost : hue * (0.04 + 0.16*pulse) * (1.0-paint.a*0.75);
                    outRgb += (hue + 0.35) * speck;
                    outAlpha = saturate(paint.a * (boss ? 0.96 : 0.83 + 0.10*pulse) + speck);
                }

                half finalAlpha = saturate(outAlpha * _Intensity * _EdgeScale * IN.color.a);
                return half4(outRgb * IN.color.rgb, finalAlpha);
            }
            ENDHLSL
        }
    }
}
