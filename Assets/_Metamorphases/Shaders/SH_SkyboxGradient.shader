// Fondo "infinito" de la simulación: blanco arriba y en el horizonte, vacío abajo.
// Uso: material con este shader en Window > Rendering > Lighting > Environment > Skybox Material.
// (Los skybox no se pueden hacer bien con Shader Graph en URP; por eso este va en código.)
//
// v2 (30/11): los colores YA NO se tocan en el material. Los manda el componente
// SimulationFog de la escena, que es el mismo que usa la niebla. Así cielo y niebla
// son siempre idénticos y las paredes se funden con el fondo sin que se note el corte.
// El tinte del modo llega por _MM_ModeColor y _MM_ColorAmount (WorldColorController).
Shader "Metamorphases/SkyboxGradient"
{
    Properties { }   // vacío a propósito: todo llega de SimulationFog
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "MM_SimFog.hlsl"

            // Globales del modo (NO van en Properties, para que el material no las tape)
            half4 _MM_ModeColor;
            float _MM_ColorAmount;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert (Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.dir = i.positionOS.xyz;   // en un skybox, la posición = la dirección de la mirada
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                return half4(MM_SkyColor(i.dir, _MM_ModeColor.rgb, _MM_ColorAmount), 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
