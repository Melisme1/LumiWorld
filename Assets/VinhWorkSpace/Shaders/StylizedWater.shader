Shader "Custom/StylizedWater"
{
    Properties
    {
        [Header(FreshSereneOceanPalette)]
        _ShallowColor("Shallow Lagoon Color", Color) = (0.36, 0.94, 0.97, 0.50)
        _DeepColor("Main Fresh Turquoise", Color) = (0.06, 0.75, 0.91, 0.99)
        _TroughColor("Gentle Wave Trough Blue", Color) = (0.03, 0.61, 0.84, 1.0)
        _CrestColor("Gentle Wave Swell Aqua", Color) = (0.20, 0.86, 0.96, 1.0)
        _SkyReflectColor("Soft Sky Sheen Highlight", Color) = (0.68, 0.94, 1.0, 1.0)
        _DepthDistance("Shallow Depth Transition", Range(0.5, 10.0)) = 4.0
        _WaterClarity("Shallow Water Clarity", Range(0.0, 1.0)) = 0.82

        [Header(CalmNaturalOceanWaves)]
        _NormalMap("Water Ripple Normal", 2D) = "bump" {}
        _WaveScale("Broad Swell Scale", Float) = 0.16
        _WaveSpeed("Wave Drift Speed", Float) = 0.75
        _NormalTiling("Soft Ripple Tiling", Float) = 0.052
        _WaveStrength("Soft Ripple Strength", Range(0.1, 1.5)) = 0.48

        [Header(SoftLightingAndShoreline)]
        _FoamColor("Subtle Shore Contact Rim", Color) = (0.94, 0.99, 1.0, 0.72)
        _FoamDistance("Shore Contact Width", Range(0.02, 0.6)) = 0.18
        _ShadowColor("Island Shadow Tint", Color) = (0.03, 0.46, 0.68, 1.0)
        _ShadowStrength("Shadow Darkness", Range(0.0, 1.0)) = 0.26
        _HorizonColor("Horizon Blend Color", Color) = (0.16, 0.80, 0.95, 1.0)
        _ReflectionStrength("Soft Sky Reflection", Range(0.0, 1.0)) = 0.30
        _FresnelPower("Fresnel Angle Falloff", Range(1.0, 8.0)) = 3.4
        _GlossBroad("Silky Water Sheen", Range(0.0, 1.0)) = 0.22
        _SunSheen("Soft Sun Glint", Range(0.0, 1.5)) = 0.25
        _SunGloss("Sun Glint Smoothness", Range(16.0, 512.0)) = 160.0

        [Header(InfiniteHorizonBlend)]
        _FogStart("Fog Start Distance", Float) = 85.0
        _FogEnd("Fog End Distance", Float) = 142.0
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
                float _NormalTiling;
                float _WaveStrength;

                half4 _FoamColor;
                float _FoamDistance;
                half4 _ShadowColor;
                float _ShadowStrength;
                half4 _HorizonColor;
                float _ReflectionStrength;
                float _FresnelPower;
                float _GlossBroad;
                float _SunSheen;
                float _SunGloss;

                float _FogStart;
                float _FogEnd;
            CBUFFER_END

            // 3 đợt sóng biển dài êm đềm theo hướng gió tự nhiên (1D directional swells — hoàn toàn KHÔNG có lưới caro X*Y)
            void EvalCalmSwells(float2 worldXZ, float time, out float height01, out float2 swellSlope)
            {
                float2 d1 = float2(0.84, 0.54);
                float2 d2 = float2(0.62, 0.78);
                float2 d3 = float2(0.95, 0.31);

                // Uốn nhẹ pha sóng theo chiều ngang để ngọn sóng lượn mềm tự nhiên chứ không thẳng băng như thước kẻ
                float bend1 = sin(dot(worldXZ, float2(-d1.y, d1.x)) * (_WaveScale * 0.28)) * 1.35;
                float bend2 = sin(dot(worldXZ, float2(-d2.y, d2.x)) * (_WaveScale * 0.36) + 1.7) * 1.10;

                float k1 = _WaveScale;
                float k2 = _WaveScale * 1.58;
                float k3 = _WaveScale * 2.35;

                float ph1 = dot(worldXZ, d1) * k1 + bend1 - time * 1.15;
                float ph2 = dot(worldXZ, d2) * k2 + bend2 - time * 1.45;
                float ph3 = dot(worldXZ, d3) * k3 - time * 1.85;

                float s1 = sin(ph1);
                float s2 = sin(ph2);
                float s3 = sin(ph3);

                // Tổng độ cao mượt êm [0..1]
                float rawH = s1 * 0.52 + s2 * 0.32 + s3 * 0.16;
                height01 = saturate(rawH * 0.5 + 0.5);

                // Đạo hàm sườn sóng mượt, không gãy góc
                float2 grad = d1 * (cos(ph1) * k1 * 0.52)
                            + d2 * (cos(ph2) * k2 * 0.32)
                            + d3 * (cos(ph3) * k3 * 0.16);
                swellSlope = -grad * 1.45;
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
                half farFade = 1.0h - (half)smoothstep(_FogStart * 0.65, _FogEnd * 0.96, distToCam);

                float2 screenUV = input.screenPos.xy / max(1e-5, input.screenPos.w);
                float rawSceneDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                float waterEyeDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                float waterDepth = max(0.0, sceneEyeDepth - waterEyeDepth);
                bool hasSubmergedFloor = (waterDepth < 28.0);

                // 1. SÓNG BIỂN ÊM ĐỀM TỰ NHIÊN (3 Calm Directional Swells + 2 Soft Broad Ripple Layers)
                float t = _Time.y * _WaveSpeed;
                float waveH;
                float2 swellSlope;
                EvalCalmSwells(worldXZ, t, waveH, swellSlope);

                // Chỉ dùng 2 lớp normal mịn, khổ rộng, lệch góc 37 độ để triệt tiêu hoàn toàn vân caro và cảm giác rối mắt
                float2 rotXZ = float2(worldXZ.x * 0.80 - worldXZ.y * 0.60, worldXZ.x * 0.60 + worldXZ.y * 0.80);
                float2 nUV1 = worldXZ * _NormalTiling + float2(t * 0.032, t * 0.021);
                float2 nUV2 = rotXZ * (_NormalTiling * 1.37) + float2(-t * 0.024, t * 0.029);

                half3 texN1 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, nUV1));
                half3 texN2 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, nUV2));
                float2 rippleSlope = (texN1.xy + texN2.xy) * 0.5;

                float2 totalSlope = (swellSlope * 0.85 + rippleSlope * _WaveStrength) * farFade;
                half3 waveNormalWS = (half3)normalize(float3(totalSlope.x, 1.0, totalSlope.y));

                // 2. CHUYỂN SẮC BIỂN TRONG LÀNH, DỊU MẮT (Không dùng vân điện caustics ngoài khơi)
                half3 viewDirWS = (half3)normalize(camPosWS - input.positionWS);
                half3 grazingSkyDir = normalize(half3(-0.52h, 0.45h, -0.72h));
                half slopeLit = saturate(dot(waveNormalWS, grazingSkyDir));

                half waveHeight01 = (half)waveH;
                half3 baseWaterColor = lerp(_TroughColor.rgb, _DeepColor.rgb, smoothstep(0.15h, 0.65h, waveHeight01));
                baseWaterColor = lerp(baseWaterColor, _CrestColor.rgb, smoothstep(0.52h, 0.96h, waveHeight01) * 0.65h * farFade);
                half alpha = _DeepColor.a;

                // 3. VÙNG NƯỚC NÔNG TRONG VẮT QUANH CHÂN ĐẢO
                if (hasSubmergedFloor && waterDepth < _DepthDistance)
                {
                    float2 refractUV = screenUV + waveNormalWS.xz * 0.014h * saturate(waterDepth / 1.5h);
                    float3 underwaterScene = SampleSceneColor(refractUV);

                    float depthFactor = saturate(waterDepth / max(0.2, _DepthDistance));
                    half shallowMask = 1.0h - (half)smoothstep(0.0, 1.0, depthFactor);

                    half3 shallowFloor = (half3)underwaterScene * lerp(_ShallowColor.rgb * 1.15h, half3(1.0h, 1.0h, 1.0h), 0.25h);
                    half3 shallowGrad = lerp(_ShallowColor.rgb, baseWaterColor, depthFactor);

                    baseWaterColor = lerp(shallowGrad, shallowFloor, shallowMask * (half)_WaterClarity);
                    alpha = lerp(_ShallowColor.a, _DeepColor.a, smoothstep(0.0, 0.55, depthFactor));
                }

                half4 finalColor = half4(baseWaterColor, alpha);

                // Viền nước mơn man nhẹ nhàng sát mép đảo
                if (hasSubmergedFloor && waterDepth < _FoamDistance)
                {
                    float shorePulse = _FoamDistance * (0.88 + 0.15 * sin(_Time.y * 2.0 + waveH * 3.14));
                    half rim = (half)saturate(1.0 - waterDepth / max(0.02, shorePulse));
                    rim = smoothstep(0.20h, 0.88h, rim);
                    finalColor.rgb = lerp(finalColor.rgb, _FoamColor.rgb, rim * _FoamColor.a);
                    finalColor.a = max(finalColor.a, rim * _FoamColor.a);
                }

                // 4. BÓNG ĐỔ DỊU TỪ ĐẢO VÀ CÂY CỐI
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half shadow = (half)mainLight.shadowAttenuation;

                half3 shadowedWater = lerp(finalColor.rgb, _ShadowColor.rgb, (half)_ShadowStrength);
                finalColor.rgb = lerp(shadowedWater, finalColor.rgb, shadow);

                // 5. ÁNH LỤA BẦU TRỜI & NẮNG DỊU TRÊN SƯỜN SÓNG
                half NdotV = saturate(dot(waveNormalWS, viewDirWS));
                half fresnel = pow(1.0h - NdotV, (half)_FresnelPower);
                half ridgeSheen = saturate(fresnel + smoothstep(0.50h, 0.88h, slopeLit) * 0.35h);
                finalColor.rgb = lerp(finalColor.rgb, _SkyReflectColor.rgb, saturate(ridgeSheen * (half)_ReflectionStrength) * farFade);

                half3 sheenLightDir = normalize((half3)mainLight.direction + grazingSkyDir * 0.55h);
                half3 halfDirBroad = normalize(sheenLightDir + viewDirWS);
                half broadSpec = pow(saturate(dot(waveNormalWS, halfDirBroad)), 22.0h) * (half)_GlossBroad * shadow * farFade;

                half3 halfDirSharp = normalize((half3)mainLight.direction + viewDirWS);
                half sharpSpec = pow(saturate(dot(waveNormalWS, halfDirSharp)), (half)_SunGloss) * (half)_SunSheen * shadow * farFade;

                finalColor.rgb += broadSpec * half3(0.72h, 0.96h, 1.0h) + sharpSpec * (half3)mainLight.color;

                // 6. HÒA TAN MƯỢT MÀ VÀO ĐƯỜNG CHÂN TRỜI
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
