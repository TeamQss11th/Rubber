Shader "Rubber/Apricot Sky"
{
    Properties
    {
        [HDR] _Horizon("Horizon", Color) = (1.32,0.94,0.72,1)
        [HDR] _Zenith("Upper sky", Color) = (0.13,0.44,0.78,1)
        [HDR] _Glow("Sun haze", Color) = (1.4,0.72,0.38,1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Horizon, _Zenith, _Glow;
            CBUFFER_END
            struct Sky { float4 pos : SV_POSITION; float3 ray : TEXCOORD0; };
            Sky Vert(float4 vertex : POSITION)
            {
                Sky o;
                o.pos = TransformObjectToHClip(vertex.xyz);
                o.ray = vertex.xyz;
                return o;
            }
            half4 Frag(Sky i) : SV_Target
            {
                float3 ray = normalize(i.ray);
                float day = smoothstep(0.44,0.82,GetMainLight().direction.y);
                float h = 1 - exp2(-lerp(7.0,10.0,day) * max(0,ray.y));
                float sun = saturate(dot(ray, GetMainLight().direction));
                half3 horizon = lerp(_Horizon.rgb, half3(0.72,1.06,1.22), day);
                half3 col = lerp(horizon, _Zenith.rgb, h);
                col += _Glow.rgb * (0.46 * pow(sun, 6) + pow(sun, 180) + 5 * smoothstep(0.99984,0.99992,sun));
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}

