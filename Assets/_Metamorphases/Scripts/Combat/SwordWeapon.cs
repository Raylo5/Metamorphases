using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// T013 · Espada (modo Azul, mano izquierda). Combo de 3 cortes.
// Pulsar ataque = corte. Si vuelves a pulsar durante un corte, el siguiente se encadena.
// Si tardas más que "Combo Window" en volver a pulsar, el combo vuelve al 1er corte.
// El 3er corte es más lento, hace más daño y es de tipo Heavy (SDD: más largo y grave).
// T022 · Click derecho mantenido = bloqueo: la espada se pone en guardia (horizontal delante)
//        y no se puede atacar mientras se bloquea. IsBlocking queda para los enemigos/proyectiles.
// T023 (10/12) · Mantener ataque = cargar el dash-estocada (2 s desde que se pulsa): la espada se pone horizontal
//        y tiembla cuando está lista. Al soltar: dash horizontal en la dirección en la que miras (también en el
//        aire, para cruzar huecos) que golpea con tipo Charged todo lo que atraviesa (un golpe por objeto).
public class SwordWeapon : WeaponBase
{
    [System.Serializable]
    public class Slash
    {
        [Tooltip("Duración total del corte (s)")] public float duration = 0.35f;
        [Tooltip("Momento del corte en que golpea (s)")] public float hitTime = 0.12f;
        public float damage = 1f;
        public AttackType type = AttackType.Basic;
        [Tooltip("Giro del modelo al empezar el corte")] public Vector3 startEuler;
        [Tooltip("Giro del modelo al terminar el corte")] public Vector3 endEuler;
    }

    [Header("Combo")]
    public Slash[] combo = new Slash[]
    {
        new Slash { duration = 0.35f, hitTime = 0.12f, damage = 1f, startEuler = new Vector3(0, -70, -20), endEuler = new Vector3(0, 60, 10) },
        new Slash { duration = 0.35f, hitTime = 0.12f, damage = 1f, startEuler = new Vector3(0, 60, 20),  endEuler = new Vector3(0, -70, -10) },
        new Slash { duration = 0.6f,  hitTime = 0.28f, damage = 2f, type = AttackType.Heavy, startEuler = new Vector3(-80, 0, 0), endEuler = new Vector3(60, 0, 0) },
    };
    [Tooltip("Tiempo para encadenar el siguiente corte tras acabar uno")]
    public float comboWindow = 0.5f;

    [Header("Hitbox (caja delante de la cámara)")]
    public Vector3 hitboxSize = new Vector3(1.8f, 1.4f, 2.2f);
    [Tooltip("Distancia del centro de la caja a la cámara")]
    public float hitboxDistance = 1.3f;

    [Header("Animación provisional")]
    [Tooltip("Pivote que gira al cortar (el padre del modelo). Si está vacío, usa el modelo")]
    public Transform swingPivot;

    [Header("Bloqueo (click derecho) · T022")]
    [Tooltip("Giro del pivote en guardia (sobre el reposo). Z negativa = la hoja se tumba hacia la derecha")]
    public Vector3 blockEuler = new Vector3(-12f, 15f, -65f);
    [Tooltip("Rapidez con la que se pone en guardia y vuelve")]
    public float blockSpeed = 7f;

    [Header("Dash-estocada cargado · T023")]
    [Tooltip("Segundos desde que se pulsa hasta que está cargado (incluye el 'Hold Threshold')")]
    public float chargeTime = 2f;
    [Tooltip("Velocidad del jugador mientras carga (fracción de la normal)")]
    [Range(0.05f, 1f)] public float chargeMoveSpeed = 0.35f;
    [Tooltip("Velocidad del dash (m/s). Distancia = velocidad × duración")]
    public float dashSpeed = 24f;
    [Tooltip("Duración del dash (s). 24 × 0,25 = 6 m")]
    public float dashDuration = 0.25f;
    public float dashDamage = 3f;
    [Tooltip("Caja de golpe del dash, delante del jugador en la dirección del dash")]
    public Vector3 dashHitboxSize = new Vector3(1.4f, 1.6f, 1.6f);
    public float dashHitboxDistance = 0.9f;
    [Tooltip("Giro del pivote al cargar (sobre el reposo): la espada horizontal apuntando al frente")]
    public Vector3 chargeEuler = new Vector3(0f, -20f, -80f);
    [Tooltip("Rapidez con la que se pone horizontal al cargar")]
    public float chargePoseSpeed = 5f;
    [Tooltip("Temblor de la espada cuando la carga está lista (grados)")]
    public float readyShake = 2.5f;
    [Tooltip("Temblor mientras carga (grados): empieza en 0 y crece con la carga hasta este valor. " +
             "Al llenarse salta a 'Ready Shake'")]
    public float chargingShake = 1f;
    [Tooltip("Segundos desde que empieza la carga hasta que empieza a temblar (lo que dura tu animación de colocarse)")]
    public float chargingShakeDelay = 0.35f;
    [Tooltip("Cuánto se echa la espada hacia atrás (hacia el jugador) mientras carga, en metros. " +
             "Empieza tras 'Charging Shake Delay' y se para al estar cargada del todo")]
    public float chargePullBack = 0.06f;
    [Tooltip("Cuánto avanza la espada durante la estocada (m)")]
    public float thrustDistance = 0.35f;

    [Header("Eventos extra")]
    public UnityEvent<int> onSlash;   // 0, 1 o 2 (para que el 3er corte suene distinto)
    public UnityEvent onBlockStart;   // sonido de bloqueo (SDD)
    public UnityEvent onBlockEnd;
    public UnityEvent onDashStrike;   // sale el dash

    public bool IsBlocking { get; private set; }
    public bool IsDashing => dashing;
    protected override float ChargeMoveMultiplier => chargeMoveSpeed;
    bool dashing;
    float chargeT;                     // 0 = reposo, 1 = horizontal (carga)
    float chargeShakeTimer;            // tiempo cargando (para empezar a temblar tras colocarse)
    float pullBack;                    // retroceso actual de la carga (m)
    Vector3 pivotRestPos;
    float blockT;                      // 0 = reposo, 1 = en guardia
    bool blockHeld;

    int nextIndex;
    float comboTimer;
    bool attacking, queued;
    Quaternion restRotation;

    public override void Init(Transform aimTransform, LayerMask mask)
    {
        base.Init(aimTransform, mask);
        if (swingPivot == null && model != null) swingPivot = model.transform;
        if (swingPivot != null) { restRotation = swingPivot.localRotation; pivotRestPos = swingPivot.localPosition; }
    }

    public override void Unequip(bool silent = false)
    {
        base.Unequip(silent);
        attacking = queued = false;
        nextIndex = 0;
        blockHeld = false; blockT = 0f; chargeT = 0f; pullBack = 0f; chargeShakeTimer = 0f;
        if (dashing && player != null) player.CancelDash();
        dashing = false;
        if (swingPivot != null) swingPivot.localPosition = pivotRestPos;
        if (IsBlocking) { IsBlocking = false; if (!silent) onBlockEnd?.Invoke(); }
        if (swingPivot != null) swingPivot.localRotation = restRotation;
        AnimReset();
    }

    // Click derecho (lo llama WeaponController antes que Tick)
    public override void TickSecondary(bool pressed, bool held, bool released) => blockHeld = held;

    public override void Tick(bool attackPressed, bool attackHeld, bool attackReleased)
    {
        if (!attacking && comboTimer > 0f)
        {
            comboTimer -= Time.deltaTime;
            if (comboTimer <= 0f) nextIndex = 0;   // se ha tardado demasiado: combo reiniciado
        }

        if (dashing) return;                        // durante el dash manda la corrutina

        // --- Carga del dash: no se puede bloqueando ---
        if (TickCharge(attackPressed, attackHeld, attackReleased, !blockHeld, chargeTime) == ChargeResult.Released)
        {
            StopAllCoroutines();
            attacking = queued = false;
            StartCoroutine(DoDash());
            return;
        }
        if (IsCharging) { queued = false; nextIndex = 0; comboTimer = 0f; }
        AnimBool("Charging", IsCharging);

        // --- Bloqueo: solo cuando no se está cortando ---
        bool wantBlock = blockHeld && !attacking;
        if (wantBlock != IsBlocking)
        {
            IsBlocking = wantBlock;
            if (IsBlocking) { queued = false; onBlockStart?.Invoke(); }
            else onBlockEnd?.Invoke();
        }
        if (!attacking && swingPivot != null)
        {
            blockT = Mathf.MoveTowards(blockT, IsBlocking ? 1f : 0f, blockSpeed * Time.deltaTime);
            chargeT = Mathf.MoveTowards(chargeT, IsCharging ? 1f : 0f, chargePoseSpeed * Time.deltaTime);
            float k = blockT * blockT * (3f - 2f * blockT);   // suavizado
            float kc = UseAnimator ? 0f : chargeT * chargeT * (3f - 2f * chargeT);   // con Animator, la pose la pone la animación
            Quaternion pose = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(blockEuler), k)
                            * Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(chargeEuler), kc);
            // Temblor: crece poco a poco mientras carga (tras colocarse) y es máximo al estar lista
            chargeShakeTimer = IsCharging ? chargeShakeTimer + Time.deltaTime : 0f;
            float shake = 0f;
            if (IsChargeReady) shake = readyShake;
            else if (IsCharging && chargeShakeTimer > chargingShakeDelay)
            {
                float ramp = Mathf.Clamp01((chargeShakeTimer - chargingShakeDelay) / 0.2f);   // entra suave
                shake = chargingShake * ramp * Mathf.Lerp(0.3f, 1f, ChargeProgress);
            }
            if (shake > 0f) pose *= Quaternion.Euler(Random.insideUnitSphere * shake);
            swingPivot.localRotation = restRotation * pose;

            // Retroceso: se va echando hacia atrás mientras carga y se para al llenarse (se queda ahí).
            // Al soltar o cancelar vuelve a su sitio.
            if (IsCharging)
            {
                float span = Mathf.Max(chargeTime - holdThreshold - chargingShakeDelay, 0.05f);
                pullBack = chargePullBack * Mathf.SmoothStep(0f, 1f, (chargeShakeTimer - chargingShakeDelay) / span);
            }
            else pullBack = Mathf.MoveTowards(pullBack, 0f, 1.5f * Time.deltaTime);
            swingPivot.localPosition = pivotRestPos + Vector3.back * pullBack;
        }
        if (IsBlocking || IsCharging) return;       // en guardia o cargando no se corta

        if (!attackPressed) return;
        if (attacking) queued = true;               // se encadena al acabar el corte actual
        else StartCoroutine(DoSlash(nextIndex));
    }

    IEnumerator DoSlash(int index)
    {
        attacking = true;
        queued = false;
        Slash s = combo[index];
        onAttack?.Invoke();
        onSlash?.Invoke(index);
        AnimTrigger("Slash" + (index + 1));   // Slash1, Slash2, Slash3
        bool anim = UseAnimator;

        float t = 0f;
        bool hitDone = false;
        while (t < s.duration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / s.duration);
            if (swingPivot != null && !anim)
                swingPivot.localRotation = restRotation * Quaternion.Slerp(Quaternion.Euler(s.startEuler), Quaternion.Euler(s.endEuler), EaseOut(k));

            if (!hitDone && t >= s.hitTime)
            {
                hitDone = true;
                DoHitbox(s);
            }
            yield return null;
        }
        if (swingPivot != null) swingPivot.localRotation = restRotation;

        attacking = false;
        bool wasLast = index >= combo.Length - 1;
        nextIndex = wasLast ? 0 : index + 1;
        comboTimer = wasLast ? 0f : comboWindow;

        if (queued && !wasLast) StartCoroutine(DoSlash(nextIndex));
        queued = false;
    }

    IEnumerator DoDash()
    {
        dashing = true;
        onChargedAttack?.Invoke();
        onDashStrike?.Invoke();
        AnimBool("Charging", false);
        AnimTrigger("Dash");
        bool anim = UseAnimator;
        pullBack = 0f;
        if (swingPivot != null) swingPivot.localPosition = pivotRestPos;   // suelta el retroceso de golpe

        // Dirección horizontal de la mirada (si miras recto abajo/arriba, se usa el "arriba" de la cámara)
        Vector3 dir = Vector3.ProjectOnPlane(aim.forward, Vector3.up);
        if (dir.sqrMagnitude < 0.0001f) dir = Vector3.ProjectOnPlane(aim.up, Vector3.up);
        dir.Normalize();
        if (player != null) player.Dash(dir * dashSpeed, dashDuration);

        var done = new HashSet<IHittable>();
        Quaternion horizontal = restRotation * Quaternion.Euler(chargeEuler);
        float t = 0f;
        while (t < dashDuration)
        {
            t += Time.deltaTime;
            if (swingPivot != null && !anim)
            {
                swingPivot.localRotation = horizontal;
                swingPivot.localPosition = pivotRestPos + Vector3.forward * thrustDistance;
            }
            Vector3 center = aim.position + dir * dashHitboxDistance;
            Collider[] cols = Physics.OverlapBox(center, dashHitboxSize * 0.5f, Quaternion.LookRotation(dir), hitMask, QueryTriggerInteraction.Ignore);
            HitColliders(cols, AttackType.Charged, dashDamage, done);

            // Si el dash se ha cortado (ha chocado con una pared), acabamos ya
            if (player != null && !player.IsDashing && t > Time.deltaTime) break;
            yield return null;
        }

        // Vuelta al reposo
        float back = 0f;
        while (back < 0.15f)
        {
            back += Time.deltaTime;
            float k = back / 0.15f;
            if (swingPivot != null && !anim)
            {
                swingPivot.localRotation = Quaternion.Slerp(horizontal, restRotation, k);
                swingPivot.localPosition = Vector3.Lerp(pivotRestPos + Vector3.forward * thrustDistance, pivotRestPos, k);
            }
            yield return null;
        }
        if (swingPivot != null) { swingPivot.localRotation = restRotation; swingPivot.localPosition = pivotRestPos; }
        chargeT = 0f;
        dashing = false;
    }

    void DoHitbox(Slash s)
    {
        Vector3 center = aim.position + aim.forward * hitboxDistance;
        Collider[] cols = Physics.OverlapBox(center, hitboxSize * 0.5f, aim.rotation, hitMask, QueryTriggerInteraction.Ignore);
        HitColliders(cols, s.type, s.damage);
    }

    static float EaseOut(float k) => 1f - (1f - k) * (1f - k);

    void OnDrawGizmosSelected()
    {
        Transform a = aim != null ? aim : (Camera.main != null ? Camera.main.transform : null);
        if (a == null) return;
        Gizmos.color = new Color(0.2f, 0.4f, 1f, 0.35f);
        Gizmos.matrix = Matrix4x4.TRS(a.position + a.forward * hitboxDistance, a.rotation, Vector3.one);
        Gizmos.DrawCube(Vector3.zero, hitboxSize);
    }
}
