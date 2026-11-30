// URP Full Screen Pass (GD URP renderer, before post-processing): sun shafts. For each pixel, 24 taps march toward
// the sun's screen position; a tap counts where the depth buffer shows sky near the sun (weighted by its brightness),
// the gathered amount is added back tinted. Values come from GDSunShafts.Feed (global properties).
Shader "Hidden/GnomesDay/SunShafts"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            Name "SunShafts"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _GDSunPos;      // xy viewport, z radius, w fade
            float4 _GDShaftTint;
            float _GDShaftLength;

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.texcoord;
                half4 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                if (_GDSunPos.w <= .001) return c;
                const int taps = 16;
                float2 delta = (_GDSunPos.xy - uv) * (_GDShaftLength / taps);
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float acc = 0, wsum = 0, w = 1;
                float2 p = uv;
                [unroll] for (int k = 0; k < taps; k++)
                {
                    // sky = nothing drawn there (raw depth at the far plane); far terrain must not count as sky
                    float raw = SampleSceneDepth(p);
                #if UNITY_REVERSED_Z
                    float sky = raw <= 1e-6 ? 1 : 0;
                #else
                    float sky = raw >= 1 - 1e-6 ? 1 : 0;
                #endif
                    float3 s = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, p, 0).rgb;
                    float2 v = (p - _GDSunPos.xy) * float2(aspect, 1);
                    float nearSun = saturate(1 - length(v) / _GDSunPos.z);
                    acc += sky * nearSun * nearSun * (.35 + Luminance(s)) * w;
                    wsum += w; w *= .95; p += delta;
                }
                c.rgb += _GDShaftTint.rgb * (acc / wsum) * _GDSunPos.w;
                return c;
            }
            ENDHLSL
        }
    }
}
