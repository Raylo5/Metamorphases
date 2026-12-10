using UnityEngine;

// (11/12) · Partículas de la carga de un arma. Uno por arma (espada, cañón, guantes).
// - Charge Loop: emite mientras carga; más partículas (y más rápidas) cuanto más cargado.
// - Ready Burst: estallido corto cuando la carga está completa.
// - Release Burst: al soltar el especial (estocada, orbe, Shoryuken).
// - Cancel Puff (opcional): al soltar antes de tiempo.
// Los sistemas de partículas los hace Jan (ver guía 02i, parte E). Ponlos como hijos del MODELO del arma
// (así se esconden solos al cambiar de color) con Play On Awake desmarcado.
public class WeaponChargeFX : MonoBehaviour
{
    [Tooltip("El arma. Vacío = la de este objeto")]
    public WeaponBase weapon;

    [Header("Mientras carga")]
    public ParticleSystem chargeLoop;
    [Tooltip("Partículas por segundo al empezar y con la carga llena")]
    public float minRate = 6f;
    public float maxRate = 40f;
    [Tooltip("Multiplica la velocidad de las partículas con la carga (1 = igual)")]
    public float maxSpeedMultiplier = 1.5f;

    [Header("Momentos")]
    public ParticleSystem readyBurst;
    public ParticleSystem releaseBurst;
    public ParticleSystem cancelPuff;

    float baseSpeed = 1f;

    void Start()
    {
        if (weapon == null) weapon = GetComponent<WeaponBase>();
        if (weapon == null) { enabled = false; return; }

        if (chargeLoop != null)
        {
            var main = chargeLoop.main;
            baseSpeed = main.startSpeedMultiplier;
            chargeLoop.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        weapon.onChargeStart.AddListener(() => { if (chargeLoop != null) chargeLoop.Play(true); });
        weapon.onChargeReady.AddListener(() => Burst(readyBurst));
        weapon.onChargedAttack.AddListener(() => { StopLoop(); Burst(releaseBurst); });
        weapon.onChargeCancel.AddListener(() => { StopLoop(); Burst(cancelPuff); });
    }

    void Update()
    {
        if (chargeLoop == null) return;
        if (weapon.IsCharging)
        {
            float p = weapon.ChargeProgress;
            var em = chargeLoop.emission;
            em.rateOverTimeMultiplier = Mathf.Lerp(minRate, maxRate, p);
            var main = chargeLoop.main;
            main.startSpeedMultiplier = baseSpeed * Mathf.Lerp(1f, maxSpeedMultiplier, p);
        }
        else if (chargeLoop.isEmitting) StopLoop();   // por si se ha cortado sin evento (cambio de arma)
    }

    void StopLoop()
    {
        if (chargeLoop != null) chargeLoop.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    static void Burst(ParticleSystem ps)
    {
        if (ps == null) return;
        ps.Play(true);   // en los "burst" pon Emission → Bursts (p. ej. 20 partículas en el tiempo 0) y Looping ❌
    }
}
