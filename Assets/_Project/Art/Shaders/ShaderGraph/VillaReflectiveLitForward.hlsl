#ifndef RUBBER_VILLA_REFLECTIVE_LIT_FORWARD_INCLUDED
#define RUBBER_VILLA_REFLECTIVE_LIT_FORWARD_INCLUDED

#define RUBBER_VILLA_SUN_RIM_LIT_PASS
#include "VillaSunRim.hlsl"
#include "VillaSunLighting.hlsl"

half4 VillaReflectiveFragmentPBR(InputData inputData, SurfaceData surfaceData)
{
    float3 rim;
    float strength = lerp(0.63, 1.08, surfaceData.smoothness);
    VillaSunRim_float(inputData.positionWS, inputData.normalWS, strength, 0.63, rim);
    surfaceData.emission += rim;
    return VillaFragmentPBR(inputData, surfaceData);
}

// Keep the URP Lit pass's surface sampling and render state for legacy materials.
#define UniversalFragmentPBR VillaReflectiveFragmentPBR
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
#undef UniversalFragmentPBR

#endif
