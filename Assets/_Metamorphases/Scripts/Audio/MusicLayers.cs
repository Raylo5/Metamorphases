using UnityEngine;
using UnityEngine.Audio;

// T049/T050 (16/12) · MÚSICA VERTICAL del tutorial (SDD): capa Base siempre + una capa por color.
//   · Al empezar solo suena la Base.
//   · La capa de un color solo puede sonar cuando ese color está desbloqueado,
//     y suena la del color ACTIVO (las demás se apagan con un fundido).
//   · Mientras habla el SISTEMA, baja (SDD: música −6 dB).
// Las 4 pistas arrancan a la vez y en bucle, así que van siempre sincronizadas:
// ⚠️ exporta las 4 capas con la MISMA duración exacta (mismo tempo y compases, desde el mismo proyecto).
//
// También sirve para los AMBIENTES POR COLOR: otro objeto con este script, Base = ambiente del tutorial,
// capas = aire frío / zumbido eléctrico / vapor, Require Unlock ❌, Duck Db −4, Output = SFX.
//
// Montaje: _GameManagers → hijo "Music" → MusicLayers → clips + Output = grupo Music de AM_Main.
// En nodos:  [cada frame] modo actual + desbloqueados ─► volumen objetivo de cada capa
//            ─► MoveTowards (Fade Time) ─► × Volume × (SISTEMA hablando ? −6 dB : 1)
public class MusicLayers : MonoBehaviour
{
    [Header("Capas (bucles de la MISMA duración)")]
    public AudioClip baseLayer;
    public AudioClip blueLayer;
    public AudioClip redLayer;
    public AudioClip yellowLayer;
    [Tooltip("Grupo del AudioMixer (Music; SFX para ambientes)")]
    public AudioMixerGroup output;

    [Header("Mezcla")]
    [Range(0f, 1f)] public float volume = 0.6f;
    [Range(0f, 1f)] public float baseVolume = 1f;
    [Tooltip("Volumen de las capas desbloqueadas pero no activas (0 = solo suena la del color activo)")]
    [Range(0f, 1f)] public float inactiveLayerVolume = 0f;
    [Tooltip("Segundos del fundido entre capas")]
    public float fadeTime = 1.5f;
    [Tooltip("✅ música: una capa no suena hasta desbloquear su color · ❌ ambientes")]
    public bool requireUnlock = true;
    [Tooltip("La Base no suena hasta tener la muñequera")]
    public bool baseNeedsWristband = false;

    [Header("Voz del SISTEMA")]
    public bool duckDuringSystem = true;
    [Tooltip("SDD: música −6 dB · ambientes −4 dB")]
    public float duckDb = -6f;

    [Header("Arranque")]
    public bool playOnStart = true;
    [Tooltip("Fundido de entrada al empezar (s)")]
    public float startFade = 2f;

    readonly AudioSource[] src = new AudioSource[4];
    readonly float[] level = new float[4];
    float duckK = 1f, master = 0f, masterTarget = 1f, masterFade = 2f;
    bool playing;

    void Start() { if (playOnStart) Play(); }

    public void Play()
    {
        if (playing) return;
        AudioClip[] clips = { baseLayer, blueLayer, redLayer, yellowLayer };
        double t0 = AudioSettings.dspTime + 0.1;
        for (int i = 0; i < 4; i++)
        {
            if (src[i] == null)
            {
                src[i] = gameObject.AddComponent<AudioSource>();
                src[i].playOnAwake = false;
                src[i].loop = true;
                src[i].outputAudioMixerGroup = output;
                src[i].spatialBlend = 0f;
            }
            src[i].clip = clips[i];
            src[i].volume = 0f;
            if (clips[i] != null) src[i].PlayScheduled(t0);   // las 4 a la vez = sincronizadas
        }
        master = 0f; masterTarget = 1f; masterFade = Mathf.Max(startFade, 0.01f);
        playing = true;
    }

    /// Fundido de salida (final del tutorial, créditos)
    public void FadeOut(float seconds)
    {
        masterTarget = 0f;
        masterFade = Mathf.Max(seconds, 0.01f);
    }

    void Update()
    {
        if (!playing) return;
        float dt = Time.unscaledDeltaTime;   // no se ralentiza con la cámara lenta de la rueda
        ModeManager mm = ModeManager.Instance;
        ColorMode cur = mm != null ? mm.CurrentMode : ColorMode.None;

        float[] target = new float[4];
        target[0] = (baseNeedsWristband && (mm == null || !mm.HasWristband)) ? 0f : baseVolume;
        target[1] = LayerTarget(mm, cur, ColorMode.Blue);
        target[2] = LayerTarget(mm, cur, ColorMode.Red);
        target[3] = LayerTarget(mm, cur, ColorMode.Yellow);

        bool busy = duckDuringSystem && SystemMessages.Instance != null && SystemMessages.Instance.IsBusy;
        float duckTarget = busy ? Mathf.Pow(10f, duckDb / 20f) : 1f;
        duckK = Mathf.MoveTowards(duckK, duckTarget, dt / 0.4f);
        master = Mathf.MoveTowards(master, masterTarget, dt / masterFade);

        for (int i = 0; i < 4; i++)
        {
            if (src[i] == null) continue;
            level[i] = Mathf.MoveTowards(level[i], target[i], dt / Mathf.Max(fadeTime, 0.01f));
            src[i].volume = level[i] * volume * duckK * master;
        }
    }

    float LayerTarget(ModeManager mm, ColorMode cur, ColorMode layer)
    {
        bool unlocked = !requireUnlock || (mm != null && mm.IsUnlocked(layer));
        if (!unlocked) return 0f;
        return cur == layer ? 1f : inactiveLayerVolume;
    }
}
