Shader "Rubber/Shore Limestone"
{
    Properties
    {
        _Stone ("Slopes RG, mineral B, cavities A", 2D) = "gray" {}
        _BaseColor ("Sunlit limestone", Color) = (.76,.674,.565,1)
        _Scale ("Strata size (m)", Float) = 5.8
        _Sea ("Sea level", Float) = -.7
        _ShoreDistances("Shore distances", 2D) = "white" {}
        _Grain("Coast grain", 2D) = "gray" {}
        _ShoreGrass("Grass", 2D) = "white" {}
        _ShoreTint("Grass tint", Vector) = (1,1,1,1)
        _Sand("Sand", 2D) = "white" {}
        _Relief ("Relief", Range(0,2)) = 1
        [Enum(UnityEngine.Rendering.CullMode)]_Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_Cull]
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment Rock
            #pragma shader_feature_local_fragment _SHORE_BLEND
            #pragma multi_compile_instancing
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            TEXTURE2D(_Stone);
            #include "ShoreMix.hlsl"
            TEXTURE2D(_Sand); SAMPLER(sampler_Sand);
            SAMPLER(sampler_Stone);
            float _Scale, _Sea, _Relief;
            half4 _ShoreTint;

            half4 Strata(float2 uv, half detail)
            {
                half4 rock = SAMPLE_TEXTURE2D(_Stone,sampler_Stone,uv);
                float2 dx=ddx(uv)*4.73, dy=ddy(uv)*4.73;
                UNITY_BRANCH if (detail > 0)
                {
                    half4 grit = SAMPLE_TEXTURE2D_GRAD(_Stone,sampler_Stone,uv*4.73+.37,dx,dy);
                    rock.rg += (grit.rg-.5h)*detail*.48h;
                    rock.b += (grit.b-.5h)*detail*.43h;
                    rock.a *= lerp(1,grit.a,.33h*detail);
                }
                return rock;
            }

            half4 Rock(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                InputData d;
                InitializeInputData(i, half3(0,0,1), d);
                float3 p = GetAbsolutePositionWS(i.positionWS);
                half3 n = normalize(i.normalWS) * IS_FRONT_VFACE(face,1,-1);
                half3 w = n*n;
                w *= w;
                w /= max(.001h,w.x+w.y+w.z);
                half detail = 1-smoothstep(12,29,distance(i.positionWS,GetCameraPositionWS()));
                half macro = SAMPLE_TEXTURE2D(_Stone,sampler_Stone,p.xz*.033 + p.y*.012).b;
                float3 q = p/max(.2,_Scale);
                q.y = q.y*1.65 + .067*q.x - .11*q.z + .11*macro;
                half4 x = Strata(q.zy,detail);
                half4 y = Strata(q.xz,detail);
                half4 z = Strata(q.xy,detail);
                half2 stone = x.ba*w.x + y.ba*w.y + z.ba*w.z;
                half3 slope = half3(0,x.g-.5,x.r-.5)*w.x + half3(y.r-.5,0,y.g-.5)*w.y + half3(z.r-.5,z.g-.5,0)*w.z;
                d.normalWS = normalize(n - (slope - n*dot(n,slope))*_Relief*1.4);

                half wet = 1-smoothstep(.12,.95,p.y-_Sea + .6*(stone.x-.5) + .75*(macro-.5));
                half top = smoothstep(.25,.94,n.y);
                half mineral = saturate(.31 + (macro-.5)*.56 + (stone.x-.5)*.56 + top*.34);
                half3 rock = lerp(half3(.172,.173,.178),_BaseColor.rgb,mineral);
                rock *= lerp(.62,1,stone.y);
                // Mineral seams follow gently dipping beds, independent of the UV projection.
                float bed = p.y + .028*p.x - .019*p.z + .21*macro + .05*stone.x;
                half layer = sin(6.4*bed) + .55*sin(15.7*bed + macro);
                half wall = 1 - top;
                rock *= 1 + wall*(.058*layer - .15*smoothstep(.94,1.48,layer));
                rock += half3(.068,.055,.042)*top*stone.y;
                // A pale mineral band follows the splash line.
                rock += half3(.069,.066,.058) * (1-abs(wet*2-1)) * stone.y;
                rock *= lerp(half3(1,1,1),half3(.32,.43,.46),wet);
                SurfaceData s = (SurfaceData)0;
                s.albedo = rock;
                s.normalTS = half3(0,0,1);
                s.smoothness = .19 + .15*stone.x + wet*.38;
                s.occlusion = lerp(.5,1,stone.y);
                #if defined(_SHORE_BLEND)
                    half3 grass=SAMPLE_TEXTURE2D(_ShoreGrass,sampler_ShoreGrass,p.xz*.34).rgb*_ShoreTint.rgb;
                    half3 sand=SAMPLE_TEXTURE2D(_Sand,sampler_Sand,p.xz*.34).rgb;
                    half strength;
                    s.albedo=ShoreMix(p,grass,sand,rock,n.y,strength);
                    s.smoothness=lerp(.03,s.smoothness,strength);
                    s.occlusion=lerp(1,s.occlusion,strength);
                    d.normalWS=normalize(lerp(n,d.normalWS,strength));
                #endif
                InitializeBakedGIData(i,d);
                s.alpha = 1;
                half4 col = UniversalFragmentPBR(d,s);
                return half4(MixFog(col.rgb,d.fogCoord),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/Meta"
    }
}
