Shader "LumiWorld/VFX/DivineRevivalLight"
{
    Properties
    {
        _ColorGold ("Sunlight", Color) = (1,0.957,0.769,1)
        _ColorEmerald ("Life", Color) = (0.486,0.91,0.71,1)
        _ColorIvory ("Glint Core", Color) = (1,0.99,0.92,1)
        _Intensity ("Luminance", Range(0.2, 3)) = 1.12
        _Alpha ("Opacity", Range(0, 1)) = 1
        _Progress ("Spread", Range(0, 1)) = 0
        _Flash ("Initial Bloom", Range(0, 1)) = 0
        _Mode ("0 Ground, 1 Fireflies, 2 Stars, 3 Bloom", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+18" }
        Pass
        {
            Name "DivineRevivalLightPass"
            Blend One OneMinusSrcAlpha, Zero One
            Cull Off
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ColorGold;
                half4 _ColorEmerald;
                half4 _ColorIvory;
                half _Intensity;
                half _Alpha;
                half _Progress;
                half _Flash;
                half _Mode;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 p = abs(input.uv * 2.0 - 1.0);
                float d2 = dot(p, p);
                half3 tint = _ColorGold.rgb;
                float light;
                if (_Mode < 0.5)
                {
                    // Point-up hex in circumradius units. The filled light fades at all six edges.
                    float hex = max(p.x * 1.15470054, p.y + p.x * 0.57735027);
                    float reach = lerp(0.33, 1.16, _Progress);
                    float spread = 1.0 - smoothstep(reach * 0.44, reach, hex);
                    float core = exp(-d2 * 5.0);
                    float rim = 1.0 - smoothstep(0.79, 1.0, hex);
                    tint = lerp(tint, _ColorEmerald.rgb, saturate(_Progress * (0.39 + hex)));
                    light = rim * spread * (0.39 + core * (0.12 + 0.18 * _Flash));
                }
                else
                {
                    float softEdge = 1.0 - smoothstep(0.55, 1.0, d2);
                    if (_Mode < 1.5)
                    {
                        float core = exp(-d2 * 19.0);
                        tint = lerp(_ColorEmerald.rgb, tint, step(0.5, input.color.r));
                        tint = lerp(tint, _ColorIvory.rgb, 0.37 * core);
                        light = 0.85 * core + 0.47 * exp(-d2 * 4.4);
                    }
                    else if (_Mode < 2.5)
                    {
                        // Four tapered points with a narrow bright centre and diffuse wings.
                        float arm = max(p.x, p.y * 0.78);
                        float width = lerp(0.102, 0.012, smoothstep(0.0, 0.83, arm));
                        float across = min(p.x, p.y) / max(width, fwidth(min(p.x, p.y)) * 0.55);
                        float star = exp(-across * across) * (1.0 - smoothstep(0.0, 0.80, arm));
                        tint = lerp(tint, _ColorIvory.rgb, star);
                        light = star + 0.34 * exp(-d2 * 9.0);
                    }
                    else
                    {
                        light = 0.23 * exp(-d2 * 4.2);
                    }
                    light *= softEdge * input.color.a;
                }
                light *= _Alpha;
                return half4(tint * (light * _Intensity), saturate(light * (_Mode < 1.5 ? 0.90 : 0.56)));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
