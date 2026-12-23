Shader "LumiWorld/Environment/IridescentOilPool"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo (Base Color)", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _OilMask ("Oil Surface Mask (1=Oil Pool)", 2D) = "white" {}
        _EmissionMap ("Iridescent Glow Map", 2D) = "black" {}

        [Header(Viscous Oil and Rainbow Iridescence)]
        _IridescenceScale ("Rainbow Band Frequency", Range(1.0, 12.0)) = 4.2
        _IridescenceStrength ("Iridescence Intensity", Range(0.0, 2.5)) = 1.25
        _FlowSpeed ("Oil Swirl Speed", Range(0.0, 1.5)) = 0.18
        _RippleStrength ("Surface Ripple Strength", Range(0.0, 0.25)) = 0.06
        _SpecSharpness ("Mirror Gloss Sharpness", Range(32.0, 512.0)) = 220.0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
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
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 tangentWS  : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);     SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);     SAMPLER(sampler_BumpMap);
            TEXTURE2D(_OilMask);     SAMPLER(sampler_OilMask);
            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _IridescenceScale;
                float _IridescenceStrength;
                float _FlowSpeed;
                float _RippleStrength;
                float _SpecSharpness;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs norm = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = norm.normalWS;
                OUT.tangentWS = float4(norm.tangentWS, IN.tangentOS.w);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb;
                half oilMask = SAMPLE_TEXTURE2D(_OilMask, sampler_OilMask, IN.uv).r;
                half3 emi = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb;

                float3 nTS = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv));
                float t = _Time.y * _FlowSpeed;
                float2 ripple = float2(
                    sin(IN.positionWS.x * 9.0 + t * 4.0 + IN.positionWS.z * 5.0),
                    cos(IN.positionWS.z * 9.0 - t * 3.5 + IN.positionWS.x * 4.0)
                ) * (_RippleStrength * oilMask);
                nTS.xy += ripple;
                nTS = normalize(nTS);

                float3 bitangentWS = cross(IN.normalWS, IN.tangentWS.xyz) * IN.tangentWS.w;
                float3 normalWS = normalize(nTS.x * IN.tangentWS.xyz + nTS.y * bitangentWS + nTS.z * normalize(IN.normalWS));
                float3 viewDir = normalize(GetWorldSpaceViewDir(IN.positionWS));

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                float ndl = saturate(dot(normalWS, mainLight.direction));
                float ndv = saturate(dot(normalWS, viewDir));

                // Thin-film oil interference spectrum
                float phase = (1.0 - ndv) * _IridescenceScale + sin(IN.positionWS.x * 4.0 + IN.positionWS.z * 4.0 + t * 2.0) * 0.35;
                half3 rainbow = 0.5 + 0.5 * cos(6.28318 * (phase + float3(0.0, 0.33, 0.67)));
                half3 oilSheen = rainbow * (pow(1.0 - ndv, 1.8) * _IridescenceStrength * oilMask);

                float3 halfVec = normalize(mainLight.direction + viewDir);
                float spec = pow(saturate(dot(normalWS, halfVec)), _SpecSharpness) * mainLight.shadowAttenuation * oilMask;

                half3 ambient = SampleSH(normalWS);
                half3 col = albedo * (ambient + mainLight.color * (ndl * 0.8 + 0.25)) + oilSheen + mainLight.color * spec * 1.4 + emi;
                return half4(MixFog(col, IN.fogFactor), 1.0);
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct A { float4 p : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 c : SV_POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V ShadowVert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i,o); o.c = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(i.p.xyz), TransformObjectToWorldNormal(i.n), _LightDirection)); return o; }
            half4 ShadowFrag(V i) : SV_Target { return 0; }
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
            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 c : SV_POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V DepthVert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i,o); o.c = TransformObjectToHClip(i.p.xyz); return o; }
            half DepthFrag(V i) : SV_Target { return i.c.z; }
            ENDHLSL
        }
    }
}
