using UnityEngine;
using UnityEngine.Events;

// T030 (15/12) · Dummy de entrenamiento: no se rompe nunca, se BALANCEA como un muelle al recibir golpes.
// Un solo script para dos cosas:
//   · Maniquí de la espada  → Hanging ❌ (el pivote del cuerpo está en la BASE: se inclina y vuelve)
//   · Saco de boxeo         → Hanging ✅ (el pivote está ARRIBA, en la cuerda: se columpia)
// El 3er corte (Heavy) empuja más, y los cargados (dash, Shoryuken, orbe) mucho más.
// "Hits To Complete" sirve para el onboarding: tras X golpes lanza On Completed (ocultar el icono, abrir la puerta...).
//
// Montaje:
//   Dummy_Espada        ← Collider (quieto) + TrainingDummy
//    └─ Body            ← el modelo, con el PIVOTE en la base (maniquí) o arriba (saco). Es lo que se balancea.
// Si el pivote del modelo no está bien: mete el modelo dentro de un Empty colocado en el punto de giro
// y usa ese Empty como "Body".
//
// En nodos:  OnHit ─► ¿color válido? ─ no ─► onWrongHit + tiembla poco
//                                    └ sí ─► eje = Cross(arriba, dirección del golpe) ─► velocidad angular += fuerza × tipo
//            [cada frame] muelle: aceleración = −rigidez × ángulo − amortiguación × velocidad ─► rotación del Body
//                                 + aplastado (squash) que se recupera
public class TrainingDummy : MonoBehaviour, IHittable
{
    [Header("Partes")]
    [Tooltip("La parte que se balancea (pivote en la base o arriba). Vacío = el primer hijo")]
    public Transform body;
    [Tooltip("✅ = cuelga (saco de boxeo, pivote arriba) · ❌ = de pie (maniquí, pivote abajo)")]
    public bool hanging = false;

    [Header("Golpe")]
    [Tooltip("Empuje de un golpe normal (grados/segundo)")]
    public float hitImpulse = 140f;
    [Tooltip("Multiplicador del 3er corte de la espada")]
    public float heavyMultiplier = 1.8f;
    [Tooltip("Multiplicador de los cargados (dash, Shoryuken, orbe)")]
    public float chargedMultiplier = 3.5f;
    [Tooltip("Aplastado al recibir un golpe (0 = nada)")]
    [Range(0f, 0.5f)] public float squash = 0.12f;

    [Header("Muelle")]
    [Tooltip("Rapidez con la que vuelve a su sitio")]
    public float stiffness = 60f;
    [Tooltip("Lo que frena el balanceo (más = para antes)")]
    public float damping = 5f;
    [Tooltip("Ángulo máximo (maniquí ≈ 35 · saco ≈ 70)")]
    public float maxAngle = 35f;

    [Header("Color")]
    [Tooltip("✅ = reacciona a cualquier arma · ❌ = solo a la de 'Required Mode' (las demás hacen 'clonc')")]
    public bool anyColor = false;
    public ColorMode requiredMode = ColorMode.Blue;

    [Header("Onboarding")]
    [Tooltip("Golpes válidos para lanzar On Completed (0 = nunca)")]
    public int hitsToComplete = 0;

    [Header("Eventos")]
    public UnityEvent onHit;          // golpe normal (sonido de tela/madera, partículas)
    public UnityEvent onBigHit;       // 3er corte o cargado (sonido más grave)
    public UnityEvent onWrongHit;     // arma equivocada ("clonc")
    public UnityEvent onCompleted;

    public int HitCount { get; private set; }
    /// Escala extra (la usa el DummyThrower para "hincharse" antes de lanzar)
    public float ExternalScale { get; set; } = 1f;
    /// (15/12 v2) Inclinación extra que se suma al muelle (el DummyThrower se echa hacia atrás al cargar)
    public Quaternion ExternalTilt { get; set; } = Quaternion.identity;

    Vector3 angle;      // ángulo como vector (eje × grados), en el espacio del padre del Body
    Vector3 angVel;
    float squashT;
    Quaternion baseRot;
    Vector3 baseScale;
    bool completed;

    void Awake()
    {
        if (body == null && transform.childCount > 0) body = transform.GetChild(0);
        if (body == null) body = transform;
        baseRot = body.localRotation;
        baseScale = body.localScale;
    }

    public void OnHit(HitInfo hit)
    {
        if (!anyColor && hit.mode != requiredMode)
        {
            onWrongHit?.Invoke();
            Push(hit.direction, hitImpulse * 0.15f);
            return;
        }

        bool big = hit.type == AttackType.Heavy || hit.type == AttackType.Charged;
        float mult = hit.type == AttackType.Heavy ? heavyMultiplier
                   : hit.type == AttackType.Charged ? chargedMultiplier : 1f;
        Push(hit.direction, hitImpulse * mult);
        squashT = big ? 1f : 0.6f;

        if (big) onBigHit?.Invoke(); else onHit?.Invoke();

        HitCount++;
        if (!completed && hitsToComplete > 0 && HitCount >= hitsToComplete)
        {
            completed = true;
            onCompleted?.Invoke();
        }
    }

    /// (15/12 v2) Pasa la inclinación externa al muelle (sin salto) y la deja a cero:
    /// así, al soltar, el muñeco sale desde donde estaba echado hacia atrás.
    public void ReleaseTiltIntoSpring()
    {
        ExternalTilt.ToAngleAxis(out float deg, out Vector3 axis);
        if (deg > 180f) deg -= 360f;
        if (Mathf.Abs(deg) > 0.01f && axis.sqrMagnitude > 0.5f) angle += axis.normalized * deg;
        ExternalTilt = Quaternion.identity;
    }

    /// (15/12 v2) Empujón desde fuera (latigazo del lanzador), en grados/segundo
    public void Nudge(Vector3 worldDir, float amount, float squashAmount = 0f)
    {
        Push(worldDir, amount);
        squashT = Mathf.Max(squashT, squashAmount);
    }

    void Push(Vector3 worldDir, float amount)
    {
        Vector3 d = worldDir;
        d.y = 0f;
        if (d.sqrMagnitude < 0.0001f)
        {
            // Golpe vertical (Shoryuken): empuja alejándolo de la cámara
            Camera cam = Camera.main;
            d = cam != null ? body.position - cam.transform.position : transform.forward;
            d.y = 0f;
        }
        d.Normalize();
        // De pie: la parte de arriba se va hacia el golpe · Colgado: la parte de abajo se va hacia el golpe
        Vector3 axisWorld = hanging ? Vector3.Cross(d, Vector3.up) : Vector3.Cross(Vector3.up, d);
        Vector3 axis = body.parent != null ? body.parent.InverseTransformDirection(axisWorld) : axisWorld;
        angVel += axis.normalized * amount;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Muelle con amortiguación (como un Spring en Blueprints)
        Vector3 acc = -stiffness * angle - damping * angVel;
        angVel += acc * dt;
        angle += angVel * dt;

        // Tope: no pasa del ángulo máximo (y pierde la velocidad que empuja hacia fuera)
        float mag = angle.magnitude;
        if (mag > maxAngle)
        {
            Vector3 n = angle / mag;
            angle = n * maxAngle;
            float outward = Vector3.Dot(angVel, n);
            if (outward > 0f) angVel -= n * outward * 1.5f;
        }

        mag = angle.magnitude;
        Quaternion tilt = mag > 0.001f ? Quaternion.AngleAxis(mag, angle / mag) : Quaternion.identity;
        body.localRotation = tilt * ExternalTilt * baseRot;

        // Aplastado: más ancho y más bajo un instante
        squashT = Mathf.MoveTowards(squashT, 0f, dt * 6f);
        float k = squash * squashT;
        body.localScale = Vector3.Scale(baseScale, new Vector3(1f + k, 1f - k, 1f + k)) * ExternalScale;
    }

    /// Para volver a contar (p. ej. al reaparecer)
    public void ResetCount() { HitCount = 0; completed = false; }
}
