Shader "LumiWorld/SolumbraShift"
{
    Properties { _MainTex("Celestial jewels",2D)="white"{} }
    SubShader
    {
        Tags { "Queue"="Transparent+130" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float _Day, _Age, _Aspect;
            struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Output vert(float3 v:POSITION,float2 uv:TEXCOORD0)
            {
                Output o;
                o.pos=TransformObjectToHClip(v);
                o.uv=uv;
                return o;
            }
            float2 rotate(float2 p,float a)
            {
                float s,c;
                sincos(a,s,c);
                return float2(c*p.x-s*p.y,s*p.x+c*p.y);
            }
            half4 jewel(float2 p,float2 tile)
            {
                float2 uv=p+.5;
                half4 col=SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,(clamp(uv,.008,.992)+tile)*.5,0);
                col.a*=1-smoothstep(.478,.495,max(abs(p.x),abs(p.y)));
                col.rgb*=col.a;
                return col;
            }
            half4 over(half4 a,half4 b) { return a+b*(1-a.a); }
            float spot(float2 p,float sharpness) { return exp2(-dot(p,p)*sharpness); }

            half4 frag(Output i):SV_Target
            {
                float t=_Age;
                float enter=smoothstep(0,.25,t), leave=smoothstep(1.21,1.60,t);
                float peak=exp2(-220*(t-.8)*(t-.8));
                float night=lerp(_Day,1-_Day,smoothstep(.39,.90,t));
                float2 p=(i.uv-.5)*float2(_Aspect,1)/min(1,_Aspect*1.33);
                p.y+=.21*(1-enter)-.18*leave-.014*sin(13*t)*(1-smoothstep(.2,.5,t));
                p/=.48+.52*enter+.065*sin(10*t)*enter+.09*peak-.47*leave;
                float3 gold=float3(1,.46,.09), blue=float3(.25,.44,1);
                float3 hue=lerp(gold,blue,night);
                half4 col=half4(.006,.009,.031,.34);
                col=over(half4(.012,.014,.049,.78)*spot(p,9),col);
                col.rgb+=hue*(.26*spot(p,49)+.044*spot(p,10));
                // Ribbons carrying the daylight out and pulling starlight back in.
                float flow=lerp(t,1.55-t,_Day);
                float2 q=rotate(p,-.55);
                float belt=exp2(-12*(q.x-1.1*(flow-.62))*(q.x-1.1*(flow-.62)));
                float y=q.y-.067*sin(8*q.x-4*flow)-.012*sin(14*q.x+flow*5);
                float mist=exp2(-100*y*y);
                float lineA=y+.038*sin(10*q.x+flow*7);
                float lineB=y-.021*sin(23*q.x-flow*6);
                float silk=mist*(.31+.12*sin(37*y+flow*14+sin(q.x*18)))+
                    .16*exp2(-6800*lineA*lineA)+.09*exp2(-14300*lineB*lineB);
                col=over(half4(.064,.047,.19,.67)*mist*belt,col);
                col.rgb+=lerp(float3(.22,.26,.76),gold,_Day)*silk*belt;
                if(abs(p.x)<.65 && abs(p.y)<.65)
                {
                    [unroll] for(int k=0;k<8;k++)
                    {
                        float a=k*.785398+.14*sin(t*4);
                        float u=lerp(smoothstep(.25+.034*k,.68+.031*k,t),
                            1-smoothstep(.64+.03*k,.96+.036*k,t),_Day);
                        float2 r=rotate(float2(0,.143+.02*peak),a+u*.72);
                        r+=lerp(float2(.36,.23+.09*sin(a)), -r,_Day)*u*u;
                        float2 ray=rotate(p-r,-a-2*u);
                        ray/=float2(.124,.096)*(.99-.88*u);
                        half4 petal=jewel(ray,float2(0,0))*(1-smoothstep(.38,1,u));
                        col=over(petal,col);
                        col.rgb+=gold*spot(p-r,1850)*(.21+u)*(1-u);
                    }
                    // Eclipse mask eats into the pearl along the concave edge of the painted moon.
                    float size=.219+.118*night;
                    float2 local=p/size;
                    half4 sun=jewel(local-float2(0,.019),float2(0,1));
                    half4 moon=jewel(local-float2(0,.024),float2(1,1));
                    float d=length(local-float2(.177,.134))-.31*night;
                    float shadow=smoothstep(.015,.09,d);
                    sun*=lerp(1,shadow,smoothstep(.01,.36,night));
                    float reveal=smoothstep(.42,.97,night);
                    half4 body=lerp(sun,moon,reveal);
                    body.rgb+=body.a*(gold*exp2(-800*d*d)*sin(night*3.14159)
                        +.46*exp2(-650*pow(abs(local.x-.46*local.y+1.5-1.37*t),2)));
                    col=over(body,col);
                    float2 starPos=lerp(float2(.018,.133),float2(.055,.042),smoothstep(.8,1.19,t));
                    if(_Day>.5) starPos=float2(.055,.042)*(1-smoothstep(.29,.76,t));
                    float2 s=p-starPos;
                    float star=lerp(smoothstep(.52,.78,t),1-smoothstep(.81,.96,t),_Day);
                    col=over(jewel(s/(.057+.102*peak),float2(1,0))*star,col);
                    col.rgb+=float3(1,.74,.36)*(spot(s,630)*peak+.32*spot(s,2300)*star);
                    [unroll] for(int j=0;j<16;j++)
                    {
                        float seed=frac(j*1.324718+.173);
                        float scatter=frac(j*j*.13317+.351);
                        float u=saturate((flow-.32-seed*.32)*1.57);
                        float2 pt=rotate(float2(0,.094+.072*scatter+u*(.05+.21*seed)),j*2.4+u*.78+scatter*.53);
                        pt+=float2(.135,.143)*u*u;
                        float blink=sin(3.14159*u);
                        float2 b=(p-pt)*(1.06+2.35*scatter);
                        col.rgb+=blink*lerp(gold,float3(.75,.81,1),seed)*
                            (spot(b,19900)+spot(b*float2(.35,2),14500)+spot(b*float2(2,.35),14500));
                    }
                }
                float2 streak=p-lerp(float2(.018,.133),float2(0,0),_Day);
                col.rgb+=float3(1,.68,.29)*peak*exp2(-13*streak.x*streak.x-420*abs(streak.y));
                return col*smoothstep(0,.15,t)*(1-leave);
            }
            ENDHLSL
        }
    }
}

