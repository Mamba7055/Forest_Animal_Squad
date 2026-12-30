#ifndef FAS_CHARACTER_FUR_SHELL_INCLUDED
#define FAS_CHARACTER_FUR_SHELL_INCLUDED

#include "CharacterToonInput.hlsl"

struct FurAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float2 uv         : TEXCOORD0;
};

struct FurVaryings
{
    float4 positionCS : SV_POSITION;
    float4 uv         : TEXCOORD0;  // xy = 몸 UV, zw = 털 가닥 UV
    float3 positionWS : TEXCOORD1;
    half3  normalWS   : TEXCOORD2;
    half   fogFactor  : TEXCOORD3;
};

// 세 패스가 이 함수를 함께 써야 겹의 깊이가 서로 일치한다.
FurVaryings FurVert(FurAttributes v)
{
    FurVaryings o;
    float3 normalWS = TransformObjectToWorldNormal(v.normalOS);

    // 털끝으로 갈수록 아래로 처진다. _FurGravity 는 0.9 이하라 합이 0 벡터가 되지 않는다.
    float3 furDir = SafeNormalize(normalWS + float3(0, -1, 0) * (_FurGravity * _FurShellT * _FurShellT));

    // 월드 공간에서 밀어내므로 FBX 임포트 스케일과 관계없이 _FurLength 가 미터 단위로 유지된다.
    o.positionWS = TransformObjectToWorld(v.positionOS.xyz) + furDir * (_FurLength * _FurShellT);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.normalWS = normalWS;
    o.uv = float4(TRANSFORM_TEX(v.uv, _BaseMap), TRANSFORM_TEX(v.uv, _FurNoiseMap));
    o.fogFactor = ComputeFogFactor(o.positionCS.z);
    return o;
}

// 이 높이까지 자라지 않은 가닥을 버린다. 마스크맵 B 가 0 이면 모든 겹이 버려져 털이 없다.
half FurClip(FurVaryings i)
{
    half strand = SAMPLE_TEXTURE2D(_FurNoiseMap, sampler_FurNoiseMap, i.uv.zw).r;
    half furLength = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv.xy).b;
    clip(strand * furLength - (half)_FurShellT);
    return strand;
}

#endif
