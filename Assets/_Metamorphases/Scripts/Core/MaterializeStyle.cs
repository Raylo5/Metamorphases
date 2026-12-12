using UnityEngine;

// Estilo del efecto "renderizarse" (MM_Materialize.hlsl) para TODA la escena.
// Va en _GameManagers (uno por escena). Sin él se usan los valores por defecto (los mismos de aquí).
// Como en Blueprints: "Set Global Scalar/Vector Parameter" en una Material Parameter Collection.
[ExecuteAlways]
public class MaterializeStyle : MonoBehaviour
{
    [Tooltip("Tamaño de cada celda (m). Más grande = más 'pixel'")]
    public float cellSize = 0.5f;
    [Tooltip("Ancho del frente que carga (m): la franja donde solo se ve el contorno parpadeando")]
    public float band = 1.5f;
    [Tooltip("Desorden del frente (m). 0 = esfera perfecta")]
    public float jitter = 0.6f;
    [Range(0f, 1f)] [Tooltip("Cuántas celdas del frente parpadean apagadas")]
    public float flicker = 0.35f;
    public float flickerSpeed = 12f;
    [Range(0.01f, 0.5f)] [Tooltip("Grosor de las líneas de las celdas")]
    public float lineWidth = 0.07f;
    [Tooltip("Ancho (m) de la rejilla que queda un momento detrás del frente")]
    public float freshWidth = 1f;
    [Tooltip("Color del contorno que carga (se tiñe con el color del modo)")]
    public Color wireColor = new Color(0.15f, 0.15f, 0.18f, 1f);

    // Lo leen Materializer y MaterializeGroup para saber cuánto tiene que crecer la esfera
    public static float Extra { get; private set; } = 0.5f + 1.5f + 0.6f;

    static readonly int StyleID = Shader.PropertyToID("_MM_MatStyle");
    static readonly int LookID = Shader.PropertyToID("_MM_MatLook");
    static readonly int WireID = Shader.PropertyToID("_MM_MatWireColor");

    void OnEnable() => Push();
    void OnValidate() => Push();

    void OnDisable()
    {
        Shader.SetGlobalVector(StyleID, Vector4.zero);
        Shader.SetGlobalVector(LookID, Vector4.zero);
        Shader.SetGlobalVector(WireID, Vector4.zero);
        Extra = 0.5f + 1.5f + 0.6f;
    }

    void Push()
    {
        cellSize = Mathf.Max(0.05f, cellSize);
        Shader.SetGlobalVector(StyleID, new Vector4(cellSize, Mathf.Max(0.01f, band), Mathf.Max(0f, jitter), flicker));
        Shader.SetGlobalVector(LookID, new Vector4(flickerSpeed, lineWidth, Mathf.Max(0.01f, freshWidth), 1f));
        Shader.SetGlobalVector(WireID, new Vector4(wireColor.r, wireColor.g, wireColor.b, 1f));
        Extra = cellSize + band + jitter;
    }
}
