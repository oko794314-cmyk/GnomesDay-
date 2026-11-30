// Storybook-realism surface: world-space triplanar detail texture (x2 detail over the authored palette colour and the
// Blender vertex paint), triplanar normal map, an optional "top" layer (moss / grass) on upward faces, and a ground mode
// that uses the vertex paint itself to choose grass (green paint) or soil (brown paint). URP PBR lighting (GDURP.hlsl).
Shader "Gnomes Day/Surface"
{
    Properties
    {
        _Color ("Palette colour", Color) = (1,1,1,1)
        _PaintAmount ("Vertex paint amount", Range(0,1)) = 1
        _MainTex ("Detail albedo (mean 0.5)", 2D) = "grey" {}
        [Normal] _BumpMap ("Detail normal", 2D) = "bump" {}
        _BumpScale ("Normal strength", Range(0,2)) = 0.8
        _Scale ("World tiling (per metre)", Float) = 0.5
        _DetailContrast ("Detail contrast", Range(0,1.5)) = 0.85
        _TopTex ("Top albedo (moss/grass)", 2D) = "grey" {}
        [Normal] _TopBump ("Top normal", 2D) = "bump" {}
        _TopColor ("Top colour", Color) = (0.42,0.62,0.18,1)
        _TopScale ("Top tiling", Float) = 0.6
        _TopAmount ("Top coverage", Range(0,1)) = 0
        _TopSharp ("Top edge sharpness", Range(1,16)) = 6
        _GroundMode ("Ground: paint picks grass/soil", Range(0,1)) = 0
        _Glossiness ("Smoothness", Range(0,1)) = 0.12
        _Metallic ("Metallic", Range(0,1)) = 0
        [HDR] _Glow ("Glow", Color) = (0,0,0,0)
        _Wind ("Wind", Float) = 0
        _CapTint ("Cap tint (mushrooms)", Color) = (1,1,1,1)
        _CapStart ("Cap starts at object height", Float) = 100000
        _CapBlend ("Cap edge softness", Float) = 0.3
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "GDURP.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        TEXTURE2D(_TopTex); SAMPLER(sampler_TopTex);
        TEXTURE2D(_TopBump); SAMPLER(sampler_TopBump);
        CBUFFER_START(UnityPerMaterial)
            half4 _Color; half _PaintAmount; half _BumpScale, _Scale, _DetailContrast;
            half4 _TopColor; half _TopScale, _TopAmount, _TopSharp, _GroundMode, _Glossiness, _Metallic;
            float4 _Glow; float _Wind;
            half4 _CapTint; float _CapStart, _CapBlend;
        CBUFFER_END

        void GDDeform(inout float3 positionOS)
        {
            if (_Wind > 0)
            {
                float3 wp = TransformObjectToWorld(positionOS);
                float h = max(positionOS.y, 0);
                float s = sin(_Time.y * 1.7 + wp.x * .35 + wp.z * .27) + .4 * sin(_Time.y * 3.1 + wp.z * .9);
                positionOS.xz += s * _Wind * h * h;
            }
        }
        float GDClipOf(GDVaryings i) { return 1; }

        // triplanar sample with whiteout-blended normals; returns albedo, n gets the world-space normal
        float3 Tri(TEXTURE2D_PARAM(albedo, albedoSampler), TEXTURE2D_PARAM(bump, bumpSampler), float3 p, float3 N, float sc, out float3 n)
        {
            float3 w = pow(abs(N), 4); w /= (w.x + w.y + w.z);
            float2 ux = p.zy * sc, uy = p.xz * sc, uz = p.xy * sc;
            float3 a = SAMPLE_TEXTURE2D(albedo, albedoSampler, ux).rgb * w.x + SAMPLE_TEXTURE2D(albedo, albedoSampler, uy).rgb * w.y +
                SAMPLE_TEXTURE2D(albedo, albedoSampler, uz).rgb * w.z;
            float3 tx = UnpackNormalScale(SAMPLE_TEXTURE2D(bump, bumpSampler, ux), _BumpScale);
            float3 ty = UnpackNormalScale(SAMPLE_TEXTURE2D(bump, bumpSampler, uy), _BumpScale);
            float3 tz = UnpackNormalScale(SAMPLE_TEXTURE2D(bump, bumpSampler, uz), _BumpScale);
            tx = float3(tx.xy + N.zy, abs(tx.z) * N.x);
            ty = float3(ty.xy + N.xz, abs(ty.z) * N.y);
            tz = float3(tz.xy + N.xy, abs(tz.z) * N.z);
            n = normalize(tx.zyx * w.x + ty.xzy * w.y + tz.xyz * w.z);
            return a;
        }

        GDSurface GDSurfaceOf(GDVaryings i)
        {
            GDSurface s = (GDSurface)0;
            s.clipValue = 1;
            float3 N = normalize(i.normalWS);
            float3 p = i.positionWS;
            float3 nBase, nTop;
            float3 det = Tri(TEXTURE2D_ARGS(_MainTex, sampler_MainTex), TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), p, N, _Scale, nBase);
            float3 top = Tri(TEXTURE2D_ARGS(_TopTex, sampler_TopTex), TEXTURE2D_ARGS(_TopBump, sampler_TopBump), p, N, _TopScale, nTop);
            det = lerp(.5, det, _DetailContrast) * 2;
            top = lerp(.5, top, _DetailContrast) * 2;
            float3 paint = dot(i.color.rgb, i.color.rgb) > .02 ? i.color.rgb : float3(1,1,1);
            float3 tint = _Color.rgb * lerp(float3(1,1,1), paint, _PaintAmount);
            // mushroom variants: tint the cap (above _CapStart in object space), the stem keeps the paint
            tint *= lerp(float3(1,1,1), _CapTint.rgb, smoothstep(_CapStart, _CapStart + _CapBlend, i.positionOS.y));
            // top layer: upward faces, broken up by the top texture's own luminance
            float topMask = saturate((N.y - (1 - _TopAmount)) * _TopSharp + (dot(top, .333) - 1) * 1.5);
            topMask *= step(.001, _TopAmount);
            // ground mode: green paint = grass, brown/grey paint = soil (detail texture), steep = soil
            float green = saturate((paint.g - max(paint.r, paint.b) * .92) * 9) * smoothstep(.45, .8, N.y);
            topMask = lerp(topMask, green, _GroundMode);
            float3 baseCol = tint * det;
            float3 topCol = _GroundMode > .5 ? paint * _Color.rgb * top : _TopColor.rgb * top;
            s.albedo = saturate(lerp(baseCol, topCol, topMask));
            s.normalWS = normalize(lerp(nBase, nTop, topMask));
            s.smoothness = _Glossiness * lerp(1, .6, topMask);
            s.metallic = _Metallic;
            s.emission = _Glow.rgb;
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
