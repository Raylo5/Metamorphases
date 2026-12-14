using UnityEngine;

// T035 · Movimiento de los brazos en 1ª persona (va en WeaponHolder, el hijo de la Main Camera).
// Le da vida al arma sin animaciones:
//  - Inercia al girar la cámara (el arma se queda un poco atrás y se inclina).
//  - Balanceo al andar (más rápido cuanto más rápido vas) y respiración suave en reposo.
//  - Al cambiar de color, el arma nueva "sube" desde abajo (salvo en la presentación de un arma nueva).
//  - Al aterrizar, un pequeño golpe hacia abajo.
//  - (12/12) Corriendo con los guantes (sprint), el balanceo se acelera y se hace un poco más amplio,
//    y los brazos se inclinan un pelín hacia delante, para que se note que corres.
// Solo mueve el WeaponHolder: no toca las posiciones que usan las armas (retroceso, puñetazos, cortes).
public class ViewmodelSway : MonoBehaviour
{
    [Tooltip("El jugador (para saber si anda y si está en el suelo). Vacío = lo busca solo")]
    public PlayerMovement player;

    [Header("Inercia al girar")]
    [Tooltip("Cuánto se queda atrás el arma al girar (grados por cada grado/segundo de giro)")]
    public float swayAmount = 0.015f;
    [Tooltip("Inclinación lateral al girar")]
    public float swayRoll = 0.02f;
    [Tooltip("Máximo de inercia (grados)")]
    public float swayMax = 6f;
    [Tooltip("Rapidez con la que el arma alcanza a la cámara")]
    public float swaySmooth = 10f;

    [Header("Balanceo al andar")]
    [Tooltip("Velocidad a la que el balanceo es completo (m/s)")]
    public float bobReferenceSpeed = 6f;
    [Tooltip("Pasos por segundo a la velocidad de referencia")]
    public float bobFrequency = 1.8f;
    [Tooltip("Movimiento lateral (m)")]
    public float bobSide = 0.012f;
    [Tooltip("Movimiento vertical (m)")]
    public float bobUp = 0.01f;

    [Header("Corriendo (sprint de los guantes)")]
    [Tooltip("Multiplica la rapidez del balanceo mientras corres")]
    public float sprintBobSpeed = 1.6f;
    [Tooltip("Multiplica la amplitud del balanceo mientras corres")]
    public float sprintBobAmount = 1.4f;
    [Tooltip("Inclinación hacia delante de los brazos al correr (grados). 0 = nada")]
    public float sprintTilt = 4f;
    [Tooltip("Cuánto bajan los brazos al correr (m). 0 = nada")]
    public float sprintDrop = 0.015f;
    [Tooltip("Rapidez con la que entra y sale el modo correr")]
    public float sprintBlendSpeed = 8f;

    [Header("Respiración (quieto)")]
    public float breathAmount = 0.004f;
    public float breathSpeed = 1.2f;

    [Header("Sacar el arma al cambiar de color")]
    [Tooltip("Cuánto baja el arma al cambiar (m)")]
    public float equipDrop = 0.25f;
    [Tooltip("Giro hacia abajo al cambiar (grados)")]
    public float equipTilt = 25f;
    [Tooltip("Duración de la subida (s)")]
    public float equipTime = 0.3f;

    [Header("Aterrizaje")]
    public float landDip = 0.04f;
    public float landRecover = 8f;

    Vector3 basePos;
    Quaternion baseRot;
    Quaternion lastCamRot;
    Vector3 swayEuler;
    float bobPhase, bobWeight, equipT = 1f, land, sprintBlend;
    GlovesWeapon gloves;

    void Start()
    {
        basePos = transform.localPosition;
        baseRot = transform.localRotation;
        if (player == null) player = FindAnyObjectByType<PlayerMovement>();
        gloves = FindAnyObjectByType<GlovesWeapon>(FindObjectsInactive.Include);
        if (transform.parent != null) lastCamRot = transform.parent.rotation;

        if (player != null) player.onLanded.AddListener(OnLanded);
        if (ModeManager.Instance != null)
        {
            ModeManager.Instance.onModeChanged.AddListener(OnModeChanged);
            ModeManager.Instance.onWristbandObtained.AddListener(PlayEquip);
        }
    }

    void OnDestroy()
    {
        if (player != null) player.onLanded.RemoveListener(OnLanded);
        if (ModeManager.Instance != null)
        {
            ModeManager.Instance.onModeChanged.RemoveListener(OnModeChanged);
            ModeManager.Instance.onWristbandObtained.RemoveListener(PlayEquip);
        }
    }

    void OnModeChanged(ColorMode mode)
    {
        // (13/12) Primera vez con un arma: el brazo actual se queda quieto y luego se desrenderiza
        // (WeaponController); no tiene que volver a "subir" desde abajo.
        if (WeaponController.Instance != null && WeaponController.Instance.SuppressEquipAnimation) return;
        PlayEquip();
    }
    void PlayEquip() => equipT = 0f;
    void OnLanded() => land = 1f;

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;   // pausa

        // --- Inercia: cuánto ha girado la cámara este frame ---
        Transform cam = transform.parent;
        Vector3 target = Vector3.zero;
        if (cam != null)
        {
            Quaternion delta = Quaternion.Inverse(lastCamRot) * cam.rotation;
            lastCamRot = cam.rotation;
            Vector3 d = delta.eulerAngles;
            float yaw = Mathf.DeltaAngle(0f, d.y) / dt;     // grados por segundo
            float pitch = Mathf.DeltaAngle(0f, d.x) / dt;
            target = new Vector3(
                Mathf.Clamp(-pitch * swayAmount, -swayMax, swayMax),
                Mathf.Clamp(-yaw * swayAmount, -swayMax, swayMax),
                Mathf.Clamp(yaw * swayRoll, -swayMax, swayMax));
        }
        swayEuler = Vector3.Lerp(swayEuler, target, 1f - Mathf.Exp(-swaySmooth * dt));

        // --- Balanceo al andar ---
        float speed = 0f;
        bool grounded = true;
        if (player != null) { speed = player.HorizontalVelocity.magnitude; grounded = player.IsGrounded; }
        float wanted = grounded ? Mathf.Clamp01(speed / Mathf.Max(bobReferenceSpeed, 0.01f)) : 0f;
        bobWeight = Mathf.Lerp(bobWeight, wanted, 1f - Mathf.Exp(-8f * dt));
        // Corriendo con los guantes: balanceo más rápido y más amplio
        bool sprinting = gloves != null && gloves.IsEquipped && gloves.IsSprinting && grounded;
        sprintBlend = Mathf.MoveTowards(sprintBlend, sprinting ? 1f : 0f, sprintBlendSpeed * dt);
        float bobSpeedMul = Mathf.Lerp(1f, sprintBobSpeed, sprintBlend);
        float bobAmountMul = Mathf.Lerp(1f, sprintBobAmount, sprintBlend);

        bobPhase += dt * bobFrequency * bobSpeedMul * Mathf.PI * 2f * Mathf.Max(wanted, 0.2f);
        Vector3 bob = new Vector3(Mathf.Sin(bobPhase) * bobSide, -Mathf.Abs(Mathf.Cos(bobPhase)) * bobUp, 0f) * bobWeight * bobAmountMul;
        Vector3 sprintPos = new Vector3(0f, -sprintDrop * sprintBlend, 0f);
        Quaternion sprintRot = Quaternion.Euler(sprintTilt * sprintBlend, 0f, 0f);

        // --- Respiración ---
        Vector3 breath = new Vector3(0f, Mathf.Sin(Time.time * breathSpeed) * breathAmount, 0f) * (1f - bobWeight);

        // --- Sacar el arma (sube desde abajo con frenada suave) ---
        equipT = Mathf.Min(1f, equipT + dt / Mathf.Max(equipTime, 0.01f));
        float e = 1f - equipT;
        e = e * e;   // empieza rápido y frena al llegar
        Vector3 equipPos = new Vector3(0f, -equipDrop * e, 0f);
        Quaternion equipRot = Quaternion.Euler(equipTilt * e, 0f, 0f);

        // --- Aterrizaje ---
        land = Mathf.Lerp(land, 0f, 1f - Mathf.Exp(-landRecover * dt));
        Vector3 landPos = new Vector3(0f, -landDip * land, 0f);

        transform.localPosition = basePos + bob + breath + equipPos + landPos + sprintPos;
        transform.localRotation = baseRot * equipRot * sprintRot * Quaternion.Euler(swayEuler);
    }
}
