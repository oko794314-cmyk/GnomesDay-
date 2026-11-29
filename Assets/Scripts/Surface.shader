// Storybook-realism surface: world-space triplanar detail texture (x2 detail over the authored palette colour and the
// Blender vertex paint), triplanar normal map, an optional "top" layer (moss / grass) on upward faces, and a ground mode
// that uses the vertex paint itself to choose grass (green paint) or soil (brown paint). Standard PBS lighting, so light
// probes, reflection probes, shadows and fog all apply. GPU instancing on.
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
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 300
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert addshadow
        #pragma target 3.5
        #pragma multi_compile_instancing

        sampler2D _MainTex, _BumpMap, _TopTex, _TopBump;
        half _BumpScale, _Scale, _DetailContrast, _TopScale, _TopAmount, _TopSharp, _GroundMode, _Glossiness, _Metallic, _PaintAmount, _Wind;
        fixed4 _TopColor;
        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(fixed4, _Color)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Glow)
        UNITY_INSTANCING_BUFFER_END(Props)

        struct Input { float3 worldPos; float3 wN; float3 wT; float3 wB; float4 paint; };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            if (_Wind > 0)
            {
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                float h = max(v.vertex.y, 0);
                float s = sin(_Time.y * 1.7 + wp.x * .35 + wp.z * .27) + .4 * sin(_Time.y * 3.1 + wp.z * .9);
                v.vertex.xz += s * _Wind * h * h;
            }
            o.wN = UnityObjectToWorldNormal(v.normal);
            o.paint = v.color;
            // meshes from Blender may carry no tangents: build a stable one so the tangent-space conversion below works
            float3 t = abs(v.normal.y) < .95 ? cross(v.normal, float3(0,1,0)) : cross(v.normal, float3(1,0,0));
            v.tangent = float4(normalize(t), 1);
            o.wT = UnityObjectToWorldDir(v.tangent.xyz);
            o.wB = cross(o.wN, o.wT) * (v.tangent.w * unity_WorldTransformParams.w);
        }

        // triplanar sample with whiteout-blended normals, returns albedo; n gets the world-space normal
        float3 tri(sampler2D albedo, sampler2D bump, float3 p, float3 N, float sc, out float3 n)
        {
            float3 w = pow(abs(N), 4); w /= (w.x + w.y + w.z);
            float2 ux = p.zy * sc, uy = p.xz * sc, uz = p.xy * sc;
            float3 a = tex2D(albedo, ux).rgb * w.x + tex2D(albedo, uy).rgb * w.y + tex2D(albedo, uz).rgb * w.z;
            float3 tx = UnpackNormalWithScale(tex2D(bump, ux), _BumpScale);
            float3 ty = UnpackNormalWithScale(tex2D(bump, uy), _BumpScale);
            float3 tz = UnpackNormalWithScale(tex2D(bump, uz), _BumpScale);
            tx = float3(tx.xy + N.zy, abs(tx.z) * N.x);
            ty = float3(ty.xy + N.xz, abs(ty.z) * N.y);
            tz = float3(tz.xy + N.xy, abs(tz.z) * N.z);
            n = normalize(tx.zyx * w.x + ty.xzy * w.y + tz.xyz * w.z);
            return a;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 N = normalize(IN.wN);
            float3 p = IN.worldPos;
            float3 nBase, nTop;
            float3 det = tri(_MainTex, _BumpMap, p, N, _Scale, nBase);
            float3 top = tri(_TopTex, _TopBump, p, N, _TopScale, nTop);
            det = lerp(.5, det, _DetailContrast) * 2;
            top = lerp(.5, top, _DetailContrast) * 2;

            fixed4 col = UNITY_ACCESS_INSTANCED_PROP(Props, _Color);
            float3 paint = dot(IN.paint.rgb, IN.paint.rgb) > .02 ? IN.paint.rgb : float3(1,1,1);
            float3 tint = col.rgb * lerp(float3(1,1,1), paint, _PaintAmount);

            // top layer: upward faces, broken up by the top texture's own luminance
            float topMask = saturate((N.y - (1 - _TopAmount)) * _TopSharp + (dot(top, .333) - 1) * 1.5);
            topMask *= step(.001, _TopAmount);
            // ground mode: green paint = grass, brown/grey paint = soil (detail texture), steep = soil
            float green = saturate((paint.g - max(paint.r, paint.b) * .92) * 9) * smoothstep(.45, .8, N.y);
            topMask = lerp(topMask, green, _GroundMode);

            float3 baseCol = tint * det;
            float3 topCol = _GroundMode > .5 ? paint * col.rgb * top : _TopColor.rgb * top;
            o.Albedo = saturate(lerp(baseCol, topCol, topMask));
            float3 wn = normalize(lerp(nBase, nTop, topMask));
            // world normal -> tangent space of this surface (same basis the surface shader builds from the tangent set in vert)
            float3 tn = float3(dot(wn, normalize(IN.wT)), dot(wn, normalize(IN.wB)), dot(wn, N));
            o.Normal = tn / max(length(tn), 1e-4);
            o.Smoothness = _Glossiness * lerp(1, .6, topMask);
            o.Metallic = _Metallic;
            o.Emission = UNITY_ACCESS_INSTANCED_PROP(Props, _Glow).rgb;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
