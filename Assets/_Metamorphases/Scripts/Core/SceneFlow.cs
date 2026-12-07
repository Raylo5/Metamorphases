using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// T019 / T020 · Cambiar de escena (con fundido) y salir del juego.
// Antes de cargar la escena nueva deja el juego "limpio": tiempo normal, audio sin pausa,
// controles del jugador encendidos, sin checkpoint de la partida anterior y el mundo en B/N.
// Uso: SceneFlow.Load("SC_Tutorial") desde cualquier script (o desde un botón, con LoadScene).
// Si hay un SceneFlow en la escena con "Fade Group", hace fundido; si no, carga directamente.
public class SceneFlow : MonoBehaviour
{
    public static SceneFlow Instance { get; private set; }

    [Header("Fundido (opcional)")]
    [Tooltip("CanvasGroup de una Image a pantalla completa (blanca = simulación). Vacío = sin fundido")]
    public CanvasGroup fadeGroup;
    [Tooltip("Segundos del fundido al salir de la escena")]
    public float fadeOutTime = 0.6f;
    [Tooltip("Segundos del fundido al entrar en la escena")]
    public float fadeInTime = 0.8f;
    [Tooltip("Al empezar la escena, la pantalla sale del blanco")]
    public bool fadeInOnStart = true;

    public static bool IsLoading { get; private set; }

    static float defaultFixedDelta = 0.02f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void CaptureDefaults()
    {
        defaultFixedDelta = Time.fixedDeltaTime; // el valor de Project Settings > Time
        IsLoading = false;
    }

    void Awake()
    {
        Instance = this;
        IsLoading = false;
        if (fadeGroup != null)
        {
            fadeGroup.blocksRaycasts = false;
            fadeGroup.interactable = false;
            fadeGroup.alpha = fadeInOnStart ? 1f : 0f;
        }
    }

    void Start()
    {
        if (fadeGroup != null && fadeInOnStart) StartCoroutine(Fade(1f, 0f, fadeInTime));
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ---------- Para llamar desde código ----------

    public static void Load(string sceneName)
    {
        if (IsLoading) return;
        if (Instance != null) Instance.StartCoroutine(Instance.LoadRoutine(sceneName));
        else
        {
            ResetGameState();
            SceneManager.LoadScene(sceneName);
        }
    }

    public static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;   // en el editor: parar el Play
#else
        Application.Quit();
#endif
    }

    // ---------- Para botones (On Click) ----------

    public void LoadScene(string sceneName) => Load(sceneName);
    public void QuitGame() => Quit();

    // ---------- Interno ----------

    IEnumerator LoadRoutine(string sceneName)
    {
        IsLoading = true;
        if (fadeGroup != null)
        {
            fadeGroup.blocksRaycasts = true; // nadie puede pulsar nada durante el fundido
            yield return Fade(fadeGroup.alpha, 1f, fadeOutTime);
        }
        ResetGameState();
        SceneManager.LoadScene(sceneName);
    }

    IEnumerator Fade(float from, float to, float time)
    {
        // Tiempo "unscaled": funciona aunque el juego esté en pausa (timeScale = 0)
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            fadeGroup.alpha = Mathf.Lerp(from, to, t / time);
            yield return null;
        }
        fadeGroup.alpha = to;
    }

    /// Deja el juego como al arrancar (se llama justo antes de cambiar de escena).
    public static void ResetGameState()
    {
        Time.timeScale = 1f;
        Time.fixedDeltaTime = defaultFixedDelta;
        AudioListener.pause = false;
        GameInput.SetPlayerControls(true);
        Checkpoint.ClearActive();
        Shader.SetGlobalFloat("_MM_ColorAmount", 0f); // mundo en blanco y negro
    }
}
