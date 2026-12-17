using UnityEngine;
using UnityEngine.Audio;

// T050 (16/12) · Sonidos de ambiente CORTOS que suenan de vez en cuando (no en bucle):
// pitidos de máquinas, ráfagas de viento, vapor, crujidos digitales, glitches lejanos...
// Cada "Min-Max Interval" segundos elige un clip al azar (sin repetir) con un poco de variación.
//   · 2D (Spatial Blend 0): suena "en la cabeza", igual en todas partes.
//   · 3D (Spatial Blend 1): suena en un punto AL AZAR alrededor del jugador (entre Min y Max Distance):
//     da sensación de espacio, como si las cosas pasaran por la sala.
// Opcional:
//   · Solo en un color (Require Mode): p. ej. vapor solo en amarillo, pitidos solo en rojo (SDD: ambiente por color).
//   · Solo dentro de una zona: ponle a este objeto un Collider "Is Trigger" y marca "Only Inside Trigger".
//
// Montaje: Empty "Amb_Pitidos" (en la sala o en _GameManagers) + este script → clips + Output = SFX.
// Funciones para eventos: StartSounds() / StopSounds() (p. ej. al entrar en una sala o al final).
// En nodos:  [Timer al azar Min..Max] ─► ¿activo, modo correcto, dentro de la zona? ─► clip al azar
//            ─► (3D) colocar el emisor en un punto al azar alrededor del jugador ─► Play (±pitch, ±dB)
public class RandomAmbientSounds : MonoBehaviour
{
    [Header("Sonidos")]
    public AudioClip[] clips;
    [Tooltip("Grupo del AudioMixer (SFX)")]
    public AudioMixerGroup output;
    [Range(0f, 1f)] public float volume = 0.35f;
    [Tooltip("Semitonos arriba/abajo al azar")]
    public float pitchSemitones = 2f;
    [Tooltip("dB arriba/abajo al azar")]
    public float volumeDb = 3f;

    [Header("Ritmo")]
    [Tooltip("Segundos mínimos entre sonidos")]
    public float minInterval = 6f;
    [Tooltip("Segundos máximos entre sonidos")]
    public float maxInterval = 14f;
    [Tooltip("Empieza a sonar solo al empezar (si no, espera a StartSounds)")]
    public bool playOnStart = true;

    [Header("Espacio")]
    [Tooltip("0 = 2D (en la cabeza) · 1 = 3D (en un punto alrededor del jugador)")]
    [Range(0f, 1f)] public float spatialBlend = 1f;
    [Tooltip("Solo 3D: distancia mínima y máxima al jugador (m)")]
    public float minDistance = 6f;
    public float maxDistance = 18f;
    [Tooltip("Solo 3D: altura al azar respecto al jugador (m, ±)")]
    public float heightRange = 4f;

    [Header("Condiciones")]
    [Tooltip("Solo suena si el jugador está en un color concreto")]
    public bool requireMode = false;
    public ColorMode mode = ColorMode.Red;
    [Tooltip("Solo suena con el jugador dentro del Collider (Is Trigger) de este objeto")]
    public bool onlyInsideTrigger = false;

    AudioSource[] emitters;
    int nextEmitter, lastClip = -1;
    float timer;
    bool active, inside;
    Transform player;

    void Awake()
    {
        emitters = new AudioSource[2];   // 2: un sonido largo no se corta con el siguiente
        for (int i = 0; i < emitters.Length; i++)
        {
            GameObject go = new GameObject("AmbientEmitter_" + i);
            go.transform.SetParent(transform, false);
            AudioSource s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.outputAudioMixerGroup = output;
            s.spatialBlend = spatialBlend;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 2f;
            s.maxDistance = maxDistance * 2f;
            s.dopplerLevel = 0f;
            emitters[i] = s;
        }
        ResetTimer();
    }

    void Start()
    {
        PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
        if (pm != null) player = pm.transform;
        active = playOnStart;
    }

    public void StartSounds() { active = true; ResetTimer(); }
    public void StopSounds() { active = false; }

    void ResetTimer() => timer = Random.Range(Mathf.Min(minInterval, maxInterval), Mathf.Max(minInterval, maxInterval));

    void Update()
    {
        if (!active || clips == null || clips.Length == 0) return;
        if (onlyInsideTrigger && !inside) return;
        if (requireMode && (ModeManager.Instance == null || ModeManager.Instance.CurrentMode != mode)) return;

        timer -= Time.deltaTime;   // con la pausa (timeScale 0) se para
        if (timer > 0f) return;
        ResetTimer();
        PlayOne();
    }

    /// También se puede llamar desde un evento para que suene uno ya
    public void PlayOne()
    {
        int i = Random.Range(0, clips.Length);
        if (clips.Length > 1 && i == lastClip) i = (i + 1) % clips.Length;
        lastClip = i;
        if (clips[i] == null) return;

        AudioSource s = emitters[nextEmitter];
        nextEmitter = (nextEmitter + 1) % emitters.Length;

        if (spatialBlend > 0f && player != null)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            float d = Random.Range(minDistance, maxDistance);
            s.transform.position = player.position + new Vector3(dir.x, 0f, dir.y) * d
                                 + Vector3.up * Random.Range(-heightRange, heightRange);
        }

        s.clip = clips[i];
        s.pitch = Mathf.Pow(2f, Random.Range(-pitchSemitones, pitchSemitones) / 12f);
        s.volume = Mathf.Clamp01(volume * Mathf.Pow(10f, Random.Range(-volumeDb, volumeDb) / 20f));
        s.Play();
    }

    void OnTriggerEnter(Collider other) { if (other.GetComponentInParent<PlayerMovement>() != null) inside = true; }
    void OnTriggerExit(Collider other) { if (other.GetComponentInParent<PlayerMovement>() != null) inside = false; }
}
