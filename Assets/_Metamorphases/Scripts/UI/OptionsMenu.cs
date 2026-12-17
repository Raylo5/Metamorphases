using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;
using Unity.Cinemachine;

// T052 (16/12) · OPCIONES: volumen de música, sonidos (y voz/UI opcionales) y sensibilidad del ratón.
// Los valores se GUARDAN (PlayerPrefs) y se aplican solos al empezar cualquier escena que tenga este script,
// aunque no se abra el menú. Sirve para el panel de Opciones de la pausa y para el del menú principal.
//
// Montaje:
//   1. AudioMixer AM_Main: en cada grupo (Music, SFX, Voice, UI) → clic derecho en "Volume" del Inspector
//      → "Expose 'Volume' to script". Arriba a la derecha de la ventana Audio Mixer → "Exposed Parameters"
//      → renómbralos: MusicVol, SFXVol, VoiceVol, UIVol.
//   2. En el panel de Opciones: Sliders (Min 0, Max 1) para Música, Sonidos y Sensibilidad.
//   3. En el panel (o el Canvas): Add Component → OptionsMenu → Mixer = AM_Main → arrastra los sliders.
//      Los sliders se configuran solos (rango y valor guardado).
// En nodos:  Start ─► leer guardado ─► slider.value ─► Aplicar
//            slider cambia ─► mixer.SetFloat(param, dB) / gain de la cámara × sensibilidad ─► guardar
public class OptionsMenu : MonoBehaviour
{
    [Header("Audio")]
    public AudioMixer mixer;
    public Slider musicSlider;
    public Slider sfxSlider;
    [Tooltip("(Opcional) Voz del SISTEMA")]
    public Slider voiceSlider;
    [Tooltip("(Opcional) Si está vacío, el slider de Sonidos también mueve la UI")]
    public Slider uiSlider;
    public string musicParam = "MusicVol";
    public string sfxParam = "SFXVol";
    public string voiceParam = "VoiceVol";
    public string uiParam = "UIVol";

    [Header("Sensibilidad del ratón")]
    public Slider sensitivitySlider;
    [Tooltip("Multiplicador mínimo y máximo de la sensibilidad (1 = la que tiene la cámara ahora)")]
    public float minSensitivity = 0.25f;
    public float maxSensitivity = 2.5f;

    [Header("Valores por defecto")]
    [Range(0f, 1f)] public float defaultMusic = 0.8f;
    [Range(0f, 1f)] public float defaultSfx = 0.9f;
    [Range(0f, 1f)] public float defaultVoice = 1f;
    [Range(0f, 1f)] public float defaultUi = 0.9f;
    public float defaultSensitivity = 1f;

    const string KMusic = "opt_music", KSfx = "opt_sfx", KVoice = "opt_voice", KUi = "opt_ui", KSens = "opt_sens";

    CinemachineInputAxisController cam;
    float[] baseGains;

    void Start()
    {
        Setup(musicSlider, 0f, 1f, PlayerPrefs.GetFloat(KMusic, defaultMusic), v => SetVolume(musicParam, KMusic, v));
        Setup(sfxSlider, 0f, 1f, PlayerPrefs.GetFloat(KSfx, defaultSfx), v =>
        {
            SetVolume(sfxParam, KSfx, v);
            if (uiSlider == null) SetVolume(uiParam, KUi, v);
        });
        Setup(voiceSlider, 0f, 1f, PlayerPrefs.GetFloat(KVoice, defaultVoice), v => SetVolume(voiceParam, KVoice, v));
        Setup(uiSlider, 0f, 1f, PlayerPrefs.GetFloat(KUi, defaultUi), v => SetVolume(uiParam, KUi, v));
        Setup(sensitivitySlider, minSensitivity, maxSensitivity, PlayerPrefs.GetFloat(KSens, defaultSensitivity), SetSensitivity);

        // Aplicar lo guardado aunque falte algún slider (p. ej. en el menú principal sin sensibilidad)
        SetVolume(musicParam, null, PlayerPrefs.GetFloat(KMusic, defaultMusic));
        SetVolume(sfxParam, null, PlayerPrefs.GetFloat(KSfx, defaultSfx));
        SetVolume(voiceParam, null, PlayerPrefs.GetFloat(KVoice, defaultVoice));
        SetVolume(uiParam, null, PlayerPrefs.GetFloat(KUi, uiSlider == null ? PlayerPrefs.GetFloat(KSfx, defaultSfx) : defaultUi));
        SetSensitivity(PlayerPrefs.GetFloat(KSens, defaultSensitivity));
    }

    void Setup(Slider s, float min, float max, float value, UnityEngine.Events.UnityAction<float> onChange)
    {
        if (s == null) return;
        s.minValue = min; s.maxValue = max; s.wholeNumbers = false;
        s.SetValueWithoutNotify(Mathf.Clamp(value, min, max));
        s.onValueChanged.AddListener(onChange);
    }

    void SetVolume(string param, string key, float v)
    {
        if (key != null) { PlayerPrefs.SetFloat(key, v); PlayerPrefs.Save(); }
        if (mixer == null || string.IsNullOrEmpty(param)) return;
        float db = v <= 0.0001f ? -80f : Mathf.Log10(v) * 20f;   // lineal (0-1) → dB
        mixer.SetFloat(param, db);   // si el parámetro no está expuesto, no hace nada
    }

    void SetSensitivity(float mult)
    {
        PlayerPrefs.SetFloat(KSens, mult); PlayerPrefs.Save();
        if (cam == null)
        {
            cam = FindAnyObjectByType<CinemachineInputAxisController>(FindObjectsInactive.Include);
            if (cam == null) return;
            baseGains = new float[cam.Controllers.Count];
            for (int i = 0; i < baseGains.Length; i++) baseGains[i] = cam.Controllers[i].Input.Gain;
        }
        for (int i = 0; i < cam.Controllers.Count && i < baseGains.Length; i++)
            cam.Controllers[i].Input.Gain = baseGains[i] * mult;
    }

    /// Para un botón "Restablecer"
    public void ResetToDefaults()
    {
        if (musicSlider) musicSlider.value = defaultMusic; else SetVolume(musicParam, KMusic, defaultMusic);
        if (sfxSlider) sfxSlider.value = defaultSfx; else SetVolume(sfxParam, KSfx, defaultSfx);
        if (voiceSlider) voiceSlider.value = defaultVoice; else SetVolume(voiceParam, KVoice, defaultVoice);
        if (uiSlider) uiSlider.value = defaultUi;
        if (sensitivitySlider) sensitivitySlider.value = defaultSensitivity; else SetSensitivity(defaultSensitivity);
    }
}
