// Elementos de color del mundo (muro azul, interruptor rojo, bloque amarillo, dianas...)
// con el efecto de "renderizarse" (MM_Materialize.hlsl).
// Color plano sin luz (como URP/Unlit) + niebla de la simulación. NO se tiñe con el modo:
// un muro azul es azul siempre (es justo lo que enseña al jugador qué arma usar).
//
// Uso: material nuevo (p. ej. M_ElementWorld_Blue) con este shader para los elementos de la ESCENA.
// No cambies los M_Element_* del viewmodel (brazos y armas): esos siguen en URP/Unlit.
// _RevealOrigin / _RevealRadius los pone Materializer.cs; por defecto el objeto se ve entero.
Shader "Metamorphases/ElementMaterialize"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0, 0.04, 0.77, 1)
        [NoScaleOffset] _BaseMap ("Textura (opcional)", 2D) = "white" {}
        _WireColor ("Contorno al renderizarse", Color) = (0.05, 0.05, 0.08, 1)
        [Toggle] _UseFog ("Niebla de la simulación", Float) = 1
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
        float _UseFog;
        float4 _RevealOrigin;
        float _RevealRadius;
    CBUFFER_END

    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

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
                float3 c = _BaseColor.rgb * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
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
