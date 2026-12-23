Shader "LumiWorld/VFX/Island12Weather"
{
    Properties
    {
        _MainTex ("Paint", 2D) = "white" {}
        _Cell ("Atlas rect", Vector) = (1,1,0,0)
        _Tint ("Color", Color) = (1,1,1,1)
        _Fade ("Fade", Float) = 1
        _Halo ("Lightning glow", Float) = 0
        _Dry ("Parched ground", Float) = 0
        _Wreck ("Wreckage", Float) = 0
        _Depth ("Write depth", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+14" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_Depth]
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Cell, _Tint;
                float _Fade, _Dry, _Halo, _Wreck;
                float _BaseY;
            CBUFFER_END
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float4 surface : TEXCOORD1; };
            Varyings vert(float3 pos : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR, float3 normal : NORMAL)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(pos);
                o.uv = uv;
                o.surface = float4(TransformObjectToWorldNormal(normal),TransformObjectToWorld(pos).y-_BaseY);
                o.color = color * _Tint;
                return o;
            }

            // Distance between the two nearest cell sites creates fine, branching fissures.
            float fissure(float2 p)
            {
                float2 nearest = 8;
                [unroll] for (int j = -1; j <= 1; ++j)
                [unroll] for (int k = -1; k <= 1; ++k)
                {
                    float2 q = float2(k,j);
                    float2 id = floor(p) + q;
                    float2 r = frac(sin(float2(dot(id,float2(14.6,61.2)),dot(id,float2(78.2,36.1)))) * 4375.1);
                    float2 d = q + .11 + .78*r - frac(p);
                    float sq = dot(d,d);
                    nearest = float2(min(nearest.x,sq),min(nearest.y,max(nearest.x,sq)));
                }
                return sqrt(nearest.y) - sqrt(nearest.x);
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (_Wreck > .5)
                {
                    float3 n = normalize(i.surface.xyz);
                    float light = saturate(dot(n, normalize(float3(-.42,1,.36))));
                    float h = i.surface.w;
                    float ao = saturate(i.color.r * i.color.r);
                    float pool = smoothstep(.90,.99,n.y) * (1-smoothstep(.07,.125,h));
                    half3 wood = lerp(half3(.105,.043,.016),half3(.43,.24,.105),ao);
                    half3 rubble = lerp(wood,half3(.19,.26,.31),smoothstep(.145,.23,h));
                    half3 mud = lerp(half3(.084,.051,.031),half3(.065,.19,.21),pool);
                    half3 c = lerp(mud,rubble,smoothstep(.084,.117,h));
                    c *= (.56+.64*light) * (.56+.64*ao);
                    return half4(c + half3(.26,.46,.5)*pow(light,25)*pool,1);
                }
                if (_Dry > .5)
                {
                    float2 p = i.uv * 5.35;
                    float c = fissure(p + .032 * sin(p.yx * 9) + .013 * sin(p * 27));
                    float edge = 1-smoothstep(.21,.49,length(i.uv-.5));
                    float seam = 1-smoothstep(.019,.048 + .35*fwidth(c),c);
                    return half4(lerp(half3(.98,.68,.26),half3(.105,.041,.012),seam),
                        edge * (.16 + .78*seam) * i.color.a);
                }
                if (_Halo > .5) i.color.a *= pow(saturate(1-abs(i.uv.y*2-1)),2);
                float2 uv = _Cell.zw + lerp(.004,.996,i.uv)*_Cell.xy;
                half4 tex = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
                return half4(tex.rgb * i.color.rgb, tex.a * i.color.a * _Fade);
            }
            ENDHLSL
        }
    }
}
