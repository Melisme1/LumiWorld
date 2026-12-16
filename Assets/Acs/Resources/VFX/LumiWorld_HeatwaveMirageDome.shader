Shader "LumiWorld/VFX/HeatwaveMirageDome"
{
    Properties
    {
        _WispTex ("Painted Heat Wisp Streak (RGBA)", 2D) = "white" {}
        _ColorRim ("Warm Amber Rim Color", Color) = (1.0, 0.56, 0.18, 1)
        _ColorHighlight ("Sunlit Cream Specular", Color) = (1.0, 0.96, 0.84, 1)
        _ColorMirage ("Subtle Mirage Peach Tint", Color) = (1.0, 0.74, 0.58, 1)
        _ColorGroundRing ("Ground Contact Ring Color", Color) = (1.0, 0.78, 0.34, 1)
        _Intensity ("Brightness Multiplier", Range(0.2, 3.0)) = 1.42
        _Alpha ("Master Alpha", Range(0.0, 1.0)) = 1.0
        _FresnelPower ("Rim Crispness (Fresnel Power)", Range(1.2, 6.0)) = 2.75
        _CenterClearAlpha ("Interior Veil Alpha", Range(0.0, 0.20)) = 0.028
        _GroundBandHeight ("Ground Glow Ring Height", Range(0.02, 0.35)) = 0.16
        _RippleSpeed ("Rising Heat Ripple Speed", Float) = 1.45
        _Iridescence ("Subtle Grazing Mirage Sheen", Range(0.0, 0.6)) = 0.24
        _Mode ("Mode (0=MirageDome, 1=RisingWisp, 2=GroundGlowRing)", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+15"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "HeatwaveMirageDomePass"
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_WispTex); SAMPLER(sampler_WispTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _WispTex_ST;
                half4 _ColorRim;
                half4 _ColorHighlight;
                half4 _ColorMirage;
                half4 _ColorGroundRing;
                half _Intensity;
                half _Alpha;
                half _FresnelPower;
                half _CenterClearAlpha;
                half _GroundBandHeight;
                float _RippleSpeed;
                half _Iridescence;
                half _Mode;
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
                float3 normalWS   : TEXCOORD1;
                float3 viewDirWS  : TEXCOORD2;
                float3 positionOS : TEXCOORD3;
                half4  color      : COLOR;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 19.19);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float t = _Time.y * _RippleSpeed;
                float3 posOS = IN.positionOS.xyz;

                if (_Mode < 0.5)
                {
                    float breathe = sin(IN.uv.y * 9.0 - t * 2.1 + IN.uv.x * 6.28318 * 2.0) * 0.012;
                    float basePin = smoothstep(0.0, 0.18, IN.uv.y);
                    posOS += IN.normalOS * (breathe * basePin);
                }
                else if (_Mode < 1.5)
                {
                    float sway = sin(IN.uv.y * 6.2 - t * 2.8 + IN.color.r * 6.28318) * 0.12 * smoothstep(0.0, 0.22, IN.uv.y);
                    posOS.x += sway;
                    posOS.z += cos(IN.uv.y * 4.6 - t * 2.2 + IN.color.r * 6.28318) * 0.06 * smoothstep(0.0, 0.22, IN.uv.y);
                }

                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.uv = IN.uv;
                OUT.normalWS = normInputs.normalWS;
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                OUT.positionOS = posOS;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _RippleSpeed;

                if (_Mode > 1.5)
                {
                    // Mode 2: Luminous Ground-Contact Thermal Halo Ring sitting flat on the hex tiles
                    float distBand = abs(IN.uv.y * 2.0 - 1.0);
                    float softBand = pow(max(0.0001, saturate(1.0 - distBand)), 1.65);
                    float brightCore = exp(-distBand * distBand * 12.0);
                    float shimmer = SAMPLE_TEXTURE2D(_WispTex, sampler_WispTex, float2(IN.uv.x * 2.5 - t * 0.35, IN.uv.y)).a;
                    float pulse = 0.88 + 0.12 * sin(t * 3.0 + IN.uv.x * 12.566);

                    half3 ringCol = lerp(_ColorGroundRing.rgb, _ColorHighlight.rgb, saturate(brightCore * 0.85 + shimmer * 0.35)) * _Intensity * pulse;
                    half ringAlpha = saturate((softBand * 0.58 + brightCore * 0.55 + shimmer * 0.28) * _Alpha);
                    return half4(ringCol, ringAlpha);
                }

                if (_Mode > 0.5)
                {
                    // Mode 1: Painted curling rising thermal-air wisps around dome perimeter
                    float u = IN.uv.x;
                    float v = IN.uv.y;
                    float edgeX = pow(max(0.0001, saturate(1.0 - abs(u * 2.0 - 1.0))), 1.35);
                    float verticalEnv = smoothstep(0.0, 0.16, v) * (1.0 - smoothstep(0.58, 1.0, v));
                    // Sample painted wind streak vertically scrolling upward
                    float2 streakUV = float2(v * 1.15 - t * 0.58 + IN.color.r * 2.3, saturate(u + sin(v * 8.0 - t * 3.0) * 0.10));
                    half paintedWisp = SAMPLE_TEXTURE2D(_WispTex, sampler_WispTex, streakUV).a;
                    float core = saturate(paintedWisp * 1.15 * edgeX);

                    half3 wispCol = lerp(_ColorRim.rgb, _ColorHighlight.rgb, saturate(core * 0.82 + v * 0.25)) * (_Intensity * 1.12);
                    half wispAlpha = saturate(verticalEnv * (core * 0.92 + edgeX * 0.12) * _Alpha * 0.78);
                    return half4(wispCol, wispAlpha);
                }

                // Mode 0: LOCKED Option H1 — Solar Mirage Thermal Dome
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                float ndotv = saturate(abs(dot(n, v)));
                float invNdotV = saturate(1.0 - ndotv);
                float fresnel = pow(max(0.0001, invNdotV), _FresnelPower);
                float outerRim = pow(max(0.0001, invNdotV), _FresnelPower * 1.9);

                float2 shimmerUV = float2(IN.uv.x * 8.0 + sin(IN.uv.y * 6.0 - t) * 0.25, IN.uv.y * 5.5 - t * 1.25);
                float shimmer = ValueNoise(shimmerUV);
                float heatRipple = 0.5 + 0.5 * sin(IN.uv.y * 22.0 - t * 3.2 + shimmer * 3.0);

                // Painted subtle caustic streak wrapping the grazing rim
                half rimStreak = SAMPLE_TEXTURE2D(_WispTex, sampler_WispTex, float2(IN.uv.x * 3.0 + t * 0.18, saturate(IN.uv.y * 1.6 - t * 0.28))).a;

                // Warm sunlit specular crescent on upper-left dome shoulder
                float3 sunDir = normalize(float3(-0.48, 0.76, -0.44));
                float3 halfVec = SafeNormalize(sunDir + v);
                float specHighlight = pow(max(0.0001, saturate(abs(dot(n, halfVec)))), 16.0) * smoothstep(0.16, 0.74, IN.uv.y);

                // Glowing ground-contact thermal band
                float groundRing = 1.0 - smoothstep(0.0, max(0.02, _GroundBandHeight), IN.uv.y);
                float groundPulse = 0.86 + 0.14 * sin(t * 2.8 + IN.uv.x * 18.849);
                float groundGlow = pow(max(0.0001, groundRing), 1.3) * groundPulse;

                float mirageWave = 0.5 + 0.5 * sin(IN.uv.x * 12.566 + IN.uv.y * 7.0 - t * 1.6);
                half3 rimColor = lerp(_ColorRim.rgb, _ColorMirage.rgb, saturate(mirageWave * _Iridescence + outerRim * 0.38));
                rimColor = lerp(rimColor, _ColorHighlight.rgb, saturate(outerRim * 0.72 + specHighlight * 0.92 + rimStreak * fresnel * 0.45));
                rimColor = lerp(rimColor, _ColorGroundRing.rgb, saturate(groundGlow * 0.88));

                float rimContribution = fresnel * (0.58 + 0.24 * heatRipple + 0.22 * rimStreak);
                float alphaMask = _CenterClearAlpha + rimContribution * 0.74 + outerRim * 0.36 + specHighlight * 0.46 + groundGlow * 0.76;
                half alpha = saturate(alphaMask * _Alpha * IN.color.a);

                half3 finalRgb = rimColor * _Intensity * (1.0 + outerRim * 0.28 + groundGlow * 0.38);
                return half4(finalRgb, alpha);
            }
            ENDHLSL
        }
    }

    Fallback "Universal Render Pipeline/Unlit"
}
