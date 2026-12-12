using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// Arma para recoger en su pedestal, con su trozo de color orbitando alrededor.
// Al entrar el jugador en la zona:
//   1. El arma desaparece del pedestal (se desrenderiza si tiene Materializer).
//   2. El trozo de color vuela hasta DELANTE de la cámara, se frena y se queda un momento
//      flotando (para que el jugador lo vea bien), y sale disparado hasta la muñequera del brazo.
//   3. Justo al llegar: se desbloquea el color y se activa (la 1ª vez el mundo se tiñe despacio,
//      ver WorldColorController → First Reveal).
// Sustituye al ModeUnlockTrigger de tipo Color en las salas (el de la muñequera sigue igual).
//
// Montaje:
//   Pickup_Sword   ← este script + un Collider con Is Trigger (la zona para cogerla)
//    ├─ Model      ← el modelo del arma, girado como quieras (espada vertical, punta abajo)
//    └─ Fragment   ← el trozo de color (orbita solo; su posición en la escena da igual)
[RequireComponent(typeof(Collider))]
public class WeaponPickup : MonoBehaviour
{
    [Header("Qué da")]
    public ColorMode mode = ColorMode.Blue;
    [Tooltip("Cambia a ese color al conseguirlo")]
    public bool switchToMode = true;
    [Tooltip("El brazo actual se queda un momento, se desrenderiza y aparece el arma renderizándose")]
    public bool firstEquipAnimation = true;

    [Header("Piezas")]
    [Tooltip("Modelo del arma en el pedestal")]
    public Transform model;
    [Tooltip("Trozo de color que orbita y vuela a la muñequera")]
    public Transform fragment;

    [Header("Arma en reposo")]
    [Tooltip("Cuánto sube y baja el arma (m). 0 = quieta")]
    public float modelBob = 0.05f;
    public float modelBobSpeed = 1.5f;

    [Header("Órbita del trozo")]
    [Tooltip("Centro de la órbita respecto a este objeto (en local)")]
    public Vector3 orbitCenter = new Vector3(0f, 1f, 0f);
    public float orbitRadius = 0.6f;
    [Tooltip("Vueltas por segundo")]
    public float orbitSpeed = 0.35f;
    [Tooltip("Inclinación de la órbita (grados)")]
    public float orbitTilt = 15f;
    [Tooltip("Sube y baja mientras orbita (m)")]
    public float orbitBob = 0.12f;
    [Tooltip("Giro del trozo sobre sí mismo (grados/s)")]
    public float fragmentSpin = 90f;

    [Header("Vuelo · 1) hasta delante de la cámara")]
    [Tooltip("Segundos hasta llegar delante de la cámara (sale rápido y se frena)")]
    public float toCameraTime = 0.7f;
    [Tooltip("Distancia a la cámara donde se queda flotando (m)")]
    public float presentDistance = 0.3f;
    [Tooltip("Desplazamiento en pantalla (x = derecha, y = arriba, en m a esa distancia)")]
    public Vector2 presentOffset = Vector2.zero;
    [Tooltip("Tamaño del trozo delante de la cámara: fracción de la ALTURA de la pantalla (0,4 = 40 %)")]
    [Range(0.05f, 0.9f)] public float presentScreenSize = 0.4f;
    [Tooltip("Altura del arco del vuelo (m)")]
    public float arcHeight = 0.4f;

    [Header("Vuelo · 2) flotando delante")]
    public float holdTime = 0.6f;
    [Tooltip("Mientras flota, mira a la cámara (si solo tiene una cara, que mire con su cara)")]
    public bool faceCamera = true;
    [Tooltip("La cara plana del trozo se detecta sola (su lado más fino). Si ves el lado de atrás, pon Y = 180")]
    public Vector3 faceCameraEuler = Vector3.zero;
    [Tooltip("Cuánto se balancea mientras flota (grados)")]
    public float holdWobble = 12f;

    [Header("Vuelo · 3) a la muñequera")]
    [Tooltip("Segundos hasta encajar en la muñequera (rápido)")]
    public float toWristTime = 0.25f;

    [Header("Eventos")]
    [Tooltip("Al cogerla (sonido de recoger, mensaje del SISTEMA...)")]
    public UnityEvent onPicked;
    [Tooltip("Cuando el trozo encaja en la muñequera y se activa el color")]
    public UnityEvent onColorGained;

    Vector3 modelRest;
    Vector3 faceAxis = Vector3.forward;   // normal de la cara plana (en el espacio del pivot)
    Vector3 upAxis = Vector3.up;          // lado más largo del trozo (quedará vertical en pantalla)
    float fragLongest = 0.1f;             // lado más largo del trozo (m) con escala 1
    float orbitAngle;
    bool picked;

    void Reset() => GetComponent<Collider>().isTrigger = true;

    void Start()
    {
        if (model != null) modelRest = model.localPosition;
        if (fragment != null) fragment = WrapInCenteredPivot(fragment);
    }

    // Los Seg_ del FBX tienen el origen lejos de su forma (venían del brazo): si movemos ese origen,
    // el trozo se ve desplazado (orbita lejos, se para lejos de la cámara, gira raro).
    // Solución: un padre nuevo justo en el CENTRO de lo que se ve, y movemos ese padre.
    Transform WrapInCenteredPivot(Transform t)
    {
        bool any = false;
        Bounds b = new Bounds(t.position, Vector3.zero);
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
        {
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        if (!any) return t;
        Transform pivot = new GameObject(t.name + "_Pivot").transform;
        pivot.SetParent(t.parent, false);
        pivot.position = b.center;
        pivot.rotation = t.rotation;
        t.SetParent(pivot, true);

        // Lado más fino de la malla = normal de la cara · lado más largo = "arriba"
        MeshFilter mf = t.GetComponentInChildren<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            Vector3 s = Vector3.Scale(mf.sharedMesh.bounds.size, Abs(mf.transform.lossyScale));
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            float[] len = { s.x, s.y, s.z };
            int thin = 0, longest = 0;
            for (int k = 1; k < 3; k++) { if (len[k] < len[thin]) thin = k; if (len[k] > len[longest]) longest = k; }
            if (longest == thin) longest = (thin + 1) % 3;
            faceAxis = pivot.InverseTransformDirection(mf.transform.TransformDirection(axes[thin])).normalized;
            upAxis = pivot.InverseTransformDirection(mf.transform.TransformDirection(axes[longest])).normalized;
            fragLongest = Mathf.Max(len[longest], 0.0001f) / Mathf.Max(Mathf.Abs(pivot.lossyScale.x), 0.0001f);
        }
        return pivot;
    }

    void Update()
    {
        if (!picked && model != null && modelBob > 0f)
            model.localPosition = modelRest + Vector3.up * Mathf.Sin(Time.time * modelBobSpeed) * modelBob;

        if (!picked && fragment != null)
        {
            orbitAngle += orbitSpeed * 360f * Time.deltaTime;
            fragment.position = OrbitPoint(orbitAngle);
            fragment.Rotate(Vector3.up, fragmentSpin * Time.deltaTime, Space.Self);
        }
    }

    Vector3 OrbitPoint(float angleDeg)
    {
        float a = angleDeg * Mathf.Deg2Rad;
        Vector3 local = new Vector3(Mathf.Cos(a) * orbitRadius, 0f, Mathf.Sin(a) * orbitRadius);
        local = Quaternion.Euler(orbitTilt, 0f, 0f) * local;
        local.y += Mathf.Sin(Time.time * 1.7f) * orbitBob;
        return transform.TransformPoint(orbitCenter + local);
    }

    void OnTriggerEnter(Collider other)
    {
        if (picked || other.GetComponentInParent<PlayerMovement>() == null) return;
        ModeManager mm = ModeManager.Instance;
        if (mm == null || !mm.HasWristband) return;   // sin muñequera no se puede coger
        picked = true;
        onPicked?.Invoke();

        // 1. El arma se va del pedestal
        if (model != null)
        {
            Materializer m = model.GetComponent<Materializer>();
            if (m != null) m.Disappear(); else model.gameObject.SetActive(false);
        }

        // 2. El trozo vuela a la muñequera
        if (fragment != null) StartCoroutine(Fly());
        else Gain();
    }

    IEnumerator Fly()
    {
        fragment.SetParent(null, true);
        Camera cam = Camera.main;
        if (cam == null) { fragment.gameObject.SetActive(false); Gain(); yield break; }

        Vector3 startPos = fragment.position;
        Quaternion startRot = fragment.rotation;
        Vector3 startScale = fragment.localScale;
        // Tamaño en el mundo para que ocupe "Present Screen Size" de la pantalla a esa distancia
        float screenHeightAtDist = 2f * presentDistance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float presentSize = presentScreenSize * screenHeightAtDist;
        float currentLongest = fragLongest * fragment.lossyScale.x;   // ahora mismo, en el mundo
        Vector3 presentScale = startScale * (presentSize / Mathf.Max(currentLongest, 0.0001f));

        // --- 1) Hasta delante de la cámara: sale rápido y se frena (ease-out) ---
        for (float t = 0f; t < toCameraTime; t += Time.deltaTime)
        {
            float k = t / Mathf.Max(toCameraTime, 0.01f);
            float e = 1f - (1f - k) * (1f - k) * (1f - k);
            Vector3 target = PresentPoint(cam);   // se recalcula: la cámara se mueve
            fragment.position = Vector3.Lerp(startPos, target, e) + Vector3.up * Mathf.Sin(k * Mathf.PI) * arcHeight;
            fragment.localScale = Vector3.Lerp(startScale, presentScale, e);
            fragment.rotation = faceCamera ? Quaternion.Slerp(startRot, FaceRot(cam, 0f), e)
                                           : fragment.rotation * Quaternion.Euler(0f, fragmentSpin * 3f * Time.deltaTime, 0f);
            yield return null;
        }

        // --- 2) Flotando delante (casi quieto, se balancea un poco) ---
        for (float t = 0f; t < holdTime; t += Time.deltaTime)
        {
            float k = t / Mathf.Max(holdTime, 0.01f);
            fragment.position = PresentPoint(cam) + cam.transform.up * Mathf.Sin(k * Mathf.PI) * 0.01f;
            fragment.localScale = presentScale * (1f + Mathf.Sin(k * Mathf.PI) * 0.08f);   // "respira"
            float wobble = Mathf.Sin(t * 9f) * holdWobble * (1f - k * 0.5f);
            fragment.rotation = faceCamera ? FaceRot(cam, wobble)
                                           : fragment.rotation * Quaternion.Euler(0f, fragmentSpin * Time.deltaTime, 0f);
            yield return null;
        }

        // --- 3) Disparado a la muñequera (ease-in, rápido) ---
        Quaternion holdRot = fragment.rotation;
        for (float t = 0f; t < toWristTime; t += Time.deltaTime)
        {
            float k = t / Mathf.Max(toWristTime, 0.01f);
            float e = k * k;
            Vector3 target; float targetSize;
            if (WristbandSegments.Instance == null ||
                !WristbandSegments.Instance.TryGetTarget(mode, out target, out targetSize))
            {
                target = cam.transform.position + cam.transform.forward * 0.3f - cam.transform.up * 0.25f - cam.transform.right * 0.2f;
                targetSize = presentSize * 0.2f;
            }
            // El punto de partida va pegado a la cámara (si el jugador se gira, no se queda atrás)
            Vector3 from = PresentPoint(cam);
            fragment.position = Vector3.Lerp(from, target, e);
            float endFactor = Mathf.Clamp(targetSize / Mathf.Max(presentSize, 0.0001f), 0.02f, 1f);
            fragment.localScale = presentScale * Mathf.Lerp(1f, endFactor, e);
            fragment.rotation = holdRot;
            yield return null;
        }

        fragment.gameObject.SetActive(false);
        Gain();
    }

    Vector3 PresentPoint(Camera cam)
    {
        Transform c = cam.transform;
        return c.position + c.forward * presentDistance + c.right * presentOffset.x + c.up * presentOffset.y;
    }

    Quaternion FaceRot(Camera cam, float wobbleDeg)
    {
        // La cara plana mira a la cámara y el lado largo queda vertical en pantalla
        Quaternion toCam = Quaternion.LookRotation(-cam.transform.forward, cam.transform.up);
        Quaternion axesToZY = Quaternion.Inverse(Quaternion.LookRotation(faceAxis, upAxis));
        Quaternion wobble = Quaternion.Euler(wobbleDeg * 0.3f, wobbleDeg, 0f);
        return toCam * Quaternion.Euler(faceCameraEuler) * wobble * axesToZY;
    }

    // 3. Color conseguido
    void Gain()
    {
        ModeManager mm = ModeManager.Instance;
        if (mm != null)
        {
            mm.Unlock(mode);                     // WristbandSegments enciende el trozo con un "pop"
            if (switchToMode)
            {
                // El brazo actual se queda un momento y el arma aparece renderizándose (WeaponController)
                if (firstEquipAnimation && WeaponController.Instance != null) WeaponController.Instance.RequestFirstEquip();
                mm.ForceMode(mode);              // WorldColorController: 1ª vez = transición lenta
            }
        }
        onColorGained?.Invoke();
    }

    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    static float RenderSize(Transform root)
    {
        bool any = false;
        Bounds b = new Bounds(root.position, Vector3.zero);
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
        {
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return any ? b.size.magnitude : 0f;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = mode == ColorMode.Blue ? new Color(0.2f, 0.4f, 1f) :
                       mode == ColorMode.Red ? new Color(1f, 0.2f, 0.2f) : new Color(1f, 0.85f, 0.2f);
        Vector3 prev = Vector3.zero;
        for (int i = 0; i <= 32; i++)
        {
            float a = i / 32f * Mathf.PI * 2f;
            Vector3 local = Quaternion.Euler(orbitTilt, 0f, 0f) * new Vector3(Mathf.Cos(a) * orbitRadius, 0f, Mathf.Sin(a) * orbitRadius);
            Vector3 p = transform.TransformPoint(orbitCenter + local);
            if (i > 0) Gizmos.DrawLine(prev, p);
            prev = p;
        }
    }
}
