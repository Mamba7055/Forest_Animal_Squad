// 털 겹 전용. 머티리얼을 직접 만들지 말 것. CharacterFur.cs 가 Character Toon 머티리얼을 복사해 겹마다 하나씩 만든다.
// ShadowCaster 가 없는 것은 의도한 것이다. 그림자는 몸통만 드리운다.
Shader "Hidden/ForestAnimalSquad/Character Fur Shell"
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
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }

        Pass
        {
            Name "ForwardFur"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex FurVert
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

            #include "CharacterFurShell.hlsl"
            #include "CharacterToonLighting.hlsl"

            half4 Frag(FurVaryings i) : SV_Target
            {
                half strand = FurClip(i);
                half shellT = (half)_FurShellT;

                ToonSurface s;
                s.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy).rgb * _BaseColor.rgb;
                // 뿌리로 갈수록 어둡게 해 가닥 사이의 깊이를 만든다.
                s.albedo *= lerp(_FurRootColor.rgb, half3(1, 1, 1), shellT);
                s.normalWS = SafeNormalize(i.normalWS);
                s.occlusion = 1.0h;
                s.metallic = 0.0h;
                s.smoothness = 0.0h;
                // 명암 경계를 가닥 단위로 흔들어 칼로 자른 선 대신 털 모양 경계로 만든다.
                s.rampOffset = (strand - 0.5h) * _FurShadeBreakup;

                half3 color = ToonLighting(s, i.positionWS, i.positionCS);
                return half4(MixFog(color, i.fogFactor), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex FurVert
            #pragma fragment Frag
            #include "CharacterFurShell.hlsl"

            half4 Frag(FurVaryings i) : SV_Target
            {
                FurClip(i);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex FurVert
            #pragma fragment Frag
            #include "CharacterFurShell.hlsl"

            half4 Frag(FurVaryings i) : SV_Target
            {
                FurClip(i);
                return half4(SafeNormalize(i.normalWS), 0.0h);
            }
            ENDHLSL
        }
    }
}
