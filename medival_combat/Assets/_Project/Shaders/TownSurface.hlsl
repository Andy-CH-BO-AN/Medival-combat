#ifndef MEDIEVAL_TOWN_SURFACE_INCLUDED
#define MEDIEVAL_TOWN_SURFACE_INCLUDED

// Shared by the medieval town's surfaces (TownLit, TownGround). Include after URP's Lighting.hlsl.

float Hash(float2 p)
{
    float3 q = frac(p.xyx * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
}

// Two octaves of noise, each settling to its average before it is finer than the pixels.
float Settled(float2 p)
{
    float w = max(max(fwidth(p.x), fwidth(p.y)), 1e-5);
    float2 seen = saturate(1.5 - w * float2(1.5, 3.6));
    return 0.65 * lerp(0.5, Noise(p + 7.3), seen.x) + 0.35 * lerp(0.5, Noise(p * 2.37 + 51.7), seen.y);
}

// The normal map's bend, in a frame built from how the UVs run across the screen.
half3 Bend(half3 n, float3 p, float2 uv, half3 normalTS)
{
    float3 dpx = ddx(p), dpy = ddy(p);
    float2 dux = ddx(uv), duy = ddy(uv);
    float3 r1 = cross(dpy, n), r2 = cross(n, dpx);
    float3 t = r1 * dux.x + r2 * duy.x, b = r1 * dux.y + r2 * duy.y;
    float s = rsqrt(max(max(dot(t, t), dot(b, b)), 1e-20)) * (dot(cross(dpx, dpy), n) < 0 ? -1 : 1);
    return (half3)normalize(t * s * normalTS.x + b * s * normalTS.y + n * normalTS.z);
}

InputData TownInput(float4 positionCS, float3 positionWS, half3 n)
{
    InputData data = (InputData)0;
    data.positionWS = positionWS;
    data.positionCS = positionCS;
    data.normalWS = n;
    data.viewDirectionWS = (half3)GetWorldSpaceNormalizeViewDir(positionWS);
    data.shadowCoord = TransformWorldToShadowCoord(positionWS);
    data.bakedGI = SampleSH(n);
    data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    data.shadowMask = half4(1, 1, 1, 1);
    data.preExposureMultiplier = 1;
    return data;
}

#endif
