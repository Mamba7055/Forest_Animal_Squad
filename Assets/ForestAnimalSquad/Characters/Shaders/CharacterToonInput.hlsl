#ifndef FAS_CHARACTER_TOON_INPUT_INCLUDED
#define FAS_CHARACTER_TOON_INPUT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

TEXTURE2D(_BaseMap);        SAMPLER(sampler_BaseMap);       // 이름_D (sRGB)
TEXTURE2D(_BumpMap);        SAMPLER(sampler_BumpMap);       // 이름_N (OpenGL, Y+)
TEXTURE2D(_MaskMap);        SAMPLER(sampler_MaskMap);       // 이름_M (Linear) R=Metallic G=AO B=털 길이 A=Smoothness
TEXTURE2D(_FurNoiseMap);    SAMPLER(sampler_FurNoiseMap);   // 털 가닥 높이 (Linear, R)

// CharacterToon 과 CharacterFurShell 의 모든 패스가 이 CBUFFER 하나를 공유한다.
// 패스마다 레이아웃이 다르면 SRP Batcher 호환이 깨지므로 프로퍼티는 여기에만 추가할 것.
CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    float4 _FurNoiseMap_ST;
    half4  _BaseColor;
    half4  _ShadeColor;
    half4  _SpecularColor;
    half4  _FurRootColor;
    half   _BumpScale;
    half   _ShadeThreshold;
    half   _ShadeSoftness;
    half   _AOToShade;
    half   _AmbientFlatness;
    half   _FurShadeBreakup;
    half   _FurGravity;
    float  _FurLength;      // 월드 단위(m)
    float  _FurShellT;      // CharacterFur.cs 가 겹마다 기록. 0 = 피부, 1 = 털끝
CBUFFER_END

#endif
