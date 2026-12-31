Shader "Raccoon/Shell Fur"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Color", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        [NoScaleOffset] _StrandMap ("Strand (R height, G random)", 2D) = "white" {}
        _StrandTiling ("Strand Tiling", Float) = 6
        _FurLength ("Fur Length (world units)", Range(0, 0.05)) = 0.009
        _FurDroop ("Droop", Range(0, 1.5)) = 0.6
        _FurDensity ("Density", Range(0.5, 2)) = 1.15
        _RootDarkening ("Root Darkening", Range(0, 1)) = 0.28
        _StrandVariation ("Strand Colour Variation", Range(0, 0.5)) = 0.14
        _Wrap ("Light Wrap", Range(0, 1)) = 0.45
        _RimStrength ("Fuzz Rim", Range(0, 1)) = 0.25
    }

    SubShader
    {
        // AlphaTest queue: every shell is an opaque, clipped layer, so no sorting is needed.
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" "IgnoreProjector"="True" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        // Identical in every pass, as the SRP Batcher requires.
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _StrandTiling;
            float _FurLength;
            half _FurDroop;
            half _FurDensity;
            half _RootDarkening;
            half _StrandVariation;
            half _Wrap;
            half _RimStrength;
        CBUFFER_END

        TEXTURE2D(_BaseMap);   SAMPLER(sampler_BaseMap);
        TEXTURE2D(_StrandMap); SAMPLER(sampler_StrandMap);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            half4  furData    : COLOR;      // R: fur length, G: baked occlusion
            float2 uv         : TEXCOORD0;
            float2 shell      : TEXCOORD1;  // X: 0 at the skin, 1 at the fur tip
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float3 FurPositionWS(float3 positionOS, float3 normalWS, half lengthMask, float shell)
        {
            float3 down = float3(0, -1, 0);
            // Gravity projected on the surface. It fades to zero where the normal is vertical, so nothing is normalised.
            float3 droop = down - normalWS * dot(normalWS, down);
            float len = _FurLength * lengthMask;
            return TransformObjectToWorld(positionOS) + (normalWS * shell + droop * (_FurDroop * shell * shell)) * len;
        }

        half2 ClipStrand(float2 uv, half shell)
        {
            half2 strand = SAMPLE_TEXTURE2D(_StrandMap, sampler_StrandMap, uv * _StrandTiling).rg;
            // The skin layer (shell = 0) always survives, so the coat never shows holes.
            clip(strand.r * _FurDensity - shell + (shell < 0.001h ? 1.0h : 0.0h));
            return strand;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3  normalWS   : TEXCOORD2;
                half3  furParams  : TEXCOORD3; // X: shell, Y: occlusion, Z: fog
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionWS = FurPositionWS(input.positionOS.xyz, normalWS, input.furData.r, input.shell.x);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = (half3)normalWS;
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.furParams = half3(input.shell.x, input.furData.g, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half3 FurDiffuse(Light light, half3 normalWS)
            {
                // Wrapped diffuse imitates light scattering through short pile.
                half ndl = saturate((dot(normalWS, light.direction) + _Wrap) / (1.0h + _Wrap));
                return light.color * (ndl * light.distanceAttenuation * light.shadowAttenuation);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // Both UV gradients are taken before clip().
                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half shell = input.furParams.x;
                half2 strand = ClipStrand(input.uv, shell);

                half3 normalWS = NormalizeNormalPerPixel(input.normalWS);
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                half3 albedo = baseSample.rgb * _BaseColor.rgb;
                albedo *= 1.0h + (strand.g - 0.5h) * 2.0h * _StrandVariation;
                half occlusion = input.furParams.y * lerp(1.0h - _RootDarkening, 1.0h, shell);

                InputData inputData = (InputData)0; // names required by the URP cluster loop macros
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                half4 shadowMask = half4(1, 1, 1, 1);

                #if defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2)
                    half3 bakedGI = SAMPLE_GI(half3(0, 0, 0), GetAbsolutePositionWS(input.positionWS), normalWS, viewDirWS, input.positionCS.xy, float4(1, 1, 1, 1), shadowMask);
                #else
                    half3 bakedGI = SampleSH(normalWS);
                #endif

                AmbientOcclusionFactor ssao = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV);
                half3 lighting = bakedGI * ssao.indirectAmbientOcclusion;

                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                Light mainLight = GetMainLight(shadowCoord, input.positionWS, shadowMask);
                uint meshRenderingLayers = GetMeshRenderingLayer();
                #ifdef _LIGHT_LAYERS
                if (IsMatchingLightLayer(mainLight.layerMask, meshRenderingLayers))
                #endif
                {
                    lighting += FurDiffuse(mainLight, normalWS) * ssao.directAmbientOcclusion;
                }

                #if defined(_ADDITIONAL_LIGHTS)
                    uint lightCount = GetAdditionalLightsCount();
                    #if USE_CLUSTER_LIGHT_LOOP
                    // Forward+: extra directional lights are stored outside the clusters.
                    [loop] for (uint dirIndex = 0; dirIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); dirIndex++)
                    {
                        Light dirLight = GetAdditionalLight(dirIndex, input.positionWS, shadowMask);
                        #ifdef _LIGHT_LAYERS
                        if (IsMatchingLightLayer(dirLight.layerMask, meshRenderingLayers))
                        #endif
                            lighting += FurDiffuse(dirLight, normalWS);
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light light = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
                        #ifdef _LIGHT_LAYERS
                        if (IsMatchingLightLayer(light.layerMask, meshRenderingLayers))
                        #endif
                            lighting += FurDiffuse(light, normalWS);
                    LIGHT_LOOP_END
                #endif

                half fresnel = 1.0h - saturate(dot(normalWS, viewDirWS));
                lighting *= 1.0h + fresnel * fresnel * fresnel * shell * _RimStrength * 2.0h;

                half3 color = MixFog(albedo * lighting * occlusion, input.furParams.z);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDir)));
                // Only the skin layer casts. Shell triangles collapse to one point and produce no pixels.
                return input.shell.x > 0.001 ? float4(0, 0, 0, 1) : positionCS;
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        // Both depth passes clip the same strands as ForwardLit, so depth priming (ZTest Equal) stays valid.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uvShell    : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(FurPositionWS(input.positionOS.xyz, normalWS, input.furData.r, input.shell.x));
                o.uvShell = float3(TRANSFORM_TEX(input.uv, _BaseMap), input.shell.x);
                return o;
            }

            half Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                ClipStrand(input.uvShell.xy, input.uvShell.z);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uvShell    : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(FurPositionWS(input.positionOS.xyz, o.normalWS, input.furData.r, input.shell.x));
                o.uvShell = float3(TRANSFORM_TEX(input.uv, _BaseMap), input.shell.x);
                return o;
            }

            void Frag(Varyings input, out half4 outNormalWS : SV_Target0
                #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
                #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                ClipStrand(input.uvShell.xy, input.uvShell.z);
                float3 normalWS = NormalizeNormalPerPixel(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = saturate(PackNormalOctQuadEncode(normalWS) * 0.5 + 0.5);
                    outNormalWS = half4(PackFloat2To888(oct), 0.0);
                #else
                    outNormalWS = half4(normalWS, 0.0);
                #endif
                #ifdef _WRITE_RENDERING_LAYERS
                    outRenderingLayers = EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
