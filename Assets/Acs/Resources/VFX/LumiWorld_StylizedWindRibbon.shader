Shader "LumiWorld/VFX/StylizedWindRibbon"
{
    Properties
    {
        _StreakTex ("Painted Wind/Sand Streak (RGBA)", 2D) = "white" {}
        _ColorCore ("Core Silk Color", Color) = (1.0, 0.97, 0.86, 1)
        _ColorMid ("Mid Ribbon Color", Color) = (0.96, 0.74, 0.32, 1)
        _ColorEdge ("Outer Edge Tint", Color) = (0.84, 0.50, 0.17, 1)
        _Intensity ("Brightness Multiplier", Range(0.2, 3.0)) = 1.35
        _Alpha ("Master Alpha", Range(0.0, 1.0)) = 0.90
        _ScrollSpeed ("Flow Speed", Float) = 1.65
        _StreakScale ("UV Repeat Count", Range(0.5, 6.0)) = 1.6
        _WaveAmp ("Vertex Billow Amplitude", Range(0.0, 0.25)) = 0.055
        _WaveFreq ("Vertex Billow Frequency", Range(0.5, 12.0)) = 3.8
        _HeadSoftness ("Leading Edge Feather", Range(0.02, 0.45)) = 0.14
        _TailSoftness ("Trailing Edge Feather", Range(0.05, 0.65)) = 0.24
        _SparkleStrength ("Sunlit Sand Sparkles", Range(0.0, 1.5)) = 0.65
        _PhaseOffset ("Phase Offset", Float) = 0.0
        [HideInInspector] _StormLayer ("0 Sweep, 1 Mist, 2 Curl, 3 Silk", Float) = 0
        _SandHoney ("Storm Honey", Color) = (0.91,0.659,0.286,1)
        _SandLight ("Storm Sunlight", Color) = (0.976,0.851,0.549,1)
        _SandSilk ("Storm Silk", Color) = (1,0.949,0.776,1)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+10"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "StylizedWindRibbonPass"
            Blend SrcAlpha OneMinusSrcAlpha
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
                half4 _ColorCore;
                half4 _ColorMid;
                half4 _ColorEdge;
                half _Intensity;
                half _Alpha;
                float _ScrollSpeed;
                float _StreakScale;
                float _WaveAmp;
                float _WaveFreq;
                float _HeadSoftness;
                float _TailSoftness;
                half _SparkleStrength;
                float _PhaseOffset;
                float _StormLayer;
                half4 _SandHoney;
                half4 _SandLight;
                half4 _SandSilk;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float t = _Time.y * _ScrollSpeed + _PhaseOffset;
                float env = sin(saturate(IN.uv.x) * 3.14159265);
                float waveA = sin(IN.uv.x * _WaveFreq * 3.14159 - t * 2.5);
                float waveB = cos(IN.uv.x * _WaveFreq * 1.8 + IN.uv.y * 2.4 - t * 1.9);
                float3 displacedOS = IN.positionOS.xyz;
                if (_StormLayer > 0.5)
                {
                    float gust = sin(_Time.y * 1.65 - IN.uv.x * 5.2 + _PhaseOffset);
                    float low = 1.0 - step(1.5, _StormLayer);
                    float lift = _WaveAmp * env * lerp(1.0, 0.22, low);
                    displacedOS += IN.normalOS * lift * (waveA * 0.65 + waveB * 0.22);
                    displacedOS.xz += float2(-0.66, 0.75) * env * (0.115 * gust + 0.04 * waveA);
                    displacedOS.y += lift * 0.48 * gust;
                }
                else
                {
                    displacedOS += IN.normalOS * (_WaveAmp * env * (0.65 * waveA + 0.35 * waveB));
                    displacedOS.y += _WaveAmp * 0.50 * env * waveB;
                }

                VertexPositionInputs posInputs = GetVertexPositionInputs(displacedOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float u = IN.uv.x;
                float v = IN.uv.y;
                float t = _Time.y * _ScrollSpeed + _PhaseOffset;

                float tailMask = smoothstep(0.0, max(0.01, _TailSoftness), u);
                float headMask = 1.0 - smoothstep(1.0 - max(0.01, _HeadSoftness), 1.0, u);
                float lengthFade = tailMask * headMask;

                float distCenter = abs(v * 2.0 - 1.0);
                float crossSoft = pow(max(0.0001, saturate(1.0 - distCenter)), 1.25);

                // Dual overlapping scrolling layers of hand-painted silky wind-sand brushstrokes
                float vWarpA = saturate(v + sin(u * 9.0 - t * 2.6) * 0.055);
                float vWarpB = saturate(1.0 - v + cos(u * 7.5 - t * 2.1) * 0.055);
                if (_StormLayer > 0.5)
                {
                    // Painted alpha lives in the middle ~40% of the source texture.
                    vWarpA = 0.50 + (vWarpA - 0.50) * 0.58;
                    vWarpB = 0.50 + (vWarpB - 0.50) * 0.64;
                }
                float2 uvA = float2(u * _StreakScale - t * 0.65, vWarpA);
                float2 uvB = float2(u * (_StreakScale * 1.38) - t * 0.98 + 0.37, vWarpB);

                half texA = SAMPLE_TEXTURE2D(_StreakTex, sampler_StreakTex, uvA).a;
                half texB = SAMPLE_TEXTURE2D(_StreakTex, sampler_StreakTex, uvB).a;

                float silkLayer = saturate(texA * 0.92 + texB * 0.58);
                float hotFilament = smoothstep(0.45, 0.95, texA * 0.78 + texB * 0.52);

                // Sunlit sparkle glints riding along the silk filaments
                float2 sparkCell = float2(u * 24.0 - t * 3.8, v * 7.0);
                float2 cellId = floor(sparkCell);
                float2 cellF = frac(sparkCell) - 0.5;
                float rnd = Hash21(cellId + 17.3);
                float twinkle = 0.5 + 0.5 * sin(_Time.y * 10.0 + rnd * 40.0);
                float sparkle = step(0.76, rnd) * smoothstep(0.28, 0.04, length(cellF)) * twinkle * _SparkleStrength * smoothstep(0.10, 0.55, silkLayer);

                // Wind Sweep shares this shader. Only the cluster opts into the softer brush.
                if (_StormLayer > 0.5)
                {
                    float feather = 1.0 - smoothstep(0.0, 1.0, distCenter);
                    float brush = saturate(texA * 0.67 + texB * 0.33);
                    float gust = 0.86 + 0.14 * sin(11.0 * u - 2.7 * t);
                    float mist = 1.0 - step(1.5, _StormLayer);
                    float silk = step(2.5, _StormLayer);
                    float thickness = lerp(0.24 + 0.71 * brush, 0.54 + 0.29 * brush, mist);
                    thickness = lerp(thickness, 0.56 + 0.38 * brush, silk);
                    float sheen = smoothstep(0.27, 0.93, brush) * (1.0 - mist);
                    half3 sand = lerp(_SandHoney.rgb, _SandLight.rgb, 0.12 + 0.57 * brush);
                    sand = lerp(sand, _SandSilk.rgb, saturate(silk + 0.32 * sheen + sparkle));
                    float opacity = lengthFade * feather * gust * _Alpha * IN.color.a;
                    return half4(sand * (0.96 * _Intensity), saturate(opacity * (thickness + sparkle * 0.45)));
                }

                half3 col = lerp(_ColorEdge.rgb, _ColorMid.rgb, saturate(crossSoft * 0.65 + silkLayer * 0.55));
                col = lerp(col, _ColorCore.rgb, saturate(hotFilament * 0.85 + sparkle));
                col *= IN.color.rgb * _Intensity;
                col += _ColorCore.rgb * sparkle * 0.95;

                // Soft gossamer dust skirt + crisp painted wind streaks
                float veilAlpha = crossSoft * 0.16 + silkLayer * 0.92 + sparkle * 0.55;
                half alpha = saturate(lengthFade * veilAlpha * _Alpha * IN.color.a);

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }

    Fallback "Universal Render Pipeline/Unlit"
}
