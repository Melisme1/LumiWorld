Shader "LumiWorld/Environment/StylizedCrystalOptical"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo (Base Color)", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint Color", Color) = (1, 1, 1, 1)
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0.0, 2.0)) = 1.0
        _MetallicGlossMap ("Metallic (R) Smoothness (A)", 2D) = "white" {}
        _CrystalMask ("Crystal Optical Mask (1=Crystal, 0=Rock)", 2D) = "white" {}
        _EmissionMap ("Emission Map", 2D) = "black" {}

        [Header(Stylized Crystal Optical Depth and Prism)]
        [HDR] _InnerColor ("Inner Glow Color", Color) = (1.15, 0.96, 1.08, 1)
        _InnerDepthStrength ("Inner Parallax Depth", Range(0.0, 0.12)) = 0.045
        _SubsurfaceGlow ("Subsurface Inner Luminance", Range(0.0, 2.5)) = 0.65

        [Header(Fresnel Rim and Iridescence)]
        [HDR] _FresnelColor ("Fresnel Edge Prism Color", Color) = (1.35, 1.15, 1.55, 1)
        _FresnelPower ("Fresnel Power", Range(1.0, 8.0)) = 3.2
        _FresnelIntensity ("Fresnel Intensity", Range(0.0, 3.0)) = 1.15
        _IridescenceStrength ("View Prism Shift", Range(0.0, 1.0)) = 0.35

        [Header(Sparkle Micro Glints)]
        [HDR] _SparkleColor ("Sparkle Glint Color (HDR)", Color) = (2.6, 2.35, 2.0, 1)
        _SparkleDensity ("Sparkle Cell Density", Range(8.0, 80.0)) = 34.0
        _SparkleThreshold ("Sparkle Sharpness", Range(0.85, 0.995)) = 0.955
        _SparkleIntensity ("Sparkle Intensity", Range(0.0, 4.0)) = 1.65
        _SparkleSpeed ("Shimmer Motion Speed", Range(0.0, 2.0)) = 0.45

        [Header(Surface PBR)]
        _SmoothnessOverride ("Crystal Smoothness", Range(0.5, 1.0)) = 0.92
        _SpecBoost ("Facet Specular Boost", Range(0.0, 2.0)) = 0.75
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float4 tangentWS   : TEXCOORD3;
                float3 viewDirTS   : TEXCOORD4;
                float  fogFactor   : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);           SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);           SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap);  SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_CrystalMask);       SAMPLER(sampler_CrystalMask);
            TEXTURE2D(_EmissionMap);       SAMPLER(sampler_EmissionMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _BumpScale;
                half4 _InnerColor;
                float _InnerDepthStrength;
                float _SubsurfaceGlow;
                half4 _FresnelColor;
                float _FresnelPower;
                float _FresnelIntensity;
                float _IridescenceStrength;
                half4 _SparkleColor;
                float _SparkleDensity;
                float _SparkleThreshold;
                float _SparkleIntensity;
                float _SparkleSpeed;
                float _SmoothnessOverride;
                float _SpecBoost;
            CBUFFER_END

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float3 Hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = float4(normInputs.tangentWS, IN.tangentOS.w);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);

                float3 viewDirWS = GetWorldSpaceViewDir(posInputs.positionWS);
                float3x3 worldToTangent = float3x3(
                    normInputs.tangentWS,
                    cross(normInputs.normalWS, normInputs.tangentWS) * IN.tangentOS.w,
                    normInputs.normalWS
                );
                OUT.viewDirTS = mul(worldToTangent, viewDirWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                half crystalMask = SAMPLE_TEXTURE2D(_CrystalMask, sampler_CrystalMask, IN.uv).r;
                half4 metalGloss = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, IN.uv);
                half3 emissionTex = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb;

                float3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                float3 bitangentWS = cross(IN.normalWS, IN.tangentWS.xyz) * IN.tangentWS.w;
                float3 normalWS = normalize(
                    normalTS.x * IN.tangentWS.xyz +
                    normalTS.y * bitangentWS +
                    normalTS.z * normalize(IN.normalWS)
                );

                float3 viewDirWS = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float3 viewDirTS = normalize(IN.viewDirTS);

                // Fake optical internal parallax depth (only where crystalMask > 0)
                float2 parallaxOffset = viewDirTS.xy * (_InnerDepthStrength * crystalMask);
                half3 innerAlbedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv - parallaxOffset).rgb;
                half3 crystalBody = lerp(baseSample.rgb, (baseSample.rgb * 0.55 + innerAlbedo * 0.65) * _InnerColor.rgb, crystalMask * 0.72);

                // Main directional light + Blinn-Phong crisp facet specular
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                float ndl = saturate(dot(normalWS, mainLight.direction));
                half3 ambient = SampleSH(normalWS);

                float3 halfVec = normalize(mainLight.direction + viewDirWS);
                float smoothness = lerp(metalGloss.a, max(metalGloss.a, _SmoothnessOverride), crystalMask);
                float specPower = exp2(9.0 * smoothness + 1.0);
                float specTerm = pow(saturate(dot(normalWS, halfVec)), specPower) * mainLight.shadowAttenuation;

                // Subtle prismatic Fresnel dispersion along crystal facet edges
                float ndv = saturate(dot(normalWS, viewDirWS));
                float fresnel = pow(1.0 - ndv, _FresnelPower) * crystalMask;
                float3 prismShift = 0.5 + 0.5 * cos(6.28318 * (ndv * 0.85 + float3(0.0, 0.33, 0.67)));
                half3 fresnelGlow = lerp(_FresnelColor.rgb, _FresnelColor.rgb * prismShift * 1.4, _IridescenceStrength) * (fresnel * _FresnelIntensity);

                // View-dependent animated micro-sparkle glints inside crystal facets
                float3 sparkleCell = floor(IN.positionWS * _SparkleDensity);
                float3 randVec = normalize(Hash33(sparkleCell) - 0.5 + 1e-4);
                float shimmerPhase = sin(_Time.y * _SparkleSpeed * 6.28 + Hash31(sparkleCell) * 24.0) * 0.12;
                float glitterAlign = saturate(dot(reflect(-viewDirWS, normalWS), normalize(randVec + mainLight.direction * 0.45)) + shimmerPhase);
                float sparkle = smoothstep(_SparkleThreshold, 1.0, glitterAlign) * crystalMask * _SparkleIntensity;

                // Subsurface transmission fake glow when light passes behind thin tips
                float wrapSubsurface = saturate(dot(-viewDirWS, mainLight.direction) * 0.5 + 0.5) * crystalMask * _SubsurfaceGlow;

                half3 lighting = ambient + mainLight.color * (ndl * mainLight.shadowAttenuation * 0.85 + 0.25);
                half3 finalColor = crystalBody * lighting
                                 + mainLight.color * specTerm * lerp(0.15, _SpecBoost, crystalMask)
                                 + fresnelGlow
                                 + baseSample.rgb * wrapSubsurface
                                 + _SparkleColor.rgb * sparkle
                                 + emissionTex;

                finalColor = MixFog(finalColor, IN.fogFactor);
                return half4(finalColor, 1.0);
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
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttr
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            ShadowVaryings ShadowVert(ShadowAttr IN)
            {
                ShadowVaryings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - posWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDir));
                #if UNITY_REVERSED_Z
                    OUT.positionCS.z = min(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    OUT.positionCS.z = max(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return OUT;
            }

            half4 ShadowFrag(ShadowVaryings IN) : SV_Target { return 0; }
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
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct DepthAttr { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct DepthVar { float4 positionCS : SV_POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };

            DepthVar DepthVert(DepthAttr IN)
            {
                DepthVar OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }
            half DepthFrag(DepthVar IN) : SV_Target { return IN.positionCS.z; }
            ENDHLSL
        }
    }
}
