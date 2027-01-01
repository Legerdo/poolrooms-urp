Shader "Hidden/Pools/Underwater"
{
    // Two blended full screen draws (x transmittance, + in-scatter) over the camera colour: no colour copy is needed.
    // Evaluated per pixel on the near plane, so a camera that straddles the surface is split at the real water line.
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        HLSLINCLUDE
        #pragma target 4.5
        #pragma vertex Vert
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "PoolsWater.hlsl"
        int _PoolsCameraBody;

        struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
        Varyings Vert(uint id : SV_VertexID)
        {
            Varyings o; o.positionCS = GetFullScreenTriangleVertexPosition(id); o.uv = GetFullScreenTriangleTexCoord(id); return o;
        }

        /// Water path of this pixel. x = length in metres, y = mean depth, z = signed height of the near plane over the surface
        float3 WaterPath(float2 uv, out float3 nearP, out float3 d)
        {
            int b = _PoolsCameraBody;
            float raw = SampleSceneDepth(uv);
            float3 scene = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
            nearP = ComputeWorldSpacePosition(uv, UNITY_NEAR_CLIP_VALUE, UNITY_MATRIX_I_VP);
            bool open = _PoolsBodyScatter[b].w > 0.5;
            float level = _PoolsBodyMin[b].w;
            float h = nearP.y - (open ? level + PoolsSwellHeight(nearP.xz, _PoolsBodyMax[b].w) : 1e3);
            d = scene - nearP; float len = length(d); d /= max(len, 1e-4);
            float t = len;
            if (d.y > 1e-4) t = min(t, max(level - nearP.y, 0) / d.y);        // the ray leaves through the surface
            float meanDepth = level - (nearP.y + d.y * min(t, 4.0) * 0.5);
            return float3(t, meanDepth, h);
        }
        ENDHLSL

        Pass
        {
            Name "Absorb"
            Blend Zero SrcColor, Zero One
            HLSLPROGRAM
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                float3 o, d, w = WaterPath(i.uv, o, d);
                float aa = max(fwidth(w.z), 1e-5);
                float under = saturate(0.5 - w.z / aa);
                float3 T = PoolsTransmittance(_PoolsCameraBody, w.x);
                float meniscus = exp(-pow(w.z / 0.0018, 2)) * 0.45;            // thin film where the surface meets the lens
                return half4(lerp(1, T, under) * (1 - meniscus), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Scatter"
            Blend One One, Zero One
            HLSLPROGRAM
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                float3 o, d, w = WaterPath(i.uv, o, d);
                float under = saturate(0.5 - w.z / max(fwidth(w.z), 1e-5));
                return half4(PoolsInscatterAlong(_PoolsCameraBody, o, d, w.x, w.y) * under, 0);
            }
            ENDHLSL
        }
    }
}
