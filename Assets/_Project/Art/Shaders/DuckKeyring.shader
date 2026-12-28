Shader "Rubber/Duck Keyring"
{
    Properties
    {
        _MainTex("Face mask",2D)="white"{}
        _Tint("Glow",Color)=(1,.7,.2,1)
        [Enum(Body,0,Bill,1,Chain,2)] _Part("Part",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+420" "RenderType"="Opaque" }
        Pass
        {
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Part;
            CBUFFER_END
            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 profile : TEXCOORD2;
            };
            Output Vert(float3 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Output o;
                // DrawMesh supplies the local pendant pose. Map directly to a
                // quarter-screen-height square, independent of the player's camera.
                float3 p = mul(unity_ObjectToWorld, float4(position,1)).xyz;
                float2 xy = p.xy * (2 * .59 / .25) + float2(0, 1.04);
                #if UNITY_UV_STARTS_AT_TOP
                    xy.y = -xy.y;
                #endif
                #if UNITY_REVERSED_Z
                    float z = .5 - p.z;
                #else
                    float z = .5 + p.z;
                #endif
                o.pos = float4(xy, z, 1);
                o.uv = uv;
                o.normal = mul((float3x3)unity_ObjectToWorld,normal);
                o.profile = position.xz;
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                half3 n = normalize(i.normal);
                half3 v = half3(0,0,-1);
                half3 l = normalize(half3(-.55,.75,-.45));
                half fresnel = pow(1-saturate(dot(n,v)), 3);
                half shine = pow(saturate(dot(n,normalize(l+v))), 55);
                half light = saturate(dot(n,l)*.5+.5);
                if (_Part > 1.5)
                {
                    half band = pow(abs(dot(n,normalize(half3(.45,.8,.4)))), 5);
                    half3 gold = lerp(half3(.18,.071,.021), half3(1,.68,.25),light);
                    return half4(gold*(.38+band*1.55+fresnel) + 1.7*shine,1);
                }
                if (_Part > .5)
                    return half4(half3(1,.26,.038)*(.52+.72*light) + .3*shine,1);

                half3 face = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb;
                half3 glow = _Tint.rgb * (.47 + light*.96 + fresnel*.48);
                glow += .10*light*light + fresnel*.18 + shine*.55;
                // RD14 packs black gutters next to the neck and tail UVs. Only the
                // eye region on the original mesh should ever accept ink or catchlights.
                half eyes = smoothstep(.046,.06,i.profile.x) * smoothstep(.104,.112,i.profile.y);
                half ink = eyes * (1 - smoothstep(.15,.58,face.r-face.b));
                return half4(lerp(glow, face + .025*shine, ink),1);
            }
            ENDHLSL
        }
    }
}
