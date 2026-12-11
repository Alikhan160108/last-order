Shader "LastOrder/RetroPost"
{
    Properties
    {
        _ColorLevels ("Color Levels", Float) = 28
        _DitherStrength ("Dither Strength", Range(0, 2)) = 1
        _Strength ("Strength", Range(0, 1)) = 1
        _Scanlines ("Scanlines", Range(0, 1)) = 0.06
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Blend Off Cull Off

        Pass
        {
            Name "RetroPost"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _ColorLevels;
            float _DitherStrength;
            float _Strength;
            float _Scanlines;
            float _RetroStrength;

            static const float Bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, input.texcoord);

                uint2 pixel = uint2(input.positionCS.xy);
                uint2 cell = pixel % 4;
                float threshold = Bayer[cell.y * 4 + cell.x] / 16.0 - 0.5;

                float levels = max(_ColorLevels, 2.0) - 1.0;
                float3 gammaColor = LinearToSRGB(saturate(color.rgb));
                float3 quantized = floor(gammaColor * levels + 0.5 + threshold * _DitherStrength) / levels;
                quantized *= 1.0 - _Scanlines * (pixel.y % 2);
                float3 result = SRGBToLinear(saturate(quantized));

                color.rgb = lerp(color.rgb, result, _Strength * _RetroStrength);
                return color;
            }
            ENDHLSL
        }
    }
}
