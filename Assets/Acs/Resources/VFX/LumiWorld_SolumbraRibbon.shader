Shader "LumiWorld/SolumbraRibbon"
{
    SubShader
    {
        Tags { "Queue"="Transparent+16" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Solar, _Age, _Opacity;
            struct Output { float4 pos:SV_POSITION; float4 uv:TEXCOORD0; };
            Output vert(float3 v:POSITION,float4 uv:TEXCOORD0)
            {
                Output o;
                o.pos=TransformObjectToHClip(v);
                o.uv=uv;
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                float x=i.uv.x, u=i.uv.y, seed=i.uv.w;
                float fade=i.uv.z*_Opacity*(1-smoothstep(.93,1,u));
                float a=seed+u*22-_Age*6;
                float wave=.63*sin(a)+.28*sin(a*2.3+seed);
                if(_Solar>.5)
                {
                    float d=abs(x-.082*wave);
                    float fire=exp2(-9*d*d);
                    float hot=exp2(-108*d*d);
                    float strand=exp2(-390*pow(abs(x-wave*.48),2));
                    float3 light=float3(1.25,.23,.013)*fire+float3(1.6,1.56,.89)*hot
                        +float3(1,.62,.12)*strand*.78+float3(.33,.06,0)*exp2(-3*d*d);
                    return half4(light,.69*fire)*fade*(1-smoothstep(.8,1,abs(x)));
                }
                float tube=abs(x+.035*wave);
                float rim=exp2(-100*pow(abs(tube-.58),2));
                float shine=exp2(-38*pow(abs(x-.28+.1*wave),2));
                float pulse=pow(saturate(.5+.5*cos(u*9-_Age*4+seed)),5);
                float vein=exp2(-380*pow(abs(x-.16*wave+.17),2));
                float alpha=1-smoothstep(.55,.68,tube);
                float3 ink=float3(.022,.003,.064)+float3(.23,.047,.51)*shine;
                ink+=float3(.48,.086,.99)*(rim*.67+vein*(.23+pulse*1.8)+pulse*.27);
                return half4(ink*alpha+float3(.078,.007,.23)*rim,alpha)*fade;
            }
            ENDHLSL
        }
    }
}
