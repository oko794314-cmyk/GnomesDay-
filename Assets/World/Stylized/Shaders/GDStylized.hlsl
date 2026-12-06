// Gnomes Day — storybook lighting shared by the Stylized shaders (style pass 2026-12-06).
// Light = ramp between a COOL shadow colour and the light colour (no grey/black shadows), shadows soften rather than
// black out, ambient from probes, plus a soft rim. Matches the look approved in the Blender previews.
#ifndef GD_STYLIZED_INCLUDED
#define GD_STYLIZED_INCLUDED

half3 GDRampLight(Light l, half3 albedo, half3 n, half3 shadowTint, half wrap, half shadowFloor)
{
    half ndl = dot(n, l.direction);
    half t = smoothstep(-wrap, .45, ndl);                       // soft painted terminator
    half sh = lerp(shadowFloor, 1, l.shadowAttenuation);        // cast shadows tint instead of blackening
    half lightAmt = t * sh * l.distanceAttenuation;
    half3 lit = albedo * l.color * lightAmt;
    half3 shade = albedo * shadowTint * (1 - lightAmt) * l.distanceAttenuation * .5;
    return lit + shade;
}

half4 GDStylizedLighting(InputData d, GDSurface s, half3 shadowTint, half wrap, half rim)
{
    half4 shadowMask = half4(1, 1, 1, 1);
    Light mainLight = GetMainLight(d.shadowCoord, d.positionWS, shadowMask);
    half3 c = GDRampLight(mainLight, s.albedo, d.normalWS, shadowTint, wrap, .35);
#if defined(_ADDITIONAL_LIGHTS)
    uint lightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lightCount)
        Light l = GetAdditionalLight(lightIndex, d.positionWS, shadowMask);
        c += GDRampLight(l, s.albedo, d.normalWS, 0, .6, .5);
    LIGHT_LOOP_END
#endif
    c += d.bakedGI * s.albedo;
    half fres = pow(1 - saturate(dot(d.normalWS, d.viewDirectionWS)), 3);
    c += fres * rim * mainLight.color * s.albedo;
    c += s.emission;
    return half4(c, 1);
}
#endif
