// Pasada final del estilo ukiyo-e: línea de tinta y fibra de papel. La usa UkiyoCamara.
// La inversa de la profundidad es lineal en pantalla sobre cualquier plano, así que su segunda derivada
// solo se nota en las aristas y en los bordes de los objetos: ahí va la línea.
Shader "Hidden/Ukiyo/Contorno"
{
    Properties
    {
        _MainTex ("", 2D) = "white" {}
        _Papel ("", 2D) = "white" {}
        _Tinta ("", Color) = (0,0,0,1)
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex, _Papel;
            float4 _MainTex_TexelSize, _Papel_TexelSize;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            fixed4 _Tinta;
            float _Grosor, _Sensibilidad, _FuerzaPapel;
            float _TanFov;   // tangente de medio campo de visión: en un efecto de pantalla la matriz no es la de la cámara

            float Inverse(float2 uv)
            {
                return 1 / LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0, 0)));
            }

            float Edge(float2 uv, float2 d, float center)
            {
                return abs(Inverse(uv + d) + Inverse(uv - d) - 2 * center) / center;
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                fixed4 col = tex2D(_MainTex, i.uv);

                float2 uv = i.uv;
                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0) uv.y = 1 - uv.y;
                #endif

                // La tinta no pinta igual en todas partes: el grosor cambia un poco con el papel
                float2 paperUV = i.uv * _ScreenParams.xy * _Papel_TexelSize.xy;
                float ink = tex2Dlod(_Papel, float4(paperUV * 0.13, 0, 0)).r;
                float c = Inverse(uv);
                // De lejos la línea se afina, para no tapar lo pequeño de la mesa: entera a 3 m, algo más de la mitad a 7 m
                float far = lerp(1, 0.6, saturate((1 / c - 3) / 4));
                float radius = max(_Grosor * far * _ScreenParams.y / 1080 * lerp(0.8, 1.2, ink) * 0.5, 0.75);
                float2 px = radius / _ScreenParams.xy;

                float e = max(
                    max(Edge(uv, float2(px.x, 0), c), Edge(uv, float2(0, px.y), c)),
                    max(Edge(uv, px * 0.7071, c), Edge(uv, float2(px.x, -px.y) * 0.7071, c)));

                // Ángulo que abarca el radio: una arista de 90 grados vista de frente da el doble
                float angle = radius * 2 * _TanFov / _ScreenParams.y;
                float edge = smoothstep(_Sensibilidad, _Sensibilidad * 2, e / angle);

                col.rgb = lerp(col.rgb, _Tinta.rgb, edge * _Tinta.a);
                col.rgb *= lerp(1, tex2D(_Papel, paperUV).r, _FuerzaPapel);
                return col;
            }
            ENDCG
        }
    }
}
