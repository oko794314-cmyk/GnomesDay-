Shader "Gnomes Day/LightShaft"
{
    // Soft additive volume-light card: sun shafts through canopies, the glow of the misty gorge.
    // Fades with the mesh's vertical UV (v = 0 at the source, 1 at the far end), at grazing angles, and near geometry.
    Properties
    {
        [HDR] _Color ("Tint", Color) = (1, 0.85, 0.55, 0.35)
        _Fade ("Edge softness", Range(0.1, 4)) = 1.6
        _Drift ("Dust drift speed", Float) = 0.04
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            fixed4 _Color; float _Fade, _Drift;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float facing : TEXCOORD1; float3 wpos : TEXCOORD2; UNITY_FOG_COORDS(3) };
            v2f vert(appdata v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                float3 n = UnityObjectToWorldNormal(v.normal);
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.wpos = wp;
                o.facing = abs(dot(normalize(_WorldSpaceCameraPos - wp), n));
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            float hash(float2 p) { return frac(sin(dot(p, float2(41.3, 289.1))) * 45758.5); }
            fixed4 frag(v2f i) : SV_Target
            {
                float along = saturate(1 - i.uv.y);
                float across = 1 - abs(i.uv.x * 2 - 1);
                float soft = pow(saturate(across), _Fade) * pow(along, .8) * smoothstep(0, .15, i.uv.y + .02);
                float dust = .85 + .15 * sin(i.wpos.y * 3 + _Time.y * _Drift * 60 + hash(floor(i.wpos.xz)) * 6.28);
                fixed4 c = _Color * _Color.a * soft * dust * pow(i.facing, .6);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c, fixed4(0,0,0,0));
                return c;
            }
            ENDCG
        }
    }
}
