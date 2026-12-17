// (15/12) · Material de PELIGRO: oscuro con contorno BLANCO (el "negativo" del mundo).
// El mundo es blanco con contorno negro (SH_OutlineFullscreen). Lo peligroso es casi negro con un borde blanco,
// así se lee como "código corrupto" sin depender del color.
//
// Cómo funciona (en nodos):
//   Pase 1 (normal):   posición ─► color oscuro
//   Pase 2 (contorno): caras de DETRÁS (Cull Front) ─► se empujan hacia fuera en la pantalla
//                      (en la dirección de la normal, "Grosor" píxeles) ─► color blanco
//   = la técnica del "casco invertido" (inverted hull) de los juegos toon.
// El grosor va en píxeles de pantalla: se ve igual de cerca que de lejos (encaja con el pixelado).
// Usar en: proyectil del lanzador, mano y visera del lanzador, cuerdas, focos de los láseres...
// Para los rayos del láser (LineRenderer) se usa SH_DangerRimLine (LaserBarrier → Rim Material).
//
// Nota: en piezas con aristas duras (cubos low-poly) pueden verse pequeños huecos en las esquinas del borde.
// Con 1-2 px casi no se notan. No lleva niebla ni el efecto de renderizarse.
Shader "Metamorphases/Danger"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.08, 0.08, 0.09, 1)
        _RimColor ("Color del contorno", Color) = (1, 1, 1, 1)
        _RimWidth ("Grosor del contorno (píxeles)", Range(0, 6)) = 1.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _RimColor;
            float _RimWidth;
        CBUFFER_END
        ENDHLSL

        // ---------- Pase 1: el objeto, oscuro ----------
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes i) { Varyings o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); return o; }
            half4 frag (Varyings i) : SV_Target { return _BaseColor; }
            ENDHLSL
        }

        // ---------- Pase 2: contorno blanco (casco invertido, grosor en píxeles) ----------
        Pass
        {
            Name "Rim"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes i)
            {
                Varyings o;
                float4 cs = TransformObjectToHClip(i.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(i.normalOS);
                float2 nCS = mul((float3x3)UNITY_MATRIX_VP, nWS).xy;
                float len = max(length(nCS), 1e-5);
                // píxeles -> espacio de recorte (×w para que no dependa de la distancia)
                float2 off = (nCS / len) * (_RimWidth * 2.0 / _ScreenParams.xy) * cs.w;
                cs.xy += off;
                o.positionCS = cs;
                return o;
            }
            half4 frag (Varyings i) : SV_Target { return _RimColor; }
            ENDHLSL
        }

        // ---------- Profundidad (para el contorno de pantalla y el pixelado) ----------
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert (Attributes i) { Varyings o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); return o; }
            half frag (Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode" = "DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings vert (Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }
            half4 frag (Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
