using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// Plataforma que se mueve entre puntos (14/12). Lleva al jugador encima (PlayerMovement la detecta sola)
// y, si saltas desde ella, conservas su velocidad.
//
// Montaje:
//   Plataforma        ← tu modelo con su Collider + este script (el Rigidbody kinematic lo añade solo)
//   Punto_A, Punto_B  ← Empties que marcan el recorrido. Pueden ser hijos de la plataforma o hermanos.
//                       La posición inicial de la plataforma cuenta como primer punto (Include Start ✅).
//   Sin puntos: se mueve de su sitio a su sitio + "Offset".
//
// Cuándo se mueve (Activation):
//   Always       = siempre, desde el principio
//   OnActivate   = quieta hasta que algo llama a Activate() (un interruptor rojo, un trigger, una diana...)
//   WhilePlayerOn = solo mientras el jugador está encima (y vuelve sola al principio si Return When Empty)
//
// En Blueprints sería: Timeline / Interp To Movement entre puntos, con "Set Actor Location" con Sweep.
[DefaultExecutionOrder(-100)]   // se mueve ANTES que el jugador en cada paso de física
[RequireComponent(typeof(Rigidbody))]
public class MovingPlatform : MonoBehaviour
{
    public enum Mode { PingPong, Loop, Once }
    public enum Activation { Always, OnActivate, WhilePlayerOn }

    [Header("Recorrido")]
    [Tooltip("Puntos por los que pasa, en orden")]
    public List<Transform> points = new List<Transform>();
    [Tooltip("La posición inicial de la plataforma es el primer punto")]
    public bool includeStart = true;
    [Tooltip("Si no hay puntos: desplazamiento desde la posición inicial (en el espacio del padre)")]
    public Vector3 offset = new Vector3(0f, 0f, 6f);
    [Tooltip("PingPong = ida y vuelta · Loop = del último vuelve al primero · Once = llega al final y para")]
    public Mode mode = Mode.PingPong;
    [Tooltip("(14/12) Los puntos marcan dónde va el CENTRO del modelo (no su pivote). " +
             "Útil si el pivote del modelo está en una esquina")]
    public bool useModelCenter = true;

    [Header("Movimiento")]
    [Tooltip("Velocidad (m/s)")]
    public float speed = 2.5f;
    [Tooltip("Espera en cada punto (s)")]
    public float waitAtPoints = 1f;
    [Tooltip("Arranca y frena suave en cada tramo")]
    public bool smooth = true;

    [Header("Cuándo se mueve")]
    public Activation activation = Activation.Always;
    [Tooltip("Solo con While Player On: sin nadie encima, vuelve al primer punto")]
    public bool returnWhenEmpty = true;

    [Header("Eventos (sonido, luces...)")]
    public UnityEvent onStartMoving;
    public UnityEvent onArrive;

    /// Lo que se ha movido en el último paso de física (PlayerMovement lo suma al jugador)
    public Vector3 LastDelta { get; private set; }
    public Vector3 Velocity { get; private set; }
    public bool IsActive { get; private set; }

    Rigidbody rb;
    Transform space;                   // espacio del padre: así funciona aunque se recoloque el edificio
    readonly List<Vector3> path = new List<Vector3>();   // puntos en el espacio del padre
    int from, to, dirStep = 1;
    float t, segLen, waitTimer;
    bool moving, finished, playerOn;
    float playerOnTimer;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        space = transform.parent;

        // Del pivote al centro de lo que se ve, en el espacio del padre (sigue bien aunque el edificio gire)
        Vector3 centerLocal = Vector3.zero;
        if (useModelCenter)
        {
            Vector3 c = ModelCenter(transform);
            centerLocal = space != null ? space.InverseTransformVector(c - transform.position) : c - transform.position;
        }
        if (includeStart || points.Count == 0) path.Add(ToSpace(transform.position));
        // Cada punto = dónde va el centro -> el pivote tiene que ir a (punto - desfase)
        foreach (Transform p in points) if (p != null) path.Add(ToSpace(p.position) - centerLocal);
        if (points.Count == 0) path.Add(path[0] + offset);

        from = 0; to = Mathf.Min(1, path.Count - 1);
        segLen = Vector3.Distance(path[from], path[to]);
        IsActive = activation == Activation.Always;
    }

    Vector3 ToSpace(Vector3 world) => space != null ? space.InverseTransformPoint(world) : world;
    Vector3 ToWorld(Vector3 local) => space != null ? space.TransformPoint(local) : local;

    /// (14/12) Para PlatformStream: recorrido recto de 'startWorld' a 'endWorld', una sola vez, sin frenar.
    /// startT = en qué punto del recorrido empieza (0-1).
    public void SetupStraight(Vector3 startWorld, Vector3 endWorld, float speed, float startT = 0f)
    {
        path.Clear();
        path.Add(ToSpace(startWorld));
        path.Add(ToSpace(endWorld));
        points.Clear();
        this.speed = speed;
        mode = Mode.Once; activation = Activation.Always; IsActive = true;
        waitAtPoints = 0f; waitTimer = 0f; smooth = false;
        from = 0; to = 1; dirStep = 1; finished = false; moving = false;
        t = Mathf.Clamp01(startT);
        segLen = Vector3.Distance(path[0], path[1]);
        Vector3 pos = ToWorld(Vector3.Lerp(path[0], path[1], t));
        transform.position = pos; rb.position = pos;
    }

    /// 0-1: cuánto lleva del tramo actual
    public float SegmentProgress => t;
    public bool Finished => finished;

    // ---------- Para eventos ----------
    public void Activate() { IsActive = true; finished = false; }
    public void Deactivate() => IsActive = false;
    public void Toggle() { if (IsActive) Deactivate(); else Activate(); }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        Vector3 before = rb.position;
        if (path.Count < 2) { LastDelta = Vector3.zero; Velocity = Vector3.zero; return; }

        // ¿Hay jugador encima? (lo dice PlayerMovement a través de NotifyPlayer)
        if (playerOnTimer > 0f) playerOnTimer -= dt;
        playerOn = playerOnTimer > 0f;

        bool shouldMove = activation == Activation.WhilePlayerOn ? playerOn : IsActive;

        // Sin nadie encima: vuelve al principio
        bool atStart = from == 0 && t <= 0f && to >= from;
        if (activation == Activation.WhilePlayerOn && !playerOn && returnWhenEmpty && !atStart)
            ReturnToStart(dt);
        else if (shouldMove && !finished)
            Advance(dt);

        Vector3 pos = ToWorld(Vector3.Lerp(path[from], path[to], Ease(t)));
        rb.MovePosition(pos);
        LastDelta = pos - before;
        Velocity = LastDelta / dt;
    }

    void Advance(float dt)
    {
        if (waitTimer > 0f) { waitTimer -= dt; return; }
        if (!moving) { moving = true; onStartMoving?.Invoke(); }

        t += speed * dt / Mathf.Max(segLen, 0.001f);
        if (t < 1f) return;

        // Llegada a un punto
        t = 0f; moving = false; waitTimer = waitAtPoints;
        onArrive?.Invoke();
        from = to;
        int next = to + dirStep;
        if (next >= path.Count || next < 0)
        {
            if (mode == Mode.Once) { finished = true; to = from; segLen = 0f; return; }
            if (mode == Mode.Loop) next = 0;
            else { dirStep = -dirStep; next = to + dirStep; }
        }
        to = next;
        segLen = Vector3.Distance(path[from], path[to]);
    }

    void ReturnToStart(float dt)
    {
        waitTimer = 0f; moving = false;
        float k = speed * dt / Mathf.Max(segLen, 0.001f);
        if (to < from)
        {
            // Ya iba hacia el principio: sigue adelante por el tramo
            t += k;
            if (t < 1f) return;
            t = 0f; from = to;
            if (from == 0) { to = Mathf.Min(1, path.Count - 1); dirStep = 1; }
            else to = from - 1;
        }
        else
        {
            // Iba hacia delante: deshace el tramo hacia 'from'
            t -= k;
            if (t > 0f) return;
            t = 0f;
            if (from == 0) { dirStep = 1; return; }
            to = from; from = from - 1; t = 1f;
        }
        segLen = Vector3.Distance(path[from], path[to]);
    }

    float Ease(float k) => smooth ? k * k * (3f - 2f * k) : k;

    /// PlayerMovement lo llama cada paso de física mientras el jugador está encima
    public void NotifyPlayer() => playerOnTimer = 0.1f;

    // Centro de las mallas del objeto (y sus hijos), en mundo. Ignora mallas fusionadas por static batching.
    public static Vector3 ModelCenter(Transform root)
    {
        bool any = false;
        Bounds total = new Bounds(root.position, Vector3.zero);
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null || mf.sharedMesh.name.StartsWith("Combined Mesh")) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 m = mf.transform.localToWorldMatrix;
            for (int c = 0; c < 8; c++)
            {
                Vector3 corner = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents,
                    new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1)));
                if (!any) { total = new Bounds(corner, Vector3.zero); any = true; } else total.Encapsulate(corner);
            }
        }
        return any ? total.center : root.position;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.9f);
        // En el editor la línea sale del centro del modelo si Use Model Center está marcado
        Vector3 prev = (!Application.isPlaying && useModelCenter && points.Count > 0) ? ModelCenter(transform) : transform.position;
        bool first = true;
        if (Application.isPlaying && path.Count > 1)
        {
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 p = ToWorld(path[i]);
                Gizmos.DrawWireSphere(p, 0.2f);
                if (i > 0) Gizmos.DrawLine(prev, p);
                prev = p;
            }
            return;
        }
        if (points.Count == 0)
        {
            Vector3 end = transform.parent != null ? transform.parent.TransformPoint(transform.parent.InverseTransformPoint(transform.position) + offset) : transform.position + offset;
            Gizmos.DrawLine(transform.position, end);
            Gizmos.DrawWireSphere(end, 0.2f);
            return;
        }
        foreach (Transform p in points)
        {
            if (p == null) continue;
            if (!first || includeStart) Gizmos.DrawLine(prev, p.position);
            Gizmos.DrawWireSphere(p.position, 0.2f);
            prev = p.position; first = false;
        }
    }
}
