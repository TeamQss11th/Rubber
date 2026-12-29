Shader "Rubber/Meadow Wildflowers"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Flow, _Waves, _Trail[9];
                float _Wind, _Radius, _FlowerEnd;
            CBUFFER_END
            #define MEADOW_NO_BLADE_PALETTE
            #include "Assets/_Project/GrassTest/MeadowAppearance.hlsl"

            struct V { float4 clip : SV_POSITION; float3 world : TEXCOORD0; half4 tint : COLOR; };
            V Vert(float3 p : POSITION, float4 anchor : TEXCOORD0, half4 tint : COLOR)
            {
                float3 root=anchor.xyz;
                float t=anchor.w;
                // A whole bloom follows the stem tip, so its petals never shear apart.
                float flutter=sin(dot(root.xz,float2(2,3))-_Waves.w)*_Waves.z;
                float2 bend=_Wind*(_Flow.xy*(.025+.13*MeadowGust(root.xz))
                    +float2(-_Flow.y,_Flow.x)*(.012*flutter));
                float push=0;
                float2 away=0;
                [unroll] for (int j=0;j<9;j++)
                {
                    float2 delta=root.xz-_Trail[j].xy;
                    float amount=_Trail[j].z*(1-smoothstep(.1,_Radius,length(delta)));
                    if (amount>push) { push=amount; away=delta; }
                }
                bend=lerp(bend,.34*away*rsqrt(.001+dot(away,away)),push);
                // Interpolate the displacement between stem rings, including leaf attachments.
                float weight=max(.5*t,1.5*t-.5);
                p.xz+=bend*weight;
                p.y-=weight*min(.29,dot(bend,bend)+.13*push);
                float d=distance(GetCameraPositionWS(),root);
                float keep=1-smoothstep(_FlowerEnd*(.58+.18*MeadowHash(root.xz)),_FlowerEnd,d);
                p=lerp(root,p,keep);
                V o;
                o.clip=TransformWorldToHClip(p);
                o.world=p;
                o.tint=half4(tint.rgb,t);
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                return half4(i.tint.rgb*MeadowLighting(i.world,i.tint.a),1);
            }
            ENDHLSL
        }
    }
}
