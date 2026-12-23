Shader "Finduck/Sunlit Sand"
{
    Properties
    {
        _BaseMap("Sand colour", 2D)="white"{}
        _BaseColor("Tint", Color)=(1,1,1,1)
        _Dunes("Ripple slopes RG, tone B, drift A", 2D)="gray"{}
        _Quartz("Grain slopes RG, tone B, sparkle A", 2D)="gray"{}
        _Relief("Ripple strength", Range(0,0.6))=.23
        _GrainStrength("Grain strength", Range(0,0.6))=.32
        _Sparkle("Sun glints", Range(0,2))=.65
        _Smoothness("Smoothness",Range(0,1))=.16
        [HideInInspector] _Cull("Cull",Float)=2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Dunes); SAMPLER(sampler_Dunes);
            TEXTURE2D(_Quartz); SAMPLER(sampler_Quartz);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Relief, _GrainStrength, _Sparkle, _Smoothness;
            CBUFFER_END
            struct V { float4 clipPos:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; };
            V Vert(float3 position:POSITION, half3 normal:NORMAL)
            {
                V o;
                o.world=TransformObjectToWorld(position);
                o.clipPos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(normal);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float2 p=GetAbsolutePositionWS(i.world).xz;
                half4 drift=SAMPLE_TEXTURE2D(_Dunes,sampler_Dunes,p*.037);
                float2 uv=p+ .34*(drift.ba-.5);
                half4 wave=SAMPLE_TEXTURE2D(_Dunes,sampler_Dunes,uv*.246);
                half4 grain=SAMPLE_TEXTURE2D(_Quartz,sampler_Quartz,p*1.64);
                float2 rotated=float2(.8*p.x-.6*p.y,.6*p.x+.8*p.y);
                half3 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p*.47).rgb;
                half3 broad=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,rotated*.153).rgb;
                half strength=smoothstep(.18,.78,drift.a);
                half2 slope=(wave.rg-.5)*_Relief*strength+(grain.rg-.5)*_GrainStrength;
                half3 n=normalize(i.normal);
                half3 detail=half3(slope.x,0,slope.y);
                InputData l=(InputData)0;
                l.positionWS=i.world;
                l.normalWS=normalize(n+detail-n*dot(n,detail));
                l.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.world);
                l.shadowCoord=TransformWorldToShadowCoord(i.world);
                l.bakedGI=SampleSH(l.normalWS);
                #if defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2)
                    l.bakedGI=SampleProbeVolumePixel(l.bakedGI,GetAbsolutePositionWS(i.world),l.normalWS,l.viewDirectionWS,i.clipPos.xy);
                #endif
                l.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clipPos);
                l.shadowMask=1;
                SurfaceData s=(SurfaceData)0;
                half tone=1+.22*(drift.b-.5)+.12*(wave.b-.5)*strength+.32*(grain.b-.5);
                s.albedo=saturate(lerp(base,broad,.38)*_BaseColor.rgb*tone*half3(1.04,1.06,1.1));
                s.alpha=1;
                s.occlusion=1;
                s.smoothness=_Smoothness;
                half4 col=UniversalFragmentPBR(l,s);
                Light sun=GetMainLight(l.shadowCoord);
                half3 facet=normalize(n+half3(grain.r-.5,0,grain.g-.5)*1.6);
                half glint=pow(saturate(dot(facet,SafeNormalize(sun.direction+l.viewDirectionWS))),96);
                col.rgb+=sun.color*(glint*smoothstep(.76,.96,grain.a)*_Sparkle*sun.shadowAttenuation*sun.distanceAttenuation*saturate(dot(n,sun.direction)));
                col.rgb=MixFog(col.rgb,ComputeFogFactor(TransformWorldToHClip(i.world).z));
                return col;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
