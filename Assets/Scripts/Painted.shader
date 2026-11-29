Shader "Gnomes Day/Painted"
{
    // For the model pack: hand-painted atlas (light and shadow already painted in) + gentle real lighting on top.
    // The painted light is kept by lifting the diffuse term (wrap lighting), so scene shadows tint instead of blacken.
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
        Tags { "RenderType"="Opaque" }
        LOD 200
        Cull Off
        CGPROGRAM
        #pragma surface surf Wrapped fullforwardshadows vertex:vert addshadow
        #pragma multi_compile_instancing
        #pragma target 3.0
        sampler2D _MainTex;
        fixed4 _Color;
        half _Glossiness, _Wrap, _PaintedLight;
        float4 _Glow;
        float _Wind, _WindSpeed;
        struct Input { float2 uv_MainTex; float4 color : COLOR; };

        half4 LightingWrapped(SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
        {
            half ndl = dot(s.Normal, lightDir);
            half diff = saturate((ndl + _Wrap) / (1 + _Wrap));
            half3 h = normalize(lightDir + viewDir);
            half spec = pow(saturate(dot(s.Normal, h)), 32) * s.Gloss * .25;
            half shadow = lerp(.45, 1, atten);           // shadows soften the colour, never black it out
            half4 c;
            c.rgb = (s.Albedo * _LightColor0.rgb * diff + _LightColor0.rgb * spec) * shadow;
            c.a = s.Alpha;
            return c;
        }

        void vert(inout appdata_full v)
        {
            float3 wp = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz;
            float h = max(0, v.vertex.y);
            float t = _Time.y * _WindSpeed;
            float sway = sin(t + wp.x * .35 + wp.z * .27) * .7 + sin(t * 2.3 + wp.x * 1.3 - wp.z * .9) * .3;
            float3 bend = float3(sway, 0, sway * .6) * _Wind * h * h;
            v.vertex.xyz += mul((float3x3)unity_WorldToObject, bend);
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed4 tex = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = tex.rgb;
            o.Gloss = _Glossiness;
            o.Specular = .3;
            // part of the painted light shows regardless of the scene light, like a hand-painted asset should
            o.Emission = tex.rgb * _PaintedLight * .35 + _Glow.rgb;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
