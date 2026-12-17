using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Events;

// T014 · Cañón láser (modo Rojo, mano derecha). (10/12) SEMIAUTOMÁTICO: cada pulsación = un disparo por raycast.
// Un rayo invisible sale del centro de la cámara; el láser visible (LineRenderer) va del cañón al punto de impacto.
// T024 · Click derecho = apuntar: zoom (FOV de la cámara) y el cañón se acerca al centro.
//        Sobrecalentamiento: cada disparo calienta. Los cuadrados Heat1…HeatN del modelo se encienden
//        de atrás hacia delante; con todos encendidos el cañón se bloquea y parpadea hasta enfriarse del todo.
// T025 (10/12) · Mantener ataque = cargar (3 s desde que se pulsa). El núcleo (…LifeCharge) se enciende poco a poco
//        y parpadea cuando está listo. Al soltar: ORBE (ChargedOrb, 10/12 v2) que sale de la boca y avanza recto
//        hacia el centro de la mira, tipo Charged (abre el interruptor rojo), más daño, y retroceso que empuja al
//        jugador hacia atrás. No se puede cargar estando sobrecalentado. Atraviesa enemigos y dianas hasta tocar
//        una pared o un elemento de color (GDD). Al cargar, el jugador NO se ralentiza (los otros dos sí).
public class CannonWeapon : WeaponBase
{
    [Header("Disparo")]
    [Tooltip("Máximo de disparos por segundo (pulsando muy rápido no se pasa de aquí)")]
    public float fireRate = 6f;
    [Tooltip("Si pulsas un poco antes de poder disparar, el disparo se guarda este tiempo (s) y sale en cuanto puede")]
    public float inputBuffer = 0.15f;
    public float range = 60f;
    public float damage = 1f;

    [Header("Láser visible")]
    [Tooltip("Punta del cañón (de donde sale el láser visible). Vacío = busca 'Ref_Muzzle' / 'Muzzle' en el modelo")]
    public Transform muzzle;
    [Tooltip("LineRenderer del láser (asígnale un material Unlit rojo)")]
    public LineRenderer laser;
    public float laserVisibleTime = 0.05f;

    [Header("Retroceso provisional")]
    public float recoilDistance = 0.08f;
    public float recoilReturnSpeed = 18f;

    [Header("Apuntar (click derecho) · T024")]
    [Tooltip("Campo de visión al apuntar (el normal es el de la cámara, ~60)")]
    public float aimFov = 40f;
    [Tooltip("Rapidez del zoom")]
    public float aimSpeed = 12f;
    [Tooltip("Cuánto se mueve el cañón hacia el centro al apuntar (local, m)")]
    public Vector3 aimModelOffset = new Vector3(-0.2f, 0.06f, 0f);
    [Tooltip("La cámara de Cinemachine. Vacío = la busca sola")]
    public CinemachineCamera vcam;

    [Header("Sobrecalentamiento · T024")]
    [Tooltip("Calor por disparo (1 = lleno). 0,08 ≈ 12 disparos = 2 s manteniendo")]
    public float heatPerShot = 0.08f;
    [Tooltip("Enfriamiento por segundo cuando no disparas")]
    public float coolRate = 0.5f;
    [Tooltip("Espera tras el último disparo antes de empezar a enfriar (s)")]
    public float coolDelay = 0.35f;
    [Tooltip("Enfriamiento por segundo cuando se ha sobrecalentado (bloqueado hasta llegar a 0)")]
    public float overheatCoolRate = 0.6f;
    [Tooltip("Color de un cuadrado encendido")]
    public Color heatOnColor = new Color(1f, 0.55f, 0.25f, 1f);
    [Tooltip("Color del parpadeo al sobrecalentarse")]
    public Color overheatBlinkColor = Color.white;
    public float overheatBlinkSpeed = 8f;

    [Header("Disparo cargado · T025")]
    [Tooltip("Segundos desde que se pulsa hasta que está cargado (incluye el 'Hold Threshold')")]
    public float chargeTime = 3f;
    public float chargedDamage = 5f;
    public float chargedRange = 90f;
    [Tooltip("Prefab del orbe (solo visual: esfera, partículas, trail...). Vacío = esfera con el material del láser")]
    public GameObject orbPrefab;
    [Tooltip("Velocidad del orbe (m/s). El láser normal es instantáneo")]
    public float orbSpeed = 35f;
    [Tooltip("Radio con el que el orbe toca las cosas (m)")]
    public float orbRadius = 0.25f;
    [Tooltip("Tamaño de la esfera provisional (si no hay prefab)")]
    public float orbVisualSize = 0.45f;
    [Tooltip("Opcional: prefab que aparece donde explota (partículas, destello...)")]
    public GameObject orbImpactPrefab;
    [Tooltip("Calor que suma el disparo cargado (0 = nada)")]
    public float chargedHeat = 0f;
    [Tooltip("Velocidad con la que empuja al jugador hacia atrás (m/s). Apuntando al suelo, lo levanta")]
    public float playerRecoil = 7f;
    [Tooltip("Retroceso del modelo del cañón")]
    public float chargedModelRecoil = 0.2f;
    [Tooltip("Temblor del cañón mientras carga (m, al máximo)")]
    public float chargeShake = 0.006f;
    [Tooltip("Color del núcleo cargando (de apagado a este)")]
    public Color coreChargeColor = new Color(1f, 0.35f, 0.2f, 1f);
    [Tooltip("Color del parpadeo del núcleo cuando está listo")]
    public Color coreReadyColor = Color.white;

    [Header("Eventos · T024 (sonidos)")]
    public UnityEvent onOverheat;    // se ha bloqueado
    public UnityEvent onCooled;      // vuelve a poder disparar
    public UnityEvent onAimStart;
    public UnityEvent onAimEnd;
    public UnityEvent onDryFire;     // pulsar sobrecalentado ("clic" sin disparo)
    public UnityEvent onOrbImpact;   // el orbe explota contra una pared o elemento

    public float Heat { get; private set; }          // 0..1
    public bool Overheated { get; private set; }
    public bool Aiming { get; private set; }

    float nextShotTime, lastShotTime, bufferUntil = -1f;
    float baseLaserWidth = -1f;
    Coroutine laserRoutine;
    readonly List<Renderer> coreRenderers = new List<Renderer>();
    readonly List<Color> coreOffColors = new List<Color>();
    Vector3 modelRestPos;
    Transform modelT;
    float aimT;                  // 0 = sin apuntar, 1 = apuntando
    float baseFov = -1f;
    readonly List<Renderer> heatSquares = new List<Renderer>();
    readonly List<Color> heatOffColors = new List<Color>();
    MaterialPropertyBlock mpb;
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    public override void Init(Transform aimTransform, LayerMask mask)
    {
        base.Init(aimTransform, mask);
        if (model != null) { modelT = model.transform; modelRestPos = modelT.localPosition; }
        if (laser != null) laser.enabled = false;
        if (vcam == null) vcam = FindAnyObjectByType<CinemachineCamera>();
        mpb = new MaterialPropertyBlock();

        // Punta del cañón: si no se ha asignado, se busca por nombre dentro del modelo
        if (muzzle == null && model != null)
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
                if (t.name == "Ref_Muzzle" || t.name == "Muzzle") { muzzle = t; break; }

        // Cuadrados de calor: Heat1, Heat2… (ordenados por su número)
        heatSquares.Clear(); heatOffColors.Clear();
        if (model != null)
        {
            var found = new List<(int n, Renderer r)>();
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                Match m = Regex.Match(r.name, @"^Heat_?(\d+)");
                if (m.Success) found.Add((int.Parse(m.Groups[1].Value), r));
            }
            found.Sort((a, b) => a.n.CompareTo(b.n));
            foreach (var f in found)
            {
                heatSquares.Add(f.r);
                Material mat = f.r.sharedMaterial;
                heatOffColors.Add(mat != null && mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId) : Color.black);
            }
        }
        // Núcleo de carga: cualquier pieza con "LifeCharge" o "Core" en el nombre
        coreRenderers.Clear(); coreOffColors.Clear();
        if (model != null)
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
                if (r.name.Contains("LifeCharge") || r.name.Contains("Core"))
                {
                    coreRenderers.Add(r);
                    Material mat = r.sharedMaterial;
                    coreOffColors.Add(mat != null && mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId) : Color.black);
                }
        if (laser != null) baseLaserWidth = laser.widthMultiplier;

        UpdateHeatVisual();
        UpdateCoreVisual();
    }

    public override void Unequip(bool silent = false)
    {
        base.Unequip(silent);
        if (laser != null) { laser.enabled = false; if (baseLaserWidth > 0f) laser.widthMultiplier = baseLaserWidth; }
        laserRoutine = null;
        bufferUntil = -1f;
        if (modelT != null) modelT.localPosition = modelRestPos;
        aimT = 0f;
        if (Aiming) { Aiming = false; if (!silent) onAimEnd?.Invoke(); }
        ApplyFov();
    }

    // Click derecho (lo llama WeaponController)
    public override void TickSecondary(bool pressed, bool held, bool released)
    {
        if (held != Aiming)
        {
            Aiming = held;
            if (Aiming) onAimStart?.Invoke(); else onAimEnd?.Invoke();
        }
    }

    public override void Tick(bool attackPressed, bool attackHeld, bool attackReleased)
    {
        float dt = Time.deltaTime;

        // --- Apuntar: zoom y cañón hacia el centro ---
        aimT = Mathf.MoveTowards(aimT, Aiming ? 1f : 0f, aimSpeed * dt);
        float k = aimT * aimT * (3f - 2f * aimT);   // suavizado
        ApplyFov(k);
        Vector3 rest = modelRestPos + aimModelOffset * k;

        // El retroceso vuelve a su sitio poco a poco
        if (modelT != null)
        {
            modelT.localPosition = Vector3.Lerp(modelT.localPosition, rest, recoilReturnSpeed * dt);
            if (IsCharging) modelT.localPosition += Random.insideUnitSphere * chargeShake * ChargeProgress;
        }

        // --- Calor ---
        CoolDown(dt);

        // --- Disparo normal: uno por pulsación (con buffer) ---
        if (attackPressed)
        {
            if (Overheated) onDryFire?.Invoke();
            else bufferUntil = Time.time + inputBuffer;
        }
        if (!Overheated && Time.time <= bufferUntil && Time.time >= nextShotTime)
        {
            bufferUntil = -1f;
            nextShotTime = Time.time + 1f / Mathf.Max(fireRate, 0.01f);
            Fire(rest, charged: false);
            AddHeat(heatPerShot);
        }

        // --- Mantener = cargar · soltar cargado = disparo cargado ---
        if (TickCharge(attackPressed, attackHeld, attackReleased, !Overheated, chargeTime) == ChargeResult.Released)
        {
            nextShotTime = Time.time + 1f / Mathf.Max(fireRate, 0.01f);
            Fire(rest, charged: true);
            AddHeat(chargedHeat);
        }

        UpdateHeatVisual();
        UpdateCoreVisual();
    }

    // (12/12) El cañón se enfría también guardado (en otro color): así no vuelves a sacarlo sobrecalentado.
    void Update()
    {
        if (!IsEquipped && Time.timeScale > 0f) CoolDown(Time.deltaTime);
    }

    void CoolDown(float dt)
    {
        if (Heat <= 0f && !Overheated) return;
        if (Overheated)
        {
            Heat = Mathf.MoveTowards(Heat, 0f, overheatCoolRate * dt);
            if (Heat <= 0f) { Overheated = false; onCooled?.Invoke(); }
        }
        else if (Time.time - lastShotTime > coolDelay)
        {
            Heat = Mathf.MoveTowards(Heat, 0f, coolRate * dt);
        }
    }

    void AddHeat(float amount)
    {
        lastShotTime = Time.time;
        if (amount <= 0f) return;
        Heat = Mathf.Min(1f, Heat + amount);
        if (Heat >= 1f && !Overheated) { Overheated = true; onOverheat?.Invoke(); }
    }

    void UpdateCoreVisual()
    {
        if (coreRenderers.Count == 0) return;
        bool blinkOn = IsChargeReady && Mathf.Repeat(Time.time * overheatBlinkSpeed, 1f) < 0.5f;
        for (int i = 0; i < coreRenderers.Count; i++)
        {
            Color c = Color.Lerp(coreOffColors[i], coreChargeColor, ChargeProgress);
            if (IsChargeReady) c = blinkOn ? coreReadyColor : coreChargeColor;
            Renderer r = coreRenderers[i];
            r.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColorId, c);
            r.SetPropertyBlock(mpb);
        }
    }

    void ApplyFov(float k = 0f)
    {
        if (vcam == null) return;
        var lens = vcam.Lens;
        if (baseFov < 0f) baseFov = lens.FieldOfView;
        lens.FieldOfView = Mathf.Lerp(baseFov, aimFov, k);
        vcam.Lens = lens;
    }

    void UpdateHeatVisual()
    {
        int n = heatSquares.Count;
        if (n == 0) return;
        int lit = Mathf.CeilToInt(Heat * n - 0.001f);
        bool blinkOn = Overheated && Mathf.Repeat(Time.time * overheatBlinkSpeed, 1f) < 0.5f;
        for (int i = 0; i < n; i++)
        {
            Color c = i < lit ? heatOnColor : heatOffColors[i];
            // (16/12) Sobrecalentado: parpadean solo los que siguen encendidos, y se van apagando de arriba
            // abajo mientras se enfría (el calor baja a "Overheat Cool Rate"): vacío = vuelves a disparar
            if (Overheated && i < lit) c = blinkOn ? overheatBlinkColor : heatOnColor;
            Renderer r = heatSquares[i];
            r.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColorId, c);
            r.SetPropertyBlock(mpb);
        }
    }

    void Fire(Vector3 rest, bool charged)
    {
        if (charged) onChargedAttack?.Invoke(); else onAttack?.Invoke();

        float dist = charged ? chargedRange : range;
        Vector3 end = aim.position + aim.forward * dist;
        // RaycastAll + el más cercano que no sea el jugador
        RaycastHit[] hits = Physics.RaycastAll(aim.position, aim.forward, dist, hitMask, QueryTriggerInteraction.Ignore);

        if (charged)
        {
            // Punto al que apunta la mira (lo primero que hay en el centro de la pantalla que no sea "pared
            // atravesable"); el orbe sale de la boca del cañón hacia ese punto.
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit h in hits)
            {
                if (IsPlayer(h.collider)) continue;
                end = h.point;
                break;
            }
            SpawnOrb(end);
            FinishShot(rest, end, true);
            return;
        }

        float best = float.MaxValue;
        RaycastHit? closest = null;
        foreach (RaycastHit h in hits)
        {
            if (IsPlayer(h.collider)) continue;
            if (h.distance < best) { best = h.distance; closest = h; }
        }
        if (closest.HasValue)
        {
            end = closest.Value.point;
            HitRaycast(closest.Value, AttackType.Basic, damage);
        }
        FinishShot(rest, end, false);
    }

    void SpawnOrb(Vector3 target)
    {
        Vector3 start = muzzle != null ? muzzle.position : aim.position + aim.forward * 0.5f;
        Vector3 dir = target - start;
        if (dir.sqrMagnitude < 0.25f) dir = aim.forward;   // objetivo pegado a la cara: recto

        GameObject orb;
        if (orbPrefab != null) orb = Instantiate(orbPrefab, start, Quaternion.identity);
        else
        {
            orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.name = "ChargedOrb (provisional)";
            orb.transform.position = start;
            orb.transform.localScale = Vector3.one * orbVisualSize;
            Renderer r = orb.GetComponent<Renderer>();
            if (laser != null && laser.sharedMaterial != null) r.sharedMaterial = laser.sharedMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        ChargedOrb co = orb.GetComponent<ChargedOrb>();
        if (co == null) co = orb.AddComponent<ChargedOrb>();
        co.Launch(dir, orbSpeed, orbRadius, chargedRange, chargedDamage, mode, hitMask, orbImpactPrefab,
                  () => onHit?.Invoke(), _ => onOrbImpact?.Invoke());
    }

    // Retroceso y láser visible (común al disparo normal y al cargado)
    void FinishShot(Vector3 rest, Vector3 end, bool charged)
    {
        if (modelT != null) modelT.localPosition = rest - Vector3.forward * (charged ? chargedModelRecoil : recoilDistance);
        if (charged && player != null && playerRecoil > 0f) player.AddImpulse(-aim.forward * playerRecoil);

        if (charged) return;   // el cargado ya no es un rayo: es el orbe
        if (laser != null)
        {
            if (laserRoutine != null) StopCoroutine(laserRoutine);
            laserRoutine = StartCoroutine(ShowLaser(end));
        }
    }

    IEnumerator ShowLaser(Vector3 end)
    {
        Vector3 start = muzzle != null ? muzzle.position : aim.position;
        if (baseLaserWidth < 0f) baseLaserWidth = laser.widthMultiplier;
        laser.widthMultiplier = baseLaserWidth;
        laser.useWorldSpace = true;
        laser.positionCount = 2;
        laser.SetPosition(0, start);
        laser.SetPosition(1, end);
        laser.enabled = true;
        yield return new WaitForSeconds(laserVisibleTime);
        laser.enabled = false;
        laserRoutine = null;
    }
}
