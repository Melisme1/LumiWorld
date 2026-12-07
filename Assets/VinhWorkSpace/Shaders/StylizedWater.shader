Shader "Custom/StylizedWater"
{
    Properties
    {
        [Header(CrystalClearCaribbeanColors)]
        _ShallowColor("Shallow Color (Ngoc lam trong vat)", Color) = (0.34, 0.93, 0.97, 0.62)
        _DeepColor("Deep Color (Xanh ngoc sang tuoi)", Color) = (0.05, 0.73, 0.90, 0.99)
        _CrestColor("Wave Swell Highlight Color", Color) = (0.24, 0.86, 0.97, 1.0)
        _DepthDistance("Depth Distance (Do sau chuyen mau)", Range(0.5, 10.0)) = 3.8
        _WaterClarity("Water Clarity (Do trong suot)", Range(0.0, 1.0)) = 0.72

        [Header(NormalMapShimmer)]
        _NormalMap("Water Normal Texture", 2D) = "bump" {}
        _WaveScale("Shimmer Normal Tiling", Float) = 0.14
        _WaveSpeed("Wave Travel Speed", Float) = 0.55
        _WaveStrength("Shimmer Normal Strength", Range(0.0, 1.5)) = 0.35

        [Header(CurvedArcWaveSets)]
        _WaveDir("Wave Travel Direction (XZ)", Vector) = (0.82, 0.57, 0, 0)
        _ArcScale("Wave Arc Spacing", Float) = 1.0
        _ArcSpeed("Wave Arc Travel Speed", Float) = 1.85
        _ArcCurvature("Wave Arc Bend (Do cong vong cung)", Range(0.04, 0.30)) = 0.14
        _ArcFoamStrength("Open Sea Arc Foam Opacity", Range(0.0, 1.0)) = 0.88

        [Header(ConcentricIslandShoreSurf)]
        _FoamColor("Wave Crest White Color", Color) = (1.0, 1.0, 1.0, 0.96)
        _FoamDistance("Contact Shore Rim Width", Range(0.05, 1.0)) = 0.26
        _ShoreWaveWidth("Concentric Surf Distance", Range(0.5, 6.0)) = 3.4
        _ShoreWaveSpeed("Concentric Surf Speed", Float) = 0.42
        _ShoreWaveFrequency("Concentric Surf Rings", Float) = 2.4

        [Header(IslandShadowsAndLighting)]
        _ShadowColor("Shadow Color (Bong do tren nuoc)", Color) = (0.04, 0.46, 0.65, 1.0)
        _ShadowStrength("Shadow Darkness", Range(0.0, 1.0)) = 0.28
        _HorizonColor("Horizon Sky Color", Color) = (0.18, 0.80, 0.95, 1.0)
        _ReflectionStrength("Sky Gloss Reflection", Range(0.0, 1.0)) = 0.14
        _FresnelPower("Reflection Falloff", Range(1.0, 8.0)) = 4.5
        _SunSheen("Sun Sparkle Sheen", Range(0.0, 2.0)) = 0.38
        _SunGloss("Sun Sparkle Sharpness", Range(10.0, 512.0)) = 210.0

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
                half4 _CrestColor;
                float _DepthDistance;
                float _WaterClarity;

                float _WaveScale;
                float _WaveSpeed;
                float _WaveStrength;

                float4 _WaveDir;
                float _ArcScale;
                float _ArcSpeed;
                float _ArcCurvature;
                float _ArcFoamStrength;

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

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float2 Hash22(float2 p)
            {
                float n = Hash21(p);
                return float2(n, Hash21(p + float2(19.19, 47.73)));
            }

            // Sinh từng đợt sóng hình vòng cung (crescent wave arcs) trôi mượt theo hướng gió
            // trả về x = phần đầu ngọn sóng trắng rõ, y = vệt bọt mờ kéo theo phía sau
            half2 EvalCurvedWaveArcSet(float along, float across, float2 cellSize, float time, float travelSpeed, float curvature, float2 seedOffset)
            {
                float movingAlong = along - time * travelSpeed;
                float2 gridCoord = float2(movingAlong / cellSize.x, across / cellSize.y);
                float2 cellId = floor(gridCoord);
                float2 cellUV = frac(gridCoord) - 0.5;

                float2 rnd = Hash22(cellId + seedOffset);

                // Chu kỳ sống của từng đợt sóng: nhô lên -> lướt tới -> tan dần
                float cycleSpeed = 0.24 + rnd.y * 0.10;
                float life = frac(time * cycleSpeed + rnd.x);
                half lifeEnvelope = (half)pow(sin(life * 3.14159265), 1.35);

                // Giãn bớt mật độ để mặt biển thoáng đãng, ra đúng nhịp "từng đợt"
                if (rnd.y < 0.24)
                    return half2(0.0h, 0.0h);

                // Lệch tâm ngẫu nhiên trong phạm vi an toàn của ô để không bao giờ bị cắt cạnh
                float2 centerJitter = (rnd - 0.5) * float2(0.28, 0.26);
                float lx = cellUV.x - centerJitter.x - (life - 0.5) * 0.10;
                float ly = cellUV.y - centerJitter.y;

                // Bề ngang cánh cung lớn dần nhẹ khi sóng vươn lên
                float halfSpan = lerp(0.22, 0.31, frac(rnd.x * 5.7)) * lerp(0.82, 1.08, life);
                float ny = ly / max(0.05, halfSpan);
                if (abs(ny) >= 1.0)
                    return half2(0.0h, 0.0h);

                // Đường cong hình vòng cung (hai đầu cánh cung uốn lùi về phía sau hướng sóng chạy)
                float arcBend = -curvature * (ny * ny) + sin(ny * 3.14159 + rnd.x * 6.283) * 0.012;
                float dFront = lx - arcBend;

                // Vuốt nhọn mượt hai đầu mút vòng cung
                float tipTaper = saturate(1.0 - ny * ny);
                float smoothTip = pow(tipTaper, 0.72);

                // Đầu sóng mảnh sắc nét, đuôi sóng tan mềm phía sau
                float crestThick = 0.026 * smoothTip;
                float frontEdge = 1.0 - smoothstep(0.0, max(0.004, crestThick * 0.55), dFront);
                float coreBack  = smoothstep(-max(0.005, crestThick * 1.05), 0.0, dFront);
                float wakeBack  = smoothstep(-max(0.012, crestThick * 3.60), 0.0, dFront);

                half crest = (half)(frontEdge * coreBack * smoothstep(0.0, 0.20, tipTaper)) * lifeEnvelope;
                half wake  = (half)(frontEdge * wakeBack * smoothTip * 0.42) * lifeEnvelope;
                return half2(crest, wake);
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
                float distToCam = length(GetCameraPositionWS() - input.positionWS);
                half farFade = 1.0h - (half)smoothstep(_FogStart * 0.70, _FogEnd * 0.96, distToCam);

                float2 screenUV = input.screenPos.xy / max(1e-5, input.screenPos.w);
                float rawSceneDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                float waterEyeDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                float waterDepth = max(0.0, sceneEyeDepth - waterEyeDepth);
                bool hasSubmergedFloor = (waterDepth < 28.0);

                // Hướng di chuyển của từng đợt sóng ngoài khơi
                float2 dir = normalize(_WaveDir.xy + float2(1e-4, 0.0));
                float2 perp = float2(-dir.y, dir.x);
                float along = dot(worldXZ, dir);
                float across = dot(worldXZ, perp);

                // 1. GỢN NƯỚC LĂN TĂN NHẸ NHÀNG (Clean Surface Shimmer)
                float t = _Time.y * _WaveSpeed;
                float2 uv1 = worldXZ * _WaveScale + dir * (t * 0.12);
                float2 uv2 = worldXZ * (_WaveScale * 1.45) + float2(-dir.x * 0.4, dir.y) * (t * 0.09);
                half3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv1));
                half3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv2));
                half3 blendedNormalTS = normalize(half3((n1.xy + n2.xy) * (half)_WaveStrength, n1.z * n2.z));
                half3 waveNormalWS = normalize(half3(blendedNormalTS.x, 1.0h, blendedNormalTS.y));

                // Các dải sóng ngầm cong nhẹ nhịp nhàng làm nền màu biển sống động
                float swellWave = sin((along + sin(across * 0.14) * 2.2) * 0.34 - _Time.y * (_ArcSpeed * 0.62)) * 0.5 + 0.5;
                half swellTintMask = smoothstep(0.45h, 0.95h, (half)swellWave) * 0.38h * farFade;

                // 2. NỀN BIỂN XANH NGỌC TƯƠI SÁNG TRONG TRẺO
                half3 baseWaterColor = lerp(_DeepColor.rgb, _CrestColor.rgb, swellTintMask);
                half alpha = _DeepColor.a;

                if (hasSubmergedFloor && waterDepth < _DepthDistance)
                {
                    float2 refractUV = screenUV + blendedNormalTS.xy * 0.010h * saturate(waterDepth / 1.5h);
                    float3 underwaterScene = SampleSceneColor(refractUV);

                    float depthFactor = saturate(waterDepth / max(0.2, _DepthDistance));
                    half3 shallowWaterTint = (half3)underwaterScene * lerp(_ShallowColor.rgb * 1.15h, half3(1.0h, 1.0h, 1.0h), 0.20h);
                    half3 depthGradColor = lerp(_ShallowColor.rgb, baseWaterColor, depthFactor);

                    half clarity = (1.0h - smoothstep(0.0h, 1.0h, depthFactor)) * (half)_WaterClarity;
                    baseWaterColor = lerp(depthGradColor, shallowWaterTint, clarity);
                    alpha = lerp(_ShallowColor.a, _DeepColor.a, smoothstep(0.0, 0.60, depthFactor));
                }

                half4 finalColor = half4(baseWaterColor, alpha);

                // 3. TỪNG ĐỢT SÓNG HÌNH VÒNG CUNG DI CHUYỂN NGOÀI KHƠI (Rhythmic Curved Crescent Wave Sets)
                float scale = max(0.35, _ArcScale);
                half2 arcLayer1 = EvalCurvedWaveArcSet(
                    along, across,
                    float2(8.5, 11.5) * scale,
                    _Time.y, _ArcSpeed, _ArcCurvature,
                    float2(3.1, 7.7));

                half2 arcLayer2 = EvalCurvedWaveArcSet(
                    along + 4.2 * scale, across + 5.6 * scale,
                    float2(6.8, 9.4) * scale,
                    _Time.y + 2.3, _ArcSpeed * 0.92, _ArcCurvature * 1.08,
                    float2(15.4, 29.2));

                // Giảm nhẹ sóng ngoài khơi khi đã sát vào vùng sóng vỗ bờ quanh đảo
                half openSeaMask = hasSubmergedFloor ? (half)smoothstep(1.0, _ShoreWaveWidth * 0.85, waterDepth) : 1.0h;
                half arcWake  = saturate(max(arcLayer1.y, arcLayer2.y)) * openSeaMask * farFade;
                half arcCrest = saturate(max(arcLayer1.x, arcLayer2.x)) * openSeaMask * farFade;

                // Vệt nước sáng xanh nhạt kéo sau lưng vòng cung + đỉnh vòng cung trắng muốt
                finalColor.rgb = lerp(finalColor.rgb, lerp(_CrestColor.rgb, _FoamColor.rgb, 0.55h), arcWake * (half)_ArcFoamStrength);
                finalColor.rgb = lerp(finalColor.rgb, _FoamColor.rgb, arcCrest * (half)_ArcFoamStrength);
                finalColor.a = max(finalColor.a, arcCrest * (half)_ArcFoamStrength);

                // 4. TỪNG ĐỢT SÓNG VÒNG CUNG ÔM QUANH BỜ ĐẢO VỖ VÀO TRONG (Concentric Curved Island Surf)
                if (hasSubmergedFloor && waterDepth < _ShoreWaveWidth)
                {
                    float shoreNorm = saturate(waterDepth / max(0.2, _ShoreWaveWidth));
                    float shoreFade = smoothstep(1.0, 0.08, shoreNorm);

                    // Tách vòng sóng thành các cung sóng dài mềm mại ôm quanh rìa bất kỳ đảo nào (Starter & Wet Island)
                    float arcWaveA = sin(worldXZ.x * 0.26 + worldXZ.y * 0.19 + _Time.y * 0.35) * 0.5 + 0.5;
                    float arcWaveB = sin(worldXZ.x * 0.17 - worldXZ.y * 0.29 - _Time.y * 0.28 + 1.9) * 0.5 + 0.5;
                    half arcMask = smoothstep(0.22h, 0.56h, (half)max(arcWaveA, arcWaveB * 0.9));

                    // Pha sóng dịch chuyển từ ngoài khơi (waterDepth lớn) tiến dần vào bờ đảo (waterDepth -> 0)
                    float ringCoord = shoreNorm * _ShoreWaveFrequency + _Time.y * _ShoreWaveSpeed + (arcWaveA - 0.5) * 0.16;
                    float ringFrac = frac(ringCoord);

                    // Mỗi đợt sóng bờ có mép trước trắng rõ (ringFrac gần 0) và đuôi mờ phía sau
                    half surfCrest = (1.0h - smoothstep(0.0h, 0.11h, (half)ringFrac)) * smoothstep(0.0h, 0.03h, (half)ringFrac);
                    half surfWake  = (1.0h - smoothstep(0.05h, 0.34h, (half)ringFrac)) * 0.35h;
                    half shoreRings = saturate(surfCrest + surfWake) * arcMask * (half)shoreFade;

                    // Viền bọt trắng mảnh ôm sát chân các ô hex của đảo
                    float contactPulse = _FoamDistance * (0.88 + 0.18 * sin(_Time.y * (_ShoreWaveSpeed * 6.283)));
                    half contactRim = (half)saturate(1.0 - (waterDepth / max(0.02, contactPulse)));
                    contactRim = smoothstep(0.25h, 0.85h, contactRim);

                    half totalShoreFoam = saturate(max(contactRim * 0.92h, shoreRings * 0.88h)) * _FoamColor.a;
                    finalColor.rgb = lerp(finalColor.rgb, _FoamColor.rgb, totalShoreFoam);
                    finalColor.a = max(finalColor.a, totalShoreFoam);
                }

                // 5. BÓNG ĐỔ DỊU TỪ ĐẢO VÀ CÂY CỐI
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half shadow = (half)mainLight.shadowAttenuation;

                half3 shadowedWater = lerp(finalColor.rgb, _ShadowColor.rgb, (half)_ShadowStrength);
                finalColor.rgb = lerp(shadowedWater, finalColor.rgb, shadow);

                // 6. ÁNH NẮNG LẤP LÁNH NHẸ TRÊN MẶT BIỂN
                half3 viewDirWS = normalize((half3)(GetCameraPositionWS() - input.positionWS));
                half3 halfDir = normalize((half3)mainLight.direction + viewDirWS);
                half NdotH = saturate(dot(waveNormalWS, halfDir));
                half sunSpecular = pow(NdotH, (half)_SunGloss) * (half)_SunSheen * shadow * farFade;
                finalColor.rgb += sunSpecular * (half3)mainLight.color;

                // 7. PHẢN CHIẾU BẦU TRỜI & HÒA TAN ĐƯỜNG CHÂN TRỜI
                half fresnel = pow(1.0h - saturate(dot(waveNormalWS, viewDirWS)), (half)_FresnelPower);
                half3 skyRefl = lerp(_HorizonColor.rgb, half3(0.76h, 0.94h, 1.0h), 0.50h);
                finalColor.rgb = lerp(finalColor.rgb, skyRefl, fresnel * (half)_ReflectionStrength * farFade);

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
