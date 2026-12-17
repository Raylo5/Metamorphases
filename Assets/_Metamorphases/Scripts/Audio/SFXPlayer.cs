using UnityEngine;
using UnityEngine.Audio;

// (12/12) · Reproductor de SFX reutilizable (armas, impactos, elementos de color, UI...).
// Elige una variación al azar (sin repetir la anterior), cambia un poco el pitch y el volumen (SDD),
// y limita cuántas copias pueden sonar a la vez: si están todas ocupadas, corta la más antigua.
// Uso: conecta Play() a cualquier UnityEvent (On Attack, On Hit, On Correct Hit...).
// (16/12) CAPA EXTRA opcional: con cada sonido suena también uno de la lista "Layer Clips"
//         (p. ej. golpe satisfactorio + glitch digital al pegar). Cada capa elige su variación por separado.
public class SFXPlayer : MonoBehaviour
{
    [Header("Sonidos")]
    [Tooltip("3-5 variaciones del mismo sonido")]
    public AudioClip[] clips;
    [Tooltip("Grupo del AudioMixer (SFX). Vacío = sale directo")]
    public AudioMixerGroup output;
    [Tooltip("Por debajo de 1 para que los +dB aleatorios se noten (un AudioSource no pasa de 1)")]
    [Range(0f, 1f)] public float volume = 0.8f;
    [Tooltip("(16/12) Retraso desde el evento hasta que suena (s). Útil para cuadrarlo con la animación (p. ej. el 3er corte)")]
    public float delay = 0f;

    [Header("Capa extra (16/12) · p. ej. glitch encima del golpe")]
    [Tooltip("Se reproduce uno de estos JUNTO al sonido principal. Vacío = sin capa")]
    public AudioClip[] layerClips;
    [Range(0f, 1f)] public float layerVolume = 0.6f;
    [Tooltip("Probabilidad de que suene la capa (1 = siempre)")]
    [Range(0f, 1f)] public float layerChance = 1f;
    [Tooltip("Retraso de la capa respecto al principal (s). 0 = a la vez · 0,02-0,05 = el glitch 'después' del golpe")]
    public float layerDelay = 0f;

    [Header("Variación (SDD)")]
    [Tooltip("Semitonos arriba/abajo al azar (SDD: 3)")]
    public float pitchSemitones = 3f;
    [Tooltip("dB arriba/abajo al azar (SDD: 2)")]
    public float volumeDb = 2f;

    [Header("Instancias")]
    [Tooltip("Máximo de copias sonando a la vez (láser: 4)")]
    [Min(1)] public int maxInstances = 4;
    [Tooltip("0 = 2D (armas del jugador) · 1 = 3D (objetos del mundo)")]
    [Range(0f, 1f)] public float spatialBlend = 0f;
    [Tooltip("Sigue sonando con el juego en pausa (botones de menú)")]
    public bool ignorePause = false;

    AudioSource[] voices;
    int nextVoice;
    int lastClip = -1;
    AudioSource[] layerVoices;
    int nextLayer;
    int lastLayerClip = -1;

    void Awake()
    {
        voices = new AudioSource[maxInstances];
        for (int i = 0; i < maxInstances; i++)
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.outputAudioMixerGroup = output;
            s.spatialBlend = spatialBlend;
            s.ignoreListenerPause = ignorePause;
            voices[i] = s;
        }
        layerVoices = new AudioSource[maxInstances];
        for (int i = 0; i < maxInstances; i++)
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.outputAudioMixerGroup = output;
            s.spatialBlend = spatialBlend;
            s.ignoreListenerPause = ignorePause;
            layerVoices[i] = s;
        }
    }

    void PlayLayer()
    {
        if (layerClips == null || layerClips.Length == 0 || layerVoices == null) return;
        if (Random.value > layerChance) return;
        int index = Random.Range(0, layerClips.Length);
        if (layerClips.Length > 1 && index == lastLayerClip) index = (index + 1) % layerClips.Length;
        lastLayerClip = index;
        if (layerClips[index] == null) return;
        AudioSource s = layerVoices[nextLayer];
        nextLayer = (nextLayer + 1) % layerVoices.Length;
        s.clip = layerClips[index];
        s.pitch = Mathf.Pow(2f, Random.Range(-pitchSemitones, pitchSemitones) / 12f);
        s.volume = layerVolume * Mathf.Pow(10f, Random.Range(-volumeDb, volumeDb) / 20f);
        float d = Mathf.Max(0f, delay + layerDelay);
        if (d > 0f) s.PlayDelayed(d); else s.Play();
    }

    public void Play()
    {
        if (clips == null || clips.Length == 0 || voices == null) return;

        int index = Random.Range(0, clips.Length);
        if (clips.Length > 1 && index == lastClip) index = (index + 1) % clips.Length; // no repetir
        lastClip = index;
        if (clips[index] == null) return;

        // En rueda: si están todas sonando, se reutiliza la que empezó hace más tiempo
        AudioSource s = voices[nextVoice];
        nextVoice = (nextVoice + 1) % voices.Length;

        s.clip = clips[index];
        s.pitch = Mathf.Pow(2f, Random.Range(-pitchSemitones, pitchSemitones) / 12f);   // semitonos -> pitch
        s.volume = volume * Mathf.Pow(10f, Random.Range(-volumeDb, volumeDb) / 20f);    // dB -> volumen
        if (delay > 0f) s.PlayDelayed(delay); else s.Play();
        PlayLayer();
    }

    // Corta todo lo que esté sonando (por si hace falta al cambiar de arma)
    public void StopAll()
    {
        if (voices == null) return;
        foreach (AudioSource s in voices) s.Stop();
        if (layerVoices != null) foreach (AudioSource s in layerVoices) s.Stop();
    }
}
