Shader "LastOrder/Character"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 2)) = 1
        _Detail ("Detail", Range(0, 3)) = 1
        _Scatter ("Scatter", Range(0, 2)) = 1
        _ScatterColor ("Scatter Color", Color) = (0.9, 0.38, 0.28, 1)
        _Emission ("Emission", Color) = (0, 0, 0, 0)
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        half _Smoothness;
        half _Detail;
        half _Scatter;
        half4 _ScatterColor;
        half4 _Emission;
    CBUFFER_END
    ENDHLSL

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float4 bind : TEXCOORD0;
                float2 info : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float3 bind : TEXCOORD3;
                float2 info : TEXCOORD4;
                half fog : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x),
                                 lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x),
                                 lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.color = input.color;
                o.bind = input.bind.xyz;
                o.info = input.info;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float Fade(float3 bind, float freq)
            {
                float w = length(fwidth(bind)) * freq;
                return saturate(1.5 - w);
            }

            half3 Scatter(Light light, half3 n, half3 albedo, half amount)
            {
                half ndl = dot(n, light.direction);
                half wrap = saturate((ndl + 0.5) / 1.5);
                half extra = max(wrap * wrap - saturate(ndl), 0);
                half shadow = lerp(light.shadowAttenuation, 1.0, 0.35);
                return albedo * _ScatterColor.rgb * extra * light.color * light.distanceAttenuation * shadow * amount;
            }

            void frag(Varyings input, out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 b = input.bind;
                float type = input.info.y;
                float skin = saturate(1.0 - abs(type - 0.0));
                float cloth = saturate(1.0 - abs(type - 1.0));
                float hair = saturate(1.0 - abs(type - 2.0));
                float knit = saturate(1.0 - abs(type - 4.0));

                float h = 0;
                float pores = Noise(b * 1300.0);
                pores = pores * pores * pores;
                float creases = Noise(b * float3(260.0, 900.0, 260.0));
                h += skin * (-pores * 0.00045 * Fade(b, 2600.0) + creases * 0.00018 * Fade(b, 1800.0) + Noise(b * 240.0) * 0.00028 * Fade(b, 480.0) + Noise(b * 60.0) * 0.0005 * Fade(b, 120.0));
                float weave = sin(b.y * 2300.0 + Noise(b * 60.0) * 3.0) * sin((b.x + b.z) * 2300.0);
                h += cloth * (weave * 0.5 + 0.5) * 0.00018 * Fade(b, 2300.0);
                h += cloth * Noise(b * 140.0) * 0.0008 * Fade(b, 140.0);
                h += knit * (sin(b.y * 900.0) * 0.5 + 0.5) * 0.0006 * Fade(b, 900.0);
                float strands = Noise(b * float3(650.0, 45.0, 650.0));
                h += hair * strands * 0.0006 * Fade(b, 1300.0);
                h *= _Detail;

                float3 n = normalize(input.normalWS);
                float3 dpdx = ddx(input.positionWS);
                float3 dpdy = ddy(input.positionWS);
                float dhdx = ddx(h);
                float dhdy = ddy(h);
                float3 r1 = cross(dpdy, n);
                float3 r2 = cross(n, dpdx);
                float det = dot(dpdx, r1);
                float3 grad = sign(det) * (dhdx * r1 + dhdy * r2);
                float3 bumped = abs(det) * n - grad;
                if (dot(bumped, bumped) > 1e-20) n = normalize(bumped);

                half3 albedo = input.color.rgb * _BaseColor.rgb;
                albedo *= lerp(1.0, 0.82 + strands * 0.36, hair);
                albedo *= lerp(1.0, 0.92 + Noise(b * 45.0) * 0.12 + Noise(b * 400.0) * 0.06 - pores * 0.05, skin);

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.alpha = 1;
                s.metallic = 0;
                s.specular = 0;
                half skinGloss = lerp(1.0, 0.65 + Noise(b * 90.0) * 0.5 - pores * 0.3, skin);
                s.smoothness = saturate(input.color.a * _Smoothness * lerp(1.0, 0.7 + strands * 0.5, hair) * skinGloss);
                s.occlusion = input.info.x;
                s.emission = _Emission.rgb;
                s.normalTS = half3(0, 0, 1);

                InputData d = (InputData)0;
                d.positionWS = input.positionWS;
                d.positionCS = input.positionCS;
                d.normalWS = n;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                d.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #else
                d.shadowCoord = float4(0, 0, 0, 0);
                #endif
                d.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fog);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                d.bakedGI = SampleSH(n);
                d.shadowMask = half4(1, 1, 1, 1);

                half4 color = UniversalFragmentPBR(d, s);

                half amount = skin * _Scatter;
                if (amount > 0.001)
                {
                    AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(d, s);
                    half3 extra = Scatter(GetMainLight(d.shadowCoord, d.positionWS, d.shadowMask), n, albedo, amount);
                    #if defined(_ADDITIONAL_LIGHTS)
                    uint pixelLightCount = GetAdditionalLightsCount();
                    InputData inputData = d;
                    #if USE_CLUSTER_LIGHT_LOOP
                    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                    {
                        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                        extra += Scatter(GetAdditionalLight(lightIndex, d, d.shadowMask, ao), n, albedo, amount);
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        extra += Scatter(GetAdditionalLight(lightIndex, d, d.shadowMask, ao), n, albedo, amount);
                    LIGHT_LOOP_END
                    #endif
                    color.rgb += extra;
                }

                half rim = pow(1.0 - saturate(dot(n, d.viewDirectionWS)), 4.0);
                color.rgb += (cloth + knit) * rim * d.bakedGI * albedo * 0.6;
                color.rgb = MixFog(color.rgb, d.fogCoord);
                outColor = half4(color.rgb, 1);
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                return ApplyShadowClamping(positionCS);
            }

            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            void frag(Varyings input, out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                float3 n = normalize(input.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = PackNormalOctQuadEncode(n);
                float2 remapped = saturate(oct * 0.5 + 0.5);
                outNormalWS = half4(PackFloat2To888(remapped), 0.0);
            #else
                outNormalWS = half4(n, 0.0);
            #endif
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }
    }
}
