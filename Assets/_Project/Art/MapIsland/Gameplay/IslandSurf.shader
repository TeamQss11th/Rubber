Shader "Finduck/Island Surf"
{
    Properties
    {
        _Surf("Wave slopes RG, swell B, foam A",2D)="gray"{}
        _Lagoon("Lagoon",Color)=(.08,.75,.76,1)
        _Ocean("Open ocean",Color)=(.028,.29,.51,1)
        _Runup("Shore amplitude (m)",Range(0,.35))=.205
        _Period("Wave period (s)",Range(3,14))=6.8
        _Chop("Ripple strength",Range(0,.6))=.25
        _Foam("Foam strength",Range(0,1))=.86
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-15" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_Surf); SAMPLER(sampler_Surf);
            CBUFFER_START(UnityPerMaterial)
                half4 _Lagoon, _Ocean;
                float _Runup, _Period, _Chop, _Foam;
            CBUFFER_END
            float _IslandNight;
            float3 _IslandMoon;
            struct V { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float3 surf:TEXCOORD1; half3 slopeFog:TEXCOORD2; };
            V Vert(float3 vertex:POSITION,float2 uv:TEXCOORD0)
            {
                V o;
                float3 w=TransformObjectToWorld(vertex);
                float2 p=w.xz;
                // Mesh UV.x is signed distance in metres, positive out to sea.
                float d=uv.x, t=_Time.y*6.283185/max(_Period,1);
                float phase=t+.48*d+.43*sin(dot(p,float2(.16,.11))+t*.28);
                float wave=sin(phase)*.78+.22*sin(1.41*t+.57*d+p.y*.09);
                float swell=.17*sin(dot(p,float2(.21,.14))+t)+.081*sin(dot(p,float2(-.32,.24))+1.34*t);
                float dy=lerp(_Runup*wave,swell,smoothstep(4,20,d));
                w.y+=dy*(1-smoothstep(88,138,length(p)));
                o.pos=TransformWorldToHClip(w);
                o.world=w;
                half2 tilt=.18*float2(cos(.21*p.x+.14*p.y+_Time.y*.924),cos(-.32*p.x+.24*p.y+_Time.y*1.24));
                o.slopeFog=half3(tilt*(1-smoothstep(40,110,d)),ComputeFogFactor(o.pos.z));
                o.surf=float3(d,wave,dy);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float2 p=i.world.xz;
                // The sea plane extends inland. Keep it out of both descending grotto passages.
                float2 garden=p-float2(-24,73.5);
                float2 coast=p-float2(-29,-45);
                clip(min(dot(garden,garden),dot(coast,coast))-81.0);
                float t=_Time.y;
                float d=i.surf.x;
                float2 q=float2(.8*p.x+.6*p.y,-.6*p.x+.8*p.y);
                half4 a=SAMPLE_TEXTURE2D(_Surf,sampler_Surf,p*.072+float2(.021,-.012)*t);
                // Fade out small waves before skipping the finer texture reads.
                float2 buv=q*.183+float2(-.031,.019)*t+(a.ba-.5)*.036;
                float2 bx=ddx(buv), by=ddy(buv), cx=ddx(p)*.54, cy=ddy(p)*.54;
                half4 b=.5, c=.5;
                UNITY_BRANCH if(d<62)
                    b=lerp(SAMPLE_TEXTURE2D_GRAD(_Surf,sampler_Surf,buv,bx,by),.5,smoothstep(32,62,d));
                UNITY_BRANCH if(d<24)
                    c=lerp(SAMPLE_TEXTURE2D_GRAD(_Surf,sampler_Surf,p*.54+float2(.04,.027)*t,cx,cy),.5,smoothstep(12,24,d));
                half2 slope=(a.rg-.5)+(b.rg-.5)*.68+(c.rg-.5)*.35+i.slopeFog.xy;
                half3 n=normalize(half3(slope.x*_Chop,1,slope.y*_Chop));
                float3 view=GetWorldSpaceNormalizeViewDir(i.world);
                float2 uv=GetNormalizedScreenSpaceUV(i.pos);
                float offshore=smoothstep(1,29,d+(a.b-.5)*5);
                half3 body=lerp(_Lagoon.rgb,_Ocean.rgb,offshore);
                body*=.92+.16*a.b+.09*(b.b-.5);
                Light sun=GetMainLight();
                UNITY_BRANCH if(d<48)
                    sun.shadowAttenuation=lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(i.world)),1,smoothstep(32,48,d));
                half3 direct=sun.color*sun.shadowAttenuation*sun.distanceAttenuation;
                half3 light=lerp(half3(.43,.49,.56),half3(.025,.05,.12),_IslandNight)+direct*.48;
                half3 reflected=reflect(-view,n);
                half fresnel=.035+.46*pow(1-saturate(dot(n,view)),4);
                half3 sky=GlossyEnvironmentReflection(reflected,i.world,.19,1,uv);
                half3 color=lerp(body*light,sky,fresnel);
                half align=saturate(dot(reflected,sun.direction));
                half moon=saturate(dot(reflected,_IslandMoon));
                color+=direct*(pow(align,110)*.24+pow(align,1200)*2.9);
                UNITY_BRANCH if(_IslandNight>0) color+=_IslandNight*half3(.32,.54,.9)*(pow(moon,90)*.23+pow(moon,800));
                // Only the shore needs scene depth, transparent swash and breaking foam.
                half alpha=1;
                UNITY_BRANCH if(d<10)
                {
                    float raw=SampleSceneDepth(uv);
                    float depth=max(0,(LinearEyeDepth(raw,_ZBufferParams)+TransformWorldToView(i.world).z)*max(.03,view.y)/max(.1,dot(view,UNITY_MATRIX_V[2].xyz)));
                    // Missing seabed or depth texture: approximate the nearshore slope.
                    float estimate=max(0,d*.116+i.surf.z);
                    if(raw<=.000001 || raw>=.999999) depth=estimate;
                    float shoreline=1-smoothstep(.6,3.9,d+.7*(a.b-.5));
                    float coverage=lerp(1,saturate(.04+min(depth,estimate+.09)*.93),shoreline);
                    // Broken swash follows the true intersection. A second crest rolls shoreward.
                    float broken=(a.b+b.b+c.b)/3;
                    float edge=(1-smoothstep(.008,.042+.14*broken,depth))*smoothstep(0,.018,depth);
                    float lace=saturate(b.a*.7+c.a*.52+broken*.66);
                    float crest=smoothstep(.59,.94,i.surf.y+.36*(broken-.5))*smoothstep(0,2,d)*(1-smoothstep(3,10,d));
                    half foam=saturate(edge*(.13+lace*.85)+crest*lace)*_Foam;
                    color=lerp(color,light*half3(.92,1,1),foam);
                    alpha=saturate(coverage+fresnel*(1-coverage)+foam);
                }
                return half4(MixFog(color,i.slopeFog.z),alpha);
            }
            ENDHLSL
        }
    }
}
