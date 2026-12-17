using UnityEngine;
using UnityEngine.Audio;

// T044 (16/12) · Sonidos del CAMBIO DE COLOR (el más importante del SDD). Se engancha solo a
// ModeManager y ColorWheelUI: no hay que conectar eventos.
//   1. Abrir la rueda  → "Wheel Open" + filtro low-pass a todo (el mundo "a segundo plano")
//      · pasar por un color → "Wheel Hover" (tic)
//   2. Cerrar la rueda → "Wheel Close" + se quita el low-pass
//   3. Transformar     → "Shift Common" (whoosh, al momento) + la cola del color con SU retraso (v2: uno por color)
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
    [Tooltip("Volumen general (multiplica a todos los de abajo)")]
    [Range(0f, 1f)] public float volume = 0.8f;

    [Header("Volumen de cada sonido (× el general) · v3")]
    [Range(0f, 1.5f)] public float wheelOpenVolume = 1f;
    [Range(0f, 1.5f)] public float wheelCloseVolume = 1f;
    [Range(0f, 1.5f)] public float wheelHoverVolume = 0.6f;
    [Range(0f, 1.5f)] public float shiftCommonVolume = 1f;
    [Range(0f, 1.5f)] public float blueTailVolume = 1f;
    [Range(0f, 1.5f)] public float redTailVolume = 1f;
    [Range(0f, 1.5f)] public float yellowTailVolume = 1f;
    [Range(0f, 1.5f)] public float deniedVolume = 1f;
    [Range(0f, 1.5f)] public float readyVolume = 0.7f;
    [Header("Retraso de cada cola respecto al whoosh común (s)")]
    [Tooltip("El whoosh común suena al momento; la cola azul espera esto")]
    public float blueTailDelay = 0.05f;
    public float redTailDelay = 0.05f;
    public float yellowTailDelay = 0.05f;

    [Header("Low-pass con la rueda abierta (SDD)")]
    public bool useLowPass = true;
    [Tooltip("Frecuencia de corte con la rueda abierta (Hz). Más bajo = más apagado")]
    public float lowPassCutoff = 1200f;
    public float lowPassFadeTime = 0.12f;
    [Tooltip("(v3) Los sonidos de la rueda (abrir, cerrar, tic) no pasan por el low-pass ni por el BitCrusher de la cámara: se oyen claros")]
    public bool wheelSoundsBypassFilter = true;

    AudioVoices voices;
    AudioVoices uiVoices;   // (v3) rueda: sin el low-pass (SDD: el filtro afecta a todo menos a la UI)
    AudioSource[] tailSources = new AudioSource[2];   // 2: un cambio rápido no corta la cola anterior
    int nextTail;
    AudioLowPassFilter lowPass;
    bool wheelOpenNow;

    void Start()
    {
        voices = new AudioVoices(gameObject, 4, output);
        uiVoices = new AudioVoices(gameObject, 3, output, 0f, false, wheelSoundsBypassFilter);
        for (int i = 0; i < tailSources.Length; i++)
        {
            tailSources[i] = gameObject.AddComponent<AudioSource>();
            tailSources[i].playOnAwake = false;
            tailSources[i].outputAudioMixerGroup = output;
        }

        ModeManager mm = ModeManager.Instance;
        if (mm != null)
        {
            mm.onModeChanged.AddListener(OnModeChanged);
            mm.onChangeRejected.AddListener(() => voices.Play(denied, volume * deniedVolume));
            mm.onCooldownFinished.AddListener(() => voices.Play(ready, volume * readyVolume));
        }
        else Debug.LogWarning("[ColorShiftAudio] No hay ModeManager en la escena.");

        ColorWheelUI wheel = FindAnyObjectByType<ColorWheelUI>();
        if (wheel != null)
        {
            wheel.onWheelOpened.AddListener(() => { wheelOpenNow = true; uiVoices.Play(wheelOpen, volume * wheelOpenVolume); });
            wheel.onWheelClosed.AddListener(() => { wheelOpenNow = false; uiVoices.Play(wheelClose, volume * wheelCloseVolume); });
            wheel.onSlotHovered.AddListener(() => uiVoices.Play(wheelHover, volume * wheelHoverVolume, 1f));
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
        voices.Play(shiftCommon, volume * shiftCommonVolume, 0.5f);
        AudioClip tail; float delay; float tailVol;
        switch (mode)
        {
            case ColorMode.Blue: tail = shiftBlue; delay = blueTailDelay; tailVol = blueTailVolume; break;
            case ColorMode.Red: tail = shiftRed; delay = redTailDelay; tailVol = redTailVolume; break;
            case ColorMode.Yellow: tail = shiftYellow; delay = yellowTailDelay; tailVol = yellowTailVolume; break;
            default: return;
        }
        if (tail == null) return;
        AudioSource src = tailSources[nextTail];
        nextTail = (nextTail + 1) % tailSources.Length;
        src.clip = tail;
        src.volume = Mathf.Clamp01(volume * tailVol);
        src.PlayDelayed(Mathf.Max(0f, delay));   // el retraso va en tiempo de audio: no le afecta la cámara lenta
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
