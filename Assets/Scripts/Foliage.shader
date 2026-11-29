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
        Tags { "RenderType"="Opaque" }
        LOD 200
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert addshadow
        #pragma multi_compile_instancing
        #pragma target 3.0
        fixed4 _Color;
        half _Glossiness;
        float _Grain;
        fixed4 _TrailTint;
        float _TrailMix;
        float4 _PackClip;
        float4 _Glow;
        float _Wind, _WindSpeed, _Translucency;
        struct Input { float3 clayPosition; float blend; float3 worldPos; float3 paint; };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.clayPosition = v.vertex.xyz;
            // gentle sway: grows with height above the mesh origin, phase from world position, two frequencies
            float3 wp = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz;
            float h = max(0, v.vertex.y);
            float t = _Time.y * _WindSpeed;
            float sway = sin(t + wp.x * .35 + wp.z * .27) * .7 + sin(t * 2.3 + wp.x * 1.3 - wp.z * .9) * .3;
            float gust = .65 + .35 * sin(t * .23 + wp.x * .05);
            float3 bend = float3(sway, 0, sway * .6) * _Wind * gust * h * h;
            v.vertex.xyz += mul((float3x3)unity_WorldToObject, bend);
            o.blend = v.color.a;
            o.paint = v.color.rgb;
        }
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
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            clip(dot(float4(IN.worldPos, 1), _PackClip));
            float3 p = IN.clayPosition;
            float fine = softNoise(p * _Grain);
            float broad = softNoise(p * 3.8) * .62 + softNoise(p * 11.3 + 1.7) * .38;
            float contrast = saturate(1.0 - length(fwidth(p * _Grain)) * 0.55);
            float edge = smoothstep(.15, .85, IN.blend + (broad - .5) * .35);
            float trailBlend = edge * _TrailMix;
            float3 groundTint = lerp(float3(.77,.89,.84),float3(1.08,1.065,.88),broad);
            float3 tint = lerp(_Color.rgb, _TrailTint.rgb, trailBlend);
            tint *= lerp(1,lerp(groundTint,float3(.81,.77,.69)+broad*.34,trailBlend),_TrailMix);
            float3 paint = dot(IN.paint,IN.paint) > .02 ? IN.paint : float3(1,1,1);
            o.Albedo = tint * paint *
                (.79 + .29 * broad + (fine - .5) * .17 * contrast);
            o.Smoothness = saturate(_Glossiness + (fine - .5) * .085 * contrast);
            o.Normal = normalize(float3(-ddx(fine) * contrast * .18, -ddy(fine) * contrast * .18, 1));
            o.Alpha = 1;
            // soft back-light: leaves glow a little where they face away from the viewer
            o.Emission = _Glow.rgb + o.Albedo * _Translucency * .25;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
