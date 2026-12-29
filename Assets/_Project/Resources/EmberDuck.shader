Shader "Hidden/Rubber/EmberDuck"
{
    Properties { [NoScaleOffset] _Flow("Turbulence", 3D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            Cull Back
            ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE3D(_Flow);
            SAMPLER(sampler_Flow);
            float3 _Drift;
            struct Varyings { float4 positionCS : SV_POSITION; float3 local : TEXCOORD0; };
            Varyings Vert(float3 position : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(position);
                o.local = position;
                return o;
            }

            // Average a thin luminous sheet over a ray segment. Point samples alone
            // produce visible rings when the flame grazes the head or wings.
            float SheetLight(float d, inout float previous)
            {
                float a = previous;
                previous = d;
                float delta = d - a;
                if (abs(delta) < .001) return exp2(-abs((a + d) * .5) * 242);
                float fa = sign(a) * (1 - exp2(-abs(a)*242));
                float fd = sign(d) * (1 - exp2(-abs(d)*242));
                return (fd - fa) / (167.7416 * delta);
            }

            // Shape the flame around the crown and back. Keep the bill and eyes clear.
            float Field(float3 p, float t, inout float previous, out float heat)
            {
                float3 uv = p * float3(1.54, .82, 1.38);
                uv.y -= t * .46;
                float4 eddy = SAMPLE_TEXTURE3D_LOD(_Flow, sampler_Flow, uv + float3(.056*t,0,0), 0) - .5;
                float4 curl = SAMPLE_TEXTURE3D_LOD(_Flow, sampler_Flow,
                    uv.zxy * 2.1 + eddy.yzx * .22 + float3(-.12*t,.13*t,.14*t), 0) - .5;
                float4 fine = SAMPLE_TEXTURE3D_LOD(_Flow, sampler_Flow,
                    uv.yzx * 4.7 + curl.xyz * .31 + eddy.zxy * .36, 0) - .5;
                float h = saturate((p.y - .055) * 2.4);
                float2 bent = p.xz + (eddy.xz + .35*curl.xz + .073*fine.xz) * (.034 + .19*h);
                float wings = length(bent * float2(.88,1)) - .106;
                float crown = length(bent - float2(0,.042)) - .059;
                float back = length((bent + float2(0,.078)) * float2(.86,1)) - .058;
                // Distance to a tapered, buckling reaction front, in metres.
                float wingHeight = p.y - .102;
                float headHeight = p.y - .224;
                float sheet = max(wings + .34*max(wingHeight,0), -wingHeight * .82);
                sheet = min(sheet, max(crown + .37*max(headHeight,0), -headHeight*.69));
                sheet = min(sheet, max(back + .34*max(p.y-.14,0), .10-p.y));
                float ripple = .069 * eddy.a + .021 * curl.a + .006 * fine.a;
                sheet += ripple * (.65 + 1.15*h);
                float turbulence = eddy.g + curl.r*.24 + fine.b*.08;
                heat = saturate(1.01 - h*.52 + turbulence*.61 - abs(sheet)*9);
                float fold = SheetLight(sheet, previous);
                float foot = smoothstep(.045,.12,p.y);
                float skirt = length((p.xz + .03*eddy.xz) * float2(1,.85)) - .112;
                float veil = exp2(-abs(skirt + .3*(p.y-.075) + .017*curl.x) * 222) *
                    (1-smoothstep(.07,.15,p.y)) * foot * smoothstep(-.16,.14,eddy.x);
                float core = saturate(-sheet * 45);
                float opacity = (fold + .05*core) * smoothstep(-.16, .16, turbulence + .133 - .24*h);
                float face = smoothstep(.026,.102,p.z) * (1-smoothstep(.205,.258,p.y));
                return (opacity * (1-face) * foot + .24*veil) * (1-smoothstep(.36,.46,p.y));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 eye = TransformWorldToObject(_WorldSpaceCameraPos);
                float3 dir = normalize(i.local - eye);
                float3 exitDist = (.5 - i.local * sign(dir)) / max(abs(dir), .00001);
                float end = min(exitDist.x, min(exitDist.y,exitDist.z));
                float depth = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS));
                float opaque = LinearEyeDepth(depth, _ZBufferParams);
                // Stop integration at the first solid surface, including the duck's own silhouette.
                float3 world = TransformObjectToWorld(i.local);
                float front = -TransformWorldToView(world).z;
                float cameraDistance = distance(world,_WorldSpaceCameraPos);
                end = min(end, (opaque-front) * cameraDistance / max(front,.001) / .58);
                if (end <= 0) discard;
                int steps = clamp((int)ceil(end * lerp(92, 27, smoothstep(1.5, 9, cameraDistance))), 5, 104);
                float stepLength = end / steps;
                float3 origin = i.local * .58 + float3(0,.264,0);
                float3 delta = dir * (.58 * stepLength);
                float3 p = origin + delta * .5;
                float3 radiance = 0;
                float transmission = 1;
                float previous = .07;
                [loop] for (int j=0;j<steps;j++,p+=delta)
                {
                    float3 q = p;
                    q.xz += _Drift.xz * saturate((q.y-.12)*3.3);
                    if (q.y < .045 || q.y > .50 || dot(q.xz,q.xz) > .044) continue;
                    float heat;
                    float density = Field(q,_Time.y,previous,heat);
                    float a = 1-exp2(-density * (stepLength * 24));
                    float3 color = lerp(float3(.82,.019,.001),float3(2.44,.29,.005),smoothstep(.23,.69,heat));
                    color = lerp(color,float3(3.4,1.60,.15),smoothstep(.61,.98,heat));
                    radiance += color * (a * transmission);
                    transmission *= 1-a;
                    if (transmission < .018) break;
                }
                return half4(radiance,1-transmission);
            }
            ENDHLSL
        }
    }
}
