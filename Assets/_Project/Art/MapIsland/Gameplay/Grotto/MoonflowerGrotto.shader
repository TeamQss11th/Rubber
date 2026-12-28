Shader "Finduck/Moonflower Grotto"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Mineral masks (R rock, G grit, B sediment)", 2D) = "gray" {}
        [NoScaleOffset] _TrailLight("Baked crystal spill (R amber, G azure, B height)", 2D) = "black" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
        [Enum(Rock,0,Foliage,1,Spring,2,Waterfall,3)] _SurfaceKind("Surface",Float) = 0
        [HideInInspector] _Cull("Cull",Float) = 2
        [HideInInspector] _Cutoff("Cutoff",Float) = .5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_TrailLight);
            SAMPLER(sampler_TrailLight);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _SurfaceKind;
            CBUFFER_END

            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 color : COLOR;
                float2 trail : TEXCOORD2;
            };

            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, half4 color : COLOR, float2 edge : TEXCOORD3)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position);
                o.clipPos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.color = color;
                o.trail = edge;
                return o;
            }

            half Grain(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).g;
            }

            half3 MineralMasks(float3 p, half3 n)
            {
                half3 w = n*n;
                w *= w;
                w /= max(.001h, w.x+w.y+w.z);
                // Compress vertical layers on cliffs, keeping the gravel round on the path.
                float3 q = p * float3(.32,.53,.32);
                return w.x * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, q.zy).rgb
                     + w.y * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, q.xz).rgb
                     + w.z * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, q.xy).rgb;
            }

            float MineralHash(float3 p)
            {
                p = frac(p*.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x+p.y)*p.z);
            }

            float Weathering(float3 p)
            {
                float3 cell = floor(p);
                float3 f = frac(p);
                f = f*f*(3.-2.*f);
                float4 a = float4(MineralHash(cell), MineralHash(cell+float3(1,0,0)),
                                  MineralHash(cell+float3(0,1,0)), MineralHash(cell+float3(1,1,0)));
                cell.z += 1;
                float4 b = float4(MineralHash(cell), MineralHash(cell+float3(1,0,0)),
                                  MineralHash(cell+float3(0,1,0)), MineralHash(cell+float3(1,1,0)));
                float4 ab = lerp(a,b,f.z);
                float2 y = lerp(ab.xz,ab.yw,f.x);
                return lerp(y.x,y.y,f.y);
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 p = i.world;
                half3 n = normalize(i.normal) * IS_FRONT_VFACE(face,1,-1);
                half3 v = GetWorldSpaceNormalizeViewDir(p);
                half3 tint = i.color.rgb * _BaseColor.rgb;
                half glow = i.color.a;
                // Fade into the underground lighting past both entrance transitions.
                half depth = smoothstep(1.15,6.35,-p.y);
                half wet = 0;
                half contact = 1;
                half3 spores = 0;
                half3 irradiance = 0;
                #if defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2)
                    if (_EnableProbeVolumes)
                    {
                        // Sample continuously in rock space. Screen jitter and validity
                        // mask switches would otherwise make the lichen crawl along brick edges.
                        APVResources resources = FillAPVResources();
                        float3 uvw;
                        float3 query = GetAbsolutePositionWS(p) - _APVWorldOffset + .34*n;
                        if (TryToGetPoolUVW(resources, query, 0, 0, uvw))
                            EvaluateAdaptiveProbeVolume(SampleAPV(resources, uvw), n, irradiance);
                        irradiance = max(0, irradiance);
                    }
                #endif
                if (_SurfaceKind < .5)
                {
                    half3 masks = MineralMasks(p,n);
                    half grit = Grain(float2(p.x*.79+p.z*.52,p.z*.79-p.x*.52));
                    half sediment = smoothstep(.56h,.94h,n.y + (masks.b-.5h)*.41h)
                                  * (1-glow);
                    float3 rock = p * float3(.92,1.65,.88);
                    rock.y += .2*p.x - .16*p.z;
                    float stratum = Weathering(rock*.74);
                    float seam = abs(Weathering(rock*2.37+stratum*.67)-.52);
                    float chip = Weathering(rock*5.72+seam);
                    // Mineral vertex alpha identifies calcite pendants.
                    float flow = Weathering(p*float3(9,.72,9)+stratum);
                    float beds = p.y*1.47 + p.x*.19 - p.z*.13 + stratum*1.28 + chip*.16;
                    float joint = abs(frac(beds + .28*(masks.b-.5))-.5);
                    float fracture = (1-smoothstep(.008,.084+fwidth(beds),joint))
                                   * saturate(1-fwidth(beds)*2)*smoothstep(.22,.72,stratum)
                                   * (1-sediment);
                    // Pebbles collect in patches, leaving finer sediment in between.
                    float2 gravelUV = float2(.136*p.x+.085*p.z, .12*p.z-.078*p.x);
                    half gravel = Grain(gravelUV + .035*float2(chip,stratum));
                    half patch = smoothstep(.44h,.74h, .62h*stratum+.38h*masks.b);
                    half chips = lerp(masks.g,grit,.48h) + (gravel-.55h)*patch*.84h;
                    half mineral = lerp(masks.r, chips, sediment);
                    float height = lerp(stratum*.118 + seam*.064 + chip*.021
                                      + lerp(-.015*fracture,.026*flow,glow) + .046*masks.r,
                                        .021*stratum + .006*chip + .013*chips + .009*masks.b, sediment);
                    half3 stone = lerp(half3(.65,.73,.82),half3(1.14,1.09,.97),stratum)
                                  * (1-.35*fracture);
                    half3 earth = lerp(half3(.77,.78,.81),half3(1.04,.96,.85),
                                       smoothstep(.21h,.79h,masks.b*.42h+stratum*.58h));
                    tint *= lerp(lerp(stone,earth,sediment),half3(1.2,1.17,1.08)*(.61+.82*flow),glow);
                    tint *= clamp(1.0 + (mineral-.53)*lerp(1.46,.99,sediment)
                                 + (chip-.5)*.16 + (masks.b-.5)*.16, .28, 1.52);
                    // The damp band follows the elevation of the water, with a broken upper edge.
                    float bank = 1-smoothstep(12,16,distance(p.xz,float2(-42,18)));
                    wet = bank * (1-smoothstep(.015,.39,abs(p.y+12.04)+.17*(masks.b-.5)+.09*(chip-.5)));
                    tint *= lerp(1.0h,half3(.65,.76,.8),wet);
                    // Only the mint bounce from the baked colonies seeds lichen.
                    // Rock crevices break up the footprint independently of probe spacing.
                    half mint = irradiance.g - max(irradiance.r*1.16h,irradiance.b*1.08h);
                    half colony = smoothstep(.048h,.39h,mint) * depth * (1-glow);
                    half growth = .29h*stratum + .33h*chip + .23h*masks.b + .15h*masks.g;
                    half moss = smoothstep(.52h,.72h,growth + .055h*colony - .21h*seam)
                              * colony * smoothstep(-.52h,.23h,n.y)*(1-.8h*sediment);
                    tint = lerp(tint,half3(.047,.21,.105),moss);
                    half flecks = smoothstep(.63h,.85h,masks.g);
                    spores = moss * (.09h + flecks*.68h) * lerp(half3(.10,1,.63),half3(.68,1,.28),chip);
                    // The spill map blends broad and narrow falloffs from nearby crystals.
                    // The lower passages reach 26 m below sea level.
                    half3 trail = SAMPLE_TEXTURE2D(_TrailLight, sampler_TrailLight,
                                                   (p.xz+float2(52,48))/float2(96,128)).rgb;
                    float gap = abs(p.y + 32.0*trail.b);
                    // Preserve the cooler outer fringe without lifting the bright core.
                    half azureSpill = trail.g * (1.0h + .72h*(1.0h-trail.g));
                    half3 spill = half3(.158,.047,.006)*trail.r + half3(.004,.062,.145)*azureSpill;
                    spores += spill * exp2(-3.4*gap*gap) * saturate(n.y) * (.47h+.55h*chips);
                    float3 dx = ddx(p), dy = ddy(p);
                    float3 u = cross(dy,n), w = cross(n,dx);
                    float det = dot(dx,u);
                    float3 gradient = (ddx(height)*u + ddy(height)*w)*sign(det)/max(abs(det),1e-9);
                    gradient *= rsqrt(1.0 + dot(gradient,gradient));
                    n = normalize(n - gradient*lerp(.76,.55,sediment));
                    contact = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.clipPos)).indirectAmbientOcclusion;
                }
                half3 bounce = half3(.21,.26,.325) + half3(.25,.21,.14)*saturate(dot(n,half3(-.43,.79,.44))+.1);
                half3 light = lerp(bounce,half3(.016,.026,.047)+half3(.020,.032,.046)*saturate(n.y),depth);
                light += .56h * depth * irradiance / (1.0h + irradiance*1.35h);
                half3 sheen = 0;

                // Dynamic visitors can still illuminate the cave over the baked light.
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = p;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.clipPos);
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light l = GetAdditionalLight(lightIndex,p);
                        half lambert = saturate(dot(l.direction,n)*.71h+.29h);
                        half3 incident = l.color * min(.91h,l.distanceAttenuation);
                        light += incident*lambert;
                        if (_SurfaceKind < .5)
                        {
                            half nh = saturate(dot(n,SafeNormalize(l.direction+v)));
                            half nh2 = nh*nh;
                            half nh4 = nh2*nh2;
                            half nh8 = nh4*nh4;
                            sheen += incident*saturate(dot(l.direction,n))*nh8*nh8*nh8;
                        }
                    LIGHT_LOOP_END
                #endif

                // Roll off hotspots where the new ledges pass close to a lamp.
                half peak = max(light.r,max(light.g,light.b));
                half knee = lerp(1.22h,.69h,depth);
                light *= min(1., (knee + lerp(.34,.17,depth)*max(0.,peak-knee))/max(.01,peak));
                half3 rgb;
                if (_SurfaceKind < .5)
                {
                    rgb = tint * light;
                    rgb += sheen/(1+sheen)*(.085h*wet+.027h*glow);
                    rgb *= contact * lerp(.6h,1.0h,contact);
                    rgb += spores;
                }
                else if (_SurfaceKind < 1.5)
                {
                    rgb = tint*(min(light,1.5h)+.13h+glow*1.48h)*lerp(1,.63,depth);
                    // The Underleaf mesh also contains the two mineral trails.
                    // Isolate their vertex palettes so flower petals and caps stay soft.
                    half amber = (1-step(.012h,abs(glow-.42h))) * step(.85h,tint.r)
                               * (1-step(.64h,tint.g));
                    half azure = (1-step(.012h,abs(glow-.54h))) * step(tint.r,tint.b);
                    half facet = saturate(.54h*n.y + .46h*dot(n,v));
                    half3 mineral = half3(2.35,.51,.046)*amber + half3(.047,.79,1.96)*azure;
                    rgb = lerp(rgb, mineral*(.22h+.42h*facet) + .074h*facet*facet, amber+azure);
                }
                else
                {
                    float time = _Time.y;
                    float2 uv = _SurfaceKind < 2.5 ? p.xz : float2(p.x+p.z*.42,p.y+time*1.35);
                    half wave = Grain(uv*float2(.42,1.35)+time*.048);
                    half crosswave = Grain(uv*float2(-.61,1.18)+float2(time*.05,-time*.09));
                    half sparkle = smoothstep(.54,.93,wave+crosswave);
                    float2 waveUV = p.xz + .35*float2(sin(2.81*p.z+time),cos(1.46*p.x-time*.44));
                    half glint = sin(9*waveUV.x+6*waveUV.y+time)+sin(12*waveUV.y-time*.4);
                    half ripple = smoothstep(1.69,1.97,glint)*smoothstep(.25,.81,sin(3*p.x+time+p.z));
                    half rings = sin(9*distance(p.xz,float2(-47.9,23.55))-time*2+1.7*sin(p.x*.86+p.z));
                    ripple += .36*smoothstep(.84,1,rings)*saturate(1-distance(p.xz,float2(-47.9,23.55))*.15);
                    half fresnel = pow(1-saturate(dot(v,n)),3);
                    rgb = tint*(.72+.20*light+.23*wave)+half3(.13,.26,.225)*(sparkle+.41*fresnel+.43*ripple);
                    if (_SurfaceKind > 2.5)
                    {
                        float along = p.y+p.x*.48+time*3.9;
                        float across = p.z*9+p.x*.66+.31*sin(2*along+p.z*11);
                        float3 stream = float3(across,along*.93,p.x*1.8+along*.36);
                        half thread = .67*Weathering(stream+wave*.38)
                                    + .33*Weathering(stream*float3(2.73,2.17,1.3)+along*.52);
                        half spray = 1-smoothstep(0,.69,p.y+12.04-thread*.36);
                        rgb = tint*(.34+.58*thread+.18*light)
                            +half3(.61,.83,.85)*(.47*smoothstep(.47,.82,thread)+.65*spray);
                    }
                    else
                    {
                        float2 delta = (p.xz-float2(-47.64,23.55))*float2(1,.42);
                        half foam = 1-smoothstep(.38,1.2,length(delta)+.39*(wave-crosswave));
                        rgb *= lerp(.72,1.12,glow);
                        rgb += half3(.55,.76,.74)*foam*(.47+.34*wave+.16*rings);
                    }
                }
                half haze = smoothstep(9,69,distance(p,_WorldSpaceCameraPos.xyz));
                // A fitted strip overlaps the original sand, preserving its own lighting.
                half coverage = 1;
                if (i.trail.y > .5)
                {
                    float d = i.trail.x;
                    coverage = smoothstep(.04,.96,d+(Weathering(p*2)-.5)*1.65*d*(1-d));
                }
                if (_SurfaceKind > 1.5) rgb *= lerp(1,.63,depth);
                half3 mist = lerp(half3(.115,.217,.226),half3(.012,.032,.046),depth);
                return half4(lerp(rgb,mist,haze*.5),coverage);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Grotto diffuse bounce"
            Tags { "LightMode"="Meta" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex MetaVert
            #pragma fragment MetaFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _SurfaceKind;
            CBUFFER_END
            struct BakeData { float4 position : SV_POSITION; half3 albedo : COLOR; };
            BakeData MetaVert(float4 pos : POSITION, float2 uv1 : TEXCOORD1, float2 uv2 : TEXCOORD2, half4 color : COLOR)
            {
                BakeData o;
                o.position = UnityMetaVertexPosition(pos.xyz, uv1, uv2);
                o.albedo = color.rgb * _BaseColor.rgb;
                return o;
            }
            half4 MetaFrag(BakeData i) : SV_Target
            {
                MetaInput m = (MetaInput)0;
                m.Albedo = i.albedo;
                return MetaFragment(m);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
