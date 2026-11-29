Shader "Hidden/GnomesDay/SunShafts"
{
    HLSLINCLUDE
        #include "Packages/com.unity.postprocessing/PostProcessing/Shaders/StdLib.hlsl"
        TEXTURE2D_SAMPLER2D(_MainTex, sampler_MainTex);
        TEXTURE2D_SAMPLER2D(_ShaftTex, sampler_ShaftTex);
        TEXTURE2D_SAMPLER2D(_CameraDepthTexture, sampler_CameraDepthTexture);
        float4 _SunPos;       // xy viewport, z radius, w fade
        float4 _ShaftParams;  // x step
        float4 _ShaftTint;

        float4 FragMask(VaryingsDefault i) : SV_Target
        {
            float d = Linear01Depth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, sampler_CameraDepthTexture, i.texcoordStereo));
            float sky = smoothstep(.97, .999, d);
            float3 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.texcoordStereo).rgb;
            float2 v = (i.texcoord - _SunPos.xy) * float2(_ScreenParams.x / _ScreenParams.y, 1);
            float near = saturate(1 - length(v) / _SunPos.z);
            float lum = dot(c, float3(.2126, .7152, .0722));
            return float4(sky * near * near * (.35 + lum) * _SunPos.w, 0, 0, 1).rrrr;
        }

        float4 FragBlur(VaryingsDefault i) : SV_Target
        {
            float2 delta = (_SunPos.xy - i.texcoord) * _ShaftParams.x;
            float2 uv = i.texcoord;
            float acc = 0, wsum = 0, w = 1;
            [unroll] for (int s = 0; s < 12; s++)
            {
                acc += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).r * w;
                wsum += w; w *= .94; uv += delta;
            }
            float r = acc / wsum;
            return float4(r, r, r, 1);
        }

        float4 FragComposite(VaryingsDefault i) : SV_Target
        {
            float4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.texcoordStereo);
            float s = SAMPLE_TEXTURE2D(_ShaftTex, sampler_ShaftTex, i.texcoord).r;
            c.rgb += _ShaftTint.rgb * s;
            return c;
        }
    ENDHLSL

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { HLSLPROGRAM
            #pragma vertex VertDefault
            #pragma fragment FragMask
        ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma vertex VertDefault
            #pragma fragment FragBlur
        ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma vertex VertDefault
            #pragma fragment FragComposite
        ENDHLSL }
    }
}
