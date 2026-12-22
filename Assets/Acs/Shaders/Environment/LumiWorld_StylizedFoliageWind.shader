Shader "LumiWorld/Environment/StylizedFoliageWind"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo (Base Color)", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint Color", Color) = (1, 1, 1, 1)
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0.0, 2.0)) = 1.15
        _MetallicGlossMap ("Metallic (R) Smoothness (A)", 2D) = "white" {}
        _Metallic ("Metallic", Range(0.0, 1.0)) = 0.0
        _Smoothness ("Smoothness", Range(0.0, 1.0)) = 0.20

        [Header(Stylized Matte Shading)]
        _DiffuseWrap ("Soft Diffuse Wrap", Range(0.0, 0.45)) = 0.16
        _ShadowStrength ("Shadow Strength", Range(0.0, 1.0)) = 0.68
        _SubsurfaceColor ("Sunlit Backlight Tint", Color) = (1.05, 0.98, 0.72, 1.0)
        _SubsurfaceStrength ("Sunlit Backlight Strength", Range(0.0, 0.6)) = 0.15

        [Header(Wind Sway)]
        _WindDirection ("Wind Direction (XZ)", Vector) = (1.0, 0.0, 0.15, 0.0)
        _WindSpeed ("Primary Gust Speed", Float) = 1.45
        _WindAmplitude ("Primary Sway Amplitude (m)", Range(0.0, 0.25)) = 0.045
        _WindWaveScale ("World Gust Wave Scale", Float) = 0.42
        _FlutterSpeed ("Leaf Flutter Speed", Float) = 3.1
        _FlutterStrength ("Leaf Flutter Amplitude (m)", Range(0.0, 0.08)) = 0.012
        _ArcDrop ("Stem Arc Shortening", Range(0.0, 0.6)) = 0.22

        [Header(Weight Mask)]
        _UseVertexColorMask ("Use Vertex Color R/G (1=VC, 0=Height Fallback)", Float) = 1.0
        _FallbackPinHeight ("Fallback Root Pin Height (m)", Float) = 0.06
        _FallbackTopHeight ("Fallback Top Height (m)", Float) = 0.85
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        // Global weather/disaster wind multiplier (unset 0.0 defaults safely to 1.0 cozy breeze)
        float _LumiWorldWindStrength;

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _BumpScale;
            float _Metallic;
            float _Smoothness;
            float _DiffuseWrap;
            float _ShadowStrength;
            half4 _SubsurfaceColor;
            float _SubsurfaceStrength;

            float4 _WindDirection;
            float _WindSpeed;
            float _WindAmplitude;
            float _WindWaveScale;
            float _FlutterSpeed;
            float _FlutterStrength;
            float _ArcDrop;

            float _UseVertexColorMask;
            float _FallbackPinHeight;
            float _FallbackTopHeight;
        CBUFFER_END

        // Computes smooth, root-pinned world-space wind displacement synchronized across all passes.
        // Uses strictly continuous spatial phase (never discontinuous per-island VC.g or vertex hash)
        // so Meshy UV-seam split vertices at identical positions always move bit-identically with zero tearing.
        float3 ApplyFoliageWindWS(float3 positionOS, float3 positionWS, half4 vertexColor)
        {
            float weight;
            if (_UseVertexColorMask > 0.5)
            {
                weight = saturate((float)vertexColor.r);
            }
            else
            {
                float h = saturate((positionOS.y - _FallbackPinHeight) / max(0.02, _FallbackTopHeight - _FallbackPinHeight));
                weight = pow(h, 1.6);
            }

            if (weight <= 0.0005 || (_WindAmplitude <= 0.0001 && _FlutterStrength <= 0.0001))
                return positionWS;

            float globalWind = (_LumiWorldWindStrength > 0.0001) ? _LumiWorldWindStrength : 1.0;

            float2 rawDir = _WindDirection.xz;
            float dirLen = length(rawDir);
            float2 windDir = dirLen > 1e-4 ? (rawDir / dirLen) : float2(1.0, 0.0);
            float2 crossDir = float2(-windDir.y, windDir.x);

            // Object anchor in world space so stems within one clump share a coherent primary gust wave
            float3 pivotWS = GetObjectToWorldMatrix()._m03_m13_m23;
            float spatialPhase = dot(pivotWS.xz, windDir) * _WindWaveScale
                               + dot(positionWS.xz, crossDir) * (_WindWaveScale * 0.45);

            float t = _Time.y;
            // Rolling gust envelope (gentle breathing + directional lean)
            float gustWave = sin(t * _WindSpeed - spatialPhase) * 0.65
                           + sin(t * (_WindSpeed * 0.53) - spatialPhase * 0.7 + 1.3) * 0.35;
            float leanBias = 0.25 + 0.75 * (gustWave * 0.5 + 0.5);

            // Continuous spatial micro-flutter across leaves/petals (seam-invariant across split UV vertices)
            float continuousPhase = dot(positionWS.xz, float2(2.3, 2.9)) + positionWS.y * 1.4;
            float flutter = sin(t * _FlutterSpeed + continuousPhase);
            float crossFlutter = cos(t * (_FlutterSpeed * 0.87) + continuousPhase * 1.13 + 0.7);

            float amp = _WindAmplitude * globalWind;
            float flt = _FlutterStrength * min(globalWind, 1.8);

            float mainDisp = (gustWave * 0.68 + leanBias * 0.32) * amp * weight;
            float flutterAlong = flutter * flt * weight;
            float flutterCross = crossFlutter * (flt * 0.75) * weight;

            float2 horizOffset = windDir * (mainDisp + flutterAlong) + crossDir * flutterCross;
            float horizLen = length(horizOffset);
            float vertDrop = -horizLen * _ArcDrop * saturate(weight);

            return positionWS + float3(horizOffset.x, vertDrop, horizOffset.y);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float4 tangentWS   : TEXCOORD3;
                half   windWeight  : TEXCOORD4;
                float  fogFactor   : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyFoliageWindWS(IN.positionOS.xyz, posWS, IN.color);

                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = float4(normInputs.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                OUT.windWeight = IN.color.r;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 albedo = baseSample.rgb * _BaseColor.rgb;

                half4 nrmSample = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv);
                half3 normalTS = UnpackNormalScale(nrmSample, (half)_BumpScale);

                half3 nWS = normalize((half3)IN.normalWS);
                half3 tWS = normalize((half3)IN.tangentWS.xyz);
                half3 bWS = normalize(cross(nWS, tWS) * (half)IN.tangentWS.w);
                half3 N = normalize(tWS * normalTS.x + bWS * normalTS.y + nWS * normalTS.z);

                half4 metGloss = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, IN.uv);
                half smoothness = saturate(metGloss.a * (half)_Smoothness);
                half roughness = max(0.08h, 1.0h - smoothness);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half3 L = normalize((half3)mainLight.direction + half3(0.0001h, 0.0001h, 0.0001h));
                half3 V = normalize((half3)(GetCameraPositionWS() - IN.positionWS));
                half3 H = normalize(L + V);

                half NdotL = dot(N, L);
                half wrapped = saturate((NdotL + (half)_DiffuseWrap) / (1.0h + (half)_DiffuseWrap));
                half shadowAtten = lerp(1.0h - (half)_ShadowStrength, 1.0h, (half)mainLight.shadowAttenuation);
                half3 directDiffuse = albedo * (half3)mainLight.color * wrapped * shadowAtten;

                // Soft matte PBR specular (strictly capped to avoid plastic glare)
                half NdotH = saturate(dot(N, H));
                half specPower = lerp(8.0h, 64.0h, smoothness);
                half specStrength = smoothness * smoothness * 0.28h;
                half3 directSpec = (half3)mainLight.color * pow(NdotH, specPower) * specStrength * shadowAtten * saturate(NdotL * 2.0h);

                // Gentle sunlit translucency on leaves/petals (weighted by windWeight so rock/trunks stay solid)
                half backLight = pow(saturate(dot(V, -L)), 2.5h) * 0.65h + saturate(-NdotL) * 0.35h;
                half sssMask = saturate(IN.windWeight * 1.4h);
                half3 sss = albedo * _SubsurfaceColor.rgb * (half3)mainLight.color * backLight * (half)_SubsurfaceStrength * sssMask * shadowAtten;

                // Indirect ambient via SH with subtle warm-sky floor
                half3 sh = SampleSH(N);
                half3 ambient = albedo * sh;

                half3 color = directDiffuse + directSpec + sss + ambient;

                #ifdef _ADDITIONAL_LIGHTS
                uint additionalCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < additionalCount; ++li)
                {
                    Light addLight = GetAdditionalLight(li, IN.positionWS);
                    half addNdotL = saturate((dot(N, (half3)addLight.direction) + (half)_DiffuseWrap) / (1.0h + (half)_DiffuseWrap));
                    color += albedo * (half3)addLight.color * (addNdotL * (half)(addLight.distanceAttenuation * addLight.shadowAttenuation));
                }
                #endif

                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0h);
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyFoliageWindWS(IN.positionOS.xyz, posWS, IN.color);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    OUT.positionCS.z = min(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    OUT.positionCS.z = max(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return OUT;
            }

            half4 ShadowFrag(Varyings IN) : SV_Target { return 0; }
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyFoliageWindWS(IN.positionOS.xyz, posWS, IN.color);
                OUT.positionCS = TransformWorldToHClip(posWS);
                return OUT;
            }

            half DepthFrag(Varyings IN) : SV_Target { return IN.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthNormalsVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyFoliageWindWS(IN.positionOS.xyz, posWS, IN.color);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 DepthNormalsFrag(Varyings IN) : SV_Target
            {
                return half4(normalize(IN.normalWS) * 0.5 + 0.5, 0.0);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
