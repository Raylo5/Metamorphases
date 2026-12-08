using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Events;

// T014 · Cañón láser (modo Rojo, mano derecha). Mantener ataque = disparo automático por raycast.
// Un rayo invisible sale del centro de la cámara; el láser visible (LineRenderer) va del cañón al punto de impacto.
// T024 · Click derecho = apuntar: zoom (FOV de la cámara) y el cañón se acerca al centro.
//        Sobrecalentamiento: cada disparo calienta. Los cuadrados Heat1…HeatN del modelo se encienden
//        de atrás hacia delante; con todos encendidos el cañón se bloquea y parpadea hasta enfriarse del todo.
// (Pendiente: disparo cargado T025.)
public class CannonWeapon : WeaponBase
{
    [Header("Disparo")]
    [Tooltip("Disparos por segundo manteniendo el botón")]
    public float fireRate = 6f;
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

    [Header("Eventos · T024 (sonidos)")]
    public UnityEvent onOverheat;    // se ha bloqueado
    public UnityEvent onCooled;      // vuelve a poder disparar
    public UnityEvent onAimStart;
    public UnityEvent onAimEnd;

    public float Heat { get; private set; }          // 0..1
    public bool Overheated { get; private set; }
    public bool Aiming { get; private set; }

    float nextShotTime, lastShotTime;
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
        UpdateHeatVisual();
    }

    public override void Unequip(bool silent = false)
    {
        base.Unequip(silent);
        if (laser != null) laser.enabled = false;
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
            modelT.localPosition = Vector3.Lerp(modelT.localPosition, rest, recoilReturnSpeed * dt);

        // --- Calor ---
        if (Overheated)
        {
            Heat = Mathf.MoveTowards(Heat, 0f, overheatCoolRate * dt);
            if (Heat <= 0f) { Overheated = false; onCooled?.Invoke(); }
        }
        else if (Time.time - lastShotTime > coolDelay)
        {
            Heat = Mathf.MoveTowards(Heat, 0f, coolRate * dt);
        }

        if (!Overheated && attackHeld && Time.time >= nextShotTime)
        {
            nextShotTime = Time.time + 1f / Mathf.Max(fireRate, 0.01f);
            Fire(rest);
            lastShotTime = Time.time;
            Heat = Mathf.Min(1f, Heat + heatPerShot);
            if (Heat >= 1f) { Overheated = true; onOverheat?.Invoke(); }
        }

        UpdateHeatVisual();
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
            if (Overheated) c = blinkOn ? overheatBlinkColor : heatOnColor;
            Renderer r = heatSquares[i];
            r.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColorId, c);
            r.SetPropertyBlock(mpb);
        }
    }

    void Fire(Vector3 rest)
    {
        onAttack?.Invoke();

        Vector3 end = aim.position + aim.forward * range;
        // RaycastAll + el más cercano que no sea el jugador
        RaycastHit[] hits = Physics.RaycastAll(aim.position, aim.forward, range, hitMask, QueryTriggerInteraction.Ignore);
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

        if (modelT != null) modelT.localPosition = rest - Vector3.forward * recoilDistance;
        if (laser != null) StartCoroutine(ShowLaser(end));
    }

    IEnumerator ShowLaser(Vector3 end)
    {
        Vector3 start = muzzle != null ? muzzle.position : aim.position;
        laser.useWorldSpace = true;
        laser.positionCount = 2;
        laser.SetPosition(0, start);
        laser.SetPosition(1, end);
        laser.enabled = true;
        yield return new WaitForSeconds(laserVisibleTime);
        laser.enabled = false;
    }
}
