Shader "Gnomes Day/MagicMist"
{
    // Layered, slowly flowing mist sheet (the gorge, valley floors): turquoise-violet, brighter where it thins,
    // soft against geometry (depth fade) so it never shows a hard plane edge.
    Properties
    {
        [HDR] _Color ("Mist colour", Color) = (0.55, 0.75, 1.0, 0.55)
        [HDR] _Glow ("Inner glow", Color) = (0.75, 0.45, 1.0, 1)
        _Scale ("Billow scale", Float) = 0.035
        _Speed ("Flow speed", Float) = 0.02
        _Soft ("Depth fade (m)", Float) = 4
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            fixed4 _Color, _Glow; float _Scale, _Speed, _Soft;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 wpos : TEXCOORD0; float4 screen : TEXCOORD1; };
            v2f vert(appdata v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.screen = ComputeScreenPos(o.pos);
                COMPUTE_EYEDEPTH(o.screen.z);
                return o;
            }
            float h2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(h2(i), h2(i + float2(1,0)), f.x), lerp(h2(i + float2(0,1)), h2(i + float2(1,1)), f.x), f.y);
            }
            float fbm(float2 p) { float s = 0, a = .5; for (int k = 0; k < 4; k++) { s += a * vnoise(p); p *= 2.07; a *= .5; } return s; }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.wpos.xz * _Scale;
                float t = _Time.y * _Speed;
                float n = fbm(p + float2(t, t * .6)) * .65 + fbm(p * 2.3 - float2(t * 1.4, t * .3)) * .35;
                float density = smoothstep(.25, .8, n);
                float sceneZ = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screen)));
                float fade = saturate((sceneZ - i.screen.z) / _Soft);
                float near = saturate((i.screen.z - 1.5) / 6);
                fixed3 col = lerp(_Glow.rgb, _Color.rgb, density);
                return fixed4(col, _Color.a * density * fade * near);
            }
            ENDCG
        }
    }
}
