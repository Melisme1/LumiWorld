Shader "LumiWorld/UI/AtmosphericEdgeOverlay"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _SandstormTex ("Sandstorm Painted Frame (RGBA)", 2D) = "black" {}
        _HeatwaveTex ("Heatwave Painted Frame (RGBA)", 2D) = "black" {}
        _VolcanicTex ("Volcanic Painted Basalt Frame (RGBA)", 2D) = "black" {}
        _VolcanicEmissiveTex ("Volcanic Magma Veins Mask (RGB)", 2D) = "black" {}

        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Mode ("Mode (0=Sandstorm, 1=Heatwave, 2=Volcanic)", Float) = 0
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
                else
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

                half finalAlpha = saturate(outAlpha * _Intensity * _EdgeScale * IN.color.a);
                return half4(outRgb * IN.color.rgb, finalAlpha);
            }
            ENDHLSL
        }
    }
}
