// Gnomes Day — storybook foliage / cards (leaf crowns, spruce boughs, grass, ferns, flowers, banners).
// Alpha-clipped, two-sided WITHOUT flipping the normal on the back side: the imported soft (spherical) normals light
// both sides of a card the same, so crowns read as soft painted masses. Vertex colour RGB = painted AO.
Shader "Gnomes Day/Stylized Foliage"
{
    Properties
    {
        _MainTex ("Painted card (RGBA)", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Alpha clip", Range(0,1)) = 0.5
        _ShadowTint ("Shadow colour", Color) = (0.30, 0.40, 0.70, 1)
        _Wrap ("Wrap", Range(0,1)) = 0.55
        _Rim ("Rim light", Range(0,1)) = 0.25
        _Translucency ("Sun through leaves", Range(0,1)) = 0.3
        _EmissionMap ("Glow mask", 2D) = "black" {}
        [HDR] _EmissionColor ("Glow colour", Color) = (0,0,0,0)
        _Wind ("Wind sway (m)", Float) = 0.04
        _WindSpeed ("Wind speed", Float) = 1.3
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" }
        HLSLINCLUDE
        #include "Assets/Scripts/GDURP.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST; half4 _Color; half _Cutoff; half4 _ShadowTint; half _Wrap, _Rim, _Translucency;
            float4 _EmissionColor; float _Wind, _WindSpeed;
        CBUFFER_END
        void GDDeform(inout float3 positionWS, float3 positionOS)
        {
            float h = max(0, positionOS.y);
            float t = _Time.y * _WindSpeed;
            float s = sin(t + positionWS.x * .4 + positionWS.z * .3) * .7 + sin(t * 2.7 + positionWS.x * 1.7) * .3;
            positionWS += float3(s, 0, s * .6) * _Wind * min(h, 6) * .5;
        }
        float GDClipOf(GDVaryings i)
        {
            return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, TRANSFORM_TEX(i.uv, _MainTex)).a - _Cutoff;
        }
        GDSurface GDSurfaceOf(GDVaryings i)
        {
            GDSurface s = (GDSurface)0;
            half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, TRANSFORM_TEX(i.uv, _MainTex));
            s.clipValue = tex.a - _Cutoff;
            s.albedo = tex.rgb * _Color.rgb * i.color.rgb;
            s.normalWS = normalize(i.normalWS);
            s.smoothness = .1;
            half glow = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).r;
            s.emission = glow * _EmissionColor.rgb;
            return s;
        }
        #include "GDStylized.hlsl"
        half4 FoliageLighting(InputData d, GDSurface s)
        {
            half4 c = GDStylizedLighting(d, s, _ShadowTint.rgb, _Wrap, _Rim);
            Light l = GetMainLight();
            half back = saturate(dot(-d.viewDirectionWS, l.direction));
            c.rgb += s.albedo * l.color * pow(back, 4) * _Translucency;
            return c;
        }
        #define GD_CUSTOM_LIGHTING FoliageLighting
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
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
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
            ZWrite On ColorMask R Cull Off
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
            ZWrite On Cull Off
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
