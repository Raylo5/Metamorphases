// T033 · Estilo pixel art 3D (posprocesado a pantalla completa).
// Mezcla de Return of the Obra Dinn (tramado de puntos) y Megabonk (pantalla pixelada),
// suavizada para que siga pareciendo la "simulación" limpia del juego.
//
// Qué hace, por orden, en cada píxel:
//   1) Mide lo claro que es el píxel (luminancia).
//   2) POSTERIZADO: redondea esa claridad a unos pocos tonos ("Tonos").
//   3) TRAMADO (dither de Bayer 8x8): en las zonas entre dos tonos mezcla puntos de los dos,
//      como en Obra Dinn. "Fuerza del tramado" = 0 -> bandas limpias, 1 -> mucho punteado.
//   4) Vuelve a poner el COLOR que ya tenía el píxel (el posprocesado no inventa colores):
//      así el muro azul sigue azul y el interruptor rojo sigue rojo, sea cual sea el modo.
//   5) PALETA tinta/papel (opcional): acerca la imagen a una paleta de 2 colores. La tinta
//      (los oscuros) se puede teñir con el color del modo (globales de WorldColorController).
//
// El PIXELADO no lo hace este shader: lo hace PixelArtCamera.cs bajando la resolución de render
// (Render Scale) con escalado "Nearest". Este pase se ejecuta ya a baja resolución, así que
// cada punto del tramado es un píxel grande.
//
// Uso: Full Screen Pass Renderer Feature en PC_Renderer, DESPUÉS del contorno
// (Injection Point: After Rendering Post Processing). Ver guía 02g.
Shader "Metamorphases/PixelArtPost"
{
    Properties
    {
        [Header(Posterizado y tramado)]
        _Levels ("Tonos (niveles de claridad)", Range(2, 32)) = 10
        _DitherStrength ("Fuerza del tramado (0 = bandas, 1 = Obra Dinn)", Range(0, 1)) = 0.5
        [IntRange] _DitherScale ("Tamaño del punto del tramado (px)", Range(1, 4)) = 1

        [Header(Con color (12 12))]
        _NormalizeTint ("Tonos iguales en todos los colores (0-1)", Range(0, 1)) = 1
        _ColoredDither ("Tramado cuando hay color (x fuerza)", Range(0, 1)) = 0.4
        _ColoredPalette ("Paleta cuando hay color (x fuerza)", Range(0, 1)) = 0.5

        [Header(Paleta tinta y papel)]
        _PaletteAmount ("Fuerza de la paleta (0 = colores del mundo)", Range(0, 1)) = 0.2
        _InkColor ("Tinta (oscuros)", Color) = (0.08, 0.08, 0.1, 1)
        _PaperColor ("Papel (claros)", Color) = (1, 1, 1, 1)
        _InkModeTint ("Teñir la tinta con el color del modo", Range(0, 1)) = 0.5
        _InkModeDarkness ("Oscuridad de la tinta teñida", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "PixelArt"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Levels, _DitherStrength, _DitherScale;
            float _PaletteAmount, _InkModeTint, _InkModeDarkness;
            float _ColoredDither, _ColoredPalette, _NormalizeTint;
            half4 _InkColor, _PaperColor;
            // Globales del modo (los envía WorldColorController)
            half4 _MM_ModeColor;
            float _MM_ColorAmount;

            // Matriz de Bayer 8x8: el "patrón de puntos" del tramado (valores 0..63)
            static const float kBayer8[64] =
            {
                 0, 32,  8, 40,  2, 34, 10, 42,
                48, 16, 56, 24, 50, 18, 58, 26,
                12, 44,  4, 36, 14, 46,  6, 38,
                60, 28, 52, 20, 62, 30, 54, 22,
                 3, 35, 11, 43,  1, 33,  9, 41,
                51, 19, 59, 27, 49, 17, 57, 25,
                15, 47,  7, 39, 13, 45,  5, 37,
                63, 31, 55, 23, 61, 29, 53, 21
            };

            float Bayer(float2 pixel)
            {
                uint2 p = (uint2)floor(pixel / max(_DitherScale, 1.0)) % 8u;
                return (kBayer8[p.y * 8 + p.x] + 0.5) / 64.0;   // 0..1
            }

            // El búfer de color está en lineal; los tonos se reparten mejor "a ojo" (gamma)
            float ToGamma(float x)  { return pow(max(x, 0.0), 1.0 / 2.2); }
            float ToLinear(float x) { return pow(max(x, 0.0), 2.2); }
            float3 ToGamma3(float3 c)  { return pow(max(c, 0.0), 1.0 / 2.2); }
            float3 ToLinear3(float3 c) { return pow(max(c, 0.0), 2.2); }

            half4 Frag (Varyings i) : SV_Target
            {
                float3 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, i.texcoord).rgb;

                // 1) Claridad del píxel
                float lumLin = max(dot(col, float3(0.2126, 0.7152, 0.0722)), 1e-5);
                float colorK = saturate(_MM_ColorAmount);

                // (12/12) El mundo es gris × color del modo. Un color oscuro (azul, rojo) aplasta
                // todas las claridades en pocos tonos y salen manchas de tramado; el amarillo no.
                // Solución: posterizar la claridad "sin el tinte" (como en blanco y negro) y
                // volver a ponerle el tinte después. Así los 3 colores tienen los mismos tonos.
                float3 tint = lerp(float3(1, 1, 1), _MM_ModeColor.rgb, colorK * _NormalizeTint);
                float tintLum = max(dot(tint, float3(0.2126, 0.7152, 0.0722)), 1e-3);
                float lum = ToGamma(lumLin / tintLum);

                // 2 + 3) Posterizado con tramado (con color, menos tramado)
                float steps = max(_Levels - 1.0, 1.0);
                float d = (Bayer(i.positionCS.xy) - 0.5) * _DitherStrength * lerp(1.0, _ColoredDither, colorK);
                float q = max(floor(lum * steps + 0.5 + d) / steps, 0.0);
                float qLin = ToLinear(q) * tintLum;
                q = saturate(q);

                // 4) Mismo color, claridad nueva. En negros casi puros no hay color que conservar:
                //    se usa gris para que el tramado también se vea en el vacío oscuro.
                float3 keepHue = saturate(col * (qLin / lumLin));
                float3 world = lerp(qLin.xxx, keepHue, saturate(lumLin * 50.0));

                // 5) Paleta tinta/papel (la tinta se tiñe con el color del modo si hay color)
                float tintK = saturate(_MM_ColorAmount) * _InkModeTint;
                float3 ink = lerp(_InkColor.rgb, _MM_ModeColor.rgb * _InkModeDarkness, tintK);
                float3 pal = ToLinear3(lerp(ToGamma3(ink), ToGamma3(_PaperColor.rgb), q));

                float3 outCol = lerp(world, pal, _PaletteAmount * lerp(1.0, _ColoredPalette, colorK));
                return half4(outCol, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
