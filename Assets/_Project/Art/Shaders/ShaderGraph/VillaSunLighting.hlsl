#ifndef RUBBER_VILLA_SUN_LIGHTING_INCLUDED
#define RUBBER_VILLA_SUN_LIGHTING_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

#include "Assets/_Project/Lighting/Apricot/IslandHighlights.hlsl"

half3 VillaGlobalIllumination(BRDFData brdfData, BRDFData coatData, half coatMask,
    half3 bakedGI, half occlusion, float3 positionWS, half3 normalWS, half3 viewWS, float2 screenUV)
{
    half3 reflectionDir = reflect(-viewWS, normalWS);
    half fresnel = IslandSkyFresnel(brdfData, saturate(dot(normalWS, viewWS)), reflectionDir.y);
    half3 reflection = GlossyEnvironmentReflection(reflectionDir, positionWS,
        brdfData.perceptualRoughness, 1.0h, screenUV);
    half3 color = EnvironmentBRDF(brdfData, bakedGI, reflection, fresnel);
    if (IsOnlyAOLightingFeatureEnabled())
        color = 1.0h;

#if defined(_CLEARCOAT) || defined(_CLEARCOATMAP)
    half3 coatReflection = GlossyEnvironmentReflection(reflectionDir, positionWS,
        coatData.perceptualRoughness, 1.0h, screenUV);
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

AmbientOcclusionFactor VillaAmbientOcclusion(InputData inputData, SurfaceData surfaceData)
{
#if defined(_DUCK_SOFT_AO) && defined(_SCREEN_SPACE_OCCLUSION) && !defined(_SURFACE_TYPE_TRANSPARENT)
    // The island's AO radius spans most of a duck. Smooth the screen-space term
    // locally, keeping a little definition at the beak, wings and accessories.
    float2 uv = inputData.normalizedScreenSpaceUV;
    float2 stepUV = 2.5 / _ScaledScreenParams.xy;
    half center = GetScreenSpaceAmbientOcclusion(uv).indirectAmbientOcclusion;
    half sum = GetScreenSpaceAmbientOcclusion(uv + stepUV).indirectAmbientOcclusion
             + GetScreenSpaceAmbientOcclusion(uv - stepUV).indirectAmbientOcclusion
             + GetScreenSpaceAmbientOcclusion(uv + float2(stepUV.x, -stepUV.y)).indirectAmbientOcclusion
             + GetScreenSpaceAmbientOcclusion(uv - float2(stepUV.x, -stepUV.y)).indirectAmbientOcclusion;
    // Limit bleed from silhouettes and preserve authored material occlusion.
    half blocked = min(1.5h * (1.0h - center), saturate(1.0h - (center + sum) * 0.2h));
    blocked *= 0.18h + 0.38h * blocked;
    AmbientOcclusionFactor ao;
    ao.indirectAmbientOcclusion = min(surfaceData.occlusion, 1.0h - blocked);
    ao.directAmbientOcclusion = 1.0h - blocked * _AmbientOcclusionParam.w;
    return ao;
#else
    return CreateAmbientOcclusionFactor(inputData, surfaceData);
#endif
}

// Keep URP's probe, lightmap and additional-light paths intact.
half4 VillaFragmentPBR(InputData inputData, SurfaceData surfaceData)
{
#if defined(_SPECULARHIGHLIGHTS_OFF)
    const bool specularHighlightsOff = true;
#else
    const bool specularHighlightsOff = false;
#endif

    surfaceData.smoothness = IslandFilteredSmoothness(surfaceData.smoothness, inputData.normalWS);
    BRDFData brdfData;
    InitializeBRDFData(surfaceData, brdfData);
#if defined(DEBUG_DISPLAY)
    half4 debugColor;
    if (CanDebugOverrideOutputColor(inputData, surfaceData, brdfData, debugColor))
        return debugColor;
#endif

    BRDFData coatData = CreateClearCoatBRDFData(surfaceData, brdfData);
    half4 shadowMask = CalculateShadowMask(inputData);
    AmbientOcclusionFactor ao = VillaAmbientOcclusion(inputData, surfaceData);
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
    {
        lighting.mainLightColor = LightingPhysicallyBased(brdfData, coatData, mainLight,
            inputData.normalWS, inputData.viewDirectionWS, surfaceData.clearCoatMask, specularHighlightsOff);
        if (!specularHighlightsOff)
        {
            half3 key = mainLight.color * (mainLight.shadowAttenuation * mainLight.distanceAttenuation);
            lighting.mainLightColor += key * IslandSunSheen(brdfData, inputData.normalWS,
                inputData.viewDirectionWS, mainLight.direction);
        }
    }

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
