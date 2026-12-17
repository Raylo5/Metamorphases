using UnityEngine;

// T047 (16/12) · Respiración de los GUANTES según la stamina (SDD): cuanto menos stamina, más fuerte.
// Un loop de respiración que sube de volumen (y un poco de pitch) mientras la stamina baja.
// (v2) · Agotado: el loop se calla rápido y SOLO suena el jadeo (GlovesWeapon → On Exhausted → SFXPlayer).
//      · Al recuperarte (o cambiar de arma) NO se corta: termina la respiración que estaba sonando y para.
//
// Montaje: en "Gloves" → hijo "SFX_BreathLoop" con un Audio Source (clip de respiración en loop,
//          Loop ✅, Play On Awake ❌, Output SFX) → en "Gloves": Add Component → StaminaBreathAudio → Loop Source.
// En nodos:  [cada frame] ¿guantes en la mano, no agotado y stamina < Start Below?
//              sí ─► loop ON · volumen = Lerp(min, max, cansancio^curva)
//              agotado ─► fundido rápido a 0 y Stop (deja sonar solo el jadeo)
//              recuperado ─► loop OFF (el clip acaba solo su respiración) ─► Stop al terminar
public class StaminaBreathAudio : MonoBehaviour
{
    [Tooltip("Los guantes. Vacío = los de este objeto")]
    public GlovesWeapon gloves;
    [Tooltip("Audio Source con la respiración en loop")]
    public AudioSource loopSource;

    [Header("Volumen")]
    [Tooltip("Stamina por debajo de la cual empieza a oírse (1 = en cuanto gastas un poco)")]
    [Range(0f, 1f)] public float startBelow = 0.85f;
    [Range(0f, 1f)] public float minVolume = 0.05f;
    [Range(0f, 1f)] public float maxVolume = 0.6f;
    [Tooltip(">1 = casi no se oye al principio y sube de golpe al final")]
    public float curve = 1.6f;
    [Tooltip("Rapidez con la que sube o baja el volumen mientras corres")]
    public float smooth = 4f;

    [Header("Pitch")]
    public float minPitch = 0.95f;
    public float maxPitch = 1.15f;

    [Header("Agotado (v2)")]
    [Tooltip("Segundos en callarse al agotarte (para que solo se oiga el jadeo)")]
    public float exhaustedFadeOut = 0.12f;

    float vol;

    void Start()
    {
        if (gloves == null) gloves = GetComponent<GlovesWeapon>();
        if (gloves == null || loopSource == null) { enabled = false; return; }
        loopSource.loop = true;
        loopSource.playOnAwake = false;
        loopSource.volume = 0f;
    }

    void Update()
    {
        bool equipped = gloves.IsEquipped;
        bool exhausted = equipped && gloves.IsExhausted;
        float s = gloves.Stamina01;
        bool tired = equipped && !exhausted && s < startBelow;

        if (exhausted)
        {
            // Solo el jadeo: el loop se calla rápido
            vol = Mathf.MoveTowards(vol, 0f, Time.deltaTime / Mathf.Max(exhaustedFadeOut, 0.01f));
            loopSource.volume = vol;
            if (vol <= 0.001f && loopSource.isPlaying) loopSource.Stop();
            return;
        }

        if (tired)
        {
            float k = Mathf.Pow(1f - s / Mathf.Max(startBelow, 0.01f), curve);
            vol = Mathf.MoveTowards(vol, Mathf.Lerp(minVolume, maxVolume, k), smooth * Time.deltaTime);
            loopSource.volume = vol;
            loopSource.pitch = Mathf.MoveTowards(loopSource.pitch, Mathf.Lerp(minPitch, maxPitch, k), Time.deltaTime);
            loopSource.loop = true;
            if (!loopSource.isPlaying) loopSource.Play();
            return;
        }

        // Recuperado / sin guantes: que acabe la respiración que estaba sonando (sin cortarla)
        if (loopSource.isPlaying) loopSource.loop = false;
        else vol = 0f;
    }
}
