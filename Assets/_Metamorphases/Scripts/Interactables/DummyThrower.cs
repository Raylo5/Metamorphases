using UnityEngine;
using UnityEngine.Events;

// (15/12 v2) Animación de lanzamiento en 3 tiempos (sin animar nada en Blender):
//   1. Carga: el proyectil APARECE en la mano y crece · se echa hacia atrás · tiembla cada vez más ·
//      el borde blanco de la mano (material Metamorphases/Danger) late y se ensancha.
//   2. Lanzamiento: suelta el proyectil + latigazo hacia delante (usa el muelle del TrainingDummy).
//   3. Recuperación: el muelle lo devuelve solo.
// T022/T030 (15/12) · Dummy que LANZA cosas para aprender a BLOQUEAR con la espada (click derecho).
// Ciclo: espera ─► aviso (se hincha y suena: "va a tirar") ─► lanza un proyectil lento hacia tu cara.
//   · Si estás bloqueando y miras hacia el proyectil → rebota y vuelve al dummy (le hace tambalearse).
//   · Si no → te empuja (PlayerHurt) y te "daña".
// Pon también un TrainingDummy en el mismo objeto: así se balancea con tus cortes y con los rebotes.
//
// Montaje:
//   Dummy_Lanzador      ← Collider + TrainingDummy + DummyThrower
//    ├─ Body            ← modelo (lo usa el TrainingDummy)
//    └─ Spawn           ← Empty delante de la "mano": de aquí sale el proyectil
// Proyectil: prefab SOLO visual (malla, sin Collider) en "Projectile Prefab". Vacío = esfera provisional.
//
// En nodos:  [Timer] ─► ¿activo, en rango, a la vista y en modo Azul? ─► (Interval − Windup) ─► onWindup + hincharse
//            ─► Windup ─► Spawn proyectil ─► DummyProjectile: hacia la cámara del jugador
//            ─► bloqueado: onBlocked (+ cuenta para On Completed) · golpe: onPlayerHit
public class DummyThrower : MonoBehaviour
{
    [Header("Proyectil")]
    [Tooltip("De dónde sale (vacío = 1,4 m por encima de este objeto)")]
    public Transform spawnPoint;
    [Tooltip("Prefab solo visual (sin Collider). Vacío = esfera")]
    public GameObject projectilePrefab;
    [Tooltip("Material de la esfera provisional")]
    public Material fallbackMaterial;
    public float projectileSpeed = 7f;
    public float projectileRadius = 0.25f;
    [Tooltip("Velocidad al rebotar (× la normal)")]
    public float reflectSpeedMultiplier = 1.6f;
    [Tooltip("(v5) Al bloquear, la bola sale hacia donde MIRAS (si no, vuelve siempre al dummy)")]
    public bool reflectToLook = true;
    [Tooltip("(v5) Ayuda de puntería: si miras a menos de estos grados del dummy, la bola va a él")]
    public float reflectAimAssist = 10f;
    [Tooltip("(v5) La bola sale delante de la mano (no dentro): distancia extra además de su radio (m)")]
    public float handClearance = 0.1f;
    [Tooltip("Ángulo máximo entre tu mirada y el proyectil para que el bloqueo cuente")]
    public float blockAngle = 75f;

    [Header("Ritmo")]
    [Tooltip("Segundos entre lanzamientos")]
    public float interval = 2.5f;
    [Tooltip("Aviso antes de lanzar (s)")]
    public float windup = 0.6f;
    [Tooltip("Distancia máxima al jugador para lanzar (m)")]
    public float range = 14f;
    public bool requireLineOfSight = true;
    [Tooltip("Solo lanza si el jugador está en este modo (para no castigar en otra sala)")]
    public bool onlyInMode = true;
    public ColorMode mode = ColorMode.Blue;
    [Tooltip("Desmarcado = espera a StartThrowing() (un PlayerTrigger al entrar en la zona)")]
    public bool startActive = true;

    [Header("Aviso visual")]
    [Tooltip("Lo que se hincha durante el aviso (vacío = el Body del TrainingDummy, o este objeto)")]
    public Transform windupVisual;
    public float windupScale = 1.15f;
    [Tooltip("(Opcional) Gira para mirar al jugador")]
    public Transform turnToPlayer;

    [Header("Animación (v2)")]
    [Tooltip("Grados que se echa hacia atrás al cargar")]
    public float windupLean = 14f;
    [Tooltip("Temblor al final de la carga (grados)")]
    public float windupShake = 2f;
    [Tooltip("Latigazo hacia delante al lanzar (grados/segundo, lo frena el muelle)")]
    public float throwKick = 260f;
    [Tooltip("El proyectil aparece en la mano durante la carga")]
    public bool showProjectileInHand = true;
    [Tooltip("Grosor máximo del borde blanco de la mano al final de la carga (píxeles). 0 = no cambia")]
    public float glowRimWidth = 4f;

    [Header("Al golpear al jugador")]
    public float damage = 1f;
    public float pushForce = 5f;
    public float upForce = 2.5f;

    [Header("Onboarding")]
    [Tooltip("Bloqueos para lanzar On Completed (0 = nunca)")]
    public int blocksToComplete = 3;
    [Tooltip("Al completarlo deja de lanzar")]
    public bool stopWhenCompleted = false;

    [Header("Eventos")]
    public UnityEvent onWindup;
    public UnityEvent onThrow;
    public UnityEvent onBlocked;        // "clang" del bloqueo
    public UnityEvent onPlayerHit;
    public UnityEvent onCompleted;

    public int BlockCount { get; private set; }
    public bool IsActive { get; private set; }
    public Vector3 SpawnPosition => spawnPoint != null ? spawnPoint.position : transform.position + Vector3.up * 1.4f;

    /// (v5) Donde está la bola en la mano y desde donde sale: delante de la mano, hacia el jugador
    Vector3 BallPosition()
    {
        Vector3 from = SpawnPosition;
        if (cam == null) return from;
        Vector3 toCam = cam.position - from;
        return toCam.sqrMagnitude > 0.001f ? from + toCam.normalized * (projectileRadius + handClearance) : from;
    }

    /// (v5) Hacia dónde sale la bola al bloquearla
    public Vector3 GetReflectDirection(Vector3 ballPos)
    {
        Vector3 toThrower = (SpawnPosition - ballPos).normalized;
        if (!reflectToLook || cam == null) return toThrower;
        Vector3 look = cam.forward;
        return Vector3.Angle(look, toThrower) <= reflectAimAssist ? toThrower : look;
    }

    float timer;
    bool windingUp, completed;
    Transform player;
    Transform cam;
    Vector3 visualBaseScale;
    TrainingDummy dummy;
    GameObject held;                 // proyectil en la mano durante la carga
    Renderer glowRenderer;           // pieza con el material Danger (la mano)
    int glowIndex = -1;
    float glowBase = 1.5f;
    MaterialPropertyBlock glowBlock;
    float glowFlash;                 // destello al lanzar
    bool throwing;

    void Awake()
    {
        IsActive = startActive;
        timer = interval;
        dummy = GetComponent<TrainingDummy>();
        if (windupVisual == null)
        {
            windupVisual = dummy != null && dummy.body != null ? dummy.body
                         : transform.childCount > 0 ? transform.GetChild(0) : transform;
        }
    }

    void Start()
    {
        FindGlow();
        PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
        if (pm != null) player = pm.transform;
        if (Camera.main != null) cam = Camera.main.transform;
    }

    public void StartThrowing() { IsActive = true; timer = Mathf.Min(timer, interval); }
    public void StopThrowing() { IsActive = false; CancelWindup(); }

    void Update()
    {
        if (player == null || cam == null) return;

        if (turnToPlayer != null && IsActive)
        {
            Vector3 to = player.position - turnToPlayer.position; to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
                turnToPlayer.rotation = Quaternion.Slerp(turnToPlayer.rotation, Quaternion.LookRotation(to), Time.deltaTime * 6f);
        }

        if (!CanThrow()) { CancelWindup(); timer = Mathf.Max(timer, windup + 0.5f); return; }

        timer -= Time.deltaTime;
        if (!windingUp && timer <= windup)
        {
            windingUp = true;
            visualBaseScale = windupVisual.localScale;
            if (showProjectileInHand) held = CreateProjectileVisual(true);
            onWindup?.Invoke();
        }

        if (windingUp)
        {
            float k = 1f - Mathf.Clamp01(timer / Mathf.Max(windup, 0.01f));
            float ease = k * k * (3f - 2f * k);
            SetWindupScale(Mathf.Lerp(1f, windupScale, ease));
            SetLean(ease);
            if (held != null)
            {
                // (v5) Sin padre: se coloca en la mano cada frame con su tamaño REAL
                // (antes era hijo del Spawn y heredaba la escala del modelo: salía enorme y estirado)
                held.transform.position = BallPosition();
                held.transform.localScale = HeldScale() * Mathf.Lerp(0.05f, 1f, ease);
            }
            SetGlow(Mathf.Lerp(glowBase, glowRimWidth, ease) * (1f + 0.25f * Mathf.Sin(Time.time * (10f + 30f * k))));
        }
        else if (glowFlash > 0f)
        {
            glowFlash -= Time.deltaTime * 4f;
            SetGlow(Mathf.Lerp(glowBase, glowRimWidth * 1.5f, Mathf.Max(glowFlash, 0f)));
        }

        if (timer <= 0f)
        {
            GameObject inHand = held;
            held = null;                // que CancelWindup no lo destruya
            throwing = true;            // ni que quite la inclinación (la pasa Throw al muelle)
            CancelWindup();
            Throw(inHand);
            throwing = false;
            timer = interval;
        }
    }

    bool CanThrow()
    {
        if (!IsActive) return false;
        if (onlyInMode && (ModeManager.Instance == null || ModeManager.Instance.CurrentMode != mode)) return false;
        Vector3 from = SpawnPosition;
        Vector3 to = cam.position - from;
        if (to.magnitude > range) return false;
        if (requireLineOfSight && Physics.Raycast(from, to.normalized, out RaycastHit h, to.magnitude, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.GetComponentInParent<PlayerMovement>() == null && !h.collider.transform.IsChildOf(transform)) return false;
        }
        return true;
    }

    void CancelWindup()
    {
        if (!windingUp) return;
        windingUp = false;
        SetWindupScale(1f);
        if (dummy != null && !throwing) dummy.ExternalTilt = Quaternion.identity;
        if (held != null) { Destroy(held); held = null; }
        SetGlow(glowBase);
    }

    // Se echa hacia atrás (lejos del jugador) y tiembla al final
    void SetLean(float k)
    {
        if (dummy == null || dummy.body == null) return;
        Vector3 toPlayer = player.position - dummy.body.position; toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude < 0.001f) return;
        Vector3 axisWorld = Vector3.Cross(Vector3.up, -toPlayer.normalized);   // la parte de arriba se aleja
        Transform parent = dummy.body.parent;
        Vector3 axis = parent != null ? parent.InverseTransformDirection(axisWorld) : axisWorld;
        float shake = windupShake * k * k * (Mathf.PerlinNoise(Time.time * 25f, 0.3f) - 0.5f) * 2f;
        dummy.ExternalTilt = Quaternion.AngleAxis(windupLean * k + shake, axis.normalized);
    }

    Vector3 HeldScale() => projectilePrefab != null ? projectilePrefab.transform.localScale : Vector3.one * projectileRadius * 2f;

    GameObject CreateProjectileVisual(bool inHand)
    {
        Vector3 from = SpawnPosition;
        GameObject go;
        if (projectilePrefab != null) go = Instantiate(projectilePrefab, from, Quaternion.identity);
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.transform.position = from;
            go.transform.localScale = Vector3.one * projectileRadius * 2f;
            if (fallbackMaterial != null) go.GetComponent<Renderer>().sharedMaterial = fallbackMaterial;
        }
        foreach (Collider c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        go.name = "DummyProjectile";
        if (inHand) go.transform.localScale = Vector3.zero;   // crece durante la carga (ver Update)
        return go;
    }

    // ---------- Borde blanco de la mano (material Metamorphases/Danger) ----------
    void FindGlow()
    {
        if (glowRimWidth <= 0f) return;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null && mats[i].shader != null && mats[i].shader.name == "Metamorphases/Danger")
                {
                    glowRenderer = r; glowIndex = i;
                    glowBase = mats[i].HasProperty("_RimWidth") ? mats[i].GetFloat("_RimWidth") : 1.5f;
                    glowBlock = new MaterialPropertyBlock();
                    return;
                }
            }
        }
    }

    void SetGlow(float width)
    {
        if (glowRenderer == null) return;
        glowRenderer.GetPropertyBlock(glowBlock, glowIndex);
        glowBlock.SetFloat("_RimWidth", width);
        glowRenderer.SetPropertyBlock(glowBlock, glowIndex);
    }

    // Si el que se hincha es el Body del TrainingDummy, se lo decimos a él (él controla esa escala)
    bool UsesDummyScale => dummy != null && windupVisual == dummy.body;
    void SetWindupScale(float s)
    {
        if (UsesDummyScale) dummy.ExternalScale = s;
        else windupVisual.localScale = visualBaseScale * s;
    }

    void Throw(GameObject inHand)
    {
        Vector3 from = BallPosition();
        Vector3 target = cam.position + Vector3.down * 0.2f;   // a la cara: así el bloqueo es natural
        Vector3 dir = (target - from).normalized;

        GameObject go = inHand != null ? inHand : CreateProjectileVisual(false);
        go.transform.position = from;
        go.transform.rotation = Quaternion.LookRotation(dir);
        go.transform.localScale = HeldScale();
        DummyProjectile p = go.AddComponent<DummyProjectile>();
        p.Launch(this, dir, projectileSpeed, projectileRadius);

        // Latigazo hacia delante + aplastado + destello del borde
        if (dummy != null)
        {
            dummy.ReleaseTiltIntoSpring();
            dummy.Nudge(dir, throwKick, 0.8f);
        }
        glowFlash = 1f;
        onThrow?.Invoke();
    }

    // ---------- Avisos del proyectil ----------
    public bool IsBlocking(Vector3 projectileDir)
    {
        WeaponController wc = WeaponController.Instance;
        SwordWeapon sword = wc != null ? wc.Current as SwordWeapon : null;
        if (sword == null || !sword.IsBlocking) return false;
        return Vector3.Angle(cam.forward, -projectileDir) <= blockAngle;
    }

    public void NotifyBlocked()
    {
        onBlocked?.Invoke();
        BlockCount++;
        if (!completed && blocksToComplete > 0 && BlockCount >= blocksToComplete)
        {
            completed = true;
            onCompleted?.Invoke();
            if (stopWhenCompleted) StopThrowing();
        }
    }

    public void NotifyPlayerHit(PlayerMovement pm, Vector3 projectileDir)
    {
        PlayerHurt.Hurt(pm, damage, projectileDir, pushForce, upForce);
        onPlayerHit?.Invoke();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 0.6f, 1f, 0.5f);
        Gizmos.DrawWireSphere(SpawnPosition, range);
    }
}
