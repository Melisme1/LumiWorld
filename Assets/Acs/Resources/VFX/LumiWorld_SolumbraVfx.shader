Shader "LumiWorld/VFX/Solumbra"
{
    Properties
    {
        _MainTex ("Element", 2D) = "white" {}
        _Cell ("Atlas scale and offset", Vector) = (1,1,0,0)
        _Color ("Tint", Color) = (1,1,1,1)
        _TintB ("Second tint", Color) = (1,1,1,1)
        _Alpha ("Opacity", Float) = 1
        _Age ("Age", Float) = 0
        _Progress ("Progress", Float) = 0
        _Mode ("Element, glow, wave, shadow, ruins", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Destination", Float) = 10
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
        Pass
        {
            Blend SrcAlpha [_Dst]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            UNITY_INSTANCING_BUFFER_START(Params)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Cell)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Color)
                UNITY_DEFINE_INSTANCED_PROP(float4, _TintB)
                UNITY_DEFINE_INSTANCED_PROP(float, _Alpha)
                UNITY_DEFINE_INSTANCED_PROP(float, _Age)
                UNITY_DEFINE_INSTANCED_PROP(float, _Progress)
                UNITY_DEFINE_INSTANCED_PROP(float, _Mode)
            UNITY_INSTANCING_BUFFER_END(Params)
            #define PROP(n) UNITY_ACCESS_INSTANCED_PROP(Params,n)
            struct Input
            {
                float3 vertex : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v,o);
                o.position = TransformObjectToHClip(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float4 cell = PROP(_Cell);
                float mode = PROP(_Mode), t = PROP(_Age), p = PROP(_Progress);
                half4 tint = PROP(_Color);
                half4 col = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,cell.zw + cell.xy * lerp(.003,.997,i.uv));
                if (mode > 4.5)
                {
                    // A molten photosphere shares only the painted corona of the eclipse.
                    float r = length(i.uv-.5);
                    float flame = 1-smoothstep(.03,.30,r+.016*sin(i.uv.x*37+t*3)*cos(i.uv.y*54-t*4));
                    half3 sun = lerp(half3(1.3,.43,.055),half3(2,1.55,.69),flame);
                    col.rgb = lerp(sun,col.rgb,smoothstep(.21,.28,r));
                }
                else if (mode > 3.5)
                {
                    float seam = smoothstep(.13,.66,max(col.r,col.b));
                    col.rgb *= .88 + seam * (.75 + .53*sin(t*2.35 + 6*i.uv.y));
                }
                else if (mode > 2.5)
                {
                    float r = length(i.uv - .5)*2;
                    col = half4(1,1,1,(1-smoothstep(.22,1,r))*(.84+.14*sin(t*1.4)));
                }
                else if (mode > 1.5)
                {
                    float a = 6.2831853*i.uv.x;
                    float d = abs(i.uv.y - .60 - .04*sin(a*9-t*4));
                    tint = lerp(tint, PROP(_TintB), .5+.5*sin(a*3-t*3));
                    col = half4(1.9,1.9,1.9, (.64*(1-smoothstep(.01,.15,d)) + .32*(1-smoothstep(.02,.4,d))) * (1-smoothstep(.7,1,p)));
                }
                else if (mode > .5)
                {
                    col.rgb *= 1.65;
                }
                col *= i.color * tint;
                col.a *= PROP(_Alpha);
                return col;
            }
            ENDHLSL
        }
    }
}
