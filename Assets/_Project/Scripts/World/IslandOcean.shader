Shader "Rubber/Island Ocean"
{
    Properties
    {
        _ShallowColor("Coastal water", Color) = (.12,.68,.78,1)
        _DeepColor("Open sea", Color) = (.045,.32,.61,1)
        _FoamColor("Foam", Color) = (.84,.97,1,1)
        _CoastMap("Coast distance",2D)="white"{}
        _CoastBounds("Coast bounds",Vector)=(-100,-90,200,220)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_CoastMap); SAMPLER(sampler_CoastMap);
            CBUFFER_START(UnityPerMaterial)
            half4 _ShallowColor, _DeepColor, _FoamColor;
            float4 _CoastBounds;
            CBUFFER_END
            float _IslandNight;
            float3 _IslandMoon;
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; half fog : TEXCOORD1; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.world.xz;
                float t = _Time.y;
                // The outline is baked once in the editor: one lookup instead of a per-pixel spline loop.
                float2 coastUV=(p-_CoastBounds.xy)/_CoastBounds.zw;
                float coast=SAMPLE_TEXTURE2D(_CoastMap,sampler_CoastMap,saturate(coastUV)).r;
                coast+=length((coastUV-saturate(coastUV))*_CoastBounds.zw);
                float2 ripplePhase=float2(p.x*.71+p.y*.39+t*.8,p.y*1.12-p.x*.23-t*.55);
                float2 rippleFootprint=fwidth(ripplePhase);
                float ripples=sin(ripplePhase.x)*sin(ripplePhase.y)*exp2(-dot(rippleFootprint,rippleFootprint));
                half3 color = lerp(_ShallowColor.rgb,_DeepColor.rgb,saturate(coast/55));
                color += ripples*.025;
                float phase = coast*4-t*1.5+sin(p.x*.65+p.y*.43)*.6;
                float aa = max(fwidth(phase),.06);
                float foam = smoothstep(.82-aa,.94+aa,sin(phase));
                foam *= (1-smoothstep(.4,3.4,coast))*step(0,coast);
                float2 glintPhase=float2(p.x*.48+p.y*.85+t*.55,p.x*.13-p.y*.57-t*.35);
                float2 glintFootprint=fwidth(glintPhase);
                float2 glintWaves=sin(glintPhase)*exp2(-glintFootprint*glintFootprint);
                float streak=glintWaves.x+glintWaves.y;
                float glintAA=max(fwidth(streak),.03);
                float glints=smoothstep(1.86-glintAA,1.99+glintAA,streak)*.18;
                color = lerp(color,_FoamColor.rgb,saturate(foam*.8+glints));
                float3 reflected=reflect(normalize(i.world-GetCameraPositionWS()),float3(0,1,0));
                float alignment=saturate(dot(reflected,_IslandMoon));
                half3 nightSea=max(color,0)*half3(.045,.064,.115)+half3(.002,.005,.016);
                nightSea+=half3(.23,.45,.78)*pow(alignment,55)*(.12+saturate(streak*.55+ripples));
                color=lerp(color,nightSea,_IslandNight);
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
    }
}
