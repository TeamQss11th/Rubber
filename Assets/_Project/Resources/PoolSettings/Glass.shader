Shader "Finduck/Settings Glass"
{
    Properties
    {
        [PerRendererData] _MainTex("Backdrop", 2D) = "black" {}
        _Size("Panel size", Vector) = (660,1040,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Size;
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 screen : TEXCOORD1;
                half4 color : COLOR;
            };
            Varyings vert(appdata_full v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.screen = ComputeScreenPos(o.pos);
                o.uv = v.texcoord.xy;
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = (i.uv - .5) * _Size.xy;
                float2 q = abs(p) - _Size.xy * .5 + 44;
                float distance = length(max(q,0)) + min(max(q.x,q.y),0) - 32;
                float aa = max(fwidth(distance), .5);
                float cover = 1 - smoothstep(-aa, aa, distance);
                float rim = 1 - smoothstep(.1, 1.8 + aa, abs(distance + .65));

                // Sample in screen space so the background stays put while the sheet slides.
                float2 uv = i.screen.xy / i.screen.w;
                float2 stepUV = float2(_ScreenParams.y / _ScreenParams.x, 1) * .016;
                uv += sign(p) * stepUV * .35 * exp(-abs(distance) * .22);
                half3 scene = 0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 tap = uv + float2(x,y)*stepUV;
                    scene += tex2Dlod(_MainTex, float4(tap,0,2)).rgb * ((x == 0 ? 2 : 1)*(y == 0 ? 2 : 1));
                }
                scene *= .0625;
                #ifdef UNITY_COLORSPACE_GAMMA
                    scene = GammaToLinearSpace(scene);
                #endif
                float light = saturate(.36 + .72*i.uv.y - .38*i.uv.x);
                half3 glass = lerp(half3(.007,.014,.022), half3(.028,.044,.057), light) + .21 * scene / (1 + scene);
                glass += rim * (.065 + .24 * light);
                #ifdef UNITY_COLORSPACE_GAMMA
                    glass = LinearToGammaSpace(glass);
                #endif
                float shadow = .22 * saturate(1 - distance/12);
                return half4(glass * cover, lerp(shadow, .993, cover) * i.color.a);
            }
            ENDCG
        }
    }
}
