using UnityEngine;
using UnityEngine.Audio;

// T048 (16/12) · Sonidos del JUGADOR. Se engancha solo a PlayerMovement, PlayerHurt y las KillZone.
//   · Pasos por distancia recorrida en el suelo, distintos según el modo (SDD):
//       azul neutral · rojo más pesado (más grave, pasos más largos) · amarillo ligero y rápido
//   · Salto · doble salto (distinto, SDD) · aterrizaje · daño (láser, proyectil) · caída al vacío
// Montaje: en el objeto del jugador (el que tiene PlayerMovement) → este script → clips (3-5 variaciones)
//          → Output = grupo SFX.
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
    public AudioClip[] fall;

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

    PlayerMovement pm;
    AudioVoices steps, sfx;
    float dist;

    void Start()
    {
        pm = GetComponent<PlayerMovement>();
        steps = new AudioVoices(gameObject, 2, output);
        sfx = new AudioVoices(gameObject, 4, output);

        pm.onJump.AddListener(() => { sfx.Play(jump, volume, 2f, 1.5f); dist = 0f; });
        pm.onExtraJump.AddListener(() => { sfx.Play(doubleJump.Length > 0 ? doubleJump : jump, volume, 2f, 1.5f, doubleJump.Length > 0 ? 1f : 1.25f); });
        pm.onLanded.AddListener(() => { sfx.Play(land, volume, 2f, 1.5f); dist = 0f; });
        PlayerHurt.OnHurt += OnHurt;
        foreach (KillZone kz in FindObjectsByType<KillZone>(FindObjectsInactive.Include))
            kz.onPlayerFell.AddListener(() => sfx.Play(fall, volume));
    }

    void OnDestroy() { PlayerHurt.OnHurt -= OnHurt; }

    void OnHurt(float damage, Vector3 from) => sfx.Play(hurt, volume, 2f, 1.5f);

    void Update()
    {
        if (pm == null || !pm.IsGrounded || pm.IsDashing) return;
        float speed = pm.HorizontalVelocity.magnitude;
        if (speed < minSpeed) { dist = Mathf.Min(dist, Style().stride * 0.6f); return; }

        StepStyle st = Style();
        dist += speed * Time.deltaTime;
        if (dist >= st.stride)
        {
            dist = 0f;
            steps.Play(footsteps, footstepVolume * st.volume, 1.5f, 2f, st.pitch);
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
