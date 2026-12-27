// Estilo ukiyo-e para los objetos de la sala: color plano, una sola sombra y degradado de tinta (bokashi).
// La textura se puede proyectar desde el mundo, para que la veta no dependa de las UV ni de la escala.
// El contorno y el papel los pone UkiyoContorno, en la cámara.
Shader "Ukiyo/Plano"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Textura", 2D) = "white" {}

        [Header(Proyeccion desde el mundo)]
        [Toggle] _Mundo ("Proyectar desde el mundo", Float) = 0
        _Veta ("Eje de la veta (un 1 en X, Y o Z)", Vector) = (1,0,0,0)
        _Escala ("Escala a lo largo, escala a lo ancho, desplazamientos", Vector) = (1,1,0,0)

        [Header(Luz)]
        [Toggle] _SinLuz ("Sin luz ni sombra", Float) = 0
        _Sombra ("Color de la sombra", Color) = (0.70,0.70,0.74,1)
        _Umbral ("Luz minima para no estar en sombra", Range(0,1)) = 0.1

        [Header(Bokashi)]
        _BokashiColor ("Color (alfa = fuerza)", Color) = (0.16,0.39,0.59,0)
        _BokashiAbajo ("Altura donde empieza", Float) = 0
        _BokashiArriba ("Altura donde es total", Float) = 1

        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Caras ocultas", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_Cull]

        Pass
        {
            Tags { "LightMode"="ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 normal : TEXCOORD2;
                UNITY_SHADOW_COORDS(3)
            };

            sampler2D _MainTex;
            float4 _MainTex_ST, _Veta, _Escala;
            fixed4 _Color, _Sombra, _BokashiColor;
            float _Mundo, _SinLuz, _Umbral, _BokashiAbajo, _BokashiArriba;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                UNITY_TRANSFER_SHADOW(o, v.uv);
                return o;
            }

            // A lo largo, el eje de la veta; a lo ancho, el que queda en el plano de la cara
            float2 WorldUV(float3 p, float3 n)
            {
                float3 a = abs(n);
                float3 face = a.x > a.y && a.x > a.z ? float3(1,0,0) : (a.y > a.z ? float3(0,1,0) : float3(0,0,1));
                float3 across = saturate(1 - _Veta.xyz - face);
                return float2(dot(p, _Veta.xyz), dot(p, across)) * _Escala.xy + _Escala.zw;
            }

            fixed4 frag(v2f i, fixed facing : VFACE) : SV_Target
            {
                float3 n = normalize(i.normal) * (facing > 0 ? 1 : -1);
                float2 uv = _Mundo > 0.5 ? WorldUV(i.worldPos, n) : i.uv;
                fixed3 col = tex2D(_MainTex, uv).rgb * _Color.rgb;

                UNITY_LIGHT_ATTENUATION(atten, i, i.worldPos);
                float light = saturate(dot(n, _WorldSpaceLightPos0.xyz)) * atten;
                light = max(smoothstep(_Umbral * 0.8, _Umbral * 1.2, light), _SinLuz);
                col *= lerp(_Sombra.rgb, 1, light);

                float ink = smoothstep(_BokashiAbajo, _BokashiArriba, i.worldPos.y) * _BokashiColor.a;
                return fixed4(lerp(col, _BokashiColor.rgb, ink), 1);
            }
            ENDCG
        }

        // Sombra y profundidad: UkiyoContorno saca las líneas de la profundidad
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"

            struct v2f { V2F_SHADOW_CASTER; };

            v2f vert(appdata_base v)
            {
                v2f o;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
}
