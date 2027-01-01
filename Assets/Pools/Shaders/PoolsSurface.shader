Shader "Pools/Surface"
{
    // Tile, plaster, grating and metal of the building. UV0 is in metres. Data maps are linear:
    // _MaskMap = R occlusion, G smoothness, B joint mask, A height.
    Properties
    {
        [MainTexture] _BaseMap("Base Map (tiling = 1 / metres)", 2D) = "white" {}
        [NoScaleOffset][Normal] _BumpMap("Normal Map", 2D) = "bump" {}
        [NoScaleOffset] _MaskMap("Mask (AO, Smoothness, Joint, Height)", 2D) = "white" {}
        [MainColor] _BaseColor("Glaze A", Color) = (1,1,1,1)
        _BaseColorB("Glaze B", Color) = (1,1,1,1)
        _GroutColor("Joint", Color) = (0.6,0.6,0.58,1)
        [HDR] _EmissionColor("Emission", Color) = (0,0,0,0)
        _TileSize("Tile Size (m, 0 = none)", Float) = 0.15
        _ColorVariation("Per tile value variation", Range(0,0.6)) = 0.05
        _TileTilt("Per tile tilt (slope)", Range(0,0.03)) = 0.006
        _BumpScale("Normal Scale", Float) = 1
        _Metallic("Metallic", Range(0,1)) = 0
        _SmoothnessScale("Smoothness Scale", Range(0,1.1)) = 1
        _WaterContact("Water contact (0 none, 0.5 wet only, 1 wet + reflected light)", Range(0,1)) = 1
        [HideInInspector] _Cutoff("", Float) = 0.5
        [HideInInspector] _Wetness("", Float) = 0
        [HideInInspector] _EmissionMap("", 2D) = "white" {}
        [HideInInspector] _MaskMap_ST("", Vector) = (1,1,0,0)
        [HideInInspector][NoScaleOffset]unity_Lightmaps("unity_Lightmaps", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset]unity_LightmapsInd("unity_LightmapsInd", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset]unity_ShadowMasks("unity_ShadowMasks", 2DArray) = "" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fragment _ LIGHTMAP_BICUBIC_SAMPLING
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include "PoolsSurfaceInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SampleScreenSpaceReflection.hlsl"
            // Screen space reflections are for floors. On walls their roughness blur drags the reflection inside a window niche across
            // the edge onto the wall around it; the box projected probe is steadier there.
            static half s_ScreenReflection = 1;
            half4 PoolsScreenReflection(float2 uv, float3 p, float rough) { half4 c = GetScreenSpaceReflection(uv, p, rough); c.a *= s_ScreenReflection; return c; }
            #define GetScreenSpaceReflection PoolsScreenReflection
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; float2 lightmapUV : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; float3 normalWS : TEXCOORD2; float4 tangentWS : TEXCOORD3;
                float2 staticLightmapUV : TEXCOORD4; half3 vertexSH : TEXCOORD5; UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes i)
            {
                Varyings o = (Varyings)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                VertexNormalInputs n = GetVertexNormalInputs(i.normalOS, i.tangentOS);
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = n.normalWS; o.tangentWS = float4(n.tangentWS, i.tangentOS.w * GetOddNegativeScale()); o.uv = i.uv;
                #if defined(LIGHTMAP_ON)
                o.staticLightmapUV = i.lightmapUV * unity_LightmapST.xy + unity_LightmapST.zw;
                #else
                o.vertexSH = SampleProbeSHVertex(o.positionWS, o.normalWS, GetWorldSpaceNormalizeViewDir(o.positionWS));
                #endif
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 N = normalize(i.normalWS);
                float footprint = max(length(fwidth(i.uv)), 1e-4);
                PoolsSurface s = EvaluatePoolsSurface(i.uv, i.positionWS, N, footprint);

                float3 T = normalize(i.tangentWS.xyz), B = i.tangentWS.w * cross(N, T);
                InputData d = (InputData)0;
                d.positionWS = i.positionWS; d.positionCS = i.positionCS;
                d.normalWS = normalize(s.normalTS.x * T + s.normalTS.y * B + s.normalTS.z * N);
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.preExposureMultiplier = 1;

                s_ScreenReflection = smoothstep(0.6, 0.9, N.y);
                GIParams gi = (GIParams)0;
                gi.staticLightmapUV = i.staticLightmapUV; gi.vertexSH = i.vertexSH; gi.positionWS = i.positionWS; gi.normalWS = normalize(lerp(d.normalWS, 0.5 * d.normalWS + float3(0, 1, 0), s.wetMetal)); gi.viewDirWS = d.viewDirectionWS; gi.positionSS = i.positionCS.xy;
                InitializeBakedGI(gi, d.bakedGI, d.shadowMask);
                d.bakedGI *= s.giScale;

                SurfaceData sd = (SurfaceData)0;
                sd.albedo = s.albedo; sd.specular = s.specular; sd.smoothness = s.smoothness; sd.normalTS = s.normalTS; sd.occlusion = s.occlusion; sd.alpha = 1;
                sd.emission = _EmissionColor.rgb;
                // rounded edges turn through many normals inside one pixel: widen the highlight instead of letting it sparkle
                float3 nx = ddx(N), ny = ddy(N); float rough = (1 - sd.smoothness) * (1 - sd.smoothness);
                sd.smoothness = 1 - sqrt(sqrt(saturate(rough * rough + min(0.5 * (dot(nx, nx) + dot(ny, ny)), 0.18))));
                half4 c = UniversalFragmentPBR(d, sd, true, true, false, false, false, false, true);
                return half4(c.rgb, distance(i.positionWS, _WorldSpaceCameraPos));   // alpha: read by the submerged view only
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _WRITE_SMOOTHNESS
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #include "PoolsSurfaceInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; float3 normalWS : TEXCOORD2; float4 tangentWS : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };
            Varyings Vert(Attributes i)
            {
                Varyings o = (Varyings)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                VertexNormalInputs n = GetVertexNormalInputs(i.normalOS, i.tangentOS);
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = n.normalWS; o.tangentWS = float4(n.tangentWS, i.tangentOS.w * GetOddNegativeScale()); o.uv = i.uv; return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 N = normalize(i.normalWS), T = normalize(i.tangentWS.xyz), B = i.tangentWS.w * cross(N, T);
                PoolsSurface s = EvaluatePoolsSurface(i.uv, i.positionWS, N, max(length(fwidth(i.uv)), 1e-4));
                float3 n = normalize(s.normalTS.x * T + s.normalTS.y * B + s.normalTS.z * N);
                half4 o = half4(PackNormalWSToTexture(n), 0);
                #if defined(_WRITE_SMOOTHNESS)
                o.a = s.smoothness * step(0.6, N.y);        // floors only, see the forward pass
                #endif
                return o;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "PoolsSurfaceInput.hlsl"
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 Vert(A i) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(i); return TransformObjectToHClip(i.positionOS.xyz); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex UniversalVertexMeta
            #pragma fragment Frag
            #pragma shader_feature EDITOR_VISUALIZATION
            #include "PoolsSurfaceInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/UniversalMetaPass.hlsl"
            half4 Frag(Varyings i) : SV_Target
            {
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half grout = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv).b;
                MetaInput m = (MetaInput)0;
                m.Albedo = tex * lerp(0.5 * (_BaseColor.rgb + _BaseColorB.rgb), _GroutColor.rgb, grout) * (1 - _Metallic * 0.5);
                m.Emission = _EmissionColor.rgb;
                return UniversalFragmentMeta(i, m);
            }
            ENDHLSL
        }

        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }
            ColorMask RG
            HLSLPROGRAM
            #pragma target 4.5
            #include "PoolsSurfaceInput.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/Utils/ObjectMotionVectors.hlsl"
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
