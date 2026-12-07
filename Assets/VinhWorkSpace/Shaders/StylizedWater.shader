Shader "Custom/StylizedWater"
{
    Properties
    {
        [Header(BrightTropicalOceanPalette)]
        _ShallowColor("Shallow Lagoon Color", Color) = (0.32, 0.95, 0.98, 0.52)
        _DeepColor("Mid Tropical Turquoise", Color) = (0.04, 0.72, 0.90, 0.99)
        _TroughColor("Wave Trough Deep Blue (3D Depth)", Color) = (0.01, 0.44, 0.72, 1.0)
        _CrestColor("Sunlit Subsurface Aqua", Color) = (0.26, 0.92, 0.98, 1.0)
        _SkyReflectColor("Silky Wave Ridge Sky Highlight", Color) = (0.72, 0.96, 1.0, 1.0)
        _DepthDistance("Shallow Depth Transition", Range(0.5, 10.0)) = 4.2
        _WaterClarity("Shallow Water Clarity", Range(0.0, 1.0)) = 0.80

        [Header(Realistic3DWaveRelief)]
        _NormalMap("Primary Wave Normal", 2D) = "bump" {}
        _DetailNormalMap("Fine Ripple Normal", 2D) = "bump" {}
        _WaveScale("Procedural Swell Frequency", Float) = 0.24
        _WaveSpeed("Wave Motion Speed", Float) = 0.95
        _WaveChoppiness("Wave Ridge Sharpness (Do gon song 3D)", Range(0.5, 3.0)) = 1.65
        _NormalTiling("Fine Ripple Tiling", Float) = 0.13
        _WaveStrength("Surface Normal Relief Strength", Range(0.2, 2.5)) = 1.30

        [Header(CrystalCausticsAndLiquidGloss)]
        _CausticsMap("Sunlit Caustics Texture", 2D) = "black" {}
        _CausticsScale("Caustics Tiling", Float) = 0.11
        _CausticsStrength("Open Water Caustics Glow", Range(0.0, 1.0)) = 0.26
        _ShallowCausticsStrength("Shallow Caustics Glow", Range(0.0, 1.5)) = 0.62
        _CausticsRefraction("Wave Lens Caustic Bending", Range(0.0, 2.0)) = 0.75

        [Header(SilkySpecularAndShoreline)]
        _FoamColor("Subtle Shore Contact Tint", Color) = (0.90, 0.99, 1.0, 0.65)
        _FoamDistance("Shore Contact Width", Range(0.02, 0.6)) = 0.16
        _ShadowColor("Island Shadow Tint", Color) = (0.02, 0.40, 0.62, 1.0)
        _ShadowStrength("Shadow Darkness", Range(0.0, 1.0)) = 0.28
        _HorizonColor("Horizon Blend Color", Color) = (0.14, 0.78, 0.94, 1.0)
        _ReflectionStrength("Silky Ridge Reflection", Range(0.0, 1.0)) = 0.58
        _FresnelPower("Fresnel Angle Falloff", Range(1.0, 8.0)) = 2.8
        _GlossBroad("Silky Broad Wave Sheen", Range(0.0, 1.5)) = 0.42
        _SunSheen("Crisp Sun Glint Intensity", Range(0.0, 2.0)) = 0.48
        _SunGloss("Crisp Sun Glint Sharpness", Range(16.0, 512.0)) = 220.0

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
            TEXTURE2D(_DetailNormalMap);
            SAMPLER(sampler_DetailNormalMap);
            TEXTURE2D(_CausticsMap);
            SAMPLER(sampler_CausticsMap);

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

                float _CausticsScale;
                float _CausticsStrength;
                float _ShallowCausticsStrength;
                float _CausticsRefraction;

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
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // Sóng biển trochoidal đan chéo tự nhiên (Seascape octave): lòng sóng tròn rộng, sống sóng nhô gợn mềm chân thực
            float SeaOctave(float2 uv, float choppy)
            {
                uv += ValueNoise(uv) * 0.85;
                float2 wv = 1.0 - abs(sin(uv));
                float2 swv = abs(cos(uv));
                wv = lerp(wv, swv, wv);
                return pow(max(1e-4, 1.0 - pow(wv.x * wv.y, 0.65)), choppy);
            }

            // Tổng hợp 5 tầng sóng đan nhau theo phổ sóng biển tự nhiên (từ sóng cồn 17m tới gợn nhỏ 0.9m)
            float EvalSeaHeight(float2 worldXZ, float time)
            {
                float freq = _WaveScale;
                float amp = 0.34;
                float choppy = _WaveChoppiness;
                float2 p = worldXZ * float2(0.88, 1.04);

                // Ma trận xoay giữa từng tầng sóng (x2 tần số) tạo các sườn sóng đan chéo tự nhiên như mặt biển thật
                float2x2 octaveRot = float2x2(1.62, 1.18, -1.18, 1.62);
                float h = 0.0;

                [unroll]
                for (int i = 0; i < 5; i++)
                {
                    float d1 = SeaOctave((p + float2(time * 0.85, time * 0.45)) * freq, choppy);
                    float d2 = SeaOctave((p - float2(time * 0.55, -time * 0.35)) * freq, choppy);
                    h += (d1 + d2) * amp;
                    p = mul(octaveRot, p);
                    freq *= 1.04;
                    amp *= 0.44;
                    choppy = lerp(choppy, 1.05, 0.22);
                }
                return h;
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

                // 1. ĐỊA HÌNH SÓNG NƯỚC 3D CHÂN THỰC + PHÁP TUYẾN MƯỢT (3D Trochoidal Swells + Dual Normal Maps)
                float t = _Time.y * _WaveSpeed;
                float eps = lerp(0.14, 0.45, saturate(distToCam / 90.0));
                float hCenter = EvalSeaHeight(worldXZ, t);
                float hRight  = EvalSeaHeight(worldXZ + float2(eps, 0.0), t);
                float hUp     = EvalSeaHeight(worldXZ + float2(0.0, eps), t);

                float2 procSlope = float2(hCenter - hRight, hCenter - hUp) / eps;

                // Gợn lụa mịn từ 2 lớp Normal Map chuyển động chéo
                float2 nUV1 = worldXZ * _NormalTiling + float2(t * 0.045, t * 0.032);
                float2 nUV2 = worldXZ * (_NormalTiling * 1.78) + float2(-t * 0.036, t * 0.052);
                float2 nUV3 = worldXZ * (_NormalTiling * 3.10) + float2(t * 0.062, -t * 0.041);

                half3 texN1 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, nUV1));
                half3 texN2 = UnpackNormal(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, nUV2));
                half3 texN3 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, nUV3));
                float2 microSlope = (texN1.xy * 0.50 + texN2.xy * 0.35 + texN3.xy * 0.22);

                float2 totalSlope = (procSlope * 0.88 + microSlope * 0.52) * _WaveStrength * farFade;
                half3 waveNormalWS = (half3)normalize(float3(totalSlope.x, 1.0, totalSlope.y));

                // Chuẩn hóa độ cao sóng (0 = đáy lòng sóng, 1 = sống sóng nhô cao)
                half waveHeight01 = (half)saturate(hCenter * 0.85);

                // 2. KHỐI SÁNG TỐI 3D CỦA LÒNG SÓNG & SƯỜN SÓNG (Sculpted Liquid Volume like Reference Photo 1)
                half3 viewDirWS = (half3)normalize(camPosWS - input.positionWS);

                // Hướng sáng xiên nhẹ ngang mặt biển giúp sườn trước sáng óng, sườn khuất sâu xanh thẫm dù đèn scene chiếu đứng
                half3 grazingSkyDir = normalize(half3(-0.48h, 0.42h, -0.77h));
                half3 backSlopeDir  = normalize(half3(0.48h, 0.35h, 0.80h));
                half slopeLit  = saturate(dot(waveNormalWS, grazingSkyDir));
                half slopeDark = saturate(dot(waveNormalWS, backSlopeDir));

                // Lòng sóng & sườn khuất mang sắc xanh biển sâu; thân sóng xanh ngọc tươi; sống sóng ánh ngọc lam trong
                half troughMask = saturate((1.0h - waveHeight01) * 0.65h + (slopeDark - 0.32h) * 1.15h) * farFade;
                half crestSSS   = saturate(pow(waveHeight01, 1.45h) * 0.72h + (slopeLit - 0.38h) * 0.85h) * farFade;

                half3 deepBodyColor = lerp(_DeepColor.rgb, _TroughColor.rgb, saturate(troughMask * 0.82h));
                deepBodyColor = lerp(deepBodyColor, _CrestColor.rgb, saturate(crestSSS * 0.68h));

                // 3. VÂN NẮNG CAUSTICS KHÚC XẠ THEO GỢN NƯỚC (Refracted Sunlit Caustic Ribbons like Reference Photo 2)
                float2 lensOffset = waveNormalWS.xz * _CausticsRefraction;
                float2 cUV1 = worldXZ * _CausticsScale + lensOffset * 0.42 + float2(t * 0.024, -t * 0.018);
                float2 cUV2 = worldXZ * (_CausticsScale * 1.37) - lensOffset * 0.34 + float2(-t * 0.019, t * 0.026);
                half3 caustA = SAMPLE_TEXTURE2D(_CausticsMap, sampler_CausticsMap, cUV1).rgb;
                half3 caustB = SAMPLE_TEXTURE2D(_CausticsMap, sampler_CausticsMap, cUV2).rgb;
                // Lấy giao thoa + gợn sáng hội tụ dưới sườn sóng cong
                half causticPattern = saturate(min(caustA.r, caustB.r) * 1.45h + (caustA.g + caustB.g) * 0.24h);
                causticPattern = smoothstep(0.18h, 0.86h, causticPattern);
                half3 causticTint = half3(0.48h, 0.98h, 1.0h) * causticPattern;

                // Vân nắng ánh nhẹ dưới làn nước xanh ngọc ngoài khơi giúp nước có chiều sâu trong vắt
                half3 baseWaterColor = deepBodyColor + causticTint * ((half)_CausticsStrength * (0.45h + 0.55h * waveHeight01) * farFade);
                half alpha = _DeepColor.a;

                // 4. VÙNG NƯỚC NÔNG TRONG VẮT QUANH ĐẢO (Shallow Lagoon Refraction & Caustics)
                if (hasSubmergedFloor && waterDepth < _DepthDistance)
                {
                    float2 refractUV = screenUV + waveNormalWS.xz * 0.022h * saturate(waterDepth / 1.4h);
                    float3 underwaterScene = SampleSceneColor(refractUV);

                    float depthFactor = saturate(waterDepth / max(0.2, _DepthDistance));
                    half shallowMask = 1.0h - (half)smoothstep(0.0, 1.0, depthFactor);

                    half3 shallowFloor = (half3)underwaterScene * lerp(_ShallowColor.rgb * 1.16h, half3(1.0h, 1.0h, 1.0h), 0.25h);
                    shallowFloor += causticTint * ((half)_ShallowCausticsStrength * shallowMask);

                    half3 shallowGrad = lerp(_ShallowColor.rgb + causticTint * ((half)_ShallowCausticsStrength * 0.45h), baseWaterColor, depthFactor);
                    baseWaterColor = lerp(shallowGrad, shallowFloor, shallowMask * (half)_WaterClarity);
                    alpha = lerp(_ShallowColor.a, _DeepColor.a, smoothstep(0.0, 0.55, depthFactor));
                }

                half4 finalColor = half4(baseWaterColor, alpha);

                // Viền nước mơn man mảnh tự nhiên ngay sát mép chân đảo (không vẽ vệt trắng hoạt hình)
                if (hasSubmergedFloor && waterDepth < _FoamDistance)
                {
                    half rim = (half)saturate(1.0 - waterDepth / max(0.02, _FoamDistance));
                    rim = smoothstep(0.25h, 0.92h, rim) * (0.75h + 0.25h * waveHeight01);
                    finalColor.rgb = lerp(finalColor.rgb, _FoamColor.rgb, rim * _FoamColor.a);
                    finalColor.a = max(finalColor.a, rim * _FoamColor.a);
                }

                // 5. BÓNG ĐỔ TỪ ĐẢO VÀ CÂY CỐI
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half shadow = (half)mainLight.shadowAttenuation;

                half3 shadowedWater = lerp(finalColor.rgb, _ShadowColor.rgb, (half)_ShadowStrength);
                finalColor.rgb = lerp(shadowedWater, finalColor.rgb, shadow);

                // 6. ĐỘ BÓNG LỤA MẶT NƯỚC & PHẢN CHIẾU BẦU TRỜI TRÊN SƯỜN SÓNG (Silky Liquid Fresnel + Dual Specular)
                half NdotV = saturate(dot(waveNormalWS, viewDirWS));
                half fresnel = pow(1.0h - NdotV, (half)_FresnelPower);
                // Sườn sóng nghiêng hướng về phía camera/bầu trời bắt ánh bạc xanh óng ả như mặt nước thật
                half ridgeHighlight = saturate(fresnel + smoothstep(0.46h, 0.88h, slopeLit) * 0.42h);
                finalColor.rgb = lerp(finalColor.rgb, _SkyReflectColor.rgb, saturate(ridgeHighlight * (half)_ReflectionStrength) * farFade);

                // Lớp bóng mượt rộng (silky liquid sheen) + ánh nắng lấp lánh trên đỉnh gợn
                half3 sheenLightDir = normalize((half3)mainLight.direction + grazingSkyDir * 0.65h);
                half3 halfDirBroad = normalize(sheenLightDir + viewDirWS);
                half broadSpec = pow(saturate(dot(waveNormalWS, halfDirBroad)), 26.0h) * (half)_GlossBroad * shadow * farFade;

                half3 halfDirSharp = normalize((half3)mainLight.direction + viewDirWS);
                half sharpSpec = pow(saturate(dot(waveNormalWS, halfDirSharp)), (half)_SunGloss) * (half)_SunSheen * shadow * farFade;

                finalColor.rgb += broadSpec * half3(0.68h, 0.96h, 1.0h) + sharpSpec * (half3)mainLight.color;

                // 7. HÒA TAN MƯỢT MÀ VÀO ĐƯỜNG CHÂN TRỜI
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
