Shader "Swamp/Water"
{
    // Opaque, flat-coloured liquid. Depth comes from the land's height map rather than the depth buffer, so it can take
    // part in the ink outlines like any other solid.
    Properties
    {
        _Deep ("Deep", Color) = (0.05, 0.14, 0.17, 1)
        _Shallow ("Shallow", Color) = (0.16, 0.33, 0.30, 1)
        _Foam ("Foam", Color) = (0.72, 0.80, 0.52, 1)
        _Glow ("Glow", Float) = 0
        _Level ("Level", Float) = 0
        _Depth ("Depth of the deep colour", Float) = 1.1
        _Speed ("Speed", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        HLSLINCLUDE
        #include "SwampCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Deep, _Shallow, _Foam;
            float _Glow, _Level, _Depth, _Speed;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_SwampLand); SAMPLER(sampler_SwampLand);
            float4 _SwampLandRect;              // xy: corner, z: size of the map in metres
            float4 _SwampRipples[24];           // xyz: where, w: when it started
            float4 _SwampSkyMid, _SwampSunColor, _SwampSunDir;

            struct Varyings { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; };
            Varyings Vert(float4 p : POSITION) { Varyings o; o.ws = TransformObjectToWorld(p.xyz); o.cs = TransformWorldToHClip(o.ws); return o; }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.ws.xz;
                float t = _Time.y * _Speed;
                float2 uv = (p - _SwampLandRect.xy) / _SwampLandRect.z;
                float land = SAMPLE_TEXTURE2D_LOD(_SwampLand, sampler_SwampLand, uv, 0).r;
                float wob = Noise2(p * 0.55 + t * 0.12);
                float depth = _Level - land + (wob - 0.5) * 0.22;
                // Roughly how many metres of water there are between here and the shore. Lines drawn by depth alone would
                // spread out into great smears wherever the bottom is flat.
                #define LAND(x, y) SAMPLE_TEXTURE2D_LOD(_SwampLand, sampler_SwampLand, uv + float2(x, y) / _SwampLandRect.z, 0).r
                float shore = depth / clamp(length(float2(LAND(0.6, 0) - LAND(-0.6, 0), LAND(0, 0.6) - LAND(0, -0.6))) / 1.2, 0.3, 1.2);

                float3 col = lerp(_Shallow.rgb, _Deep.rgb, floor(saturate(depth / _Depth) * 4 + 0.5) / 4);

                // Drifting contour lines, like the water in a woodcut.
                float n = Noise2(p * 0.35 + float2(t * 0.09, -t * 0.05)) * 0.7 + Noise2(p * 1.1 - t * 0.11) * 0.3;
                float contour = abs(frac(n * 5) - 0.5);
                float near = saturate(1.4 - distance(i.ws, _WorldSpaceCameraPos) * 0.022);
                col = lerp(col, lerp(col, _Foam.rgb, 0.28), (1 - Edge(0.035, contour)) * near);

                // Foam hugging the shore, with a second thinner line that breathes in and out.
                float breathe = sin(t * 0.9 + wob * 5) * 0.035;
                float foam = 1 - Edge(0.14 + breathe, shore);
                foam = max(foam, (Edge(0.36 + breathe * 2, shore) - Edge(0.42 + breathe * 2, shore)) * 0.55);

                float rings = 0;
                [loop] for (int k = 0; k < 24; k++)
                {
                    float age = _Time.y - _SwampRipples[k].w;
                    if (age < 0 || age > 1.6 || abs(_SwampRipples[k].y - _Level) > 1.2) continue;
                    float r = distance(p, _SwampRipples[k].xz);
                    float left = 1 - age / 1.6;
                    rings = max(rings, (1 - Edge(0.035 * left + 0.008, abs(r - 0.15 - age * 1.2))) * left);
                }
                foam = max(foam, floor(rings * 3 + 0.8) / 3 * 0.55);

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                float lit = Edge(0.5, sun.shadowAttenuation);
                float3 tone = lerp(_SwampShade.rgb + _SwampSky.rgb, _SwampMid.rgb, lit);

                float3 view = normalize(_WorldSpaceCameraPos - i.ws);
                float fres = pow(1 - saturate(view.y), 4);
                col = lerp(col, _SwampSkyMid.rgb * 0.8, floor(fres * 4 + 0.5) / 4 * 0.55 * (1 - _Glow));
                float2 sp = p * float2(0.9, 0.9);
                float sparkle = Noise2(sp * 2.1 + t * 0.35) * Noise2(sp * 3.7 - t * 0.28);
                float toSun = saturate(dot(normalize(float3(-view.x, 0, -view.z)), normalize(float3(_SwampSunDir.x, 0.001, _SwampSunDir.z))));
                float glint = Edge(0.56, sparkle * (0.55 + 0.75 * pow(toSun, 6)));

                float3 outc = col * tone;
                InputData inputData = (InputData)0;
                inputData.positionWS = i.ws;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                #if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)
                uint count = GetAdditionalLightsCount();
                float3 side = ddx(i.ws), up = ddy(i.ws);
                float3 wave = (float3(n, n + ddx(n), n + ddy(n)) - 0.5) * 0.25;
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, i.ws);
                    float3 reach = float3(l.distanceAttenuation, GetAdditionalLight(lightIndex, i.ws + side).distanceAttenuation, GetAdditionalLight(lightIndex, i.ws + up).distanceAttenuation) * 5 + wave;
                    outc += col * l.color * LampSteps(reach, float3(0.15, 0.6, 1.8), float3(0.2, 0.3, 0.5));
                LIGHT_LOOP_END
                #endif
                outc = lerp(outc, _Foam.rgb * lerp(tone, 1, 0.35), foam);
                outc = lerp(outc, _SwampSunColor.rgb, glint * lit * near * (1 - _Glow));
                outc = lerp(outc, lerp(col, _Foam.rgb, foam) * 1.35, _Glow);

                float d = distance(p, _WorldSpaceCameraPos.xz) + (Noise2(p * 0.08) - 0.5) * 9;
                float f = saturate((d - _SwampFogRange.x) / (_SwampFogRange.y - _SwampFogRange.x));
                f = 1 - (1 - f) * (1 - f);
                outc = ApplyFog(outc, floor(f * _SwampFogRange.z + 0.5) / _SwampFogRange.z * (1 - _Glow * 0.4));
                return half4(outc, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            float Frag(float4 cs : SV_POSITION) : SV_Target { return cs.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 Frag() : SV_Target { return half4(0, 1, 0, 0); }
            ENDHLSL
        }
    }
}
