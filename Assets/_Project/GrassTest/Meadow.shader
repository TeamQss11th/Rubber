Shader "Rubber/Meadow"
{
 Properties
 {
    _Root("Root",Color)=(.14,.31,.075,1)
    _Tip("Tip",Color)=(.74,.88,.32,1)
 }
 SubShader
 {
    Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
    Pass
    {
        Cull Off
        HLSLPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
        #pragma multi_compile_fragment _ _SHADOWS_SOFT
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Root, _Tip, _Trail[9];
        float4 _Flow, _Waves;
        float4 _FadeRanges, _LodView;
        float _Wind, _Radius;
        CBUFFER_END

        float hash(float2 p)
        {
            float3 q=frac(p.xyx*.1031);
            q+=dot(q,q.yzx+33.33);
            return frac((q.x+q.y)*q.z);
        }
        float noise(float2 p)
        {
            float2 i=floor(p), f=frac(p);
            f=f*f*(3-2*f);
            return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                        lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
        }
        struct V { float4 clipPos:SV_POSITION; float3 world:TEXCOORD0; half3 color:COLOR; };
        V vert(float3 pos:POSITION,float3 uv:TEXCOORD0,float3 root:TEXCOORD1)
        {
            V o;
            float3 p=TransformObjectToWorld(pos);
            float2 x=p.xz;
            float seed=uv.x, t=uv.y;
            float lod=0;
            if (_FadeRanges.w>0)
            {
                float2 range=lerp(_FadeRanges.xy,_FadeRanges.zw,root.z);
                float d=distance(GetCameraPositionWS(),float3(root.x,p.y-uv.z,root.y));
                float progress=saturate((d-range.x)/(range.y-range.x));
                float keep=1-smoothstep(seed*.42,seed*.42+.58,progress);
                lod=smoothstep(_LodView.x,_LodView.y,d);
                float width=1+1.32*lod+.55*smoothstep(_LodView.y,_LodView.z,d);
                p.xz=root.xy+(p.xz-root.xy)*(width*keep);
                p.y-=uv.z*(1-keep)*.55;
                uv.z*=lerp(.45,1,keep);
                x=root.xy;
            }
            float patchColor=noise(x*.54);
            float2 flow=(x-_Flow.zw)*_Waves.x;
            float gust=_Waves.y*smoothstep(.22,.83,noise(flow*float2(.65,.35))*.78+noise(flow*1.4)*.22);
            float2 lean=float2(cos(seed*6.28),sin(seed*6.28))*.26;
            float2 across=float2(-_Flow.y,_Flow.x);
            float flutter=.08*_Waves.z*sin(dot(x,float2(2,3))-_Waves.w+seed);
            lean+=_Wind*(_Flow.xy*(.1+.79*gust)+across*flutter);
            float push=0;
            float2 away=0;
            [unroll] for(int j=0;j<9;j++)
            {
                float2 d=x-_Trail[j].xy;
                float a=_Trail[j].z*(1-smoothstep(.1,_Radius,length(d)));
                if(a>push) { push=a; away=d; }
            }
            lean=lerp(lean,away*rsqrt(dot(away,away)+.001)*1.65,push);
            float2 bend=lean*t*rsqrt(1+dot(lean,lean)*.62);
            p.xz+=bend*uv.z;
            p.y-=uv.z*min(.9,dot(bend,bend)*.78+push*.24*t);
            o.world=p;
            o.clipPos=TransformWorldToHClip(p);
            float light=.54+.47*patchColor+.22*seed+.33*gust*_Wind;
            o.color=lerp(_Root.rgb,_Tip.rgb,t*(.48+.44*t))*light*(1-.57*push);
            o.color.b+=.028*(1-patchColor)*t;
            if (_LodView.w>0) o.color=half3(saturate(lod*2),saturate(2-lod*2),0);
            return o;
        }
        half4 frag(V i):SV_Target
        {
            Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
            return half4(i.color*(half3(.32,.38,.42)+.72*sun.color*sun.shadowAttenuation),1);
        }
        ENDHLSL
    }
 }
}
