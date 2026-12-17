using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// T026 (15/12) · Cable visible entre un interruptor y lo que controla.
// Apagado se ve gris oscuro. Al recibir el pulso, una luz recorre el cable desde el interruptor
// y lo va dejando encendido. Cuando la luz LLEGA al final, lanza "On Pulse Arrived"
// (apagar el láser, cambiar la ruta de una plataforma, renderizar un puente...).
//
// Montaje:
//   Cable_1            ← Empty + este script (el LineRenderer se añade solo)
//    ├─ P0             ← Empties que marcan el recorrido, EN ORDEN: del interruptor...
//    ├─ P1               (por el suelo o la pared, con esquinas)
//    └─ P2             ← ...al objetivo
// Material: uno URP/Unlit (p. ej. M_Cable). Los colores los pone el script.
//
// En nodos:  SendPulse ─► [Timeline: distancia 0 → largo del cable (Pulse Speed m/s)]
//               cada frame: tramo encendido = 0..d · pulso = d−largo..d · apagado = d..final
//            ─► al final: todo encendido ─► On Pulse Arrived
public class PowerCable : MonoBehaviour
{
    [Header("Recorrido")]
    [Tooltip("Puntos del cable, en orden (del interruptor al objetivo). Vacío = usa los hijos de este objeto")]
    public List<Transform> points = new List<Transform>();
    [Tooltip("Material URP/Unlit (vacío = crea uno)")]
    public Material material;
    [Tooltip("Grosor. Con el pixelado, por debajo de 0,05 puede parpadear")]
    public float width = 0.07f;

    [Header("Colores")]
    public Color offColor = new Color(0.22f, 0.22f, 0.22f);
    public Color onColor = new Color(0.85f, 0.12f, 0.1f);
    public Color pulseColor = new Color(1f, 0.75f, 0.7f);

    [Header("Pulso")]
    [Tooltip("Velocidad del pulso (m/s)")]
    public float pulseSpeed = 10f;
    [Tooltip("Largo de la parte brillante (m)")]
    public float pulseLength = 1.2f;
    [Tooltip("El pulso es un poco más grueso que el cable")]
    public float pulseWidthMultiplier = 1.8f;
    [Tooltip("Empieza ya encendido (sin pulso)")]
    public bool startOn = false;

    [Header("Eventos")]
    public UnityEvent onPulseStart;      // zumbido que viaja (sonido 3D en el cable)
    public UnityEvent onPulseArrived;    // AQUÍ va lo que hace el interruptor

    public bool IsOn { get; private set; }

    LineRenderer offLine, litLine, pulseLine;
    readonly List<Vector3> local = new List<Vector3>();   // puntos en el espacio de este objeto
    float[] cum;                                           // distancia acumulada en cada punto
    float total, dist;
    bool running;

    void Awake()
    {
        if (points.Count == 0)
            foreach (Transform c in transform) points.Add(c);

        // En local: si el edificio se recoloca (TutorialRoot), el cable va con él
        foreach (Transform p in points) if (p != null) local.Add(transform.InverseTransformPoint(p.position));
        if (local.Count < 2) { enabled = false; return; }

        cum = new float[local.Count];
        for (int i = 1; i < local.Count; i++) cum[i] = cum[i - 1] + Vector3.Distance(local[i - 1], local[i]);
        total = cum[cum.Length - 1];

        if (material == null) material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        offLine = MakeLine("Cable_Off", offColor, width);
        litLine = MakeLine("Cable_On", onColor, width);
        pulseLine = MakeLine("Cable_Pulse", pulseColor, width * pulseWidthMultiplier);

        if (startOn) { IsOn = true; dist = total; }
        Refresh();
    }

    LineRenderer MakeLine(string name, Color color, float w)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.sharedMaterial = material;
        lr.widthMultiplier = w;
        lr.numCornerVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        var mpb = new MaterialPropertyBlock();
        mpb.SetColor("_BaseColor", color);
        mpb.SetColor("_Color", color);
        lr.SetPropertyBlock(mpb);
        return lr;
    }

    public void SendPulse()
    {
        if (IsOn || running) return;
        running = true;
        dist = 0f;
        onPulseStart?.Invoke();
    }

    /// Encendido al momento, sin pulso (y lanza el evento)
    public void TurnOnInstant()
    {
        if (IsOn) return;
        running = false; IsOn = true; dist = total;
        Refresh();
        onPulseArrived?.Invoke();
    }

    void Update()
    {
        if (!running) return;
        dist += pulseSpeed * Time.deltaTime;
        if (dist >= total)
        {
            dist = total; running = false; IsOn = true;
            Refresh();
            onPulseArrived?.Invoke();
            return;
        }
        Refresh();
    }

    void Refresh()
    {
        float pulseStart = running ? Mathf.Max(0f, dist - pulseLength) : dist;
        SetSection(litLine, 0f, pulseStart);
        SetSection(pulseLine, pulseStart, running ? dist : pulseStart);
        SetSection(offLine, dist, total);
    }

    // Dibuja en 'lr' el trozo del cable entre las distancias a y b
    readonly List<Vector3> tmp = new List<Vector3>();
    void SetSection(LineRenderer lr, float a, float b)
    {
        if (b - a < 0.01f) { lr.enabled = false; return; }
        lr.enabled = true;
        tmp.Clear();
        tmp.Add(PointAt(a));
        for (int i = 1; i < local.Count - 1; i++) if (cum[i] > a && cum[i] < b) tmp.Add(local[i]);
        tmp.Add(PointAt(b));
        lr.positionCount = tmp.Count;
        for (int i = 0; i < tmp.Count; i++) lr.SetPosition(i, tmp[i]);
    }

    Vector3 PointAt(float d)
    {
        for (int i = 1; i < local.Count; i++)
        {
            if (d <= cum[i])
            {
                float seg = cum[i] - cum[i - 1];
                return Vector3.Lerp(local[i - 1], local[i], seg > 0f ? (d - cum[i - 1]) / seg : 0f);
            }
        }
        return local[local.Count - 1];
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.2f, 0.1f, 0.9f);
        Transform prev = null;
        if (points.Count > 0)
        {
            foreach (Transform p in points)
            {
                if (p == null) continue;
                if (prev != null) Gizmos.DrawLine(prev.position, p.position);
                Gizmos.DrawWireSphere(p.position, 0.06f);
                prev = p;
            }
        }
        else
        {
            foreach (Transform p in transform)
            {
                if (prev != null) Gizmos.DrawLine(prev.position, p.position);
                Gizmos.DrawWireSphere(p.position, 0.06f);
                prev = p;
            }
        }
    }
}
