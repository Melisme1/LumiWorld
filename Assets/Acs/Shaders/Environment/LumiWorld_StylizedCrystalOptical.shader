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

        [Header(Optical Body)]
        // Linear RGB stores the sky and pearl lobes. Alpha holds the smaller facet highlights.
        [NoScaleOffset][NonModifiableTextureData] _CrystalMatCap ("Pearl MatCap", 2D) = "black" {}
        _MatCapStrength ("Reflected Light", Range(0, 1)) = 0.36
        [HDR] _InnerColor ("Inner Tint", Color) = (1.15, 0.96, 1.08, 1)
        _SubsurfaceGlow ("Backlight", Range(0.0, 2.5)) = 0.65

        [Header(Fresnel Rim and Iridescence)]
        [HDR] _FresnelColor ("Fresnel Edge Prism Color", Color) = (1.35, 1.15, 1.55, 1)
        _FresnelPower ("Fresnel Power", Range(1.0, 8.0)) = 3.2
        _FresnelIntensity ("Fresnel Intensity", Range(0.0, 3.0)) = 1.15
        _IridescenceStrength ("View Prism Shift", Range(0.0, 1.0)) = 0.35

        [Header(Facet Highlights)]
        [HDR] _SparkleColor ("Facet Tint", Color) = (2.6, 2.35, 2.0, 1)
        _SparkleIntensity ("Glint Strength", Range(0, 4)) = 1.35
        _ChromaMask ("Protect Neutral Inlays", Range(0, 1)) = 0
        _SmoothnessOverride ("Crystal Smoothness Limit", Range(0.5, 1.0)) = 0.9
        _SpecBoost ("Sun Highlight", Range(0.0, 2.0)) = 0.75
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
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
                float  fogFactor   : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);           SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);           SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap);  SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_CrystalMask);       SAMPLER(sampler_CrystalMask);
            TEXTURE2D(_EmissionMap);       SAMPLER(sampler_EmissionMap);
            TEXTURE2D(_CrystalMatCap);     SAMPLER(sampler_CrystalMatCap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _BumpScale;
                half4 _InnerColor;
                float _MatCapStrength;
                float _SubsurfaceGlow;
                half4 _FresnelColor;
                float _FresnelPower;
                float _FresnelIntensity;
                float _IridescenceStrength;
                half4 _SparkleColor;
                float _SparkleIntensity;
                float _ChromaMask;
                float _SmoothnessOverride;
                float _SpecBoost;
            CBUFFER_END

            float2 MatCapUV(float3 normalWS, float3 viewDirWS)
            {
                // Rotate the view ray onto camera Z so the reflection stays round off-centre.
                float3 n = TransformWorldToViewDir(normalWS);
                float3 v = TransformWorldToViewDir(viewDirWS);
                float2 xy = n.xy - v.xy * ((dot(n, v) + n.z) / max(1.0 + v.z, 1e-4));
                return xy * 0.5 + 0.5;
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
                OUT.tangentWS = float4(normInputs.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                half crystalMask = SAMPLE_TEXTURE2D(_CrystalMask, sampler_CrystalMask, IN.uv).r;
                // Moon Relic has silver inlays and no separate crystal mask.
                half chroma = Max3(baseSample.r, baseSample.g, baseSample.b)
                            - Min3(baseSample.r, baseSample.g, baseSample.b);
                crystalMask *= lerp(1.0h, smoothstep(0.025h, 0.19h, chroma), _ChromaMask);
                half4 metalGloss = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, IN.uv);
                half3 emissionTex = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb;

                float3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                float3 bitangentWS = cross(IN.normalWS, IN.tangentWS.xyz) * IN.tangentWS.w;
                float3 normalWS = normalize(
                    normalTS.x * IN.tangentWS.xyz +
                    normalTS.y * bitangentWS +
                    normalTS.z * normalize(IN.normalWS)
                );

                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                half ndl = saturate(dot(normalWS, sun.direction));
                half ndv = saturate(dot(normalWS, viewDirWS));
                half lit = ndl * sun.shadowAttenuation;

                // Keep the painted albedo at its authored UV, including on small atlas islands.
                half3 tint = lerp(1.0h.xxx, _InnerColor.rgb, 0.55h * crystalMask);
                half3 light = SampleSH(normalWS) + sun.color * (0.24h + 0.82h * lit);
                half back = saturate(dot(-viewDirWS, sun.direction)) * _SubsurfaceGlow;
                half3 body = baseSample.rgb * tint * (light + crystalMask * back * 0.32h);

                // Keep brush strokes coherent over the fine grain in a Meshy normal map.
                float3 facet = normalize(lerp(normalize(IN.normalWS), normalWS, 0.48));
                half4 pearl = SAMPLE_TEXTURE2D(_CrystalMatCap, sampler_CrystalMatCap,
                                              MatCapUV(facet, viewDirWS));
                half gloss = min(metalGloss.a, _SmoothnessOverride);
                half facing = saturate(dot(facet, SafeNormalize(sun.direction + viewDirWS)));
                half sunBand = smoothstep(lerp(0.82h, 0.95h, gloss), 1.0h, facing);
                half3 specular = sun.color * sunBand * lit * gloss * lerp(0.08h, 0.26h * _SpecBoost, crystalMask);

                // The UV mask follows the mesh. Mips and pixel footprint fade unresolved glints.
                float footprint = max(length(ddx(IN.positionWS)), length(ddy(IN.positionWS)));
                half detail = 1.0h - smoothstep(0.005, 0.028, footprint);
                half glint = pearl.a * smoothstep(0.42h, 0.96h, facing) * lit * detail;
                half3 glintColor = _SparkleColor.rgb * (_SparkleIntensity * 0.16h * glint);
                half3 reflection = pearl.rgb * _MatCapStrength * (0.4h + 0.6h * lit);
                half edge = pow(1.0h - ndv, _FresnelPower) * _FresnelIntensity;
                half3 prism = lerp(_FresnelColor.rgb, _InnerColor.rgb, _IridescenceStrength * ndv);
                reflection *= lerp(1.0h.xxx, _FresnelColor.rgb, _IridescenceStrength);
                half3 rim = prism * edge * (0.12h + 0.18h * lit);
                half3 finalColor = body + specular + emissionTex
                                 + crystalMask * (reflection + rim + glintColor);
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
