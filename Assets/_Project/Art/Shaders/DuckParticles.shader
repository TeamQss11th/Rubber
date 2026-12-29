Shader "Rubber/DuckParticles"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            half _HomecomingGlint;
            half _ThrusterGlow;
            struct Vertex { float3 position : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Output { float4 position : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Output Vert(Vertex v)
            {
                Output o;
                o.position = TransformObjectToHClip(v.position);
                o.color = v.color;
                o.uv = v.uv * 2 - 1;
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                half falloff = saturate(1 - dot(i.uv, i.uv));
                if (_HomecomingGlint > .5h)
                {
                    half2 p = abs(i.uv);
                    half star = saturate(1.5h - (p.x + p.y + 9.0h * p.x * p.y) * 1.6h);
                    half halo = falloff * falloff * .22h;
                    return half4(i.color.rgb * (1.0h + star), i.color.a * saturate(star + halo));
                }
                return half4(i.color.rgb * (1.0h + _ThrusterGlow * falloff * falloff),
                             i.color.a * falloff * falloff);
            }
            ENDHLSL
        }
    }
}
