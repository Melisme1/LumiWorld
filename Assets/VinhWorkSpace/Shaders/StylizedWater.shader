Shader "Custom/StylizedWater"
{
    Properties
    {
        [Header(CrystalClearCaribbeanColors)]
        _ShallowColor("Shallow Color (Ngoc lam trong vat)", Color) = (0.36, 0.94, 0.97, 0.58)
        _DeepColor("Deep Color (Xanh ngoc sang tuoi)", Color) = (0.05, 0.72, 0.89, 0.99)
        _CrestColor("Wave Swell Highlight Color", Color) = (0.32, 0.91, 0.98, 1.0)
        _DepthDistance("Depth Distance (Do sau chuyen mau)", Range(0.5, 10.0)) = 4.2
        _WaterClarity("Water Clarity (Do trong suot)", Range(0.0, 1.0)) = 0.78

        [Header(NormalMapWavesAndSwells)]
        _NormalMap("Water Normal Texture", 2D) = "bump" {}
        _WaveScale("Wave Normal Tiling", Float) = 0.085
        _WaveSpeed("Wave Drift Speed", Float) = 0.65
        _WaveStrength("Wave Ripple Strength", Range(0.0, 2.0)) = 0.85
        _SwellScale("Ocean Swell Scale", Float) = 0.14
        _SwellSpeed("Ocean Swell Speed", Float) = 1.35

        [Header(OpenOceanWhiteFoamAndRipples)]
        _FoamMap("Surface Foam Texture (UberStylizedWater)", 2D) = "white" {}
        _NoiseMap("Wave Distortion Noise (UberStylizedWater)", 2D) = "gray" {}
        _CausticsMap("Shallow Caustics Texture", 2D) = "black" {}
        _SurfaceFoamScale("Open Sea Foam Tiling", Float) = 0.055
        _SurfaceFoamStrength("Open Sea White Foam Intensity", Range(0.0, 1.0)) = 0.68
        _WhitecapThreshold("Whitecap Crest Cutoff", Range(0.1, 0.9)) = 0.50

        [Header(CrashingShorelineSurf)]
        _FoamColor("Wave & Shore Foam Color", Color) = (1.0, 1.0, 1.0, 0.96)
        _FoamDistance("Contact Shore Foam Width", Range(0.05, 1.5)) = 0.42
        _ShoreWaveWidth("Rolling Surf Band Distance", Range(0.5, 6.0)) = 2.8
        _ShoreWaveSpeed("Rolling Surf Speed", Float) = 2.6
        _ShoreWaveFrequency("Rolling Surf Ring Count", Float) = 4.6

        [Header(IslandShadowsAndLighting)]
        _ShadowColor("Shadow Color (Bong do tren nuoc)", Color) = (0.04, 0.44, 0.62, 1.0)
        _ShadowStrength("Shadow Darkness", Range(0.0, 1.0)) = 0.32
        _HorizonColor("Horizon Sky Color", Color) = (0.34, 0.84, 0.96, 1.0)
        _ReflectionStrength("Sky Gloss Reflection", Range(0.0, 1.0)) = 0.18
        _FresnelPower("Reflection Falloff", Range(1.0, 8.0)) = 4.2
        _SunSheen("Sun Sparkle Sheen", Range(0.0, 2.0)) = 0.55
        _SunGloss("Sun Sparkle Sharpness", Range(10.0, 512.0)) = 180.0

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
            TEXTURE2D(_FoamMap);
            SAMPLER(sampler_FoamMap);
            TEXTURE2D(_NoiseMap);
            SAMPLER(sampler_NoiseMap);
            TEXTURE2D(_CausticsMap);
            SAMPLER(sampler_CausticsMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _CrestColor;
                float _DepthDistance;
                float _WaterClarity;

                float _WaveScale;
                float _WaveSpeed;
                float _WaveStrength;
                float _SwellScale;
                float _SwellSpeed;

                float _SurfaceFoamScale;
                float _SurfaceFoamStrength;
                float _WhitecapThreshold;

                half4 _FoamColor;
                float _FoamDistance;
                float _ShoreWaveWidth;
                float _ShoreWaveSpeed;
                float _ShoreWaveFrequency;

                half4 _ShadowColor;
                float _ShadowStrength;
                half4 _HorizonColor;
                float _ReflectionStrength;
                float _FresnelPower;
                float _SunSheen;
                float _SunGloss;

                float _FogStart;
                float _FogEnd;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);

                // Giữ mặt phẳng hình học phẳng, mọi sóng và bọt tính theo World Position để trượt theo Camera mượt hoàn hảo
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
                float distToCam = length(GetCameraPositionWS() - input.positionWS);
                half farFade = 1.0h - (half)smoothstep(_FogStart * 0.65, _FogEnd * 0.95, distToCam);

                float2 screenUV = input.screenPos.xy / max(1e-5, input.screenPos.w);
                float rawSceneDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                float waterEyeDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                float waterDepth = max(0.0, sceneEyeDepth - waterEyeDepth);
                bool hasSubmergedFloor = (waterDepth < 28.0);

                // 1. NHIỄU ĐỘNG & SÓNG CUỘN ĐẠI DƯƠNG (UberStylizedWater World-Space Ripples + Rolling Swells)
                float t = _Time.y * _WaveSpeed;
                float2 noiseUV1 = worldXZ * 0.045 + float2(t * 0.08, -t * 0.05);
                float2 noiseUV2 = worldXZ * 0.075 + float2(-t * 0.06, t * 0.09);
                half noiseA = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, noiseUV1).r;
                half noiseB = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, noiseUV2).r;
                float2 warp = (float2(noiseA, noiseB) - 0.5) * 1.35;

                float2 uv1 = worldXZ * _WaveScale + warp * 0.08 + float2(t * 0.11, t * 0.07);
                float2 uv2 = worldXZ * (_WaveScale * 1.62) - warp * 0.06 + float2(-t * 0.085, t * 0.125);

                half3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv1));
                half3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv2));
                half3 blendedNormalTS = normalize(half3((n1.xy + n2.xy) * (half)_WaveStrength, n1.z * n2.z));
                half3 waveNormalWS = normalize(half3(blendedNormalTS.x, 1.0h, blendedNormalTS.y));

                // Sóng lượn từng đợt dài ngoài khơi (Directional Rolling Swells)
                float swellTime = _Time.y * _SwellSpeed;
                float swellCoord1 = dot(worldXZ + warp * 2.2, float2(0.82, 0.57)) * _SwellScale - swellTime;
                float swellCoord2 = dot(worldXZ - warp * 1.8, float2(-0.52, 0.85)) * (_SwellScale * 1.35) - swellTime * 0.82;
                half swell1 = (half)(sin(swellCoord1) * 0.5 + 0.5);
                half swell2 = (half)(sin(swellCoord2) * 0.5 + 0.5);
                half combinedSwell = saturate(swell1 * 0.62h + swell2 * 0.38h);

                // 2. MÀU BIỂN XANH NGỌC TƯƠI SÁNG + VÂN CAUSTICS NƯỚC NÔNG
                half3 baseWaterColor = lerp(_DeepColor.rgb, _CrestColor.rgb, smoothstep(0.42h, 0.92h, combinedSwell) * 0.48h * farFade);
                half alpha = _DeepColor.a;

                if (hasSubmergedFloor && waterDepth < _DepthDistance)
                {
                    float2 refractUV = screenUV + blendedNormalTS.xy * 0.015h * saturate(waterDepth / 1.5h);
                    float3 underwaterScene = SampleSceneColor(refractUV);

                    float depthFactor = saturate(waterDepth / max(0.2, _DepthDistance));
                    float2 causticUV = worldXZ * 0.18 + blendedNormalTS.xy * 0.08 + float2(t * 0.06, -t * 0.05);
                    half3 caustics = SAMPLE_TEXTURE2D(_CausticsMap, sampler_CausticsMap, causticUV).rgb;

                    half3 shallowWaterTint = ((half3)underwaterScene + caustics * 0.22h) * lerp(_ShallowColor.rgb * 1.18h, half3(1.0h, 1.0h, 1.0h), 0.22h);
                    half3 depthGradColor = lerp(_ShallowColor.rgb, baseWaterColor, depthFactor);

                    half clarity = (1.0h - smoothstep(0.0h, 1.0h, depthFactor)) * (half)_WaterClarity;
                    baseWaterColor = lerp(depthGradColor, shallowWaterTint, clarity);
                    alpha = lerp(_ShallowColor.a, _DeepColor.a, smoothstep(0.0, 0.65, depthFactor));
                }

                // Gợn sáng nhẹ trên mặt nước theo normal
                half rippleHighlight = saturate(blendedNormalTS.x * 0.35h + blendedNormalTS.y * 0.45h);
                baseWaterColor += half3(0.06h, 0.12h, 0.14h) * rippleHighlight * farFade;

                half4 finalColor = half4(baseWaterColor, alpha);

                // 3. BỌT SÓNG TRẮNG GỢN NGOÀI KHƠI (Open-Ocean Whitecaps & Stylized Foam Lace)
                float2 foamUV1 = worldXZ * _SurfaceFoamScale + warp * 0.22 + float2(t * 0.09, t * 0.06);
                float2 foamUV2 = worldXZ * (_SurfaceFoamScale * 1.48) - warp * 0.18 + float2(-t * 0.07, t * 0.08);
                half foamTex1 = SAMPLE_TEXTURE2D(_FoamMap, sampler_FoamMap, foamUV1).r;
                half foamTex2 = SAMPLE_TEXTURE2D(_FoamMap, sampler_FoamMap, foamUV2).r;

                // Bọt trắng sủi trên đỉnh từng đợt sóng cuộn (Breaking Wave Whitecaps)
                half crestMask = smoothstep((half)_WhitecapThreshold, (half)_WhitecapThreshold + 0.24h, combinedSwell * 0.72h + noiseA * 0.36h);
                half whitecapFoam = smoothstep(0.30h, 0.72h, foamTex1 * 0.68h + foamTex2 * 0.48h) * crestMask;

                // Vân bọt nước đan lưới lăn tăn nhẹ khắp mặt biển (Stylized Water Lace)
                half laceRaw = saturate(foamTex1 * foamTex2 * 1.85h);
                half waterLace = smoothstep(0.42h, 0.78h, laceRaw) * 0.42h;

                half openSeaFoam = saturate(max(whitecapFoam, waterLace)) * (half)_SurfaceFoamStrength * farFade;
                finalColor.rgb = lerp(finalColor.rgb, _FoamColor.rgb, openSeaFoam);
                finalColor.a = max(finalColor.a, openSeaFoam);

                // 4. SÓNG ĐÁNH ÀO ẠT TRẮNG XÓA QUANH CHÂN ĐẢO (Multi-Ring Crashing Shoreline Surf)
                if (hasSubmergedFloor && waterDepth < _ShoreWaveWidth)
                {
                    float shoreNorm = saturate(waterDepth / max(0.1, _ShoreWaveWidth));
                    float shoreEnvelope = (1.0 - shoreNorm);

                    // Các vòng sóng trắng đánh dạt từ ngoài biển vào bờ đảo liên tục
                    float wavePhase = waterDepth * _ShoreWaveFrequency + _Time.y * _ShoreWaveSpeed + (noiseA - 0.5) * 2.2;
                    float ringWave = sin(wavePhase) * 0.5 + 0.5;
                    half surfRings = smoothstep(0.56h, 0.88h, (half)ringWave * (0.72h + foamTex1 * 0.45h));
                    surfRings *= (half)pow(shoreEnvelope, 0.85) * 0.88h;

                    // Viền bọt trắng xóa sát vách đá / bờ cát của đảo
                    float contactDist = _FoamDistance * (0.85 + 0.28 * sin(_Time.y * 3.1 + noiseB * 6.28));
                    half contactFoam = (half)saturate(1.0 - (waterDepth / max(0.02, contactDist)));
                    contactFoam = smoothstep(0.18h, 0.72h, contactFoam * (0.78h + foamTex2 * 0.35h));

                    half totalShoreFoam = saturate(max(contactFoam, surfRings)) * _FoamColor.a;
                    finalColor.rgb = lerp(finalColor.rgb, _FoamColor.rgb, totalShoreFoam);
                    finalColor.a = max(finalColor.a, totalShoreFoam);
                }

                // 5. BÓNG ĐỔ TỪ ĐẢO VÀ CÂY CỐI
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half shadow = (half)mainLight.shadowAttenuation;

                half3 shadowedWater = lerp(finalColor.rgb, _ShadowColor.rgb, (half)_ShadowStrength);
                finalColor.rgb = lerp(shadowedWater, finalColor.rgb, shadow);

                // 6. ÁNH KIM MẶT TRỜI LẤP LÁNH THEO GỢN SÓNG (Sun Specular Sparkle)
                half3 viewDirWS = normalize((half3)(GetCameraPositionWS() - input.positionWS));
                half3 halfDir = normalize((half3)mainLight.direction + viewDirWS);
                half NdotH = saturate(dot(waveNormalWS, halfDir));
                half sunSpecular = pow(NdotH, (half)_SunGloss) * (half)_SunSheen * shadow * farFade;
                finalColor.rgb += sunSpecular * (half3)mainLight.color;

                // 7. PHẢN CHIẾU BẦU TRỜI DỊU NHẸ (Fresnel Sky Gloss)
                half fresnel = pow(1.0h - saturate(dot(waveNormalWS, viewDirWS)), (half)_FresnelPower);
                half3 skyRefl = lerp(_HorizonColor.rgb, half3(0.76h, 0.94h, 1.0h), 0.50h);
                finalColor.rgb = lerp(finalColor.rgb, skyRefl, fresnel * (half)_ReflectionStrength * farFade);

                // 8. HÒA TAN MƯỢT MÀ VÀO ĐƯỜNG CHÂN TRỜI (Horizon Blend)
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
