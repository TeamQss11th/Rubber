#ifndef RUBBER_SHORE_MIX
#define RUBBER_SHORE_MIX
TEXTURE2D(_ShoreDistances); SAMPLER(sampler_ShoreDistances);
TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
TEXTURE2D(_ShoreGrass); SAMPLER(sampler_ShoreGrass);
half3 ShoreMix(float3 p,half3 grass,half3 sand,half3 rock,half up,out half rockWeight)
{
    float3 dist=SAMPLE_TEXTURE2D(_ShoreDistances,sampler_ShoreDistances,p.xz/224+.5).rgb*8;
    half broad=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p.xz*.073).b;
    half fine=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p.xz*.341).b;
    float noise=(broad-.5)*2.6+(fine-.5)*1.25;
    float shore=dist.b-min(dist.r,dist.g);
    float inland=dist.g-dist.r;
    // Break up the margin while keeping steep faces and the waterline exposed.
    half level=smoothstep(.48,.93,up)*smoothstep(.32,1.32,p.y);
    half beach=1-smoothstep(.21,3.1,shore+noise*saturate(shore*.95));
    half turf=smoothstep(-.62,1.55,inland+noise)*level;
    half soil=(1-abs(2*turf-1))*.69;
    half3 loam=sand*half3(.63,.53,.37);
    half3 dry=lerp(lerp(rock,grass,turf),loam,soil);
    half drift=beach*level;
    rockWeight=(1-turf)*(1-drift);
    return lerp(dry,sand,drift);
}
#endif
