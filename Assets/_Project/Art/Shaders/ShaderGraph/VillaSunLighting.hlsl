#ifndef RUBBER_VILLA_SUN_LIGHTING_INCLUDED
#define RUBBER_VILLA_SUN_LIGHTING_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

half3 VillaReflectionTint()
{
    Light sun = GetMainLight();
#if defined(_LIGHT_LAYERS)
    if (!IsMatchingLightLayer(sun.layerMask, GetMeshRenderingLayer()))
        return 1.0h;
#endif

    // URP's main light includes color temperature and intensity. Use only its tint here.
    half peak = max(sun.color.r, max(sun.color.g, sun.color.b));
    half weight = 0.7h * smoothstep(0.0h, 0.05h, peak * sun.distanceAttenuation);
    return lerp(1.0h, sun.color / max(0.0001h, peak), weight);
}

half3 VillaGlobalIllumination(BRDFData brdfData, BRDFData coatData, half coatMask,
    half3 bakedGI, half occlusion, float3 positionWS, half3 normalWS, half3 viewWS, float2 screenUV)
{
    half3 reflectionDir = reflect(-viewWS, normalWS);
    half fresnel = Pow4(1.0h - saturate(dot(normalWS, viewWS)));
    half3 tint = 1.0h;
#if !defined(_ENVIRONMENTREFLECTIONS_OFF)
    tint = VillaReflectionTint();
#endif
    half3 reflection = GlossyEnvironmentReflection(reflectionDir, positionWS,
        brdfData.perceptualRoughness, 1.0h, screenUV) * tint;
    half3 color = EnvironmentBRDF(brdfData, bakedGI, reflection, fresnel);
    if (IsOnlyAOLightingFeatureEnabled())
        color = 1.0h;

#if defined(_CLEARCOAT) || defined(_CLEARCOATMAP)
    half3 coatReflection = GlossyEnvironmentReflection(reflectionDir, positionWS,
        coatData.perceptualRoughness, 1.0h, screenUV) * tint;
    half3 coatColor = EnvironmentBRDFClearCoat(coatData, coatMask, coatReflection, fresnel);
    half coatFresnel = kDielectricSpec.x + kDielectricSpec.a * fresnel;
    color = color * (1.0h - coatFresnel * coatMask) + coatColor;
#endif
    return color * occlusion;
}

// Shader Graph's deferred pass has no clear coat and uses the non-clustered probe path.
half3 VillaGlobalIllumination(BRDFData brdfData, half3 bakedGI, half occlusion,
    float3 positionWS, half3 normalWS, half3 viewWS)
{
    return VillaGlobalIllumination(brdfData, (BRDFData)0, 0.0h, bakedGI, occlusion,
        positionWS, normalWS, viewWS, float2(0.0, 0.0));
}

// Matches URP Lit's forward lighting and routes its environment specular through the villa tint.
half4 VillaFragmentPBR(InputData inputData, SurfaceData surfaceData)
{
#if defined(_SPECULARHIGHLIGHTS_OFF)
    const bool specularHighlightsOff = true;
#else
    const bool specularHighlightsOff = false;
#endif

    BRDFData brdfData;
    InitializeBRDFData(surfaceData, brdfData);
#if defined(DEBUG_DISPLAY)
    half4 debugColor;
    if (CanDebugOverrideOutputColor(inputData, surfaceData, brdfData, debugColor))
        return debugColor;
#endif

    BRDFData coatData = CreateClearCoatBRDFData(surfaceData, brdfData);
    half4 shadowMask = CalculateShadowMask(inputData);
    AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData, surfaceData);
    uint meshRenderingLayers = GetMeshRenderingLayer();
    Light mainLight = GetMainLight(inputData, shadowMask, ao);
    MixRealtimeAndBakedGI(mainLight, inputData.normalWS, inputData.bakedGI);

    LightingData lighting = CreateLightingData(inputData, surfaceData);
    lighting.giColor = VillaGlobalIllumination(brdfData, coatData, surfaceData.clearCoatMask,
        inputData.bakedGI, ao.indirectAmbientOcclusion, inputData.positionWS,
        inputData.normalWS, inputData.viewDirectionWS, inputData.normalizedScreenSpaceUV);

#if defined(_LIGHT_LAYERS)
    if (IsMatchingLightLayer(mainLight.layerMask, meshRenderingLayers))
#endif
        lighting.mainLightColor = LightingPhysicallyBased(brdfData, coatData, mainLight,
            inputData.normalWS, inputData.viewDirectionWS, surfaceData.clearCoatMask, specularHighlightsOff);

#if defined(_ADDITIONAL_LIGHTS)
    uint pixelLightCount = GetAdditionalLightsCount();
    #if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, ao);
        #if defined(_LIGHT_LAYERS)
        if (IsMatchingLightLayer(light.layerMask, meshRenderingLayers))
        #endif
            lighting.additionalLightsColor += LightingPhysicallyBased(brdfData, coatData, light,
                inputData.normalWS, inputData.viewDirectionWS, surfaceData.clearCoatMask, specularHighlightsOff);
    }
    #endif

    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, ao);
        #if defined(_LIGHT_LAYERS)
        if (IsMatchingLightLayer(light.layerMask, meshRenderingLayers))
        #endif
            lighting.additionalLightsColor += LightingPhysicallyBased(brdfData, coatData, light,
                inputData.normalWS, inputData.viewDirectionWS, surfaceData.clearCoatMask, specularHighlightsOff);
    LIGHT_LOOP_END
#endif

#if defined(_ADDITIONAL_LIGHTS_VERTEX)
    lighting.vertexLightingColor += inputData.vertexLighting * brdfData.diffuse;
#endif

    half4 color = CalculateFinalColor(lighting, surfaceData.alpha);
#if REAL_IS_HALF
    color = min(color, HALF_MAX);
#endif
    return color;
}

#endif
