// MM_ColorWave.hlsl · T041 · Onda de cambio de color.
//
// Al cambiar de color, el mundo no se tiñe de golpe: sale una ESFERA desde el jugador que crece.
//   - Dentro de la esfera: el color NUEVO.
//   - Fuera:               el color de ANTES.
//   - En el borde:         una línea brillante (el "frente" de la onda) donde la esfera corta
//                          el suelo y las paredes.
// Cuando la onda termina (Active = 0) todo vuelve a usar los globales normales
// (_MM_ModeColor / _MM_ColorAmount, de WorldColorController), que para entonces ya valen lo mismo.
//
// Los valores los manda ColorWave.cs como globales.
// Lo usa SG_MonoWorld (nodo Custom Function). Ver guía 02q.

#ifndef MM_COLORWAVE_INCLUDED
#define MM_COLORWAVE_INCLUDED

// ---- Globales (los envía ColorWave.cs) ----
float4 _MM_WaveCenter;   // xyz = centro (posición del jugador al cambiar), w = activa (1) / no (0)
float4 _MM_WaveParams;   // x = radio actual (m), y = suavidad del cambio (m), z = grosor de la línea (m), w = brillo de la línea
float4 _MM_WaveFrom;     // rgb = color de antes, a = cantidad de color de antes
float4 _MM_WaveTo;       // rgb = color nuevo,    a = cantidad de color nueva

// ModeColor / ColorAmount: los globales de siempre (entran tal cual si no hay onda)
void MM_ColorWave(float3 worldPos, float3 modeColor, float colorAmount,
                  out float3 outColor, out float outAmount, out float3 ring)
{
    outColor = modeColor;
    outAmount = colorAmount;
    ring = 0;
    if (_MM_WaveCenter.w < 0.5) return;   // sin onda: no cambia nada

    float d = distance(worldPos, _MM_WaveCenter.xyz);
    float r = _MM_WaveParams.x;

    // 1 dentro de la esfera, 0 fuera, con un borde suave de "Suavidad" metros
    float inside = 1.0 - smoothstep(r - max(_MM_WaveParams.y, 0.001), r, d);
    outColor = lerp(_MM_WaveFrom.rgb, _MM_WaveTo.rgb, inside);
    outAmount = lerp(_MM_WaveFrom.a, _MM_WaveTo.a, inside);

    // Línea del frente: brilla en una franja alrededor del radio.
    // Color: el nuevo (o blanco si se vuelve a B/N).
    float band = 1.0 - smoothstep(0.0, max(_MM_WaveParams.z, 0.001), abs(d - r));
    float3 ringColor = lerp(float3(1, 1, 1), _MM_WaveTo.rgb, saturate(_MM_WaveTo.a));
    ring = ringColor * band * _MM_WaveParams.w;
}

// ---- Versión para el nodo Custom Function de Shader Graph ----
// En el nodo: Type = File, Source = este archivo, Name = MM_ColorWaveSG
// Entradas:  WorldPos (Vector3), ModeColor (Vector3), ColorAmount (Float)
// Salidas:   OutColor (Vector3), OutAmount (Float), Ring (Vector3)
void MM_ColorWaveSG_float(float3 WorldPos, float3 ModeColor, float ColorAmount,
                          out float3 OutColor, out float OutAmount, out float3 Ring)
{
    MM_ColorWave(WorldPos, ModeColor, ColorAmount, OutColor, OutAmount, Ring);
}

void MM_ColorWaveSG_half(half3 WorldPos, half3 ModeColor, half ColorAmount,
                         out half3 OutColor, out half OutAmount, out half3 Ring)
{
    float3 c, r; float a;
    MM_ColorWave(WorldPos, ModeColor, ColorAmount, c, a, r);
    OutColor = (half3)c; OutAmount = (half)a; Ring = (half3)r;
}

#endif
