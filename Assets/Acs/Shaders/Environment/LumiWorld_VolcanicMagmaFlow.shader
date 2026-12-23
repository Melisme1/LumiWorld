Shader "LumiWorld/Environment/VolcanicMagmaFlow"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo (Base Color)", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _LavaMask ("Lava Flow Mask (1=Magma, 0=Rock)", 2D) = "white" {}
        _EmissionMap ("Base Emission Map", 2D) = "black" {}

        [Header(Stylized Magma Thermal Palette)]
        _CrustColor ("Cooling Basalt Crust", Color) = (0.11, 0.06, 0.09, 1)
        _MagmaCoolColor ("Deep Crimson Slag", Color) = (0.78, 0.11, 0.03, 1)
        [HDR] _MagmaHotColor ("Molten Orange Stream (HDR)", Color) = (1.65, 0.44, 0.04, 1)
        [HDR] _MagmaCoreColor ("Golden Boiling Core (HDR)", Color) = (2.35, 1.35, 0.24, 1)
        _EmissionStrength ("Lava Brightness Multiplier", Range(0.3, 2.5)) = 1.05

        [Header(Voronoi Crust and Boiling Viscous Flow)]
        _FlowSpeed ("Magma Stream Speed", Range(0.0, 2.0)) = 0.24
        _PulseSpeed ("Thermal Heartbeat Speed", Range(0.0, 4.0)) = 1.10
        _PulseAmount ("Thermal Pulse Range", Range(0.0, 0.5)) = 0.14
        _VeinsScale ("Crust Cell Scale", Range(1.0, 16.0)) = 3.8
        _CrustCoverage ("Dark Crust Coverage", Range(0.0, 0.85)) = 0.44
        _BoilSpeed ("Boiling Bubble Speed", Range(0.0, 4.0)) = 1.35
        _WarpStrength ("Viscous Flow Warp", Range(0.0, 1.5)) = 0.48
        _VertexBoilAmp ("Crater Surface Boil Displacement", Range(0.0, 0.04)) = 0.008
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 tangentWS  : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);     SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);     SAMPLER(sampler_BumpMap);
            TEXTURE2D(_LavaMask);    SAMPLER(sampler_LavaMask);
            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _CrustColor;
                half4 _MagmaCoolColor;
                half4 _MagmaHotColor;
                half4 _MagmaCoreColor;
                float _EmissionStrength;
                float _FlowSpeed;
                float _PulseSpeed;
                float _PulseAmount;
                float _VeinsScale;
                float _CrustCoverage;
                float _BoilSpeed;
                float _WarpStrength;
                float _VertexBoilAmp;
            CBUFFER_END

            float2 Hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash22(i + float2(0.0, 0.0)).x;
                float b = Hash22(i + float2(1.0, 0.0)).x;
                float c = Hash22(i + float2(0.0, 1.0)).x;
                float d = Hash22(i + float2(1.0, 1.0)).x;
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm2(float2 p)
            {
                float v = 0.0;
                float a = 0.55;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                v += a * ValueNoise(p);
                p = mul(rot, p) * 2.04 + float2(13.7, 7.1);
                a *= 0.5;
                v += a * ValueNoise(p);
                return v;
            }

            // Inigo Quilez style Voronoi edge distance:
            // returns (F1 center dist, crisp edge dist to closest neighbor border, cell hash)
            float3 VoronoiCrust(float2 x, float time)
            {
                float2 n = floor(x);
                float2 f = frac(x);

                float2 mg = 0.0;
                float2 mr = 0.0;
                float md = 8.0;
                float cellHash = 0.0;

                [unroll]
                for (int j = -1; j <= 1; j++)
                {
                    [unroll]
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2((float)i, (float)j);
                        float2 o = Hash22(n + g);
                        float2 anim = 0.5 + 0.42 * sin(time * 0.65 + 6.2831853 * o);
                        float2 r = g + anim - f;
                        float d = dot(r, r);
                        if (d < md)
                        {
                            md = d;
                            mr = r;
                            mg = g;
                            cellHash = o.x;
                        }
                    }
                }

                // Second pass: exact perpendicular distance to Voronoi cell borders (sharp glowing magma seams!)
                float edgeDist = 8.0;
                [unroll]
                for (int j2 = -1; j2 <= 1; j2++)
                {
                    [unroll]
                    for (int i2 = -1; i2 <= 1; i2++)
                    {
                        float2 g = mg + float2((float)i2, (float)j2);
                        float2 o = Hash22(n + g);
                        float2 anim = 0.5 + 0.42 * sin(time * 0.65 + 6.2831853 * o);
                        float2 r = g + anim - f;
                        if (dot(mr - r, mr - r) > 0.0001)
                        {
                            float dEdge = dot(0.5 * (mr + r), normalize(r - mr));
                            edgeDist = min(edgeDist, dEdge);
                        }
                    }
                }

                return float3(sqrt(md), edgeDist, cellHash);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posOS = IN.positionOS.xyz;
                float3 posWS0 = TransformObjectToWorld(posOS);
                float3 nWS0 = TransformObjectToWorldNormal(IN.normalOS);

                // Subtle organic crater surface heave only on upward-facing magma pools
                float upMask = saturate((nWS0.y - 0.55) * 2.5);
                float heave = sin(posWS0.x * 5.2 + _Time.y * _BoilSpeed * 1.4) * cos(posWS0.z * 5.2 - _Time.y * _BoilSpeed * 1.1);
                posOS += IN.normalOS * (heave * _VertexBoilAmp * upMask);

                VertexPositionInputs pos = GetVertexPositionInputs(posOS);
                VertexNormalInputs norm = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = norm.normalWS;
                OUT.tangentWS = float4(norm.tangentWS, IN.tangentOS.w);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb;
                half lavaMask = SAMPLE_TEXTURE2D(_LavaMask, sampler_LavaMask, IN.uv).r;
                half3 emiTex = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb;

                float3 nTS = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv));
                float3 bitangentWS = cross(IN.normalWS, IN.tangentWS.xyz) * IN.tangentWS.w;
                float3 normalWS = normalize(nTS.x * IN.tangentWS.xyz + nTS.y * bitangentWS + nTS.z * normalize(IN.normalWS));

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                float ndl = saturate(dot(normalWS, mainLight.direction));
                half3 lightTerm = SampleSH(normalWS) + mainLight.color * (ndl * mainLight.shadowAttenuation * 0.78 + 0.24);
                half3 litRock = albedo * lightTerm;

                // Early-out quality path for pure non-lava basalt rock
                if (lavaMask < 0.01)
                {
                    return half4(MixFog(litRock, IN.fogFactor), 1.0);
                }

                float t = _Time.y;
                float upFactor = saturate((abs(normalize(IN.normalWS).y) - 0.35) * 1.8);

                // Dual-mode flow coordinates:
                // - Crater pool (horizontal): slow outward/swirling convection in world XZ
                // - Magma waterfall/streams (slopes): viscous downward flow along +Y offset (moves visually downward!)
                float2 poolCoord = IN.positionWS.xz * _VeinsScale;
                float2 slopeCoord = float2((IN.positionWS.x + IN.positionWS.z) * (_VeinsScale * 0.95), IN.positionWS.y * (_VeinsScale * 1.15) + t * _FlowSpeed * 2.2);
                float2 baseCoord = lerp(slopeCoord, poolCoord + float2(t * _FlowSpeed * 0.35, -t * _FlowSpeed * 0.22), upFactor);

                // Domain warping for viscous thick molten ribbons
                float2 warp = float2(
                    Fbm2(baseCoord * 0.55 + float2(t * _FlowSpeed * 0.45, -t * _FlowSpeed * 0.30)),
                    Fbm2(baseCoord * 0.55 + float2(-t * _FlowSpeed * 0.28 + 4.3, t * _FlowSpeed * 0.40 + 9.1))
                ) - 0.5;
                float2 warpedCoord = baseCoord + warp * (_WarpStrength * 2.2);

                // Voronoi cooling crust islands + sharp glowing molten cracks
                float3 vor = VoronoiCrust(warpedCoord, t * _BoilSpeed);
                float f1 = vor.x;
                float edgeDist = vor.y;
                float cellId = vor.z;

                // Secondary fine convection ripples inside the molten streams
                float streamNoise = Fbm2(warpedCoord * 1.65 - float2(0.0, t * _FlowSpeed * 1.1));

                // Separate cooling dark crust plates from glowing liquid cracks
                // Slopes keep slightly thinner crust so flowing lava rivers stay lively
                float crustThreshold = lerp(_CrustCoverage * 0.58, _CrustCoverage, upFactor);
                float crustMask = smoothstep(crustThreshold * 0.42, crustThreshold * 0.95 + 0.08, edgeDist);
                crustMask *= smoothstep(0.18, 0.85, 0.45 + 0.55 * cellId + (streamNoise - 0.5) * 0.35);

                // Boiling magma blister bubbles popping periodically in hot pools
                float bubblePhase = frac(t * (_BoilSpeed * 0.32) + cellId * 5.73);
                float bubbleRing = smoothstep(0.28, 0.06, abs(f1 - bubblePhase * 0.42)) * sin(bubblePhase * 3.14159265) * upFactor;
                float bubbleHeat = bubbleRing * (1.0 - crustMask * 0.75) * 0.75;

                // Crisp thermal gradient across cracks: deep crimson -> molten orange -> warm golden core
                float crackCore = 1.0 - smoothstep(0.0, 0.14, edgeDist);
                float crackMid  = 1.0 - smoothstep(0.04, 0.36, edgeDist);
                float heat = saturate(crackMid * 0.72 + crackCore * 0.55 + streamNoise * 0.24 + bubbleHeat);

                float pulse = 1.0 + sin(t * _PulseSpeed + cellId * 6.28318 + IN.positionWS.y * 1.8) * _PulseAmount;

                // Build stylized 4-band thermal magma color (NO pure white clipping!)
                half3 moltenCol = lerp(_MagmaCoolColor.rgb, _MagmaHotColor.rgb, smoothstep(0.15, 0.72, heat));
                moltenCol = lerp(moltenCol, _MagmaCoreColor.rgb, smoothstep(0.68, 0.98, heat));
                moltenCol *= (_EmissionStrength * pulse);

                // Soft shoulder compression to keep warm golden-orange readable under URP Bloom without blowing out white
                moltenCol = moltenCol / (1.0 + moltenCol * 0.22);

                // Dark cooling crust chunks still catch stylized sun lighting + faint red underside heat
                half3 crustCol = _CrustColor.rgb * (lightTerm * 1.15) + _MagmaCoolColor.rgb * (0.16 * (1.0 - crustMask));
                half3 finalMagma = lerp(moltenCol, crustCol, crustMask);

                // Subtle blend of authored emission map tint (clamped so it cannot clip white)
                half3 safeEmi = min(emiTex, half3(0.45, 0.28, 0.08)) * (0.35 * (1.0 - crustMask));

                half3 col = lerp(litRock, finalMagma + safeEmi, lavaMask);
                return half4(MixFog(col, IN.fogFactor), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct A { float4 p : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 c : SV_POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V ShadowVert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i,o); o.c = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(i.p.xyz), TransformObjectToWorldNormal(i.n), _LightDirection)); return o; }
            half4 ShadowFrag(V i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 c : SV_POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V DepthVert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i,o); o.c = TransformObjectToHClip(i.p.xyz); return o; }
            half DepthFrag(V i) : SV_Target { return i.c.z; }
            ENDHLSL
        }
    }
}
