Shader "Gnomes Day/Footfall Dust"
{
    Properties { _MainTex ("Soft dust", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Varying { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            Varying Vert(Input v)
            {
                Varying o;
                o.clip = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }
            fixed4 Frag(Varying i) : SV_Target
            {
                return fixed4(1, 1, 1, saturate(tex2D(_MainTex, i.uv).a * i.color.a * 1.30));
            }
            ENDCG
        }
    }
}
