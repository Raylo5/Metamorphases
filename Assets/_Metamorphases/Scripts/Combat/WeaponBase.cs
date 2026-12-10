using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// Base común de las 3 armas. Cada arma concreta (espada, cañón, guantes) hereda de aquí
// y solo tiene que decidir qué hace en Tick() con el botón de ataque.
// (10/12) Regla común de las 3 armas: PULSAR = ataque normal · MANTENER = cargar · SOLTAR cargado = especial.
//         La carga la lleva TickCharge() (aquí) para que las 3 se comporten igual.
public abstract class WeaponBase : MonoBehaviour
{
    [Header("Arma")]
    [Tooltip("Color/modo al que pertenece esta arma")]
    public ColorMode mode = ColorMode.Blue;
    [Tooltip("Modelo visual del arma (se enciende al equiparla). Si se deja vacío, usa el primer hijo de este objeto")]
    public GameObject model;

    [Header("Eventos (sonidos, partículas...)")]
    public UnityEvent onEquip;
    public UnityEvent onUnequip;
    public UnityEvent onAttack;   // cada corte / disparo / puñetazo
    public UnityEvent onHit;      // cuando golpea algo que puede recibir golpes

    [Header("Animaciones (T038–T040, opcional)")]
    [Tooltip("Animator con las animaciones del arma. Vacío = animación provisional por código. " +
             "Parámetros que usa: ver la guía 02i (Slash1-3, Charging, Dash, Shoryuken)")]
    public Animator animator;

    [Header("Carga (mantener ataque) · común a las 3 armas")]
    [Tooltip("Segundos manteniendo el ataque hasta que EMPIEZA la carga. Por debajo, es solo una pulsación normal")]
    public float holdThreshold = 0.25f;
    public UnityEvent onChargeStart;    // empieza el loop de carga (SDD: pitch ascendente)
    public UnityEvent onChargeReady;    // carga completa ("listo")
    public UnityEvent onChargeCancel;   // se suelta antes de tiempo o se interrumpe
    public UnityEvent onChargedAttack;  // sale el ataque especial
    [Tooltip("Si está marcado, el especial sale solo al llenarse la carga (sin soltar). " +
             "Desmarcado = hay que soltar (permite cargar en el suelo y soltar en el aire)")]
    public bool releaseWhenReady = false;

    public bool IsEquipped { get; private set; }
    public bool IsCharging { get; private set; }
    public bool IsChargeReady { get; private set; }
    public float ChargeProgress { get; private set; }   // 0..1 (para HUD, sonido, brillo)

    protected Transform aim;      // la cámara: desde donde se apunta
    protected LayerMask hitMask;
    protected PlayerMovement player;   // para dash, retroceso, Shoryuken y sprint

    bool holding;
    float holdTimer;

    public virtual void Init(Transform aimTransform, LayerMask mask)
    {
        aim = aimTransform;
        hitMask = mask;
        if (player == null) player = GetComponentInParent<PlayerMovement>();
        if (player == null) player = FindAnyObjectByType<PlayerMovement>();
        // Si no se ha arrastrado el modelo, se usa el primer hijo (p. ej. SwingPivot o el FBX del arma)
        if (model == null && transform.childCount > 0) model = transform.GetChild(0).gameObject;
    }

    public virtual void Equip()
    {
        IsEquipped = true;
        if (model != null) model.SetActive(true);
        onEquip?.Invoke();
    }

    public virtual void Unequip(bool silent = false)
    {
        IsEquipped = false;
        StopAllCoroutines();
        CancelCharge(silent: true);
        if (model != null) model.SetActive(false);
        if (!silent) onUnequip?.Invoke();
    }

    // Lo llama WeaponController cada frame mientras el arma está equipada.
    public abstract void Tick(bool attackPressed, bool attackHeld, bool attackReleased);

    // Click derecho (ataque secundario). Se llama ANTES que Tick. Por defecto no hace nada:
    // cada arma lo usa a su manera (cañón: apuntar · espada: bloquear).
    public virtual void TickSecondary(bool pressed, bool held, bool released) { }

    // ---------- Carga (mantener el ataque) ----------

    protected enum ChargeResult { None, Released }

    // Velocidad del jugador mientras carga (1 = no se ralentiza). La espada y los guantes lo cambian.
    protected virtual float ChargeMoveMultiplier => 1f;
    const float ChargeSlowTime = 0.2f;   // segundos que tarda en frenar al empezar a cargar

    // Llamar cada frame desde Tick(). totalTime = segundos desde que se pulsa hasta tenerlo cargado.
    // allowed = false impide empezar (y corta una carga en marcha).
    // Devuelve Released el frame en que se suelta con la carga completa: entonces el arma hace su especial
    // (y lanza onChargedAttack cuando de verdad sale).
    protected ChargeResult TickCharge(bool pressed, bool held, bool released, bool allowed, float totalTime)
    {
        if (pressed && allowed) { holding = true; holdTimer = 0f; }
        if (!holding) return ChargeResult.None;
        if (!allowed) { CancelCharge(); return ChargeResult.None; }

        if (held && !released)
        {
            holdTimer += Time.deltaTime;
            if (!IsCharging && holdTimer >= holdThreshold) { IsCharging = true; onChargeStart?.Invoke(); }
            if (IsCharging)
            {
                if (player != null)
                    player.ChargeSpeedMultiplier = Mathf.MoveTowards(player.ChargeSpeedMultiplier, ChargeMoveMultiplier,
                                                                     Time.deltaTime / ChargeSlowTime);
                float span = Mathf.Max(totalTime - holdThreshold, 0.01f);
                ChargeProgress = Mathf.Clamp01((holdTimer - holdThreshold) / span);
                if (!IsChargeReady && ChargeProgress >= 1f)
                {
                    IsChargeReady = true;
                    onChargeReady?.Invoke();
                    if (releaseWhenReady) { ResetCharge(); return ChargeResult.Released; }
                }
            }
            return ChargeResult.None;
        }

        // Se ha soltado
        bool ready = IsChargeReady, wasCharging = IsCharging;
        ResetCharge();
        if (ready) return ChargeResult.Released;
        if (wasCharging) onChargeCancel?.Invoke();
        return ChargeResult.None;
    }

    // Corta la carga (rueda de colores abierta, pausa, cambio de arma...)
    public void CancelCharge(bool silent = false)
    {
        bool was = IsCharging;
        ResetCharge();
        if (was && !silent) onChargeCancel?.Invoke();
    }

    void ResetCharge()
    {
        holding = false; holdTimer = 0f;
        IsCharging = IsChargeReady = false;
        ChargeProgress = 0f;
        if (player != null) player.ChargeSpeedMultiplier = 1f;
    }

    // ---------- Animator (opcional) ----------

    // true si hay un Animator con controller: entonces el arma NO mueve las piezas por código
    // en los ataques que tienen animación (cada arma decide cuáles).
    protected bool UseAnimator => animator != null && animator.runtimeAnimatorController != null && animator.isActiveAndEnabled;

    HashSet<string> animParams;

    bool HasParam(string name)
    {
        if (animParams == null)
        {
            if (!animator.isInitialized) return false;
            animParams = new HashSet<string>();
            foreach (AnimatorControllerParameter p in animator.parameters) animParams.Add(p.name);
        }
        return animParams.Contains(name);
    }

    protected void AnimTrigger(string name)
    {
        if (UseAnimator && HasParam(name)) animator.SetTrigger(name);
    }

    protected void AnimBool(string name, bool value)
    {
        if (UseAnimator && HasParam(name) && animator.GetBool(name) != value) animator.SetBool(name, value);
    }

    // Vuelve el Animator a su estado inicial (al guardar el arma)
    protected void AnimReset()
    {
        if (animator == null || !animator.isActiveAndEnabled) return;
        animator.Rebind();
        animator.Update(0f);
    }

    // ---------- Ayudas para golpear ----------

    protected static bool IsPlayer(Collider c) => c.GetComponentInParent<PlayerMovement>() != null;

    // Golpea a todo lo que haya dentro de una lista de colliders (una vez por objeto).
    protected int HitColliders(Collider[] cols, AttackType type, float damage)
        => HitColliders(cols, type, damage, new HashSet<IHittable>());

    // Igual, pero recordando a quién se ha golpeado ya (dash y Shoryuken: un golpe por objeto en todo el ataque).
    protected int HitColliders(Collider[] cols, AttackType type, float damage, HashSet<IHittable> done)
    {
        int count = 0;
        foreach (Collider c in cols)
        {
            if (c == null || IsPlayer(c)) continue;
            IHittable h = c.GetComponentInParent<IHittable>();
            if (h == null || done.Contains(h)) continue;
            done.Add(h);
            Vector3 point = c.ClosestPointOnBounds(aim.position); // seguro con cualquier collider
            h.OnHit(new HitInfo(mode, type, damage, point, aim.forward));
            count++;
        }
        if (count > 0) onHit?.Invoke();
        return count;
    }

    // Golpea a lo que tenga un RaycastHit concreto (cañón).
    protected bool HitRaycast(RaycastHit rh, AttackType type, float damage)
    {
        IHittable h = rh.collider.GetComponentInParent<IHittable>();
        if (h == null) return false;
        h.OnHit(new HitInfo(mode, type, damage, rh.point, aim.forward));
        onHit?.Invoke();
        return true;
    }
}
