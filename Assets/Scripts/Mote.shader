Shader "Gnomes Day/Mote"
{
    // Soft round additive particle (pollen, fireflies, magic motes). Uses the particle vertex colour.
    Properties { [HDR] _Tint ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One One ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Tint;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color; return o; }
            fixed4 frag(v2f i) : SV_Target
            {
                float d = length(i.uv * 2 - 1);
                float core = saturate(1 - d);
                float glow = core * core * (.6 + .4 * core * core);
                return i.color * _Tint * glow * i.color.a * 2;
            }
            ENDCG
        }
    }
}
