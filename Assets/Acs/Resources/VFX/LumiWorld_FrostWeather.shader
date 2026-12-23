Shader "LumiWorld/VFX/FrostWeather"
{
    Properties
    {
        _MainTex ("Painted texture", 2D) = "white" {}
        _Mode ("Ice, ruins, atlas, vapor, wake", Float) = 0
        [Toggle] _Depth ("Write depth", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+17" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite [_Depth]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Mode;
                float _Depth;
            CBUFFER_END
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            struct Output
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 view : TEXCOORD1;
                float3 normal : TEXCOORD2;
                half4 tint : COLOR;
                float3 local : TEXCOORD3;
            };

            Output vert(float3 p : POSITION, float3 n : NORMAL, half4 color : COLOR, float2 uv : TEXCOORD0)
            {
                Output o;
                float3 world = TransformObjectToWorld(p);
                o.position = TransformWorldToHClip(world);
                o.view = GetWorldSpaceViewDir(world);
                o.normal = TransformObjectToWorldNormal(n);
                o.tint = color;
                o.local = p;
                o.uv = uv;
                return o;
            }

            half4 frag(Output i) : SV_Target
            {
                if (_Mode < 2)
                {
                    half3 n = normalize(i.normal);
                    half3 v = normalize(i.view);
                    half3 l = normalize(half3(-.52,.8,-.35));
                    half edge = pow(1 - saturate(dot(v,n)), 2.6);
                    half highlight = pow(saturate(dot(n,normalize(v+l))), 24);
                    half diffuse = saturate(dot(n,l) * .54 + .46);
                    half3 facet = lerp(half3(.008,.076,.26), half3(.64,.94,1), diffuse * diffuse);
                    if (_Mode == 1)
                    {
                        half ao = saturate((i.tint.r - .35) * 2.6);
                        float2 uv = .5 + i.local.xz * .53 + i.local.y * float2(.16,.29);
                        float cracks = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a;
                        float frost = smoothstep(.11,.42,i.local.y) * (.34 + cracks);
                        facet = lerp(half3(.003,.013,.052), half3(.043,.18,.38), diffuse * ao);
                        facet += half3(.19,.49,.62) * (frost * .39 + cracks * cracks * .42);
                        edge *= .71;
                        highlight *= .49;
                    }
                    if (_Mode == 0)
                    {
                        float rim = smoothstep(.14, .86, edge);
                        facet = lerp(half3(.013,.11,.31), half3(.49,.94,1.15), smoothstep(.23,.81,diffuse));
                        return half4(facet + half3(.48,.83,1) * rim + highlight, 1);
                    }
                    return half4(facet + half3(.47,.81,1) * edge + highlight * .7, 1);
                }
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                if (_Mode == 4)
                {
                    float spine = 1 - smoothstep(.02,.45,abs(i.uv.y - .5));
                    float core = 1 - smoothstep(.04,.21,abs(i.uv.y - .5));
                    return half4(lerp(half3(.006,.136,.48),half3(.81,1,1.12),core),
                        saturate(.76 * tex.a + .9 * spine) * (1 - i.uv.x));
                }
                if (_Mode == 3)
                    return half4(i.tint.rgb * lerp(half3(.42,.66,.87), half3(.93,.98,1), tex.a), tex.a * i.tint.a);

                // Keep the painted silhouette while varying reflected light across moving flakes.
                float phase = dot(i.local, float3(2.3, 3.7, -1.4)) + _Time.y * 3.2;
                float glint = pow(saturate(.5 + .5 * sin(phase)), 6);
                float facet = saturate(tex.r * .72 + tex.a * .44);
                half3 snow = lerp(half3(.19,.54,.83), half3(.96,1,1), facet);
                return half4(i.tint.rgb * (snow + glint * .47), tex.a * i.tint.a * (.76 + .24 * glint));
            }
            ENDHLSL
        }
    }
}
