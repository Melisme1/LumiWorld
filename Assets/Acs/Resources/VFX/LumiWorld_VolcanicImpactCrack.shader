Shader "LumiWorld/VFX/VolcanicImpactCrack"
{
    Properties
    {
        _ScorchColor ("Scorched Basalt Halo", Color) = (0.14, 0.08, 0.13, 0.72)
        _MagmaEdgeColor ("Deep Molten Orange", Color) = (1.0, 0.34, 0.05, 1)
        _MagmaCoreColor ("White-Gold Impact Core", Color) = (1.0, 0.92, 0.54, 1)
        _Intensity ("Lava Glow Multiplier", Range(0.3, 3.0)) = 1.65
        _Alpha ("Master Alpha", Range(0.0, 1.0)) = 1.0
        _PulseSpeed ("Magma Pulse Speed", Range(0.2, 6.0)) = 2.6
        _Flash ("Impact Flash Boost", Range(0.0, 2.0)) = 0.0
        _Seed ("Crack Variation Seed", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+5"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VolcanicImpactCrackPass"
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ScorchColor;
                half4 _MagmaEdgeColor;
                half4 _MagmaCoreColor;
                half _Intensity;
                half _Alpha;
                float _PulseSpeed;
                half _Flash;
                float _Seed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            float2 Hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            // Voronoi border distance for jagged volcanic fissure cracks
            float VoronoiEdge(float2 x)
            {
                float2 n = floor(x);
                float2 f = frac(x);
                float2 mg = 0.0;
                float2 mr = 0.0;
                float md = 8.0;

                for (int j = -1; j <= 1; j++)
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2((float)i, (float)j);
                        float2 o = Hash22(n + g);
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        if (d < md)
                        {
                            md = d;
                            mr = r;
                            mg = g;
                        }
                    }
                }

                md = 8.0;
                for (int j = -1; j <= 1; j++)
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = mg + float2((float)i, (float)j);
                        float2 o = Hash22(n + g);
                        float2 r = g + o - f;
                        if (dot(mr - r, mr - r) > 0.0001)
                        {
                            md = min(md, dot(0.5 * (mr + r), normalize(r - mr)));
                        }
                    }
                }
                return md;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.uv * 2.0 - 1.0;
                float dist = length(p);
                float angle = atan2(p.y, p.x + 1e-5) + _Seed * 1.37;

                float outerClip = 1.0 - smoothstep(0.68, 0.98, dist);
                if (outerClip <= 0.001) return half4(0, 0, 0, 0);

                // Radial spoke fissures + Voronoi secondary fractures
                float spokeWave = abs(sin(angle * 3.5 + sin(dist * 9.0 + _Seed * 4.0) * 0.35));
                float radialCrack = 1.0 - smoothstep(0.02, 0.14 * (1.15 - dist * 0.65), spokeWave);
                float vorEdge = VoronoiEdge(p * 3.4 + _Seed * 2.3);
                float vorCrack = 1.0 - smoothstep(0.015, 0.095, vorEdge);

                float crackField = saturate(max(radialCrack * 0.92, vorCrack * 0.78)) * (1.0 - smoothstep(0.42, 0.92, dist));
                float hotCenter = exp(-dist * dist * 10.5);
                float scorchRing = (1.0 - smoothstep(0.28, 0.95, dist)) * (0.45 + 0.55 * (1.0 - smoothstep(0.05, 0.25, vorEdge)));

                float pulse = 0.84 + 0.16 * sin(_Time.y * _PulseSpeed + dist * 6.0 - _Seed * 2.0);
                float heat = saturate(crackField * 1.15 + hotCenter * 1.25 + _Flash * exp(-dist * dist * 4.5));

                half3 lavaCol = lerp(_MagmaEdgeColor.rgb, _MagmaCoreColor.rgb, saturate(hotCenter * 0.85 + pow(max(0.0001, heat), 2.2) * 0.75));
                half3 finalRgb = lerp(_ScorchColor.rgb, lavaCol * _Intensity * pulse, saturate(heat * 1.3));
                finalRgb += _MagmaCoreColor.rgb * _Flash * exp(-dist * dist * 5.0);

                half alpha = saturate((scorchRing * _ScorchColor.a + heat * 0.95) * outerClip * _Alpha);
                return half4(finalRgb, alpha);
            }
            ENDHLSL
        }
    }

    Fallback "Universal Render Pipeline/Unlit"
}
