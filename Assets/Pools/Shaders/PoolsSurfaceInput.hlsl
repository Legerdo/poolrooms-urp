#ifndef POOLS_SURFACE_INPUT_INCLUDED
#define POOLS_SURFACE_INPUT_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
#include "PoolsWater.hlsl"

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    float4 _MaskMap_ST;
    half4  _BaseColor, _BaseColorB, _GroutColor;
    half4  _EmissionColor;
    float  _TileSize, _ColorVariation, _TileTilt, _BumpScale;
    float  _Metallic, _SmoothnessScale, _Wetness, _WaterContact;
    float  _Cutoff;
CBUFFER_END

TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);

struct PoolsSurface
{
    half3 albedo, specular, normalTS, giScale;
    half  smoothness, occlusion;
    half  wetMetal;      // submerged steel: lit as a mirror of the pool around it
    bool  submerged;
};

/// uv is in metres, continuous across walls, floors and stairs.
PoolsSurface EvaluatePoolsSurface(float2 uv, float3 positionWS, half3 normalWS, float footprint)
{
    PoolsSurface o;
    float2 muv = uv * _BaseMap_ST.xy + _BaseMap_ST.zw, gx = ddx(muv), gy = ddy(muv);
    // The sheet holds 8 x 8 (16 x 16) tiles. Each tile on the wall shows a random one of them, so the sheet never repeats visibly.
    float2 tid = 0;
    if (_TileSize > 0.001) { tid = floor(uv / _TileSize + 1e-3); float per = round(1 / (_TileSize * _BaseMap_ST.x)); muv += floor(PoolsHash3(tid + 37.0).xy * per) / per; }
    half3 tex = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, muv, gx, gy).rgb;
    half4 mask = SAMPLE_TEXTURE2D_GRAD(_MaskMap, sampler_MaskMap, muv, gx, gy);          // AO, smoothness, grout, height
    half3 n = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, muv, gx, gy), _BumpScale);

    half grout = mask.b;
    half3 glaze = _BaseColor.rgb;
    half smooth01 = mask.g * _SmoothnessScale;
    if (_TileSize > 0.001)
    {
        // every tile is its own slightly different, slightly tilted piece; fades before it can alias
        // (the id must not depend on the normal: on pillars and coves that would cut one tile into stripes)
        half3 h = (half3)PoolsHash3(tid);
        half keep = saturate(2.0 - footprint / _TileSize * 3.0);
        glaze = lerp(_BaseColor.rgb, _BaseColorB.rgb, lerp(0.5, h.x, keep));
        glaze *= 1 + (h.y - 0.5) * _ColorVariation * keep;
        n.xy += (h.yz - 0.5) * (2 * _TileTilt * keep * (1 - grout));
        smooth01 *= 1 - 0.03 * h.z * (1 - grout);
    }
    half3 albedo = tex * lerp(glaze, _GroutColor.rgb, grout);
    half f0 = 0.04;
    half film = 0, damp = 0;
    o.giScale = 1; o.submerged = false;

    float depth; int body = PoolsFindBody(positionWS, 0.05, depth);
    if (body >= 0 && _PoolsBodyScatter[body].w > 0.5) depth += PoolsSwellHeight(positionWS.xz, _PoolsBodyMax[body].w);
    if (body >= 0 && depth > 0)
    {
        // Under water: index matching removes most of the glaze reflection; the light that reaches the tile has
        // crossed 'depth' metres of water. The view path is NOT applied here (surface shader / underwater pass do).
        o.submerged = true;
        f0 = 0.0036; smooth01 = 0; damp = 1;
        o.giScale = exp(-_PoolsBodyAbsorb[body].rgb * depth * 1.15);
        if (_PoolsCaustics.x > 0)
        {
            float up = saturate(normalWS.y);
            float2 q = positionWS.xz + normalWS.xz * (depth * 0.55);
            float c = PoolsCausticPattern(q, 0.25 * clamp(depth, 0.25, 2.0) * 2.1, max(_PoolsBodyMax[body].w, 0.35), footprint);
            float amount = _PoolsCaustics.x * lerp(0.45, 1, up) * smoothstep(0.02, 0.5, depth) * exp(-depth * 0.22);
            amount *= _PoolsBodyScatter[body].w > 0.5 ? 1 : 0;
            o.giScale *= max(1 + (c - 1) * amount, 0.25);
        }
    }
    else if (_WaterContact > 0)
    {
        // Above the line: damp band on walls, splash zone on decks, thin films on floors.
        float noise = PoolsFbm(positionWS.xz * 1.7 + positionWS.y * 2.3);
        if (body >= 0) damp = 1 - smoothstep(0.0, 0.10, -depth - 0.03 * noise);
        float flat01 = saturate(normalWS.y * 4 - 3);
        if (flat01 > 0)
        {
            float field = -1;
            float shore = PoolsShoreDistance(positionWS);
            field = (1.15 - shore / 0.55) * 0.55 + (PoolsFbm(positionWS.xz * 0.9 + 7.1) - 0.56) * 2.0;
            field = lerp(-1, field, step(shore, 1.6));
            for (int i = 0; i < _PoolsPuddleCount; i++)
            {
                float2 d = (positionWS.xz - _PoolsPuddles[i].xy) / _PoolsPuddles[i].z;
                field = max(field, (1 - dot(d, d)) * 1.1 * _PoolsPuddles[i].w + (noise - 0.5) * 1.7 + (PoolsNoise(positionWS.xz * 7.3) - 0.5) * 0.35);
            }
            film = smoothstep(0.30, 0.38, field - mask.a * 0.10) * flat01;
            damp = max(damp, smoothstep(-0.10, 0.28, field) * flat01);
        }
        // light returned by the moving surface onto walls and ceilings
        if (_PoolsCaustics.y > 0 && _WaterContact > 0.5)
        {
            [loop] for (int b = 0; b < _PoolsBodyCount; b++)
            {
                if (_PoolsBodyScatter[b].w < 0.5 || _PoolsBodyMax[b].w < 0.3) continue;
                float2 q = max(max(_PoolsBodyMin[b].xz - positionWS.xz, positionWS.xz - _PoolsBodyMax[b].xz), 0);
                float h = positionWS.y - _PoolsBodyMin[b].w;
                if (h < 0.1 || h > 12) continue;
                float a = _PoolsCaustics.y * exp(-dot(q, q) * 0.12) * exp(-h * 0.10) * saturate(0.75 - normalWS.y) * smoothstep(0.1, 0.8, h);
                if (a < 0.004) continue;
                float c = PoolsCausticPattern(positionWS.xz + normalWS.xz * h * 0.8 + float2(0, h * 0.15), 0.55 * min(h, 3.0), _PoolsBodyMax[b].w * 0.9, footprint);
                o.giScale *= max(1 + (c - 1) * a, 0.3);
            }
        }
    }

    half wet = max(damp, film);
    albedo *= lerp(1, lerp(o.submerged ? 0.97 : 0.95, 0.62, grout), wet);
    if (!o.submerged)
    {
        smooth01 = lerp(smooth01, lerp(0.95, 0.80, grout), damp * 0.85);
        smooth01 = lerp(smooth01, 0.985, film);
        n = lerp(n, half3(0, 0, 1), film * 0.97);
        albedo *= lerp(1, 0.88, film);           // the matt, slip resistant floor tile darkens under a film of water
        f0 = lerp(f0, 0.022, film);
        if (film > 0.01) n.xy -= PoolsRippleSlope(positionWS.xz, positionWS.y, footprint) * film;
    }
    o.occlusion = lerp(mask.r, 1, film * 0.8);
    // Submerged metal keeps its reflectance, but the surface shader has no underwater environment to mirror: what it
    // reflects is the blurred pool around it, i.e. a diffuse response of the same reflectance.
    half metal = o.submerged ? 0 : _Metallic;
    if (o.submerged) albedo *= lerp(1, 0.75, _Metallic);
    o.albedo = albedo * (1 - metal);
    if (_TileSize > 0.001) f0 *= 1 - 0.75 * grout * (1 - film);               // open, recessed cement: no clean reflection of bright openings
    o.wetMetal = o.submerged ? _Metallic : 0;
    o.specular = lerp(f0.xxx, glaze * tex, metal);
    o.smoothness = smooth01;
    o.normalTS = normalize(n);
    return o;
}
#endif
