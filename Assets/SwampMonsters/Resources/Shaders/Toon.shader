Shader "Swamp/Toon"
{
    // Flat vertex colour in three hard bands of light. Alpha 1 = lit normally, 0 = glows.
    Properties
    {
        _Flash ("Hit flash", Range(0, 1)) = 0
        _ViewModel ("Held by the player", Float) = 0
        _Sway ("Sway in the wind", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "SwampCommon.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _Flash;
            float _ViewModel;
            float _Sway;
            float _Cull;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float4 color      : COLOR;
            float2 paint      : TEXCOORD0;   // x: grime, y: random per face
            float4 anchor     : TEXCOORD1;   // scenery only. xyz: the object's own centre, w: 1
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float3 SwayedPosition(Attributes v)
        {
            float3 ws = TransformObjectToWorld(v.positionOS.xyz);
            float h = saturate((ws.y - v.anchor.y) * 0.35) * _Sway;
            float t = _Time.y * 1.3 + v.anchor.x * 0.7 + v.anchor.z * 0.4;
            ws.xz += float2(sin(t), cos(t * 0.8 + 1.7)) * h * 0.12;
            return ws;
        }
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

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 color      : TEXCOORD2;
                float4 pattern    : TEXCOORD3;   // xyz: where to sample the grime, w: how much
                nointerpolation float3 flat : TEXCOORD4;   // x: fog, y: random per face, z: 1 if it can move
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = SwayedPosition(v);
                o.positionCS = ClipPosition(o.positionWS, _ViewModel);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = float4(SRGBToLinear(v.color.rgb), v.color.a);
                o.pattern = float4(v.positionOS.xyz, v.paint.x);
                float3 anchor = v.anchor.w > 0.5 ? v.anchor.xyz : TransformObjectToWorld(float3(0, 0, 0));
                o.flat = float3(FogStep(anchor) * (1 - _ViewModel), v.paint.y, v.anchor.w > 0.5 ? 0 : 1);
                return o;
            }

            // How strongly a lamp reaches a point on a face.
            float Reach(uint lamp, float3 at, float3 n)
            {
                Light l = GetAdditionalLight(lamp, at);
                return l.distanceAttenuation * saturate(dot(n, l.direction) * 0.6 + 0.4) * 6;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.normalWS) * (front ? 1 : -1);
                float3 albedo = i.color.rgb;

                // Flat blotches and flecks instead of a texture.
                float big = Noise3(i.pattern.xyz * 1.9 + 7);
                float small = Noise3(i.pattern.xyz * 8.5);
                float grime = Edge(0.6, big * 0.8 + small * 0.25) * 0.17 + Edge(0.83, small) * 0.12;
                albedo *= 1 - grime * i.pattern.w;
                albedo *= 0.94 + 0.12 * i.flat.y;

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS), i.positionWS, half4(1, 1, 1, 1));
                float shadow = Edge(0.5, sun.shadowAttenuation);
                float ndl = dot(n, sun.direction);
                float lit = Edge(0.06, ndl) * shadow, bright = Edge(0.62, ndl) * shadow;

                // Even in shadow, faces that look at the sky are a step lighter, so shapes stay readable.
                float3 shade = _SwampShade.rgb + _SwampSky.rgb * (Edge(0.35, n.y) * 0.6 + Edge(-0.35, n.y) * 0.4);
                float3 tone = lerp(shade, _SwampMid.rgb, lit);
                tone = lerp(tone, _SwampLit.rgb, bright);

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                #if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)
                uint count = GetAdditionalLightsCount();
                float3 side = ddx(i.positionWS), up = ddy(i.positionWS);
                LIGHT_LOOP_BEGIN(count)
                    float3 reach = float3(Reach(lightIndex, i.positionWS, n), Reach(lightIndex, i.positionWS + side, n), Reach(lightIndex, i.positionWS + up, n));
                    tone += GetAdditionalLight(lightIndex, i.positionWS).color * LampSteps(reach, float3(0.12, 0.45, 1.3), float3(0.16, 0.24, 0.42));
                LIGHT_LOOP_END
                #endif

                // Creatures get a bright edge on faces turned away from the camera, so they stand out even against the sun.
                float3 view = normalize(_WorldSpaceCameraPos - i.positionWS);
                float rim = Edge(0.66, 1 - saturate(dot(n, view))) * Edge(-0.35, ndl + n.y * 0.4) * i.flat.z * (1 - _ViewModel);
                tone += _SwampLit.rgb * 0.38 * rim * (1 - lit * 0.6);

                float glow = 1 - i.color.a;
                float3 color = lerp(albedo * tone, albedo * 1.7, glow);

                float mist = saturate((_SwampFogRange.w - i.positionWS.y) * 0.5) * saturate(distance(i.positionWS, _WorldSpaceCameraPos) * 0.03 - 0.3) * (1 - _ViewModel);
                color = ApplyFog(color, max(i.flat.x, floor(mist * 3 + 0.5) / 3 * 0.35) * (1 - glow * 0.6));
                color = lerp(color, float3(1.6, 1.5, 1.2), Edge(0.35, _Flash));
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;

            float4 Vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = SwayedPosition(v);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - ws);
                #else
                float3 l = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, n, l)));
            }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(Attributes v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); return ClipPosition(SwayedPosition(v), _ViewModel); }
            float Frag(float4 cs : SV_POSITION) : SV_Target { return cs.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = ClipPosition(SwayedPosition(v), _ViewModel);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
