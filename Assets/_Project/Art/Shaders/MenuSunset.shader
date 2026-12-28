Shader "Finduck/MenuSunset"
{
    Properties { _MainTex("Villa", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Fit, _Duck;
            CBUFFER_END
            struct Varyings {
                float4 clip : SV_POSITION;
                float4 screen : TEXCOORD0;
                float3 world : TEXCOORD1;
            };
            Varyings Vert(float3 p : POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(p);
                o.clip = TransformWorldToHClip(o.world);
                o.screen = ComputeScreenPos(o.clip);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = (i.screen.xy/i.screen.w - .5)*_Fit.xy + .5;
                float gain = 1;
                if (abs(i.world.y-1.48)<.001 && i.screen.w < 35)
                {
                    float2 p = i.world.xz;
                    float t = _Duck.z;
                    float2 d = p - _Duck.xy;
                    float r = length(d);
                    float a = cos(dot(p,float2(2.1,3.4))-2.3*t);
                    float b = cos(dot(p,float2(-4.2,1.8))-2.8*t);
                    float chop = sin(dot(p,float2(7,8))+a-3.7*t);
                    float wake = sin(19*r-3.8*t)*exp(-1.9*r);
                    float2 slope = float2(.55*a-.62*b, .94*a+.37*b) + .23*chop + wake*d/max(r,.05);
                    uv += slope * float2(.0018,.0028) * saturate(11/i.screen.w);
                    gain += .035*chop + .046*a + .25*wake - .55*exp(-dot(d,d)*8);
                }
                half3 rgb = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).rgb;
                // The roof apex and treeline stay pinned to the baked camera plate.
                if (uv.y > .51)
                {
                    float roof = .84 - abs(uv.x-.634)*(uv.x < .634 ? 1.08 : .86);
                    float sky = smoothstep(max(.51,roof), max(.51,roof)+.085, uv.y);
                    sky *= smoothstep(0,.08,min(uv.x,1-uv.x));
                    float phase = frac(_Duck.z / 60);
                    float drift = .092 * sky * sky;
                    half3 west = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv-float2(phase*drift,0)).rgb;
                    half3 east = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv+float2((1-phase)*drift,0)).rgb;
                    rgb = lerp(west,east,smoothstep(0,1,phase));
                }
                // Keep the ivory wordmark and button labels readable over bright paving.
                float shade = 1-smoothstep(.22,.56,i.screen.x/i.screen.w);
                rgb *= gain * lerp(float3(.86,.9,.96),float3(.34,.41,.52),shade);
                return half4(rgb,1);
            }
            ENDHLSL
        }
    }
}
