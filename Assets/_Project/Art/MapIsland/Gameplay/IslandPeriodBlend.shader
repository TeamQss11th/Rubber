Shader "Hidden/Rubber/Island Period Blend"
{
    Properties
    {
        _MainTex("From",2D)="black"{}
        _Next("To",2D)="black"{}
        _Weight("Mix",Float)=0
    }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Next;
            float _Weight;
            float4 frag(v2f_img i) : SV_Target
            {
                return lerp(tex2D(_MainTex,i.uv),tex2D(_Next,i.uv),_Weight);
            }
            ENDCG
        }
    }
}
