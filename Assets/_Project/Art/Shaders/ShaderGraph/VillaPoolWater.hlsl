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

// Smooth random height with analytic derivatives. Keep the gradient and the
// parallax height on the same field, even when two wave fronts intersect.
float3 VillaPoolHeight(float2 p, float2 axis, float stretch)
{
    float2 crossAxis = float2(-axis.y,axis.x)*stretch;
    float2 uv = float2(dot(p,axis),dot(p,crossAxis));
    float2 cell = floor(uv), f = frac(uv);
    float2 u = f*f*f*(f*(6.0*f-15.0)+10.0);
    float2 du = 30.0*f*f*(f-1.0)*(f-1.0);
    float a = VillaPoolCellPhase(cell).x;
    float b = VillaPoolCellPhase(cell+float2(1,0)).x;
    float c = VillaPoolCellPhase(cell+float2(0,1)).x;
    float d = VillaPoolCellPhase(cell+1).x;
    float2 slope = du*float2(lerp(b-a,d-c,u.y),lerp(c-a,d-b,u.x));
    return float3(axis*slope.x+crossAxis*slope.y,lerp(lerp(a,b,u.x),lerp(c,d,u.x),u.y)-.5);
}

float3 VillaPoolSwell(float2 p, float t, float2 energy)
{
    float3 broad = VillaPoolHeight(p+float2(.26,-.32)*t,float2(.72,1.53),.61);
    float3 shortWave = VillaPoolHeight(p+float2(-.17,-.14)*t,float2(-2.35,1.08),.52);
    return .066*energy.x*broad + .039*energy.y*shortWave;
}

void VillaPoolRipples_float(float3 PositionWS, float Strength, float Speed, out float2 Slope, out float3 NormalWS)
{
    float2 p = PositionWS.xz;
    float t = _Time.y * Speed;
    // Advect three independently oriented fields in world metres. The slow
    // field bends the shorter crests so they never march in parallel rows.
    float2 flow = VillaPoolPhaseNoise(p * .67 + float2(-.17, .12) * t) - .5;
    float2 q = p + flow * .37;
    float2 swell = VillaPoolPhaseNoise(float2(dot(q, float2(1.24, .52)),
        dot(q, float2(-.86, 1.95))) + float2(-.48, .27) * t) * 2 - 1;
    float2 mid = VillaPoolPhaseNoise(float2(dot(q, float2(3.75, -2.54)),
        dot(q, float2(2.18, 3.22))) + float2(.76, .54) * t + .36 * swell) * 2 - 1;
    float2 fine = VillaPoolPhaseNoise(float2(dot(q, float2(-4.79, 8.36)),
        dot(q, float2(-7.24, -4.14))) + float2(-1.23, .8) * t + .62 * mid) * 2 - 1;
    float footprint = length(fwidth(q));
    mid *= 1.0 - smoothstep(.045, .25, footprint);
    fine *= (1.0 - smoothstep(.017, .11, footprint)) * (.83 + .57 * flow.x);

    // Refraction sees the broader displacement. Reflections also catch capillary waves.
    Slope = Strength * (.62 * swell + .30 * mid + .14 * fine);
    float2 reflectionSlope = Strength * (.53 * swell + .85 * mid + .73 * fine);
#if !defined(SHADERGRAPH_PREVIEW)
    // Preserve the original low-strength ripple profile used by the other pools.
    float relief = smoothstep(.077,.12,Strength);
    if (relief > 0)
    {
        float3 view = GetWorldSpaceNormalizeViewDir(PositionWS);
        float2 packets = VillaPoolPhaseNoise(p*.32 + flow*.27 + float2(.094,-.12)*t);
        float2 energy = .22 + 1.17*smoothstep(.16,.87,packets);
        float2 waveUV = p + .43*flow + .056*swell;
        float height = VillaPoolSwell(waveUV,t,energy).z;
        float2 shift = view.xz * height / max(.36,abs(view.y));
        float2 gradient = VillaPoolSwell(waveUV+shift*relief,t,energy).xy;
        float2 shape = gradient * relief * (1.0-smoothstep(.14,.48,footprint));
        float activity = lerp(1.0,.37+.45*(energy.x+energy.y),relief);
        Slope *= activity;
        Slope += shape*.86;
        reflectionSlope = reflectionSlope * (1.0-.32*relief)*activity + shape*.85;
    }
#endif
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
    if (GetWorldSpaceNormalizeViewDir(PositionWS).y < 0.0)
    {
        // Looking up through the surface. The sky has no depth.
        Background = SampleSceneColor(saturate(sceneUV + Slope * .085));
        WaterDepth = 0.0;
        return;
    }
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
    // Keep tile contrast in the half-resolution URP opaque texture. Cap the correction
    // relative to the centre sample so silhouettes can't introduce bright halos.
    Background = SampleSceneColor(sceneUV);
    float2 texel = _CameraOpaqueTexture_TexelSize.xy;
    float3 neighbours = SampleSceneColor(sceneUV + float2(texel.x,0)) +
                        SampleSceneColor(sceneUV - float2(texel.x,0)) +
                        SampleSceneColor(sceneUV + float2(0,texel.y)) +
                        SampleSceneColor(sceneUV - float2(0,texel.y));
    float3 detail = Background - neighbours * .25;
    Background += bankFade * clamp(detail * .56, -.17 * Background, .17 * Background);
#endif
}

float VillaPoolCaustics(float2 FloorXZ, float Depth, float3 SunDir, float Speed)
{
    float3 underwaterSun = refract(-SunDir, float3(0.0, 1.0, 0.0), kVillaAirToWaterIOR);
    float2 p = FloorXZ - underwaterSun.xz * (Depth / max(0.35, -underwaterSun.y));
    float t = _Time.y * Speed;
    // Warped cellular ridges approximate the moving bands of focused sunlight.
    float2 flow = VillaPoolPhaseNoise(p * 1.43 + float2(.25,-.31) * t) - .5;
    float2 q = float2(dot(p, float2(1.71, .91)), dot(p, float2(-.91, 1.71)))
        + .83 * flow + float2(.13,.17) * t;
    float2 cell = floor(q);
    float2 f = frac(q);
    float2 nearest = 4.0;
    [unroll] for (int y = -1; y <= 1; ++y)
    [unroll] for (int x = -1; x <= 1; ++x)
    {
        float2 offset = float2(x,y);
        float2 seed = VillaPoolCellPhase(cell + offset);
        float2 delta = offset + .5 + .39 * sin(6.283185 * seed + float2(.81,1.14) * t) - f;
        float d = dot(delta,delta);
        nearest = float2(min(nearest.x,d), min(nearest.y,max(nearest.x,d)));
    }
    float ridge = sqrt(nearest.y) - sqrt(nearest.x);
    float pixel = max(.001, length(fwidth(q)));
    float width = .076 + .042 * flow.y;
    float focus = (1.0 - smoothstep(.0, width + pixel, ridge)) * width / (width + .52 * pixel);
    float depthFade = smoothstep(.04, .25, Depth) * (1.0 - smoothstep(1.5, 3.8, Depth));
    return focus * depthFade * smoothstep(.02,.4,SunDir.y) * (.84 + .55 * flow.x);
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
    Color = Background;
    float3 viewWS = GetWorldSpaceNormalizeViewDir(PositionWS);
    // From below, use the water-to-air critical angle. Outside Snell's window
    // the underside reflects the pool instead of projecting the deck overhead.
    UNITY_BRANCH
    if (viewWS.y < 0.0)
    {
        float cosWater = saturate(dot(-NormalWS, viewWS));
        float sinAir2 = (1.0 - cosWater * cosWater) / (kVillaAirToWaterIOR * kVillaAirToWaterIOR);
        float cosAir = sqrt(saturate(1.0 - sinAir2));
        float reflected = VillaPoolFresnel(cosAir, max(.001, cosWater));
        float4 pixel = ComputeScreenPos(TransformWorldToHClip(PositionWS));
        float3 ray = reflect(-viewWS, NormalWS);
        float3 pool = GlossyEnvironmentReflection(ray, PositionWS, max(.12, Roughness), 1.0, pixel.xy / pixel.w);
        float3 bounced = lerp(pool * SceneReflection, ScreenReflection.rgb, ScreenReflection.a);
        float3 submerged = bounced * float3(.23, .74, .80) + ShallowTint.rgb * .23;
        float3 through = lerp(Background, ShallowTint.rgb, .12);
        Color = lerp(through, submerged, reflected);
        return;
    }
    float4 shadowCoord = TransformWorldToShadowCoord(PositionWS);
    Light sun = GetMainLight(shadowCoord);
    float sunVisibility = sun.distanceAttenuation * sun.shadowAttenuation;
#if defined(_LIGHT_LAYERS)
    sunVisibility *= IsMatchingLightLayer(sun.layerMask, GetMeshRenderingLayer()) ? 1.0 : 0.0;
#endif

    // The tile image already contains scene lighting and fog. Caustics only brighten its lit areas.
    float surfaceGain = saturate((ReflectionStrength - 1.0) * .5);
    float2 lens = VillaPoolPhaseNoise(FloorXZ*.74 + float2(.1,-.08)*(_Time.y*Speed))-.5;
    float caustics = VillaPoolCaustics(FloorXZ + surfaceGain*.36*lens, WaterDepth, sun.direction, Speed) * CausticStrength;
    caustics *= 1.0 + surfaceGain*(1.16*lens.y-.18);
    float sunPeak = max(sun.color.r, max(sun.color.g, sun.color.b));
    float3 sunHue = sun.color / max(0.0001, sunPeak);
    float3 sunColor = sun.color / (1.0 + 0.48 * sunPeak);
    float3 tile = Background * (1.0 + caustics * lerp(sunColor, sunPeak.xxx / (1.0 + .48 * sunPeak), .52) * sunVisibility);

    float3 tint = lerp(ShallowTint.rgb, DeepTint.rgb, smoothstep(0.0, max(0.1, DepthDistance), WaterDepth));
    float NoV = saturate(dot(NormalWS, viewWS));
    float cosTransmitted = sqrt(1.0 - kVillaAirToWaterIOR * kVillaAirToWaterIOR * (1.0 - NoV * NoV));
    float opticalDepth = WaterDepth / cosTransmitted;
    float3 absorption = lerp(float3(.86,.26,.18),float3(1.75,.18,.12),surfaceGain);
    float3 transmittance = exp2(-opticalDepth * max(0.05, Density) * absorption);
    float3 scatter = tint * (0.025 + 0.29 * SceneReflection + 0.21 * sunColor * sunVisibility);
    float fog = ComputeFogFactor(TransformWorldToHClip(PositionWS).z);
    float3 body = tile * transmittance + MixFog(scatter, fog) * (1.0 - transmittance);

    float fresnel = VillaPoolFresnel(NoV, cosTransmitted) * .83;
    // Steep crests catch the sky; the troughs retain the sharply refracted tile colour.
    float grazing = 1.0 - NoV;
    float crest = smoothstep(.025,.19,viewWS.y-NoV);
    float bank = smoothstep(.012,.18,WaterDepth);
    fresnel = lerp(fresnel, bank*saturate(.015 + .86*fresnel + .12*crest*grazing),surfaceGain);
    float4 screen = ComputeScreenPos(TransformWorldToHClip(PositionWS));
    float3 reflection = GlossyEnvironmentReflection(reflect(-viewWS, NormalWS), PositionWS,
        saturate(Roughness), 1.0, screen.xy / screen.w);
    reflection *= lerp(1.0, sunHue, 0.42 * smoothstep(0.0, 0.1, sunPeak * sun.distanceAttenuation));
    float3 reflectedDir = reflect(-viewWS, NormalWS);
    float3 sky = lerp(unity_FogColor.rgb * float3(.65,.96,1), float3(.08,.38,.64) * saturate(sunPeak),
                      smoothstep(0,.48,reflectedDir.y));
    reflection = lerp(reflection, sky, surfaceGain*(.12+.32*crest));

    float3 probeComposite = lerp(body, MixFog(reflection, fog), fresnel * saturate(saturate(ReflectionStrength) * SceneReflection));
    // Scene color includes atmospheric fog. Hit confidence lets the cubemap fill the missing regions.
    float3 screenComposite = lerp(body, ScreenReflection.rgb, fresnel * saturate(ReflectionStrength));

    float NoH = saturate(dot(NormalWS, SafeNormalize(sun.direction + viewWS)));
    float lobeWidth = lerp(0.014, 0.14, saturate(Roughness));
    float width2 = lobeWidth * lobeWidth;
    float specularLobe = width2 / max(width2, 1.0 - NoH * NoH * (1.0 - width2));
    float sheen = 0.07 * pow(saturate(SafeNormalize(sun.direction + viewWS).y), 92.0);
    float glint = sheen + 0.93 * specularLobe * specularLobe;
    glint += surfaceGain * bank * (.11 * pow(NoH, 145) + 1.45 * pow(NoH, 1050));
    glint *= sunVisibility * smoothstep(0.0, 0.15, dot(sun.direction, NormalWS)) * SunGlintStrength;
    Color = lerp(probeComposite, screenComposite, ScreenReflection.a)
        + MixFogColor(sunColor * glint, float3(0.0, 0.0, 0.0), fog);
#endif
}

#endif
