using System.Collections;
using UnityEngine;

// Niebla + cielo de la simulación (30/11).
// UN solo sitio donde se decide cómo es el fondo infinito. Manda los valores como GLOBALES
// a todos los shaders que incluyen MM_SimFog.hlsl:
//   - SG_MonoWorld (nodo Custom Function)  -> las paredes y el suelo se funden con el cielo
//   - SH_SkyboxGradient                    -> el cielo
//   - SH_OutlineFullscreen                 -> las líneas también se desvanecen
// Como todos leen lo mismo, la niebla tiene SIEMPRE el color exacto del cielo que hay detrás.
//
// Sustituye a la niebla de Unity (Lighting > Environment > Fog), que se apaga sola.
// Funciona también en el editor (sin darle a Play), para poder ajustarla mirando la escena.
[ExecuteAlways]
public class SimulationFog : MonoBehaviour
{
    [Header("Cielo")]
    public Color skyTop = Color.white;
    public Color skyHorizon = new Color(0.94f, 0.94f, 0.94f);
    public Color skyBottom = new Color(0.04f, 0.04f, 0.05f);
    [Tooltip("Altura del horizonte (negativo = más abajo)")]
    [Range(-0.5f, 0.5f)] public float horizonHeight = -0.05f;
    [Tooltip("Suavidad del degradado hacia arriba")]
    [Range(0.01f, 1f)] public float blendUp = 0.4f;
    [Tooltip("Suavidad del degradado hacia abajo")]
    [Range(0.01f, 1f)] public float blendDown = 0.25f;
    [Tooltip("0 = abajo también es blanco (inicio del tutorial). 1 = vacío oscuro.")]
    [Range(0f, 1f)] public float voidAmount = 1f;

    [Header("Tinte del modo")]
    [Tooltip("1 = el cielo se tiñe igual que el mundo (recomendado). Más bajo = más pálido/gris")]
    [Range(0f, 1f)] public float skyTintStrength = 1f;
    [Tooltip("Cuánto se tiñe el vacío oscuro de abajo")]
    [Range(0f, 1f)] public float voidTintStrength = 0.5f;

    [Header("Niebla por distancia (metros desde la cámara)")]
    public float fogStart = 15f;
    public float fogEnd = 70f;

    [Header("Niebla hacia arriba (metros POR ENCIMA de la cámara)")]
    [Tooltip("Lo que está más arriba que esto empieza a fundirse con el cielo")]
    public float heightFogStart = 12f;
    [Tooltip("Lo que está más arriba que esto ya no se ve (las paredes deben subir más)")]
    public float heightFogEnd = 45f;

    [Header("Niebla hacia el vacío (metros POR DEBAJO de la cámara, en negativo)")]
    [Tooltip("Lo que está más abajo que esto empieza a perderse en el vacío")]
    public float depthFogStart = -6f;
    [Tooltip("Lo que está más abajo que esto ya no se ve")]
    public float depthFogEnd = -40f;

    [Header("Solo en el EDITOR (para construir) · no afecta al Play")]
    [Tooltip("Marcado: fuera de Play se usan estos valores (ves lejos y sin vacío). " +
             "Al darle a Play se usan los de arriba, como siempre")]
    public bool editorPreview = true;
    public float editorFogStart = 60f;
    public float editorFogEnd = 400f;
    public float editorHeightFogEnd = 200f;
    [Range(0f, 1f)] public float editorVoidAmount = 1f;

    static readonly int TopID = Shader.PropertyToID("_MM_SkyTop");
    static readonly int HorizonID = Shader.PropertyToID("_MM_SkyHorizon");
    static readonly int BottomID = Shader.PropertyToID("_MM_SkyBottom");
    static readonly int ShapeID = Shader.PropertyToID("_MM_SkyShape");
    static readonly int TintID = Shader.PropertyToID("_MM_SkyTint");
    static readonly int DistID = Shader.PropertyToID("_MM_FogDistance");
    static readonly int HeightID = Shader.PropertyToID("_MM_FogHeight");

    Coroutine voidRoutine, distRoutine;

    void OnEnable()
    {
        if (RenderSettings.fog)
        {
            RenderSettings.fog = false;   // la niebla de Unity sobra (y no coincide con el cielo)
            Debug.Log("SimulationFog: he apagado la niebla de Unity (Lighting > Fog). Ahora la niebla la hace SimulationFog.");
        }
        Push();
    }

    void OnValidate() => Push();   // al tocar un valor en el Inspector

    void Update()
    {
        // En Play se manda cada frame (por si otro script cambia valores, p. ej. FadeVoid)
        if (Application.isPlaying) Push();
    }

    void OnDisable()
    {
        // Sin este componente los shaders vuelven a "sin niebla, cielo blanco"
        Shader.SetGlobalVector(DistID, Vector4.zero);
    }

    void Push()
    {
        bool preview = editorPreview && !Application.isPlaying;
        float fs = preview ? editorFogStart : fogStart;
        float fe = preview ? editorFogEnd : fogEnd;
        float hs = preview ? Mathf.Min(heightFogStart, editorHeightFogEnd - 1f) : heightFogStart;
        float he = preview ? editorHeightFogEnd : heightFogEnd;
        float va = preview ? editorVoidAmount : voidAmount;

        Shader.SetGlobalColor(TopID, skyTop);
        Shader.SetGlobalColor(HorizonID, skyHorizon);
        Shader.SetGlobalColor(BottomID, skyBottom);
        Shader.SetGlobalVector(ShapeID, new Vector4(horizonHeight, blendUp, blendDown, va));
        Shader.SetGlobalVector(TintID, new Vector4(skyTintStrength, voidTintStrength, 0, 0));
        Shader.SetGlobalVector(DistID, new Vector4(fs, Mathf.Max(fe, fs + 0.01f), 1f, 0));
        Shader.SetGlobalVector(HeightID, new Vector4(
            hs, Mathf.Max(he, hs + 0.01f),
            depthFogStart, Mathf.Min(depthFogEnd, depthFogStart - 0.01f)));
    }

    // ---------- Para usar desde otros scripts o desde eventos (UnityEvent) ----------

    /// Abre (1) o cierra (0) el vacío oscuro de abajo poco a poco.
    public void FadeVoid(float target, float seconds)
    {
        if (voidRoutine != null) StopCoroutine(voidRoutine);
        voidRoutine = StartCoroutine(Animate(v => voidAmount = v, voidAmount, target, seconds));
    }

    /// Versión de 1 parámetro para enchufarla en un UnityEvent (tarda 3 s).
    public void FadeVoid(float target) => FadeVoid(target, 3f);

    /// Cambia hasta dónde se ve (por ejemplo, más cerrado al empezar y más abierto en el edificio).
    public void FadeDistance(float newStart, float newEnd, float seconds)
    {
        if (distRoutine != null) StopCoroutine(distRoutine);
        float s0 = fogStart, e0 = fogEnd;
        distRoutine = StartCoroutine(Animate(t =>
        {
            fogStart = Mathf.Lerp(s0, newStart, t);
            fogEnd = Mathf.Lerp(e0, newEnd, t);
        }, 0f, 1f, seconds));
    }

    IEnumerator Animate(System.Action<float> set, float from, float to, float seconds)
    {
        for (float t = 0; t < seconds; t += Time.deltaTime)
        {
            set(Mathf.Lerp(from, to, Mathf.SmoothStep(0, 1, t / seconds)));
            yield return null;
        }
        set(to);
    }
}
