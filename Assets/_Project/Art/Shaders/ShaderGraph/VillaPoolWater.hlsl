#ifndef RUBBER_VILLA_POOL_WATER_INCLUDED
#define RUBBER_VILLA_POOL_WATER_INCLUDED

#if !defined(SHADERGRAPH_PREVIEW)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#endif

static const float kVillaAirToWaterIOR = 1.0 / 1.333;

float2 VillaPoolCellPhase(float2 cell)
{
    float3 hash = frac(cell.xyx * float3(0.1031, 0.11369, 0.13787));
    hash += dot(hash, hash.yzx + 19.19);
    return frac((hash.xx + hash.yz) * hash.zy);
}

float2 VillaPoolPhaseNoise(float2 position)
{
    float2 cell = floor(position);
    float2 fraction = frac(position);
    float2 blend = fraction * fraction * (3.0 - 2.0 * fraction);
    float2 lower = lerp(VillaPoolCellPhase(cell), VillaPoolCellPhase(cell + float2(1.0, 0.0)), blend.x);
    float2 upper = lerp(VillaPoolCellPhase(cell + float2(0.0, 1.0)), VillaPoolCellPhase(cell + 1.0), blend.x);
    return lerp(lower, upper, blend.y);
}

void VillaPoolRipples_float(float3 PositionWS, float Strength, float Speed, out float2 Slope, out float3 NormalWS)
{
    float2 p = PositionWS.xz;
    float t = _Time.y * Speed;
    float2 broadPhase = float2(dot(p, float2(2.3, 0.9)) - 1.9 * t,
        dot(p, float2(-1.1, 3.1)) - 1.35 * t);
    float3 shortPhase = float3(dot(p, float2(16.4, 6.2)) - 6.6 * t,
        dot(p, float2(-9.5, 20.6)) - 8.1 * t,
        dot(p, float2(23.4, -12.8)) - 9.3 * t);
    // Slowly changing phase bends the short crests without changing their direction each frame.
    float2 broadWaves = sin(broadPhase);
    float2 phaseNoise = VillaPoolPhaseNoise(p * 2.7 - t * float2(0.46, -0.31));
    float2 bend = (phaseNoise - 0.5) * 2.0;
    shortPhase += float3(3.1 * bend.x + bend.y, -1.6 * bend.x + 2.8 * bend.y, 2.3 * bend.x - 2.0 * bend.y);
    shortPhase += float3(0.92 * broadWaves.y, 0.72 * broadWaves.x, 0.53 * (broadWaves.x - broadWaves.y));
    float2 broadFootprint = fwidth(broadPhase);
    float3 shortFootprint = fwidth(shortPhase);
    broadWaves *= exp2(-broadFootprint * broadFootprint);
    float3 shortWaves = sin(shortPhase) * exp2(-shortFootprint * shortFootprint);
    float2 broad = float2(0.93, 0.36) * broadWaves.x + float2(-0.33, 0.94) * (0.68 * broadWaves.y);
    float2 fine = float2(0.94, 0.35) * shortWaves.x + float2(-0.42, 0.91) * (0.78 * shortWaves.y)
        + float2(0.88, -0.48) * (0.62 * shortWaves.z);
    fine *= lerp(0.68, 1.24, phaseNoise.x);

    Slope = (0.49 * broad + 0.32 * fine) * Strength;
    float2 reflectionSlope = (0.32 * broad + 0.80 * fine) * Strength;
    NormalWS = normalize(float3(-reflectionSlope.x, 1.0, -reflectionSlope.y));
}

#if !defined(SHADERGRAPH_PREVIEW)
bool VillaPoolScenePoint(float2 uv, out float3 positionWS)
{
    float rawDepth = SampleSceneDepth(uv);
    positionWS = 0.0;
#if UNITY_REVERSED_Z
    if (rawDepth <= 0.000001)
        return false;
#else
    if (rawDepth >= 0.999999)
        return false;
    rawDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, rawDepth);
#endif
    positionWS = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
    return true;
}
#endif

void VillaPoolRefraction_float(float3 PositionWS, float2 Slope, float RefractionPixels,
    out float3 Background, out float WaterDepth, out float2 FloorXZ)
{
    Background = 0.0;
    WaterDepth = 8.0;
    FloorXZ = PositionWS.xz;
#if !defined(SHADERGRAPH_PREVIEW)
    float4 screen = ComputeScreenPos(TransformWorldToHClip(PositionWS));
    float2 sceneUV = screen.xy / screen.w;
    float3 floorWS;
    if (!VillaPoolScenePoint(sceneUV, floorWS))
        return;

    WaterDepth = clamp(PositionWS.y - floorWS.y, 0.0, 8.0);
    float edgeDistance = min(min(sceneUV.x, sceneUV.y), min(1.0 - sceneUV.x, 1.0 - sceneUV.y));
    float edgeFade = saturate(edgeDistance * min(_ScaledScreenParams.x, _ScaledScreenParams.y) / 8.0);
    float bankFade = smoothstep(0.025, 0.30, WaterDepth);
    UNITY_BRANCH
    if (bankFade * RefractionPixels > 0.01)
    {
        float3 view = GetWorldSpaceNormalizeViewDir(PositionWS);
        float3 flatRay = refract(-view, float3(0.0, 1.0, 0.0), kVillaAirToWaterIOR);
        float3 rippleNormal = normalize(float3(-Slope.x, 1.0, -Slope.y));
        float3 rippleRay = refract(-view, rippleNormal, kVillaAirToWaterIOR);
        // Intersect both directions with the bottom's plane to keep the tile image anchored.
        float2 floorShift = (rippleRay.xz / max(0.25, -rippleRay.y) - flatRay.xz / max(0.25, -flatRay.y)) * (1.4 * WaterDepth);
        float4 warped = ComputeScreenPos(TransformWorldToHClip(floorWS + float3(floorShift.x, 0.0, floorShift.y)));
        float2 offsetPixels = (warped.xy / max(warped.w, 0.0001) - sceneUV) * _ScaledScreenParams.xy;
        offsetPixels *= RefractionPixels / (RefractionPixels + abs(offsetPixels));
        offsetPixels *= bankFade * edgeFade;
        float2 refractedUV = saturate(sceneUV + offsetPixels / _ScaledScreenParams.xy);
        float3 refractedWS;
        // Above-water objects and the dry pool rim must stay out of the refraction.
        if (VillaPoolScenePoint(refractedUV, refractedWS) && refractedWS.y < PositionWS.y - 0.01 &&
            TransformWorldToView(refractedWS).z < TransformWorldToView(PositionWS).z - 0.02)
        {
            sceneUV = refractedUV;
            floorWS = refractedWS;
        }
    }
    FloorXZ = floorWS.xz;
    WaterDepth = clamp(PositionWS.y - floorWS.y, 0.0, 8.0);
    Background = SampleSceneColor(sceneUV);
#endif
}

float VillaPoolCaustics(float2 FloorXZ, float Depth, float3 SunDir, float Speed)
{
    float3 underwaterSun = refract(-SunDir, float3(0.0, 1.0, 0.0), kVillaAirToWaterIOR);
    float2 p = FloorXZ - underwaterSun.xz * (Depth / max(0.35, -underwaterSun.y));
    float t = _Time.y * Speed;
    float2 phase = float2(dot(p, float2(12.3, 4.1)) - t * 2.7,
        dot(p, float2(-5.4, 13.5)) - t * 3.6);
    float breakup = sin(dot(p, float2(4.1, -6.3)) + t * 1.55);
    float2 curved = phase + sin(phase.yx) * float2(1.02, 0.91) + float2(0.63, -0.52) * breakup;
    float2 crest = abs(sin(curved));
    float2 antialias = min(fwidth(curved) * 0.5, 0.2);
    float2 focusedLight = 1.0 - smoothstep(0.025, 0.22 + antialias, crest);
    float depthFade = smoothstep(0.035, 0.21, Depth) * (1.0 - smoothstep(0.85, 3.25, Depth));
    float detailFade = 1.0 - smoothstep(0.06, 0.20, length(fwidth(p)));
    return max(focusedLight.x, 0.7 * focusedLight.y) * depthFade * detailFade
        * smoothstep(0.02, 0.4, SunDir.y) * lerp(0.5, 1.0, saturate(0.5 + 0.5 * breakup));
}

float VillaPoolFresnel(float cosIncident, float cosTransmitted)
{
    // Unpolarized reflection at the air-water interface.
    float s = (kVillaAirToWaterIOR * cosIncident - cosTransmitted) / (kVillaAirToWaterIOR * cosIncident + cosTransmitted);
    float p = (kVillaAirToWaterIOR * cosTransmitted - cosIncident) / (kVillaAirToWaterIOR * cosTransmitted + cosIncident);
    return 0.5 * (s * s + p * p);
}

void VillaPoolOptics_float(float3 PositionWS, float3 NormalWS, float3 Background, float WaterDepth, float2 FloorXZ,
    float4 ShallowTint, float4 DeepTint, float DepthDistance, float Density, float Roughness, float CausticStrength,
    float ReflectionStrength, float SceneReflection, float SunGlintStrength, float Speed, float4 ScreenReflection, out float3 Color)
{
#if defined(SHADERGRAPH_PREVIEW)
    Color = lerp(ShallowTint.rgb, DeepTint.rgb, saturate((1.0 - NormalWS.y) * 120.0));
#else
    float3 viewWS = GetWorldSpaceNormalizeViewDir(PositionWS);
    float4 shadowCoord = TransformWorldToShadowCoord(PositionWS);
    Light sun = GetMainLight(shadowCoord);
    float sunVisibility = sun.distanceAttenuation * sun.shadowAttenuation;
#if defined(_LIGHT_LAYERS)
    sunVisibility *= IsMatchingLightLayer(sun.layerMask, GetMeshRenderingLayer()) ? 1.0 : 0.0;
#endif

    // The tile image already contains scene lighting and fog. Caustics only brighten its lit areas.
    float caustics = VillaPoolCaustics(FloorXZ, WaterDepth, sun.direction, Speed) * CausticStrength;
    float sunPeak = max(sun.color.r, max(sun.color.g, sun.color.b));
    float3 sunHue = sun.color / max(0.0001, sunPeak);
    float3 sunColor = sun.color / (1.0 + 0.48 * sunPeak);
    float3 tile = Background * (1.0 + caustics * sunColor * sunVisibility);

    float3 tint = lerp(ShallowTint.rgb, DeepTint.rgb, smoothstep(0.0, max(0.1, DepthDistance), WaterDepth));
    float NoV = saturate(dot(NormalWS, viewWS));
    float cosTransmitted = sqrt(1.0 - kVillaAirToWaterIOR * kVillaAirToWaterIOR * (1.0 - NoV * NoV));
    float opticalDepth = WaterDepth / cosTransmitted;
    float3 transmittance = exp2(-opticalDepth * max(0.05, Density) * float3(0.79, 0.36, 0.24));
    float3 scatter = tint * (0.04 + 0.52 * SceneReflection + 0.36 * sunColor * sunVisibility);
    float fog = ComputeFogFactor(TransformWorldToHClip(PositionWS).z);
    float3 body = tile * transmittance + MixFog(scatter, fog) * (1.0 - transmittance);

    float fresnel = VillaPoolFresnel(NoV, cosTransmitted);
    float4 screen = ComputeScreenPos(TransformWorldToHClip(PositionWS));
    float3 reflection = GlossyEnvironmentReflection(reflect(-viewWS, NormalWS), PositionWS,
        saturate(Roughness), 1.0, screen.xy / screen.w);
    reflection *= lerp(1.0, sunHue, 0.42 * smoothstep(0.0, 0.1, sunPeak * sun.distanceAttenuation));

    float3 probeComposite = lerp(body, MixFog(reflection, fog), fresnel * saturate(ReflectionStrength * SceneReflection));
    // Scene color includes atmospheric fog. Hit confidence lets the cubemap fill the missing regions.
    float3 screenComposite = lerp(body, ScreenReflection.rgb, fresnel * saturate(ReflectionStrength));

    float NoH = saturate(dot(NormalWS, SafeNormalize(sun.direction + viewWS)));
    float lobeWidth = lerp(0.014, 0.14, saturate(Roughness));
    float width2 = lobeWidth * lobeWidth;
    float specularLobe = width2 / max(width2, 1.0 - NoH * NoH * (1.0 - width2));
    float sheen = 0.07 * pow(saturate(SafeNormalize(sun.direction + viewWS).y), 92.0);
    float glint = sheen + 0.93 * specularLobe * specularLobe;
    glint *= sunVisibility * smoothstep(0.0, 0.15, dot(sun.direction, NormalWS)) * SunGlintStrength;
    Color = lerp(probeComposite, screenComposite, ScreenReflection.a)
        + MixFogColor(sunColor * glint, float3(0.0, 0.0, 0.0), fog);
#endif
}

#endif
