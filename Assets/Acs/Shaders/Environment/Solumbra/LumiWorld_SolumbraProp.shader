Shader "LumiWorld/Solumbra/SolumbraProp"
{
    Properties
    {
        [Header(Dual Phase Control)]
        _NightBlend("Night Phase Blend (0=Day, 1=Night)", Range(0.0, 1.0)) = 0.0
        _DormantBlend("Dormant Slumber Blend (0=Active, 1=Sleeping)", Range(0.0, 1.0)) = 0.0
        _UseGlobalNightBlend("Use Global Solumbra Night Blend (0=Local, 1=Global)", Float) = 0.0

        [Header(Base PBR Maps)]
        [MainTexture] _BaseMap("Albedo (Base Color)", 2D) = "white" {}
        [MainColor] _BaseColor("Day Base Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _NightBaseTint("Night Base Tint", Color) = (0.94, 0.96, 1.04, 1.0)
        _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Range(0.0, 2.0)) = 1.0
        _MetallicGlossMap("Metallic (R) Smoothness (A)", 2D) = "white" {}
        _Metallic("Metallic Multiplier", Range(0.0, 1.0)) = 1.0
        _Smoothness("Smoothness Multiplier", Range(0.0, 1.0)) = 0.65

        [Header(Dual Phase Emission)]
        _EmissionMap("Emission Map", 2D) = "black" {}
        [HDR] _EmissionColor("Emission Color Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _DayEmissionIntensity("Day Emission Intensity", Range(0.0, 5.0)) = 0.35
        _NightEmissionIntensity("Night Emission Intensity", Range(0.0, 6.0)) = 1.85
        _EmissionPulseAmp("Gentle Glow Pulse Amplitude", Range(0.0, 0.35)) = 0.06
        _EmissionPulseSpeed("Gentle Glow Pulse Speed", Float) = 1.6

        [Header(Dual Phase Stylized Lighting and Rim)]
        _DiffuseWrap("Soft Diffuse Wrap", Range(0.0, 0.5)) = 0.20
        _ShadowStrength("Shadow Darkness", Range(0.0, 1.0)) = 0.50
        _DayAmbientScale("Day Ambient Scale", Range(0.2, 1.4)) = 0.85
        _NightDirectScale("Night Moon Direct Light Scale", Range(0.08, 1.0)) = 0.38
        _NightDirectTint("Night Moon Direct Color", Color) = (0.68, 0.78, 1.12, 1.0)
        _NightAmbientColor("Night Twilight Ambient", Color) = (0.28, 0.33, 0.56, 1.0)
        [HDR] _DayRimColor("Day Warm Back-Rim Color", Color) = (1.12, 0.96, 0.72, 1.0)
        _DayRimStrength("Day Rim Strength", Range(0.0, 0.8)) = 0.14
        [HDR] _NightRimColor("Night Moon/Biolum Rim Color", Color) = (0.58, 0.72, 1.25, 1.0)
        _NightRimStrength("Night Rim Strength", Range(0.0, 1.2)) = 0.34
        _RimPower("Rim Falloff Power", Range(1.5, 6.0)) = 3.0

        [Header(Optional Seam Safe Wind and UV Scroll)]
        _WindAmplitude("Wind Sway Amplitude (0=Rigid)", Range(0.0, 0.12)) = 0.0
        _WindSpeed("Wind Sway Speed", Float) = 1.35
        _WindPinHeight("Root Pin Height OS (m)", Float) = 0.08
        _WindTopHeight("Full Sway Height OS (m)", Float) = 1.60
        _UVScrollSpeed("UV Scroll Speed (xy, e.g. Hourglass Sand)", Vector) = (0.0, 0.0, 0.0, 0.0)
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

        float _SolumbraGlobalNightBlend;
        float _SolumbraGlobalNightActive;

        CBUFFER_START(UnityPerMaterial)
            float _NightBlend;
            float _DormantBlend;
            float _UseGlobalNightBlend;

            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _NightBaseTint;
            float _BumpScale;
            float _Metallic;
            float _Smoothness;

            half4 _EmissionColor;
            float _DayEmissionIntensity;
            float _NightEmissionIntensity;
            float _EmissionPulseAmp;
            float _EmissionPulseSpeed;

            float _DiffuseWrap;
            float _ShadowStrength;
            float _DayAmbientScale;
            float _NightDirectScale;
            half4 _NightDirectTint;
            half4 _NightAmbientColor;
            half4 _DayRimColor;
            float _DayRimStrength;
            half4 _NightRimColor;
            float _NightRimStrength;
            float _RimPower;

            float _WindAmplitude;
            float _WindSpeed;
            float _WindPinHeight;
            float _WindTopHeight;
            float4 _UVScrollSpeed;
        CBUFFER_END

        // Seam-invariant continuous spatial wind (zero tearing across Meshy split UV vertices!)
        float3 ApplySolumbraWindWS(float3 positionOS, float3 positionWS)
        {
            float effAmp = _WindAmplitude * (1.0 - saturate(_DormantBlend) * 0.65);
            if (effAmp <= 0.0001) return positionWS;
            float h = saturate((positionOS.y - _WindPinHeight) / max(0.05, _WindTopHeight - _WindPinHeight));
            float w = h * h;
            if (w <= 0.0005) return positionWS;

            float3 pivotWS = GetObjectToWorldMatrix()._m03_m13_m23;
            float t = _Time.y * _WindSpeed;
            float phase = dot(pivotWS.xz, float2(0.45, 0.35)) + dot(positionWS.xz, float2(0.85, 0.65));
            float gust = sin(t + phase) * 0.7 + sin(t * 0.57 + phase * 0.8 + 1.2) * 0.3;
            float crossWave = cos(t * 0.83 + phase * 1.1 + 0.5) * 0.35;
            return positionWS + float3(gust * effAmp * w, -abs(gust) * effAmp * 0.16 * w, crossWave * effAmp * w);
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _LIGHT_LAYERS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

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
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 tangentWS  : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_EmissionMap);      SAMPLER(sampler_EmissionMap);

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplySolumbraWindWS(IN.positionOS.xyz, posWS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap) + _UVScrollSpeed.xy * _Time.y;
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = float4(normInputs.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half nightT = saturate((half)((_UseGlobalNightBlend > 0.5 && _SolumbraGlobalNightActive > 0.5)
                    ? _SolumbraGlobalNightBlend
                    : _NightBlend));

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb * lerp(_BaseColor.rgb, _NightBaseTint.rgb, nightT);
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), (half)_BumpScale);

                half3 nWS = normalize((half3)IN.normalWS);
                half3 tWS = normalize((half3)IN.tangentWS.xyz);
                half3 bWS = normalize(cross(nWS, tWS) * (half)IN.tangentWS.w);
                half3 N = normalize(tWS * normalTS.x + bWS * normalTS.y + nWS * normalTS.z);

                half4 metGloss = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, IN.uv);
                half metallic = saturate(metGloss.r * (half)_Metallic);
                half smoothness = saturate(metGloss.a * (half)_Smoothness);

                half3 diffColor = albedo * (1.0h - metallic * 0.72h);
                half3 specColor = lerp(half3(0.05h, 0.05h, 0.05h), albedo, metallic);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half3 L = normalize((half3)mainLight.direction + half3(0.0001h, 0.0001h, 0.0001h));
                half lightLum = dot((half3)mainLight.color, half3(0.299h, 0.587h, 0.114h));
                half3 daySun = lightLum > 0.05h ? (half3)mainLight.color : half3(1.02h, 0.96h, 0.86h);
                if (lightLum <= 0.05h) L = normalize(half3(-0.45h, 0.78h, -0.42h));

                half3 directLightCol = lerp(daySun, _NightDirectTint.rgb * (half)_NightDirectScale, nightT);
                half3 V = normalize((half3)(GetCameraPositionWS() - IN.positionWS));
                half3 H = normalize(L + V);

                half NdotL = dot(N, L);
                half wrapped = saturate((NdotL + (half)_DiffuseWrap) / (1.0h + (half)_DiffuseWrap));
                half shadowAtten = lerp(1.0h - (half)_ShadowStrength, 1.0h, (half)mainLight.shadowAttenuation);

                // Diffuse + Stylized Metallic Specular
                half3 directDiffuse = diffColor * directLightCol * wrapped * shadowAtten;
                half specPow = lerp(12.0h, 96.0h, smoothness);
                half specNorm = lerp(0.14h, 0.65h, metallic) * (0.25h + 0.75h * smoothness);
                half3 directSpec = specColor * directLightCol * (pow(saturate(dot(N, H)), specPow) * specNorm * shadowAtten * saturate(NdotL * 2.5h + 0.25h));

                // Dual-phase Ambient (Day SH vs Twilight Night Ambient + subtle Metallic Sky Sheen!)
                half3 dayAmb = max(SampleSH(N), half3(0.32h, 0.31h, 0.34h)) * (half)_DayAmbientScale;
                half3 nightAmb = _NightAmbientColor.rgb * (0.72h + 0.28h * saturate(N.y * 0.5h + 0.5h));
                half3 envAmb = lerp(dayAmb, nightAmb, nightT);
                half3 ambient = (diffColor + specColor * (0.28h + 0.35h * smoothness)) * envAmb;

                half3 color = directDiffuse + directSpec + ambient;

                // URP Additional Lights (e.g. ED-01B isolated warm Point Light!)
                #ifdef _ADDITIONAL_LIGHTS
                uint additionalCount = GetAdditionalLightsCount();
                #ifdef _LIGHT_LAYERS
                uint meshRenderingLayers = GetMeshRenderingLayer();
                #endif
                for (uint li = 0u; li < additionalCount; ++li)
                {
                    Light addLight = GetAdditionalLight(li, IN.positionWS);
                    #ifdef _LIGHT_LAYERS
                    if (IsMatchingLightLayer(addLight.layerMask, meshRenderingLayers))
                    #endif
                    {
                        half3 aL = normalize((half3)addLight.direction + half3(0.0001h, 0.0001h, 0.0001h));
                        half addNdotL = saturate((dot(N, aL) + (half)_DiffuseWrap) / (1.0h + (half)_DiffuseWrap));
                        half3 aH = normalize(aL + V);
                        half addSpec = pow(saturate(dot(N, aH)), specPow) * specNorm * 0.8h;
                        half atten = (half)(addLight.distanceAttenuation * addLight.shadowAttenuation);
                        color += (diffColor * addNdotL + specColor * addSpec) * (half3)addLight.color * atten;
                    }
                }
                #endif

                // Dual-Phase Fresnel Rim Light
                half rim = pow(1.0h - saturate(dot(N, V)), (half)_RimPower);
                half3 rimCol = lerp(_DayRimColor.rgb * (half)_DayRimStrength, _NightRimColor.rgb * (half)_NightRimStrength, nightT);
                color += rimCol * rim * (0.45h + 0.55h * saturate(N.y * 0.5h + 0.5h));

                // Dual-Phase Smooth Emission (with gentle storybook breathing pulse + dormant slumber dim!)
                half dormantT = saturate((half)_DormantBlend);
                half3 emTex = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb;
                half emInt = lerp((half)_DayEmissionIntensity, (half)_NightEmissionIntensity, nightT) * (1.0h - dormantT * 0.84h);
                half pulse = 1.0h + (half)(sin(_Time.y * _EmissionPulseSpeed) * _EmissionPulseAmp * (1.0h - dormantT * 0.75h));
                color += emTex * _EmissionColor.rgb * (emInt * pulse);

                if (dormantT > 0.001h)
                {
                    half luma = dot(color, half3(0.299h, 0.587h, 0.114h));
                    half3 slumberTint = lerp(half3(0.86h, 0.90h, 1.02h), half3(0.92h, 0.90h, 0.96h), nightT);
                    half3 muted = lerp(color, half3(luma, luma, luma) * slumberTint, dormantT * 0.32h);
                    color = lerp(color, muted * 0.74h, dormantT);
                }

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
                posWS = ApplySolumbraWindWS(IN.positionOS.xyz, posWS);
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
                posWS = ApplySolumbraWindWS(IN.positionOS.xyz, posWS);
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
            #pragma vertex DepthNormVert
            #pragma fragment DepthNormFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthNormVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplySolumbraWindWS(IN.positionOS.xyz, posWS);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 DepthNormFrag(Varyings IN) : SV_Target
            {
                return half4(normalize(IN.normalWS), 0.0h);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
