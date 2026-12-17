using UnityEngine;
using UnityEngine.Audio;

// (16/12) · Pieza común de los scripts de sonido (no es un componente: lo usan PlayerAudio, ColorShiftAudio...).
// Crea unos cuantos AudioSource y reproduce clips con variación (SDD: variaciones sin repetir,
// ±semitonos, ±dB) y un máximo de sonidos a la vez (si están todos ocupados, corta el más antiguo).
public class AudioVoices
{
    readonly AudioSource[] voices;
    int next;
    int lastClip = -1;

    /// bypassListenerEffects ✅ = no le afectan los filtros de la cámara (low-pass de la rueda, BitCrusher): sonidos de interfaz
    public AudioVoices(GameObject owner, int count, AudioMixerGroup output, float spatialBlend = 0f, bool ignorePause = false, bool bypassListenerEffects = false)
    {
        voices = new AudioSource[Mathf.Max(1, count)];
        for (int i = 0; i < voices.Length; i++)
        {
            AudioSource s = owner.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.outputAudioMixerGroup = output;
            s.spatialBlend = spatialBlend;
            s.ignoreListenerPause = ignorePause;
            s.bypassListenerEffects = bypassListenerEffects;
            voices[i] = s;
        }
    }

    /// Una variación al azar de 'clips' (sin repetir la anterior)
    public void Play(AudioClip[] clips, float volume, float pitchSemitones = 0f, float volumeDb = 0f, float pitchMultiplier = 1f)
    {
        if (clips == null || clips.Length == 0) return;
        int i = Random.Range(0, clips.Length);
        if (clips.Length > 1 && i == lastClip) i = (i + 1) % clips.Length;
        lastClip = i;
        Play(clips[i], volume, pitchSemitones, volumeDb, pitchMultiplier);
    }

    public void Play(AudioClip clip, float volume, float pitchSemitones = 0f, float volumeDb = 0f, float pitchMultiplier = 1f)
    {
        if (clip == null) return;
        AudioSource s = voices[next];
        next = (next + 1) % voices.Length;
        s.clip = clip;
        s.pitch = pitchMultiplier * Mathf.Pow(2f, Random.Range(-pitchSemitones, pitchSemitones) / 12f);
        s.volume = Mathf.Clamp01(volume * Mathf.Pow(10f, Random.Range(-volumeDb, volumeDb) / 20f));
        s.Play();
    }
}
