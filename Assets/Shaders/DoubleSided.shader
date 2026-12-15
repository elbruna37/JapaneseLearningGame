Shader "Custom/DoubleSided" {
    // Pagina de doble cara, sin iluminacion (mate, sin brillos).
    // - Cara delantera: _MainTex con el Tiling/Offset del material.
    // - Cara trasera: la misma textura o _BackTex, espejada en horizontal
    //   para que se lea bien y no como en un espejo.
    Properties {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Texture (front)", 2D) = "white" {}
        [Toggle] _UseBackTex ("Use different texture on back", Float) = 0
        _BackTex ("Texture (back)", 2D) = "white" {}
        [Toggle] _MirrorBack ("Mirror back side so it reads correctly", Float) = 1
    }
    SubShader {
        Tags { "RenderType"="Opaque" }
        Cull Off  // Sin backface culling: se ven las dos caras del plano
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f {
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
            };

            fixed4 _Color;
            sampler2D _MainTex;
            float4 _MainTex_ST;
            sampler2D _BackTex;
            float4 _BackTex_ST;
            float _UseBackTex;
            float _MirrorBack;

            v2f vert (appdata v) {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i, fixed facing : VFACE) : SV_Target {
                if (facing > 0) {
                    return tex2D(_MainTex, TRANSFORM_TEX(i.uv, _MainTex)) * _Color;
                }

                float2 uv = i.uv;
                if (_MirrorBack > 0.5) uv.x = 1.0 - uv.x;

                fixed4 col = _UseBackTex > 0.5
                    ? tex2D(_BackTex, TRANSFORM_TEX(uv, _BackTex))
                    : tex2D(_MainTex, TRANSFORM_TEX(uv, _MainTex));
                return col * _Color;
            }
            ENDCG
        }
    }
}
