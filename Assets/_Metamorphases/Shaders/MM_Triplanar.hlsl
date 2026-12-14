// MM_Triplanar.hlsl — Metamorphases
// Textura proyectada desde el mundo (sin UVs): una textura para las caras que miran
// hacia arriba (suelo), otra para los lados (pared) y otra para las que miran hacia abajo (techo).
// Se usa en SG_MonoWorld con un nodo Custom Function (Type = File, Name = MM_Triplanar3).
// v2 (14/12): texturas en TIRA con variantes de detalle que salen según el tamaño de la cara (ver abajo).
//
// "Espacio del nivel": si en la escena hay un LevelSpace (en TutorialRoot), la textura se
// pega al edificio aunque TutorialIntro lo gire o lo mueva. Sin LevelSpace, usa el mundo.
#ifndef MM_TRIPLANAR_INCLUDED
#define MM_TRIPLANAR_INCLUDED

// global, la pone LevelSpace.cs (mundo -> espacio del nivel). Compartida con MM_Materialize.hlsl
#ifndef MM_LEVELMATRIX_DECLARED
#define MM_LEVELMATRIX_DECLARED
float4x4 _MM_LevelMatrix;
#endif

// ---------- Detalles (14/12) ----------
// Una textura puede ser una TIRA vertical: arriba la baldosa base y debajo N variantes de detalle
// (64 x 64·(1+N)). El número de variantes se deduce del tamaño (alto / ancho - 1): una textura
// cuadrada normal = sin detalles (se ve igual que siempre).
// Cada baldosa de la superficie decide al azar (pero siempre igual) si es base o un detalle.
// La probabilidad depende del TAMAÑO de la cara del modelo: en una pared pequeña no sale nada
// y en una grande salen algunos.
//   Detail.x = probabilidad máxima (0-1) · Detail.y = tamaño (m) por debajo del cual no hay detalles
//   Detail.z = tamaño (m) a partir del cual la probabilidad es la máxima

float MM_Hash31(float3 p)
{
    p = frac(p * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return frac((p.x + p.y) * p.z);
}

float4 MM_SampleStrip(UnityTexture2D tex, UnitySamplerState ss, float2 uv, float faceId, float chance)
{
    float rows = max(round(tex.texelSize.w / max(tex.texelSize.z, 1.0)), 1.0);   // alto / ancho
    float details = rows - 1.0;
    float2 dx = ddx(uv), dy = ddy(uv);
    if (details < 0.5)
        return tex.SampleGrad(ss, uv, dx, dy);                                   // textura normal

    float2 cell = floor(uv);
    float h = MM_Hash31(float3(cell, faceId));
    float row = 0.0;                                                             // 0 = base
    if (h < chance)
        row = 1.0 + floor(MM_Hash31(float3(cell + 17.0, faceId + 3.0)) * details);
    // Fila 0 = la de ARRIBA de la imagen (v alto en Unity)
    float2 a = float2(uv.x, (frac(uv.y) + (details - row)) / rows);
    float2 s = float2(1.0, 1.0 / rows);
    return tex.SampleGrad(ss, a, dx * s, dy * s);
}

// Tamaño de la cara (m): el lado más corto de la cara del modelo (con sus límites en el mundo)
float MM_FaceSize(float3 nLevel, float4x4 M)
{
    float3 bmin = unity_RendererBounds_Min.xyz, bmax = unity_RendererBounds_Max.xyz;
    float3 sz = bmax - bmin;
    if (dot(sz, sz) < 1e-6) return 1000.0;                // sin datos de límites: como si fuera enorme
    float3x3 R = (float3x3)M;
    float3 szL = float3(dot(abs(R[0]), sz), dot(abs(R[1]), sz), dot(abs(R[2]), sz));
    float3 a = abs(nLevel);
    if (a.y > 0.5) return min(szL.x, szL.z);              // suelo / techo
    return (a.x > a.z) ? min(szL.z, szL.y) : min(szL.x, szL.y);
}

void MM_Triplanar3_float(UnityTexture2D WallTex, UnityTexture2D FloorTex, UnityTexture2D CeilTex,
                         UnitySamplerState SS, float3 WorldPos, float3 WorldNormal, float TileSize,
                         float4 Detail, out float4 Out)
{
    // Sin LevelSpace en la escena la matriz llega a 0: entonces se usa el mundo tal cual
    float4x4 M = _MM_LevelMatrix;
    if (M._m33 == 0) M = float4x4(1,0,0,0, 0,1,0,0, 0,0,1,0, 0,0,0,1);

    float3 p = mul(M, float4(WorldPos, 1)).xyz / max(TileSize, 0.001);
    float3 n = normalize(mul((float3x3)M, WorldNormal));
    float3 a = abs(n);

    // Paredes: la que mira a X usa (Z, Y); la que mira a Z usa (X, Y).
    // El signo evita que la textura salga en espejo en las caras opuestas.
    float2 uvX = float2(-p.z * (n.x >= 0 ? 1 : -1), p.y);
    float2 uvZ = float2( p.x * (n.z >= 0 ? 1 : -1), p.y);
    float2 uvY = p.xz;

    // Probabilidad de detalle según el tamaño de la cara
    float size = MM_FaceSize(n, M);
    float chance = Detail.x * saturate((size - Detail.y) / max(Detail.z - Detail.y, 0.01));

    // Cada orientación de cara tiene su propio "dado" (si no, las paredes opuestas serían iguales)
    float idX = n.x >= 0 ? 1 : 2, idZ = n.z >= 0 ? 3 : 4;

    // Se leen todas y luego se elige (leer dentro de un "if" da problemas con los mipmaps)
    float4 wallX = MM_SampleStrip(WallTex, SS, uvX, idX, chance);
    float4 wallZ = MM_SampleStrip(WallTex, SS, uvZ, idZ, chance);
    float4 flo   = MM_SampleStrip(FloorTex, SS, uvY, 5, chance);
    float4 ceil  = MM_SampleStrip(CeilTex, SS, uvY, 6, chance);

    float4 col = (a.x > a.z) ? wallX : wallZ;
    col = (n.y >  0.5) ? flo  : col;   // cara hacia arriba (incluye chaflanes de 45°)
    col = (n.y < -0.5) ? ceil : col;   // cara hacia abajo
    Out = col;
}
#endif
