#ifndef POOLS_WATER_INCLUDED
#define POOLS_WATER_INCLUDED
// Shared water description. Mirrors WaterWaves.cs / WaterSystem.cs.

#define POOLS_MAX_BODIES 8
#define POOLS_MAX_RIPPLES 32
#define POOLS_MAX_PUDDLES 8
#define POOLS_SWELL 10
#define POOLS_WAVES 42
#define POOLS_CAUSTIC_WAVES 18
#define POOLS_IOR 1.333

int    _PoolsBodyCount;
float4 _PoolsBodyMin[POOLS_MAX_BODIES];      // xyz box min, w still level
float4 _PoolsBodyMax[POOLS_MAX_BODIES];      // xyz box max, w wave scale
float4 _PoolsBodyAbsorb[POOLS_MAX_BODIES];   // rgb absorption 1/m, w scattering 1/m
float4 _PoolsBodyScatter[POOLS_MAX_BODIES];  // rgb in-scattered radiance, w 1 = open surface
float  _PoolsTime;
float4 _PoolsWaveDir[POOLS_WAVES];           // kx kz omega phase
float4 _PoolsWaveAmp[POOLS_WAVES];           // height, |k|, slope
float4 _PoolsRipples[POOLS_MAX_RIPPLES];     // x z t0 amplitude
float4 _PoolsRippleData[POOLS_MAX_RIPPLES];  // level, wavelength
int    _PoolsRippleCount;
float4 _PoolsPuddles[POOLS_MAX_PUDDLES];     // x z radius amount
int    _PoolsPuddleCount;
float4 _PoolsCaustics;                       // submerged strength, strength above water

// ---------------------------------------------------------------- waves
float PoolsSwellHeight(float2 xz, float scale)
{
    float h = 0;
    [loop] for (int i = 0; i < POOLS_SWELL; i++)
    {
        float4 d = _PoolsWaveDir[i];
        h += _PoolsWaveAmp[i].x * sin(dot(d.xy, xz) - d.z * _PoolsTime + d.w);
    }
    return h * scale;
}

/// Slope of the whole spectrum. Waves smaller than the pixel footprint fade out; their slope variance is
/// returned so the caller can blur the reflection instead of letting it sparkle.
float2 PoolsWaveSlope(float2 xz, float2 dx, float2 dy, float scale, out float lostVariance)
{
    float2 s = 0; lostVariance = 0;
    [loop] for (int i = 0; i < POOLS_WAVES; i++)
    {
        float4 d = _PoolsWaveDir[i];
        float step = max(abs(dot(d.xy, dx)), abs(dot(d.xy, dy)));
        float w = saturate(1.6 - step * 0.75);
        float a = _PoolsWaveAmp[i].z;
        s += d.xy / _PoolsWaveAmp[i].y * (a * w * cos(dot(d.xy, xz) - d.z * _PoolsTime + d.w));
        lostVariance += 0.5 * a * a * (1 - w * w);
    }
    lostVariance *= scale * scale;
    return s * scale;
}

/// Expanding, dispersing and decaying packets. level selects which surface a packet belongs to.
float2 PoolsRippleSlope(float2 xz, float level, float footprint)
{
    float2 s = 0;
    [loop] for (int i = 0; i < _PoolsRippleCount; i++)
    {
        float4 r = _PoolsRipples[i];
        float age = _PoolsTime - r.z;
        if (age < 0 || age > 6 || abs(_PoolsRippleData[i].x - level) > 0.03) continue;
        float2 d = xz - r.xy;
        float dist = length(d) + 1e-4;
        float lambda = _PoolsRippleData[i].y;
        float k = 6.2831853 / lambda;
        float omega = sqrt(9.81 * k + 7.3e-5 * k * k * k);
        float front = (0.5 * omega / k + 0.06) * age;            // group velocity
        float width = lambda * (0.75 + 1.7 * age);
        float q = (dist - front) / width;
        if (abs(q) > 2.6) continue;
        float env = r.w * exp(-age * 0.85) * exp(-q * q) * rcp(sqrt(1 + dist / lambda)) * saturate(dist / (0.35 * lambda)) * saturate(2 - footprint * k);
        float ph = k * dist - omega * age;
        s += d / dist * env * (-k * sin(ph) - 2 * q / width * cos(ph));
    }
    return s;
}

// ---------------------------------------------------------------- bodies
/// Index of the body containing p (walls sit exactly on the box, hence the skin). -1 when dry.
int PoolsFindBody(float3 p, float skin, out float depthBelow)
{
    depthBelow = 0;
    [loop] for (int i = 0; i < _PoolsBodyCount; i++)
    {
        float3 mn = _PoolsBodyMin[i].xyz - skin, mx = _PoolsBodyMax[i].xyz + float3(skin, 0.3, skin);
        if (all(p >= mn) && all(p <= mx)) { depthBelow = _PoolsBodyMin[i].w - p.y; return i; }
    }
    return -1;
}

/// Signed horizontal distance to the nearest open water rectangle (positive = on the deck).
float PoolsShoreDistance(float3 p)
{
    float best = 1e3;
    [loop] for (int i = 0; i < _PoolsBodyCount; i++)
    {
        if (_PoolsBodyScatter[i].w < 0.5 || abs(_PoolsBodyMin[i].w - p.y) > 0.6) continue;
        float2 q = max(_PoolsBodyMin[i].xz - p.xz, p.xz - _PoolsBodyMax[i].xz);
        best = min(best, length(max(q, 0)) + min(max(q.x, q.y), 0));
    }
    return best;
}

// ---------------------------------------------------------------- caustics
/// Ray density on a receiver at 'travel' metres below (or reflected from) the surface: the surface acts as a thin
/// lens, x = p + f * grad h(p). Two fixed point steps invert the map, 1/|det J| is the focusing. Mean ~ 1.
float PoolsCausticPattern(float2 xz, float focal, float scale, float footprint)
{
    float2 p = xz; float2 g; float3 H = 0;
    [loop] for (int it = 0; it < 3; it++)
    {
        g = 0; H = 0;
        [loop] for (int i = 4; i < 4 + POOLS_CAUSTIC_WAVES; i++)
        {
            float4 d = _PoolsWaveDir[i]; float4 a = _PoolsWaveAmp[i];
            float w = saturate(1.5 - footprint * a.y * 0.6);
            float sn, cs; sincos(dot(d.xy, p) - d.z * _PoolsTime + d.w, sn, cs);
            g += d.xy * (a.x * w * cs);
            H -= float3(d.x * d.x, d.y * d.y, d.x * d.y) * (a.x * w * sn);
        }
        if (it < 2) p = xz - focal * scale * g;
    }
    H *= focal * scale;
    float det = (1 + H.x) * (1 + H.y) - H.z * H.z;
    return min(rcp(abs(det) + 0.12), 5.0) * 1.05;
}

// ---------------------------------------------------------------- noise
float PoolsHash(float2 p) { float3 q = frac(float3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float3 PoolsHash3(float2 p) { float3 q = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yxz + 33.33); return frac((q.xxy + q.yzz) * q.zyx); }
float PoolsNoise(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
    return lerp(lerp(PoolsHash(i), PoolsHash(i + float2(1, 0)), f.x), lerp(PoolsHash(i + float2(0, 1)), PoolsHash(i + 1), f.x), f.y);
}
float PoolsFbm(float2 p) { return 0.55 * PoolsNoise(p) + 0.3 * PoolsNoise(p * 2.17 + 11.3) + 0.15 * PoolsNoise(p * 4.9 + 3.7); }

// ---------------------------------------------------------------- optics
/// Unpolarised dielectric Fresnel, n1 -> n2. 1 on total internal reflection.
float PoolsFresnel(float cosI, float n1, float n2)
{
    float eta = n1 / n2; float s2 = eta * eta * (1 - cosI * cosI);
    if (s2 >= 1) return 1;
    float cosT = sqrt(1 - s2);
    float a = (n1 * cosI - n2 * cosT) / (n1 * cosI + n2 * cosT);
    float b = (n1 * cosT - n2 * cosI) / (n1 * cosT + n2 * cosI);
    return 0.5 * (a * a + b * b);
}

float3 PoolsTransmittance(int body, float dist) { return exp(-(_PoolsBodyAbsorb[body].rgb + _PoolsBodyAbsorb[body].w) * dist); }

/// Light scattered towards the viewer along a path of length dist whose mean depth is given.
float3 PoolsInscatter(int body, float dist, float meanDepth)
{
    float3 sigma = _PoolsBodyAbsorb[body].rgb + _PoolsBodyAbsorb[body].w;
    float3 amount = _PoolsBodyAbsorb[body].w / sigma * (1 - exp(-sigma * dist));
    return _PoolsBodyScatter[body].rgb * amount * exp(-_PoolsBodyAbsorb[body].rgb * max(meanDepth, 0));
}

/// Same for a ray that starts at o in body and may pass from one body into the next (pool, flooded passage, tank).
/// Every stretch scatters with the radiance of the water it is in, so nothing changes at once when the eye crosses over.
float3 PoolsInscatterAlong(int body, float3 o, float3 d, float dist, float meanDepth)
{
    float3 sigma = _PoolsBodyAbsorb[body].rgb + _PoolsBodyAbsorb[body].w; float3 rest = 1 - exp(-sigma * dist), sum = 0; float3 inv = rcp(abs(d) > 1e-5 ? d : 1e-5);
    [loop] for (int i = 0; i < _PoolsBodyCount; i++)
    {
        float3 a = (_PoolsBodyMin[i].xyz - o) * inv, b = (_PoolsBodyMax[i].xyz + float3(0, 0.05, 0) - o) * inv, lo = min(a, b), hi = max(a, b);
        float t0 = clamp(max(lo.x, max(lo.y, lo.z)), 0, dist), t1 = clamp(min(hi.x, min(hi.y, hi.z)), 0, dist); if (t1 <= t0) continue;
        float3 w = exp(-sigma * t0) - exp(-sigma * t1); sum += _PoolsBodyScatter[i].rgb * w; rest -= w;
    }
    sum += _PoolsBodyScatter[body].rgb * max(rest, 0);
    return sum * (_PoolsBodyAbsorb[body].w / sigma) * exp(-_PoolsBodyAbsorb[body].rgb * max(meanDepth, 0));
}

/// Distance along a ray to the inside of an axis aligned box.
float PoolsBoxExit(float3 o, float3 d, float3 mn, float3 mx)
{
    float3 inv = rcp(abs(d) > 1e-5 ? d : 1e-5);
    float3 t = max((mn - o) * inv, (mx - o) * inv);
    return max(min(t.x, min(t.y, t.z)), 0.05);
}
#endif
