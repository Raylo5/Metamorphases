using UnityEngine;
using UnityEngine.Audio;

// T048 (16/12) · Sonidos del JUGADOR. Se engancha solo a PlayerMovement, PlayerHurt y las KillZone.
//   · Pasos por distancia recorrida en el suelo, distintos según el modo (SDD):
//       azul neutral · rojo más pesado (más grave, pasos más largos) · amarillo ligero y rápido
//   · Salto · doble salto (distinto, SDD) · aterrizaje · daño (láser, proyectil) · caída al vacío
// Montaje: en el objeto del jugador (el que tiene PlayerMovement) → este script → clips (3-5 variaciones)
//          → Output = grupo SFX.
// (v2) GLITCH: cualquier sonido del jugador tiene una probabilidad de llevar encima un sonido glitch
//      (lista "Glitch"). Suenan realistas, pero de vez en cuando "se nota la simulación".
// En nodos:  [cada frame] ¿en el suelo y sin dash? ─► distancia += velocidad × dt ─► ¿≥ zancada del modo? ─► paso
//            onJump / onExtraJump / onLanded / PlayerHurt.OnHurt / KillZone.onPlayerFell ─► su sonido
[RequireComponent(typeof(PlayerMovement))]
public class PlayerAudio : MonoBehaviour
{
    [System.Serializable]
    public class StepStyle
    {
        [Tooltip("Metros entre paso y paso")] public float stride = 2f;
        public float pitch = 1f;
        [Range(0f, 2f)] public float volume = 1f;
        public StepStyle(float s, float p, float v) { stride = s; pitch = p; volume = v; }
    }

    [Header("Clips (3-5 variaciones cada uno)")]
    public AudioClip[] footsteps;
    public AudioClip[] jump;
    public AudioClip[] doubleJump;
    public AudioClip[] land;
    public AudioClip[] hurt;
    [Tooltip("(v4) Sonido de CAER al vacío: empieza en el aire tras unos segundos cayendo rápido y se corta al tocar suelo")]
    public AudioClip[] fall;

    [Header("Glitch de simulación (v2)")]
    [Tooltip("Sonidos glitch cortos (5-8 variaciones). Se oyen ENCIMA del sonido normal")]
    public AudioClip[] glitch;
    [Tooltip("Probabilidad de glitch en salto, doble salto y aterrizaje (0,1 = 1 de cada 10)")]
    [Range(0f, 1f)] public float glitchChance = 0.12f;
    [Tooltip("Probabilidad en los pasos (suenan mucho: mejor más baja)")]
    [Range(0f, 1f)] public float footstepGlitchChance = 0.04f;
    [Tooltip("Probabilidad en el daño y la caída al vacío (SDD: el daño tiene aspecto glitch)")]
    [Range(0f, 1f)] public float hurtGlitchChance = 1f;
    [Tooltip("✅ el glitch SUSTITUYE al sonido normal · ❌ suena encima (recomendado)")]
    public bool glitchReplaces = false;
    [Range(0f, 1f)] public float glitchVolume = 0.5f;
    [Tooltip("Retraso al azar del glitch (s): 0 = a la vez · un poco = suena 'después', como un error")]
    public float glitchMaxDelay = 0.06f;
    [Tooltip("Tiempo mínimo entre dos glitches (que no se amontonen)")]
    public float glitchCooldown = 0.6f;

    [Header("Mezcla")]
    public AudioMixerGroup output;
    [Range(0f, 1f)] public float volume = 0.7f;
    [Range(0f, 1f)] public float footstepVolume = 0.5f;

    [Header("Pasos por modo (SDD)")]
    public StepStyle noColor = new StepStyle(2f, 1f, 1f);
    public StepStyle blue = new StepStyle(2f, 1f, 1f);
    public StepStyle red = new StepStyle(2.3f, 0.85f, 1.15f);
    public StepStyle yellow = new StepStyle(1.6f, 1.12f, 0.85f);
    [Tooltip("Velocidad mínima para que suenen pasos (m/s)")]
    public float minSpeed = 0.8f;

    [Header("Caída (v4)")]
    [Tooltip("Segundos en el aire antes de que pueda sonar la caída")]
    public float fallMinAirTime = 0.8f;
    [Tooltip("Velocidad de caída mínima (m/s) para que suene. 13 ≈ caer más de 8-9 m: no salta con saltos normales ni el Shoryuken")]
    public float fallMinSpeed = 13f;
    [Range(0f, 1f)] public float fallVolume = 0.8f;
    [Tooltip("Fundido al cortarse al tocar suelo o reaparecer (s)")]
    public float fallFadeOut = 0.12f;
    [Tooltip("✅ el clip de caída se repite mientras caes (útil si es corto)")]
    public bool loopFall = false;

    [Header("Aterrizaje (v3)")]
    [Tooltip("Si ha estado en el aire menos que esto (s), no es un aterrizaje sino un paso (subir escalones)")]
    public float minAirTimeForLanding = 0.25f;
    [Tooltip("Tiempo en el aire con el que el aterrizaje suena a tope (s). Menos = más suave")]
    public float fullLandingAirTime = 0.8f;
    [Range(0f, 1f)] public float softLandingVolume = 0.45f;

    PlayerMovement pm;
    AudioVoices steps, sfx;
    AudioSource[] glitchSources;
    int nextGlitch, lastGlitchClip = -1;
    float dist, lastGlitchTime = -99f, airTime;
    Rigidbody rb;
    AudioSource fallSource;
    bool falling;
    float fallFade;

    void Start()
    {
        pm = GetComponent<PlayerMovement>();
        steps = new AudioVoices(gameObject, 2, output);
        sfx = new AudioVoices(gameObject, 4, output);
        rb = GetComponent<Rigidbody>();
        fallSource = gameObject.AddComponent<AudioSource>();
        fallSource.playOnAwake = false;
        fallSource.outputAudioMixerGroup = output;
        glitchSources = new AudioSource[2];
        for (int i = 0; i < glitchSources.Length; i++)
        {
            glitchSources[i] = gameObject.AddComponent<AudioSource>();
            glitchSources[i].playOnAwake = false;
            glitchSources[i].outputAudioMixerGroup = output;
        }

        pm.onJump.AddListener(() => { Play(sfx, jump, volume, 2f, 1.5f, 1f, glitchChance); dist = 0f; });
        pm.onExtraJump.AddListener(() =>
        {
            bool own = doubleJump != null && doubleJump.Length > 0;
            Play(sfx, own ? doubleJump : jump, volume, 2f, 1.5f, own ? 1f : 1.25f, glitchChance);
        });
        pm.onLanded.AddListener(OnLanded);
        PlayerHurt.OnHurt += OnHurt;
        foreach (KillZone kz in FindObjectsByType<KillZone>(FindObjectsInactive.Include))
            kz.onPlayerFell.AddListener(OnFellIntoVoid);   // (v4) al reaparecer: sonido de DAÑO
    }

    void OnDestroy() { PlayerHurt.OnHurt -= OnHurt; }

    // (v3) Subir un escalón también "despega" un instante: eso es un paso, no un aterrizaje
    // (v4) La KillZone te devuelve al checkpoint: se corta la caída y suena el daño (con glitch)
    void OnFellIntoVoid()
    {
        StopFall();
        airTime = 0f;
        Play(sfx, hurt, volume, 2f, 1.5f, 1f, hurtGlitchChance);
    }

    void StartFall()
    {
        if (falling || fall == null || fall.Length == 0) return;
        AudioClip c = fall[Random.Range(0, fall.Length)];
        if (c == null) return;
        falling = true; fallFade = 0f;
        fallSource.clip = c;
        fallSource.loop = loopFall;
        fallSource.pitch = Mathf.Pow(2f, Random.Range(-1f, 1f) / 12f);
        fallSource.volume = volume * fallVolume;
        fallSource.Play();
    }

    void StopFall()
    {
        if (!falling) return;
        falling = false;
        fallFade = Mathf.Max(fallFadeOut, 0.01f);
    }

    void OnLanded()
    {
        StopFall();
        float air = airTime;
        airTime = 0f;
        dist = 0f;
        if (air < minAirTimeForLanding)
        {
            StepStyle st = Style();
            Play(steps, footsteps, footstepVolume * st.volume, 1.5f, 2f, st.pitch, footstepGlitchChance);
            return;
        }
        // Cuanto más tiempo en el aire, más fuerte (caída corta = suave)
        float k = Mathf.InverseLerp(minAirTimeForLanding, Mathf.Max(fullLandingAirTime, minAirTimeForLanding + 0.01f), air);
        Play(sfx, land, volume * Mathf.Lerp(softLandingVolume, 1f, k), 2f, 1.5f, 1f, glitchChance);
    }

    void OnHurt(float damage, Vector3 from) => Play(sfx, hurt, volume, 2f, 1.5f, 1f, hurtGlitchChance);

    // Sonido normal + (con probabilidad) glitch encima o en su lugar
    void Play(AudioVoices v, AudioClip[] clips, float vol, float semis, float db, float pitchMul, float chance)
    {
        bool doGlitch = glitch != null && glitch.Length > 0 && Random.value < chance
                        && Time.time - lastGlitchTime >= glitchCooldown;
        if (!(doGlitch && glitchReplaces)) v.Play(clips, vol, semis, db, pitchMul);
        if (doGlitch) PlayGlitch();
    }

    void PlayGlitch()
    {
        int i = Random.Range(0, glitch.Length);
        if (glitch.Length > 1 && i == lastGlitchClip) i = (i + 1) % glitch.Length;
        lastGlitchClip = i;
        if (glitch[i] == null) return;
        lastGlitchTime = Time.time;
        AudioSource s = glitchSources[nextGlitch];
        nextGlitch = (nextGlitch + 1) % glitchSources.Length;
        s.clip = glitch[i];
        s.pitch = Mathf.Pow(2f, Random.Range(-3f, 3f) / 12f);
        s.volume = Mathf.Clamp01(glitchVolume * Mathf.Pow(10f, Random.Range(-2f, 2f) / 20f));
        s.PlayDelayed(Random.Range(0f, Mathf.Max(0f, glitchMaxDelay)));
    }

    void Update()
    {
        if (pm == null) return;

        // Fundido de salida de la caída
        if (fallFade > 0f && fallSource.isPlaying)
        {
            fallSource.volume = Mathf.MoveTowards(fallSource.volume, 0f, volume * fallVolume * Time.unscaledDeltaTime / fallFade);
            if (fallSource.volume <= 0.001f) { fallSource.Stop(); fallFade = 0f; }
        }

        if (!pm.IsGrounded)
        {
            airTime += Time.deltaTime;
            float vy = rb != null ? rb.linearVelocity.y : 0f;
            if (!falling && airTime >= fallMinAirTime && -vy >= fallMinSpeed) StartFall();
            return;
        }
        if (falling) StopFall();
        if (pm.IsDashing) return;
        float speed = pm.HorizontalVelocity.magnitude;
        if (speed < minSpeed) { dist = Mathf.Min(dist, Style().stride * 0.6f); return; }

        StepStyle st = Style();
        dist += speed * Time.deltaTime;
        if (dist >= st.stride)
        {
            dist = 0f;
            Play(steps, footsteps, footstepVolume * st.volume, 1.5f, 2f, st.pitch, footstepGlitchChance);
        }
    }

    StepStyle Style()
    {
        ModeManager mm = ModeManager.Instance;
        switch (mm != null ? mm.CurrentMode : ColorMode.None)
        {
            case ColorMode.Blue: return blue;
            case ColorMode.Red: return red;
            case ColorMode.Yellow: return yellow;
            default: return noColor;
        }
    }
}
