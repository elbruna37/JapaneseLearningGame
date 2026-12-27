Shader "Custom/Arena" {
    // Arena del reloj, de color plano. No hay granos: la forma se calcula por píxel dentro del hueco del cristal
    // (dos montones con su cono o su embudo y el chorro que cae), así que se mueve siempre suave.
    // Lo que cambia (niveles, inclinación, chorro) lo pone RelojDeArena en cada fotograma.
    Properties {
        _Lado ("Arena contra el cristal", Color) = (0.863,0.647,0.227,1)
        _Fondo ("Bokashi hacia el fondo", Color) = (0.722,0.439,0.165,1)
        _Cima ("Superficie", Color) = (0.953,0.859,0.6,1)
        _Surco ("Surcos y chorro oscuro", Color) = (0.722,0.439,0.165,1)
        _Anillos ("Surcos por metro", Float) = 170
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    #define PERFIL 24
    #define PASO 0.005
    #define ALTO 0.115

    float _Perfil[PERFIL];     // radio interior del cristal cada 5 mm desde el cuello
    float4 _Arriba;            // hacia dónde es arriba para la arena, en el espacio del reloj
    float4 _Nivel;             // x: nivel de la ampolla de Y negativa, y: la de Y positiva
    float4 _Cono;              // pendiente de cada ampolla: positiva, montón; negativa, embudo
    float4 _Chorro;            // x: principio, y: final (distancia al cuello), z: ampolla en la que cae, w: radio
    float2 _Fase;              // x: surcos, y: chorro

    static bool conChorro = true;

    float Radio(float y) {
        float k = clamp(abs(y) / PASO, 0, PERFIL - 1.001);
        int i = (int)k;
        return lerp(_Perfil[i], _Perfil[i + 1], k - i);
    }

    // Al eje, con la punta redondeada: más afilada, la línea de tinta la toma por una arista y la mancha.
    // El mismo redondeo que en RelojDeArena.LevelFor
    float Distancia(float3 p) { return sqrt(dot(p.xz, p.xz) + 6.4e-5); }

    // Lo que le falta a p para tocar la superficie de su ampolla (negativo: dentro de la arena)
    float Altura(float3 p, float nivel, float cono) { return dot(p, _Arriba.xyz) + cono * Distancia(p) - nivel; }

    // Cota de la distancia a la arena, para avanzar por el rayo sin pasarse
    float Mapa(float3 p) {
        float r = length(p.xz);
        float cristal = max((r - Radio(p.y)) * 0.45, abs(p.y) - ALTO);
        float abajo = max(Altura(p, _Nivel.x, _Cono.x) * 0.6, p.y);
        float arriba = max(Altura(p, _Nivel.y, _Cono.y) * 0.6, -p.y);
        float d = max(cristal, min(abajo, arriba));

        float y = p.y * _Chorro.z;
        float onda = 0.92 + 0.08 * sin(y * 130 - _Fase.y * 0.5);
        float chorro = max((r - _Chorro.w * onda) * 0.6, max(_Chorro.x - y, y - _Chorro.y));
        return conChorro ? min(d, chorro) : d;
    }

    bool Buscar(float3 o, float3 dir, out float3 p) {
        float t = 0;
        p = o;
        [loop]
        for (int i = 0; i < 72; i++) {
            float d = Mapa(p);
            if (d < 0.00012) return true;
            t += max(d, 0.0001);
            if (t > 0.26) return false;
            p = o + dir * t;
        }
        return false;
    }

    struct v2f {
        float4 pos : SV_POSITION;
        float3 local : TEXCOORD0;
    };

    v2f vert(appdata_base v) {
        v2f o;
        o.pos = UnityObjectToClipPos(v.vertex);
        o.local = v.vertex.xyz;
        return o;
    }

    // Vale para la cámara y para la luz direccional, que mira en paralelo
    float3 Rayo(float3 local) {
        float3 dir = UNITY_MATRIX_P._m33 > 0.5
            ? -UNITY_MATRIX_V[2].xyz
            : mul(unity_ObjectToWorld, float4(local, 1)).xyz - _WorldSpaceCameraPos;
        return normalize(mul((float3x3)unity_WorldToObject, dir));
    }
    ENDCG

    SubShader {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        Pass {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            fixed4 _Lado, _Fondo, _Cima, _Surco;
            float _Anillos;

            fixed4 frag(v2f i) : SV_Target {
                float3 p;
                if (!Buscar(i.local, Rayo(i.local), p)) discard;

                float r = length(p.xz);
                float onda = cos((r * _Anillos - _Fase.x) * 6.2831853);
                float ancho = max(fwidth(onda), 0.02);

                bool positiva = p.y > 0;
                float nivel = positiva ? _Nivel.y : _Nivel.x;
                float h = Altura(p, nivel, positiva ? _Cono.y : _Cono.x);

                // Chorro: rayas que bajan
                if (h > 0.0006) {
                    float raya = step(0.35, sin(p.y * _Chorro.z * 210 - _Fase.y * 0.8 + r * 900));
                    return lerp(_Lado, _Surco, raya * 0.7);
                }
                // Superficie: surcos en círculo, como la arena rastrillada de un jardín seco
                if (r < Radio(p.y) - 0.0009) {
                    return lerp(_Cima, _Surco, smoothstep(0.72 - ancho, 0.72 + ancho, onda) * 0.55);
                }
                // Contra el cristal: bokashi hacia el fondo
                return lerp(_Lado, _Fondo, smoothstep(0.004, 0.05, -h));
            }
            ENDCG
        }

        // Profundidad con la forma real de la arena: el contorno ukiyo-e la rodea como a un objeto más
        Pass {
            Tags { "LightMode"="ShadowCaster" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_shadowcaster

            // Ancho del chorro en la pantalla, en píxeles
            float AnchoChorro(float3 local) {
                float lejos = distance(mul(unity_ObjectToWorld, float4(local, 1)).xyz, _WorldSpaceCameraPos);
                float escala = length(unity_ObjectToWorld._m01_m11_m21);
                return _Chorro.w * escala * abs(UNITY_MATRIX_P._m11) * _ScreenParams.y / lejos;
            }

            float4 frag(v2f i, out float depth : SV_Depth) : SV_Target {
                // De lejos la línea de tinta taparía el chorro entero: se deja sin contorno
                if (UNITY_MATRIX_P._m33 < 0.5 && AnchoChorro(i.local) < 10) conChorro = false;
                float3 p;
                if (!Buscar(i.local, Rayo(i.local), p)) discard;
                float4 clipPos = UnityObjectToClipPos(p);
                depth = clipPos.z / clipPos.w;
                #if defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3)
                depth = depth * 0.5 + 0.5;
                #endif
                return 0;
            }
            ENDCG
        }
    }
    FallBack Off
}
