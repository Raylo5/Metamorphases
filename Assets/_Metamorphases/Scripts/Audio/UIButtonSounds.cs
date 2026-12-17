using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

// T049 (16/12) · Sonidos de los MENÚS. Ponlo en el Canvas (menú principal y HUD con la pausa):
// busca solo todos los botones de dentro y les pone hover (ratón o mando/teclado) y clic.
// Los botones de "volver" (su nombre contiene alguna palabra de Back Words) suenan con "Back".
// Si encuentra un PauseMenu, también suena al abrir y cerrar la pausa.
// Todo suena aunque el juego esté en pausa (Ignore Listener Pause).
// En nodos:  Start ─► cada Button de los hijos ─► + UIButtonSoundHook ─► (hover) Play(hover) · (clic) Play(press/back)
public class UIButtonSounds : MonoBehaviour
{
    public AudioClip hover;
    public AudioClip press;
    public AudioClip back;
    public AudioClip pauseOpen;
    public AudioClip pauseClose;
    [Tooltip("Grupo del AudioMixer (UI)")]
    public AudioMixerGroup output;
    [Range(0f, 1f)] public float volume = 0.6f;
    [Tooltip("Botones cuyo nombre contiene alguna de estas palabras suenan con 'Back'")]
    public string[] backWords = { "Back", "Volver", "Atras", "Atrás", "Resume", "Reanudar", "Close", "Cerrar" };

    AudioVoices voices;
    float enabledAt;

    void Awake() => voices = new AudioVoices(gameObject, 3, output, 0f, true);

    void Start()
    {
        foreach (Button b in GetComponentsInChildren<Button>(true))
        {
            UIButtonSoundHook hook = b.GetComponent<UIButtonSoundHook>();
            if (hook == null) hook = b.gameObject.AddComponent<UIButtonSoundHook>();
            hook.owner = this;
            hook.isBack = IsBack(b.name);
        }
        PauseMenu pause = GetComponentInChildren<PauseMenu>(true);
        if (pause == null) pause = FindAnyObjectByType<PauseMenu>(FindObjectsInactive.Include);
        if (pause != null)
        {
            pause.onPaused.AddListener(() => { enabledAt = Time.unscaledTime; voices.Play(pauseOpen, volume); });
            pause.onResumed.AddListener(() => voices.Play(pauseClose, volume));
        }
        enabledAt = Time.unscaledTime;
    }

    bool IsBack(string n)
    {
        foreach (string w in backWords) if (!string.IsNullOrEmpty(w) && n.IndexOf(w, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    public void PlayHover()
    {
        // Al abrir un menú se selecciona un botón por código: que no suene el hover justo entonces
        if (Time.unscaledTime - enabledAt < 0.15f) return;
        voices.Play(hover, volume * 0.7f, 0.5f);
    }

    public void PlayPress(bool isBack) => voices.Play(isBack && back != null ? back : press, volume);
}
