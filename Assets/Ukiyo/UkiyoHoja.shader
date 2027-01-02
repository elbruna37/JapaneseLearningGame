// Las páginas del cuaderno. Un solo material para todas: cada cara elige qué lleva impreso con un número
// (el "tipo de página"), que el componente Libro pasa por MaterialPropertyBlock. Cada tipo es un hueco de este
// material: textura y tinte. Para añadir uno nuevo, poner su textura en un hueco libre y nombrarlo en TipoDePagina.cs.
// Sin iluminación (papel mate), solo la sombra de lo que hay encima.
Shader "Ukiyo/Hoja"
{
    Properties
    {
        [Header(Tipos de pagina)]
        [NoScaleOffset] _Pagina0 ("Pagina 0 (blanca)", 2D) = "white" {}
        _Tinte0 ("Tinte 0", Color) = (0.9529,0.902,0.7686,1)
        [NoScaleOffset] _Pagina1 ("Pagina 1 (genkouyoshi)", 2D) = "white" {}
        _Tinte1 ("Tinte 1", Color) = (0.9529,0.902,0.7686,1)
        [NoScaleOffset] _Pagina2 ("Pagina 2 (dibujo del kana)", 2D) = "white" {}
        _Tinte2 ("Tinte 2", Color) = (0.9529,0.902,0.7686,1)
        [NoScaleOffset] _Pagina3 ("Pagina 3 (10 lineas)", 2D) = "white" {}
        _Tinte3 ("Tinte 3", Color) = (0.9529,0.902,0.7686,1)

        [Header(Sombras)]
        _Sombra ("Color de la sombra que cae encima", Color) = (0.86,0.84,0.84,1)
        _SombraLomo ("Color de la sombra junto al lomo", Color) = (0.80,0.77,0.75,1)
        _AnchoLomo ("Ancho de la sombra del lomo, en partes de la hoja", Range(0,0.2)) = 0.022

        // Los pone Libro en cada hoja
        [HideInInspector] _Delante ("Tipo de la cara de delante", Float) = 0
        [HideInInspector] _Detras ("Tipo de la cara de detras", Float) = 0
        [HideInInspector] _LomoDerecha ("Lomo a la derecha", Float) = 0
        [HideInInspector] _RecibeSombra ("Recibe sombra", Float) = 0
        [HideInInspector] [NoScaleOffset] _FotoDelante ("Foto de la cara de delante", 2D) = "black" {}
        [HideInInspector] [NoScaleOffset] _FotoDetras ("Foto de la cara de detras", 2D) = "black" {}
        [HideInInspector] _Adelanto ("Cuanto se adelanta hacia la camara", Float) = 0
        [HideInInspector] _Marca ("Marca para el contorno", Float) = 0.5
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off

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
                float2 uv : TEXCOORD0;
                float4 foto : TEXCOORD1;   // sitio en la foto de delante (xy) y en la de detrás (zw)
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                UNITY_SHADOW_COORDS(2)
                float4 foto : TEXCOORD3;
            };

            sampler2D _Pagina0, _Pagina1, _Pagina2, _Pagina3, _FotoDelante, _FotoDetras;
            fixed4 _Tinte0, _Tinte1, _Tinte2, _Tinte3, _Sombra, _SombraLomo;
            float _AnchoLomo, _Delante, _Detras, _LomoDerecha, _RecibeSombra, _Marca, _Adelanto;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                o.uv = v.uv;
                o.foto = v.foto;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                // Más cerca de la cámara, pero en el mismo sitio de la pantalla: tapa lo que asomaría por poco
                o.pos = UnityWorldToClipPos(lerp(o.worldPos, _WorldSpaceCameraPos, _Adelanto));
                UNITY_TRANSFER_SHADOW(o, v.uv);
                return o;
            }

            // Las derivadas se calculan fuera de las ramas, para que cada una pueda elegir su mipmap
            fixed3 Page(float tipo, float2 uv)
            {
                float2 dx = ddx(uv), dy = ddy(uv);
                fixed3 col;
                if (tipo < 0.5) col = tex2Dgrad(_Pagina0, uv, dx, dy).rgb * _Tinte0.rgb;
                else if (tipo < 1.5) col = tex2Dgrad(_Pagina1, uv, dx, dy).rgb * _Tinte1.rgb;
                else if (tipo < 2.5) col = tex2Dgrad(_Pagina2, uv, dx, dy).rgb * _Tinte2.rgb;
                else col = tex2Dgrad(_Pagina3, uv, dx, dy).rgb * _Tinte3.rgb;
                return col;
            }

            // El alfa no se ve, es para UkiyoContorno: 0.5 es una página del cuaderno, y no marca sus dobleces;
            // las hojas en el aire llevan cada una un número menor, y solo se marca la línea entre dos distintas.
            fixed4 frag(v2f i, fixed facing : VFACE) : SV_Target
            {
                bool front = facing > 0;
                // La cara de detrás se espeja, para que se lea bien y no como en un espejo
                float2 uv = float2(front ? i.uv.x : 1 - i.uv.x, i.uv.y);
                fixed3 col = Page(front ? _Delante : _Detras, uv);

                // Banda de sombra plana junto al lomo
                float spine = front && _LomoDerecha < 0.5 ? uv.x : 1 - uv.x;
                float aa = max(fwidth(spine), 1e-5);
                col *= lerp(_SombraLomo.rgb, 1, smoothstep(_AnchoLomo - aa, _AnchoLomo + aa, spine));

                UNITY_LIGHT_ATTENUATION(atten, i, i.worldPos);
                float light = max(smoothstep(0.3, 0.7, atten), 1 - _RecibeSombra);
                col *= lerp(_Sombra.rgb, 1, light);

                // Lo escrito en la página: ya viene multiplicado por su alfa, y sin sombras, como los Canvas
                fixed4 delante = tex2D(_FotoDelante, i.foto.xy);
                fixed4 detras = tex2D(_FotoDetras, i.foto.zw);
                fixed4 foto = front ? delante : detras;
                col = col * (1 - foto.a) + foto.rgb;

                return fixed4(col, _Marca);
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

            float _Adelanto;

            v2f vert(appdata_base v)
            {
                v2f o;
                // Mismo adelanto que arriba, solo en la profundidad: en las sombras hay desplazamiento (bias)
                if (unity_LightShadowBias.z == 0)
                {
                    float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                    world = lerp(world, _WorldSpaceCameraPos, _Adelanto);
                    v.vertex = mul(unity_WorldToObject, float4(world, 1));
                }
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
