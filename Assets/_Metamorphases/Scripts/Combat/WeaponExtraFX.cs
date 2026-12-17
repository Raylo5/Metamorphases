using UnityEngine;

// (17/12) · Efectos extra de un arma (complementa a WeaponChargeFX, que hace la carga).
// Uno por arma, en el mismo objeto que el arma. Cada apartado es opcional: deja vacío lo que no uses.
//
//  - TRAILS: Trail Renderers (estela de la espada, de los puños) que solo dejan rastro durante
//    el golpe: cada corte / puñetazo los enciende "Trail Time" segundos. También durante la
//    estocada de la espada y el Shoryuken de los guantes.
//  - ESPECIAL: un Particle System que suena mientras dura el especial (viento del Shoryuken,
//    líneas de velocidad de la estocada). Ponlo en el JUGADOR, no en el arma.
//  - CALOR (solo cañón): humo que sale más cuanto más caliente está, y chispas al bloquearse.
//
// Los Trail Renderers y Particle Systems los montas tú (ver guía 02r). Ponlos como hijos del
// MODELO del arma (así se esconden solos al cambiar de color), con Play On Awake desmarcado.
public class WeaponExtraFX : MonoBehaviour
{
    [Tooltip("El arma. Vacío = la de este objeto")]
    public WeaponBase weapon;

    [Header("Trails (estelas)")]
    [Tooltip("Espada: uno en la punta. Guantes: uno en cada puño")]
    public TrailRenderer[] trails;
    [Tooltip("Segundos que deja rastro cada golpe (espada ≈ 0,25 · puñetazo ≈ 0,12)")]
    public float trailTime = 0.25f;
    [Tooltip("Pone los trails en el mismo layer que el modelo del arma (si los brazos se dibujan aparte)")]
    public bool matchModelLayer = true;

    [Header("Especial (estocada / Shoryuken)")]
    [Tooltip("Partículas mientras dura el especial. En el jugador, con Simulation Space: Local")]
    public ParticleSystem specialLoop;
    [Tooltip("Si el arma no dice cuánto dura su especial (cañón), segundos que suena")]
    public float specialFallbackTime = 0.3f;

    [Header("Calor (solo cañón)")]
    [Tooltip("Humo en la boca del cañón (Looping ✅)")]
    public ParticleSystem heatSmoke;
    [Tooltip("Por debajo de este calor (0-1) no sale humo")]
    [Range(0f, 1f)] public float smokeStartHeat = 0.4f;
    [Tooltip("Partículas por segundo con el calor al máximo")]
    public float smokeMaxRate = 14f;
    [Tooltip("Partículas por segundo mientras está bloqueado (sobrecalentado)")]
    public float smokeOverheatRate = 22f;
    [Tooltip("Chispas al bloquearse (Burst, Looping ❌)")]
    public ParticleSystem overheatSparks;

    float trailTimer;
    float specialTimer;
    SwordWeapon sword;
    GlovesWeapon gloves;
    CannonWeapon cannon;

    void Start()
    {
        if (weapon == null) weapon = GetComponent<WeaponBase>();
        if (weapon == null) { enabled = false; return; }
        sword = weapon as SwordWeapon;
        gloves = weapon as GlovesWeapon;
        cannon = weapon as CannonWeapon;

        SetTrails(false, true);
        if (matchModelLayer && weapon.model != null && trails != null)
            foreach (TrailRenderer tr in trails) if (tr != null) tr.gameObject.layer = weapon.model.layer;

        if (specialLoop != null) specialLoop.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (heatSmoke != null) heatSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        weapon.onAttack.AddListener(() => trailTimer = trailTime);
        weapon.onChargedAttack.AddListener(() => { trailTimer = trailTime; specialTimer = specialFallbackTime; });
        weapon.onUnequip.AddListener(() => { trailTimer = 0f; specialTimer = 0f; });
        if (cannon != null && overheatSparks != null) cannon.onOverheat.AddListener(() => overheatSparks.Play(true));
    }

    void Update()
    {
        float dt = Time.deltaTime;
        trailTimer -= dt;
        specialTimer -= dt;

        // ¿Está haciendo el especial? Espada y guantes lo dicen; si no, se usa el temporizador
        bool special = (sword != null && sword.IsDashing) || (gloves != null && gloves.IsUppercutting)
                       || (sword == null && gloves == null && specialTimer > 0f);

        SetTrails(weapon.IsEquipped && (trailTimer > 0f || special), false);
        UpdateSpecial(weapon.IsEquipped && special);
        UpdateHeat();
    }

    void SetTrails(bool on, bool clear)
    {
        if (trails == null) return;
        foreach (TrailRenderer tr in trails)
        {
            if (tr == null) continue;
            if (tr.emitting != on) tr.emitting = on;
            if (clear) tr.Clear();
        }
    }

    void UpdateSpecial(bool on)
    {
        if (specialLoop == null) return;
        if (on && !specialLoop.isEmitting) specialLoop.Play(true);
        else if (!on && specialLoop.isEmitting) specialLoop.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    void UpdateHeat()
    {
        if (cannon == null || heatSmoke == null) return;

        float rate = 0f;
        if (cannon.IsEquipped)
        {
            if (cannon.Overheated) rate = smokeOverheatRate;
            else if (cannon.Heat > smokeStartHeat) rate = Mathf.Lerp(0f, smokeMaxRate, Mathf.InverseLerp(smokeStartHeat, 1f, cannon.Heat));
        }

        var em = heatSmoke.emission;
        em.rateOverTimeMultiplier = rate;
        if (rate > 0.01f && !heatSmoke.isEmitting) heatSmoke.Play(true);
        else if (rate <= 0.01f && heatSmoke.isEmitting) heatSmoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }
}
