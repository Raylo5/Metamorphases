// Elementos de color (muro azul, interruptor rojo, bloque amarillo, dianas...) y armas del viewmodel,
// con el efecto de "renderizarse" (MM_Materialize.hlsl).
// Color plano sin luz (como URP/Unlit) + niebla de la simulación. NO se tiñe con el modo:
// un muro azul es azul siempre (es justo lo que enseña al jugador qué arma usar).
//
// v2 (13/12), opciones para los elementos de la ESCENA (en las armas déjalas apagadas):
//  - Textura en el espacio: la misma idea que las paredes (sin UVs, proyectada desde el mundo
//    y pegada al edificio). Una textura para todas las caras, mezclada con el color.
//  - Translúcido "pixel art": en vez de mezclar con transparencia, deja ver el fondo por algunos
//    píxeles en patrón de tramado (como Obra Dinn). Así el contorno de pantalla sigue dibujando la
//    silueta del elemento y no se rompe nada del orden de dibujado.
//  - Sombreado falso por caras (arriba más claro, abajo más oscuro), como el resto del mundo.
//
// _RevealOrigin / _RevealRadius los pone Materializer.cs; por defecto el objeto se ve entero.
Shader "Metamorphases/ElementMaterialize"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0, 0.04, 0.77, 1)
        [NoScaleOffset] _BaseMap ("Textura con UVs (armas)", 2D) = "white" {}
        _WireColor ("Contorno al renderizarse", Color) = (0.05, 0.05, 0.08, 1)
        [Toggle] _UseFog ("Niebla de la simulación", Float) = 1

        [Header(Textura en el espacio (elementos de la escena))]
        [Toggle] _UseWorldTex ("Usar textura en el espacio", Float) = 0
        [NoScaleOffset] _WorldTex ("Textura (gris)", 2D) = "white" {}
        _WorldTexSize ("Tamaño de la textura (m)", Float) = 2
        _WorldTexStrength ("Fuerza de la textura", Range(0, 2)) = 1

        [Header(Translucido)]
        _Opacity ("Opacidad (1 = sólido)", Range(0, 1)) = 1
        [IntRange] _DitherPixel ("Tamaño del punto (px)", Range(1, 4)) = 2

        [Header(Sombreado por caras)]
        _FaceShade ("Fuerza del sombreado", Range(0, 0.5)) = 0

        [Header(Lo pone Materializer)]
        _RevealOrigin ("Origen", Vector) = (0, 0, 0, 0)
        _RevealRadius ("Radio (>= 9999 = entero)", Float) = 100000
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "MM_SimFog.hlsl"
    #include "MM_Materialize.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor, _WireColor;
        float _UseFog, _UseWorldTex, _WorldTexSize, _WorldTexStrength;
        float _Opacity, _DitherPixel, _FaceShade;
        float4 _RevealOrigin;
        float _RevealRadius;
    CBUFFER_END

    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    TEXTURE2D(_WorldTex);
    // sampler_PointRepeat ya lo declara URP (GlobalSamplers.hlsl)

    half4 _MM_ModeColor;       // WorldColorController (solo para la niebla)
    float _MM_ColorAmount;

    struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float3 positionWS : TEXCOORD0;
        float3 normalWS   : TEXCOORD1;
        float2 uv         : TEXCOORD2;
    };

    Varyings Vert (Attributes i)
    {
        Varyings o;
        o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
        o.positionCS = TransformWorldToHClip(o.positionWS);
        o.normalWS = TransformObjectToWorldNormal(i.normalOS);
        o.uv = i.uv;
        return o;
    }

    // Recorte común a todos los pasos (así el contorno de pantalla coincide con lo que se ve)
    float ClipReveal (Varyings i)
    {
        float a, w;
        MM_MaterializeCore(i.positionWS, normalize(i.normalWS), _RevealOrigin, _RevealRadius, a, w);
        clip(a - 0.5);
        return w;
    }

    // Bayer 4x4 (0..1): patrón del tramado de la translucidez
    float Bayer4(float2 px)
    {
        static const float m[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
        uint2 p = (uint2)floor(px / max(_DitherPixel, 1.0)) % 4u;
        return (m[p.y * 4 + p.x] + 0.5) / 16.0;
    }

    // Textura proyectada desde el mundo (espacio del nivel, igual que las paredes)
    float WorldTex(float3 posWS, float3 nWS)
    {
        float4x4 M = _MM_LevelMatrix;
        if (M._m33 == 0) M = float4x4(1,0,0,0, 0,1,0,0, 0,0,1,0, 0,0,0,1);
        float3 p = mul(M, float4(posWS, 1)).xyz / max(_WorldTexSize, 0.001);
        float3 n = normalize(mul((float3x3)M, nWS));
        float3 a = abs(n);
        float2 uvX = float2(-p.z * (n.x >= 0 ? 1 : -1), p.y);
        float2 uvZ = float2( p.x * (n.z >= 0 ? 1 : -1), p.y);
        float2 uvY = p.xz;
        float tx = SAMPLE_TEXTURE2D(_WorldTex, sampler_PointRepeat, uvX).r;
        float tz = SAMPLE_TEXTURE2D(_WorldTex, sampler_PointRepeat, uvZ).r;
        float ty = SAMPLE_TEXTURE2D(_WorldTex, sampler_PointRepeat, uvY).r;
        float t = (a.x > a.z) ? tx : tz;
        return (a.y > 0.5) ? ty : t;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Back ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag (Varyings i) : SV_Target
            {
                float w = ClipReveal(i);

                // Translúcido: algunos píxeles no se dibujan y se ve lo de detrás (solo en el color;
                // la profundidad y las normales siguen enteras -> el contorno dibuja la silueta)
                if (_Opacity < 0.999) clip(_Opacity - Bayer4(i.positionCS.xy));

                float3 n = normalize(i.normalWS);
                float3 c = _BaseColor.rgb * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;

                if (_UseWorldTex > 0.5)
                {
                    // Las texturas del mundo son grises claros (base 238): se normalizan a 1
                    // para que la base deje el color tal cual y las líneas lo oscurezcan
                    float t = saturate(WorldTex(i.positionWS, n) / 0.933);
                    c *= max(lerp(1.0, t, _WorldTexStrength), 0.0);   // > 1 = líneas más marcadas
                }

                if (_FaceShade > 0)
                {
                    // Arriba 1 · lados según hacia dónde miren · abajo lo más oscuro
                    float shade = 1 - _FaceShade * (0.5 - 0.5 * n.y + 0.25 * abs(n.x));
                    c *= shade;
                }

                c = lerp(c, _WireColor.rgb, w);
                if (_UseFog > 0.5)
                    c = MM_ApplyFog(c, i.positionWS, _WorldSpaceCameraPos, _MM_ModeColor.rgb, _MM_ColorAmount);
                return half4(c, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepth
            half FragDepth (Varyings i) : SV_Target { ClipReveal(i); return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode" = "DepthNormalsOnly" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragNormals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            half4 FragNormals (Varyings i) : SV_Target
            {
                ClipReveal(i);
                float3 n = normalize(i.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n);
                    float2 rem = saturate(oct * 0.5 + 0.5);
                    return half4(PackFloat2To888(rem), 0.0);
                #else
                    return half4(n, 0.0);
                #endif
            }
            ENDHLSL
        }
    }
    Fallback Off
}
