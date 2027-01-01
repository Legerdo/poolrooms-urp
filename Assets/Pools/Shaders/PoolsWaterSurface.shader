Shader "Pools/Water Surface"
{
    // Air/water interface, seen from either side. Draws in the transparent queue but resolves its own background
    // (opaque colour + depth), so it writes final colour instead of blending.
    Properties
    {
        _BodyIndexHint("Body level (world Y)", Float) = 0
        _RoomMin("Air box min", Vector) = (0,0,0,0)
        _RoomMax("Air box max", Vector) = (0,0,0,0)
        _BasinMin("Basin box min", Vector) = (0,0,0,0)
        _BasinMax("Basin box max", Vector) = (0,0,0,0)
        _MaxRefraction("Longest refracted path used for the lookup (m)", Float) = 6
        [HideInInspector] _QueueOffset("", Float) = 0
    }
    HLSLINCLUDE
    #pragma target 4.5
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "PoolsWater.hlsl"
    CBUFFER_START(UnityPerMaterial)
        float _BodyIndexHint; float4 _RoomMin, _RoomMax, _BasinMin, _BasinMax; float _MaxRefraction;
    CBUFFER_END

    struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; nointerpolation int body : TEXCOORD1; };

    Varyings WaterVert(Attributes i)
    {
        Varyings o; UNITY_SETUP_INSTANCE_ID(i);
        float3 p = TransformObjectToWorld(i.positionOS.xyz);
        float d; o.body = max(PoolsFindBody(p, 0.02, d), 0);
        p.y += PoolsSwellHeight(p.xz, _PoolsBodyMax[o.body].w);
        o.positionWS = p; o.positionCS = TransformWorldToHClip(p);
        return o;
    }

    float3 WaterNormal(float3 p, int body, out float variance, out float2 slope)
    {
        float2 dx = ddx(p.xz), dy = ddy(p.xz);
        slope = PoolsWaveSlope(p.xz, dx, dy, _PoolsBodyMax[body].w, variance);
        slope += PoolsRippleSlope(p.xz, _PoolsBodyMin[body].w, max(length(dx), length(dy)));
        return normalize(float3(-slope.x, 1, -slope.y));
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off

        Pass
        {
            Name "WaterForward"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On ZTest LEqual Blend One Zero
            HLSLPROGRAM
            #pragma vertex WaterVert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            int _PoolsReflectionMode;              // 0 probes, 1 SSR + probes, 2 planar (probes outside the image)
            TEXTURE2D(_PoolsPlanarTexture); float4x4 _PoolsPlanarVP;
            float4 _PoolsPlanarParams;             // x valid, y mirror plane height, z 1 = image shows the submerged side, w max mip

            TEXTURE2D(_PoolsRefractTexture); float4x4 _PoolsRefractVP; float4 _PoolsRefractParams, _PoolsRefractEye;   // x valid, y level, z body; apparent eye

            float2 SubmergedUV(float3 q) { float4 c = mul(_PoolsRefractVP, float4(q, 1)); return c.xy / max(c.w, 1e-3) * 0.5 + 0.5; }
            float3 SubmergedColour(float3 q) { return SAMPLE_TEXTURE2D_LOD(_PoolsRefractTexture, sampler_LinearClamp, SubmergedUV(q), 0).rgb; }
            /// Distance from the eye to what the submerged view shows in the direction of q. Never filtered: a blend of two surfaces is neither.
            float SubmergedRange(float3 q) { float a = SAMPLE_TEXTURE2D_LOD(_PoolsRefractTexture, sampler_PointClamp, SubmergedUV(q), 0).a; return a > 0.01 ? a : 1e4; }

            /// Marches the bent ray through the submerged view up to the basin box and refines the first crossing. Where the ray
            /// slips behind something (railing, stair flank) the view has no data for it: it goes on, and if it never comes out
            /// again the last background seen beside the obstacle is used instead of the obstacle itself.
            bool TraceSubmerged(float3 P, float3 T, out float3 colour, out float3 hit)
            {
                float3 eye = _PoolsRefractEye.xyz; float far = PoolsBoxExit(P, T, _BasinMin.xyz, _BasinMax.xyz) + 0.03, prev = 0, open = -1, edge = -1; const int N = 16;
                bool behind = false;
                [loop] for (int i = 1; i <= N; i++)
                {
                    float t = far * pow((uint)i / (float)N, 1.3); float3 q = P + T * t; bool covered = SubmergedRange(q) < distance(q, eye);
                    if (covered && !behind)
                    {
                        float lo = prev, hi = t;
                        [loop] for (int k = 0; k < 8; k++) { float m = 0.5 * (lo + hi); float3 qm = P + T * m; if (SubmergedRange(qm) < distance(qm, eye)) hi = m; else lo = m; }
                        q = P + T * hi; float range = distance(q, eye); hit = eye + (q - eye) * (SubmergedRange(q) / range);
                        if (distance(hit, q) < 0.05 + 0.012 * range) { colour = SubmergedColour(q); return true; }
                        open = lo; edge = distance(hit, q) < 0.4 ? hi : -1;      // just under a nosing: the tread itself is the best guess
                    }
                    behind = covered; prev = t;
                }
                float3 e = P + T * (!behind || open <= 0 ? far : edge > 0 ? edge : open); float r = SubmergedRange(e);
                colour = SubmergedColour(e); hit = r < 1e3 ? eye + normalize(e - eye) * r : e; return r < 1e3;
            }

            float2 ProjectUV(float3 p, out float eye)
            {
                float4 c = TransformWorldToHClip(p); eye = c.w;
                float2 uv = c.xy / max(c.w, 1e-4) * 0.5 + 0.5;
                #if UNITY_UV_STARTS_AT_TOP
                if (_ProjectionParams.x < 0) uv.y = 1 - uv.y;
                #endif
                return uv;
            }
            float3 WorldFromDepth(float2 uv, float raw) { return ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP); }
            bool Inside(float2 uv) { return all(uv > 0.001) && all(uv < 0.999); }

            /// Screen space lookup along a bent ray. Accepts only surfaces close to the ray; w = confidence.
            float4 TraceScene(float3 origin, float3 dir, float maxDist, out float hitDist)
            {
                hitDist = maxDist; float prev = 0;
                [loop] for (int i = 1; i <= 24; i++)
                {
                    float t = maxDist * pow((uint)i / 24.0, 1.6);
                    float eye; float2 uv = ProjectUV(origin + dir * t, eye);
                    if (eye < 0.02 || !Inside(uv)) return 0;
                    float scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                    if (scene < eye)
                    {
                        float a = prev, b = t;
                        [loop] for (int k = 0; k < 6; k++)
                        {
                            float m = 0.5 * (a + b); uv = ProjectUV(origin + dir * m, eye);
                            scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                            if (scene < eye) b = m; else a = m;
                        }
                        uv = ProjectUV(origin + dir * b, eye);
                        float3 h = WorldFromDepth(uv, SampleSceneDepth(uv));
                        float err = length(h - (origin + dir * b));
                        float2 e = smoothstep(0, 0.06, uv) * smoothstep(0, 0.06, 1 - uv);
                        hitDist = b;
                        return float4(SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, uv, 0).rgb, (1 - smoothstep(0.10, 0.30, err)) * e.x * e.y);
                    }
                    prev = t;
                }
                return 0;
            }

            float3 ProbeReflection(float3 R, float3 p, float rough, float2 screenUV)
            {
                #if defined(_REFLECTION_PROBE_BLENDING) || defined(_REFLECTION_PROBE_ATLAS)
                return CalculateIrradianceFromReflectionProbes(R, p, rough, screenUV);
                #else
                return GlossyEnvironmentReflection(R, rough, 1, true);
                #endif
            }

            float4 PlanarReflection(float3 p, float3 R, float dist, float variance)
            {
                // the mirrored camera looks at the real point the reflected ray hits
                float3 q = p + R * dist;
                float4 c = mul(_PoolsPlanarVP, float4(q, 1));
                if (c.w <= 0) return 0;
                float2 uv = c.xy / c.w * 0.5 + 0.5;
                float2 e = smoothstep(-0.005, 0.03, uv) * smoothstep(-0.005, 0.03, 1 - uv);
                float mip = clamp(0.5 * log2(1 + variance * 9000), 0, _PoolsPlanarParams.w);
                return float4(SAMPLE_TEXTURE2D_LOD(_PoolsPlanarTexture, sampler_TrilinearClamp, saturate(uv), mip).rgb, e.x * e.y);
            }

            /// Main image fallback for small bodies on another level (foot bath): validated against depth, never picks things in front.
            void ScreenRefraction(float4 positionCS, float2 uv0, float3 P, float3 T, float surfEye, out float3 back, out float path, out float hitY)
            {
                    float raw0 = LoadSceneDepth(uint2(positionCS.xy));
                    float3 hit0 = WorldFromDepth(uv0, raw0);
                    back = LoadSceneColor(uint2(positionCS.xy)); path = length(hit0 - P); hitY = hit0.y;

                    // bent path: first guess from the depth under the pixel, then refined on what it lands on
                    float t = min(max(P.y - hit0.y, 0) / max(-T.y, 0.25), _MaxRefraction);
                    t = min(t, path);
                    float2 uv = uv0; bool ok = false;
                    [loop] for (int k = 0; k < 3; k++)
                    {
                        float eye; float2 u = ProjectUV(P + T * t, eye);
                        u = lerp(uv0, u, saturate(min(min(u.x, 1 - u.x), min(u.y, 1 - u.y)) * 12 + 0.0));
                        float2 px = _CameraDepthTexture_TexelSize.xy;
                        float raw = SampleSceneDepth(u);
                        float nearest = max(max(SampleSceneDepth(u + float2(px.x, 0)), SampleSceneDepth(u - float2(px.x, 0))), max(SampleSceneDepth(u + float2(0, px.y)), SampleSceneDepth(u - float2(0, px.y))));
                        float3 h = WorldFromDepth(u, raw);
                        bool valid = LinearEyeDepth(max(nearest, raw), _ZBufferParams) > surfEye && h.y < P.y + 0.01;   // never pick up railings or the deck in front
                        if (valid) { uv = u; ok = true; path = length(h - P); hitY = h.y; t = min(max(P.y - h.y, 0) / max(-T.y, 0.25), min(path, _MaxRefraction)); }
                        else t *= 0.4;
                    }
                    if (ok) back = SampleSceneColor(uv);
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float2 uv0 = GetNormalizedScreenSpaceUV(i.positionCS);
                float3 P = i.positionWS, toCam = GetCameraPositionWS() - P;
                float camDist = length(toCam); float3 V = toCam / camDist;
                float variance; float2 slope; float3 N = WaterNormal(P, i.body, variance, slope);
                float rough = sqrt(sqrt(saturate(variance * 2)));
                float surfEye = LinearEyeDepth(P, UNITY_MATRIX_V);
                bool planar = _PoolsReflectionMode == 2 && _PoolsPlanarParams.x > 0.5 && abs(_PoolsPlanarParams.y - _PoolsBodyMin[i.body].w) < 0.02;

                if (V.y > 0 && front)
                {
                    // ------------------------------------------------ from the air
                    float cosV = max(dot(N, V), 0.02);
                    float F = PoolsFresnel(cosV, 1.0, POOLS_IOR);
                    float3 T = refract(-V, N, 1.0 / POOLS_IOR);

                    float3 back; float path, hitY; float3 sub, subHit;
                    if (_PoolsRefractParams.x > 0.5 && (int)(_PoolsRefractParams.z + 0.5) == i.body && TraceSubmerged(P, T, sub, subHit)) { back = sub; path = length(subHit - P); hitY = subHit.y; }
                    else
                    {
                        ScreenRefraction(i.positionCS, uv0, P, T, surfEye, back, path, hitY);
                    }
                    float meanDepth = max(P.y - hitY, 0) * 0.5;
                    float3 refr = back * PoolsTransmittance(i.body, path) + PoolsInscatter(i.body, path, meanDepth);

                    float3 R = reflect(-V, N); R.y = max(R.y, 0.015); R = normalize(R);
                    float3 refl;
                    float3 mn = _RoomMin.xyz, mx = _RoomMax.xyz;
                    if (planar)
                    {
                        float4 pl = PlanarReflection(P, R, PoolsBoxExit(P, R, mn, mx), variance);
                        refl = pl.rgb;
                        if (pl.a < 0.999) refl = lerp(ProbeReflection(R, P, rough, uv0), pl.rgb, pl.a);
                    }
                    else
                    {
                        refl = ProbeReflection(R, P, rough, uv0);
                        #if defined(_SCREEN_SPACE_REFLECTION)
                        if (_PoolsReflectionMode >= 1)
                        {
                            half4 ssr = GetScreenSpaceReflection(uv0, P, min(rough, 0.25));
                            refl = lerp(refl, ssr.rgb, ssr.a);
                        }
                        #endif
                    }
                    return half4(lerp(refr, refl, F), 1);
                }

                // ---------------------------------------------------- from below: Snell's window and total reflection
                float3 Nd = -N;
                float cosV = max(dot(Nd, V), 0.02);
                float F = PoolsFresnel(cosV, POOLS_IOR, 1.0);
                float3 col = 0;
                if (F < 0.999)
                {
                    float3 T = refract(-V, Nd, POOLS_IOR);
                    float D = PoolsBoxExit(P, T, _RoomMin.xyz, _RoomMax.xyz), hd;
                    float4 s = TraceScene(P + T * 0.02, T, D * 1.05, hd);
                    float3 probe = ProbeReflection(T, P + float3(0, 0.05, 0), rough, uv0);
                    col += lerp(probe, s.rgb, s.a) * (1 - F);
                }
                {
                    float3 R = reflect(-V, Nd); R.y = min(R.y, -0.015); R = normalize(R);
                    float D = PoolsBoxExit(P, R, _BasinMin.xyz, _BasinMax.xyz), hd;
                    float4 s;
                    if (planar && _PoolsPlanarParams.z > 0.5) { s = PlanarReflection(P, R, D, variance); hd = D; }
                    else { s = TraceScene(P + R * 0.02, R, D * 1.05, hd); if (s.a <= 0) hd = D; }
                    float3 deep = _PoolsBodyScatter[i.body].rgb * exp(-_PoolsBodyAbsorb[i.body].rgb * 1.5) * 0.55;
                    float3 below = lerp(deep, s.rgb, s.a);
                    col += F * (below * PoolsTransmittance(i.body, hd) + PoolsInscatter(i.body, hd, -R.y * hd * 0.5));
                }
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            // Lets URP's SSR (Opaques And Transparents) trace from the water surface instead of the pool floor.
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex WaterVert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _WRITE_SMOOTHNESS
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float v; float2 s; float3 n = WaterNormal(i.positionWS, i.body, v, s);
                half4 o = half4(PackNormalWSToTexture(front ? n : -n), 0);
                #if defined(_WRITE_SMOOTHNESS)
                o.a = 1;
                #endif
                return o;
            }
            ENDHLSL
        }
    }
}
