using UnityEngine;
using UnityEngine.Events;

// T041 · Onda de cambio de color.
// Cada vez que cambia el modo, sale una esfera desde el jugador que crece y va tiñendo el mundo:
// dentro el color nuevo, fuera el de antes, y en el borde una línea brillante.
// Manda a los shaders (MM_ColorWave.hlsl, dentro de SG_MonoWorld) estos globales:
//   _MM_WaveCenter  -> centro (xyz) y si está activa (w)
//   _MM_WaveParams  -> radio actual, suavidad, grosor de la línea, brillo de la línea
//   _MM_WaveFrom    -> color y cantidad de ANTES
//   _MM_WaveTo      -> color y cantidad NUEVOS
// La primera vez que se consigue un color, la onda tarda lo mismo que la transición lenta
// de WorldColorController (First Reveal Seconds): es el momento importante.
// No sustituye a WorldColorController: el cielo, la niebla y el contorno siguen con él.
// Va en el mismo objeto que WorldColorController (_GameManagers).
public class ColorWave : MonoBehaviour
{
    [Header("Origen")]
    [Tooltip("De dónde sale la onda. Vacío = la cámara principal (el jugador)")]
    public Transform origin;
    [Tooltip("Baja el centro estos metros respecto al origen (la cámara está a la altura de los ojos)")]
    public float heightOffset = 0.8f;

    [Header("Onda normal (cambio con la rueda)")]
    [Tooltip("Segundos que tarda la onda en llegar al final")]
    public float duration = 0.8f;
    [Tooltip("Radio final (m). 0 = automático: donde la niebla ya lo tapa todo")]
    public float maxRadius = 0f;

    [Header("Primera vez que se consigue un color")]
    [Tooltip("La primera vez, la onda va más despacio (como la transición de WorldColorController)")]
    public bool slowFirstReveal = true;
    [Tooltip("Si hay WorldColorController, se usa su First Reveal Seconds en vez de este valor")]
    public float firstRevealDuration = 3f;
    [Tooltip("Brillo de la línea la primera vez (más vistoso)")]
    public float firstRevealRingBrightness = 3f;

    [Header("Aspecto")]
    [Tooltip("Metros de transición suave entre el color de antes y el nuevo")]
    public float edgeSoftness = 1.5f;
    [Tooltip("Grosor de la línea brillante del frente (m)")]
    public float ringWidth = 0.6f;
    [Tooltip("Brillo de la línea (0 = sin línea)")]
    public float ringBrightness = 1.5f;
    [Tooltip("Forma del avance: rápido al principio y frena al final")]
    public AnimationCurve radiusCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 3f), new Keyframe(1f, 1f, 0f, 0f));

    [Header("Eventos (sonido, temblor de cámara...)")]
    public UnityEvent<ColorMode> onWaveStarted;
    public UnityEvent onWaveFinished;

    static readonly int CenterID = Shader.PropertyToID("_MM_WaveCenter");
    static readonly int ParamsID = Shader.PropertyToID("_MM_WaveParams");
    static readonly int FromID = Shader.PropertyToID("_MM_WaveFrom");
    static readonly int ToID = Shader.PropertyToID("_MM_WaveTo");
    static readonly int FogDistanceID = Shader.PropertyToID("_MM_FogDistance");

    WorldColorController worldColor;
    ColorMode pendingFirst = ColorMode.None;

    float t = -1f;            // >= 0 = onda en marcha
    float waveDuration, waveRadius, waveRing;
    Vector3 center;
    Color lastColor = Color.white;   // último color de modo (para volver a B/N sin cambiar de tono)
    Color shownColor = Color.white;  // lo que se ve ahora (color y cantidad)
    float shownAmount;

    void Start()
    {
        worldColor = FindFirstObjectByType<WorldColorController>();
        ModeManager mm = ModeManager.Instance;
        if (mm == null) { Debug.LogWarning("ColorWave: no hay ModeManager en la escena."); return; }
        mm.onModeChanged.AddListener(OnModeChanged);
        mm.onModeUnlocked.AddListener(OnModeUnlocked);

        // Estado inicial (por si se empieza ya con color, p. ej. Debug Unlock All)
        ModeData d = mm.GetData(mm.CurrentMode);
        if (mm.CurrentMode != ColorMode.None && d != null)
        { shownColor = lastColor = d.worldColor; shownAmount = 1f; }
        Deactivate();
    }

    void OnDestroy()
    {
        if (ModeManager.Instance != null)
        {
            ModeManager.Instance.onModeChanged.RemoveListener(OnModeChanged);
            ModeManager.Instance.onModeUnlocked.RemoveListener(OnModeUnlocked);
        }
    }

    void OnDisable() => Deactivate();

    // Unlock llega justo antes que el cambio de modo: así sabemos que es la primera vez
    void OnModeUnlocked(ColorMode mode) => pendingFirst = mode;

    void OnModeChanged(ColorMode mode)
    {
        // DE: lo que se ve ahora (el destino de la onda anterior)
        Color fromColor = shownColor;
        float fromAmount = shownAmount;

        // A: el color del modo nuevo (o B/N con el último tono si es None)
        ModeData data = ModeManager.Instance.GetData(mode);
        Color toColor;
        float toAmount;
        if (mode == ColorMode.None || data == null) { toColor = lastColor; toAmount = 0f; }
        else { toColor = data.worldColor; toAmount = 1f; lastColor = toColor; }
        if (fromAmount < 0.01f) fromColor = toColor;   // desde B/N: sin mezcla de tonos rara
        shownColor = toColor;
        shownAmount = toAmount;

        bool first = slowFirstReveal && mode != ColorMode.None && mode == pendingFirst;
        pendingFirst = ColorMode.None;

        waveDuration = first
            ? (worldColor != null ? worldColor.firstRevealSeconds : firstRevealDuration)
            : duration;
        waveRing = first ? firstRevealRingBrightness : ringBrightness;
        waveRadius = maxRadius > 0f ? maxRadius : AutoRadius();

        Transform o = origin != null ? origin : (Camera.main != null ? Camera.main.transform : transform);
        center = o.position + Vector3.down * heightOffset;

        // SetGlobalVector no convierte el color como SetGlobalColor: se pasa a lineal a mano
        Color fromLin = ToShader(fromColor), toLin = ToShader(toColor);
        Shader.SetGlobalVector(FromID, new Vector4(fromLin.r, fromLin.g, fromLin.b, fromAmount));
        Shader.SetGlobalVector(ToID, new Vector4(toLin.r, toLin.g, toLin.b, toAmount));
        t = 0f;
        Push(0f);
        onWaveStarted?.Invoke(mode);
    }

    void Update()
    {
        if (t < 0f) return;
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / Mathf.Max(waveDuration, 0.01f));
        Push(k);
        if (k >= 1f)
        {
            Deactivate();
            onWaveFinished?.Invoke();
        }
    }

    void Push(float k)
    {
        float radius = radiusCurve.Evaluate(k) * waveRadius;
        // La línea se apaga en el último tramo (no termina de golpe)
        float ring = waveRing * (1f - k * k);
        Shader.SetGlobalVector(CenterID, new Vector4(center.x, center.y, center.z, 1f));
        Shader.SetGlobalVector(ParamsID, new Vector4(radius, edgeSoftness, ringWidth, ring));
    }

    void Deactivate()
    {
        t = -1f;
        Shader.SetGlobalVector(CenterID, Vector4.zero);   // w = 0 -> los shaders usan los globales normales
    }

    static Color ToShader(Color c) =>
        QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;

    // Radio donde la niebla ya lo tapa todo (+10 %). Sin SimulationFog: 60 m.
    float AutoRadius()
    {
        Vector4 fog = Shader.GetGlobalVector(FogDistanceID);
        return fog.z > 0.5f && fog.y > 1f ? fog.y * 1.1f : 60f;
    }
}
