// Gnomes Day — storybook surface (stone, bark, planks, roofs, metal): painted albedo, optional TRIPLANAR mapping
// (for rocks/ruins with no good UVs), moss grown on up-facing surfaces by world normal, same ramp light as foliage.
Shader "Gnomes Day/Stylized Surface"
{
    Properties
    {
        _MainTex ("Painted albedo", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [Toggle] _Triplanar ("Triplanar (world)", Float) = 0
        _TriScale ("Triplanar tiles per metre", Float) = 0.55
        _MossTex ("Moss", 2D) = "white" {}
        _Moss ("Moss amount", Range(0,1)) = 0
        _MossScale ("Moss tiles per metre", Float) = 1.2
        _ShadowTint ("Shadow colour", Color) = (0.30, 0.40, 0.70, 1)
        _Wrap ("Wrap", Range(0,1)) = 0.35
        _Rim ("Rim light", Range(0,1)) = 0.15
        _Smoothness ("Smoothness", Range(0,1)) = 0.1
        [HDR] _EmissionColor ("Glow", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Assets/Scripts/GDURP.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        TEXTURE2D(_MossTex); SAMPLER(sampler_MossTex);
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST; half4 _Color; float _Triplanar, _TriScale; float4 _MossTex_ST; half _Moss; float _MossScale;
            half4 _ShadowTint; half _Wrap, _Rim, _Smoothness; float4 _EmissionColor;
        CBUFFER_END
        void GDDeform(inout float3 positionWS, float3 positionOS) {}
        float GDClipOf(GDVaryings i) { return 1; }
        half3 Tri(TEXTURE2D_PARAM(tex, smp), float3 p, half3 n, float scale)
        {
            half3 w = pow(abs(n), 4); w /= (w.x + w.y + w.z);
            return SAMPLE_TEXTURE2D(tex, smp, p.zy * scale).rgb * w.x + SAMPLE_TEXTURE2D(tex, smp, p.xz * scale).rgb * w.y
                 + SAMPLE_TEXTURE2D(tex, smp, p.xy * scale).rgb * w.z;
        }
        GDSurface GDSurfaceOf(GDVaryings i)
        {
            GDSurface s = (GDSurface)0;
            s.clipValue = 1;
            half3 n = normalize(i.normalWS);
            half3 a = _Triplanar > .5 ? Tri(TEXTURE2D_ARGS(_MainTex, sampler_MainTex), i.positionWS, n, _TriScale)
                                      : SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, TRANSFORM_TEX(i.uv, _MainTex)).rgb;
            a *= _Color.rgb;
            if (_Moss > 0)
            {
                half3 m = Tri(TEXTURE2D_ARGS(_MossTex, sampler_MossTex), i.positionWS, n, _MossScale);
                half noiseish = m.g * 1.5 - .5;  // reuse moss value as a break-up mask
                half f = saturate((n.y + noiseish * .35 - (1 - _Moss)) * 5);
                a = lerp(a, m, f);
            }
            s.albedo = a;
            s.normalWS = n;
            s.smoothness = _Smoothness;
            s.emission = _EmissionColor.rgb;
            return s;
        }
        #include "GDStylized.hlsl"
        half4 SurfaceLighting(InputData d, GDSurface s) { return GDStylizedLighting(d, s, _ShadowTint.rgb, _Wrap, _Rim); }
        #define GD_CUSTOM_LIGHTING SurfaceLighting
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GDVert
            #pragma fragment GDFragForward
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #define GD_FORWARD
            #include "Assets/Scripts/GDURPPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GDVertShadow
            #pragma fragment GDFragShadow
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #define GD_SHADOW
            #include "Assets/Scripts/GDURPPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GDVert
            #pragma fragment GDFragDepth
            #pragma multi_compile_instancing
            #define GD_DEPTH
            #include "Assets/Scripts/GDURPPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GDVert
            #pragma fragment GDFragDepthNormals
            #pragma multi_compile_instancing
            #define GD_DEPTH
            #include "Assets/Scripts/GDURPPasses.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
