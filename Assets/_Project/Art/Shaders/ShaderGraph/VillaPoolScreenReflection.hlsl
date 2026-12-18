#ifndef RUBBER_VILLA_POOL_SCREEN_REFLECTION_INCLUDED
#define RUBBER_VILLA_POOL_SCREEN_REFLECTION_INCLUDED

#if !defined(SHADERGRAPH_PREVIEW)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

// A reflected ray exits at a different step for each pixel. Avoid implicit
// texture gradients inside the divergent trace and binary search.
float VillaPoolDepthLod(float2 uv)
{
    uv = ClampAndScaleUVForBilinear(UnityStereoTransformScreenSpaceTex(uv), _CameraDepthTexture_TexelSize.xy);
    return SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, uv, 0).r;
}

float3 VillaPoolColorLod(float2 uv)
{
    uv = ClampAndScaleUVForBilinear(UnityStereoTransformScreenSpaceTex(uv), _CameraOpaqueTexture_TexelSize.xy);
    return SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_CameraOpaqueTexture, uv, 0).rgb;
}

struct VillaPoolScreenRay
{
    float2 uv;
    float2 deltaUV;
    float2 inverseW;
    float2 depthOverW;
};

float VillaPoolRayDepth(VillaPoolScreenRay ray, float t)
{
    return lerp(ray.depthOverW.x, ray.depthOverW.y, t) / lerp(ray.inverseW.x, ray.inverseW.y, t);
}

float VillaPoolReflectionEyeDepth(float rawDepth)
{
    return IsPerspectiveProjection() ? LinearEyeDepth(rawDepth, _ZBufferParams) : LinearDepthToEyeDepth(rawDepth);
}

float VillaPoolRayDelta(VillaPoolScreenRay ray, float t)
{
    float rawDepth = VillaPoolDepthLod(ray.uv + ray.deltaUV * t);
    return VillaPoolRayDepth(ray, t) - VillaPoolReflectionEyeDepth(rawDepth);
}

float VillaPoolScreenRayLimit(float2 uv, float2 deltaUV)
{
    float2 boundary = step(0.0, deltaUV);
    float2 travel = abs(boundary - uv) / max(abs(deltaUV), 0.00001);
    return saturate(min(travel.x, travel.y));
}

bool VillaPoolBuildScreenRay(float3 originWS, float3 directionWS, float range, out VillaPoolScreenRay ray)
{
    ray = (VillaPoolScreenRay)0;
    float3 originVS = TransformWorldToView(originWS);
    float3 directionVS = mul((float3x3)UNITY_MATRIX_V, directionWS);
    float nearZ = -_ProjectionParams.y - 0.01;
    if (originVS.z >= nearZ)
        return false;

    if (directionVS.z > 0.0001)
        range = min(range, (nearZ - originVS.z) / directionVS.z);

    float3 endVS = originVS + directionVS * range;
    float4 from = ComputeScreenPos(mul(UNITY_MATRIX_P, float4(originVS, 1.0)));
    float4 to = ComputeScreenPos(mul(UNITY_MATRIX_P, float4(endVS, 1.0)));
    ray.inverseW = rcp(float2(from.w, to.w));
    ray.uv = from.xy * ray.inverseW.x;
    ray.deltaUV = to.xy * ray.inverseW.y - ray.uv;
    ray.depthOverW = -float2(originVS.z, endVS.z) * ray.inverseW;
    return all(ray.uv > 0.0) && all(ray.uv < 1.0);
}

float4 VillaPoolTraceReflection(float3 positionWS, float3 directionWS, float range, float thickness, float side)
{
    float3 originWS = positionWS + float3(0.0, side * 0.026, 0.0) + directionWS * 0.035;
    VillaPoolScreenRay ray;
    if (!VillaPoolBuildScreenRay(originWS, directionWS, range, ray))
        return 0.0;

    float limit = VillaPoolScreenRayLimit(ray.uv, ray.deltaUV);
    float2 pixelSpan = abs(ray.deltaUV * limit) * _ScaledScreenParams.xy;
    float span = max(pixelSpan.x, pixelSpan.y);
    if (span < 1.0)
        return 0.0;

    const int maxSteps = 28;
    int steps = min(maxSteps, max(3, (int)ceil(span * 0.25)));
    float previousT = 0.0;
    float previousDelta = VillaPoolRayDelta(ray, previousT);
    UNITY_LOOP
    for (int i = 1; i <= steps; ++i)
    {
        float fraction = (float)i / steps;
        // Spend more of the fixed sample budget near the water, where small objects matter most.
        float t = limit * fraction * (0.45 + 0.55 * fraction);
        float delta = VillaPoolRayDelta(ray, t);
        UNITY_BRANCH
        if (previousDelta < 0.0 && delta >= 0.0)
        {
            float lo = previousT;
            float hi = t;
            UNITY_UNROLL
            for (int refine = 0; refine < 4; ++refine)
            {
                float middle = 0.5 * (lo + hi);
                if (VillaPoolRayDelta(ray, middle) < 0.0)
                    lo = middle;
                else
                    hi = middle;
            }

            float2 hitUV = ray.uv + ray.deltaUV * hi;
            float rawHit = VillaPoolDepthLod(hitUV);
            float hitDepth = VillaPoolReflectionEyeDepth(rawHit);
            float gap = VillaPoolRayDepth(ray, hi) - hitDepth;
            // A front surface at a depth discontinuity must not stretch along the ray.
            UNITY_BRANCH
            if (gap >= -0.002 && gap < thickness && hitDepth < _ProjectionParams.z - 0.01)
            {
                #if !UNITY_REVERSED_Z
                    rawHit = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, rawHit);
                #endif
                float3 hitWS = ComputeWorldSpacePosition(hitUV, rawHit, UNITY_MATRIX_I_VP);
                float hitDistance = distance(hitWS, positionWS);
                float2 edge = min(hitUV, 1.0 - hitUV);
                float confidence = smoothstep(0.004, 0.075, min(edge.x, edge.y))
                    * (1.0 - smoothstep(range * 0.62, range, hitDistance))
                    * (1.0 - smoothstep(thickness * 0.45, thickness, gap))
                    * smoothstep(-0.02, 0.045, side * (hitWS.y - positionWS.y));
                if (confidence > 0.001)
                    return float4(VillaPoolColorLod(hitUV), confidence);
            }
        }

        previousT = t;
        previousDelta = delta;
    }
    return 0.0;
}
#endif

void VillaPoolScreenReflection_float(float3 PositionWS, float3 NormalWS, float WaterDepth, float Roughness,
    float Strength, float MaxDistance, float Thickness, out float4 Reflection)
{
    Reflection = 0.0;
#if !defined(SHADERGRAPH_PREVIEW)
    float3 viewWS = GetWorldSpaceNormalizeViewDir(PositionWS);
    float side = viewWS.y < 0.0 ? -1.0 : 1.0;
    UNITY_BRANCH
    if (Strength <= 0.0 || (side > 0 && WaterDepth >= 8.0) || min(_CameraOpaqueTexture_TexelSize.z, _CameraOpaqueTexture_TexelSize.w) <= 2.0)
        return;

    float3 directionWS = reflect(-viewWS, NormalWS);
    float weight = saturate(Strength) * (1.0 - smoothstep(0.78, 0.96, side * dot(viewWS, NormalWS)))
        * (1.0 - smoothstep(0.10, 0.32, Roughness)) * smoothstep(0.0, 0.035, side * directionWS.y);
    UNITY_BRANCH
    if (weight <= 0.002)
        return;

    Reflection = VillaPoolTraceReflection(PositionWS, directionWS, max(0.1, MaxDistance), max(0.005, Thickness), side);
    Reflection.a *= weight;
#endif
}

#endif
