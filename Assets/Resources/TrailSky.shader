Shader "GnomesDay/Gradient Sky"
{
    Properties
    {
        _Horizon ("Horizon", Color) = (.45,.60,.57,1)
        _Zenith ("Zenith", Color) = (.13,.28,.37,1)
        _SunTint ("Sun glow", Color) = (.45,.28,.15,1)
        _SunDirection ("Sun direction", Vector) = (0,1,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Horizon,_Zenith,_SunTint,_SunDirection;
            struct v2f { float4 p:SV_POSITION; float3 d:TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.p=UnityObjectToClipPos(v.vertex); o.d=v.vertex.xyz; return o; }
            half4 frag(v2f i):SV_Target
            {
                float3 d=normalize(i.d);
                float h=pow(saturate(d.y),.64);
                float halo=pow(saturate(dot(d,normalize(_SunDirection.xyz))),10);
                float veil=sin(d.x*18+d.z*12+sin(d.z*13)*.55) * sin(d.y*31+d.z*4);
                float3 col=lerp(_Horizon.rgb,_Zenith.rgb,h);
                col+=_SunTint.rgb*halo*.32;
                col+=veil*.021*smoothstep(.05,.2,d.y)*(1-smoothstep(.32,.65,d.y));
                return half4(col,1);
            }
            ENDCG
        }
    }
}
