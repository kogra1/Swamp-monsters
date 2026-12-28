Shader "Swamp/Flat"
{
    // Unlit vertex colour for things that are drawn rather than lit: slashes, impact stars, cut guides.
    Properties { _Tint ("Tint", Color) = (1, 1, 1, 1) _Boost ("Brightness", Float) = 1 [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Z test", Float) = 4 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off ZTest [_ZTest]
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "SwampCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint; float _Boost; float _ZTest;
            CBUFFER_END
            struct V { float4 cs : SV_POSITION; float4 c : COLOR; };
            V Vert(float4 p : POSITION, float4 c : COLOR) { V o; o.cs = TransformObjectToHClip(p.xyz); o.c = float4(SRGBToLinear(c.rgb), c.a) * _Tint; return o; }
            half4 Frag(V i) : SV_Target { return half4(i.c.rgb * _Boost, i.c.a); }
            ENDHLSL
        }
    }
}
