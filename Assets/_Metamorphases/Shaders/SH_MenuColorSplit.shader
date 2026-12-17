// Menú principal · Pantalla dividida en 3 colores que giran (idea del Codi Font, el nivel final).
//
// Qué hace, por orden, en cada píxel:
//   1) Mide su ÁNGULO respecto al centro de la pantalla (como las agujas de un reloj).
//   2) Le suma el giro actual (_MM_SplitAngle, lo envía MenuColorSplit.cs) y reparte la vuelta
//      en 3 trozos de 120°: azul, rojo, amarillo. Al aumentar el giro, los trozos van en el
//      sentido de las agujas del reloj.
//   3) Entre trozo y trozo, un borde un poco suave ("Suavidad del borde") con temblor de glitch
//      (algunas filas se desplazan a saltos).
//   4) Tiñe la imagen igual que en el juego: claridad × color. Los negros (contorno, tinta)
//      siguen negros y los blancos toman el color.
//   5) Opcional: un círculo central sin color (para el logo).
//
// El juego no lo nota: si _MM_SplitAmount es 0 (lo normal fuera del menú), el píxel sale tal cual.
// La UI (Canvas en Screen Space - Overlay) no se tiñe: se dibuja después.
//
// Uso: Full Screen Pass Renderer Feature en PC_Renderer, DEBAJO de PixelArt
// (Injection Point: After Rendering Post Processing). Ver guía 02p.
Shader "Metamorphases/MenuColorSplit"
{
    Properties
    {
        [Header(Tinte)]
        _Strength ("Fuerza del color (0 = B/N, 1 = como en el juego)", Range(0, 1)) = 0.75
        _KeepWhites ("Blancos sin teñir (0-1)", Range(0, 1)) = 0.15

        [Header(Bordes entre colores)]
        _Softness ("Suavidad del borde (0 = corte duro)", Range(0, 0.3)) = 0.04
        _GlitchAmount ("Temblor del borde (glitch)", Range(0, 0.3)) = 0.05
        _GlitchRows ("Filas del glitch", Range(4, 120)) = 45
        _GlitchFps ("Saltos de glitch por segundo", Range(1, 30)) = 8
        _GlitchChance ("Filas que tiemblan (0-1)", Range(0, 1)) = 0.25

        [Header(Centro)]
        _CenterHole ("Círculo central sin color (radio, 0 = no)", Range(0, 0.6)) = 0
        _CenterHoleSoft ("Borde del círculo", Range(0.001, 0.3)) = 0.05
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "MenuColorSplit"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Strength, _KeepWhites, _Softness;
            float _GlitchAmount, _GlitchRows, _GlitchFps, _GlitchChance;
            float _CenterHole, _CenterHoleSoft;

            // Globales (los envía MenuColorSplit.cs)
            float  _MM_SplitAmount;   // 0 = apagado, 1 = encendido
            float  _MM_SplitAngle;    // giro acumulado, en vueltas (1 = 360°)
            float4 _MM_SplitCenter;   // centro en pantalla (0-1)
            half4  _MM_SplitColorA, _MM_SplitColorB, _MM_SplitColorC;   // azul, rojo, amarillo

            float Hash(float n) { return frac(sin(n * 127.1) * 43758.5453); }

            half3 SectorColor(int k)
            {
                k = ((k % 3) + 3) % 3;
                return k == 0 ? _MM_SplitColorA.rgb : (k == 1 ? _MM_SplitColorB.rgb : _MM_SplitColorC.rgb);
            }

            half4 Frag (Varyings i) : SV_Target
            {
                half3 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, i.texcoord).rgb;
                if (_MM_SplitAmount <= 0.001) return half4(col, 1);   // fuera del menú: nada

                // 1) Posición respecto al centro, corrigiendo lo ancho de la pantalla (si no, los
                //    trozos no medirían 120° de verdad en 16:9)
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 p = (i.texcoord - _MM_SplitCenter.xy) * float2(aspect, 1.0);

                // 2) Ángulo en vueltas (0..1). atan2 va al revés de las agujas del reloj:
                //    sumando el giro, los bordes avanzan en el sentido de las agujas.
                float turns = atan2(p.y, p.x) / (2.0 * PI);

                // 3) Glitch: algunas filas se desplazan un poco, a saltos
                float row = floor(i.texcoord.y * _GlitchRows);
                float tick = floor(_Time.y * _GlitchFps);
                float on = step(1.0 - _GlitchChance, Hash(row * 7.31 + tick * 1.17));
                turns += (Hash(row * 3.17 + tick * 9.71) - 0.5) * _GlitchAmount * on;

                // Reparto en 3 trozos, con el borde centrado en el corte
                float a = (turns + _MM_SplitAngle) * 3.0 + _Softness * 0.5;
                int idx = (int)floor(a);
                float w = smoothstep(0.0, max(_Softness, 1e-4), frac(a));
                half3 tint = lerp(SectorColor(idx - 1), SectorColor(idx), w);

                // 4) Teñir como en el juego (claridad × color), respetando un poco los blancos
                float lum = dot(col, float3(0.2126, 0.7152, 0.0722));
                half3 tinted = lum * tint;
                tinted = lerp(tinted, lum.xxx, smoothstep(1.0 - _KeepWhites, 1.0, lum) * step(0.001, _KeepWhites));

                // 5) Círculo central sin color
                float hole = (_CenterHole > 0.0)
                    ? 1.0 - smoothstep(_CenterHole, _CenterHole + _CenterHoleSoft, length(p))
                    : 0.0;

                float k = saturate(_MM_SplitAmount) * _Strength * (1.0 - hole);
                // (el menú no tiene ModeManager: el mundo ya llega en gris)
                return half4(lerp(col, tinted, k), 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
