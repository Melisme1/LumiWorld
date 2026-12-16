Shader "LumiWorld/VFX/DivineRevivalLight"
{
    Properties
    {
        _StreakTex ("Silky Light Ray Texture (RGBA)", 2D) = "white" {}
        _ColorGold ("Warm Divine Champagne Gold", Color) = (1.0, 0.94, 0.72, 1)
        _ColorEmerald ("Serene Botanical Emerald Mint", Color) = (0.58, 0.96, 0.76, 1)
        _ColorIvory ("Sunlit Pure Ivory Core", Color) = (1.0, 0.99, 0.94, 1)
        _Intensity ("Luminance Multiplier", Range(0.2, 3.0)) = 1.38
        _Alpha ("Master Alpha", Range(0.0, 1.0)) = 1.0
        _Progress ("Blooming Ripple Progress", Range(0.0, 1.0)) = 0.0
        _Mode ("Mode (0=SunbeamVeil, 1=BloomingGroundRing)", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+18"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "DivineRevivalLightPass"
            Blend SrcAlpha One
            Cull Off
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_StreakTex); SAMPLER(sampler_StreakTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _StreakTex_ST;
                half4 _ColorGold;
                half4 _ColorEmerald;
                half4 _ColorIvory;
                half _Intensity;
                half _Alpha;
                half _Progress;
                half _Mode;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 viewDirWS  : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.uv = IN.uv;
                OUT.normalWS = normInputs.normalWS;
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y;

                if (_Mode < 0.5)
                {
                    // Mode 0: Soft descending divine sunbeam veil (gentle feathered edges, zero harsh laser look)
                    float3 n = normalize(IN.normalWS);
                    float3 v = normalize(IN.viewDirWS);
                    float facing = pow(max(0.0001, saturate(abs(dot(n, v)))), 1.25);

                    float vBottom = smoothstep(0.0, 0.16, IN.uv.y);
                    float vTop = 1.0 - smoothstep(0.45, 1.0, IN.uv.y);
                    float vEnv = vBottom * vTop;

                    // Gentle sunlit vertical curtains drifting slowly downward
                    float rayA = 0.5 + 0.5 * sin(IN.uv.x * 37.699 + t * 0.85 + sin(IN.uv.y * 4.0) * 0.35);
                    float rayB = 0.5 + 0.5 * cos(IN.uv.x * 62.831 - t * 1.15);
                    half silk = SAMPLE_TEXTURE2D(_StreakTex, sampler_StreakTex, float2(IN.uv.y * 0.95 + t * 0.25, IN.uv.x * 2.0)).a;
                    float curtain = saturate(0.28 + 0.44 * rayA * rayB + 0.45 * silk);

                    half3 col = lerp(_ColorEmerald.rgb, _ColorGold.rgb, saturate(IN.uv.y * 0.72 + 0.25));
                    col = lerp(col, _ColorIvory.rgb, saturate(facing * 0.55 + silk * 0.45));

                    half alpha = saturate(vEnv * facing * curtain * _Alpha * 0.58);
                    return half4(col * _Intensity, alpha);
                }
                else
                {
                    // Mode 1: Expanding serene golden-emerald botanical revival halo on the hex surface
                    float2 p = IN.uv * 2.0 - 1.0;
                    float dist = length(p);
                    float angle = atan2(p.y, p.x + 1e-5);
                    float outerClip = 1.0 - smoothstep(0.84, 1.0, dist);

                    float ringPos = lerp(0.14, 0.86, _Progress);
                    float ring = 1.0 - smoothstep(0.0, 0.17, abs(dist - ringPos));
                    float petalShimmer = 0.72 + 0.28 * sin(angle * 6.0 + t * 2.4) * cos(dist * 10.0 - t * 2.8);
                    float warmCenter = exp(-dist * dist * 5.2) * (1.0 - _Progress * 0.65);

                    half3 col = lerp(_ColorEmerald.rgb, _ColorGold.rgb, saturate(ring * 0.65 + warmCenter * 0.85));
                    col = lerp(col, _ColorIvory.rgb, saturate(ring * 0.45 + warmCenter * 0.65));

                    half alpha = saturate((ring * 0.92 * petalShimmer + warmCenter * 0.58) * outerClip * _Alpha);
                    return half4(col * _Intensity, alpha);
                }
            }
            ENDHLSL
        }
    }

    Fallback "Universal Render Pipeline/Unlit"
}
