Shader "Rubber/Meadow"
{
 Properties
 {
    _Root("Root",Color)=(.14,.31,.075,1)
    _Tip("Tip",Color)=(.74,.88,.32,1)
    _DeepTip("Deep green",Color)=(.25,.63,.32,1)
    _DryTip("Sun-dried grass",Color)=(.76,.735,.34,1)
    _Variation("Colour variation",Range(0,1))=.92
    _HeightSpread("Height variation",Range(0,1))=.85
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
        float4 _DeepTip, _DryTip;
        float _Variation, _HeightSpread;
        float4 _Flow, _Waves;
        float4 _FadeRanges, _LodView;
        float _Wind, _Radius;
        CBUFFER_END
        float _IslandNight;
        float3 _IslandMoon;
        float4 _KeyringOrigin, _KeyringDirection, _KeyringRadiance;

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
        struct V { float4 clipPos:SV_POSITION; float3 world:TEXCOORD0; half4 color:COLOR; };
        V vert(float3 pos:POSITION,float3 uv:TEXCOORD0,float3 root:TEXCOORD1)
        {
            V o;
            float3 p=TransformObjectToWorld(pos);
            // Island preview meshes also carry roots, even with distance fading off.
            float2 x=any(root.xy!=0) ? root.xy : p.xz;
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
            // Keep the same palette and silhouette across LODs and wind phases.
            float meadow=noise(float2(x.x*.13+x.y*.09,x.y*.13-x.x*.09)+17.3);
            float vigor=smoothstep(.24,.76,meadow*.62+patchColor*.38);
            float2 blade=frac(seed*float2(73.37,157.63));
            float growth=lerp(.62,1.27,vigor)+.62*(blade.x-.5);
            float heightScale=lerp(1,growth,_HeightSpread);
            p.xz=x+(p.xz-x)*lerp(1,heightScale,.36);
            p.y+=uv.z*(heightScale-1);
            uv.z*=heightScale;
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
            float light=.83+.13*patchColor+.10*blade.x+.08*gust*_Wind;
            // Keep the broad colour gradient independent of the steeper height curve.
            float hue=saturate(.76*meadow+.24*patchColor+.12*(blade.y-.5));
            half3 tip=lerp(lerp(_DryTip.rgb,_Tip.rgb,hue),
                           lerp(_Tip.rgb,_DeepTip.rgb,hue),hue);
            half3 baseTint=_Root.rgb*lerp(half3(2.3,.88,.38),half3(.58,.72,.78),hue);
            half3 rootTint=lerp(_Root.rgb,baseTint,_Variation);
            o.color.rgb=lerp(rootTint,lerp(_Tip.rgb,tip,_Variation),t*(.48+.44*t))*light*(1-.57*push);
            o.color.a=t;
            if (_LodView.w>0) o.color.rgb=half3(saturate(lod*2),saturate(2-lod*2),0);
            return o;
        }
        half4 frag(V i):SV_Target
        {
            Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
            // IslandDayCycle sends the opposite of the solar direction, even before moonrise.
            // Only the western descent loses skylight early. Keep dawn and previews unchanged.
            half dusk=smoothstep(.58,.74,_IslandMoon.x)*(1-smoothstep(0,.68,-_IslandMoon.y));
            half3 sky=lerp(half3(.32,.38,.42),half3(.135,.12,.165),dusk);
            half3 fill=lerp(sky,half3(.018,.038,.093),_IslandNight);
            // Neighbouring blades screen low sunlight more at the roots than at the tips.
            half exposure=lerp(1,lerp(.32,.64,i.color.a),dusk*(1-_IslandNight));
            if (_KeyringRadiance.w > 0)
            {
                float3 d = i.world - _KeyringOrigin.xyz;
                float r2 = max(dot(d,d), .01);
                float cone = smoothstep(.743, .961, dot(d, _KeyringDirection.xyz) * rsqrt(r2));
                float fade = saturate(1 - r2 * _KeyringOrigin.w);
                fill += _KeyringRadiance.rgb * (.46 * cone * fade * fade / (1 + r2));
            }
            return half4(i.color.rgb*(fill+.72*exposure*sun.color*sun.shadowAttenuation),1);
        }
        ENDHLSL
    }
 }
}
