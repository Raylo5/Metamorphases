using UnityEngine;
using UnityEngine.Audio;

// T044 (16/12) · Sonidos del CAMBIO DE COLOR (el más importante del SDD). Se engancha solo a
// ModeManager y ColorWheelUI: no hay que conectar eventos.
//   1. Abrir la rueda  → "Wheel Open" + filtro low-pass a todo (el mundo "a segundo plano")
//      · pasar por un color → "Wheel Hover" (tic)
//   2. Cerrar la rueda → "Wheel Close" + se quita el low-pass
//   3. Transformar     → "Shift Common" (whoosh) + la cola del color (azul/rojo/amarillo)
//   · Cooldown: R durante el cooldown → "Denied" (error sordo) · al acabar → "Ready" (tic suave)
// Montaje: _GameManagers → hijo "ColorShiftAudio" → este script → clips + Output = grupo SFX (o UI).
// En nodos:  onWheelOpened ─► Play(open) + cutoff → 1200 Hz · onModeChanged(color) ─► Play(común) + Play(cola[color])
public class ColorShiftAudio : MonoBehaviour
{
    [Header("Rueda")]
    public AudioClip wheelOpen;
    public AudioClip wheelClose;
    public AudioClip[] wheelHover;

    [Header("Transformación")]
    public AudioClip shiftCommon;
    public AudioClip shiftBlue;
    public AudioClip shiftRed;
    public AudioClip shiftYellow;

    [Header("Cooldown")]
    public AudioClip denied;
    public AudioClip ready;

    [Header("Mezcla")]
    public AudioMixerGroup output;
    [Range(0f, 1f)] public float volume = 0.8f;
    [Tooltip("Retraso de la cola del color respecto al whoosh (s)")]
    public float tailDelay = 0.05f;

    [Header("Low-pass con la rueda abierta (SDD)")]
    public bool useLowPass = true;
    [Tooltip("Frecuencia de corte con la rueda abierta (Hz). Más bajo = más apagado")]
    public float lowPassCutoff = 1200f;
    public float lowPassFadeTime = 0.12f;

    AudioVoices voices;
    AudioSource tailSource;
    AudioLowPassFilter lowPass;
    bool wheelOpenNow;

    void Start()
    {
        voices = new AudioVoices(gameObject, 4, output);
        tailSource = gameObject.AddComponent<AudioSource>();
        tailSource.playOnAwake = false;
        tailSource.outputAudioMixerGroup = output;

        ModeManager mm = ModeManager.Instance;
        if (mm != null)
        {
            mm.onModeChanged.AddListener(OnModeChanged);
            mm.onChangeRejected.AddListener(() => voices.Play(denied, volume));
            mm.onCooldownFinished.AddListener(() => voices.Play(ready, volume * 0.7f));
        }
        else Debug.LogWarning("[ColorShiftAudio] No hay ModeManager en la escena.");

        ColorWheelUI wheel = FindAnyObjectByType<ColorWheelUI>();
        if (wheel != null)
        {
            wheel.onWheelOpened.AddListener(() => { wheelOpenNow = true; voices.Play(wheelOpen, volume); });
            wheel.onWheelClosed.AddListener(() => { wheelOpenNow = false; voices.Play(wheelClose, volume); });
            wheel.onSlotHovered.AddListener(() => voices.Play(wheelHover, volume * 0.6f, 1f));
        }

        if (useLowPass)
        {
            AudioListener listener = FindAnyObjectByType<AudioListener>();
            if (listener != null)
            {
                lowPass = listener.GetComponent<AudioLowPassFilter>();
                if (lowPass == null) lowPass = listener.gameObject.AddComponent<AudioLowPassFilter>();
                lowPass.cutoffFrequency = 22000f;
            }
        }
    }

    void OnModeChanged(ColorMode mode)
    {
        voices.Play(shiftCommon, volume, 0.5f);
        AudioClip tail = mode == ColorMode.Blue ? shiftBlue : mode == ColorMode.Red ? shiftRed : mode == ColorMode.Yellow ? shiftYellow : null;
        if (tail == null) return;
        tailSource.clip = tail;
        tailSource.volume = volume;
        tailSource.PlayDelayed(tailDelay);
    }

    void Update()
    {
        if (lowPass == null) return;
        // Escala logarítmica: el filtro suena natural al abrir y cerrar
        float target = wheelOpenNow ? lowPassCutoff : 22000f;
        float cur = Mathf.Log(lowPass.cutoffFrequency), tgt = Mathf.Log(target);
        float step = (Mathf.Log(22000f) - Mathf.Log(lowPassCutoff)) * Time.unscaledDeltaTime / Mathf.Max(lowPassFadeTime, 0.01f);
        lowPass.cutoffFrequency = Mathf.Exp(Mathf.MoveTowards(cur, tgt, step));
    }
}
