Shader "LumiWorld/UI/CardPrismaticGemShimmer"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15

        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0

        [Header(Prismatic 7 Color Gem Border)]
        _RainbowSpeed ("Rainbow Cycle Speed", Float) = 0.42
        _RainbowScale ("Rainbow Wave Scale", Float) = 1.65
        _FacetStrength ("Crystal Facet Strength", Range(0, 1)) = 0.55
        _ShimmerSpeed ("Light Sweep Speed", Float) = 0.36
        _ShimmerWidth ("Light Sweep Width", Float) = 0.14
        _ShimmerIntensity ("Light Sweep Intensity", Range(0, 2.0)) = 0.95
        _GlintSpeed ("Diamond Glint Speed", Float) = 2.6
        _GlintIntensity ("Diamond Glint Intensity", Range(0, 2.0)) = 1.15
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;

            float _RainbowSpeed;
            float _RainbowScale;
            float _FacetStrength;
            float _ShimmerSpeed;
            float _ShimmerWidth;
            float _ShimmerIntensity;
            float _GlintSpeed;
            float _GlintIntensity;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            // Smooth 7-color spectral gemstone dispersion (Ruby -> Amber -> Citrine -> Emerald -> Sapphire -> Indigo -> Amethyst)
            half3 PrismaticSpectrum(float h)
            {
                half3 c = saturate(abs(frac(h + half3(1.0, 2.0/3.0, 1.0/3.0)) * 6.0 - 3.0) - 1.0);
                // Lift brightness slightly so it reads like luminous cut crystal rather than dark neon
                return lerp(half3(1.0, 1.0, 1.0), c, 0.72);
            }

            float EvalDiamondGlint(float2 uv, float2 center, float phase)
            {
                float2 d = (uv - center) * float2(1.0, 1.45);
                float r = length(d);
                float core = exp(-r * r * 190.0);
                float rayH = exp(-abs(d.y) * 52.0) * exp(-abs(d.x) * 15.0);
                float rayV = exp(-abs(d.x) * 52.0) * exp(-abs(d.y) * 15.0);
                float rayD1 = exp(-abs(d.x + d.y) * 44.0) * exp(-abs(d.x - d.y) * 20.0) * 0.45;
                float rayD2 = exp(-abs(d.x - d.y) * 44.0) * exp(-abs(d.x + d.y) * 20.0) * 0.45;
                float star = saturate(core * 0.9 + (rayH + rayV) * 0.55 + rayD1 + rayD2);
                float pulse = 0.5 + 0.5 * sin(_Time.y * _GlintSpeed + phase);
                pulse = pulse * pulse * pulse;
                return star * pulse;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                half4 tex = tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd;
                half4 col = tex * IN.color;

                // Strictly apply iridescent gem reflection to frame border alpha
                float frameMask = smoothstep(0.12, 0.85, tex.a);

                // Diagonal prism coordinate + subtle faceted diamond refraction
                float diag = IN.texcoord.x * 0.75 + (1.0 - IN.texcoord.y) * 0.65;
                float facet = sin((IN.texcoord.x * 18.0 + IN.texcoord.y * 12.0)) * cos((IN.texcoord.x * 11.0 - IN.texcoord.y * 19.0));
                float hue = frac(diag * _RainbowScale - _Time.y * _RainbowSpeed + facet * 0.06 * _FacetStrength);
                half3 gemColor = PrismaticSpectrum(hue);

                // Facet specular sparkle along the border bevel
                float facetSpark = pow(saturate(facet * 0.5 + 0.5), 4.0) * _FacetStrength * 0.45;

                // Bright prismatic specular light sweep across the border
                float cycle = frac(_Time.y * _ShimmerSpeed);
                float sweepPos = lerp(-0.35, 1.85, cycle);
                float invW = 1.0 / max(0.025, _ShimmerWidth);
                float bandMain = exp(-pow((diag - sweepPos) * invW, 2.0));
                float bandTrail = exp(-pow((diag - (sweepPos - 0.14)) * (invW * 1.5), 2.0)) * 0.45;
                float sweep = (bandMain + bandTrail) * _ShimmerIntensity;

                // 4 corner diamond glints
                float gTL = EvalDiamondGlint(IN.texcoord, float2(0.08, 0.92), 0.0);
                float gTR = EvalDiamondGlint(IN.texcoord, float2(0.92, 0.92), 1.6);
                float gBL = EvalDiamondGlint(IN.texcoord, float2(0.08, 0.08), 3.1);
                float gBR = EvalDiamondGlint(IN.texcoord, float2(0.92, 0.08), 4.7);
                float glint = (gTL + gTR + gBL + gBR) * _GlintIntensity;

                // Blend base border into vivid prismatic crystal + brilliant white-rainbow specular sweep
                half3 basePrismatic = lerp(col.rgb, col.rgb * gemColor * 1.25, 0.85);
                half3 reflection = (lerp(gemColor, half3(1.0, 1.0, 1.0), 0.55) * sweep)
                                 + (gemColor * facetSpark)
                                 + (lerp(gemColor, half3(1.0, 1.0, 1.0), 0.72) * glint);

                col.rgb = lerp(col.rgb, basePrismatic + reflection, frameMask);

                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(col.a - 0.001);
                #endif

                return col;
            }
            ENDCG
        }
    }
}
