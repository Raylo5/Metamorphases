using System.Collections;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;

// T052 (16/12 · v2 17/12) · OPCIONES: volumen de música, sonidos (y voz/UI opcionales) y sensibilidad del ratón.
// Los valores se GUARDAN (PlayerPrefs) y son los mismos en el menú principal y en la pausa.
// v2: funciona aunque el panel empiece DESACTIVADO (que es lo normal):
//     · al cargar cualquier escena se aplican solos los valores guardados (busca este script aunque esté oculto)
//     · cada vez que se abre el panel, los sliders leen lo guardado (si lo cambiaste en otra escena, se ve)
//
// Montaje (igual en las dos escenas, o una vez en el prefab OptionsPanel):
//   En la raíz del panel de Opciones → Add Component → OptionsMenu → Mixer = AM_Main → arrastra los sliders.
//   Los sliders se configuran solos (rango y valor guardado). Solo UN OptionsMenu por escena.
// En nodos:  [escena cargada] ─► buscar OptionsMenu (también ocultos) ─► Aplicar lo guardado (mixer + cámara)
//            [panel se abre] ─► leer guardado ─► slider.value (sin disparar eventos)
//            [slider cambia] ─► mixer.SetFloat(param, dB) / gain de la cámara × sensibilidad ─► guardar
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
    bool hooked;

    float Music => PlayerPrefs.GetFloat(KMusic, defaultMusic);
    float Sfx => PlayerPrefs.GetFloat(KSfx, defaultSfx);
    float Voice => PlayerPrefs.GetFloat(KVoice, defaultVoice);
    float Ui => PlayerPrefs.GetFloat(KUi, uiSlider == null ? Sfx : defaultUi);
    float Sens => PlayerPrefs.GetFloat(KSens, defaultSensitivity);

    // ---------- Aplicar al cargar cada escena (aunque el panel esté oculto) ----------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        SpawnApplier();   // la primera escena ya está cargada cuando llega aquí
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode m) => SpawnApplier();

    static void SpawnApplier()
    {
        var go = new GameObject("[OptionsApplier]");
        go.hideFlags = HideFlags.HideInHierarchy;
        go.AddComponent<Applier>();
    }

    // Espera un frame (el AudioMixer ignora SetFloat si se llama demasiado pronto) y aplica
    class Applier : MonoBehaviour
    {
        IEnumerator Start()
        {
            yield return null;
            foreach (var o in FindObjectsByType<OptionsMenu>(FindObjectsInactive.Include))
                o.ApplySaved();
            Destroy(gameObject);
        }
    }

    // ---------- Panel ----------

    void OnEnable()
    {
        Hook();
        SyncSliders();
    }

    void Hook()
    {
        if (hooked) return;
        hooked = true;
        Prepare(musicSlider, 0f, 1f, v => SetVolume(musicParam, KMusic, v));
        Prepare(sfxSlider, 0f, 1f, v =>
        {
            SetVolume(sfxParam, KSfx, v);
            if (uiSlider == null) SetVolume(uiParam, KUi, v);
        });
        Prepare(voiceSlider, 0f, 1f, v => SetVolume(voiceParam, KVoice, v));
        Prepare(uiSlider, 0f, 1f, v => SetVolume(uiParam, KUi, v));
        Prepare(sensitivitySlider, minSensitivity, maxSensitivity, v => SetSensitivity(v, true));
    }

    void Prepare(Slider s, float min, float max, UnityEngine.Events.UnityAction<float> onChange)
    {
        if (s == null) return;
        s.minValue = min; s.maxValue = max; s.wholeNumbers = false;
        s.onValueChanged.AddListener(onChange);
    }

    void SyncSliders()
    {
        if (musicSlider) musicSlider.SetValueWithoutNotify(Music);
        if (sfxSlider) sfxSlider.SetValueWithoutNotify(Sfx);
        if (voiceSlider) voiceSlider.SetValueWithoutNotify(Voice);
        if (uiSlider) uiSlider.SetValueWithoutNotify(Ui);
        if (sensitivitySlider) sensitivitySlider.SetValueWithoutNotify(Mathf.Clamp(Sens, minSensitivity, maxSensitivity));
    }

    public void ApplySaved()
    {
        SetVolume(musicParam, null, Music);
        SetVolume(sfxParam, null, Sfx);
        SetVolume(voiceParam, null, Voice);
        SetVolume(uiParam, null, Ui);
        SetSensitivity(Sens, false);
        SyncSliders();
    }

    void SetVolume(string param, string key, float v)
    {
        if (key != null) { PlayerPrefs.SetFloat(key, v); PlayerPrefs.Save(); }
        if (mixer == null || string.IsNullOrEmpty(param)) return;
        float db = v <= 0.0001f ? -80f : Mathf.Log10(v) * 20f;   // lineal (0-1) → dB
        mixer.SetFloat(param, db);
    }

    void SetSensitivity(float mult, bool save)
    {
        if (save) { PlayerPrefs.SetFloat(KSens, mult); PlayerPrefs.Save(); }
        if (cam == null)
        {
            cam = FindAnyObjectByType<CinemachineInputAxisController>(FindObjectsInactive.Include);
            if (cam == null) return;   // en el menú principal no hay cámara: solo se guarda
            baseGains = new float[cam.Controllers.Count];
            for (int i = 0; i < baseGains.Length; i++) baseGains[i] = cam.Controllers[i].Input.Gain;
        }
        for (int i = 0; i < cam.Controllers.Count && i < baseGains.Length; i++)
            cam.Controllers[i].Input.Gain = baseGains[i] * mult;
    }

    /// Para un botón "Restablecer"
    public void ResetToDefaults()
    {
        SetVolume(musicParam, KMusic, defaultMusic);
        SetVolume(sfxParam, KSfx, defaultSfx);
        SetVolume(voiceParam, KVoice, defaultVoice);
        SetVolume(uiParam, KUi, uiSlider == null ? defaultSfx : defaultUi);
        SetSensitivity(defaultSensitivity, true);
        SyncSliders();
    }
}
