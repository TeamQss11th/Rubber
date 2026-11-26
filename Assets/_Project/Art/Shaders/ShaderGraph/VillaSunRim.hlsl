#ifndef RUBBER_VILLA_SUN_RIM_INCLUDED
#define RUBBER_VILLA_SUN_RIM_INCLUDED

#if !defined(RUBBER_VILLA_SUN_RIM_LIT_PASS) && !defined(SHADERGRAPH_PREVIEW) && defined(SHADERPASS) && defined(SHADERPASS_FORWARD) && defined(SHADERPASS_GBUFFER)
    #if SHADERPASS == SHADERPASS_FORWARD || SHADERPASS == SHADERPASS_GBUFFER
        #define RUBBER_VILLA_SUN_RIM_LIT_PASS
    #endif
#endif

#if defined(RUBBER_VILLA_SUN_RIM_LIT_PASS)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#endif

void VillaSunRim_float(float3 PositionWS, float3 NormalWS, float Strength, float Width, out float3 RimColor)
{
    RimColor = 0.0;

    // The view-dependent highlight must stay out of the lightmap bake.
#if defined(RUBBER_VILLA_SUN_RIM_LIT_PASS)
    UNITY_BRANCH
    if (Strength <= 0.0)
        return;

    Light sun = GetMainLight();
    float3 normalWS = normalize(NormalWS);
    float3 viewWS = GetWorldSpaceNormalizeViewDir(PositionWS);
    float backlight = smoothstep(-0.08, 0.50, dot(sun.direction, -viewWS));
    float grazing = 1.0 - saturate(dot(normalWS, viewWS));
    float edge = smoothstep(1.0 - clamp(Width, 0.1, 0.8), 1.0, grazing);

    // Soften the terminator so the highlight carries across the edge.
    float sunFacing = smoothstep(-0.12, 0.35, dot(normalWS, sun.direction));
    float rim = backlight * edge * sunFacing;
    UNITY_BRANCH
    if (rim <= 0.0)
        return;

#if defined(_LIGHT_LAYERS)
    if (!IsMatchingLightLayer(sun.layerMask, GetMeshRenderingLayer()))
        return;
#endif

#if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(PositionWS));
#else
    float4 shadowCoord = TransformWorldToShadowCoord(PositionWS);
#endif
    float shadow = MainLightRealtimeShadow(shadowCoord);
    float visibility = smoothstep(0.2, 0.9, shadow);
    // Keep the light's RGB ratios when strong sunlight pushes the rim into HDR.
    float sunPeak = max(sun.color.r, max(sun.color.g, sun.color.b));
    float3 sunRadiance = sun.color / max(1.0, sunPeak);
    RimColor = sunRadiance * (Strength * rim * visibility * sun.distanceAttenuation);
#endif
}

#if !defined(SHADERGRAPH_PREVIEW) && defined(SHADERPASS) && defined(SHADERPASS_FORWARD) && defined(SHADERPASS_GBUFFER)
    #if SHADERPASS == SHADERPASS_FORWARD
        #include "VillaSunLighting.hlsl"
        #define UniversalFragmentPBR VillaFragmentPBR
    #elif SHADERPASS == SHADERPASS_GBUFFER
        #include "VillaSunLighting.hlsl"
        #define GlobalIllumination VillaGlobalIllumination
    #endif
#endif

#endif
