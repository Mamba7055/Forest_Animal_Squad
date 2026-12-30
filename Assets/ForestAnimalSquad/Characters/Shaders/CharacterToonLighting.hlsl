#ifndef FAS_CHARACTER_TOON_LIGHTING_INCLUDED
#define FAS_CHARACTER_TOON_LIGHTING_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#if defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2)
#include "Packages/com.unity.render-pipelines.core/Runtime/Lighting/ProbeVolume/ProbeVolume.hlsl"
#endif

struct ToonSurface
{
    half3 albedo;
    half3 normalWS;
    half  occlusion;
    half  metallic;
    half  smoothness;   // 0 이면 하이라이트 없음
    half  rampOffset;   // 명암 경계를 흔드는 값. 털 가닥용
};

// value 가 threshold 를 넘으면 1. softness 는 경계의 반폭이고, 0 이어도 0 나눗셈이 없도록 하한을 둔다.
half ToonStep(half threshold, half softness, half value)
{
    half w = max(softness, 0.001h);
    return smoothstep(threshold - w, threshold + w, value);
}

// 1 = 밝은 톤, 0 = 어두운 톤
half ToonRamp(ToonSurface s, half3 lightDirWS)
{
    half halfLambert = dot(s.normalWS, lightDirWS) * 0.5h + 0.5h;
    halfLambert *= lerp(1.0h, s.occlusion, _AOToShade);
    return ToonStep(_ShadeThreshold, _ShadeSoftness, halfLambert + s.rampOffset);
}

half3 ToonSpecular(ToonSurface s, half3 lightDirWS, half3 viewDirWS)
{
    float3 h = SafeNormalize(float3(lightDirWS) + float3(viewDirWS));
    float ndoth = saturate(dot(float3(s.normalWS), h));
    float lobe = pow(max(ndoth, 1e-4), exp2(10.0 * s.smoothness + 1.0));
    half spot = ToonStep(0.5h, _ShadeSoftness, (half)lobe);
    return spot * s.smoothness * _SpecularColor.rgb * lerp(half3(1, 1, 1), s.albedo, s.metallic);
}

half3 ToonAmbient(half3 normalWS, float3 positionWS, half3 viewDirWS, float2 positionSS)
{
    // 노멀을 줄이면 방향에 따른 변화가 줄어 평평한 환경광이 된다. 환경광 그라데이션이 투톤을 흐리는 것을 막는다.
    half3 n = normalWS * (1.0h - _AmbientFlatness);
#if defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2)
    float3 apv;
    EvaluateAdaptiveProbeVolume(GetAbsolutePositionWS(positionWS), n, viewDirWS, positionSS, GetMeshRenderingLayer(), apv);
    return max((half3)apv, 0.0h);
#else
    return SampleSH(n);
#endif
}

half3 ToonAdditionalLight(ToonSurface s, Light light, half3 viewDirWS, uint meshLayers)
{
#if defined(_LIGHT_LAYERS)
    if (!IsMatchingLightLayer(light.layerMask, meshLayers))
        return half3(0, 0, 0);
#endif
    half lit = ToonRamp(s, light.direction) * ToonStep(0.5h, _ShadeSoftness, light.shadowAttenuation);
    // 거리 감쇠는 단계로 자르지 않는다. 자르면 라이트 범위 경계가 몸 위에 원으로 보인다.
    return (s.albedo + ToonSpecular(s, light.direction, viewDirWS)) * light.color * (light.distanceAttenuation * lit);
}

half3 ToonLighting(ToonSurface s, float3 positionWS, float4 positionCS)
{
    // LIGHT_LOOP_BEGIN 이 이 이름과 타입(InputData inputData)을 요구한다.
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalWS = s.normalWS;
    inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    half3 viewDirWS = inputData.viewDirectionWS;
    uint meshLayers = GetMeshRenderingLayer();

#if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(positionWS));
#else
    float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
#endif
    Light mainLight = GetMainLight(shadowCoord, positionWS, half4(1, 1, 1, 1));

    half3 color = s.albedo * s.occlusion * ToonAmbient(s.normalWS, positionWS, viewDirWS, positionCS.xy);

#if defined(_LIGHT_LAYERS)
    if (IsMatchingLightLayer(mainLight.layerMask, meshLayers))
#endif
    {
        // 투톤의 핵심. 드리운 그림자도 같은 어두운 톤으로 합쳐 톤이 세 개가 되지 않게 한다.
        half lit = ToonRamp(s, mainLight.direction) * ToonStep(0.5h, _ShadeSoftness, mainLight.shadowAttenuation);
        half3 tone = s.albedo * lerp(_ShadeColor.rgb, half3(1, 1, 1), lit);
        color += (tone + ToonSpecular(s, mainLight.direction, viewDirWS) * lit) * mainLight.color * mainLight.distanceAttenuation;
    }

#if defined(_ADDITIONAL_LIGHTS) || USE_CLUSTER_LIGHT_LOOP
    #if USE_CLUSTER_LIGHT_LOOP
    UNITY_LOOP for (uint dirIndex = 0; dirIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); dirIndex++)
    {
        Light dirLight = GetAdditionalLight(dirIndex, positionWS, half4(1, 1, 1, 1));
        color += ToonAdditionalLight(s, dirLight, viewDirWS, meshLayers);
    }
    #endif

    uint pixelLightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light light = GetAdditionalLight(lightIndex, positionWS, half4(1, 1, 1, 1));
        color += ToonAdditionalLight(s, light, viewDirWS, meshLayers);
    LIGHT_LOOP_END
#endif

    return color;
}

#endif
