// (15/12) · Contorno blanco de los RAYOS del láser (LaserBarrier → Rim Material).
// Es una línea un poco más ancha que el rayo, dibujada DESPUÉS y empujada un poco hacia el fondo
// (Offset): donde está el rayo oscuro pierde la prueba de profundidad, y solo se ven sus bordes.
// En nodos: posición ─► color blanco · profundidad + "Empuje" ─► queda detrás del rayo, delante del mundo.
Shader "Metamorphases/DangerRimLine"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _DepthPush ("Empuje hacia el fondo", Float) = 4
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            ZWrite On
            Offset [_DepthPush], [_DepthPush]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _DepthPush;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes i) { Varyings o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); return o; }
            half4 frag (Varyings i) : SV_Target { return _BaseColor; }
            ENDHLSL
        }
    }
}
