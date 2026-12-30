Shader "Hidden/Swamp/Ink"
{
    // Full-screen finish: ink lines where depth or facing jumps, plus the hurt, focus and vignette overlays.
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off
        Pass
        {
            Name "Ink"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "SwampCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            float4 _SwampInk;       // x: line width in pixels, y: strength, z: hurt 0-1, w: focus 0-1
            float4 _SwampInkColor;
            float4 _SwampHurtColor;
            float4 _SwampRush;      // xy: where the strokes run from, in half screen heights from the middle, z: how many 0-1, w: how many would go all the way round

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.texcoord;
                float2 px = _BlitTexture_TexelSize.xy * _SwampInk.x;
                float3 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;

                float2 ox = float2(px.x, 0), oy = float2(0, px.y);
                float c = SampleSceneDepth(uv);
                float l = SampleSceneDepth(uv - ox), r = SampleSceneDepth(uv + ox), d = SampleSceneDepth(uv - oy), u = SampleSceneDepth(uv + oy);
                // Raw depth is a straight line across any flat surface, so its second difference only reacts to real edges,
                // even on ground seen at a glancing angle.
                float bend = max(abs(l + r - 2 * c), abs(u + d - 2 * c));
                float closest = max(max(max(l, r), max(u, d)), c);
                #if !UNITY_REVERSED_Z
                closest = 1 - min(min(min(l, r), min(u, d)), c);
                #endif
                float eye = LinearEyeDepth(c, _ZBufferParams);
                float edge = Edge(0.055, bend / max(closest, 1e-6));

                float3 n = SampleSceneNormals(uv);
                float turn = min(min(dot(n, SampleSceneNormals(uv - ox)), dot(n, SampleSceneNormals(uv + ox))), min(dot(n, SampleSceneNormals(uv - oy)), dot(n, SampleSceneNormals(uv + oy))));
                edge = max(edge, Edge(0.42, 1 - turn) * 0.75 * saturate(1.5 - eye * 0.05));

                float fade = saturate(1.15 - eye / max(1, _SwampFogRange.y));
                col = lerp(col, col * 0.22 + _SwampInkColor.rgb, edge * _SwampInk.y * fade);

                float2 q = (uv - 0.5) * 2;
                float rad = length(q * float2(0.92, 1));
                col *= 1 - 0.32 * smoothstep(0.75, 1.5, rad);

                // Speed: pale strokes streaming in from the edges, drawn anew a dozen times a second. None in the middle, where you look.
                float2 away = q * float2(_BlitTexture_TexelSize.z / _BlitTexture_TexelSize.w, 1) - _SwampRush.xy;
                float ray = atan2(away.y, away.x) / 6.28318 * _SwampRush.w, drawn = floor(_Time.y * 13);
                float begins = 1.15 - 0.45 * _SwampRush.z + 0.45 * Hash21(float2(drawn, floor(ray) + 7)), width = min(0.42, (rad - begins) * 0.75);
                float stroke = step(1 - 0.75 * _SwampRush.z, Hash21(float2(floor(ray), drawn))) * (1 - Edge(width, abs(frac(ray) - 0.5))) * step(0, width);
                col = lerp(col, float3(1, 0.96, 0.84), stroke * step(0.01, _SwampRush.z) * (0.3 + 0.35 * _SwampRush.z));

                // Focus: colour drains toward the edges of the view.
                float grey = dot(col, float3(0.3, 0.55, 0.15));
                col = lerp(col, grey * float3(0.75, 0.95, 1.15), _SwampInk.w * saturate(rad * 0.85 - 0.12));

                // Hurt: jagged flat spikes closing in from the border.
                float a = atan2(q.y, q.x);
                float spike = abs(frac(a * 3.5 + floor(_Time.y * 9) * 0.37) - 0.5) * 2 * (0.4 + 0.6 * Noise2(float2(a * 4, floor(_Time.y * 9))));
                float reach = 1.5 - _SwampInk.z * 0.62 - spike * 0.3 * saturate(_SwampInk.z * 2);
                col = lerp(col, _SwampHurtColor.rgb, Edge(reach, rad) * step(0.01, _SwampInk.z) * 0.85);

                col *= 0.985 + 0.03 * Hash21(floor(uv * _BlitTexture_TexelSize.zw / 2));   // paper grain
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
