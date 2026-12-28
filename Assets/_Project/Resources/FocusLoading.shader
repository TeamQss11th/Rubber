Shader "Finduck/FocusLoading"
{
    Properties { _MainTex("View",2D)="black"{} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Amount, _Progress;
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            V vert(appdata_img v)
            {
                V o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float2 scale=float2(_ScreenParams.x/_ScreenParams.y,1);
                float2 p=(i.uv-.5)*scale;
                float2 uv=.5+(i.uv-.5)*(1-.032*_Amount);
                half3 col=tex2D(_MainTex,uv).rgb*4;
                [unroll] for(int k=0;k<16;k++){
                    float a=2.399963*k;
                    float2 d=float2(cos(a),sin(a))*sqrt(k+1.)*.005*_Amount/scale;
                    col+=tex2D(_MainTex,uv+d).rgb;
                }
                col=lerp(col/20,half3(.004,.029,.045),.72*_Amount);
                float r=length(p);
                float turn=frac(atan2(p.x,p.y+.000001)/6.2831853+1);
                float edge=1/_ScreenParams.y;
                float width=max(.00085,edge);
                float ring=1-smoothstep(width-.5*edge,width+.5*edge,abs(r-.09));
                half3 track=lerp(col,half3(1,.93,.77),.23);
                half3 ink=turn<_Progress ? half3(1,.72,.23) : track;
                col=lerp(col,ink,ring*smoothstep(.42,1,_Amount));
                return half4(col,smoothstep(0,.8,_Amount));
            }
            ENDCG
        }
    }
}
