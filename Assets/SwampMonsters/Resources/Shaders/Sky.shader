Shader "Swamp/Sky"
{
    // A flat poster sky: stepped gradient, a big ringed sun, cloud streaks and three layers of far-off trees.
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "SwampCommon.hlsl"

            float4 _SwampSkyTop, _SwampSkyMid, _SwampSunColor, _SwampSunDir;   // sun dir w: disc size
            float4 _SwampSkyDetail;                                           // x: stars, y: cloud amount, z: tree darkness

            struct Varyings { float4 cs : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings Vert(float4 p : POSITION)
            {
                Varyings o;
                o.cs = TransformObjectToHClip(p.xyz);
                o.dir = p.xyz;
                return o;
            }

            // Everything here goes once round the horizon and has to meet itself, so noise is read off a circle and trees are
            // counted in whole numbers.
            float Round(float2 h, float freq, float y) { return Noise3(float3(h * freq, y)); }

            float Treeline(float2 h2, float turn, float seed, float scale)
            {
                float broad = Round(h2, 3 * scale, seed * 3.1);
                float x = turn * floor(138 * scale);
                float cell = floor(x), f = frac(x);
                float h = Hash21(float2(cell, seed));
                float pine = max(0, 1 - abs(f - 0.5) * (2.2 + h * 1.5)) * h;      // pointed crowns
                float round = sqrt(saturate(1 - pow(abs(f - 0.5) * 2, 2))) * Hash21(float2(cell, seed + 3)) * 0.7;
                return broad * 0.6 + max(pine, round) * 0.55;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float2 flat = normalize(d.xz + 1e-5);
                float turn = frac(atan2(d.x, d.z) / 6.2831853 + 1);
                float wobble = (Round(flat, 5, 3) - 0.5) * 0.05;
                float t = saturate((d.y + wobble * (1 - d.y)) * 1.5);
                t = floor(pow(t, 0.7) * 9 + 0.5) / 9;
                float3 col = t < 0.45 ? lerp(_SwampFogFar.rgb, _SwampSkyMid.rgb, t / 0.45) : lerp(_SwampSkyMid.rgb, _SwampSkyTop.rgb, (t - 0.45) / 0.55);

                if (d.y > 0.02)
                {
                    float2 cell = d.xz / (d.y + 0.35) * 26;
                    float star = Hash21(floor(cell));
                    float2 q = frac(cell) - 0.5;
                    col += _SwampSkyDetail.x * step(0.965, star) * Edge(-0.09 * frac(star * 57), -(abs(q.x) + abs(q.y))) * (0.4 + 0.6 * frac(star * 91));
                }

                float s = dot(d, normalize(_SwampSunDir.xyz));
                float size = _SwampSunDir.w;
                float ang = acos(clamp(s, -1, 1));
                col = lerp(col, _SwampSunColor.rgb, 0.10 * (1 - Edge(size * 4.2, ang)) + 0.13 * (1 - Edge(size * 2.6, ang)) + 0.18 * (1 - Edge(size * 1.6, ang)));
                float disc = 1 - Edge(size, ang);
                float crater = Edge(0.62, Noise3(d * 26)) * _SwampSkyDetail.x;
                col = lerp(col, _SwampSunColor.rgb * (1.25 - crater * 0.35), disc);

                float sn, cs;
                sincos(_Time.y * 0.002, sn, cs);
                float2 drift = float2(flat.x * cs - flat.y * sn, flat.x * sn + flat.y * cs);
                float cloud = Round(drift, 3.2, d.y * 17) * 0.65 + Round(drift.yx, 9, d.y * 42) * 0.35;
                float band = saturate(1 - abs(d.y - 0.27) * 4.2);
                float c1 = Edge(1.02 - _SwampSkyDetail.y * 0.5 * band - 0.12, cloud), c2 = Edge(1.09 - _SwampSkyDetail.y * 0.5 * band - 0.1, cloud);
                col = lerp(col, lerp(col, _SwampSunColor.rgb, 0.35), c1 * band * 0.8);
                col = lerp(col, lerp(col, _SwampSunColor.rgb, 0.6), c2 * band * 0.8);

                float3 dark = _SwampFogNear.rgb * 0.55;
                for (int k = 0; k < 3; k++)
                {
                    float h = 0.15 - k * 0.042 + Treeline(flat, turn, 1.7 + k * 5.3, 1 + k * 0.35) * (0.13 - k * 0.022);
                    // Mist lies at their feet, in steps like everything else.
                    float clear = saturate(floor((d.y + 0.012) * 90 + 1) / 5);
                    col = lerp(col, lerp(_SwampFogFar.rgb, dark, (k + 1) * _SwampSkyDetail.z * lerp(0.15, 1, clear)), 1 - Edge(h, d.y));
                }
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
