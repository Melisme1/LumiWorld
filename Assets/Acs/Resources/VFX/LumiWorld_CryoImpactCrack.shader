Shader "LumiWorld/VFX/CryoImpactCrack"
{
    Properties
    {
        _IceBase ("Indigo Ice", Color) = (.08235, .16078, .25098, .83)
        _FrostEdgeColor ("Cryo Vein", Color) = (.29804, .9098, 1, 1)
        _FrostCoreColor ("Ice Core", Color) = (.9412, 1, 1, 1)
        _Intensity ("Frost Glow Multiplier", Range(0.3, 3.0)) = 1.06
        _Alpha ("Master Alpha", Range(0.0, 1.0)) = 1.0
        _PulseSpeed ("Frost Pulse Speed", Range(0.2, 6.0)) = 2.6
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
            Name "CryoImpactCrackPass"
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
                half4 _IceBase;
                half4 _FrostEdgeColor;
                half4 _FrostCoreColor;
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

            // Voronoi border distance for jagged frost fissure cracks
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
                float spokeWave = abs(sin(angle * 3.5 + sin(dist * 9.0 + _Seed * 4.0) * 0.35
                    + sin(angle * 5 + _Seed) * .55 + .096 * sin(dist * 41 + angle * 7)));
                float radialCrack = 1.0 - smoothstep(0.02, 0.14 * (1.15 - dist * 0.65), spokeWave);
                float vorEdge = VoronoiEdge(p * 3.4 + _Seed * 2.3);
                float vorCrack = 1.0 - smoothstep(0.015, 0.095, vorEdge);

                float branch = vorCrack * (.41 + .38 * (1 - spokeWave));
                float crackField = max(radialCrack, branch) * (1 - smoothstep(.34,.97,dist));
                float center = exp(-dist * dist * 39);
                float halo = (1 - smoothstep(.24,.97,dist)) * (.51 + .49 * (1 - smoothstep(.04,.28,vorEdge)));
                float pulse = .87 + .13 * sin(_Time.y * _PulseSpeed + dist * 6 - _Seed * 2);
                float front = 1 - smoothstep(.04,.19,abs(dist - (1 - _Flash) * 1.17));
                float vein = saturate(crackField * (1.09 + _Flash) + center + front * _Flash * .31);
                half3 ice = lerp(_FrostEdgeColor.rgb, _FrostCoreColor.rgb, saturate(center + vein * vein * .36 + _Flash * .29));
                half3 rgb = lerp(_IceBase.rgb, ice * _Intensity * pulse, vein);
                rgb += _FrostEdgeColor.rgb * _Flash * exp(-dist * dist * 6) * .49;
                return half4(rgb, saturate((halo * _IceBase.a + vein) * outerClip * _Alpha));
            }
            ENDHLSL
        }
    }
}
