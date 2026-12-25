Shader "Finduck/Moonflower Grotto"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Mineral grain", 2D) = "gray" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
        [Enum(Rock,0,Foliage,1,Spring,2,Waterfall,3)] _SurfaceKind("Surface",Float) = 0
        [HideInInspector] _Cull("Cull",Float) = 2
        [HideInInspector] _Cutoff("Cutoff",Float) = .5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _SurfaceKind;
            CBUFFER_END

            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 color : COLOR;
            };

            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, half4 color : COLOR)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position);
                o.clipPos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.color = color;
                return o;
            }

            half Grain(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).g;
            }

            float MineralHash(float3 p)
            {
                p = frac(p*.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x+p.y)*p.z);
            }

            float Weathering(float3 p)
            {
                float3 cell = floor(p);
                float3 f = frac(p);
                f = f*f*(3.-2.*f);
                float4 a = float4(MineralHash(cell), MineralHash(cell+float3(1,0,0)),
                                  MineralHash(cell+float3(0,1,0)), MineralHash(cell+float3(1,1,0)));
                cell.z += 1;
                float4 b = float4(MineralHash(cell), MineralHash(cell+float3(1,0,0)),
                                  MineralHash(cell+float3(0,1,0)), MineralHash(cell+float3(1,1,0)));
                float4 ab = lerp(a,b,f.z);
                float2 y = lerp(ab.xz,ab.yw,f.x);
                return lerp(y.x,y.y,f.y);
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 p = i.world;
                half3 n = normalize(i.normal) * IS_FRONT_VFACE(face,1,-1);
                half3 v = GetWorldSpaceNormalizeViewDir(p);
                half3 tint = i.color.rgb * _BaseColor.rgb;
                half glow = i.color.a;
                // Continuous chipped strata in world space, even on steep overhangs.
                half relief = 0;
                if (_SurfaceKind < .5)
                {
                    float3 rock = p * float3(.92,1.65,.88);
                    rock.y += .2*p.x - .16*p.z;
                    float stratum = Weathering(rock*.74);
                    float seam = abs(Weathering(rock*2.37+stratum*.67)-.52);
                    float chip = Weathering(rock*5.72+seam);
                    float height = stratum*.145 + seam*.085 + chip*.021;
                    float3 dx = ddx(p), dy = ddy(p);
                    float3 u = cross(dy,n), w = cross(n,dx);
                    float det = dot(dx,u);
                    float3 gradient = (ddx(height)*u + ddy(height)*w)*sign(det)/max(abs(det),1e-9);
                    n = normalize(n - gradient*lerp(.75,.31,saturate(n.y)));
                    relief = .28*(stratum-.5)+.28*(seam-.18)+.13*(chip-.5);
                }
                half3 bounce = half3(.21,.26,.325) + half3(.25,.21,.14)*saturate(dot(n,half3(-.43,.79,.44))+.1);
                half3 light = bounce;

                // Only reflected point lights reach the underground chamber.
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = p;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.clipPos);
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light l = GetAdditionalLight(lightIndex,p);
                        half lambert = saturate(dot(l.direction,n)*.71h+.29h);
                        light += l.color * min(.91h,l.distanceAttenuation)*lambert;
                    LIGHT_LOOP_END
                #endif

                // Roll off hotspots where the new ledges pass close to a lamp.
                half peak = max(light.r,max(light.g,light.b));
                light *= min(1., (1.22 + .34*max(0.,peak-1.22))/max(.01,peak));
                half3 rgb;
                if (_SurfaceKind < .5)
                {
                    half3 w = pow(abs(n),4);
                    w /= max(.001h,w.x+w.y+w.z);
                    float3 q = p*.32;
                    half grain = dot(w,half3(Grain(q.zy),Grain(q.xz),Grain(q.xy)));
                    half stain = Grain((p.xz+p.y*float2(.45,.78))*.064);
                    half variation = clamp(.56+1.06*grain+.47*stain+relief,.44,1.42);
                    rgb = tint * variation * (light + half3(.056,.055,.048));
                }
                else if (_SurfaceKind < 1.5)
                {
                    rgb = tint*(min(light,1.5h)+.13h+glow*1.48h);
                }
                else
                {
                    float time = _Time.y;
                    float2 uv = _SurfaceKind < 2.5 ? p.xz : float2(p.x+p.z*.42,p.y+time*1.35);
                    half wave = Grain(uv*float2(.42,1.35)+time*.048);
                    half crosswave = Grain(uv*float2(-.61,1.18)+float2(time*.05,-time*.09));
                    half sparkle = smoothstep(.54,.93,wave+crosswave);
                    float2 waveUV = p.xz + .35*float2(sin(2.81*p.z+time),cos(1.46*p.x-time*.44));
                    half glint = sin(9*waveUV.x+6*waveUV.y+time)+sin(12*waveUV.y-time*.4);
                    half ripple = smoothstep(1.69,1.97,glint)*smoothstep(.25,.81,sin(3*p.x+time+p.z));
                    half rings = sin(9*distance(p.xz,float2(-47.9,23.55))-time*2+1.7*sin(p.x*.86+p.z));
                    ripple += .36*smoothstep(.84,1,rings)*saturate(1-distance(p.xz,float2(-47.9,23.55))*.15);
                    half fresnel = pow(1-saturate(dot(v,n)),3);
                    rgb = tint*(.72+.20*light+.23*wave)+half3(.13,.26,.225)*(sparkle+.41*fresnel+.43*ripple);
                    if (_SurfaceKind > 2.5) rgb += half3(.085,.15,.15)*(.5+.5*sin(8*p.y+time*10+sin(p.z*31)));
                }
                half haze = smoothstep(9,69,distance(p,_WorldSpaceCameraPos.xyz));
                return half4(lerp(rgb,half3(.115,.217,.226),haze*.5),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
