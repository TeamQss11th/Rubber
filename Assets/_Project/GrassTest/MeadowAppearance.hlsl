#ifndef RUBBER_MEADOW_APPEARANCE
#define RUBBER_MEADOW_APPEARANCE

float _IslandNight;
float3 _IslandMoon;
float4 _KeyringOrigin, _KeyringDirection, _KeyringRadiance;

float MeadowHash(float2 p)
{
    float3 q=frac(p.xyx*.1031);
    q+=dot(q,q.yzx+33.33);
    return frac((q.x+q.y)*q.z);
}

float MeadowNoise(float2 p)
{
    float2 i=floor(p), f=frac(p);
    f=f*f*(3-2*f);
    return lerp(lerp(MeadowHash(i),MeadowHash(i+float2(1,0)),f.x),
                lerp(MeadowHash(i+float2(0,1)),MeadowHash(i+1),f.x),f.y);
}

// Both scales stay anchored to the roots, independent of camera movement and wind.
float2 MeadowPattern(float2 x)
{
    float broad=MeadowNoise(float2(x.x*.13+x.y*.09,x.y*.13-x.x*.09)+17.3);
    return float2(broad,MeadowNoise(x*.54));
}

float MeadowGust(float2 x)
{
    float2 flow=(x-_Flow.zw)*_Waves.x;
    return _Waves.y*smoothstep(.22,.83,MeadowNoise(flow*float2(.65,.35))*.78+MeadowNoise(flow*1.4)*.22);
}

#ifndef MEADOW_NO_BLADE_PALETTE
half3 MeadowTint(float2 pattern, float2 blade, float tipWeight, float gust)
{
    float light=.83+.13*pattern.y+.10*blade.x+.08*gust*_Wind;
    float hue=saturate(.76*pattern.x+.24*pattern.y+.12*(blade.y-.5));
    half3 tip=lerp(lerp(_DryTip.rgb,_Tip.rgb,hue),lerp(_Tip.rgb,_DeepTip.rgb,hue),hue);
    half3 baseTint=_Root.rgb*lerp(half3(2.3,.88,.38),half3(.58,.72,.78),hue);
    half3 rootTint=lerp(_Root.rgb,baseTint,_Variation);
    return lerp(rootTint,lerp(_Tip.rgb,tip,_Variation),tipWeight)*light;
}
#endif

half3 MeadowLighting(float3 world, half bladeHeight)
{
    Light sun=GetMainLight(TransformWorldToShadowCoord(world));
    // IslandDayCycle sends the opposite of the solar direction, even before moonrise.
    half dusk=smoothstep(.58,.74,_IslandMoon.x)*(1-smoothstep(0,.68,-_IslandMoon.y));
    half3 sky=lerp(half3(.32,.38,.42),half3(.135,.12,.165),dusk);
    half3 fill=lerp(sky,half3(.018,.038,.093),_IslandNight);
    half exposure=lerp(1,lerp(.32,.64,bladeHeight),dusk*(1-_IslandNight));
    if (_KeyringRadiance.w > 0)
    {
        float3 d=world-_KeyringOrigin.xyz;
        float r2=max(dot(d,d),.01);
        float cone=smoothstep(.743,.961,dot(d,_KeyringDirection.xyz)*rsqrt(r2));
        float fade=saturate(1-r2*_KeyringOrigin.w);
        fill+=_KeyringRadiance.rgb*(.46*cone*fade*fade/(1+r2));
    }
    return fill+.72*exposure*sun.color*sun.shadowAttenuation;
}
#endif
