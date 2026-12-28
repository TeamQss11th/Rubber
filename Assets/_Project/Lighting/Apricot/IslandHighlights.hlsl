#ifndef RUBBER_ISLAND_HIGHLIGHTS_INCLUDED
#define RUBBER_ISLAND_HIGHLIGHTS_INCLUDED

// The island has a sky probe, even under roofs. Keep the normal-incidence
// reflectance, but let upward rays see more sky than rays into the ground.
half IslandSkyFresnel(BRDFData brdf, half nv, half reflectedY)
{
    half sky = smoothstep(-.18h, .68h, reflectedY);
    half polish = 1.0h - brdf.perceptualRoughness;
    half weight = lerp(.14h, .46h, polish * polish) * lerp(.20h, 1.0h, sky);
    // Metallic surfaces already carry their own coloured F0.
    weight = lerp(weight, .62h, brdf.reflectivity);
    #if defined(_SURFACE_TYPE_TRANSPARENT)
        weight = lerp(.28h, .82h, sky);
    #endif
    // Spread the sky over the upper arc, instead of concentrating the energy
    // at the last few pixels of the silhouette.
    half falloff = (1.0h - nv) * (1.0h - nv);
    return lerp(falloff * falloff, falloff, sky) * weight;
}

// Two scales of sheen. The broad term rolls into the lit face while the
// smaller reflection travels with the half-vector. Caller supplies the
// actual key radiance, including shadow visibility, AO and light colour.
half3 IslandSunSheen(BRDFData brdf, half3 n, half3 v, half3 l)
{
    half nl = dot(n, l);
    half nv = saturate(dot(n, v));
    half nh = saturate(dot(n, SafeNormalize(l + v)));
    half polish = 1.0h - brdf.perceptualRoughness;
    half edge = (1.0h - nv) * (1.0h - nv);
    half shoulder = edge * smoothstep(-.10h, .44h, nl) * saturate(.5h - .65h * dot(v,l));
    half3 scatter = (.035h + .68h * brdf.diffuse) * shoulder * (1.0h - brdf.reflectivity);
    half sharpness = exp2(4.5h + 4.5h * polish);
    half lobe = pow(nh, sharpness) * saturate(nl) * (.46h + .54h * edge);
    return polish * (scatter + lobe * lerp(.56h, .16h, brdf.reflectivity));
}

// Normal variation across a pixel broadens a specular peak instead of
// allowing tiny changes in the viewing angle to produce white sparkles.
half IslandFilteredSmoothness(half smoothness, half3 n)
{
    float3 dx = ddx(n), dy = ddy(n);
    float variance = min(.055, .25 * (dot(dx, dx) + dot(dy, dy)));
    float r = 1.0 - smoothness;
    return 1.0h - saturate(sqrt(sqrt(r*r*r*r + variance)));
}
#endif
