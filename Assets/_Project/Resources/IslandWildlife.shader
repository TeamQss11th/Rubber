Shader "Rubber/Island Wildlife"
{
    Properties
    {
        [HideInInspector] _Glow ("Glow", Float) = 0
        [HideInInspector] _WriteDepth ("Write depth", Float) = 1
        [HideInInspector] _Dest ("Destination blend", Float) = 10
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite [_WriteDepth]
            Blend SrcAlpha [_Dest]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Glow, _WriteDepth, _Dest;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 uvFog : TEXCOORD1;
                half4 color : COLOR;
            };

            Varyings Vert(float3 p : POSITION, half4 tint : COLOR, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.world = TransformObjectToWorld(p);
                o.position = TransformWorldToHClip(o.world);
                o.uvFog = half3(uv, ComputeFogFactor(o.position.z));
                o.color = tint;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 c = i.color;
                if (_Glow > .5)
                {
                    half r2 = dot(i.uvFog.xy, i.uvFog.xy);
                    half core = exp2(-125 * r2);
                    c.rgb = (c.rgb + core * half3(.5, .65, .32)) * (core * 3.5 + .24 * exp2(-7 * r2));
                    return c;
                }
                // Soft light through the thin wings, with a darker underside against the sky.
                half3 n = SafeNormalize(cross(ddy(i.world), ddx(i.world)));
                half3 v = GetWorldSpaceNormalizeViewDir(i.world);
                n = dot(n,v) < 0 ? -n : n;
                Light sun = GetMainLight();
                half transmission = .15 + .48 * saturate(dot(n,sun.direction));
                half3 light = lerp(half3(.27,.31,.39),half3(.67,.69,.72),n.y*.5+.5);
                c.rgb *= light + sun.color * transmission;
                return half4(MixFog(c.rgb,i.uvFog.z),c.a);
            }
            ENDHLSL
        }
    }
}
