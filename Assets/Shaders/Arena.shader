Shader "Custom/Arena" {
    // Granos de arena del reloj, dibujados por lotes con un color distinto por grano (_Color por instancia).
    Properties {
        _Color ("Color", Color) = (1,1,1,1)
        _Glossiness ("Smoothness", Range(0,1)) = 0.05
    }
    SubShader {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        struct Input {
            float4 color : COLOR;   // tono de cada granito
        };

        half _Glossiness;

        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(fixed4, _Color)
        UNITY_INSTANCING_BUFFER_END(Props)

        void surf (Input IN, inout SurfaceOutputStandard o) {
            o.Albedo = UNITY_ACCESS_INSTANCED_PROP(Props, _Color).rgb * IN.color.rgb;
            o.Metallic = 0;
            o.Smoothness = _Glossiness;
            o.Alpha = 1;
        }
        ENDCG
    }
    // Sin FallBack a propósito: así los granos no entran en la profundidad y el contorno ukiyo-e no los rodea uno a uno
    FallBack Off
}
