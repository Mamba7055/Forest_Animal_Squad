// 캐릭터 몸통, 장비용 투톤 셀 셰이더. 털 겹은 CharacterFurShell.shader 가 같은 프로퍼티로 그린다.
// 스키닝 메시는 GPU Resident Drawer 대상이 아니므로 DOTS_INSTANCING_ON 변형을 넣지 않고 SRP Batcher 를 쓴다.
Shader "ForestAnimalSquad/Character Toon"
{
    Properties
    {
        [Header(Textures)]
        [MainTexture] _BaseMap ("BaseColor (_D)", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [Normal][NoScaleOffset] _BumpMap ("Normal (_N)", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2)) = 1
        [NoScaleOffset] _MaskMap ("Mask (_M) R:Metallic G:AO B:FurLength A:Smoothness", 2D) = "white" {}

        [Header(Two Tone)]
        _ShadeColor ("Shade Color (Multiply)", Color) = (0.72, 0.6, 0.68, 1)
        _ShadeThreshold ("Shade Threshold", Range(0, 1)) = 0.5
        _ShadeSoftness ("Shade Softness", Range(0, 0.5)) = 0.02
        _AOToShade ("AO To Shade", Range(0, 1)) = 0.5
        _AmbientFlatness ("Ambient Flatness", Range(0, 0.95)) = 0.9
        _SpecularColor ("Specular Color (Black = Off)", Color) = (0, 0, 0, 1)

        [Header(Fur Shell)]
        _FurNoiseMap ("Fur Strand (R)", 2D) = "gray" {}
        _FurLength ("Fur Length (m)", Range(0, 0.1)) = 0.015
        _FurRootColor ("Fur Root Color (Multiply)", Color) = (0.78, 0.68, 0.68, 1)
        _FurShadeBreakup ("Fur Shade Breakup", Range(0, 0.5)) = 0.12
        _FurGravity ("Fur Gravity", Range(0, 0.9)) = 0.25
        [HideInInspector] _FurShellT ("Shell T", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardToon"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            // Forward+ 가 기본. _ADDITIONAL_LIGHTS 는 렌더러를 Forward 로 바꿨을 때를 위한 것이다.
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_LAYERS
            #pragma multi_compile_fog
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"

            #include "CharacterToonInput.hlsl"
            #include "CharacterToonLighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half4  tangentWS  : TEXCOORD2;
                float3 uvFog      : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = n.normalWS;
                o.tangentWS = half4(n.tangentWS, v.tangentOS.w * GetOddNegativeScale());
                o.uvFog = float3(TRANSFORM_TEX(v.uv, _BaseMap), ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uvFog.xy;
                half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uv);
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale);
                half3 bitangentWS = cross(i.normalWS, i.tangentWS.xyz) * i.tangentWS.w;

                ToonSurface s;
                s.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb;
                s.normalWS = SafeNormalize(normalTS.x * i.tangentWS.xyz + normalTS.y * bitangentWS + normalTS.z * i.normalWS);
                s.metallic = mask.r;
                s.occlusion = mask.g;
                s.smoothness = mask.a;
                s.rampOffset = 0.0h;

                half3 color = ToonLighting(s, i.positionWS, i.positionCS);
                return half4(MixFog(color, i.uvFog.z), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "CharacterToonInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            float4 Vert(Attributes v) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDirWS = SafeNormalize(_LightPosition - positionWS);
                #else
                    float3 lightDirWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirWS));
                // 라이트 근평면보다 앞에 있는 정점이 잘려 그림자에 구멍이 나는 것을 막는다.
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "CharacterToonInput.hlsl"

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION
            {
                // 본 패스와 같은 순서로 변환해야 Depth Priming(ZTest Equal)에서 깊이가 일치한다.
                return TransformWorldToHClip(TransformObjectToWorld(positionOS.xyz));
            }

            half4 Frag() : SV_Target { return 0; }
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
            #include "CharacterToonInput.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3  normalWS   : TEXCOORD0;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(TransformObjectToWorld(v.positionOS.xyz));
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                return half4(SafeNormalize(i.normalWS), 0.0h);
            }
            ENDHLSL
        }
    }
}
