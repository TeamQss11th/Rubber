Shader "Finduck/Moonflower Motes"
{
    Properties
    {
        _Intensity("Glow", Range(0,4)) = 1.55
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+15" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha One
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Intensity;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(float3 position : POSITION, half4 color : COLOR, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(position);
                o.position = TransformWorldToHClip(world);
                float d = distance(world, GetCameraPositionWS());
                o.color = color;
                o.color.a *= smoothstep(.45,1.6,d)*(1-smoothstep(12.,30.,d));
                o.uv = uv*2-1;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float r2 = dot(i.uv,i.uv);
                float core = exp2(-68*r2);
                float halo = saturate(exp2(-5.8*r2)-.018);
                half3 tint = lerp(i.color.rgb,1,.32*core);
                return half4(tint*_Intensity, i.color.a*(core+.22*halo));
            }
            ENDHLSL
        }
    }
}
