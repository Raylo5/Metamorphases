using UnityEngine;
using UnityEngine.Audio;

// (12/12) · Reproductor de SFX reutilizable (armas, impactos, elementos de color, UI...).
// Elige una variación al azar (sin repetir la anterior), cambia un poco el pitch y el volumen (SDD),
// y limita cuántas copias pueden sonar a la vez: si están todas ocupadas, corta la más antigua.
// Uso: conecta Play() a cualquier UnityEvent (On Attack, On Hit, On Correct Hit...).
public class SFXPlayer : MonoBehaviour
{
    [Header("Sonidos")]
    [Tooltip("3-5 variaciones del mismo sonido")]
    public AudioClip[] clips;
    [Tooltip("Grupo del AudioMixer (SFX). Vacío = sale directo")]
    public AudioMixerGroup output;
    [Tooltip("Por debajo de 1 para que los +dB aleatorios se noten (un AudioSource no pasa de 1)")]
    [Range(0f, 1f)] public float volume = 0.8f;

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
        s.Play();
    }

    // Corta todo lo que esté sonando (por si hace falta al cambiar de arma)
    public void StopAll()
    {
        if (voices == null) return;
        foreach (AudioSource s in voices) s.Stop();
    }
}
