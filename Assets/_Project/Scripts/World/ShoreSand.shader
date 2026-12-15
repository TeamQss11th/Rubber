Shader "Rubber/Shore Sand"
{
    Properties
    {
        _BaseMap("Sand",2D)="white"{}
        _Tint("Tint",Color)=(.68,.68,.68,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            CBUFFER_END
            struct A { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct V { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; float edge:TEXCOORD1; half fog:TEXCOORD2; };
            V Vert(A i)
            {
                V o; o.world=TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS=TransformWorldToHClip(o.world);o.edge=i.uv.x;
                o.fog=ComputeFogFactor(o.positionCS.z);return o;
            }
            half4 Frag(V i):SV_Target
            {
                float2 p=i.world.xz;
                float width=1.55+.55*sin(p.x*.31+p.y*.23)+.35*sin(p.x*.83-p.y*.61);
                float fine=.1*sin(p.x*6.1+p.y*4.3)*sin(p.y*7.7-p.x*3.9);
                float alpha=1-smoothstep(width-.6,width+.6,i.edge+fine);
                half3 sand=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,p*.5).rgb*_Tint.rgb;
                Light sun=GetMainLight();
                half3 lighting=SampleSH(half3(0,1,0))+sun.color*saturate(sun.direction.y);
                return half4(MixFog(sand*lighting,i.fog),alpha);
            }
            ENDHLSL
        }
    }
}
