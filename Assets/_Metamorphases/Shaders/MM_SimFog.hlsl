// MM_SimFog.hlsl · Niebla de la simulación (compartida por TODOS los shaders del mundo)
//
// La idea: la niebla no tiene un color fijo. Cada píxel se funde con el color EXACTO
// del cielo que hay detrás de él (mismo degradado que el skybox, mismo tinte del modo).
// Así una pared que sube "hasta el infinito" desaparece sin que se note dónde acaba.
//
// Cuánta niebla lleva un píxel = el máximo de tres cosas:
//   1) la distancia a la cámara        (lo lejano se borra)
//   2) cuánto está POR ENCIMA de la cámara (lo alto se borra aunque esté cerca)
//   3) cuánto está POR DEBAJO de la cámara (lo que cae al vacío se borra)
//   (2 y 3 son relativos a la cámara: suba lo que suba el jugador, funciona igual)
//
// Los valores los manda el script SimulationFog.cs (componente en la escena) como globales.
// Lo usan: SG_MonoWorld (nodo Custom Function), SH_SkyboxGradient y SH_OutlineFullscreen.

#ifndef MM_SIMFOG_INCLUDED
#define MM_SIMFOG_INCLUDED

// ---- Globales (los envía SimulationFog.cs) ----
float4 _MM_SkyTop;        // color del cielo arriba
float4 _MM_SkyHorizon;    // color del horizonte
float4 _MM_SkyBottom;     // color del vacío (abajo)
float4 _MM_SkyShape;      // x = altura del horizonte, y = suavidad hacia arriba, z = suavidad hacia abajo, w = cantidad de vacío (0 = abajo también blanco)
float4 _MM_SkyTint;       // x = fuerza del tinte del modo en el cielo, y = en el vacío
float4 _MM_FogDistance;   // x = empieza (m), y = niebla total (m), z = activa (1) / sin script (0)
float4 _MM_FogHeight;     // metros respecto a la cámara: x = empieza arriba, y = total arriba, z = empieza abajo (negativo), w = total abajo (más negativo)

// Color del cielo en una dirección de mirada. Es la MISMA fórmula que pinta el skybox.
float3 MM_SkyColor(float3 viewDir, float3 modeColor, float colorAmount)
{
    // Si no hay SimulationFog en la escena, todo blanco (para que nada salga negro)
    if (_MM_FogDistance.z < 0.5) return float3(1, 1, 1);

    float y = normalize(viewDir).y - _MM_SkyShape.x;          // >0 arriba, <0 abajo
    float up = saturate(y / max(_MM_SkyShape.y, 0.001));
    float down = saturate(-y / max(_MM_SkyShape.z, 0.001));

    float amount = saturate(colorAmount);
    float3 skyTint  = lerp(float3(1, 1, 1), modeColor, amount * _MM_SkyTint.x);
    float3 voidTint = lerp(float3(1, 1, 1), modeColor, amount * _MM_SkyTint.y);

    float3 sky = lerp(_MM_SkyHorizon.rgb, _MM_SkyTop.rgb, up) * skyTint;
    // Abajo: con "cantidad de vacío" = 0 es igual que el horizonte (todo blanco);
    // con 1 es el vacío oscuro.
    float3 bottom = lerp(_MM_SkyHorizon.rgb * skyTint, _MM_SkyBottom.rgb * voidTint, saturate(_MM_SkyShape.w));
    return lerp(sky, bottom, down);
}

// Cuánta niebla lleva un punto del mundo (0 = nada, 1 = se ve solo el cielo)
float MM_FogAmount(float3 worldPos, float3 cameraPos)
{
    if (_MM_FogDistance.z < 0.5) return 0;

    float dist = distance(worldPos, cameraPos);
    float byDistance = smoothstep(_MM_FogDistance.x, _MM_FogDistance.y, dist);
    float rel = worldPos.y - cameraPos.y;                                   // + encima, - debajo
    float byHeight   = smoothstep(_MM_FogHeight.x, _MM_FogHeight.y, rel);
    float byDepth    = smoothstep(-_MM_FogHeight.z, -_MM_FogHeight.w, -rel);  // hacia abajo
    return max(byDistance, max(byHeight, byDepth));
}

// Aplica la niebla a un color
float3 MM_ApplyFog(float3 color, float3 worldPos, float3 cameraPos, float3 modeColor, float colorAmount)
{
    float fog = MM_FogAmount(worldPos, cameraPos);
    float3 sky = MM_SkyColor(worldPos - cameraPos, modeColor, colorAmount);
    return lerp(color, sky, fog);
}

// ---- Versión para el nodo Custom Function de Shader Graph ----
// En el nodo: Type = File, Source = este archivo, Name = MM_SimFogSG
// Entradas:  Color (Vector3), WorldPos (Vector3), ModeColor (Vector3), ColorAmount (Float)
// Salida:    Out (Vector3)
void MM_SimFogSG_float(float3 Color, float3 WorldPos, float3 ModeColor, float ColorAmount, out float3 Out)
{
    Out = MM_ApplyFog(Color, WorldPos, _WorldSpaceCameraPos, ModeColor, ColorAmount);
}

void MM_SimFogSG_half(half3 Color, half3 WorldPos, half3 ModeColor, half ColorAmount, out half3 Out)
{
    Out = (half3)MM_ApplyFog(Color, WorldPos, _WorldSpaceCameraPos, ModeColor, ColorAmount);
}

#endif
