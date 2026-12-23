Shader "LumiWorld/VFX/CycloneVeil"
{
    Properties
    {
        _Streak ("Painted rain wind", 2D) = "white" {}
        _Phase ("Gust angle", Float) = 0
        _Radius ("Cluster radius", Float) = 1
        _Fade ("Opacity", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+12" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Streak); SAMPLER(sampler_Streak);
            CBUFFER_START(UnityPerMaterial)
                float _Phase, _Radius, _Fade;
            CBUFFER_END
            struct Output
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 eye : TEXCOORD1;
            };

            Output vert(float3 p : POSITION, float2 uv : TEXCOORD0)
            {
                Output o;
                float a = uv.x * TWO_PI;
                float wave = sin(a * 3 - uv.y * 6 - _Phase * 1.6);
                p.xz *= 1 + .041 * wave;
                p.y += .095 * wave * uv.y;
                float3 world = TransformObjectToWorld(p);
                float3 center = TransformObjectToWorld(float3(0,0,0)) + float3(0,.31,0);
                o.eye = mul((float3x3)UNITY_MATRIX_V, world-center) / max(.1, _Radius);
                o.position = TransformWorldToHClip(world);
                o.uv = uv;
                return o;
            }

            half4 frag(Output i) : SV_Target
            {
                float u = i.uv.x, h = i.uv.y, t = _Phase;
                float nearSide = smoothstep(-.08,.34,i.eye.z);
                float clear = smoothstep(.17,.52,length(i.eye.xy));
                float visible = lerp(1, .09 + .55 * clear, nearSide);
                float edge = smoothstep(.27,.84,abs(i.eye.x));
                float v = h * 4.1 - u * 3 - t * .15 + .13 * sin(TWO_PI*u - h*6 - t);
                float x = u * 2 - t * .49;
                float brush = SAMPLE_TEXTURE2D(_Streak,sampler_Streak,float2(x,frac(v))).a;
                float strand = SAMPLE_TEXTURE2D(_Streak,sampler_Streak,float2(x*1.5,frac(v+u-h+.51))).a;
                float waves = .5 + .5 * sin(TWO_PI*v);
                float wisp = saturate(brush*.68 + strand*.43 + waves*.18);
                float ends = smoothstep(0,.17,h) * (1-smoothstep(.75,1,h));
                // Darker windward troughs separate the wet wall from bright ocean behind it.
                float curl = .5 + .5 * cos(TWO_PI * (v + .22));
                float body = (.23 + .45*wisp + .26*edge + .12*curl) * ends;
                half3 c = lerp(half3(.012,.15,.28),half3(.84,1,1),saturate(wisp * 1.1 + .11*edge - .21*curl));
                return half4(c, _Fade * visible * body);
            }
            ENDHLSL
        }
    }
}
