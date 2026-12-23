Shader "LumiWorld/Firefly"
{
    SubShader
    {
        Tags { "Queue"="Transparent+30" "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha One
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 pos : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            V vert(float4 pos : POSITION, half4 color : COLOR, float2 uv : TEXCOORD0)
            {
                V o;
                o.pos = TransformObjectToHClip(pos.xyz);
                o.uv = uv * 2 - 1;
                o.color = color;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                half r = dot(i.uv,i.uv);
                half glow = exp2(-6*r)*.31 + exp2(-100*r)*5.5;
                return half4(i.color.rgb * glow, i.color.a);
            }
            ENDHLSL
        }
    }
}
