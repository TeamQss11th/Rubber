Shader "Rubber/Apricot Lit"
{
    Properties
    {
        [KeywordEnum(Standard,Marble,Plaster,Canvas,Ceramic,Steel,Leaf,Parasol,Vase)] _Finish("Surface", Float) = 0
        _DetailAlbedoMap("Finish (RG slope, B value, A polish)", 2D) = "gray" {}
        _DetailAlbedoMapScale("Grain contrast", Range(0,2)) = 0
        _DetailNormalMapScale("Grain relief", Range(0,1)) = 0
        _ClearCoatMask("Glaze", Range(0,1)) = 0
        _ClearCoatSmoothness("Glaze smoothness", Range(0,1)) = 0.8
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [HideInInspector] _Normals("Normals", Float) = 0
        [Normal][NoScaleOffset] _BumpMap("Normal", 2D) = "bump" {}
        _BumpScale("Normal strength", Range(0,2)) = 1
        _Smoothness("Smoothness", Range(0,1)) = 0.35
        _Metallic("Metallic", Range(0,1)) = 0
        [Toggle(_METALLICSPECGLOSSMAP)] _MetalMap("Use metallic map", Float) = 0
        [NoScaleOffset] _MetallicGlossMap("Metallic (R) Smoothness (A)", 2D) = "white" {}
        [Toggle(_OCCLUSIONMAP)] _AO("Use occlusion map", Float) = 0
        [NoScaleOffset] _OcclusionMap("Occlusion (G)", 2D) = "white" {}
        _OcclusionStrength("Occlusion", Range(0,1)) = 1
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Cutout", Float) = 0
        _Cutoff("Cutoff", Range(0,1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        [HideInInspector] _Surface("Opaque", Float) = 0
        [HideInInspector] _ZWrite("Depth write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "Apricot"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment ApricotFragment
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _ _FINISH_STANDARD _FINISH_MARBLE _FINISH_PLASTER _FINISH_CANVAS _FINISH_CERAMIC _FINISH_STEEL _FINISH_LEAF _FINISH_PARASOL _FINISH_VASE
            // Keep the tangent frame for the finish even without a base normal.
            #define _NORMALMAP 1
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma shader_feature_local_fragment _OCCLUSIONMAP
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #include "IslandHighlights.hlsl"
            float _IslandNight;

            // Use the same UVs across separate floor and wall meshes.
            float2 SurfaceUV(Varyings i)
            {
                #if defined(_FINISH_MARBLE) || defined(_FINISH_PLASTER)
                    half3 axis = abs(i.normalWS);
                    if (axis.y > max(axis.x,axis.z)) return i.positionWS.xz;
                    return (axis.x > axis.z) ? i.positionWS.zy : i.positionWS.xy;
                #elif defined(_FINISH_PARASOL)
                    return TransformWorldToObject(i.positionWS).xz / 3.1 + 0.5;
                #elif defined(_FINISH_STEEL)
                    float3 p = TransformWorldToObject(i.positionWS);
                    return float2(p.x + p.y, p.z);
                #elif defined(_FINISH_VASE)
                    float3 p = TransformWorldToObject(i.positionWS);
                    return float2((p.x + p.z) * .5 + .5, saturate(p.y * .96));
                #else
                    return i.uv;
                #endif
            }

            half4 ApricotFragment(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 surfaceUV = SurfaceUV(i);
                float2 uv = TRANSFORM_TEX(surfaceUV, _DetailAlbedoMap);
                SurfaceData s;
                #if defined(_FINISH_MARBLE)
                    InitializeStandardLitSurfaceData(uv, s);
                    // Soften contrasting veins on risers without rotating the tile joints.
                    half wall = 1.0h - smoothstep(.25h,.8h,abs(i.normalWS.y));
                    half3 stone = SAMPLE_TEXTURE2D_LOD(_BaseMap,sampler_BaseMap,uv,7).rgb * _BaseColor.rgb;
                    s.albedo = lerp(s.albedo,stone,.64h*wall);
                #elif defined(_FINISH_PARASOL) || defined(_FINISH_VASE)
                    InitializeStandardLitSurfaceData(surfaceUV, s);
                    #if defined(_FINISH_VASE)
                        // The model shares a single mesh with its stone plinth.
                        if (i.uv.x > .70h)
                        {
                            s.albedo = half3(.68,.61,.51);
                            s.smoothness = .36h;
                        }
                    #endif
                #else
                    InitializeStandardLitSurfaceData(i.uv, s);
                #endif
                half4 grain = SAMPLE_TEXTURE2D(_DetailAlbedoMap, sampler_DetailAlbedoMap, uv);
                s.albedo *= 1.0h + (grain.b - 0.5h) * _DetailAlbedoMapScale;
                s.smoothness = clamp(s.smoothness + (grain.a - 0.5h) * 0.45h, 0.06h, 0.94h);
                // Restore a satin floor for atlas materials whose gloss alpha is near black.
                #if defined(_METALLICSPECGLOSSMAP)
                    s.smoothness = max(s.smoothness, _Smoothness * 0.57h);
                #endif
                half2 slope = (grain.rg * 2 - 1) * _DetailNormalMapScale;
                #if defined(_FINISH_MARBLE)
                    slope *= 1.0h-.68h*wall;
                    s.smoothness = lerp(s.smoothness,min(s.smoothness,.56h),wall);
                #endif
                #if !defined(_FINISH_MARBLE) && !defined(_FINISH_PLASTER)
                    s.normalTS = normalize(s.normalTS + half3(slope,0));
                #endif
                InputData d;
                InitializeInputData(i, s.normalTS, d);
                half3 n = d.normalWS;
                #if defined(_FINISH_MARBLE) || defined(_FINISH_PLASTER)
                    half3 axis = abs(i.normalWS);
                    half3 delta = axis.y > max(axis.x,axis.z) ? half3(slope.x,0,slope.y)
                        : (axis.x > axis.z ? half3(0,slope.y,slope.x) : half3(slope,0));
                    n = normalize(n + delta);
                #endif
                #if defined(_FINISH_PARASOL)
                    // Curved tension between the eight stitched ribs.
                    float2 radial = surfaceUV - .5;
                    half2 dir = normalize(radial + 1e-5);
                    half2 twice = half2(dir.x*dir.x - dir.y*dir.y, 2*dir.x*dir.y);
                    half2 four = half2(twice.x*twice.x - twice.y*twice.y, 2*twice.x*twice.y);
                    half2 fold = dir * .32h + half2(-dir.y,dir.x) * (four.x*four.y*.20h);
                    half3 fabricNormal = TransformObjectToWorldNormal(half3(fold.x,1,fold.y));
                    n = normalize(lerp(n, fabricNormal, .65h * saturate(n.y)));
                #endif
                n *= IS_FRONT_VFACE(face, 1.0h, -1.0h);
                half3 v = d.viewDirectionWS;
                Light sun = GetMainLight(d.shadowCoord);
                AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(d, s);
                half nl = dot(n, sun.direction);
                half nv = saturate(dot(n,v));
                half visible = sun.shadowAttenuation * sun.distanceAttenuation;
                #if defined(_FINISH_MARBLE)
                    // At grazing angles a shadow texel spans a long strip of stone.
                    // Keep the wrapped diffuse shoulder independent of that unstable sample.
                    half incidence = dot(normalize(i.normalWS), sun.direction);
                    half shadowWeight = smoothstep(.065h, .26h, incidence);
                    half shoulder = .48h * sun.distanceAttenuation;
                    visible = lerp(shoulder, visible, shadowWeight);
                #endif
                half3 key = sun.color * visible * ao.directAmbientOcclusion;

                // Broad diffuse shoulder, plus warm bounce on surfaces facing the deck.
                half wrap = saturate((nl + 0.31h) / 1.31h);
                half3 fill = lerp(unity_AmbientEquator.rgb, unity_AmbientSky.rgb, saturate(n.y));
                fill = lerp(fill, unity_AmbientGround.rgb, saturate(-n.y));
                fill += unity_AmbientGround.rgb * (1 - abs(n.y)) * (0.18h + 0.5h * (1 - visible * wrap));

                #if defined(_FINISH_LEAF)
                    // The plant atlas also contains bark and soil. Limit transmission to leaves.
                    // Bark islands sit to the right and above the two frond islands.
                    half leaf = ((i.uv.x < .57h && i.uv.y < .51h) ||
                                (i.uv.x > .264h && i.uv.x < .57h && i.uv.y > .647h)) ? 1.0h : 0.0h;
                    leaf *= smoothstep(-.016h,.015h,s.albedo.g - s.albedo.r * .95h);
                    s.smoothness = lerp(.17h,.40h,leaf);
                    s.albedo = lerp(s.albedo, sqrt(s.albedo) * half3(.51,.93,.23), leaf);
                    fill += leaf * half3(.13,.20,.055);
                    wrap += leaf * saturate(-nl) * .56h;
                #endif
                #if defined(_FINISH_STEEL)
                    s.smoothness = lerp(s.smoothness, min(s.smoothness,.70h), _IslandNight);
                #endif
                s.smoothness = IslandFilteredSmoothness(s.smoothness, n);
                BRDFData brdf;
                InitializeBRDFData(s, brdf);
                half3 direct = brdf.diffuse * key * wrap * lerp(half3(1,.76,.61), 1.0h, smoothstep(-.2h,.52h,nl));
                #if defined(LIGHTMAP_ON)
                    half3 baked = SAMPLE_GI(i.staticLightmapUV, i.vertexSH, n);
                    // The active atlas already matches the time of day.
                    fill = lerp(fill, baked, 0.78h);
                #elif defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2)
                    // Preserve the stylized ambient tint while sampling local bounced light.
                    if (_EnableProbeVolumes)
                    {
                        d.normalWS = n;
                        InitializeBakedGIData(i, d);
                        fill = lerp(fill, d.bakedGI, 0.78h);
                    }
                #endif
                half3 indirect = brdf.diffuse * fill;
                half3 ray = reflect(-v, n);
                #if defined(_FINISH_MARBLE)
                    half fresnel = Pow4(1 - nv);
                #else
                    half fresnel = IslandSkyFresnel(brdf, nv, ray.y);
                #endif
                #if defined(_FINISH_CANVAS) || defined(_FINISH_PARASOL)
                    // Soft backlight through the canopy, grazing sheen along the folds.
                    direct += s.albedo * key * saturate(-nl) * .33h;
                    indirect += s.albedo * (.14h + .26h * fresnel);
                #endif
                half3 radiance = GlossyEnvironmentReflection(ray, d.positionWS, brdf.perceptualRoughness,
                                                            1.0h, d.normalizedScreenSpaceUV);
                #if defined(_FINISH_LEAF)
                    radiance *= .38h;
                #elif defined(_FINISH_PLASTER) || defined(_FINISH_PARASOL)
                    radiance *= .53h;
                #elif defined(_FINISH_STEEL)
                    // Broaden the highlight along the brushing direction.
                    // Cool sky and warm paving on either side of the reflected horizon.
                    half elevation = ray.y;
                    half horizon = exp2(-64 * (elevation - .06h) * (elevation - .06h));
                    half3 skyLine = lerp(half3(.23,.17,.14), half3(.42,.65,.91), smoothstep(-.1h,.55h,elevation));
                    radiance = radiance * (.51h + .50h * abs(elevation)) + .35h * skyLine;
                    radiance += horizon * half3(.31,.27,.22);
                    // Attenuate the painted daytime sky, leaving real lamps and moon highlights.
                    radiance *= lerp(half3(1,1,1),half3(.019,.032,.058),_IslandNight);
                    half3 tangent = SafeNormalize(i.tangentWS.xyz);
                    half3 strip = SafeNormalize(v + sun.direction);
                    half streak = dot(tangent, strip);
                    direct += brdf.specular * key * pow(saturate(dot(strip,n)),12)
                              * exp2(-75.0h * streak * streak) * .75h;
                #endif
                #if defined(_FINISH_MARBLE)
                    // Preserve the reflected silhouette at low viewing angles.
                    radiance *= lerp(.78h,1.1h,fresnel);
                #elif defined(_FINISH_CERAMIC) || defined(_FINISH_VASE)
                    radiance *= .81h;
                #endif
                half3 specTint = EnvironmentBRDFSpecular(brdf, fresnel);
                half spec = DirectBRDFSpecular(brdf, n, sun.direction, v);
                // A separate dielectric lobe keeps clear glaze visible over dark clay.
                half nh = saturate(dot(n, SafeNormalize(v + sun.direction)));
                half exponent = exp2(3 + 6 * _ClearCoatSmoothness);
                half coat = _ClearCoatMask * (.044h + .13h * fresnel);
                #if defined(_FINISH_MARBLE)
                    coat *= 1.0h-.72h*wall;
                #endif
                half highlight = pow(nh, exponent) * (exponent + 2) * .125h;
                half3 specularKey = key;
                #if defined(_FINISH_MARBLE)
                    specularKey = sun.color * sun.distanceAttenuation * sun.shadowAttenuation
                                * ao.directAmbientOcclusion * shadowWeight;
                #endif
                direct += specularKey * saturate(nl) * (brdf.specular * spec + coat * highlight);
                #if !defined(_FINISH_MARBLE) && !defined(_FINISH_LEAF)
                    direct += specularKey * IslandSunSheen(brdf, n, v, sun.direction);
                #endif
                indirect += radiance * (specTint + coat);
                #if defined(_ADDITIONAL_LIGHTS)
                    // URP's clustered light loop reads the screen UV and world position from inputData.
                    InputData inputData = d;
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light localLight = GetAdditionalLight(lightIndex, d.positionWS, half4(1,1,1,1));
                        direct += LightingPhysicallyBased(brdf, localLight, n, v) * ao.directAmbientOcclusion;
                    LIGHT_LOOP_END
                #endif
                half3 rgb = direct + indirect * ao.indirectAmbientOcclusion;
                return half4(MixFog(rgb, d.fogCoord), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/Meta"
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
