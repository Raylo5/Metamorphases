// Suelo de la simulación que se "renderiza" alrededor del jugador (inicio del tutorial).
//
// El suelo está dividido en baldosas (Tile Size). Cada baldosa mira a qué distancia está
// del jugador (_MM_PlayerPos, lo manda PlayerPositionBroadcaster):
//   - cerca               -> baldosa sólida (blanca, con una rejilla fina)
//   - en el borde         -> solo el contorno de la baldosa, parpadeando ("cargando")
//   - lejos               -> no existe (se ve el cielo / el vacío)
// Cada baldosa tiene un pequeño desfase aleatorio, así el borde no es un círculo perfecto
// sino una "escalera" de píxeles que va apareciendo.
//
// El radio lo controla el script RevealFloor (para que el suelo "arranque" al empezar
// y se "apague" al entrar en el edificio). Lleva la misma niebla y tinte que SG_MonoWorld.
Shader "Metamorphases/RevealFloor"
{
    Properties
    {
        [Header(Colores)]
        _BaseColor ("Baldosa", Color) = (1, 1, 1, 1)
        _GridColor ("Rejilla", Color) = (0.82, 0.82, 0.84, 1)
        _ScanColor ("Borde que carga", Color) = (0.15, 0.15, 0.18, 1)
        [Header(Baldosas)]
        _TileSize ("Tamaño de baldosa (m)", Float) = 2
        _GridWidth ("Grosor de la rejilla (0-0.5)", Range(0, 0.5)) = 0.03
        _ScanWidth ("Grosor del borde que carga (0-0.5)", Range(0, 0.5)) = 0.06
        [Header(Aparicion)]
        _Radius ("Radio visible (m) [lo pone RevealFloor]", Float) = 14
        _WireBand ("Ancho de la franja que carga (m)", Float) = 3
        _Jitter ("Desorden del borde (0-1)", Range(0, 1)) = 0.3
        _FlickerSpeed ("Velocidad del parpadeo", Float) = 10
        _FlickerAmount ("Cuántas baldosas parpadean apagadas (0-1)", Range(0, 1)) = 0.35
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "MM_SimFog.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor, _GridColor, _ScanColor;
        float _TileSize, _GridWidth, _ScanWidth;
        float _Radius, _WireBand, _Jitter, _FlickerSpeed, _FlickerAmount;
    CBUFFER_END

    // Globales
    float4 _MM_PlayerPos;      // PlayerPositionBroadcaster
    half4 _MM_ModeColor;       // WorldColorController
    float _MM_ColorAmount;

    struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float3 positionWS : TEXCOORD0;
        float3 normalWS   : TEXCOORD1;
    };

    Varyings Vert (Attributes i)
    {
        Varyings o;
        o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
        o.positionCS = TransformWorldToHClip(o.positionWS);
        o.normalWS = TransformObjectToWorldNormal(i.normalOS);
        return o;
    }

    // Número "aleatorio" fijo por baldosa (0-1)
    float Hash21(float2 p)
    {
        p = frac(p * float2(123.34, 456.21));
        p += dot(p, p + 45.32);
        return frac(p.x * p.y);
    }

    // Decide qué es este píxel. Devuelve: 0 = no existe (se recorta), 1 = sólido, 2 = borde que carga.
    // borderDist: distancia al borde de la baldosa (0 en el borde, 0.5 en el centro)
    int TileState (float3 positionWS, out float borderDist)
    {
        float2 tileUV = positionWS.xz / max(_TileSize, 0.01);
        float2 cell = floor(tileUV);
        float2 local = frac(tileUV);
        borderDist = min(min(local.x, 1 - local.x), min(local.y, 1 - local.y));

        float rnd = Hash21(cell);
        float2 center = (cell + 0.5) * _TileSize;
        float d = distance(center, _MM_PlayerPos.xz);
        float r = _Radius * (1 - _Jitter * rnd);         // cada baldosa con su propio radio
        float inside = r - d;                            // >0 dentro

        if (_Radius <= 0.01 || inside < 0) return 0;
        if (inside >= _WireBand) return 1;

        // Franja que carga: solo el contorno, y parpadea
        float flick = Hash21(cell + floor(_Time.y * _FlickerSpeed));
        if (flick < _FlickerAmount) return 0;
        return borderDist < _ScanWidth ? 2 : 0;
    }

    // Recorte común a todos los pasos (así la profundidad y el contorno coinciden con lo que se ve)
    int ClipTile (float3 positionWS, out float borderDist)
    {
        int s = TileState(positionWS, borderDist);
        clip(s == 0 ? -1 : 1);
        return s;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        // ---- Color ----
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
                float border;
                int s = ClipTile(i.positionWS, border);

                float3 c = (s == 2) ? _ScanColor.rgb
                                    : lerp(_BaseColor.rgb, _GridColor.rgb, step(border, _GridWidth));

                // Mismo tinte que SG_MonoWorld: gris × color del modo
                float grey = dot(c, float3(0.299, 0.587, 0.114));
                c = lerp(grey.xxx, grey * _MM_ModeColor.rgb, saturate(_MM_ColorAmount));

                c = MM_ApplyFog(c, i.positionWS, _WorldSpaceCameraPos, _MM_ModeColor.rgb, _MM_ColorAmount);
                return half4(c, 1);
            }
            ENDHLSL
        }

        // ---- Profundidad (la usa el contorno) ----
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepth
            half FragDepth (Varyings i) : SV_Target
            {
                float border; ClipTile(i.positionWS, border);
                return i.positionCS.z;
            }
            ENDHLSL
        }

        // ---- Normales (las usa el contorno) ----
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
                float border; ClipTile(i.positionWS, border);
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
