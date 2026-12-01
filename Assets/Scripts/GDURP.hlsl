// Gnomes Day: shared URP helpers for the hand-written lit shaders (Clay, Foliage, Surface, Painted).
// Each shader defines its material CBUFFER, a vertex deformation (GD_DEFORM) and a surface function (GD_SURFACE),
// then includes this file inside its passes. Lighting is URP's own PBR (main + additional lights, shadows, SSAO,
// light probes, reflection probes, fog), so these materials react exactly like URP/Lit does.
#ifndef GD_URP_INCLUDED
#define GD_URP_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct GDAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float4 tangentOS  : TANGENT;
    float4 color      : COLOR;
    float2 uv         : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct GDVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS   : TEXCOORD1;
    float4 color      : TEXCOORD2;
    float3 positionOS : TEXCOORD3;   // object-space position before deformation (clay grain)
    float2 uv         : TEXCOORD4;
    half   fogFactor  : TEXCOORD5;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

// What a GD surface function returns.
struct GDSurface
{
    half3 albedo;
    half3 normalWS;     // final per-pixel world normal
    half  smoothness;
    half  metallic;
    half3 emission;
    float clipValue;    // clip(clipValue) when < 0
};

// Bump from a scalar that varies per pixel (screen-space derivatives), like the old surface shaders did with
// o.Normal = (-ddx(h), -ddy(h), 1): the screen axes are projected onto the surface plane.
half3 GDDerivativeBump(float3 positionWS, half3 normalWS, float h, float strength)
{
    float3 dpx = ddx(positionWS), dpy = ddy(positionWS);
    float3 tx = dpx - normalWS * dot(normalWS, dpx);
    float3 ty = dpy - normalWS * dot(normalWS, dpy);
    tx *= rsqrt(max(dot(tx, tx), 1e-12));
    ty *= rsqrt(max(dot(ty, ty), 1e-12));
    return normalize(normalWS - (ddx(h) * tx + ddy(h) * ty) * strength);
}

#endif
