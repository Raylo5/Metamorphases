using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// Hace que un objeto (y sus hijos) se "renderice": aparece o desaparece por celdas
// con el efecto de MM_Materialize.hlsl. Sirve para plataformas que se generan al coger la
// muñequera, puentes que salen al disparar una diana, puertas que se desrenderizan, muros que
// se rompen, plataformas que caen al pisarlas...
//
// Requisito: los materiales de sus Mesh Renderers usan SG_MonoWorld (mundo) o
// Metamorphases/ElementMaterialize (elementos de color). Con otro shader no se verá el efecto.
//
// Funciona con una ESFERA que crece desde un origen (abajo del objeto, su centro, un punto...)
// y le manda al shader el origen y el radio con un MaterialPropertyBlock (por objeto).
// Equivale en Blueprints a: Timeline (0 → 1) → "Set Scalar Parameter Value" en un material dinámico.
[DisallowMultipleComponent]
public class Materializer : MonoBehaviour
{
    public enum StartState { Visible, Hidden }
    public enum OriginMode { Bottom, Center, Top, Point, Player }

    [Header("Al empezar")]
    public StartState startState = StartState.Hidden;

    [Header("Aparición")]
    [Tooltip("Desde dónde crece la esfera. Bottom = sube desde abajo · Point = desde un objeto (p. ej. la muñequera)")]
    public OriginMode origin = OriginMode.Bottom;
    [Tooltip("Solo con Origin = Point")]
    public Transform originPoint;
    [Tooltip("Segundos que tarda en aparecer / desaparecer del todo")]
    public float duration = 1.2f;

    [Header("Tamaño de las celdas")]
    [Tooltip("1 = celdas normales (0,5 m). Para objetos pequeños en la escena (el arma del pedestal) prueba 0,1-0,2")]
    public float cellScale = 1f;

    [Header("Viewmodel (brazos y armas)")]
    [Tooltip("Márcalo en los modelos que van pegados a la cámara: celdas pequeñas y pegadas a la cámara")]
    public bool viewmodel = false;
    [Tooltip("Tamaño de las celdas respecto al del mundo (0,06 = celdas de 3 cm si las del mundo son de 50 cm)")]
    public float viewmodelCellScale = 0.06f;

    [Header("Colisiones")]
    [Tooltip("Enciende y apaga los colliders con el objeto (oculto = no se puede pisar ni golpear)")]
    public bool controlColliders = true;
    [Range(0f, 1f)] [Tooltip("Al aparecer, a qué parte del efecto se encienden los colliders")]
    public float collidersOnAt = 0.35f;
    [Tooltip("Al desaparecer, los colliders se apagan al momento (muros rotos, puertas que se abren)")]
    public bool collidersOffInstantly = true;

    [Header("Volver a aparecer")]
    [Tooltip("> 0: tras desaparecer, vuelve a aparecer pasados estos segundos (plataformas que caen)")]
    public float autoRestoreAfter = 0f;
    [Tooltip("Vuelve a su estado inicial cuando el jugador reaparece en un checkpoint")]
    public bool resetOnRespawn = false;

    [Header("Eventos (sonido de render / glitch...)")]
    public UnityEvent onAppearStart;
    public UnityEvent onAppeared;
    public UnityEvent onDisappearStart;
    public UnityEvent onDisappeared;

    public bool IsVisible => state == State.Visible;
    public bool IsHidden => state == State.Hidden;

    enum State { Visible, Hidden, Partial }
    State state = State.Visible;

    static readonly int OriginID = Shader.PropertyToID("_RevealOrigin");
    static readonly int RadiusID = Shader.PropertyToID("_RevealRadius");

    Renderer[] rends;
    Collider[] cols;
    bool[] colWasEnabled;
    bool[] rendHiddenByMe;   // solo volvemos a encender los que apagamos nosotros (no los Seg_ bloqueados, etc.)
    MaterialPropertyBlock block;
    Coroutine routine;
    bool appearing;
    bool initialized;

    void Awake() => Init();

    void Init()
    {
        if (initialized) return;
        initialized = true;
        rends = GetComponentsInChildren<Renderer>(true);
        cols = GetComponentsInChildren<Collider>(true);
        colWasEnabled = new bool[cols.Length];
        rendHiddenByMe = new bool[rends.Length];
        for (int i = 0; i < cols.Length; i++) colWasEnabled[i] = cols[i].enabled;
        // (14/12) Si empieza oculto, al aparecer se encienden TODOS sus renderers y colliders.
        // Antes se respetaba cómo estaban al empezar; pero una COPIA de un objeto que ya estaba oculto
        // (las plataformas de PlatformStream) nacía con todo apagado y nunca llegaba a verse.
        if (startState == StartState.Hidden)
        {
            for (int i = 0; i < cols.Length; i++) colWasEnabled[i] = !cols[i].isTrigger || cols[i].enabled;
            for (int i = 0; i < rends.Length; i++) if (rends[i] != null && !rends[i].enabled) rendHiddenByMe[i] = true;
        }
        block = new MaterialPropertyBlock();
        if (startState == StartState.Hidden) HideInstant();
    }

    void OnEnable() => Checkpoint.OnRespawn += OnPlayerRespawn;
    void OnDisable() => Checkpoint.OnRespawn -= OnPlayerRespawn;

    void OnPlayerRespawn()
    {
        if (!resetOnRespawn) return;
        if (startState == StartState.Visible) AppearInstant(); else HideInstant();
    }

    // ---------- Para los eventos del Inspector ----------

    public void Appear() => StartAnim(true, 0f);
    public void Disappear() => StartAnim(false, 0f);
    public void AppearWithDelay(float seconds) => StartAnim(true, seconds);
    public void DisappearWithDelay(float seconds) => StartAnim(false, seconds);
    public void Toggle() { if (state == State.Hidden || (state == State.Partial && !appearing)) Appear(); else Disappear(); }

    public void AppearInstant()
    {
        Init();
        StopAnim();
        appearing = true;
        Apply(Vector3.zero, float.MaxValue, 0f, 0f, true);
    }

    public void HideInstant()
    {
        Init();
        StopAnim();
        appearing = false;
        Apply(Vector3.zero, 0f, 0f, 1f, false);
    }

    // ---------- Animación propia ----------

    void StartAnim(bool appear, float delay)
    {
        Init();
        if (!gameObject.activeInHierarchy) return;
        StopAnim();
        routine = StartCoroutine(Anim(appear, delay));
    }

    void StopAnim()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
    }

    IEnumerator Anim(bool appear, float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        appearing = appear;
        Vector3 o = GetOrigin();
        GetRange(o, out float dMin, out float dMax);

        if (appear) onAppearStart?.Invoke(); else onDisappearStart?.Invoke();

        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            // El viewmodel se mueve con la cámara: el origen se recalcula cada frame
            if (viewmodel) { o = GetOrigin(); GetRange(o, out dMin, out dMax); }
            float full = dMax + Extra;
            float from = appear ? dMin : full, to = appear ? full : dMin;
            Apply(o, Mathf.Lerp(from, to, t / Mathf.Max(duration, 0.01f)), dMin, dMax, appear);
            yield return null;
        }
        Apply(o, appear ? float.MaxValue : 0f, dMin, dMax, appear);
        routine = null;

        if (!appear && autoRestoreAfter > 0f)
        {
            yield return new WaitForSeconds(autoRestoreAfter);
            routine = StartCoroutine(Anim(true, 0f));
        }
    }

    // ---------- Para MaterializeGroup (una ola que cruza varios objetos) ----------

    public void ApplyShared(Vector3 o, float radius, bool appear)
    {
        Init();
        StopAnim();
        appearing = appear;
        GetRange(o, out float dMin, out float dMax);
        Apply(o, radius, dMin, dMax, appear);
    }

    public void NotifyGroupStart(bool appear)
    {
        if (appear) onAppearStart?.Invoke(); else onDisappearStart?.Invoke();
    }

    // ---------- Núcleo ----------

    void Apply(Vector3 o, float radius, float dMin, float dMax, bool appear)
    {
        float full = dMax + Extra;
        State newState;
        float progress;

        if (radius >= full) { newState = State.Visible; progress = 1f; }
        else if (radius <= dMin || radius <= 0f) { newState = State.Hidden; progress = 0f; }
        else { newState = State.Partial; progress = Mathf.InverseLerp(dMin, full, radius); }

        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null) continue;
            if (newState == State.Hidden)
            {
                if (r.enabled) { r.enabled = false; rendHiddenByMe[i] = true; }
            }
            else if (rendHiddenByMe[i]) { r.enabled = true; rendHiddenByMe[i] = false; }

            if (newState == State.Visible)
            {
                r.SetPropertyBlock(null); // sin bloque: vuelve al valor del material (entero) y al batching
            }
            else
            {
                r.GetPropertyBlock(block);
                block.SetVector(OriginID, new Vector4(o.x, o.y, o.z, ShaderW));
                block.SetFloat(RadiusID, newState == State.Hidden ? 0f : radius);
                r.SetPropertyBlock(block);
            }
        }

        if (controlColliders)
        {
            bool on = appear ? progress >= collidersOnAt
                             : (!collidersOffInstantly && progress >= collidersOnAt);
            if (newState == State.Visible) on = true;
            if (newState == State.Hidden) on = false;
            for (int i = 0; i < cols.Length; i++)
                if (cols[i] != null && colWasEnabled[i]) cols[i].enabled = on;
        }

        State old = state;
        state = newState;
        if (old != State.Visible && newState == State.Visible) onAppeared?.Invoke();
        if (old != State.Hidden && newState == State.Hidden) onDisappeared?.Invoke();
    }

    Vector3 GetOrigin()
    {
        Bounds b = GetBounds();
        switch (origin)
        {
            case OriginMode.Center: return b.center;
            case OriginMode.Top: return new Vector3(b.center.x, b.max.y, b.center.z);
            case OriginMode.Point: return originPoint != null ? originPoint.position : b.center;
            case OriginMode.Player:
                PlayerMovement p = FindAnyObjectByType<PlayerMovement>();
                return p != null ? p.transform.position : b.center;
            default: return new Vector3(b.center.x, b.min.y, b.center.z);
        }
    }

    float Scale => viewmodel ? Mathf.Max(viewmodelCellScale, 0.001f) : Mathf.Max(cellScale, 0.001f);
    // Origin.w para el shader: > 0 = cámara (viewmodel) · < 0 = mundo con celdas escaladas · 0 = normal
    float ShaderW => viewmodel ? Scale : (Mathf.Approximately(cellScale, 1f) ? 0f : -Scale);
    float Extra => MaterializeStyle.Extra * Scale;

    // Distancia del origen al punto más cercano y al más lejano del objeto
    public void GetRange(Vector3 o, out float dMin, out float dMax)
    {
        Bounds b = GetBounds();
        dMin = Vector3.Distance(o, b.ClosestPoint(o));
        dMax = 0f;
        for (int c = 0; c < 8; c++)
        {
            Vector3 corner = b.center + Vector3.Scale(b.extents,
                new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
            dMax = Mathf.Max(dMax, Vector3.Distance(o, corner));
        }
    }

    // Caja de todo lo que se dibuja (también si los renderers están apagados)
    public Bounds GetBounds()
    {
        Init();
        bool any = false;
        Bounds total = new Bounds(transform.position, Vector3.zero);
        foreach (Renderer r in rends)
        {
            if (r == null) continue;
            Bounds rb;
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 m = r.transform.localToWorldMatrix;
                rb = new Bounds(m.MultiplyPoint3x4(mb.center), Vector3.zero);
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents,
                        new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                    rb.Encapsulate(m.MultiplyPoint3x4(corner));
                }
            }
            else rb = r.bounds;
            if (!any) { total = rb; any = true; } else total.Encapsulate(rb);
        }
        return total;
    }

    void OnDrawGizmosSelected()
    {
        if (origin == OriginMode.Point && originPoint != null)
        {
            Gizmos.color = new Color(0.2f, 1f, 1f, 0.8f);
            Gizmos.DrawLine(originPoint.position, transform.position);
            Gizmos.DrawWireSphere(originPoint.position, 0.2f);
        }
    }
}
