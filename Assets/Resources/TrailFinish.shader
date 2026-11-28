Shader "Hidden/GnomesDay/TrailFinish"
{
    Properties
    {
        [HideInInspector] _MainTex ("Source", 2D) = "white" {}
        [HideInInspector] _BloomTex ("Bloom", 2D) = "black" {}
        [HideInInspector] _Environment ("Night blend", Float) = 0
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex, _BloomTex;
        float4 _MainTex_TexelSize;
        float _Environment;
        float3 sampleColor(float2 uv) { return tex2D(_MainTex, uv).rgb; }
        float brightness(float3 c) { return dot(c, float3(.213,.715,.072)); }

        half4 threshold(v2f_img i) : SV_Target
        {
            float2 n = _MainTex_TexelSize.xy;
            float3 c = (sampleColor(i.uv+n)+sampleColor(i.uv-n)+sampleColor(i.uv+n*float2(-1,1))+sampleColor(i.uv+n*float2(1,-1))) *.25;
            float peak = max(c.r,max(c.g,c.b));
            return half4(c * smoothstep(.76,1.67,peak),1);
        }

        half4 spread(v2f_img i) : SV_Target
        {
            float2 p = _MainTex_TexelSize.xy * 2;
            float3 col = sampleColor(i.uv)*.24;
            col += (sampleColor(i.uv + float2(p.x,0)) + sampleColor(i.uv - float2(p.x,0))
                 + sampleColor(i.uv + float2(0,p.y)) + sampleColor(i.uv - float2(0,p.y)))*.125;
            col += (sampleColor(i.uv+p) + sampleColor(i.uv-p)
                 + sampleColor(i.uv + p*float2(-1,1)) + sampleColor(i.uv + p*float2(1,-1)))*.065;
            return half4(col,1);
        }

        half4 finish(v2f_img i) : SV_Target
        {
            float3 c = sampleColor(i.uv);
            c += tex2D(_BloomTex,i.uv).rgb * lerp(.12,.30,_Environment);
            float l = brightness(c);
            c = lerp(l.xxx,c,lerp(.84,.91,_Environment));
            float shadow = (1-smoothstep(.03,.43,l)) * lerp(.28,.40,_Environment);
            c = lerp(c,c*float3(.81,1.035,1.12)+float3(.006,.012,.021),shadow);
            c *= lerp(float3(1.02,1.00,.947),float3(1.048,1.005,.935),smoothstep(.26,1.2,l));
            c = c / (1 + max(c-.69,0)*.42);
            float2 uv = (i.uv-.5)*float2(1.16,1);
            c *= 1 - smoothstep(.23,.78,length(uv))*lerp(.12,.27,_Environment);
            return half4(c,1);
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment threshold
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment spread
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment finish
            ENDCG
        }
    }
    Fallback Off
}
