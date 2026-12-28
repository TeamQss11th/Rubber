Shader "Finduck/Grotto Spring"
{
    Properties { _Surf("Shore breakup",2D)="gray"{} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Assets/_Project/Art/Shaders/ShaderGraph/VillaPoolWater.hlsl"
            TEXTURE2D(_Surf);
            SAMPLER(sampler_Surf);
            struct V { float4 pos:SV_POSITION; float3 world:TEXCOORD0; half shelf:TEXCOORD1; float3 drop:TEXCOORD2; };
            V Vert(float3 p:POSITION,half4 color:COLOR,float4 spray:TEXCOORD1)
            {
                V o;
                o.world=TransformObjectToWorld(p);
                o.drop=0;
                if (spray.z>0)
                {
                    // Independent ballistic arcs launched from the nine falling streams.
                    float seed=spray.z;
                    float cycle=_Time.y*spray.w+seed;
                    float age=frac(cycle);
                    float angle=seed*29.73+floor(cycle)*2.4;
                    float2 dir=float2(cos(angle),sin(angle));
                    float size=frac(seed*6.17);
                    o.world.xz+=dir*age*(.38+.89*size);
                    o.world.y+=4.905*age*(1-age)/(spray.w*spray.w);
                    float2 quad=spray.xy*(.013+.025*size)*float2(1,1.25+abs(age-.5)*2);
                    o.world+=UNITY_MATRIX_V[0].xyz*quad.x+UNITY_MATRIX_V[1].xyz*quad.y;
                    o.drop=float3(spray.xy,.01+.88*sin(age*3.14159));
                }
                o.shelf=color.a;
                o.pos=TransformWorldToHClip(o.world);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                if(i.drop.z>0)
                    return half4(.73,1,.98,i.drop.z*(1-smoothstep(.1,1,dot(i.drop.xy,i.drop.xy))));
                float3 p=i.world, view=GetWorldSpaceNormalizeViewDir(p);
                float2 slope, floorXZ;
                float3 n, scene;
                float depth, t=_Time.y;
                VillaPoolRipples_float(p,.106,.5,slope,n);
                float2 d=p.xz-float2(-47.48,23.55);
                d.x-=d.y*.19;
                float r=length(float2(d.x,max(0,abs(d.y)-1.14)));
                float2 drift=VillaPoolPhaseNoise(p.xz*1.7+float2(.22,-.17)*t)-.5;
                float phase=length(d*float2(1,.65))*10.5-t*5+drift.x*1.5;
                slope+=d/max(.2,length(d))*.085*sin(phase)*exp(-r*.63);
                VillaPoolRefraction_float(p,slope,8,scene,depth,floorXZ);
                n=normalize(float3(slope.x,1,slope.y));
                float3 R=reflect(-view,n);
                half3 noise=SAMPLE_TEXTURE2D(_Surf,sampler_Surf,p.xz*.48+slope+t*.021).rgb;
                half fresnel=pow(1-saturate(dot(n,view)),4);
                float opticalDepth=depth*(1+2.7*(1-i.shelf))/max(.52,view.y);
                half3 transmission=exp(-opticalDepth*half3(3.9,1.7,1.2));
                half focused=VillaPoolCaustics(floorXZ*.86+drift*.12,depth,normalize(float3(-.3,1,.22)),.54);
                focused*=smoothstep(.18,.74,VillaPoolPhaseNoise(floorXZ*.51+t*.043).x);
                half3 pool=half3(.012,.255,.273)+half3(.03,.12,.1)*drift.x;
                half3 water=lerp(pool,scene+half3(.03,.13,.105),transmission);
                water+=half3(.16,.34,.29)*focused*exp(-opticalDepth*.72);
                half3 reflection=half3(.088,.185,.214)+half3(.24,.58,.53)
                    *pow(saturate(dot(R,normalize(float3(-.8,.45,.32)))),12);
                water=lerp(water,reflection,.14+.71*fresnel);
                half lace=1-smoothstep(.015,.11,depth+.098*(noise.g-.5)+.018*sin(t*1.8+p.z*3));
                half bubbles=SAMPLE_TEXTURE2D(_Surf,sampler_Surf,d*1.36+drift*.38-t*.24).g;
                half foam=1-smoothstep(.09,.86,r+.62*drift.y+.37*(bubbles-.5));
                half ring=smoothstep(.77,.995,cos(phase))*exp(-r*.72)*(.65+drift.y);
                water+=half3(.52,.84,.78)*(foam*(.54+bubbles)+.13*lace+.33*ring)
                       +half3(.19,.31,.28)*smoothstep(.118,.245,slope.x+slope.y);
                return half4(lerp(scene,water*.58,smoothstep(0,.055,depth)),1);
            }
            ENDHLSL
        }
    }
}
