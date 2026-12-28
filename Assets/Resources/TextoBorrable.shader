// Texto de TextMeshPro (solo el relleno, sin contorno ni sombra) que se atenúa según _EraseTex, como UI/KanaBorrable.
// El material lo crea KanaEraseMask a partir del de la fuente.
Shader "UI/TextoBorrable"
{
    Properties
    {
        [HDR]_FaceColor ("Face Color", Color) = (1,1,1,1)
        _FaceDilate ("Face Dilate", Range(-1,1)) = 0
        _OutlineWidth ("Outline Thickness", Range(0,1)) = 0      // no se dibujan, pero TextMeshPro los lee
        _OutlineSoftness ("Outline Softness", Range(0,1)) = 0
        _WeightNormal ("Weight Normal", float) = 0
        _WeightBold ("Weight Bold", float) = .5
        _ScaleRatioA ("Scale RatioA", float) = 1
        _ScaleRatioB ("Scale RatioB", float) = 1
        _ScaleRatioC ("Scale RatioC", float) = 1
        _MainTex ("Font Atlas", 2D) = "white" {}
        _TextureWidth ("Texture Width", float) = 512
        _TextureHeight ("Texture Height", float) = 512
        _GradientScale ("Gradient Scale", float) = 5
        _ScaleX ("Scale X", float) = 1
        _ScaleY ("Scale Y", float) = 1
        _PerspectiveFilter ("Perspective Correction", Range(0, 1)) = 0.875
        _Sharpness ("Sharpness", Range(-1,1)) = 0
        _EraseTex ("Borrado", 2D) = "white" {}

        _ClipRect ("Clip Rect", vector) = (-32767, -32767, 32767, 32767)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _CullMode ("Cull Mode", Float) = 0
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull [_CullMode]
        ZWrite Off
        Lighting Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 uv1 : TEXCOORD1;   // y: escala del carácter (negativa en negrita)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 eraseUV : TEXCOORD1;
                float2 param : TEXCOORD2;   // escala y corte del borde
                float2 canvasPos : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex, _EraseTex;
            fixed4 _FaceColor;
            float4 _ClipRect;
            float _FaceDilate, _WeightNormal, _WeightBold, _ScaleRatioA, _GradientScale, _ScaleX, _ScaleY, _PerspectiveFilter, _Sharpness;
            float4x4 _WorldToErase;   // del mundo a las UV de _EraseTex

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);

                // Mismo cálculo del borde que TextMeshPro/Mobile/Distance Field
                float2 pixelSize = o.vertex.w;
                pixelSize /= float2(_ScaleX, _ScaleY) * abs(mul((float2x2)UNITY_MATRIX_P, _ScreenParams.xy));
                float scale = rsqrt(dot(pixelSize, pixelSize));
                scale *= abs(v.uv1.y) * _GradientScale * (_Sharpness + 1);
                if (UNITY_MATRIX_P[3][3] == 0)
                    scale = lerp(abs(scale) * (1 - _PerspectiveFilter), scale, abs(dot(UnityObjectToWorldNormal(v.normal), normalize(WorldSpaceViewDir(v.vertex)))));
                float weight = lerp(_WeightNormal, _WeightBold, step(v.uv1.y, 0)) / 4.0;
                weight = (weight + _FaceDilate) * _ScaleRatioA * 0.5;

                o.param = float2(scale, (0.5 - weight) * scale - 0.5);
                o.color = v.color * _FaceColor;
                o.uv = v.uv;
                o.eraseUV = mul(_WorldToErase, mul(unity_ObjectToWorld, v.vertex)).xy;
                o.canvasPos = v.vertex.xy;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = i.color;
                c.a *= saturate(tex2D(_MainTex, i.uv).a * i.param.x - i.param.y);
                c.a *= tex2D(_EraseTex, i.eraseUV).a;
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.canvasPos, _ClipRect);
                #endif
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}
