// Foliage: the clay look plus wind sway (grows with height above the mesh origin) and a soft back-light glow.
// URP (GDURP.hlsl).
Shader "Gnomes Day/Foliage"
{
    Properties
    {
        _Color ("Clay tint", Color) = (0.6,0.4,0.26,1)
        _Glossiness ("Smoothness", Range(0,1)) = 0.12
        _Grain ("Grain scale", Float) = 45
        _TrailTint ("Path tint", Color) = (0.5,0.3,0.15,1)
        _TrailMix ("Path blend", Float) = 0
        [HideInInspector] _PackClip ("Pack opening world plane", Vector) = (0,0,0,1)
        [HDR] _Glow ("Ember glow", Color) = (0,0,0,0)
        _Wind ("Wind sway (m)", Float) = 0.06
        _WindSpeed ("Wind speed", Float) = 1.3
        _Translucency ("Back-light glow", Range(0,1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "GDURP.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Color; half _Glossiness; float _Grain; half4 _TrailTint; float _TrailMix; float4 _PackClip; float4 _Glow;
            float _Wind, _WindSpeed, _Translucency;
        CBUFFER_END

        float grainHash(float3 p)
        {
            p = frac(p * 0.1031);
            p += dot(p, p.yzx + 33.33);
            return frac((p.x + p.y) * p.z);
        }
        float softNoise(float3 p)
        {
            float3 i = floor(p), f = frac(p);
            f = f * f * (3 - 2 * f);
            float2 a = float2(lerp(grainHash(i), grainHash(i + float3(1,0,0)), f.x),
                lerp(grainHash(i + float3(0,1,0)), grainHash(i + float3(1,1,0)), f.x));
            i.z += 1;
            float2 b = float2(lerp(grainHash(i), grainHash(i + float3(1,0,0)), f.x),
                lerp(grainHash(i + float3(0,1,0)), grainHash(i + float3(1,1,0)), f.x));
            return lerp(lerp(a.x,a.y,f.y),lerp(b.x,b.y,f.y),f.z);
        }

        void GDDeform(inout float3 positionOS)
        {
            // gentle sway: grows with height above the mesh origin, phase from world position, two frequencies
            float3 wp = TransformObjectToWorld(positionOS);
            float h = max(0, positionOS.y);
            float t = _Time.y * _WindSpeed;
            float sway = sin(t + wp.x * .35 + wp.z * .27) * .7 + sin(t * 2.3 + wp.x * 1.3 - wp.z * .9) * .3;
            float gust = .65 + .35 * sin(t * .23 + wp.x * .05);
            float3 bend = float3(sway, 0, sway * .6) * _Wind * gust * h * h;
            positionOS += mul((float3x3)GetWorldToObjectMatrix(), bend);
        }
        float GDClipOf(GDVaryings i) { return dot(float4(i.positionWS, 1), _PackClip); }

        GDSurface GDSurfaceOf(GDVaryings i)
        {
            GDSurface s = (GDSurface)0;
            s.clipValue = GDClipOf(i);
            float3 p = i.positionOS;
            float fine = softNoise(p * _Grain);
            float broad = softNoise(p * 3.8) * .62 + softNoise(p * 11.3 + 1.7) * .38;
            float contrast = saturate(1.0 - length(fwidth(p * _Grain)) * 0.55);
            float edge = smoothstep(.15, .85, i.color.a + (broad - .5) * .35);
            float trailBlend = edge * _TrailMix;
            float3 groundTint = lerp(float3(.77,.89,.84), float3(1.08,1.065,.88), broad);
            float3 tint = lerp(_Color.rgb, _TrailTint.rgb, trailBlend);
            tint *= lerp(1, lerp(groundTint, float3(.81,.77,.69) + broad * .34, trailBlend), _TrailMix);
            float3 paint = dot(i.color.rgb, i.color.rgb) > .02 ? i.color.rgb : float3(1,1,1);
            s.albedo = tint * paint * (.79 + .29 * broad + (fine - .5) * .17 * contrast);
            s.smoothness = saturate(_Glossiness + (fine - .5) * .085 * contrast);
            s.metallic = 0;
            s.normalWS = GDDerivativeBump(i.positionWS, normalize(i.normalWS), fine, contrast * .18);
            s.emission = _Glow.rgb + s.albedo * _Translucency * .25;
            return s;
        }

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
