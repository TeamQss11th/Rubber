Shader "Rubber/Adaptive Glow Duck"
{
    Properties
    {
        [MainTexture] _BaseMap("Body", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _Smoothness("Smoothness", Range(0,1)) = 0.43
        _Metallic("Metallic", Range(0,1)) = 0
        [HDR] _EmissionColor("Darkness glow", Color) = (1.1,1.5,0.85,1)
        [NoScaleOffset] _EmissionMap("Glow pattern", 2D) = "white" {}
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _ZWrite("Depth", Float) = 1
        [HideInInspector] _Cutoff("Cutoff", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "AdaptiveGlow"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment GlowFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #define _EMISSION 1
            #define _DUCK_SOFT_AO 1
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #include "ShaderGraph/VillaSunLighting.hlsl"

            half3 Incident(Light light, half3 normalWS)
            {
                // Wrap a little light around the body so its unlit side doesn't
                // switch to full glow in direct sunlight.
                half wrap = saturate(dot(normalWS, light.direction) * .55h + .65h);
                return light.color * (light.distanceAttenuation * light.shadowAttenuation * wrap);
            }

            half4 GlowFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                SurfaceData body;
                InitializeStandardLitSurfaceData(input.uv, body);
                InputData inputData;
                InitializeInputData(input, body.normalTS, inputData);
                InitializeBakedGIData(input, inputData);
                half4 mask = CalculateShadowMask(inputData);
                AmbientOcclusionFactor ao = VillaAmbientOcclusion(inputData, body);
                half3 received = max(0, inputData.bakedGI) * ao.indirectAmbientOcclusion;
                received += Incident(GetMainLight(inputData, mask, ao), inputData.normalWS);
                #if defined(_ADDITIONAL_LIGHTS)
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        received += Incident(GetAdditionalLight(lightIndex, inputData, mask, ao), inputData.normalWS);
                    LIGHT_LOOP_END
                #elif defined(_ADDITIONAL_LIGHTS_VERTEX)
                    received += inputData.vertexLighting;
                #endif
                half lightLevel = Luminance(received);
                body.emission *= 1.0h / (1.0h + 3.5h * lightLevel + 5.0h * lightLevel * lightLevel);
                half4 color = VillaFragmentPBR(inputData, body);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return color;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/MotionVectors"
    }
}
