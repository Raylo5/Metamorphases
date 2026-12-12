// MM_Triplanar.hlsl — Metamorphases
// Textura proyectada desde el mundo (sin UVs): una textura para las caras que miran
// hacia arriba (suelo), otra para los lados (pared) y otra para las que miran hacia abajo (techo).
// Se usa en SG_MonoWorld con un nodo Custom Function (Type = File, Name = MM_Triplanar3).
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

void MM_Triplanar3_float(UnityTexture2D WallTex, UnityTexture2D FloorTex, UnityTexture2D CeilTex,
                         UnitySamplerState SS, float3 WorldPos, float3 WorldNormal, float TileSize,
                         out float4 Out)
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

    // Se leen todas y luego se elige (leer dentro de un "if" da problemas con los mipmaps)
    float4 wallX = WallTex.Sample(SS, uvX);
    float4 wallZ = WallTex.Sample(SS, uvZ);
    float4 flo   = FloorTex.Sample(SS, uvY);
    float4 ceil  = CeilTex.Sample(SS, uvY);

    float4 col = (a.x > a.z) ? wallX : wallZ;
    col = (n.y >  0.5) ? flo  : col;   // cara hacia arriba (incluye chaflanes de 45°)
    col = (n.y < -0.5) ? ceil : col;   // cara hacia abajo
    Out = col;
}
#endif
