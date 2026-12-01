Shader "LumiWorld/UI/IslandOutline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _OutlineColor ("Outline Color", Color) = (1.0, 0.96, 0.84, 1.0)
        _GlowColor ("Glow Color", Color) = (1.0, 0.89, 0.56, 0.55)
        _OutlineWidth ("Outline Radius (UV)", Range(0, 0.04)) = 0.011
        _OutlineStrength ("Outline Strength", Range(0, 1)) = 0.0

        _Desaturate ("Desaturate", Range(0, 1)) = 0.0
        _LockedTint ("Locked Tint", Color) = (0.20, 0.25, 0.29, 1.0)
        _LockedTintAmount ("Locked Tint Amount", Range(0, 1)) = 0.0
        _Brightness ("Brightness", Range(0.5, 1.4)) = 1.0

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255

        _ColorMask ("Color Mask", Float) = 15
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
            #pragma target 3.0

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

            fixed4 _OutlineColor;
            fixed4 _GlowColor;
            float _OutlineWidth;
            float _OutlineStrength;

            float _Desaturate;
            fixed4 _LockedTint;
            float _LockedTintAmount;
            float _Brightness;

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

            fixed SampleAlphaClamped(float2 uv)
            {
                if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0)
                    return 0.0;
                return tex2D(_MainTex, uv).a;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.texcoord;
                half4 texCol = tex2D(_MainTex, uv) + _TextureSampleAdd;

                // Desaturate + cool dark-gray tint for locked upcoming islands
                half lum = dot(texCol.rgb, half3(0.299, 0.587, 0.114));
                half3 graded = lerp(texCol.rgb, half3(lum, lum, lum), _Desaturate);
                graded = lerp(graded, _LockedTint.rgb, _LockedTintAmount);
                graded *= _Brightness;

                half4 baseCol = half4(graded, texCol.a) * IN.color;

                // Crisp alpha-contour outline + soft sunlit outer glow when hovered/selected
                if (_OutlineStrength > 0.001 && _OutlineWidth > 0.0001 && texCol.a < 0.98)
                {
                    float r1 = _OutlineWidth;
                    float r2 = _OutlineWidth * 2.35;

                    // 12 radial samples for smooth circular coastline outline
                    half maxRim = 0.0;
                    const float2 dir12[12] = {
                        float2( 1.000,  0.000), float2( 0.866,  0.500), float2( 0.500,  0.866),
                        float2( 0.000,  1.000), float2(-0.500,  0.866), float2(-0.866,  0.500),
                        float2(-1.000,  0.000), float2(-0.866, -0.500), float2(-0.500, -0.866),
                        float2( 0.000, -1.000), float2( 0.500, -0.866), float2( 0.866, -0.500)
                    };

                    half glowSum = 0.0;
                    [unroll]
                    for (int i = 0; i < 12; i++)
                    {
                        half aNear = SampleAlphaClamped(uv + dir12[i] * r1);
                        maxRim = max(maxRim, aNear);
                        half aFar = SampleAlphaClamped(uv + dir12[i] * r2);
                        glowSum += aFar;
                    }

                    half rimMask = smoothstep(0.18, 0.72, maxRim) * _OutlineStrength;
                    half glowMask = saturate((glowSum / 12.0) * 1.35) * _OutlineStrength * _GlowColor.a;

                    half3 haloRgb = lerp(_GlowColor.rgb, _OutlineColor.rgb, rimMask);
                    half haloAlpha = max(rimMask * _OutlineColor.a, glowMask) * IN.color.a;

                    // Composite base sprite over coastline outline cleanly
                    half outA = baseCol.a + haloAlpha * (1.0 - baseCol.a);
                    half3 outRgb = (outA > 0.0001)
                        ? (baseCol.rgb * baseCol.a + haloRgb * haloAlpha * (1.0 - baseCol.a)) / outA
                        : baseCol.rgb;
                    baseCol = half4(outRgb, outA);
                }

                #ifdef UNITY_UI_CLIP_RECT
                baseCol.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(baseCol.a - 0.001);
                #endif

                return baseCol;
            }
            ENDCG
        }
    }
}
