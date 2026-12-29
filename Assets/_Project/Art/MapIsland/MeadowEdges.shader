Shader "Finduck/Meadow Edges"
{
    Properties
    {
        _BaseMap("Grass", 2D) = "white" {}
        _BaseColor("Grass tint", Color) = (1,1,1,1)
        [Toggle(_GRASS_GROUND)] _GrassGround("Use grass across planted ground", Float) = 0
        _Sand("Sand", 2D) = "white" {}
        [Toggle(_WALK_EDGES)] _WalkEdges("Blend island paths", Float) = 0
        [NoScaleOffset] _WalkMask("Path, meadow, paving", 2D) = "black" {}
        _ShoreDistances("Shore distances", 2D) = "white" {}
        _Grain("Coast grain", 2D) = "gray" {}
        _RockTint("Rock tint", Color) = (1,1,1,1)
        _WalkTint("Walk tint", Color) = (1,1,1,1)
        _Smoothness("Smoothness", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _SHORE_BLEND
            #pragma shader_feature_local_fragment _WALK_EDGES
            #pragma shader_feature_local_fragment _GRASS_GROUND
            #pragma multi_compile_fog
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShoreMix.hlsl"
            TEXTURE2D(_WalkMask); SAMPLER(sampler_WalkMask);
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Sand); SAMPLER(sampler_Sand);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _RockTint, _WalkTint;
                half _Smoothness;
                float4 _Root, _Tip, _DeepTip, _DryTip;
                float4 _Flow, _Waves, _LodView;
                float _Variation, _Wind;
            CBUFFER_END
            #if defined(_GRASS_GROUND)
                #include "Assets/_Project/GrassTest/MeadowAppearance.hlsl"
            #endif
            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half3 weights : COLOR;
            };
            Varyings Vert(float3 position : POSITION, half3 normal : NORMAL, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings output;
                output.world=TransformObjectToWorld(position);
                output.clipPos=TransformWorldToHClip(output.world);
                output.normal=TransformObjectToWorldNormal(normal);
                output.uv=uv;
                output.weights=color.rgb;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half3 grass=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).rgb*_BaseColor.rgb;
                half3 sand=SAMPLE_TEXTURE2D(_Sand,sampler_Sand,input.uv).rgb;
                half3 w=input.weights;
                half3 edge=w.r*_RockTint.rgb+w.g*sand+w.b*sand*_WalkTint.rgb;
                InputData lighting=(InputData)0;
                lighting.positionWS=input.world;
                lighting.normalWS=normalize(input.normal);
                lighting.viewDirectionWS=GetWorldSpaceNormalizeViewDir(input.world);
                lighting.shadowCoord=TransformWorldToShadowCoord(input.world);
                lighting.bakedGI=SampleSH(lighting.normalWS);
                #if defined(_SHORE_BLEND) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
                    lighting.bakedGI=SampleProbeVolumePixel(lighting.bakedGI,GetAbsolutePositionWS(input.world),
                        lighting.normalWS,lighting.viewDirectionWS,input.clipPos.xy);
                #endif
                lighting.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(input.clipPos);
                lighting.shadowMask=half4(1,1,1,1);
                SurfaceData surface=(SurfaceData)0;
                surface.albedo=grass*saturate(1-w.r-w.g-w.b)+edge;
                // IslandLawn plants on the entire meadow submesh, including its margins.
                #if defined(_GRASS_GROUND)
                    surface.albedo=grass;
                #elif defined(_SHORE_BLEND)
                    half rockWeight;
                    half3 mixed=ShoreMix(input.world,grass,sand,half3(.47,.373,.27),lighting.normalWS.y,rockWeight);
                    surface.albedo=lerp(mixed,sand*_WalkTint.rgb,w.b);
                    #if defined(_WALK_EDGES)
                        // GameplayScene mask covers [-96,96] in world XZ at 8 samples/m.
                        half3 coverage=SAMPLE_TEXTURE2D(_WalkMask,sampler_WalkMask,input.world.xz/192+.5).rgb;
                        half grit=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,input.world.xz*.57).b-.5;
                        half trail=smoothstep(.06,.94,coverage.r+grit*.24);
                        half apron=smoothstep(.015,.55,coverage.b+grit*.08);
                        half3 dust=sand*_WalkTint.rgb;
                        half3 verge=lerp(mixed,dust*half3(.74,.65,.52),apron*.66);
                        surface.albedo=lerp(verge,dust,trail);
                    #endif
                #endif
                surface.occlusion=1;
                surface.alpha=1;
                surface.smoothness=_Smoothness;
                half4 color=UniversalFragmentPBR(lighting,surface);
                #if defined(_GRASS_GROUND)
                    // Only the planted submesh receives LOD distances from GrassMeadow.
                    float d=distance(GetCameraPositionWS(),input.world);
                    UNITY_BRANCH if (_LodView.y>0 && d>_LodView.x)
                    {
                        half cover=.86*smoothstep(_LodView.x,_LodView.y,d);
                        #if defined(_SHORE_BLEND)
                            // Keep the bare margins where IslandLawn thins out near sand and rock.
                            float2 shore=SAMPLE_TEXTURE2D_LOD(_ShoreDistances,sampler_ShoreDistances,input.world.xz/224+.5,0).gb*8;
                            cover*=smoothstep(.1,1.94,shore.x)*smoothstep(.68,3.55,shore.y);
                        #endif
                        float2 x=input.world.xz;
                        // Use a representative mid-blade colour, averaging per-blade randomness.
                        half3 canopy=MeadowTint(MeadowPattern(x),float2(.5,.5),.42,MeadowGust(x));
                        canopy*=MeadowLighting(input.world,.58);
                        color.rgb=lerp(color.rgb,canopy,cover);
                    }
                #endif
                color.rgb=MixFog(color.rgb,ComputeFogFactor(TransformWorldToHClip(input.world).z));
                return color;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
