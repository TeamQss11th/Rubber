Shader "Rubber/UI/Pool Dusk"
{
    Properties
    {
        [PerRendererData] _MainTex("Pool illustration", 2D) = "white" {}
        _Dusk("Sunset strength", Range(0,1)) = 1
        _Zenith("Upper sky", Color) = (.43,.54,.7,1)
        _Horizon("Horizon", Color) = (.97,.65,.55,1)
        _Panel("Dialog width, height, radius, stroke", Vector) = (0,0,0,0)
        _Border("Dialog border", Color) = (.70,.81,.79,.286)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST, _Panel;
            half4 _Border;
            half _Dusk;
            half4 _Zenith, _Horizon;

            struct Vertex { float4 position : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Pixel { float4 position : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            Pixel vert(Vertex v)
            {
                Pixel o;
                o.position = UnityObjectToClipPos(v.position);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            half4 frag(Pixel i) : SV_Target
            {
                float2 uv = TRANSFORM_TEX(i.uv, _MainTex);
                half4 art = tex2D(_MainTex, uv);
                // The pool starts 330 pixels down in the 941px illustration.
                half height = saturate((1 - uv.y) * (941.0 / 330.0));
                half3 graded;
                if (height < 1)
                {
                    // Preserve the printed texture, separating cyan sky from sunlit plaster.
                    half skyMask = smoothstep(.14, .48, art.b - art.r);
                    half grain = art.g - lerp(.335, .44, height);
                    half3 sky = lerp(_Zenith.rgb, _Horizon.rgb, height * height);
                    sky += half3(.07,.008,.035) * (4 * height * (1 - height)) + grain * .58;
                    half3 building = art.rgb * half3(.99,.51,.38) + half3(.028,.012,.018);
                    graded = lerp(building, sky, skyMask);
                }
                else
                {
                    graded = art.rgb * half3(1,.83,.98) + half3(.014,.003,.019);
                    graded.r += art.g * .18;
                }
                half4 result = half4(lerp(art.rgb, saturate(graded), _Dusk), art.a) * i.color;
                if (_Panel.z > 0)
                {
                    // One rounded contour keeps the fill and thin outline aligned at any scale.
                    float2 q = (abs(i.uv - .5) - .5) * _Panel.xy + _Panel.z;
                    float d = length(max(q, 0)) + min(max(q.x, q.y), 0) - _Panel.z;
                    float aa = max(fwidth(d), .001);
                    result.rgb = lerp(result.rgb, _Border.rgb, _Border.a * saturate(.5 + (d + _Panel.w) / aa));
                    result.a *= saturate(.5 - d / aa);
                }
                return result;
            }
            ENDCG
        }
    }
}
