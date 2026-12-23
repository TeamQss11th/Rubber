Shader "Rubber/Island Sky"
{
    Properties {
        _Solar("Orbit",Vector)=(-.88,.44,.17,0)
        _Light("Day, noon, radius, glow",Vector)=(1,0,.015,1)
    }
    SubShader {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Solar,_Light;
            CBUFFER_END
            struct Sky {float4 pos:SV_POSITION; float3 ray:TEXCOORD0;};
            Sky Vert(float4 p:POSITION) {
                Sky o; o.pos=TransformObjectToHClip(p.xyz);o.ray=p.xyz;return o;
            }
            float hash(float2 p) {
                float3 q=frac(p.xyx*float3(.1031,.103,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float noise(float2 p) {
                float2 i=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            float mist(float2 p) {
                return .55*noise(p)+.27*noise(p*2.13+7)+.13*noise(p*4.42)+.05*noise(p*9);
            }
            float cloudField(float2 p) {
                float2x2 turn=float2x2(1.67,-1.24,1.24,1.67);
                float sum=0, weight=.52;
                [unroll] for(int k=0;k<5;k++) {
                    sum+=noise(p)*weight;
                    p=mul(turn,p)+float2(13.7,5.3);
                    weight*=.49;
                }
                return sum;
            }
            float stars(float2 p) {
                float2 id=floor(p);
                float h=hash(id);
                float2 delta=frac(p)-.2-.6*float2(hash(id+9),hash(id-14));
                float aa=max(.012,length(fwidth(p))*.4);
                float luminosity=hash(id+35);
                float size=.018+.03*luminosity;
                return step(.968,h)*exp2(-dot(delta,delta)/(size*size+aa*aa))*size*size/(size*size+aa*aa)
                    *(.20+.72*luminosity)*(.92+.08*sin(luminosity*932+_Time.y*1.4));
            }
            half4 Frag(Sky i):SV_Target {
                float3 r=normalize(i.ray),s=_Solar.xyz;
                float day=_Light.x, high=_Light.y, radius=_Light.z;
                float h=max(0,r.y);
                float lowSun=1-smoothstep(.04,.52,s.y);
                radius*=1+.62*lowSun;
                float twilight=1-smoothstep(.01,.39,abs(s.y));
                float3 horizon=lerp(float3(.029,.052,.125),lerp(float3(1.12,.78,.68),float3(.74,1.03,1.21),high),day);
                float3 top=lerp(float3(.002,.005,.028),lerp(float3(.065,.31,.62),float3(.048,.39,.72),high),day);
                float3 col=lerp(horizon,top,1-exp2(-h*lerp(6,9,high)));
                float sunD=length(r-s),moonD=length(r+s);
                float facing=saturate(dot(r,s));
                float3 gold=lerp(float3(1,.33,.11),float3(1,.82,.49),smoothstep(.01,.45,s.y));
                gold=lerp(gold,float3(1,.95,.81),high);
                float3 dusk=lerp(float3(1,.26,.12),float3(1,.54,.29),_Solar.w);
                col=lerp(col,lerp(float3(.33,.12,.26),dusk,pow(facing,4)),twilight*exp2(-h*5)*day);
                float2 skyUV=r.xz/(1+h);
                float night=1-day;
                if(night>0) {
                    float band=exp2(-22*pow(abs(dot(r,float3(.7,.32,-.63))),2));
                    float dust=mist(skyUV*17);
                    float sparkle=stars(skyUV*74)+.27*stars(skyUV*112);
                    col+=night*smoothstep(.02,.35,h)*(float3(.025,.022,.068)*band*dust+
                        sparkle*lerp(float3(.49,.7,1),float3(1,.83,.61),dust)*(1+band));
                }
                float aa=max(.00015,fwidth(sunD)*.7);
                float x=sunD/radius;
                float disk=1-smoothstep(radius-aa,radius+aa,sunD);
                float limb=sqrt(saturate(1-x*x));
                float glow=.32*pow(facing,7)+.56*exp2(-sunD*14)+.85*exp2(-abs(x-1)*1.4);
                col+=gold*glow*_Light.w*day;
                float3 rim=lerp(float3(1.65,1.36,.88),float3(1.6,.56,.095),lowSun);
                float3 core=lerp(rim,float3(4,2.9,1.45),pow(limb,2.4));
                col=lerp(col,core,disk*smoothstep(-.008,.003,r.y));
                float3 moonTint=float3(.46,.69,1);
                float mr=.021;
                float edge=max(.0001,fwidth(moonD)*.7);
                float moon=1-smoothstep(mr-edge,mr+edge,moonD);
                float3 right=normalize(cross(float3(0,1,0),s));
                float2 q=float2(dot(r,right),dot(r,cross(s,right)))/mr;
                float mz=sqrt(saturate(1-dot(q,q)));
                float phase=smoothstep(-.06,.08,dot(float3(q,mz),float3(-.68,.28,.66)));
                float maria=smoothstep(.32,.68,mist(q*3.3+5));
                col+=night*moonTint*(.145*exp2(-moonD*11)+.35*exp2(-moonD*54));
                col=lerp(col,moonTint*(.105+phase*(1.65-.72*maria)*(.65+.55*mz)),moon*night);
                // Intersect a curved cloud layer to avoid radial streaks at the horizon.
                float2 p=r.xz*3.1/(h+sqrt(h*h+.115)) + _Time.y*float2(.004,.0013);
                float2 warp=float2(noise(p*.83),noise(p*.83+17.4))-.5;
                float density=cloudField(p*1.7+warp*.86);
                float detail=cloudField(p*4.8+warp+_Time.y*.0015);
                float mass=density+.25*(detail-.5);
                float clouds=smoothstep(.475,.71,mass)*smoothstep(.005,.135,h);
                float edgeLight=(1-smoothstep(.52,.7,mass))*(.4+.6*detail);
                float3 shadow=lerp(float3(.026,.038,.087),float3(.42,.56,.76),high);
                float3 lit=lerp(float3(.71,.53,.56),float3(.98,1,1),high)+gold*facing*.57;
                float3 cloudLight=lerp(float3(.019,.026,.066)+moonTint*(.015+.15*exp2(-moonD*5))*(.4+edgeLight),
                    lerp(shadow,lit,saturate(.64+edgeLight*.7+detail*.16)),day);
                col=lerp(col,cloudLight,clouds*lerp(.77,.68,day));
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}
