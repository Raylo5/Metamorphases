// (16/12) · Shader para LÍNEAS (LineRenderer): rayos de los láseres, su contorno blanco y los cables.
// Color plano y SIN pases de profundidad/normales: el contorno de pantalla (SH_OutlineFullscreen)
// no las ve, así que ya no dibuja líneas negras gruesas encima según el ángulo, ni tapa los cables finos.
// "Empuje" mueve la línea en profundidad:
//    0  = rayo del láser
//   +4  = contorno blanco del rayo (queda detrás del rayo: solo se ven sus bordes)
//   −2  = cable (se adelanta un poco y no se mete dentro de la pared o el suelo)
// El color lo ponen los scripts (PowerCable, LaserBarrier) con _BaseColor.
// En nodos: posición ─► color plano · profundidad + Empuje.
Shader "Metamorphases/FlatLine"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.08, 0.08, 0.09, 1)
        _DepthPush ("Empuje (− delante · + detrás)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            ZWrite On
            Cull Off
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
