#ifndef RUBBER_VILLA_REFLECTIVE_LIT_FORWARD_INCLUDED
#define RUBBER_VILLA_REFLECTIVE_LIT_FORWARD_INCLUDED

#include "VillaSunLighting.hlsl"

// Keep the URP Lit pass's surface sampling and render state for legacy materials.
#define UniversalFragmentPBR VillaFragmentPBR
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
#undef UniversalFragmentPBR

#endif
