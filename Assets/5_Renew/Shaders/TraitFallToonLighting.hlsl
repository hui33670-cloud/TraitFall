#ifndef TRAITFALL_TOON_LIGHTING_INCLUDED
#define TRAITFALL_TOON_LIGHTING_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Cel-shaded lighting shared by the TraitFall renew shaders.
// albedo: surface color, n: world normal, posWS: world position, posCS: clip-space position (SV_POSITION)
half3 TF_ToonLighting(half3 albedo, half3 n, float3 posWS, float4 posCS,
                      half threshold, half softness, half3 shadowColor,
                      half3 rimColor, half rimPower, half ambientStrength)
{
    float4 shadowCoord = TransformWorldToShadowCoord(posWS);
    Light mainLight = GetMainLight(shadowCoord);

    half ndl = dot(n, mainLight.direction) * 0.5h + 0.5h;
    half lit = smoothstep(threshold - softness, threshold + softness, ndl * mainLight.shadowAttenuation);
    half3 diffuse = lerp(shadowColor, half3(1, 1, 1), lit) * mainLight.color;

    // Additional lights (torches etc.), banded for a cartoon look
    half3 addCol = 0;
    InputData inputData = (InputData)0;
    inputData.positionWS = posWS;
    inputData.normalWS = n;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(posCS);
    half4 shadowMask = half4(1, 1, 1, 1);
#if defined(_ADDITIONAL_LIGHTS)
    uint pixelLightCount = GetAdditionalLightsCount();
    #if USE_CLUSTER_LIGHT_LOOP
    for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
    {
        Light l = GetAdditionalLight(lightIndex, posWS, shadowMask);
        half a = saturate(dot(n, l.direction)) * l.distanceAttenuation * l.shadowAttenuation;
        addCol += l.color * (floor(saturate(a) * 3.0h + 0.5h) / 3.0h);
    }
    #endif
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light l = GetAdditionalLight(lightIndex, posWS, shadowMask);
        half a = saturate(dot(n, l.direction) * 0.6h + 0.4h) * l.distanceAttenuation * l.shadowAttenuation;
        half band = smoothstep(0.02h, 0.08h, a) * 0.45h + smoothstep(0.2h, 0.3h, a) * 0.55h;
        addCol += l.color * band;
    LIGHT_LOOP_END
#endif

    half3 ambient = SampleSH(n) * ambientStrength;
    half3 viewDir = SafeNormalize(GetWorldSpaceViewDir(posWS));
    half rim = pow(1.0h - saturate(dot(viewDir, n)), rimPower);
    rim = step(0.5h, rim);

    return albedo * (diffuse + addCol + ambient) + rimColor * rim * lit;
}

#endif
