// Soft additive light beam for LineRenderers (the golden acorn's guiding beam, the Great Oak's sky beacon).
// LineRenderer UVs: x runs along the line (0 at the source), y across it. Fades along the beam, soft across it, with a
// slow travelling shimmer; fog keeps it part of the air instead of a flat sticker.
Shader "Gnomes Day/Beam"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1.6, 1.1, 0.35, 0.6)
        _Fade ("Fade along", Range(0.2, 6)) = 1.4
        _Shimmer ("Shimmer speed", Float) = 1.2
    }
    SubShader
    {
        Tags { "Queue"="Transparent+15" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; float _Fade, _Shimmer;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; half fog : TEXCOORD1; };
            V Vert(A v)
            {
                V o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv; o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                float along = pow(saturate(1 - i.uv.x), _Fade);
                float across = 1 - abs(i.uv.y * 2 - 1);
                across = across * across * (3 - 2 * across);
                float shimmer = .75 + .25 * sin(i.uv.x * 40 - _Time.y * _Shimmer * 6);
                half3 c = _Color.rgb * _Color.a * i.color.rgb * i.color.a * along * across * shimmer;
                c = MixFogColor(c, half3(0, 0, 0), i.fog);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
