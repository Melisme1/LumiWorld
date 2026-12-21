Shader "LumiWorld/VFX/Frostveil"
{
    Properties
    {
        _Layer ("Layer", Float) = 0
        _Opacity ("Opacity", Float) = 1
        _Wave ("Origin XZ, radius, progress", Vector) = (0,0,0,0)
        [NoScaleOffset] _Trace ("Sun shaft", 2D) = "black" {}
        [NoScaleOffset] _Flare ("Sun flare", 2D) = "black" {}
        [NoScaleOffset] _Spark ("Hot fissures", 2D) = "black" {}
        [NoScaleOffset] _Cloud ("Steam", 2D) = "black" {}
        [NoScaleOffset] _Plume ("Steam ring", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+18" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Wave;
                float _Layer;
                float _Opacity;
            CBUFFER_END

            TEXTURE2D(_Trace); SAMPLER(sampler_Trace);
            TEXTURE2D(_Flare); SAMPLER(sampler_Flare);
            TEXTURE2D(_Spark); SAMPLER(sampler_Spark);
            TEXTURE2D(_Cloud); SAMPLER(sampler_Cloud);
            TEXTURE2D(_Plume); SAMPLER(sampler_Plume);

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 worldXZ : TEXCOORD1;
                half4 color : COLOR;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(input.positionOS);
                if (_Layer == 9)
                {
                    // Face the moving contact flash towards the gameplay camera.
                    float3 center = TransformObjectToWorld(float3(0,0,0));
                    float extent = length(world - center) * .707107;
                    center += GetWorldSpaceNormalizeViewDir(center) * .42;
                    world = center + mul((float3x3)UNITY_MATRIX_I_V, float3(input.positionOS.xz * extent, 0));
                }
                if (_Layer == 10) world += GetWorldSpaceNormalizeViewDir(world) * .002;
                o.positionCS = TransformWorldToHClip(world);
                o.worldXZ = world.xz;
                o.uv = input.uv * 2 - 1;
                o.color = input.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = abs(i.uv);
                half alpha = _Opacity;
                half3 tint;
                float2 uv = i.uv * .5 + .5;
                if (_Layer == 8)
                {
                    // LineRenderer U runs from the descending tip back up the shaft.
                    float x = i.uv.y;
                    float phase = _Wave.w * 17 + uv.x * 14;
                    float2 ray = float2(.5 + .125 * x, .625 + uv.x * .16);
                    float core = SAMPLE_TEXTURE2D(_Trace, sampler_Trace, ray).a;
                    float strand = SAMPLE_TEXTURE2D(_Trace, sampler_Trace,
                        float2(.5 + .28 * (x - .38 * sin(phase)), ray.y)).a;
                    float glow = exp(-5.3 * x * x);
                    tint = lerp(half3(1.3,.093,.003), half3(1.65,.94,.26), saturate(core + strand * .57));
                    alpha *= (.83 * glow + core + strand * .62) * smoothstep(0,.025,uv.x)
                           * (1 - smoothstep(.74,1,uv.x));
                }
                else if (_Layer == 9)
                {
                    float flash = SAMPLE_TEXTURE2D(_Flare, sampler_Flare, uv).a;
                    float glow = exp(-13 * dot(p,p));
                    tint = lerp(half3(1.4,.19,.004), half3(2,1.36,.56), saturate(flash * 2));
                    alpha *= flash * 2 + .67 * glow;
                }
                else if (_Layer == 10)
                {
                    float2 offset = (i.worldXZ - _Wave.xy) / _Wave.z;
                    float heat = SAMPLE_TEXTURE2D(_Spark, sampler_Spark, .5 + offset * .53).a;
                    tint = lerp(half3(1,.14,.005), half3(1.7,1,.32), heat);
                    alpha *= saturate(.32 + 2 * heat) * (1 - smoothstep(.2,.95,length(offset) - _Wave.w * .4));
                }
                else if (_Layer == 11)
                {
                    float plume = SAMPLE_TEXTURE2D(_Plume, sampler_Plume, uv).a;
                    tint = lerp(half3(1,.24,.036), half3(1,.89,.71), smoothstep(0,.74,_Wave.w));
                    alpha *= 1.3 * plume;
                }
                else if (_Layer == 12)
                {
                    float density = SAMPLE_TEXTURE2D(_Cloud, sampler_Cloud, uv).a;
                    tint = i.color.rgb * (.69 + .42 * density);
                    alpha *= density * i.color.a;
                }
                // Shared billboard shapes: mist, cut ice, snow sparks and hearth embers.
                else if (_Layer >= 4)
                {
                    float r2 = dot(p, p);
                    tint = i.color.rgb;
                    alpha *= i.color.a;
                    if (_Layer < 5)
                        alpha *= pow(saturate(1 - r2), 3);
                    else if (_Layer < 6)
                    {
                        float facet = p.x * 1.85 + p.y;
                        alpha *= 1 - smoothstep(.83, 1, facet);
                        tint *= i.uv.x > .13 * i.uv.y ? half3(.42,.75,.94) : half3(.97,1,1);
                    }
                    else if (_Layer < 7)
                    {
                        float star = p.x + p.y + p.x * p.y * 9;
                        alpha *= saturate(1 - smoothstep(.24, .98, star) + .22 * exp(-5 * r2));
                    }
                    else
                    {
                        float spark = exp(-18 * r2);
                        tint = lerp(tint, half3(1,.84,.42), spark);
                        alpha *= saturate(.65 * exp(-4 * r2) + spark);
                    }
                }
                else
                {
                    // Point-up hex. Feather inward so adjacent tiles never double the rim.
                    float h = max(p.x * 1.15470054, p.y + p.x * .57735027);
                    float edge = 1 - smoothstep(.92, .995, h);
                    float2 xz = i.worldXZ;
                    float drift = sin(xz.x * 7.6 + xz.y * 4.3 + _Time.y * 1.4);
                    float wisps = sin(xz.y * 12 - xz.x * 3.5 + drift * 1.6 - _Time.y);
                    if (_Layer < 2)
                    {
                        float d = h - .881 + .022 * drift + .017 * wisps;
                        float veil = exp(-52 * d * d);
                        float thread = exp(-1100 * d * d);
                        float shimmer = .72 + .18 * drift + .10 * wisps;
                        if (_Layer < 1)
                        {
                            // A blue underpainting keeps the cyan ice visible on both snow and slate.
                            float underlay = exp(-170 * (d + .064) * (d + .064));
                            float frost = exp(-660 * d * d);
                            float glint = pow(saturate(.5 + .5 * wisps), 4);
                            tint = lerp(half3(.009,.088,.38), half3(.47,.94,1), frost);
                            alpha *= edge * (.84 + .16 * drift)
                                   * saturate(.59 * underlay + .25 * veil + frost * (.6 + .22 * glint));
                        }
                        else
                        {
                            tint = lerp(half3(1,.30,.031), half3(1,.73,.22), thread);
                            alpha *= edge * shimmer * (.49 * veil + .48 * thread);
                        }
                    }
                    else
                    {
                        // Evaluate the same front on each warmed terrace, including distant biome tiles.
                        float progress = _Wave.w;
                        float d = length(xz - _Wave.xy) - _Wave.z * progress;
                        float crest = exp(-185 * d * d);
                        float glow = exp(-12 * d * d);
                        tint = _Layer < 3 ? lerp(half3(.08,.48,.73), half3(.62,.95,1), crest)
                                          : lerp(half3(1,.24,.023), half3(1,.76,.31), crest);
                        alpha *= edge * (.43 * glow + .48 * crest)
                               * smoothstep(0, .09, progress) * (1 - smoothstep(.83, 1, progress));
                    }
                }
                return half4(tint, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
