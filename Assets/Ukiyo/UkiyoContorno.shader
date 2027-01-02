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

            float2 Flip(float2 uv)
            {
                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0) uv.y = 1 - uv.y;
                #endif
                return uv;
            }

            // Las páginas del libro (Ukiyo/Hoja) dejan un 0.5 en el alfa
            bool IsPage(float2 uv)
            {
                return abs(tex2Dlod(_MainTex, float4(Flip(uv), 0, 0)).a - 0.5) < 0.1;
            }

            // Cada hoja que se está pasando deja su propio número en el alfa, por debajo de 0.4 (Ukiyo/Hoja)
            float Alpha(float2 uv)
            {
                return tex2Dlod(_MainTex, float4(Flip(uv), 0, 0)).a;
            }

            float Edge(float2 uv, float2 d, float center, bool page)
            {
                float bend = (Inverse(uv + d) + Inverse(uv - d) - 2 * center) / center;
                // Dentro de una hoja en el aire no hay aristas: vista casi de canto, sus divisiones saldrían como un rayado.
                // Entre dos hojas distintas el número cambia y la línea se queda.
                float sheet = Alpha(uv);
                if (sheet > 0.03 && sheet < 0.38 && abs(Alpha(uv + d) - sheet) < 0.02 && abs(Alpha(uv - d) - sheet) < 0.02) return 0;
                // Una hoja se dobla sin arista: junto al lomo el modelo tiene pocas divisiones y saldría una línea de más.
                // El pliegue entre las dos páginas (hacia dentro) y el borde de una hoja levantada sí la llevan.
                if (page && bend < 0 && IsPage(uv + d) && IsPage(uv - d)) bend *= 0.05;
                return abs(bend);
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                fixed4 col = tex2D(_MainTex, i.uv);

                float2 uv = Flip(i.uv);
                bool page = IsPage(uv);

                // La tinta no pinta igual en todas partes: el grosor cambia un poco con el papel
                float2 paperUV = i.uv * _ScreenParams.xy * _Papel_TexelSize.xy;
                float ink = tex2Dlod(_Papel, float4(paperUV * 0.13, 0, 0)).r;
                float c = Inverse(uv);
                // De lejos la línea se afina, para no tapar lo pequeño de la mesa: entera a 3 m, algo más de la mitad a 7 m
                float far = lerp(1, 0.6, saturate((1 / c - 3) / 4));
                float radius = max(_Grosor * far * _ScreenParams.y / 1080 * lerp(0.8, 1.2, ink) * 0.5, 0.75);
                float2 px = radius / _ScreenParams.xy;

                float e = max(
                    max(Edge(uv, float2(px.x, 0), c, page), Edge(uv, float2(0, px.y), c, page)),
                    max(Edge(uv, px * 0.7071, c, page), Edge(uv, float2(px.x, -px.y) * 0.7071, c, page)));

                // Ángulo que abarca el radio: una arista de 90 grados vista de frente da el doble
                float angle = radius * 2 * _TanFov / _ScreenParams.y;
                float edge = smoothstep(_Sensibilidad, _Sensibilidad * 2, e / angle);

                col.rgb = lerp(col.rgb, _Tinta.rgb, edge * _Tinta.a);
                col.rgb *= lerp(1, tex2D(_Papel, paperUV).r, _FuerzaPapel);
                return fixed4(col.rgb, 1);
            }
            ENDCG
        }

        // Para las fotos de las páginas (CamaraDeFotos): la misma línea, medida en la pantalla y no en la foto.
        // Donde no hay ningún modelo está la página, y ahí la línea se guarda en el alfa. Sin fibra de papel: ya la pone
        // la cámara del juego al dibujar la hoja con su foto.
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
            float _Grosor, _Sensibilidad, _TanFov;
            float4x4 _APantalla, _DePantalla;   // entre la foto y la pantalla, las dos de 0 a 1
            float4 _Pantalla;                   // píxeles de la pantalla
            float _Fondo;                       // distancia a la página

            // Inversa de la profundidad que tiene en la cámara del juego ese punto de la pantalla
            float Inverse(float2 screen)
            {
                float3 p = mul((float3x3)_DePantalla, float3(screen, 1));
                float2 uv = p.xy / p.z;
                float raw = SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0, 0));
                float depth = Linear01Depth(raw) > 0.999 ? _Fondo : LinearEyeDepth(raw);
                return _Fondo / (depth * dot(_APantalla[2].xyz, float3(uv, 1)));
            }

            float Edge(float2 screen, float2 d, float center)
            {
                return abs((Inverse(screen + d) + Inverse(screen - d) - 2 * center) / center);
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                fixed4 col = tex2D(_MainTex, i.uv);

                float2 uv = i.uv;
                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0) uv.y = 1 - uv.y;
                #endif
                float3 p = mul((float3x3)_APantalla, float3(uv, 1));
                float2 screen = p.xy / p.z;

                // Igual que en la pasada de arriba
                float ink = tex2Dlod(_Papel, float4(screen * _Pantalla.xy * _Papel_TexelSize.xy * 0.13, 0, 0)).r;
                float c = Inverse(screen);
                float far = lerp(1, 0.6, saturate((1 / c - 3) / 4));
                float radius = max(_Grosor * far * _Pantalla.y / 1080 * lerp(0.8, 1.2, ink) * 0.5, 0.75);
                float2 px = radius / _Pantalla.xy;

                float e = max(
                    max(Edge(screen, float2(px.x, 0), c), Edge(screen, float2(0, px.y), c)),
                    max(Edge(screen, px * 0.7071, c), Edge(screen, float2(px.x, -px.y) * 0.7071, c)));
                float angle = radius * 2 * _TanFov / _Pantalla.y;
                float edge = smoothstep(_Sensibilidad, _Sensibilidad * 2, e / angle) * _Tinta.a;

                // La foto lleva el color multiplicado por su alfa
                return lerp(col, fixed4(_Tinta.rgb, 1), edge);
            }
            ENDCG
        }
    }
}
