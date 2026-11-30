// Gnomes Day water (URP, transparent): colour by depth (the scene depth behind the surface), soft foam where the water
// is shallow against the banks, flowing ripples (analytic sum of directional waves, no textures), fresnel reflection of
// the sky / reflection probe, a sun glint with shadows, fog. Needs the camera depth texture (GD URP asset has it on).
Shader "Gnomes Day/Water"
{
    Properties
    {
        _Shallow ("Shallow colour", Color) = (0.20, 0.58, 0.56, 0.55)
        _Deep ("Deep colour", Color) = (0.04, 0.17, 0.27, 0.93)
        _DepthRange ("Depth to deep (m)", Float) = 2.2
        _Foam ("Foam colour", Color) = (0.93, 0.97, 0.95, 1)
        _FoamWidth ("Foam width (m of depth)", Float) = 0.45
        _Flow ("Flow (xz m/s)", Vector) = (0, -0.6, 0, 0)
        _Ripple ("Ripple scale", Float) = 0.9
        _RippleStrength ("Ripple strength", Range(0, 1)) = 0.35
        _Smoothness ("Smoothness", Range(0, 1)) = 0.92
    }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep, _Foam;
                float _DepthRange, _FoamWidth, _Ripple, _RippleStrength, _Smoothness;
                float4 _Flow;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                half fogFactor    : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // height field of four directional waves drifting with the flow; returns (dh/dx, dh/dz)
            float2 WaveSlope(float2 p, float t)
            {
                float2 g = 0;
                const float2 dirs[4] = { float2(.8, .6), float2(-.55, .83), float2(.2, -.98), float2(-.95, -.3) };
                const float freq[4] = { 1.0, 1.7, 2.9, 4.3 };
                const float amp[4] = { .5, .3, .18, .1 };
                [unroll] for (int k = 0; k < 4; k++)
                {
                    float w = freq[k] * _Ripple;
                    float phase = dot(dirs[k], p) * w + t * (1.2 + k * .7);
                    g += dirs[k] * (amp[k] * w * cos(phase));
                }
                return g;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float t = _Time.y;
                float2 flow = _Flow.xy * t;
                float2 p = i.positionWS.xz - flow;

                // depth of water under this pixel
                float2 suv = i.screenPos.xy / i.screenPos.w;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float depth = max(0, sceneEye - i.screenPos.w);
                float deep = saturate(depth / _DepthRange);
                half4 water = lerp(_Shallow, _Deep, deep);

                // ripples
                float2 slope = WaveSlope(p, t) * _RippleStrength * .12;
                float3 n = normalize(float3(-slope.x, 1, -slope.y));
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);

                // light
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float ndl = saturate(dot(n, sun.direction));
                float3 h = normalize(sun.direction + v);
                float spec = pow(saturate(dot(n, h)), lerp(40, 600, _Smoothness)) * 6 * sun.shadowAttenuation;
                float fresnel = .04 + .96 * pow(1 - saturate(dot(n, v)), 5);
                half3 refl = GlossyEnvironmentReflection(reflect(-v, n), 1 - _Smoothness, 1);
                half3 ambient = SampleSH(n);
                half3 col = water.rgb * (ambient + sun.color * ndl * .55 * lerp(.6, 1, sun.shadowAttenuation));
                col = lerp(col, refl, fresnel * .85) + sun.color * spec;

                // foam: shallow edges, broken up by drifting noise
                float edge = 1 - saturate(depth / _FoamWidth);
                float streak = Noise(p * 1.3 + float2(0, t * .4)) * .6 + Noise(p * 3.1 - t * .25) * .4;
                float foam = saturate(edge * 1.6 - (1 - streak) * .9);
                col = lerp(col, _Foam.rgb * (ambient + sun.color * .7), foam);
                float alpha = saturate(max(lerp(water.a, 1, fresnel * .6), foam));
                // fade the very edge so the waterline is soft
                alpha *= saturate(depth / .08);

                col = MixFog(col, InitializeInputDataFog(float4(i.positionWS, 1), i.fogFactor));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
