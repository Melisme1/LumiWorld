Shader "LumiWorld/VFX/StylizedStormCloud"
{
    Properties
    {
        _Belly ("Storm base", Color) = (.0863,.1686,.2667,1)
        _Crown ("Silver lining", Color) = (.6196,.8039,.9412,1)
        _Cryo ("Internal light", Color) = (.3686,.9216,1,1)
        _Flash ("Volley", Range(0,1)) = 0
        _Puffs ("Cloud wisps", Float) = 0
        _Upwind ("Upwind direction", Vector) = (1,0,0,0)
        [NoScaleOffset] _Billow ("Cloud detail", 2D) = "white" {}
        [NoScaleOffset] _Vapor ("Cloud edges", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+15" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Belly, _Crown, _Cryo;
                float4 _Upwind;
                float _Flash, _Puffs;
            CBUFFER_END
            TEXTURE2D(_Billow); SAMPLER(sampler_Billow);
            TEXTURE2D(_Vapor); SAMPLER(sampler_Vapor);

            struct Output
            {
                float4 position : SV_POSITION;
                float3 uv : TEXCOORD0;
                float3 local : TEXCOORD1;
                float4 info : TEXCOORD2;
            };

            Output vert(float3 p : POSITION, float2 uv : TEXCOORD0, float2 data : TEXCOORD1, half4 color : COLOR)
            {
                Output o;
                float t = _Time.y;
                float phase = data.y;
                float3 world;
                if (_Puffs > .5)
                {
                    float cycle = phase + t * .91;
                    p.xz += _Upwind.xz * (.22 + .53 * cos(phase) - .25 * sin(cycle));
                    p.xz += .15 * float2(sin(cycle), cos(cycle * .91));
                    p.y += .12 * sin(cycle * 1.6);
                    float size = data.x * (1 + .13 * sin(cycle * 1.74));
                    float3 offset = mul((float3x3)UNITY_MATRIX_I_V, float3((uv - .5) * size * float2(1.16,.85), 0));
                    world = TransformObjectToWorld(p) + offset;
                }
                else
                {
                    p.x += .085 * sin(t * 1.14 + p.y * 2);
                    world = TransformObjectToWorld(p);
                }
                o.position = TransformWorldToHClip(world);
                o.local = p;
                o.uv = float3(uv, phase);
                float3 delta = world - TransformObjectToWorld(float3(0,0,0));
                // Thin the near bank at orbital camera angles to preserve visibility below.
                float nearBank = dot(delta.xz, UNITY_MATRIX_V[2].xz);
                o.info = float4(delta.y, color.r, nearBank, dot(delta, UNITY_MATRIX_V[1].xyz));
                return o;
            }

            half4 frag(Output i) : SV_Target
            {
                float t = _Time.y;
                float2 light = i.local.xz - 1.32 * float2(sin(t * 3.3), cos(t * 2.6));
                float pulse = _Flash * exp(-dot(light,light) * .48);
                float fade = max(smoothstep(.15,1.58,i.info.z), 1 - smoothstep(-2.0,-.65,i.info.w));
                if (_Puffs < .5)
                {
                    float ao = saturate((i.info.y - .36) * 2);
                    return half4(lerp(_Belly.rgb, _Crown.rgb, .4 * ao) + _Cryo.rgb * pulse * .45, .17 * (1 - fade));
                }

                // Overlapping soft densities replace the hard outline of the shadow mesh.
                float2 q = i.uv.xy - .5;
                float phase = i.uv.z;
                float roll = .44 * sin(phase + t * .93) + phase;
                float2 rotated = float2(q.x * cos(roll) - q.y * sin(roll), dot(q, float2(sin(roll),cos(roll))));
                float noise = SAMPLE_TEXTURE2D(_Vapor, sampler_Vapor, .5 + rotated * .83).a;
                float2 drift = .033 * float2(sin(phase + t), cos(phase - t * .8));
                float shape = SAMPLE_TEXTURE2D(_Billow, sampler_Billow, .5 + rotated + drift).a;
                float density = shape * .76 + noise * .54;
                float coverage = smoothstep(.018, .69, density) * (1 - smoothstep(.105,.247,dot(q,q)));
                float loft = smoothstep(-.36, .91, i.info.x + q.y * .57 - q.x * .27);
                float scattering = saturate(loft * .73 + .14 * noise + .22 * shape);
                half3 rgb = lerp(_Belly.rgb, _Crown.rgb, scattering * scattering);
                rgb += half3(.29,.34,.4) * pow(loft, 3) * (1 - coverage * .73);
                rgb += _Cryo.rgb * pulse * (.29 + 1.19 * noise) * (1 - .53 * loft);
                return half4(rgb, coverage * .78 * (1 - .97 * fade));
            }
            ENDHLSL
        }
    }
}
