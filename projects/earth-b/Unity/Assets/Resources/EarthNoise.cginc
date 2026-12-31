#ifndef EARTH_NOISE
#define EARTH_NOISE
float ebHash(float3 p)
{
    p = frac(p * float3(.1031, .103, .0973));
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z);
}

float ebNoise(float3 p)
{
    float3 cell = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float4 lower = float4(ebHash(cell), ebHash(cell + float3(1,0,0)),
                         ebHash(cell + float3(0,1,0)), ebHash(cell + float3(1,1,0)));
    cell.z += 1.0;
    float4 upper = float4(ebHash(cell), ebHash(cell + float3(1,0,0)),
                         ebHash(cell + float3(0,1,0)), ebHash(cell + float3(1,1,0)));
    float4 layer = lerp(lower, upper, f.z);
    return lerp(lerp(layer.x, layer.y, f.x), lerp(layer.z, layer.w, f.x), f.y);
}

float ebFractal(float3 p)
{
    return .55 * ebNoise(p) + .28 * ebNoise(p * 2.13 + 19.5) + .17 * ebNoise(p * 4.1 - 17.2);
}
#endif
