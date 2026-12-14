using System.Collections.Generic;
using UnityEngine;

// Corriente infinita de plataformas (14/12): ascensor que sube siempre o "cascada" que baja siempre.
// Cada plataforma se RENDERIZA al nacer en el punto de inicio, viaja recta hasta el final
// y se DESRENDERIZA al llegar (desaparece por celdas justo cuando termina). Nacen una cada
// "Spacing" metros, así siempre hay la misma distancia entre ellas.
//
// Montaje:
//   Stream_Sube       ← Empty con este script, colocado donde NACEN las plataformas
//    └─ End           ← Empty donde MUEREN (más arriba para subir, más abajo para bajar; puede ir en diagonal)
//   Template          ← tu plataforma (modelo + Collider + Materializer con Start State = Hidden).
//                       Puede ser un prefab o un objeto de la escena (se apaga solo y se usa de molde).
// El jugador va encima igual que en una MovingPlatform (se la añade sola a cada copia).
public class PlatformStream : MonoBehaviour
{
    [Tooltip("La plataforma a copiar (prefab u objeto de la escena)")]
    public GameObject template;
    [Tooltip("Donde terminan (y se desrenderizan). Vacío = 'Fallback Offset' desde aquí")]
    public Transform end;
    public Vector3 fallbackOffset = new Vector3(0f, 8f, 0f);

    [Header("Ritmo")]
    [Tooltip("Velocidad (m/s)")]
    public float speed = 1.5f;
    [Tooltip("Distancia entre plataformas (m)")]
    public float spacing = 2.5f;
    [Tooltip("Al empezar, el recorrido ya está lleno de plataformas (si no, se van generando desde cero)")]
    public bool prewarm = true;
    [Tooltip("Funciona desde el principio. Desmarcado = espera a StartStream() (un interruptor, un trigger...)")]
    public bool startActive = true;

    class Item { public GameObject go; public MovingPlatform mp; public Materializer mat; public bool leaving; }
    readonly List<Item> items = new List<Item>();
    Vector3 pivotOffsetLocal;   // del pivote al centro de lo que se ve, SIN el giro del molde (se gira en cada copia)
    float timer;
    bool running;

    Vector3 StartPos => transform.position;
    Vector3 EndPos => end != null ? end.position : transform.TransformPoint(fallbackOffset);
    float Length => Vector3.Distance(StartPos, EndPos);

    void Awake()
    {
        // (14/12) El emisor NO debe tener física: si lleva un Rigidbody con gravedad, se cae
        // y las plataformas nacen donde no toca (y el End baja con él).
        Rigidbody ownRb = GetComponent<Rigidbody>();
        if (ownRb != null && !ownRb.isKinematic)
        {
            Debug.LogWarning($"PlatformStream ({name}): tiene un Rigidbody con física; lo pongo kinematic. Mejor quítalo del objeto.", this);
            ownRb.isKinematic = true;
            ownRb.useGravity = false;
        }
        if (template != null)
        {
            // Un objeto marcado como Static se "fusiona" con el resto de la escena (static batching):
            // sus copias se dibujan en sitios raros y no se pueden mover bien.
            foreach (Transform tr in template.GetComponentsInChildren<Transform>(true))
                if (tr.gameObject.isStatic)
                {
                    Debug.LogWarning($"PlatformStream ({name}): el molde '{tr.name}' está marcado como Static. " +
                                     "Desmarca 'Static' (arriba a la derecha del Inspector) o usa el prefab del Project como Template.", this);
                    break;
                }
            // Guardado sin giro: si el edificio se recoloca (TutorialRoot gira), se recalcula bien en cada copia
            pivotOffsetLocal = Quaternion.Inverse(template.transform.rotation) * CenterOffset(template);
            if (template.scene.IsValid())
            {
                // Si el Materializer del molde ya lo ha ocultado (depende del orden en que Unity
                // despierta los objetos), lo devolvemos a visible antes de usarlo de molde
                Materializer tm = template.GetComponent<Materializer>();
                if (tm != null) tm.AppearInstant();
                template.SetActive(false);   // molde de la escena
            }
        }
    }

    void OnEnable()
    {
        if (startActive) StartStream();
    }

    public void StartStream()
    {
        if (running || template == null || speed <= 0f || spacing <= 0f) return;
        running = true;
        timer = 0f;
        if (prewarm)
        {
            // Llena el recorrido: una plataforma cada 'spacing' metros, ya visibles
            for (float d = spacing; d < Length - 0.01f; d += spacing)
                Spawn(d / Length, instant: true);
        }
        Spawn(0f, instant: false);
    }

    public void StopStream() => running = false;   // las que hay terminan su recorrido

    void FixedUpdate()
    {
        if (template == null) return;
        float len = Mathf.Max(Length, 0.01f);

        if (running)
        {
            timer += Time.fixedDeltaTime;
            float interval = spacing / speed;
            while (timer >= interval) { timer -= interval; Spawn(0f, false); }
        }

        for (int i = items.Count - 1; i >= 0; i--)
        {
            Item it = items[i];
            if (it.go == null) { items.RemoveAt(i); continue; }

            // Empieza a desrenderizarse con tiempo para acabar justo al llegar
            float remaining = (1f - it.mp.SegmentProgress) * len;
            float dissolve = it.mat != null ? it.mat.duration * speed : 0f;
            if (!it.leaving && (remaining <= dissolve || it.mp.Finished))
            {
                it.leaving = true;
                if (it.mat != null) it.mat.Disappear();
            }
            if (it.mp.Finished && (it.mat == null || it.mat.IsHidden))
            {
                Destroy(it.go);
                items.RemoveAt(i);
            }
        }
    }

    void Spawn(float startT, bool instant)
    {
        // Giro de la copia: el del molde si está en la escena (ya gira con el edificio);
        // si es un prefab del Project, relativo al Stream (así también gira con el edificio)
        Quaternion rot = template.scene.IsValid() ? template.transform.rotation
                                                  : transform.rotation * template.transform.rotation;
        // El CENTRO del modelo (no su pivote) va por la línea del Stream_Up al End
        Vector3 off = rot * pivotOffsetLocal;
        Vector3 a = StartPos - off, b = EndPos - off;
        GameObject go = Instantiate(template, a, rot, transform.parent);
        go.SetActive(true);
        MovingPlatform mp = go.GetComponent<MovingPlatform>();
        if (mp == null) mp = go.AddComponent<MovingPlatform>();
        mp.SetupStraight(a, b, speed, startT);

        Materializer mat = go.GetComponent<Materializer>();
        if (mat != null)
        {
            if (instant) mat.AppearInstant();
            else { mat.HideInstant(); mat.Appear(); }
        }
        items.Add(new Item { go = go, mp = mp, mat = mat });
    }

    // Centro de todas las mallas del molde respecto a su pivote (en mundo, con su giro y escala)
    static Vector3 CenterOffset(GameObject root)
    {
        bool any = false;
        Bounds total = new Bounds();
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null || mf.sharedMesh.name.StartsWith("Combined Mesh")) continue;   // fusionada por static batching
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 m = mf.transform.localToWorldMatrix;
            for (int c = 0; c < 8; c++)
            {
                Vector3 corner = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents,
                    new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1)));
                if (!any) { total = new Bounds(corner, Vector3.zero); any = true; } else total.Encapsulate(corner);
            }
        }
        return any ? total.center - root.transform.position : Vector3.zero;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.3f, 1f, 0.6f, 0.9f);
        Gizmos.DrawLine(StartPos, EndPos);
        Gizmos.DrawWireSphere(StartPos, 0.25f);
        Gizmos.DrawWireCube(EndPos, Vector3.one * 0.4f);
        if (spacing > 0.05f)
            for (float d = spacing; d < Length; d += spacing)
                Gizmos.DrawWireSphere(Vector3.Lerp(StartPos, EndPos, d / Length), 0.1f);
    }
}
