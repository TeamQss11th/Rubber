Shader "Rubber/HeroMantle"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            // Screen blending keeps intersecting facets independent of draw order.
            Blend One OneMinusSrcColor
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Vertex { float3 position : POSITION; float2 uv : TEXCOORD0; };
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Output Vert(Vertex v)
            {
                Output o;
                o.position = TransformObjectToHClip(v.position);
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                float t = _Time.y;
                float phase = i.uv.y;
                if (i.uv.x > 1.5)
                {
                    float path = i.uv.x - 2;
                    float cycle = frac(t * .82 + phase);
                    float age = cycle - path * .26;
                    float head = smoothstep(0, .045, age) * (1 - smoothstep(.045, .15, age));
                    float tail = smoothstep(0, .08, age) * (1 - smoothstep(.1, .59, age));
                    half3 light = half3(1,.64,.08) * tail * .56 + half3(1,.94,.62) * head * .73;
                    return half4(saturate(light), 0);
                }
                // Move the light up the facets without swinging the tips.
                float h = i.uv.x;
                float flow = .5 + .5 * sin(9 * h - 6 * t + phase);
                float taper = 1 - smoothstep(.58 + .13 * flow, 1.04, h);
                half3 gold = lerp(half3(1,.46,.015), half3(1,.88,.23), flow);
                return half4(gold * (.25 + .24 * flow) * taper, 0);
            }
            ENDHLSL
        }
    }
}
