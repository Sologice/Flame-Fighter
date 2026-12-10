Shader "FlameFighter/UI/HeatWaveShimmer"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Heat Wave Distortion)]
        _WaveStrengthX ("Horizontal Wave Strength", Range(0, 0.05)) = 0.012
        _WaveStrengthY ("Vertical Wave Strength", Range(0, 0.05)) = 0.005
        _WaveFrequency ("Wave Frequency", Range(1, 40)) = 14.0
        _WaveSpeed ("Rise Speed", Range(0, 10)) = 2.6
        _Turbulence ("Heat Turbulence", Range(0, 2)) = 0.85

        [Header(Thermal Shimmer Glow)]
        _HeatGlowColor ("Heat Glow Color", Color) = (1, 0.48, 0.12, 1)
        _HeatGlowStrength ("Heat Glow Strength", Range(0, 0.6)) = 0.14

        [HideInInspector] _HeatTime ("Heat Time", Float) = 0
        [HideInInspector] _UseExternalTime ("Use External Time", Float) = 0

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255

        _ColorMask ("Color Mask", Float) = 15

        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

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
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;

            float _WaveStrengthX;
            float _WaveStrengthY;
            float _WaveFrequency;
            float _WaveSpeed;
            float _Turbulence;
            fixed4 _HeatGlowColor;
            float _HeatGlowStrength;
            float _HeatTime;
            float _UseExternalTime;

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);

                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float t = lerp(_Time.y, _HeatTime, step(0.5, _UseExternalTime));
                float2 uv = IN.texcoord;

                // Rising thermal current coordinates (waves travel upward along Y)
                float2 flowUV = float2(uv.x * _WaveFrequency * 0.5, uv.y * _WaveFrequency - t * _WaveSpeed);
                float n1 = valueNoise(flowUV) * 2.0 - 1.0;
                float n2 = valueNoise(flowUV * 2.1 + float2(3.7, -t * _WaveSpeed * 0.6)) * 2.0 - 1.0;

                float wavePrimary = sin(uv.y * _WaveFrequency - t * _WaveSpeed * 1.4 + uv.x * 5.0);
                float waveSecondary = cos(uv.y * (_WaveFrequency * 1.7) - t * (_WaveSpeed * 2.1) - uv.x * 8.0);

                float distortX = lerp(wavePrimary, n1 * 0.7 + n2 * 0.3, saturate(_Turbulence * 0.6)) * _WaveStrengthX;
                float distortY = (waveSecondary * 0.5 + n2 * 0.5) * _WaveStrengthY;

                // Smoothly attenuate distortion near UV boundaries to prevent clamp-edge artifacts
                float edgeMask = smoothstep(0.0, 0.04, uv.x) * smoothstep(1.0, 0.96, uv.x)
                               * smoothstep(0.0, 0.04, uv.y) * smoothstep(1.0, 0.96, uv.y);

                float2 distortedUV = saturate(uv + float2(distortX, distortY) * edgeMask);

                half4 texSample = tex2D(_MainTex, distortedUV) + _TextureSampleAdd;
                half4 color = texSample * IN.color;

                // Subtle rising thermal shimmer glow
                float heatBand = saturate(0.5 + 0.5 * sin(uv.y * (_WaveFrequency * 0.6) - t * (_WaveSpeed * 1.2) + n1 * 2.5));
                float glowAmount = heatBand * _HeatGlowStrength * color.a;
                color.rgb += _HeatGlowColor.rgb * glowAmount;

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip (color.a - 0.001);
                #endif

                return color;
            }
            ENDCG
        }
    }
}
