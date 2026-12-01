// Gnomes Day: URP passes for the GD lit shaders. Included once per pass, after the shader has defined
//   void GDDeform(inout float3 positionWS, float3 positionOS)   vertex wind / sway, in world space (no inverse
//                                                matrix: instanced terrain details have no valid one)
//   GDSurface GDSurfaceOf(GDVaryings i)           the surface (albedo, normal, smoothness, emission, clip)
//   float GDClipOf(GDVaryings i)                  clip value for the shadow / depth passes (< 0 = cut)
// and, for a custom lighting model, #define GD_CUSTOM_LIGHTING <function(InputData, GDSurface) -> half4>.
// Set GD_FORWARD / GD_SHADOW / GD_DEPTH / GD_META before including.

GDVaryings GDVert(GDAttributes v)
{
    GDVaryings o = (GDVaryings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.positionOS = v.positionOS.xyz;
    o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
    GDDeform(o.positionWS, v.positionOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.color = v.color;
    o.uv = v.uv;
    o.fogFactor = ComputeFogFactor(o.positionCS.z);
    return o;
}

#ifdef GD_FORWARD
half4 GDFragForward(GDVaryings i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    GDSurface s = GDSurfaceOf(i);
    clip(s.clipValue);

    InputData input = (InputData)0;
    input.positionWS = i.positionWS;
    input.positionCS = i.positionCS;
    input.normalWS = NormalizeNormalPerPixel(s.normalWS);
    input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
    input.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
    input.fogCoord = InitializeInputDataFog(float4(i.positionWS, 1.0), i.fogFactor);
    input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
    input.bakedGI = SampleSH(input.normalWS);
    input.shadowMask = half4(1, 1, 1, 1);

#ifdef GD_CUSTOM_LIGHTING
    half4 color = GD_CUSTOM_LIGHTING(input, s);
#else
    SurfaceData surface = (SurfaceData)0;
    surface.albedo = s.albedo;
    surface.metallic = s.metallic;
    surface.smoothness = s.smoothness;
    surface.normalTS = half3(0, 0, 1);
    surface.emission = s.emission;
    surface.occlusion = 1;
    surface.alpha = 1;
    half4 color = UniversalFragmentPBR(input, surface);
#endif
    color.rgb = MixFog(color.rgb, input.fogCoord);
    color.a = 1;
    return color;
}
#endif

#ifdef GD_SHADOW
float3 _LightDirection;
float3 _LightPosition;

GDVaryings GDVertShadow(GDAttributes v)
{
    GDVaryings o = GDVert(v);
#if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 lightDirectionWS = normalize(_LightPosition - o.positionWS);
#else
    float3 lightDirectionWS = _LightDirection;
#endif
    o.positionCS = TransformWorldToHClip(ApplyShadowBias(o.positionWS, o.normalWS, lightDirectionWS));
    o.positionCS = ApplyShadowClamping(o.positionCS);
    return o;
}

half4 GDFragShadow(GDVaryings i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    clip(GDClipOf(i));
    return 0;
}
#endif

#ifdef GD_DEPTH
half4 GDFragDepth(GDVaryings i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    clip(GDClipOf(i));
    return i.positionCS.z;
}

half4 GDFragDepthNormals(GDVaryings i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    GDSurface s = GDSurfaceOf(i);
    clip(s.clipValue);
    float3 normalWS = NormalizeNormalPerPixel(s.normalWS);
#if defined(_GBUFFER_NORMALS_OCT)
    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
    float2 remapped = saturate(octNormalWS * 0.5 + 0.5);
    return half4(PackFloat2To888(remapped), 0.0);
#else
    return half4(normalWS, 0.0);
#endif
}
#endif

#ifdef GD_META
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
struct GDMetaAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float4 color      : COLOR;
    float2 uv0        : TEXCOORD0;
    float2 uv1        : TEXCOORD1;
    float2 uv2        : TEXCOORD2;
};

GDVaryings GDVertMeta(GDMetaAttributes v)
{
    GDVaryings o = (GDVaryings)0;
    o.positionCS = UnityMetaVertexPosition(v.positionOS.xyz, v.uv1, v.uv2);
    o.positionOS = v.positionOS.xyz;
    o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    o.color = v.color;
    o.uv = v.uv0;
    return o;
}

half4 GDFragMeta(GDVaryings i) : SV_Target
{
    GDSurface s = GDSurfaceOf(i);
    MetaInput m = (MetaInput)0;
    m.Albedo = s.albedo;
    m.Emission = s.emission;
    return UnityMetaFragment(m);
}
#endif
