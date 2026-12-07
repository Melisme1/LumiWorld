Shader "Custom/StylizedWater"
{
    Properties
    {
        [Header(SingleUnifiedBrightTurquoisePalette)]
        _ShallowColor("Shallow Lagoon Color", Color) = (0.28, 0.91, 0.96, 0.58)
        _DeepColor("Unified Bright Fresh Turquoise", Color) = (0.05, 0.77, 0.93, 0.99)
        _TroughColor("Subtle Wave Trough (Same Bright Hue)", Color) = (0.04, 0.70, 0.88, 1.0)
        _CrestColor("Wave Crest Soft Aqua Highlight", Color) = (0.24, 0.88, 0.97, 1.0)
        _SkyReflectColor("Silky Wave Ridge Shimmer", Color) = (0.64, 0.95, 1.0, 1.0)
        _DepthDistance("Shallow Depth Transition", Range(0.5, 10.0)) = 3.2
        _WaterClarity("Shallow Water Clarity", Range(0.0, 1.0)) = 0.72

        [Header(MultiTierCohesiveWaves_NoGrid)]
        _NormalMap("Primary Ripple Normal", 2D) = "bump" {}
        _DetailNormalMap("Secondary Ripple Normal", 2D) = "bump" {}
        _WaveScale("Multi-Tier Wave Scale", Float) = 0.72
        _WaveSpeed("Wave Motion Speed", Float) = 0.95
        _WaveChoppiness("Wave Crest Sculpting", Range(0.8, 2.5)) = 1.50
        _NormalTiling("Fine Ripple Tiling", Float) = 0.11
        _WaveStrength("3D Wave Relief Strength", Range(0.2, 2.5)) = 1.25

        [Header(EvenLightingAndShoreline)]
        _FoamColor("Subtle Shore Contact Rim", Color) = (0.94, 0.99, 1.0, 0.78)
        _FoamDistance("Shore Contact Width", Range(0.02, 0.6)) = 0.20
        _ShadowColor("Island Shadow Tint (Soft Turquoise)", Color) = (0.04, 0.66, 0.85, 1.0)
        _ShadowStrength("Shadow Softness", Range(0.0, 1.0)) = 0.14
        _HorizonColor("Horizon Blend Color (Exact Same Turquoise)", Color) = (0.05, 0.77, 0.93, 1.0)
        _ReflectionStrength("Wave Ridge Shimmer", Range(0.0, 1.0)) = 0.44
        _GlossBroad("Silky Slope Gloss", Range(0.0, 1.5)) = 0.28
        _SunSheen("Soft Sun Glint", Range(0.0, 1.5)) = 0.24
        _SunGloss("Sun Glint Smoothness", Range(16.0, 512.0)) = 150.0

        [Header(InfiniteHorizonBlend)]
        _FogStart("Fog Start Distance", Float) = 115.0
        _FogEnd("Fog End Distance", Float) = 148.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+10"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Name "WaterForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float2 uv           : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float3 positionWS   : TEXCOORD0;
                float3 normalWS     : TEXCOORD1;
                float4 screenPos    : TEXCOORD2;
                float  fogFactor    : TEXCOORD3;
            };

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);
            TEXTURE2D(_DetailNormalMap);
            SAMPLER(sampler_DetailNormalMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _TroughColor;
                half4 _CrestColor;
                half4 _SkyReflectColor;
                float _DepthDistance;
                float _WaterClarity;

                float _WaveScale;
                float _WaveSpeed;
                float _WaveChoppiness;
                float _NormalTiling;
                float _WaveStrength;

                half4 _FoamColor;
                float _FoamDistance;
                half4 _ShadowColor;
                float _ShadowStrength;
                half4 _HorizonColor;
                float _ReflectionStrength;
                float _GlossBroad;
                float _SunSheen;
                float _SunGloss;

                float _FogStart;
                float _FogEnd;
            CBUFFER_END

            // 1 tầng sóng 1D uốn cong tự nhiên (KHÔNG nhân X*Y nên tuyệt đối không bị ô caro)
            float DirectionalWaveRibbon(float2 worldXZ, float2 dir, float freq, float speed, float time, float bendAmp, float sharpness, float phaseSeed)
            {
                float2 perp = float2(-dir.y, dir.x);
                float across = dot(worldXZ, perp);
                float curve = sin(across * (freq * 0.39) + phaseSeed + time * 0.35) * bendAmp
                            + sin(across * (freq * 0.63) - phaseSeed * 1.7 - time * 0.25) * (bendAmp * 0.50);

                float phase = dot(worldXZ, dir) * freq + curve - time * speed + phaseSeed;
                float s = sin(phase) * 0.5 + 0.5;
                return pow(saturate(s), sharpness);
            }

            // 5 tầng sóng cỡ vừa & mịn đồng đều khắp mặt biển (bỏ hẳn sóng mảng khổng lồ 15m gây loang 2 mảng màu đậm/nhạt)
            float EvalMultiTierOcean(float2 worldXZ, float time)
            {
                float k = _WaveScale;
                float chop = _WaveChoppiness;

                float w1 = DirectionalWaveRibbon(worldXZ, float2(0.866, 0.500),  k * 0.95, 1.15, time, 1.15, chop * 0.95, 0.7);
                float w2 = DirectionalWaveRibbon(worldXZ, float2(0.530, 0.848),  k * 1.38, 1.40, time, 1.05, chop * 1.05, 2.3);
                float w3 = DirectionalWaveRibbon(worldXZ, float2(0.961, 0.276),  k * 1.98, 1.65, time, 0.95, chop * 1.10, 4.1);
                float w4 = DirectionalWaveRibbon(worldXZ, float2(0.358, 0.934),  k * 2.85, 1.92, time, 0.85, chop * 1.12, 5.9);
                float w5 = DirectionalWaveRibbon(worldXZ, float2(0.755, -0.656), k * 4.10, 2.20, time, 0.75, chop * 1.00, 1.4);

                return w1 * 0.26 + w2 * 0.24 + w3 * 0.22 + w4 * 0.16 + w5 * 0.12;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);

                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 worldXZ = input.positionWS.xz;
                float3 camPosWS = GetCameraPositionWS();
                float distToCam = length(camPosWS - input.positionWS);
                half farFade = 1.0h - (half)smoothstep(_FogStart * 0.80, _FogEnd * 0.98, distToCam);

                float2 screenUV = input.screenPos.xy / max(1e-5, input.screenPos.w);
                float rawSceneDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                float waterEyeDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                float waterDepth = max(0.0, sceneEyeDepth - waterEyeDepth);
                bool hasSubmergedFloor = (waterDepth < 28.0);

                // 1. 5 TẦNG SÓNG GỢN ĐỀU + 2 LỚP NORMAL LỤA XOAY LỆCH GÓC
                float t = _Time.y * _WaveSpeed;
                float eps = 0.15;
                float hCenter = EvalMultiTierOcean(worldXZ, t);
                float hRight  = EvalMultiTierOcean(worldXZ + float2(eps, 0.0), t);
                float hUp     = EvalMultiTierOcean(worldXZ + float2(0.0, eps), t);

                float2 procSlope = float2(hCenter - hRight, hCenter - hUp) / eps;

                float2 rotXZ = float2(worldXZ.x * 0.755 - worldXZ.y * 0.656, worldXZ.x * 0.656 + worldXZ.y * 0.755);
                float2 nUV1 = worldXZ * _NormalTiling + float2(t * 0.042, t * 0.028);
                float2 nUV2 = rotXZ * (_NormalTiling * 1.53) + float2(-t * 0.033, t * 0.046);

                half3 texN1 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, nUV1));
                half3 texN2 = UnpackNormal(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, nUV2));
                float2 microSlope = texN1.xy * 0.55 + texN2.xy * 0.45;

                float2 totalSlope = (procSlope * 1.25 + microSlope * 0.60) * _WaveStrength * farFade;
                half3 waveNormalWS = (half3)normalize(float3(totalSlope.x, 1.0, totalSlope.y));
                half waveH = (half)smoothstep(0.18, 0.78, hCenter);

                // 2. ĐỒNG BỘ 1 TÔNG MÀU XANH TƯƠI DUY NHẤT (Không còn mảng xanh đậm pha trộn!)
                // Nền biển hoàn toàn giữ 1 màu xanh tươi (_DeepColor), gợn sóng nổi lên nhờ ánh sáng trên sống sóng
                half3 waveLightDir = normalize(half3(-0.55h, 0.48h, -0.68h));
                half3 waveShadeDir = normalize(half3(0.55h, 0.42h, 0.72h));
                half slopeLit  = saturate(dot(waveNormalWS, waveLightDir));
                half slopeDark = saturate(dot(waveNormalWS, waveShadeDir));

                half troughFactor = saturate((1.0h - waveH) * 0.45h + smoothstep(0.45h, 0.85h, slopeDark) * 0.55h) * farFade;
                half crestFactor  = saturate(waveH * 0.55h + smoothstep(0.48h, 0.86h, slopeLit) * 0.60h) * farFade;

                // _TroughColor cùng tông xanh tươi (chỉ trầm nhẹ ~7%) nên mặt biển đồng nhất 1 màu xanh tươi mượt mà
                half3 baseWaterColor = lerp(_DeepColor.rgb, _TroughColor.rgb, troughFactor);
                baseWaterColor = lerp(baseWaterColor, _CrestColor.rgb, crestFactor * 0.80h);

                // Ánh gợn sáng óng trên đỉnh sóng giúp thấy rõ 5 tầng sóng trên nền xanh tươi đồng nhất
                half ridgeHighlight = smoothstep(0.54h, 0.90h, slopeLit) * (0.45h + 0.55h * waveH);
                baseWaterColor = lerp(baseWaterColor, _SkyReflectColor.rgb, ridgeHighlight * (half)_ReflectionStrength * farFade);

                half alpha = _DeepColor.a;

                // 3. VÙNG NƯỚC NÔNG QUANH CHÂN ĐẢO (hòa mượt vào cùng 1 màu xanh tươi)
                if (hasSubmergedFloor && waterDepth < _DepthDistance)
                {
                    float2 refractUV = screenUV + waveNormalWS.xz * 0.014h * saturate(waterDepth / 1.5h);
                    float3 underwaterScene = SampleSceneColor(refractUV);

                    float depthFactor = saturate(waterDepth / max(0.2, _DepthDistance));
                    half shallowMask = 1.0h - (half)smoothstep(0.0, 1.0, depthFactor);

                    half3 shallowFloor = (half3)underwaterScene * lerp(_ShallowColor.rgb * 1.12h, half3(1.0h, 1.0h, 1.0h), 0.20h);
                    half3 shallowGrad = lerp(_ShallowColor.rgb, baseWaterColor, depthFactor);

                    baseWaterColor = lerp(shallowGrad, shallowFloor, shallowMask * (half)_WaterClarity * 0.65h);
                    alpha = lerp(_ShallowColor.a, _DeepColor.a, smoothstep(0.0, 0.45, depthFactor));
                }

                half4 finalColor = half4(baseWaterColor, alpha);

                // Viền nước mơn man tự nhiên sát chân đảo
                if (hasSubmergedFloor && waterDepth < _FoamDistance)
                {
                    float shorePulse = _FoamDistance * (0.86 + 0.18 * sin(_Time.y * 2.2 + hCenter * 4.0));
                    half rim = (half)saturate(1.0 - waterDepth / max(0.02, shorePulse));
                    rim = smoothstep(0.20h, 0.88h, rim);
                    finalColor.rgb = lerp(finalColor.rgb, _FoamColor.rgb, rim * _FoamColor.a);
                    finalColor.a = max(finalColor.a, rim * _FoamColor.a);
                }

                // 4. BÓNG ĐỔ DỊU CÙNG TÔNG XANH TƯƠI (Không tạo vệt xanh đen đậm)
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half shadow = (half)mainLight.shadowAttenuation;

                half3 shadowedWater = lerp(finalColor.rgb, _ShadowColor.rgb, (half)_ShadowStrength);
                finalColor.rgb = lerp(shadowedWater, finalColor.rgb, shadow);

                // 5. ĐỘ BÓNG MƯỢT TRÊN GỢN SÓNG
                half3 fixedViewDir = normalize(half3(0.0h, 0.76h, -0.65h));
                half3 halfDirBroad = normalize(waveLightDir + fixedViewDir);
                half broadSpec = pow(saturate(dot(waveNormalWS, halfDirBroad)), 22.0h) * (half)_GlossBroad * shadow * farFade;

                half3 halfDirSharp = normalize((half3)mainLight.direction + fixedViewDir);
                half sharpSpec = pow(saturate(dot(waveNormalWS, halfDirSharp)), (half)_SunGloss) * (half)_SunSheen * shadow * farFade;

                finalColor.rgb += broadSpec * half3(0.55h, 0.94h, 1.0h) + sharpSpec * (half3)mainLight.color;

                // 6. ĐƯỜNG CHÂN TRỜI TRÙNG KHÍT 100% MÀU XANH TƯƠI CỦA BIỂN
                half horizonFactor = (half)saturate((distToCam - _FogStart) / max(0.01, _FogEnd - _FogStart));
                horizonFactor = smoothstep(0.0h, 1.0h, horizonFactor);
                finalColor.rgb = lerp(finalColor.rgb, _HorizonColor.rgb, horizonFactor);
                finalColor.a = lerp(finalColor.a, 1.0h, horizonFactor);

                return finalColor;
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
