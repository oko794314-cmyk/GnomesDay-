// For the model pack: hand-painted atlas (light and shadow already painted in) + gentle real lighting on top.
// The painted light is kept by lifting the diffuse term (wrap lighting), so scene shadows tint instead of blacken.
// URP (GDURP.hlsl) with a custom lighting function over URP's lights and shadows.
Shader "Gnomes Day/Painted"
{
    Properties
    {
        _MainTex ("Painted atlas", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Glossiness ("Smoothness", Range(0,1)) = 0.15
        _Wrap ("Wrap lighting", Range(0,1)) = 0.45
        _PaintedLight ("Keep painted light", Range(0,1)) = 0.35
        [HDR] _Glow ("Glow", Color) = (0,0,0,0)
        _Wind ("Wind sway (m)", Float) = 0
        _WindSpeed ("Wind speed", Float) = 1.2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "GDURP.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST; half4 _Color; half _Glossiness, _Wrap, _PaintedLight; float4 _Glow; float _Wind, _WindSpeed;
        CBUFFER_END

        void GDDeform(inout float3 positionOS)
        {
            float3 wp = TransformObjectToWorld(positionOS);
            float h = max(0, positionOS.y);
            float t = _Time.y * _WindSpeed;
            float sway = sin(t + wp.x * .35 + wp.z * .27) * .7 + sin(t * 2.3 + wp.x * 1.3 - wp.z * .9) * .3;
            float3 bend = float3(sway, 0, sway * .6) * _Wind * h * h;
            positionOS += mul((float3x3)GetWorldToObjectMatrix(), bend);
        }
        float GDClipOf(GDVaryings i) { return 1; }

        GDSurface GDSurfaceOf(GDVaryings i)
        {
            GDSurface s = (GDSurface)0;
            s.clipValue = 1;
            half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, TRANSFORM_TEX(i.uv, _MainTex)) * _Color;
            s.albedo = tex.rgb;
            s.normalWS = normalize(i.normalWS);
            s.smoothness = _Glossiness;
            // part of the painted light shows regardless of the scene light, like a hand-painted asset should
            s.emission = tex.rgb * _PaintedLight * .35 + _Glow.rgb;
            return s;
        }

        half3 PaintedLight(Light l, half shadowFloor, half3 albedo, half3 n, half3 v, half gloss)
        {
            half ndl = dot(n, l.direction);
            half diff = saturate((ndl + _Wrap) / (1 + _Wrap));
            half3 h = SafeNormalize(l.direction + v);
            half spec = pow(saturate(dot(n, h)), 32) * gloss * .25;
            half shadow = lerp(shadowFloor, 1, l.shadowAttenuation) * l.distanceAttenuation;   // shadows soften, never black out
            return (albedo * l.color * diff + l.color * spec) * shadow;
        }

        half4 PaintedLighting(InputData inputData, GDSurface s)
        {
            half4 shadowMask = half4(1, 1, 1, 1);
            Light mainLight = GetMainLight(inputData.shadowCoord, inputData.positionWS, shadowMask);
            half3 c = PaintedLight(mainLight, .45, s.albedo, inputData.normalWS, inputData.viewDirectionWS, s.smoothness);
        #if defined(_ADDITIONAL_LIGHTS)
            uint lightCount = GetAdditionalLightsCount();
            LIGHT_LOOP_BEGIN(lightCount)
                Light l = GetAdditionalLight(lightIndex, inputData.positionWS, shadowMask);
                c += PaintedLight(l, .45, s.albedo, inputData.normalWS, inputData.viewDirectionWS, s.smoothness);
            LIGHT_LOOP_END
        #endif
            c += inputData.bakedGI * s.albedo;   // ambient from light probes, as the built-in surface shader added
            c += s.emission;
            return half4(c, 1);
        }
        #define GD_CUSTOM_LIGHTING PaintedLighting

        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GDVert
            #pragma fragment GDFragForward
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #define GD_FORWARD
            #include "GDURPPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GDVertShadow
            #pragma fragment GDFragShadow
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #define GD_SHADOW
            #include "GDURPPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GDVert
            #pragma fragment GDFragDepth
            #pragma multi_compile_instancing
            #define GD_DEPTH
            #include "GDURPPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GDVert
            #pragma fragment GDFragDepthNormals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #define GD_DEPTH
            #include "GDURPPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags { "LightMode"="Meta" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GDVertMeta
            #pragma fragment GDFragMeta
            #pragma shader_feature EDITOR_VISUALIZATION
            #define GD_META
            #include "GDURPPasses.hlsl"
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
