Shader "LumiWorld/VFX/SunbreakVfx"
{
    Properties
    {
        _DrawProgress ("Sun to horizon", Range(0,1)) = 0
        _Dissolve ("Feet to crown", Range(0,1)) = 0
        _Age ("Seconds", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+13" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _DrawProgress, _Dissolve, _Age;
            CBUFFER_END
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(float3 p : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(p);
                o.uv = uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float u = i.uv.x;
                float v = i.uv.y;
                float h = 1 - abs(u*2 - 1);
                float head = 1-smoothstep(_DrawProgress*1.1-.10,_DrawProgress*1.1,u);
                float feet = smoothstep(0,.26,h);
                float lift = smoothstep(-.18,0,h - _Dissolve*1.18);
                float soft = smoothstep(0,.12,min(v,1-v));
                half3 c = lerp(half3(.55,.30,1),half3(.18,.59,1),smoothstep(.11,.22,v));
                c = lerp(c,half3(.11,1,.65),smoothstep(.27,.4,v));
                c = lerp(c,half3(1,.94,.32),smoothstep(.44,.56,v));
                c = lerp(c,half3(1,.58,.25),smoothstep(.61,.73,v));
                c = lerp(c,half3(1,.23,.35),smoothstep(.78,.90,v));
                float shine = pow(saturate(.5+.5*cos(10*u - 4*_Age + v*.5)),9);
                return half4(c + .16*shine, .68 * head * feet * lift * soft);
            }
            ENDHLSL
        }
    }
}
