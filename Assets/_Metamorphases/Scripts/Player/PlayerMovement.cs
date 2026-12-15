using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Events;

// T004 + T006 + T012 · Movimiento en primera persona.
// Basado en el CharacterMover del profesor (Rigidbody + GroundDetector), con cambios:
//  - La velocidad, el salto y los saltos extra salen del modo activo (ModeData).
//  - Doble salto (cuando el modo tiene extraJumps > 0: Guantes).
//  - Control en el aire y cuerpo siempre mirando hacia donde mira la cámara.
//  - Bloquea el ratón en el centro de la pantalla.
//  - (30/11) Teleport() para checkpoints / KillZone y StartPosition.
//  - (06/12) Colisiones v2:
//      · Collider sin fricción -> ya no se queda pegado a las paredes al saltar contra ellas.
//      · Suelo propio: solo cuenta como suelo lo que es "pisable" (ni paredes ni triggers).
//      · Sube escalones solo (hasta Max Step Height) y baja escaleras pegado al suelo.
//      · Sin gravedad mientras está en el suelo -> no resbala en rampas.
//  - (10/12) Movimientos que piden las armas:
//      · Dash(): dash horizontal a velocidad fija, sin gravedad (espada, T023).
//      · Launch(): lanza al jugador con una velocidad (Shoryuken, T028).
//      · AddImpulse(): empujón (retroceso del disparo cargado, T025). En el suelo frena solo.
//      · SpeedMultiplier: multiplica la velocidad del modo (sprint de los guantes, T027).
//      · ChargeSpeedMultiplier (10/12 v2): ralentiza mientras se carga un especial (espada y guantes).
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(GroundDetector))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Referencias")]
    [Tooltip("La Main Camera (la que controla Cinemachine)")]
    public Camera cam;

    [Header("Sensación al andar")]
    public float movementAcceleration = 8f;
    public float movementDeceleration = 12f;
    [Range(0, 1)] public float speedMovementSideways = 0.85f;
    [Range(0, 1)] public float speedMovementBackwards = 0.7f;

    [Header("Suelo, escalones y paredes")]
    [Tooltip("Capas que cuentan como suelo / escalón (por defecto: todas)")]
    public LayerMask groundMask = ~0;
    [Tooltip("Inclinación máxima que se puede pisar (grados). Más inclinado = pared")]
    [Range(0f, 89f)] public float maxSlopeAngle = 50f;
    [Tooltip("Altura máxima de un escalón que se sube solo (m)")]
    public float maxStepHeight = 0.35f;
    [Tooltip("Al bajar escaleras o pequeños desniveles, se queda pegado al suelo en vez de 'saltar'")]
    public bool snapToGround = true;
    [Tooltip("Pone un material sin fricción al collider del jugador (evita quedarse pegado a las paredes)")]
    public bool noFrictionCollider = true;

    [Header("Valores si no hay ModeManager en la escena")]
    public float fallbackSpeed = 6f;
    public float fallbackJump = 5f;

    [Header("Ratón")]
    public bool lockCursor = true;

    [Header("Empujes de las armas (10/12)")]
    [Tooltip("Frenada de un empujón en el suelo (m/s que pierde por segundo)")]
    public float pushDeceleration = 20f;
    [Tooltip("Un empujón con más subida que esto (m/s) despega al jugador del suelo")]
    public float liftOffThreshold = 2f;

    // Cuando sube/baja un escalón de golpe (metros, + sube / - baja). Lo usa CameraStepSmoothing.
    public event System.Action<float> onStepped;

    [Header("Eventos (sonidos, partículas...)")]
    public UnityEvent onJump;
    public UnityEvent onExtraJump;   // doble salto (sonido distinto, SDD)
    public UnityEvent onLanded;
    public UnityEvent onDashStart;
    public UnityEvent onDashEnd;

    // Lectura para otros scripts (pasos, animaciones, HUD...)
    public bool IsGrounded => groundedRaw && graceTimer <= 0f;
    public Vector3 HorizontalVelocity { get; private set; }
    public Vector3 StartPosition { get; private set; }   // dónde empezó la partida
    public bool IsDashing => dashTimer > 0f;
    // Multiplica la velocidad del modo (1 = normal). Lo pone el arma equipada (sprint de los guantes).
    public float SpeedMultiplier { get; set; } = 1f;
    /// (15/12) Saltos extra permitidos: -1 = los del modo (ModeData) · 0 = sin doble salto. Lo pone el arma.
    public int ExtraJumpsOverride { get; set; } = -1;
    int ExtraJumps(ModeData data) => ExtraJumpsOverride >= 0 ? ExtraJumpsOverride : (data != null ? data.extraJumps : 0);

    [Header("En el aire (15/12)")]
    [Tooltip("Al saltar corriendo conservas la velocidad del despegue (puedes girar, pero no acelerar más)")]
    public bool keepAirMomentum = true;
    [Tooltip("Cuánto pierde por segundo esa velocidad extra hasta la normal (m/s²). 0 = la conserva entera")]
    public float airMomentumDecay = 3f;
    // Ralentización al cargar un ataque especial (1 = normal). La pone el arma que está cargando.
    public float ChargeSpeedMultiplier { get; set; } = 1f;

    Rigidbody rb;
    GroundDetector gd;
    CapsuleCollider capsule;
    Vector3 currentMov;      // dirección + intensidad suavizadas (0..1)
    bool jumpRequested;
    int extraJumpsLeft;
    float graceTimer;        // tras saltar, ignora el suelo un instante
    Vector3 lastPos;
    bool groundedRaw;        // toca suelo pisable (sin contar el tiempo de gracia)
    Vector3 pushVelocity;    // empujón horizontal que frena solo (en el suelo)
    Vector3 dashVelocity;
    float dashTimer;

    const float Skin = 0.02f;
    Collider groundCollider;           // (14/12) lo que pisa ahora mismo
    MovingPlatform currentPlatform;    // (14/12) plataforma móvil bajo los pies (o null)
    MovingPlatform ignoredPlatform;    // plataforma con la que ahora no hay choque físico (la llevamos nosotros)
    readonly RaycastHit[] hitBuffer = new RaycastHit[16];
    readonly Collider[] overlapBuffer = new Collider[16];

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        gd = GetComponent<GroundDetector>();
        capsule = GetComponentInChildren<CapsuleCollider>();
        if (cam == null) cam = Camera.main;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        lastPos = rb.position;
        StartPosition = rb.position;

        if (capsule == null)
            Debug.LogWarning("PlayerMovement: no hay CapsuleCollider en el jugador; no se subirán escalones automáticamente.");

        if (noFrictionCollider) ApplyNoFriction();

        if (lockCursor)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void Update()
    {
        // El input se lee en Update (cada frame) y se usa en FixedUpdate (física).
        if (GameInput.Actions.Player.Jump.WasPressedThisFrame())
            jumpRequested = true;
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        if (graceTimer > 0f) graceTimer -= dt;

        Vector3 delta = (rb.position - lastPos) / dt;
        HorizontalVelocity = new Vector3(delta.x, 0f, delta.z);
        lastPos = rb.position;

        // Suelo: lo calculamos aquí (y no con los eventos del GroundDetector)
        // para no confundir paredes o triggers con suelo.
        bool wasGrounded = groundedRaw;
        groundedRaw = CheckGround();
        currentPlatform = groundedRaw && groundCollider != null ? groundCollider.GetComponentInParent<MovingPlatform>() : null;
        if (currentPlatform != null) currentPlatform.NotifyPlayer();
        UpdatePlatformCollision();
        if (groundedRaw && !wasGrounded) OnLanded();
        else if (!groundedRaw && wasGrounded) OnLeftGround();

        Vector3 wish = GetWishDirection();
        Quaternion bodyRot = GetBodyRotation();

        if (dashTimer > 0f) { DashMove(bodyRot, dt); return; }

        HandleJump(wish);

        // En el suelo no hay gravedad (no resbala en rampas); en el aire sí.
        rb.useGravity = !IsGrounded;

        if (IsGrounded)
            GroundMove(wish, bodyRot, dt);
        else
            AirMove(wish, bodyRot, dt);
    }

    // ---------- Pasos ----------

    // Hacia dónde quiere ir el jugador según WASD y la cámara (largo 0..1).
    Vector3 GetWishDirection()
    {
        Vector2 input = GameInput.Actions.Player.Move.ReadValue<Vector2>();
        Vector3 local = new Vector3(input.x * speedMovementSideways, 0f, input.y);
        if (local.z < 0f) local.z *= speedMovementBackwards;

        float magnitude = Mathf.Clamp01(local.magnitude);
        if (magnitude <= 0f) return Vector3.zero;

        Vector3 forward = cam.transform.forward; forward.y = 0f; forward.Normalize();
        Vector3 right = cam.transform.right; right.y = 0f; right.Normalize();
        Vector3 world = forward * local.z + right * local.x;
        return world.normalized * magnitude;
    }

    Quaternion GetBodyRotation()
    {
        Vector3 forward = cam.transform.forward; forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f) return rb.rotation;
        return Quaternion.LookRotation(forward.normalized);
    }

    void HandleJump(Vector3 wish)
    {
        if (!jumpRequested) return;
        jumpRequested = false;

        ModeData data = CurrentData();
        if (IsGrounded)
        {
            Jump(currentMov * Speed() + pushVelocity, data != null ? data.jumpForce : fallbackJump);
            extraJumpsLeft = ExtraJumps(data);
            onJump?.Invoke();
        }
        else if (extraJumpsLeft > 0)
        {
            extraJumpsLeft--;
            // El doble salto permite cambiar de dirección
            Vector3 horizontal = wish.sqrMagnitude > 0.01f ? wish * Speed() : HorizontalVelocity;
            Jump(horizontal, data != null ? data.extraJumpForce : fallbackJump);
            onExtraJump?.Invoke();
        }
    }

    void Jump(Vector3 horizontalVelocity, float force)
    {
        // (14/12) Saltar desde una plataforma móvil conserva su velocidad (si no, se "quedaría atrás")
        if (currentPlatform != null && IsGrounded)
        {
            Vector3 pv = currentPlatform.Velocity;
            horizontalVelocity += new Vector3(pv.x, 0f, pv.z);
            force += Mathf.Max(pv.y, 0f);
        }
        rb.useGravity = true;
        rb.linearVelocity = new Vector3(horizontalVelocity.x, force, horizontalVelocity.z);
        graceTimer = 0.15f;
        pushVelocity = Vector3.zero;
    }

    void GroundMove(Vector3 wish, Quaternion bodyRot, float dt)
    {
        float lerp = wish.magnitude > currentMov.magnitude ? movementAcceleration : movementDeceleration;
        currentMov = Vector3.Lerp(currentMov, wish, lerp * dt);
        // En el suelo manda rb.Move: quitamos toda la inercia que venga del aire
        // para no patinar al aterrizar.
        rb.linearVelocity = Vector3.zero;

        Vector3 step = (currentMov * Speed() + pushVelocity) * dt;
        pushVelocity = Vector3.MoveTowards(pushVelocity, Vector3.zero, pushDeceleration * dt);
        Vector3 target = rb.position + step;

        // 1) ¿Hay un escalón delante? -> subirlo.
        // 2) Si no: deslizar por las paredes (no meterse dentro = no temblar) y,
        //    si hay un pequeño desnivel debajo, bajarlo.
        if (!TryStepUp(step, ref target))
        {
            target = rb.position + SlideAlongWalls(rb.position, step);
            if (snapToGround) SnapDown(ref target);
        }

        // (14/12) Encima de una plataforma móvil: nos movemos con ella (después del SnapDown,
        // que aún "ve" la plataforma donde estaba al empezar este paso de física)
        if (currentPlatform != null) target += currentPlatform.LastDelta;

        rb.Move(target, bodyRot);
    }

    void AirMove(Vector3 wish, Quaternion bodyRot, float dt)
    {
        ModeData data = CurrentData();
        float airControl = data != null ? data.airControl : 0.3f;

        Vector3 v = rb.linearVelocity;
        Vector3 horizontal = new Vector3(v.x, 0f, v.z);
        if (wish.sqrMagnitude > 0.01f)
        {
            // Empuja suavemente la velocidad hacia donde apunta el jugador.
            // (15/12) Si vas más rápido que la velocidad normal (has saltado corriendo), no te frena de golpe:
            // conservas esa velocidad (que se va perdiendo poco a poco), pero no puedes acelerar más en el aire.
            float speed = Speed();
            float targetSpeed = speed;
            if (keepAirMomentum)
                targetSpeed = Mathf.Max(speed, horizontal.magnitude - airMomentumDecay * dt);
            Vector3 target = wish.normalized * Mathf.Min(wish.magnitude, 1f) * targetSpeed;
            horizontal = Vector3.MoveTowards(horizontal, target, airControl * speed * 4f * dt);
        }
        // Si vamos contra una pared, quitamos la parte de la velocidad que la empuja
        if (horizontal.sqrMagnitude > 0.0001f && capsule != null)
        {
            Vector3 slid = SlideAlongWalls(rb.position, horizontal * dt);
            horizontal = slid / dt;
        }
        rb.linearVelocity = new Vector3(horizontal.x, v.y, horizontal.z);
        rb.MoveRotation(bodyRot);
        currentMov = horizontal / Mathf.Max(Speed(), 0.01f); // para aterrizar sin frenazo
    }

    // Si se cae de un borde SIN saltar, conserva su inercia y sus saltos extra
    void OnLeftGround()
    {
        if (graceTimer > 0f) return; // ha sido un salto: ya está gestionado
        rb.useGravity = true;
        Vector3 h = currentMov * Speed() + pushVelocity;
        pushVelocity = Vector3.zero;
        rb.linearVelocity = new Vector3(h.x, rb.linearVelocity.y, h.z);
        ModeData data = CurrentData();
        extraJumpsLeft = ExtraJumps(data);
    }

    void OnLanded()
    {
        extraJumpsLeft = 0;
        onLanded?.Invoke();
    }

    // ---------- Movimientos de las armas (10/12) ----------

    /// Dash horizontal: avanza a "velocity" (se ignora la Y) durante "duration" s, sin gravedad
    /// y sin control. Se para antes si choca con una pared. Funciona también en el aire (cruzar huecos).
    public void Dash(Vector3 velocity, float duration)
    {
        velocity.y = 0f;
        if (velocity.sqrMagnitude < 0.0001f || duration <= 0f) return;
        dashVelocity = velocity;
        dashTimer = duration;
        pushVelocity = Vector3.zero;
        onDashStart?.Invoke();
    }

    public void CancelDash()
    {
        if (dashTimer > 0f) EndDash();
    }

    /// Lanza al jugador con esta velocidad (sustituye la que llevaba). Si estaba en el suelo,
    /// recupera los saltos extra como en un salto normal (refillExtraJumps).
    public void Launch(Vector3 velocity, bool refillExtraJumps = true)
    {
        if (rb == null) return;
        bool wasOnGround = groundedRaw;
        dashTimer = 0f;
        pushVelocity = Vector3.zero;
        rb.useGravity = true;
        rb.linearVelocity = velocity;
        graceTimer = 0.15f;
        if (wasOnGround && refillExtraJumps)
        {
            ModeData data = CurrentData();
            extraJumpsLeft = ExtraJumps(data);
        }
    }

    /// Empujón (retroceso). En el suelo: si sube poco, desliza y frena solo; si sube mucho, despega.
    /// En el aire: se suma a la velocidad que lleva.
    public void AddImpulse(Vector3 velocity)
    {
        if (rb == null) return;
        if (dashTimer > 0f) return;   // el dash manda
        if (IsGrounded)
        {
            if (velocity.y < liftOffThreshold) { pushVelocity += new Vector3(velocity.x, 0f, velocity.z); return; }
            Launch(currentMov * Speed() + pushVelocity + velocity, refillExtraJumps: false);
            return;
        }
        rb.linearVelocity += velocity;
    }

    void DashMove(Quaternion bodyRot, float dt)
    {
        dashTimer -= dt;
        rb.useGravity = false;
        rb.linearVelocity = Vector3.zero;

        Vector3 step = dashVelocity * dt;
        Vector3 target = rb.position + step;
        if (!(groundedRaw && TryStepUp(step, ref target)))
        {
            Vector3 moved = SlideAlongWalls(rb.position, step);
            target = rb.position + moved;
            if (groundedRaw && snapToGround) SnapDown(ref target);
            // Casi no avanza: ha chocado de frente con una pared -> se acaba el dash
            if (moved.sqrMagnitude < step.sqrMagnitude * 0.25f) dashTimer = 0f;
        }
        rb.Move(target, bodyRot);
        if (dashTimer <= 0f) EndDash();
    }

    void EndDash()
    {
        dashTimer = 0f;
        Vector3 dir = dashVelocity.normalized;
        currentMov = dir;   // sale andando en esa dirección, sin frenazo
        if (!groundedRaw)
        {
            rb.useGravity = true;
            rb.linearVelocity = dir * Speed();
        }
        onDashEnd?.Invoke();
    }

    // (14/12) Encima de una plataforma móvil el jugador ya se mueve con ella por código.
    // Si además la física "choca" con ella (la plataforma sube y se mete un pelín en la cápsula),
    // le da empujoncitos y el jugador vibra. Mientras la pisa, se desactiva ese choque físico
    // (los rayos y barridos del suelo la siguen viendo, así que no se atraviesa).
    void UpdatePlatformCollision()
    {
        if (ignoredPlatform == currentPlatform) return;
        if (ignoredPlatform != null) SetPlatformCollision(ignoredPlatform, false);
        ignoredPlatform = currentPlatform;
        if (ignoredPlatform != null) SetPlatformCollision(ignoredPlatform, true);
    }

    void SetPlatformCollision(MovingPlatform p, bool ignore)
    {
        if (p == null) return;
        Collider[] mine = GetComponentsInChildren<Collider>();
        foreach (Collider pc in p.GetComponentsInChildren<Collider>())
            foreach (Collider c in mine)
                if (!c.isTrigger && !pc.isTrigger) Physics.IgnoreCollision(c, pc, ignore);
    }

    // ---------- Suelo ----------

    // Misma esfera que el GroundDetector (usa sus Height / Radius / Length),
    // pero ignorando triggers, el propio jugador y las superficies demasiado inclinadas.
    bool CheckGround()
    {
        groundCollider = null;
        Vector3 origin = rb.position + Vector3.up * gd.height;
        int n = Physics.SphereCastNonAlloc(origin, gd.radius, Vector3.down, hitBuffer, gd.length,
                                           groundMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            RaycastHit h = hitBuffer[i];
            if (IsSelf(h.collider) || h.distance <= 0f) continue;
            if (IsWalkable(h.normal)) { groundCollider = h.collider; return true; }

            // La esfera ha tocado una arista (borde de un escalón): mira la cara de arriba de verdad
            if (Physics.Raycast(h.point + Vector3.up * 0.05f, Vector3.down, out RaycastHit top, 0.1f,
                                groundMask, QueryTriggerInteraction.Ignore)
                && !IsSelf(top.collider) && IsWalkable(top.normal))
            { groundCollider = top.collider; return true; }
        }
        return false;
    }

    // ---------- Escalones ----------

    // Si delante (a la altura de los pies) hay algo "vertical" cuya parte de arriba
    // está a menos de Max Step Height y cabemos encima, levanta el destino hasta arriba.
    bool TryStepUp(Vector3 step, ref Vector3 target)
    {
        if (capsule == null || maxStepHeight <= 0f) return false;
        float dist = step.magnitude;
        if (dist < 0.0001f) return false;
        Vector3 dir = step / dist;

        GetCapsule(rb.position, out Vector3 top, out Vector3 bottom, out float r);
        float feetY = bottom.y - r;
        Vector3 side = Vector3.Cross(Vector3.up, dir);

        // 3 rayos bajos (centro, izquierda y derecha) a ras de los pies
        for (int i = -1; i <= 1; i++)
        {
            Vector3 low = new Vector3(bottom.x, feetY + Skin * 2f, bottom.z) + side * (i * r * 0.7f);
            if (!Raycast(low, dir, r + dist + 0.05f, out RaycastHit wall)) continue;
            if (IsWalkable(wall.normal)) continue;                       // es una rampa: se sube andando
            if (Vector3.Dot(dir, -wall.normal) < 0.1f) continue;          // la rozamos casi paralela: no es para subir (14/12: 0,3 -> 0,1, sube también en diagonal)

            // Desde arriba, buscamos la cara superior del escalón
            Vector3 above = wall.point + dir * 0.05f;
            above.y = feetY + maxStepHeight + Skin;
            if (!Raycast(above, Vector3.down, maxStepHeight + Skin, out RaycastHit stepTop)) continue;
            if (!IsWalkable(stepTop.normal)) continue;

            float rise = stepTop.point.y - feetY;
            if (rise <= Skin || rise > maxStepHeight) continue;

            // ¿Cabemos encima? (que no haya techo ni pared justo ahí)
            Vector3 offset = Vector3.up * (rise + Skin) + dir * dist;
            if (CapsuleBlocked(top + offset, bottom + offset, r * 0.95f)) continue;

            target = rb.position + offset;
            onStepped?.Invoke(offset.y);
            return true;
        }
        return false;
    }

    // Al bajar escaleras: si debajo del destino hay suelo a menos de Max Step Height, bájalo.
    // (14/12) Antes miraba con UN rayo desde el centro: con medio cuerpo fuera del escalón (sobre todo
    // en diagonal) el centro "veía" el escalón de abajo y bajaba al jugador aunque los pies aún
    // estuvieran encima del de arriba -> la física lo empujaba de vuelta y "temblaba" / resbalaba.
    // Ahora barre una esfera casi del ancho de los pies: manda el punto de apoyo MÁS ALTO.
    void SnapDown(ref Vector3 target)
    {
        if (capsule == null) return;
        GetCapsule(target, out _, out Vector3 bottom, out float r);
        float feetY = bottom.y - r;

        float castR = r * 0.9f;
        Vector3 origin = bottom + Vector3.up * Skin;
        if (!SphereCast(origin, castR, Vector3.down, (r - castR) + maxStepHeight + Skin * 2f, out RaycastHit h)) return;
        if (!IsWalkable(h.normal))
        {
            // Ha tocado la arista de un escalón: mira la cara de arriba de verdad
            if (!Raycast(h.point + Vector3.up * 0.05f, Vector3.down, 0.1f, out RaycastHit topFace) || !IsWalkable(topFace.normal))
                return;
            h = topFace;
        }

        float drop = feetY - h.point.y;
        if (drop > Skin && drop <= maxStepHeight)
        {
            target.y -= drop;
            if (drop > 0.05f) onStepped?.Invoke(-drop);   // solo los escalones de verdad
        }
    }

    // ---------- Paredes ----------

    // Lanza la cápsula (sin la parte de los pies, que es cosa de los escalones) en la dirección
    // del movimiento. Si choca con una pared, avanza hasta tocarla y el resto del movimiento
    // lo convierte en deslizamiento paralelo a la pared. Así nunca se mete dentro de ella.
    Vector3 SlideAlongWalls(Vector3 from, Vector3 move)
    {
        if (capsule == null) return move;
        Vector3 result = Vector3.zero;
        Vector3 pos = from;

        for (int iter = 0; iter < 3; iter++)
        {
            float dist = move.magnitude;
            if (dist < 0.0001f) break;
            Vector3 dir = move / dist;

            GetCapsule(pos, out Vector3 top, out Vector3 bottom, out float r);
            Vector3 castBottom = bottom + Vector3.up * maxStepHeight;
            if (castBottom.y > top.y) castBottom = top;
            float castR = r - Skin;

            if (!CapsuleCast(top, castBottom, castR, dir, dist + Skin * 2f, out RaycastHit hit)
                || IsWalkable(hit.normal))
            {
                result += move;
                break;
            }

            // Avanza hasta quedarse justo antes de la pared
            float allowed = Mathf.Max(hit.distance - Skin * 2f, 0f);
            Vector3 advance = dir * allowed;
            result += advance;
            pos += advance;

            // Lo que falta, proyectado sobre la pared (solo en horizontal)
            Vector3 n = hit.normal; n.y = 0f;
            if (n.sqrMagnitude < 0.0001f) break;
            n.Normalize();
            Vector3 remaining = move - advance;
            move = remaining - n * Vector3.Dot(remaining, n);
            move.y = 0f;
        }
        return result;
    }

    // CapsuleCast que ignora triggers y al propio jugador (impacto más cercano)
    bool CapsuleCast(Vector3 top, Vector3 bottom, float r, Vector3 dir, float distance, out RaycastHit closest)
    {
        closest = default;
        int n = Physics.CapsuleCastNonAlloc(top, bottom, r, dir, hitBuffer, distance, groundMask, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < n; i++)
        {
            RaycastHit h = hitBuffer[i];
            if (IsSelf(h.collider) || h.distance <= 0f) continue;   // distance 0 = ya solapado al empezar
            if (h.distance < best) { best = h.distance; closest = h; found = true; }
        }
        return found;
    }

    // ---------- Ayudas de física ----------

    bool IsWalkable(Vector3 normal) => Vector3.Angle(normal, Vector3.up) <= maxSlopeAngle;

    bool IsSelf(Collider c) => c.attachedRigidbody == rb || c.transform.IsChildOf(transform);

    // Raycast que ignora triggers y al propio jugador (devuelve el impacto más cercano)
    bool Raycast(Vector3 origin, Vector3 dir, float distance, out RaycastHit closest)
    {
        closest = default;
        int n = Physics.RaycastNonAlloc(origin, dir, hitBuffer, distance, groundMask, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < n; i++)
        {
            if (IsSelf(hitBuffer[i].collider)) continue;
            if (hitBuffer[i].distance < best) { best = hitBuffer[i].distance; closest = hitBuffer[i]; found = true; }
        }
        return found;
    }

    // SphereCast que ignora triggers y al propio jugador (impacto más cercano)
    bool SphereCast(Vector3 origin, float r, Vector3 dir, float distance, out RaycastHit closest)
    {
        closest = default;
        int n = Physics.SphereCastNonAlloc(origin, r, dir, hitBuffer, distance, groundMask, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < n; i++)
        {
            RaycastHit h = hitBuffer[i];
            if (IsSelf(h.collider) || h.distance <= 0f) continue;
            if (h.distance < best) { best = h.distance; closest = h; found = true; }
        }
        return found;
    }

    bool CapsuleBlocked(Vector3 top, Vector3 bottom, float r)
    {
        int n = Physics.OverlapCapsuleNonAlloc(top, bottom, r, overlapBuffer, groundMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (!IsSelf(overlapBuffer[i])) return true;
        return false;
    }

    // Centros de las dos esferas de la cápsula (en mundo) si el jugador estuviera en "position".
    void GetCapsule(Vector3 position, out Vector3 top, out Vector3 bottom, out float r)
    {
        Transform t = capsule.transform;
        Vector3 s = t.lossyScale;
        r = capsule.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z));
        float h = Mathf.Max(capsule.height * Mathf.Abs(s.y), r * 2f);
        Vector3 offset = t.TransformPoint(capsule.center) - transform.position;
        Vector3 center = position + offset;
        float half = h * 0.5f - r;
        top = center + Vector3.up * half;
        bottom = center - Vector3.up * half;
    }

    void ApplyNoFriction()
    {
        var mat = new PhysicsMaterial("PM_Player_SinFriccion")
        {
            dynamicFriction = 0f,
            staticFriction = 0f,
            bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounceCombine = PhysicsMaterialCombine.Minimum
        };
        foreach (Collider c in GetComponentsInChildren<Collider>())
            if (!c.isTrigger) c.sharedMaterial = mat;
    }

    // ---------- Teletransporte (checkpoints, caídas) ----------

    /// Mueve al jugador a una posición al instante, sin inercia.
    public void Teleport(Vector3 position)
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        Vector3 delta = position - rb.position;
        rb.position = position;
        transform.position = position;
        rb.linearVelocity = Vector3.zero;
        currentMov = Vector3.zero;
        pushVelocity = Vector3.zero;
        dashTimer = 0f;
        lastPos = position;
        jumpRequested = false;
        Physics.SyncTransforms();
        // Avisa a Cinemachine para que la cámara no "viaje" desde el sitio anterior
        foreach (Transform t in GetComponentsInChildren<Transform>())
            CinemachineCore.OnTargetObjectWarped(t, delta);
    }

    // ---------- Datos del modo ----------

    ModeData CurrentData() => ModeManager.Instance != null ? ModeManager.Instance.CurrentData : null;

    float Speed()
    {
        ModeData data = CurrentData();
        return (data != null ? data.moveSpeed : fallbackSpeed) * SpeedMultiplier * ChargeSpeedMultiplier;
    }

    void OnDrawGizmosSelected()
    {
        CapsuleCollider c = capsule != null ? capsule : GetComponentInChildren<CapsuleCollider>();
        if (c == null) return;
        capsule = c;
        GetCapsule(transform.position, out _, out Vector3 bottom, out float r);
        float feetY = bottom.y - r;
        Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.8f);
        Vector3 p = new Vector3(transform.position.x, feetY + maxStepHeight, transform.position.z);
        Gizmos.DrawLine(p - transform.right * r, p + transform.right * r);   // altura máxima de escalón
    }
}
