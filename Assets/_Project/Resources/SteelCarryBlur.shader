Shader "Hidden/Rubber/Steel Carry Blur"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float2 _Grip; // blend in/out, elapsed grip fraction

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 center = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float r = length(uv * 2.0 - 1.0);
                float edge = smoothstep(lerp(.74, .32, _Grip.y), 1.08, r) * _Grip.x;
                UNITY_BRANCH if (edge < .001) return center;

                // Two staggered rings, scaled to screen height. No smear across the reticle.
                float2 radius = float2(_ScreenParams.y / _ScreenParams.x, 1) *
                    (lerp(2.8, 6.5, _Grip.y) / 1080.0) * edge;
                static const float2 taps[6] = {
                    float2(.4, 0), float2(0, .4), float2(.48, .83),
                    float2(-.48, .83), float2(.94, .18), float2(.68, -.56)
                };
                half3 sum = center.rgb * 2;
                [unroll] for (int i = 0; i < 6; ++i)
                {
                    float2 delta = taps[i] * radius;
                    sum += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + delta).rgb;
                    sum += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - delta).rgb;
                }
                return half4(lerp(center.rgb, sum / 14, sqrt(edge)), center.a);
            }
            ENDHLSL
        }
    }
}
