Shader "LumiWorld/Environment/VolcanicMagmaFlow"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo (Base Color)", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _LavaMask ("Lava Flow Mask (1=Magma, 0=Rock)", 2D) = "white" {}
        _EmissionMap ("Base Emission Map", 2D) = "black" {}

        [Header(HDR Molten Magma Glow)]
        [HDR] _MagmaHotColor ("Molten Vein Glow (HDR)", Color) = (3.4, 1.15, 0.12, 1)
        [HDR] _MagmaCoreColor ("White-Gold Hot Core (HDR)", Color) = (5.2, 3.3, 0.65, 1)
        _EmissionStrength ("Lava Brightness Multiplier", Range(0.5, 6.0)) = 2.6

        [Header(Animated Magma Convection and Pulse)]
        _FlowSpeed ("Magma Stream Speed", Range(0.0, 2.0)) = 0.28
        _PulseSpeed ("Thermal Heartbeat Speed", Range(0.0, 4.0)) = 1.15
        _PulseAmount ("Thermal Pulse Range", Range(0.0, 0.6)) = 0.24
        _VeinsScale ("Heat Convection Scale", Range(1.0, 16.0)) = 5.5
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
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
            TEXTURE2D(_LavaMask);    SAMPLER(sampler_LavaMask);
            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _MagmaHotColor;
                half4 _MagmaCoreColor;
                float _EmissionStrength;
                float _FlowSpeed;
                float _PulseSpeed;
                float _PulseAmount;
                float _VeinsScale;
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
                half lavaMask = SAMPLE_TEXTURE2D(_LavaMask, sampler_LavaMask, IN.uv).r;
                half3 emiTex = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb;

                float3 nTS = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv));
                float3 bitangentWS = cross(IN.normalWS, IN.tangentWS.xyz) * IN.tangentWS.w;
                float3 normalWS = normalize(nTS.x * IN.tangentWS.xyz + nTS.y * bitangentWS + nTS.z * normalize(IN.normalWS));

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                float ndl = saturate(dot(normalWS, mainLight.direction));
                half3 litRock = albedo * (SampleSH(normalWS) + mainLight.color * (ndl * mainLight.shadowAttenuation * 0.8 + 0.22));

                // Convection magma wave & golden core shimmer (masked strictly by _LavaMask)
                float t = _Time.y;
                float flow = sin(IN.positionWS.y * _VeinsScale + t * _FlowSpeed * 4.0 + sin(IN.positionWS.x * 3.5 + IN.positionWS.z * 3.5));
                float wave2 = cos(IN.positionWS.x * (_VeinsScale * 0.8) - t * _FlowSpeed * 2.5 + IN.positionWS.z * 4.2);
                float heatBand = saturate(0.5 + 0.3 * flow + 0.2 * wave2);
                float pulse = 1.0 + sin(t * _PulseSpeed + IN.positionWS.y * 2.0) * _PulseAmount;

                // Brighter where texture itself is already sunlit-yellow/orange
                float lum = dot(albedo, float3(0.35, 0.5, 0.15));
                half3 magmaGlow = lerp(_MagmaHotColor.rgb, _MagmaCoreColor.rgb, saturate(heatBand * 0.55 + lum * 0.75)) * (lavaMask * _EmissionStrength * pulse);

                half3 col = lerp(litRock, litRock * 0.35 + magmaGlow, lavaMask) + emiTex * (0.65 * lavaMask);
                return half4(MixFog(col, IN.fogFactor), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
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
            ZWrite On ColorMask R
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
