using UnityEngine;

// Menú principal · Controla la pantalla dividida en 3 colores que giran (SH_MenuColorSplit).
// Manda a los shaders unos valores GLOBALES:
//   _MM_SplitAmount  -> 0 = apagado, 1 = encendido (entra con un fundido al abrir el menú)
//   _MM_SplitAngle   -> cuánto ha girado (en vueltas). Lo suma cada frame: Speed × tiempo
//   _MM_SplitCenter  -> centro del giro en pantalla (0-1)
//   _MM_SplitColorA/B/C -> los 3 colores (se leen de los ModeData si los pones)
// Al salir de la escena (o desactivarlo) vuelve a poner _MM_SplitAmount = 0, así el tutorial
// no se ve dividido.
// Boost(): acelera el giro de golpe (para "Iniciar": los colores se aceleran y se funden en el
// blanco del fundido). Conéctalo al evento On Start Game de MainMenu.
// Va en cualquier objeto de SC_MainMenu (por ejemplo en MainMenu).
[ExecuteAlways]
public class MenuColorSplit : MonoBehaviour
{
    [Header("Colores (si pones los ModeData, se usan sus colores)")]
    public ModeData blueData;
    public ModeData redData;
    public ModeData yellowData;
    public Color blue = new Color(0.25f, 0.45f, 1f);
    public Color red = new Color(1f, 0.25f, 0.25f);
    public Color yellow = new Color(1f, 0.85f, 0.2f);

    [Header("Giro")]
    [Tooltip("Segundos que tarda en dar una vuelta entera (más alto = más lento)")]
    public float secondsPerTurn = 24f;
    [Tooltip("Al revés de las agujas del reloj")]
    public bool counterClockwise = false;
    [Tooltip("Centro del giro en pantalla (0,0 = abajo izquierda · 0.5,0.5 = centro)")]
    public Vector2 center = new Vector2(0.5f, 0.5f);

    [Header("Entrada")]
    [Tooltip("Segundos que tarda el color en aparecer al abrir el menú")]
    public float fadeInTime = 1.5f;
    [Tooltip("Espera antes de que aparezca el color (el menú empieza en B/N)")]
    public float fadeInDelay = 0.3f;

    [Header("Boost (al pulsar Iniciar)")]
    [Tooltip("Cuántas veces más rápido gira al final del boost")]
    public float boostMultiplier = 12f;
    [Tooltip("Segundos que tarda en llegar a esa velocidad (≈ el fundido de salida de SceneFlow)")]
    public float boostRampTime = 0.6f;

    [Header("Editor")]
    [Tooltip("Ver el efecto en la ventana Scene/Game sin darle a Play")]
    public bool previewInEditor = true;

    static readonly int AmountID = Shader.PropertyToID("_MM_SplitAmount");
    static readonly int AngleID = Shader.PropertyToID("_MM_SplitAngle");
    static readonly int CenterID = Shader.PropertyToID("_MM_SplitCenter");
    static readonly int ColorAID = Shader.PropertyToID("_MM_SplitColorA");
    static readonly int ColorBID = Shader.PropertyToID("_MM_SplitColorB");
    static readonly int ColorCID = Shader.PropertyToID("_MM_SplitColorC");

    float angle;        // vueltas acumuladas
    float amount;       // 0..1
    float timeAlive;
    float boostT = -1f; // >= 0 = haciendo el boost

    void OnEnable()
    {
        timeAlive = 0f;
        amount = Application.isPlaying ? 0f : 1f;
        boostT = -1f;
        Push();
    }

    void Update()
    {
        if (!Application.isPlaying)
        {
            // Editor: vista previa quieta (o apagada)
            amount = previewInEditor ? 1f : 0f;
            Push();
            return;
        }

        // Tiempo "unscaled": funciona aunque alguien deje timeScale a 0
        float dt = Time.unscaledDeltaTime;
        timeAlive += dt;

        // Entrada: Timeline de 0 a 1 tras la espera
        amount = Mathf.SmoothStep(0f, 1f, (timeAlive - fadeInDelay) / Mathf.Max(fadeInTime, 0.01f));

        // Velocidad (vueltas por segundo), multiplicada durante el boost
        float speed = 1f / Mathf.Max(secondsPerTurn, 0.1f);
        if (boostT >= 0f)
        {
            boostT += dt;
            float k = Mathf.Clamp01(boostT / Mathf.Max(boostRampTime, 0.01f));
            speed *= Mathf.Lerp(1f, boostMultiplier, k * k);   // acelera cada vez más
            amount = 1f;
        }

        angle += speed * dt * (counterClockwise ? -1f : 1f);
        angle = Mathf.Repeat(angle, 1000f);   // que el número no crezca sin fin
        Push();
    }

    /// Acelera el giro (conéctalo a MainMenu > On Start Game).
    public void Boost()
    {
        if (boostT < 0f) boostT = 0f;
    }

    void Push()
    {
        Shader.SetGlobalFloat(AmountID, amount);
        Shader.SetGlobalFloat(AngleID, angle);
        Shader.SetGlobalVector(CenterID, new Vector4(center.x, center.y, 0f, 0f));
        Shader.SetGlobalColor(ColorAID, blueData != null ? blueData.worldColor : blue);
        Shader.SetGlobalColor(ColorBID, redData != null ? redData.worldColor : red);
        Shader.SetGlobalColor(ColorCID, yellowData != null ? yellowData.worldColor : yellow);
    }

    void OnDisable()
    {
        // Muy importante: fuera del menú, el efecto apagado
        Shader.SetGlobalFloat(AmountID, 0f);
    }
}
