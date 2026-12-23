Shader "LumiWorld/VFX/LegendHologramAura"
{
    Properties
    {
        _ColorPrimary ("Primary Color", Color) = (0.27, 0.85, 0.78, 1)
        _ColorSecondary ("Secondary Core Color", Color) = (1.0, 0.96, 0.84, 1)
        _ColorAccent ("Accent Hologram Color", Color) = (0.72, 0.62, 1.0, 1)
        _Intensity ("HDR Intensity", Range(0.1, 4.0)) = 1.6
        _Alpha ("Master Alpha", Range(0, 1)) = 1.0
        _FresnelPower ("Fresnel Power", Range(0.5, 6.0)) = 2.2
        _ScrollSpeed ("Scroll Speed", Float) = 1.4
        _StreakCount ("Silk Streak Count", Float) = 6.0
        _Mode ("Mode (0=Pillar, 1=Ripple)", Float) = 0.0
        _WaveProgress ("Wave Progress", Range(0, 1)) = 0.35
        _WaveWidth ("Wave Ring Width", Range(0.05, 0.6)) = 0.24
        _DepthFade ("Depth Fade Distance", Range(0.05, 2.0)) = 0.45
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+12"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "LegendHologramAuraPass"
            Blend SrcAlpha One
            Cull Off
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ColorPrimary;
                half4 _ColorSecondary;
                half4 _ColorAccent;
                half _Intensity;
                half _Alpha;
                half _FresnelPower;
                half _ScrollSpeed;
                half _StreakCount;
                half _Mode;
                half _WaveProgress;
                half _WaveWidth;
                half _DepthFade;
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
                float4 screenPos  : TEXCOORD3;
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
                OUT.screenPos = ComputeScreenPos(posInputs.positionCS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _ScrollSpeed;
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                float ndotv = abs(dot(n, v));
                float fresnel = pow(saturate(1.0 - ndotv), _FresnelPower);

                // Iridescent 3-color blend shifted smoothly by view angle & time
                float iriWave = 0.5 + 0.5 * sin(IN.uv.x * 6.28318 * 2.0 + t * 0.9 + fresnel * 3.14159);
                half3 baseCol = lerp(_ColorPrimary.rgb, _ColorAccent.rgb, saturate(fresnel * 0.75 + iriWave * 0.35));

                float mask = 0.0;
                half3 finalRgb = baseCol;

                if (_Mode < 0.5)
                {
                    // Mode 0: Vertical Hologram Light Pillar with dual counter-scrolling silk streaks
                    float vFadeBottom = smoothstep(0.0, 0.16, IN.uv.y);
                    float vFadeTop = smoothstep(1.0, 0.12, IN.uv.y);
                    float vEnvelope = vFadeBottom * vFadeTop;

                    float angleA = IN.uv.x * 6.28318 * _StreakCount + t * 0.75;
                    float angleB = IN.uv.x * 6.28318 * (_StreakCount * 1.5) - t * 1.15;
                    float scrollA = sin(angleA + sin(IN.uv.y * 5.0 - t * 1.8) * 0.65);
                    float scrollB = cos(angleB - IN.uv.y * 7.5 + t * 2.2);
                    float silk = saturate(0.48 + 0.32 * scrollA + 0.28 * scrollB);
                    silk = pow(silk, 1.35);

                    float coreGlow = saturate((1.0 - IN.uv.y * 0.65) * (0.45 + 0.55 * ndotv));
                    finalRgb = lerp(baseCol, _ColorSecondary.rgb, saturate(coreGlow * 0.55 + silk * 0.35));
                    mask = vEnvelope * (0.35 + 0.65 * silk) * (0.45 + 0.55 * fresnel + 0.25 * ndotv);
                }
                else
                {
                    // Mode 1: Radial Expanding Ground Aura Ripple Ring with caustic shimmer
                    float2 centered = IN.uv * 2.0 - 1.0;
                    float dist = length(centered);
                    float angle = atan2(centered.y, centered.x);

                    float ringCenter = _WaveProgress;
                    float halfW = max(0.03, _WaveWidth * 0.5);
                    float ringDist = abs(dist - ringCenter);
                    float ringBand = 1.0 - smoothstep(0.0, halfW, ringDist);

                    // Soft trailing inner caustic veil behind the wavefront
                    float innerTrail = smoothstep(max(0.0, ringCenter - halfW * 2.4), ringCenter, dist) *
                                       (1.0 - smoothstep(ringCenter, ringCenter + halfW * 0.35, dist));

                    float caustic = 0.65 + 0.35 * sin(angle * 8.0 + t * 2.2) * cos(dist * 14.0 - t * 3.0);
                    float outerClip = 1.0 - smoothstep(0.88, 1.0, dist);

                    finalRgb = lerp(baseCol, _ColorSecondary.rgb, saturate(ringBand * 0.75));
                    mask = saturate(ringBand * 1.0 + innerTrail * 0.38) * caustic * outerClip;
                }

                // Soft scene depth fade (gracefully bypassed if depth buffer is unavailable)
                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float rawDepth = SampleSceneDepth(screenUV);
                if (rawDepth > 0.00001 && rawDepth < 0.99999)
                {
                    float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                    float surfaceEyeDepth = LinearEyeDepth(IN.positionCS.z, _ZBufferParams);
                    float depthDiff = sceneEyeDepth - surfaceEyeDepth;
                    if (depthDiff >= 0.0)
                    {
                        float softContact = saturate(depthDiff / max(0.05, _DepthFade));
                        mask *= lerp(0.35, 1.0, softContact);
                    }
                }

                half alpha = saturate(mask * _Alpha);
                return half4(finalRgb * _Intensity, alpha);
            }
            ENDHLSL
        }
    }

    Fallback "Universal Render Pipeline/Unlit"
}
