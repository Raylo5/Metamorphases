// MM_Materialize.hlsl · Metamorphases
// Efecto de "renderizarse": un objeto aparece (o desaparece) por celdas, como si la simulación
// lo fuera cargando. Mismo lenguaje visual que el suelo del inicio (SH_RevealFloor):
//   - lejos del frente      -> no existe (se recorta)
//   - en el frente          -> solo el contorno de las celdas, parpadeando ("cargando")
//   - recién cargado        -> la rejilla de celdas aún se ve un poco y se va borrando
//   - cargado del todo      -> el objeto normal
//
// El "frente" es una esfera: centro = Origin, radio = Radius. Lo anima Materializer.cs
// (o MaterializeGroup.cs para una ola que cruza varios objetos a la vez).
// Radius >= 9999 = visible del todo (es el valor por defecto del material: no cambia nada).
// Origin.w (12/12): 0 = celdas en el espacio del nivel, tamaño normal
//                   < 0 = espacio del nivel, celdas de tamaño × |w| (objetos pequeños: la espada del pedestal)
//                   > 0 = celdas pegadas a la CÁMARA y de tamaño × w (brazos y armas del viewmodel)
//
// Lo usan: SG_MonoWorld (nodo Custom Function "MM_Materialize") y SH_ElementMaterialize.
// El estilo (tamaño de celda, ancho del frente...) lo manda MaterializeStyle.cs como globales;
// si no hay MaterializeStyle en la escena se usan los valores por defecto de aquí abajo.

#ifndef MM_MATERIALIZE_INCLUDED
#define MM_MATERIALIZE_INCLUDED

// Compartida con MM_Triplanar.hlsl (la pone LevelSpace.cs): las celdas se pegan al edificio
#ifndef MM_LEVELMATRIX_DECLARED
#define MM_LEVELMATRIX_DECLARED
float4x4 _MM_LevelMatrix;
#endif

// ---- Globales (MaterializeStyle.cs). Si x/w valen 0 = no hay script: valores por defecto ----
float4 _MM_MatStyle;      // x = tamaño de celda (m), y = ancho del frente (m), z = desorden (m), w = cuántas celdas parpadean (0-1)
float4 _MM_MatLook;       // x = velocidad del parpadeo, y = grosor de la línea (0-0.5), z = ancho de la rejilla "recién hecha" (m), w = 1 si hay script
float4 _MM_MatWireColor;  // rgb = color del contorno que carga, a = 1 si hay script

float MM_MatHash31(float3 p)
{
    p = frac(p * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return frac((p.x + p.y) * p.z);
}

// alpha: 1 = se dibuja, 0 = se recorta · wire: 0-1, cuánto color de contorno lleva el píxel
void MM_MaterializeCore(float3 worldPos, float3 worldNormal, float4 origin, float radius,
                        out float alpha, out float wire)
{
    alpha = 1; wire = 0;
    if (radius >= 9999.0) return;                 // visible del todo
    if (radius <= 0.0001) { alpha = 0; return; }  // oculto del todo

    bool hasStyle = _MM_MatStyle.x > 0;
    float cell   = hasStyle ? _MM_MatStyle.x : 0.5;
    float band   = hasStyle ? _MM_MatStyle.y : 1.5;
    float jitter = hasStyle ? _MM_MatStyle.z : 0.6;
    float flick  = hasStyle ? _MM_MatStyle.w : 0.35;
    bool hasLook = _MM_MatLook.w > 0.5;
    float flickSpeed = hasLook ? _MM_MatLook.x : 12.0;
    float lineW      = hasLook ? _MM_MatLook.y : 0.07;
    float freshW     = hasLook ? _MM_MatLook.z : 1.0;

    float s = origin.w != 0 ? abs(origin.w) : 1.0;
    cell *= s; band *= s; jitter *= s; freshW *= s;

    float4x4 M;
    if (origin.w > 0)
    {
        // Viewmodel: espacio de la cámara (las celdas no "resbalan" al andar) y celdas pequeñas
        M = UNITY_MATRIX_V;
    }
    else
    {
        // Espacio del nivel (si no hay LevelSpace, el mundo tal cual)
        M = _MM_LevelMatrix;
        if (M._m33 == 0) M = float4x4(1,0,0,0, 0,1,0,0, 0,0,1,0, 0,0,0,1);
    }
    float3 n = normalize(mul((float3x3)M, worldNormal));
    // Un pelín hacia dentro de la superficie: las caras que caen justo en el borde de una
    // celda (piezas del kit alineadas a la rejilla) eligen siempre la misma celda
    float3 p = mul(M, float4(worldPos, 1)).xyz - n * (cell * 0.02);
    float3 o = mul(M, float4(origin.xyz, 1)).xyz;

    float3 g = p / cell;
    float3 c = floor(g);
    float3 f = frac(g);
    float rnd = MM_MatHash31(c);
    float d = distance((c + 0.5) * cell, o);
    float inside = radius - jitter * rnd - d;     // >0 = dentro de la esfera
    if (inside < 0) { alpha = 0; return; }

    // Distancia al borde de la celda, medida sobre la cara (se ignora el eje de la normal)
    float3 e = min(f, 1 - f);
    float3 an = abs(n);
    float border = (an.x >= an.y && an.x >= an.z) ? min(e.y, e.z)
                 : (an.y >= an.z ? min(e.x, e.z) : min(e.x, e.y));
    float isLine = step(border, lineW);

    if (inside < band)
    {
        // Frente que carga: solo el contorno, y parpadea
        float fl = MM_MatHash31(c + floor(_Time.y * flickSpeed) * 17.0);
        if (fl < flick || isLine < 0.5) { alpha = 0; return; }
        wire = 1;
        return;
    }
    // Recién cargado: la rejilla se va borrando
    float fresh = 1 - saturate((inside - band) / max(freshW, 0.001));
    wire = isLine * fresh * 0.7;
}

float3 MM_MatWireColor(float3 modeColor, float colorAmount)
{
    float3 wc = _MM_MatWireColor.a > 0.5 ? _MM_MatWireColor.rgb : float3(0.15, 0.15, 0.18);
    // Mismo tinte que el resto del mundo: gris × color del modo
    float grey = dot(wc, float3(0.299, 0.587, 0.114));
    return lerp(grey.xxx, grey * modeColor, saturate(colorAmount));
}

// ---- Versión para el nodo Custom Function de Shader Graph ----
// Type = File, Source = este archivo, Name = MM_Materialize
// Entradas: Color (V3), WorldPos (V3), WorldNormal (V3), Origin (V4), Radius (Float), ModeColor (V3), ColorAmount (Float)
// Salidas:  OutColor (V3), Alpha (Float)  -> Alpha al bloque Alpha (con Alpha Clipping activado, umbral 0,5)
void MM_Materialize_float(float3 Color, float3 WorldPos, float3 WorldNormal, float4 Origin, float Radius,
                          float3 ModeColor, float ColorAmount, out float3 OutColor, out float Alpha)
{
    float a, w;
    MM_MaterializeCore(WorldPos, WorldNormal, Origin, Radius, a, w);
    OutColor = lerp(Color, MM_MatWireColor(ModeColor, ColorAmount), w);
    Alpha = a;
}

void MM_Materialize_half(half3 Color, half3 WorldPos, half3 WorldNormal, half4 Origin, half Radius,
                         half3 ModeColor, half ColorAmount, out half3 OutColor, out half Alpha)
{
    float3 oc; float oa;
    MM_Materialize_float(Color, WorldPos, WorldNormal, Origin, Radius, ModeColor, ColorAmount, oc, oa);
    OutColor = (half3)oc; Alpha = (half)oa;
}

#endif
