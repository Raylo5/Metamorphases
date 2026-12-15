using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// T015 · Guantes (modo Amarillo, ambas manos). (10/12) Cada pulsación = un puñetazo, alternando manos.
//        Pulsando rápido sale la ráfaga (como mucho, uno cada "Punch Interval"; con buffer para no perder clics).
//        Cada puñetazo golpea lo que haya en una esfera justo delante de la cámara.
// T027 (10/12) · Click derecho o Shift mantenido = correr. Gasta stamina mientras te mueves; al soltar se recupera
//        tras una pausa. Penalización si se vacía (GDD): quedas "agotado" hasta que se llena del todo; mientras,
//        no puedes correr, se recupera más lento y te mueves más lento.
// T028 (10/12) · Mantener ataque = cargar el Shoryuken (1,5 s desde que se pulsa): el puño derecho baja y tiembla.
//        Al soltar: el jugador sale disparado hacia arriba y el puño sube golpeando (tipo Charged) todo lo que toca.
//        En el aire solo se puede hacer una vez hasta volver a tocar el suelo.
public class GlovesWeapon : WeaponBase
{
    [Header("Puñetazos")]
    [Tooltip("Tiempo mínimo entre puñetazo y puñetazo (s)")]
    public float punchInterval = 0.12f;
    [Tooltip("Si pulsas un poco antes de poder pegar, el puñetazo se guarda este tiempo (s)")]
    public float inputBuffer = 0.15f;
    public float damage = 0.5f;
    [Tooltip("Distancia del centro del golpe a la cámara")]
    public float reach = 1.1f;
    public float radius = 0.6f;

    [Header("Manos (animación provisional)")]
    public Transform leftHand;
    public Transform rightHand;
    public float punchDistance = 0.35f;
    public float returnSpeed = 20f;

    [Header("Stamina / correr · T027")]
    [Tooltip("Segundos que se puede correr con la stamina llena")]
    public float staminaMax = 3f;
    [Tooltip("Multiplica la velocidad del modo mientras corres")]
    public float sprintMultiplier = 1.6f;
    [Tooltip("Espera tras dejar de correr antes de recuperar (s)")]
    public float regenDelay = 0.6f;
    [Tooltip("Stamina recuperada por segundo (en segundos de carrera)")]
    public float regenRate = 1.2f;
    [Header("Penalización al vaciarse · T027")]
    [Tooltip("Fracción (0-1) que hay que recuperar para dejar de estar agotado (1 = hasta llenarse)")]
    [Range(0f, 1f)] public float exhaustedRecover = 1f;
    [Tooltip("Agotado: la recuperación va a esta fracción de la normal")]
    [Range(0.05f, 1f)] public float exhaustedRegenFactor = 0.5f;
    [Tooltip("Agotado: multiplica la velocidad del modo (menos ágil)")]
    [Range(0.3f, 1f)] public float exhaustedSpeedMultiplier = 0.8f;
    [Tooltip("Shift también sirve para correr (además del click derecho)")]
    public bool sprintWithShift = true;
    [Header("Doble salto (15/12)")]
    [Tooltip("Desmarcado = con los guantes NO hay doble salto (aunque MD_Yellow tenga Extra Jumps = 1)")]
    public bool allowDoubleJump = true;

    [Tooltip("(15/12) Solo se corre en el suelo: en el aire no se empieza a correr ni se gasta stamina " +
             "(si saltas corriendo conservas el impulso del despegue, pero no aceleras más)")]
    public bool sprintOnlyOnGround = true;

    [Header("Shoryuken · T028")]
    [Tooltip("Segundos desde que se pulsa hasta que está cargado (incluye el 'Hold Threshold')")]
    public float chargeTime = 1.5f;
    [Tooltip("Velocidad del jugador mientras carga (fracción de la normal). Cargando no se puede correr")]
    [Range(0.05f, 1f)] public float chargeMoveSpeed = 0.35f;
    [Tooltip("Velocidad hacia arriba al salir disparado (m/s). Salto normal amarillo ≈ 5")]
    public float launchSpeed = 12f;
    [Tooltip("Velocidad hacia delante al salir disparado (m/s)")]
    public float launchForward = 2f;
    public float shoryukenDamage = 3f;
    [Tooltip("Tiempo durante el que el puño golpea mientras sube (s)")]
    public float shoryukenHitTime = 0.35f;
    [Tooltip("Esfera del golpe: delante y un poco por encima de la cámara")]
    public float shoryukenReach = 0.8f;
    public float shoryukenHeight = 0.5f;
    public float shoryukenRadius = 0.9f;
    [Tooltip("Se puede hacer en el aire (una vez hasta volver a tocar el suelo)")]
    public bool allowInAir = true;
    [Tooltip("Al hacerlo desde el suelo, se conserva el doble salto")]
    public bool keepDoubleJump = true;
    [Tooltip("Dónde se pone el puño derecho mientras carga (local, sobre el reposo)")]
    public Vector3 chargeHandOffset = new Vector3(0f, -0.1f, -0.12f);
    [Tooltip("Cuánto sube el puño derecho en el golpe (local)")]
    public Vector3 uppercutHandOffset = new Vector3(-0.08f, 0.45f, 0.25f);
    [Tooltip("Temblor del puño cuando la carga está lista (m)")]
    public float readyShake = 0.01f;

    [Header("Eventos extra")]
    public UnityEvent onSprintStart;
    public UnityEvent onSprintEnd;
    public UnityEvent onExhausted;    // se ha vaciado (jadeo)
    public UnityEvent onStaminaFull;
    public UnityEvent onShoryuken;

    public float Stamina { get; private set; }
    public float Stamina01 => staminaMax > 0f ? Stamina / staminaMax : 0f;
    public bool IsSprinting { get; private set; }
    public bool IsExhausted { get; private set; }
    public bool IsUppercutting { get; private set; }
    protected override float ChargeMoveMultiplier => chargeMoveSpeed;

    float nextPunchTime, bufferUntil = -1f, regenTimer;
    bool useRight, sprintHeld, usedInAir;
    Vector3 leftRest, rightRest;

    void Awake() => Stamina = staminaMax;

    public override void Init(Transform aimTransform, LayerMask mask)
    {
        base.Init(aimTransform, mask);
        if (leftHand != null) leftRest = leftHand.localPosition;
        if (rightHand != null) rightRest = rightHand.localPosition;
        Stamina = staminaMax;
    }

    public override void Equip()
    {
        base.Equip();
        if (player == null) player = FindAnyObjectByType<PlayerMovement>();
        if (player != null) player.ExtraJumpsOverride = allowDoubleJump ? -1 : 0;
    }

    void OnValidate()
    {
        // Para poder cambiarlo en Play y probar al momento
        if (Application.isPlaying && IsEquipped && player != null)
            player.ExtraJumpsOverride = allowDoubleJump ? -1 : 0;
    }

    public override void Unequip(bool silent = false)
    {
        base.Unequip(silent);
        if (player != null) player.ExtraJumpsOverride = -1;   // los otros modos usan su ModeData
        if (leftHand != null) leftHand.localPosition = leftRest;
        if (rightHand != null) rightHand.localPosition = rightRest;
        IsUppercutting = false;
        bufferUntil = -1f;
        sprintHeld = false;
        SetSprinting(false, silent);
        AnimReset();
        if (player != null) player.SpeedMultiplier = 1f;   // los otros modos van a su velocidad normal
    }

    // Click derecho (lo llama WeaponController antes que Tick)
    public override void TickSecondary(bool pressed, bool held, bool released)
    {
        bool shift = sprintWithShift && Time.timeScale > 0f && GameInput.Actions.Player.Sprint.IsPressed();
        sprintHeld = held || shift;
    }

    // La stamina se recupera aunque los guantes no estén equipados
    void Update()
    {
        if (!IsEquipped) RegenStamina(Time.deltaTime);
    }

    public override void Tick(bool attackPressed, bool attackHeld, bool attackReleased)
    {
        float dt = Time.deltaTime;
        UpdateStamina(dt);

        bool grounded = player == null || player.IsGrounded;
        if (grounded) usedInAir = false;

        // --- Manos: vuelven a su sitio (el puño derecho baja mientras carga) ---
        float k = returnSpeed * dt;
        if (leftHand != null) leftHand.localPosition = Vector3.Lerp(leftHand.localPosition, leftRest, k);
        AnimBool("Charging", IsCharging);
        if (rightHand != null && !IsUppercutting)
        {
            // Con Animator, la pose de carga la pone la animación (aquí solo vuelve a su sitio y tiembla)
            bool codePose = IsCharging && !UseAnimator;
            Vector3 target = rightRest + (codePose ? chargeHandOffset * ChargeProgress : Vector3.zero);
            rightHand.localPosition = Vector3.Lerp(rightHand.localPosition, target, k);
            if (IsChargeReady) rightHand.localPosition += Random.insideUnitSphere * readyShake;
        }

        if (IsUppercutting) return;

        // --- Mantener = cargar · soltar cargado = Shoryuken ---
        if (TickCharge(attackPressed, attackHeld, attackReleased, true, chargeTime) == ChargeResult.Released)
        {
            bool canInAir = allowInAir && !usedInAir;
            if (grounded || canInAir) StartCoroutine(DoShoryuken(grounded));
            else onChargeCancel?.Invoke();
            return;
        }

        // --- Puñetazo: uno por pulsación (con buffer) ---
        if (attackPressed) bufferUntil = Time.time + inputBuffer;
        if (Time.time <= bufferUntil && Time.time >= nextPunchTime)
        {
            bufferUntil = -1f;
            nextPunchTime = Time.time + punchInterval;
            Punch();
        }
    }

    void Punch()
    {
        onAttack?.Invoke();

        Transform hand = useRight ? rightHand : leftHand;
        Vector3 rest = useRight ? rightRest : leftRest;
        if (hand != null) hand.localPosition = rest + Vector3.forward * punchDistance;
        useRight = !useRight;

        Vector3 center = aim.position + aim.forward * reach;
        Collider[] cols = Physics.OverlapSphere(center, radius, hitMask, QueryTriggerInteraction.Ignore);
        HitColliders(cols, AttackType.Basic, damage);
    }

    IEnumerator DoShoryuken(bool fromGround)
    {
        IsUppercutting = true;
        if (!fromGround) usedInAir = true;
        onChargedAttack?.Invoke();
        onShoryuken?.Invoke();
        AnimBool("Charging", false);
        AnimTrigger("Shoryuken");
        bool anim = UseAnimator;

        Vector3 flatFwd = Vector3.ProjectOnPlane(aim.forward, Vector3.up);
        if (flatFwd.sqrMagnitude > 0.0001f) flatFwd.Normalize();
        if (player != null)
            player.Launch(Vector3.up * launchSpeed + flatFwd * launchForward, refillExtraJumps: keepDoubleJump);

        var done = new HashSet<IHittable>();
        Vector3 from = rightHand != null ? rightHand.localPosition : Vector3.zero;
        float t = 0f;
        while (t < shoryukenHitTime)
        {
            t += Time.deltaTime;
            float e = 1f - (1f - Mathf.Clamp01(t / shoryukenHitTime)) * (1f - Mathf.Clamp01(t / shoryukenHitTime));
            if (rightHand != null && !anim) rightHand.localPosition = Vector3.Lerp(from, rightRest + uppercutHandOffset, e);

            Vector3 center = aim.position + flatFwd * shoryukenReach + Vector3.up * shoryukenHeight;
            Collider[] cols = Physics.OverlapSphere(center, shoryukenRadius, hitMask, QueryTriggerInteraction.Ignore);
            HitColliders(cols, AttackType.Charged, shoryukenDamage, done);
            yield return null;
        }
        IsUppercutting = false;   // el puño vuelve a su sitio con el Lerp de Tick
    }

    // ---------- Stamina ----------

    void UpdateStamina(float dt)
    {
        Vector2 move = GameInput.Actions.Player.Move.ReadValue<Vector2>();
        bool onGround = player == null || player.IsGrounded;
        bool wantsSprint = sprintHeld && move.sqrMagnitude > 0.01f && !IsExhausted && !IsCharging
                           && (!sprintOnlyOnGround || onGround);
        SetSprinting(wantsSprint && Stamina > 0f);

        if (IsSprinting)
        {
            Stamina = Mathf.Max(0f, Stamina - dt);
            regenTimer = regenDelay;
            if (Stamina <= 0f)
            {
                IsExhausted = true;
                SetSprinting(false);
                onExhausted?.Invoke();
            }
        }
        else RegenStamina(dt);
    }

    void RegenStamina(float dt)
    {
        if (regenTimer > 0f) { regenTimer -= dt; return; }
        if (Stamina >= staminaMax) return;
        float rate = IsExhausted ? regenRate * exhaustedRegenFactor : regenRate;
        Stamina = Mathf.Min(staminaMax, Stamina + rate * dt);
        if (IsExhausted && Stamina01 >= exhaustedRecover - 0.0001f) IsExhausted = false;
        if (Stamina >= staminaMax) onStaminaFull?.Invoke();
    }

    void SetSprinting(bool value, bool silent = false)
    {
        if (player != null && IsEquipped)
            player.SpeedMultiplier = value ? sprintMultiplier : (IsExhausted ? exhaustedSpeedMultiplier : 1f);
        if (value == IsSprinting) return;
        IsSprinting = value;
        if (silent) return;
        if (value) onSprintStart?.Invoke(); else onSprintEnd?.Invoke();
    }

    void OnDrawGizmosSelected()
    {
        Transform a = aim != null ? aim : (Camera.main != null ? Camera.main.transform : null);
        if (a == null) return;
        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.35f);
        Gizmos.DrawSphere(a.position + a.forward * reach, radius);
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.25f);
        Vector3 f = Vector3.ProjectOnPlane(a.forward, Vector3.up).normalized;
        Gizmos.DrawSphere(a.position + f * shoryukenReach + Vector3.up * shoryukenHeight, shoryukenRadius);
    }
}
