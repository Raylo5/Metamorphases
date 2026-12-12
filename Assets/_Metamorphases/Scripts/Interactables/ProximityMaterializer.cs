using UnityEngine;

// Hace aparecer un objeto con Materializer cuando el jugador está a cierta DISTANCIA de él
// (sin triggers). Va en el mismo objeto que el Materializer.
//
// Dos modos:
//  - Distance: al acercarte a menos de "Appear Distance" se renderiza entero (Appear);
//              si te alejas más de "Hide Distance", se desrenderiza (opcional).
//  - Bubble:   como el suelo del inicio: solo existe la parte del objeto que queda dentro de una
//              esfera de radio "Bubble Radius" alrededor del jugador. Se va dibujando mientras te acercas.
//
// La distancia se mide al punto más cercano del objeto (no a su centro): con objetos largos funciona igual.
// En Blueprints sería: Event Tick → Distance (jugador, objeto) → Branch (< distancia) → DoOnce → Appear.
[RequireComponent(typeof(Materializer))]
public class ProximityMaterializer : MonoBehaviour
{
    public enum Mode { Distance, Bubble }

    public Mode mode = Mode.Distance;

    [Header("Distance")]
    [Tooltip("A menos de estos metros, aparece")]
    public float appearDistance = 6f;
    [Tooltip("Se desrenderiza al alejarte más de 'Hide Distance'")]
    public bool hideWhenFar = false;
    [Tooltip("Más grande que Appear Distance (si no, parpadearía en el límite)")]
    public float hideDistance = 9f;

    [Header("Bubble")]
    [Tooltip("Radio de la esfera alrededor del jugador dentro de la que existe el objeto")]
    public float bubbleRadius = 8f;
    [Tooltip("Cuando ya se ha visto entero, se queda (no vuelve a desaparecer al alejarte)")]
    public bool keepOnceComplete = false;

    [Header("Debug")]
    public bool drawGizmo = true;

    Materializer mat;
    Transform player;
    bool shown, locked;

    void Awake() => mat = GetComponent<Materializer>();

    void Start()
    {
        PlayerMovement p = FindAnyObjectByType<PlayerMovement>();
        if (p != null) player = p.transform;
        else Debug.LogWarning("ProximityMaterializer: no encuentro al jugador (PlayerMovement).");
    }

    void Update()
    {
        if (player == null || locked) return;
        Vector3 pos = player.position + Vector3.up * 1f;   // a la altura del pecho, no de los pies

        if (mode == Mode.Distance)
        {
            float d = Vector3.Distance(pos, mat.GetBounds().ClosestPoint(pos));
            if (!shown && d < appearDistance) { shown = true; mat.Appear(); }
            else if (shown && hideWhenFar && d > Mathf.Max(hideDistance, appearDistance + 0.5f)) { shown = false; mat.Disappear(); }
        }
        else
        {
            mat.ApplyShared(pos, bubbleRadius, true);
            if (keepOnceComplete && mat.IsVisible) locked = true;
        }
    }

    void OnDrawGizmosSelected()
    {
        if (!drawGizmo) return;
        Gizmos.color = new Color(0.2f, 1f, 1f, 0.5f);
        // (No uses Materializer.GetBounds aquí: en el editor ocultaría el objeto)
        Bounds b = new Bounds(transform.position, Vector3.zero);
        bool any = false;
        foreach (Renderer rd in GetComponentsInChildren<Renderer>(true))
        {
            if (!any) { b = rd.bounds; any = true; } else b.Encapsulate(rd.bounds);
        }
        float r = mode == Mode.Distance ? appearDistance : bubbleRadius;
        Gizmos.DrawWireCube(b.center, b.size + Vector3.one * r * 2f);
    }
}
