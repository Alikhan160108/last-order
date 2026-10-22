// Картинка камер наблюдения на планшете: серо-зелёная, с зерном, строками развёртки,
// дрожанием строк и бегущей полосой. Используется материалом на RawImage планшета.
Shader "LastOrder/UI/CCTV"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _FeedTint ("Feed Tint", Color) = (0.62, 0.8, 0.6, 1)
        _Noise ("Noise", Range(0, 1)) = 0.07
        _Scanlines ("Scanlines", Range(0, 1)) = 0.25
        _ScanlineCount ("Scanline Count", Float) = 240
        _Vignette ("Vignette", Range(0, 2)) = 0.9
        _Brightness ("Brightness", Range(0, 4)) = 2.2
        _Gamma ("Night Vision Gamma", Range(0.2, 1)) = 0.5
        _Resolution ("Pixel Grid", Vector) = (320, 240, 0, 0)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _FeedTint;
            float _Noise, _Scanlines, _ScanlineCount, _Vignette, _Brightness, _Gamma;
            float4 _Resolution;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            float hash (float2 p)
            {
                return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // Крупные пиксели 320×240 при любом размере экрана.
                float2 uv = (floor(i.uv * _Resolution.xy) + 0.5) / _Resolution.xy;

                // Дрожание отдельных строк, как у старой аналоговой камеры.
                float jitter = (hash(float2(floor(uv.y * 60.0), floor(_Time.y * 12.0))) - 0.5) * 0.004;
                fixed3 c = tex2D(_MainTex, uv + float2(jitter, 0)).rgb;

                // Ч/б + «ночное видение»: гамма поднимает тёмные участки сильнее светлых.
                float g = pow(saturate(dot(c, float3(0.299, 0.587, 0.114)) * _Brightness), _Gamma);

                // Зерно.
                float n = hash(floor(uv * _Resolution.xy) + frac(_Time.y) * float2(91.7, 13.3));
                g = lerp(g, n, _Noise);

                // Строки развёртки и виньетка.
                g *= 1.0 - _Scanlines * (0.5 + 0.5 * sin(i.uv.y * _ScanlineCount * 3.14159)); // по исходным uv, иначе полосы пропадут
                float2 d = uv - 0.5;
                g *= saturate(1.0 - dot(d, d) * _Vignette * 2.0);

                // Медленно бегущая светлая полоса.
                float band = frac(uv.y - _Time.y * 0.15);
                g += smoothstep(0.0, 0.02, band) * smoothstep(0.06, 0.02, band) * 0.08;

                return fixed4(g * _FeedTint.rgb, 1.0) * i.color;
            }
            ENDCG
        }
    }
}
