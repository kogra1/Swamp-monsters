#ifndef SWAMP_COMMON_INCLUDED
#define SWAMP_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

// Set for the whole scene by Mood.cs. Colours arrive already converted to linear.
float4 _SwampShade, _SwampMid, _SwampLit, _SwampSky;
float4 _SwampFogNear, _SwampFogFar;
float4 _SwampFogRange;      // start, end, number of steps, height of the ground mist
float4 _SwampFlashlight;    // colour of the glow carried by the player

float Hash31(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z);
}

float Noise3(float3 p)
{
    float3 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(
        lerp(lerp(Hash31(i), Hash31(i + float3(1, 0, 0)), f.x), lerp(Hash31(i + float3(0, 1, 0)), Hash31(i + float3(1, 1, 0)), f.x), f.y),
        lerp(lerp(Hash31(i + float3(0, 0, 1)), Hash31(i + float3(1, 0, 1)), f.x), lerp(Hash31(i + float3(0, 1, 1)), Hash31(i + float3(1, 1, 1)), f.x), f.y), f.z);
}

float Hash21(float2 p)
{
    float3 q = frac(float3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float Noise2(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
}

// A hard edge that is still smooth across about one pixel.
float Edge(float threshold, float x)
{
    float w = max(fwidth(x), 1e-4);
    return saturate((x - threshold) / w + 0.5);
}

// Lamp light in three hard steps. x: what the lamp does here, one pixel to the side, and one pixel up. The softness of the
// edges comes from those, since fwidth is no use while looping over lamps: the pixel next door may be busy with another one.
float LampSteps(float3 x, float3 at, float3 amount)
{
    float w = max(abs(x.y - x.x) + abs(x.z - x.x), 1e-4);
    return dot(saturate((x.x - at) / w + 0.5), amount);
}

// Fog comes in flat steps, and each object takes one step as a whole, so distance reads as layers of cut paper.
float FogStep(float3 anchorWS)
{
    float d = distance(anchorWS.xz, _WorldSpaceCameraPos.xz);
    float f = saturate((d - _SwampFogRange.x) / max(0.01, _SwampFogRange.y - _SwampFogRange.x));
    f = 1 - (1 - f) * (1 - f);
    return floor(f * _SwampFogRange.z + 0.5) / _SwampFogRange.z;
}

float3 ApplyFog(float3 color, float f)
{
    return lerp(color, lerp(_SwampFogNear.rgb, _SwampFogFar.rgb, f), f);
}

// Weapons are squeezed into the front of the depth range so they never poke into walls.
float4 ClipPosition(float3 positionWS, float viewModel)
{
    float4 cs = TransformWorldToHClip(positionWS);
#if UNITY_REVERSED_Z
    cs.z = lerp(cs.z, cs.z * 0.1 + cs.w * 0.9, viewModel);
#else
    cs.z = lerp(cs.z, cs.z * 0.1 - cs.w * 0.9, viewModel);
#endif
    return cs;
}

#endif
