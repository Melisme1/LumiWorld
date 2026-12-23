Shader "LumiWorld/Solumbra/HexClusterWater_Solumbra"
{
    Properties
    {
        [Header(Dual Phase Control)]
        _NightBlend("Night Phase Blend (0=Astrolabe Day, 1=Nebula Night)", Range(0.0, 1.0)) = 0.0
        _DormantBlend("Dormant Slumber Blend (0=Active, 1=Sleeping)", Range(0.0, 1.0)) = 0.0
        _UseGlobalNightBlend("Use Global Solumbra Night Blend (0=Local, 1=Global)", Float) = 0.0

        [Header(Water Mask and Shoreline)]
        _WaterMask("Starwell 2-Lobe Water Mask (R)", 2D) = "white" {}
        _WaterThreshold("Waterline Mask Value", Range(0.1, 0.8)) = 0.34
        _EdgeFeather("Shoreline Alpha Feather", Range(0.005, 0.08)) = 0.024

        [Header(Wave Normals and Refraction)]
        _NormalMap("Water Normal Map", 2D) = "bump" {}
        _NormalScale("Normal Map Tiling", Float) = 0.42
        _NormalStrength("Wave Normal Strength", Range(0.05, 1.2)) = 0.34
        _RefractionStrength("Day Refraction Distortion", Range(0.0, 0.06)) = 0.018
        _WaveSpeed("Wave Scroll Speed", Float) = 0.065

        [Header(Day Astrolabe Pool Palette and Golden Caustics)]
        _DayShallowColor("Day Shallow Emerald-Turquoise (RGBA)", Color) = (0.38, 0.78, 0.67, 0.36)
        _DayMidColor("Day Mid Turquoise-Jade (RGBA)", Color) = (0.20, 0.66, 0.59, 0.64)
        _DayDeepColor("Day Deep Pool Teal (RGBA)", Color) = (0.11, 0.46, 0.50, 0.84)
        _SunCausticTex("Day Sun Water Caustic (RGB)", 2D) = "black" {}
        _DayCausticScale("Day Caustic Scale", Float) = 0.46
        _DayCausticStrength("Day Golden Caustic Strength", Range(0.0, 2.0)) = 0.88
        [HDR] _DaySunPathColor("Day Axial Sun Reflection Color", Color) = (1.65, 1.32, 0.58, 1.0)
        _DaySunPathWidth("Day Sun Reflection Width", Range(0.04, 0.35)) = 0.14
        _DaySunPathStrength("Day Sun Reflection Intensity", Range(0.0, 2.0)) = 0.92
        _DayFoamColor("Day Shore Coping Foam (RGBA)", Color) = (0.98, 0.95, 0.84, 0.52)

        [Header(Night Nebula Lantern Basin Spiral Mirror)]
        _NebulaSpiralTex("Night S-Spiral Nebula Texture (sRGB Clamp)", 2D) = "black" {}
        _NebulaBaseVoid("Night Deep Void Color", Color) = (0.047, 0.075, 0.239, 1.0)
        _NebulaUVCenter("Nebula Center in Unpadded q (xy)", Vector) = (0.50, 0.52, 0.0, 0.0)
        _NebulaUVScale("Nebula Basin Scale (xy)", Vector) = (0.64, 0.52, 0.0, 0.0)
        _NebulaSwirlSpeed("Nebula Gentle Rotation Speed", Float) = 0.025
        _NebulaParallaxDepth("Nebula Cosmic Parallax Depth", Range(0.0, 0.15)) = 0.048
        _NebulaIntensity("Nebula Brightness Boost", Range(0.5, 2.5)) = 1.28
        _NightRimColor("Night Pool Moon Fresnel Color", Color) = (0.36, 0.48, 0.92, 1.0)
        _NightRimStrength("Night Pool Fresnel Strength", Range(0.0, 1.0)) = 0.36

        [Header(Floating Boat and Twin Lantern Anchors in Unpadded q UV)]
        _FloatAnchorA("Left Boat/Gold Lantern Anchor q(u, vUnity)", Vector) = (0.36, 0.54, 0.0, 0.0)
        _FloatAnchorB("Right Boat/Aqua Lantern Anchor q(u, vUnity)", Vector) = (0.64, 0.54, 0.0, 0.0)
        _RippleStrength("Concentric Float Ripple Strength", Range(0.0, 1.5)) = 0.62
        [HDR] _LanternAColor("Night Left Gold Lantern Reflection", Color) = (1.95, 1.32, 0.42, 1.0)
        [HDR] _LanternBColor("Night Right Aqua Lantern Reflection", Color) = (0.45, 1.75, 1.65, 1.0)
        _LanternReflIntensity("Night Lantern Reflection Intensity", Range(0.0, 2.5)) = 1.15
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+10"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Name "SolumbraWaterForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            float _SolumbraGlobalNightBlend;
            float _SolumbraGlobalNightActive;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uvTop      : TEXCOORD0;
                float2 uvMask     : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float2 uvTop       : TEXCOORD2;
                float2 uvMask      : TEXCOORD3;
                float4 shadowCoord : TEXCOORD4;
                float  fogFactor   : TEXCOORD5;
                float4 screenPos   : TEXCOORD6;
            };

            TEXTURE2D(_WaterMask);       SAMPLER(sampler_WaterMask);
            TEXTURE2D(_NormalMap);       SAMPLER(sampler_NormalMap);
            TEXTURE2D(_SunCausticTex);   SAMPLER(sampler_SunCausticTex);
            TEXTURE2D(_NebulaSpiralTex); SAMPLER(sampler_NebulaSpiralTex);

            CBUFFER_START(UnityPerMaterial)
                float _NightBlend;
                float _DormantBlend;
                float _UseGlobalNightBlend;

                float _WaterThreshold;
                float _EdgeFeather;

                float _NormalScale;
                float _NormalStrength;
                float _RefractionStrength;
                float _WaveSpeed;

                half4 _DayShallowColor;
                half4 _DayMidColor;
                half4 _DayDeepColor;
                float _DayCausticScale;
                float _DayCausticStrength;
                half4 _DaySunPathColor;
                float _DaySunPathWidth;
                float _DaySunPathStrength;
                half4 _DayFoamColor;

                half4 _NebulaBaseVoid;
                float4 _NebulaUVCenter;
                float4 _NebulaUVScale;
                float _NebulaSwirlSpeed;
                float _NebulaParallaxDepth;
                float _NebulaIntensity;
                half4 _NightRimColor;
                float _NightRimStrength;

                float4 _FloatAnchorA;
                float4 _FloatAnchorB;
                float _RippleStrength;
                half4 _LanternAColor;
                half4 _LanternBColor;
                float _LanternReflIntensity;
            CBUFFER_END

            float ConcentricRipple(float2 q, float2 anchor, float t)
            {
                float2 d = q - anchor;
                float dist = length(d);
                float ring = sin(dist * 92.0 - t * 2.8) * 0.5 + 0.5;
                ring = pow(ring, 3.2);
                float env = smoothstep(0.014, 0.032, dist) * (1.0 - smoothstep(0.038, 0.115, dist));
                return ring * env;
            }

            float LanternColumnReflection(float2 q, float2 anchor, float rippleX, float t)
            {
                // Crisp vertical shimmering pillar streaming forward (toward smaller vUnity = front camera edge!)
                float dx = abs((q.x - anchor.x) + rippleX * 0.015);
                float dy = anchor.y - q.y;
                float forwardEnv = smoothstep(-0.025, 0.008, dy) * (1.0 - smoothstep(0.035, 0.175, dy));
                float width = lerp(0.028, 0.013, saturate(dy / 0.16));
                float horiz = exp(-(dx * dx) / max(0.00010, width * width));
                float bars = 0.44 + 0.56 * pow(0.5 + 0.5 * sin(dy * 155.0 + rippleX * 14.0 - t * 3.4), 1.6);
                float halo = exp(-dot(q - anchor, q - anchor) / 0.0012) * 0.58;
                return saturate(horiz * forwardEnv * bars * 0.92 + halo);
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 posOS = input.positionOS.xyz;
                float wave = sin(_Time.y * 1.5 + posOS.x * 2.1 + posOS.z * 1.8) * 0.0018;
                posOS.y += wave;

                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                o.positionCS = posInputs.positionCS;
                o.positionWS = posInputs.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uvTop = input.uvTop;
                o.uvMask = input.uvMask;
                o.shadowCoord = GetShadowCoord(posInputs);
                o.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                o.screenPos = ComputeScreenPos(posInputs.positionCS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half nightT = saturate((half)((_UseGlobalNightBlend > 0.5 && _SolumbraGlobalNightActive > 0.5)
                    ? _SolumbraGlobalNightBlend
                    : _NightBlend));
                half dayT = 1.0h - nightT;

                float t = _Time.y;
                float ws = t * _WaveSpeed;

                // 1. Dual counter-scrolling wave normals
                float2 nUV1 = i.positionWS.xz * _NormalScale + float2(ws * 0.85, -ws * 0.55);
                float2 nUV2 = i.positionWS.xz * (_NormalScale * 1.38) + float2(-ws * 0.62 + 0.37, ws * 0.74 + 0.21);
                half3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, nUV1));
                half3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, nUV2));
                half2 rippleXY = (n1.xy + n2.xy) * (0.5h * (half)_NormalStrength);
                half3 N = normalize(half3(rippleXY.x, 1.0h, rippleXY.y));

                // 2. Sample 2-lobe WaterMask with gentle shoreline ripple
                float maskVal = SAMPLE_TEXTURE2D(_WaterMask, sampler_WaterMask, i.uvMask + rippleXY * 0.0025).r;
                float shoreFeather = smoothstep(_WaterThreshold - _EdgeFeather, _WaterThreshold + _EdgeFeather, maskVal);
                clip(shoreFeather - 0.002);

                float rawDepth = saturate((maskVal - _WaterThreshold) / max(0.08, 1.0 - _WaterThreshold));

                // Un-padded cluster UV q in [0..1] (x: left->right, y: 0=front -> 1=back apex)
                float2 q = (i.uvMask - float2(0.12, 0.16)) / float2(0.76, 0.72);

                half3 V = normalize((half3)(GetCameraPositionWS() - i.positionWS));
                half NdotV = saturate(dot(N, V));
                half fresnel = pow(1.0h - NdotV, 2.8h);

                // Concentric ripples around both floating boats (Day) / lanterns (Night)
                float ripA = ConcentricRipple(q, _FloatAnchorA.xy, t);
                float ripB = ConcentricRipple(q, _FloatAnchorB.xy, t + 1.4);

                // =====================================================================
                // BRANCH A: DAY — ASTROLABE POOL (Turquoise-Emerald + Gold Caustics + Sun Path!)
                // =====================================================================
                half3 dayWaterRGB = half3(0.0h, 0.0h, 0.0h);
                if (dayT > 0.005h)
                {
                    float2 screenUV = i.screenPos.xy / max(1e-5, i.screenPos.w);
                    float surfaceEyeDepth = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                    float2 refractUV = saturate(screenUV + rippleXY * _RefractionStrength * saturate(rawDepth * 2.2));
                    float refractedEyeDepth = LinearEyeDepth(SampleSceneDepth(refractUV), _ZBufferParams);
                    float depthDiff = refractedEyeDepth - surfaceEyeDepth;
                    if (depthDiff < 0.0)
                    {
                        refractUV = screenUV;
                        depthDiff = max(0.0, LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams) - surfaceEyeDepth);
                    }
                    half3 bedRGB = SampleSceneColor(refractUV);

                    float combinedDepth = saturate(lerp(rawDepth, saturate(depthDiff * 1.5), 0.30));
                    half3 tintRGB;
                    half tintA;
                    if (combinedDepth < 0.45)
                    {
                        half k = (half)(combinedDepth / 0.45);
                        tintRGB = lerp(_DayShallowColor.rgb, _DayMidColor.rgb, k);
                        tintA = lerp(_DayShallowColor.a, _DayMidColor.a, k);
                    }
                    else
                    {
                        half k = (half)((combinedDepth - 0.45) / 0.55);
                        tintRGB = lerp(_DayMidColor.rgb, _DayDeepColor.rgb, k);
                        tintA = lerp(_DayMidColor.a, _DayDeepColor.a, k);
                    }

                    dayWaterRGB = lerp(bedRGB, tintRGB, tintA);

                    // Golden interlaced caustics from T_IS5_Starwell_SunWater_Caustic (balanced for ACES +0.4 exposure!)
                    float2 cUV1 = (i.positionWS.xz + rippleXY * 0.30) * _DayCausticScale + float2(ws * 0.40, -ws * 0.28);
                    float2 cUV2 = (i.positionWS.xz - rippleXY * 0.24) * (_DayCausticScale * 1.32) + float2(-ws * 0.32 + 0.37, ws * 0.26 + 0.61);
                    half3 cTex1 = SAMPLE_TEXTURE2D(_SunCausticTex, sampler_SunCausticTex, cUV1).rgb;
                    half3 cTex2 = SAMPLE_TEXTURE2D(_SunCausticTex, sampler_SunCausticTex, cUV2).rgb;
                    half3 caustBlend = min(cTex1, cTex2) * 1.35h;
                    half caustLum = smoothstep(0.50h, 0.92h, dot(caustBlend, half3(0.35h, 0.45h, 0.20h)));
                    float caustEnv = smoothstep(0.03, 0.18, rawDepth);
                    dayWaterRGB += half3(0.95h, 0.76h, 0.28h) * (caustLum * (half)(caustEnv * _DayCausticStrength * 0.58));

                    // Signature V3_03 Golden Axial Sun-Reflection Shimmer Path down the center from SW-01!
                    float sunAxisDx = abs((q.x - 0.50) + rippleXY.x * 0.036);
                    float sunAxisLen = smoothstep(0.28, 0.44, q.y) * (1.0 - smoothstep(0.68, 0.84, q.y));
                    float widthGrad = _DaySunPathWidth * lerp(1.15, 0.48, saturate((q.y - 0.34) / 0.45));
                    float pathMask = exp(-(sunAxisDx * sunAxisDx) / max(0.0008, widthGrad * widthGrad)) * sunAxisLen;
                    float waveBars = 0.35 + 0.65 * pow(0.5 + 0.5 * sin(q.y * 125.0 + rippleXY.y * 10.0 - t * 2.2), 2.2);
                    dayWaterRGB += _DaySunPathColor.rgb * (half)(pathMask * waveBars * _DaySunPathStrength * caustEnv * 0.38);

                    // Golden concentric ripples around the 2 origami boats
                    dayWaterRGB += half3(1.05h, 0.86h, 0.42h) * (half)((ripA + ripB) * _RippleStrength * 0.45);

                    // Crisp delicate sunlit shore edge highlight hugging the 2-lobe stone coping
                    float shoreEdge = (1.0 - smoothstep(0.0, 0.055, maskVal - _WaterThreshold));
                    dayWaterRGB = lerp(dayWaterRGB, _DayFoamColor.rgb, (half)(shoreEdge * _DayFoamColor.a));
                }

                // =====================================================================
                // BRANCH B: NIGHT — NEBULA LANTERN BASIN (S-Spiral Galaxy Mirror + Twin Lantern Reflections!)
                // =====================================================================
                half3 nightWaterRGB = half3(0.0h, 0.0h, 0.0h);
                if (nightT > 0.005h)
                {
                    // Map basin q-space cleanly onto T_IS5_Starwell_NebulaSwirl_Spiral with subtle cosmic parallax & slow vortex drift!
                    float2 rel = (q - _NebulaUVCenter.xy) / max(_NebulaUVScale.xy, float2(0.1, 0.1));
                    // View-ray cosmic depth parallax (gazing into a deep starry mirror!)
                    float2 parallax = -V.xz * (_NebulaParallaxDepth * (0.35 + 0.65 * rawDepth));
                    rel += parallax + rippleXY * 0.028;

                    float ang = t * _NebulaSwirlSpeed;
                    float ca = cos(ang), sa = sin(ang);
                    float2 rotRel = float2(rel.x * ca - rel.y * sa, rel.x * sa + rel.y * ca);
                    float2 nebUV = saturate(rotRel + float2(0.5, 0.5));

                    half3 nebSample = SAMPLE_TEXTURE2D(_NebulaSpiralTex, sampler_NebulaSpiralTex, nebUV).rgb * (half)_NebulaIntensity;
                    // Blend smoothly from deep void at shallow coping edge into full cosmic spiral inside the basin!
                    half basinCore = (half)smoothstep(0.0, 0.24, rawDepth);
                    nightWaterRGB = lerp(_NebulaBaseVoid.rgb, nebSample, basinCore);

                    // Twin floating lantern reflections: Left Gold (SW-05) + Right Aqua (SW-05B)
                    float reflA = LanternColumnReflection(q, _FloatAnchorA.xy, rippleXY.x, t);
                    float reflB = LanternColumnReflection(q, _FloatAnchorB.xy, rippleXY.x, t + 1.1);
                    nightWaterRGB += _LanternAColor.rgb * (half)((reflA * 0.72 + ripA * _RippleStrength * 0.68) * _LanternReflIntensity);
                    nightWaterRGB += _LanternBColor.rgb * (half)((reflB * 0.72 + ripB * _RippleStrength * 0.68) * _LanternReflIntensity);

                    // Subtle cool moonlit Fresnel & coping rim gleam
                    float shoreRim = (1.0 - smoothstep(0.0, 0.050, maskVal - _WaterThreshold));
                    nightWaterRGB += _NightRimColor.rgb * (fresnel * (half)_NightRimStrength * 0.55h + (half)(shoreRim * 0.28));
                }

                half3 finalRGB = lerp(dayWaterRGB, nightWaterRGB, nightT);
                half dormantT = saturate((half)_DormantBlend);
                if (dormantT > 0.001h)
                {
                    half luma = dot(finalRGB, half3(0.299h, 0.587h, 0.114h));
                    half3 slumberTint = lerp(half3(0.84h, 0.90h, 1.02h), half3(0.88h, 0.90h, 0.98h), nightT);
                    half3 muted = lerp(finalRGB, half3(luma, luma, luma) * slumberTint, dormantT * 0.36h);
                    finalRGB = lerp(finalRGB, muted * 0.66h, dormantT);
                }
                finalRGB = MixFog(finalRGB, i.fogFactor);
                return half4(finalRGB, (half)shoreFeather);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
