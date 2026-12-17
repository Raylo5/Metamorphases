using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// T026 (15/12) · Interruptor rojo. Se activa UNA vez con el disparo cargado y manda energía por sus cables.
// El golpe lo detecta el ColorElement del mismo objeto (Red · solo Charged · Event Only).
// Este script solo se encarga de lo que pasa DESPUÉS: cambiar de aspecto y encender los cables.
// Cada cable lleva un pulso de luz hasta su objetivo y, al llegar, lanza su propio evento
// (apagar un láser, mover una plataforma...). Así el jugador VE qué ha hecho el interruptor.
//
// Montaje:
//   Switch_Rojo          ← modelo + Collider + ColorElement + PowerSwitch (al añadirlo configura el ColorElement)
//    └─ Boton            ← (opcional) la parte que se hunde: "Press Part"
//   Cable_1              ← PowerCable (de este interruptor al láser)
//
// En nodos:  ColorElement.onBroken ─► Activate ─► DoOnce ─► materiales ON + hundir botón ─► onActivated
//                                                        └► Delay ─► cada cable: SendPulse ─► (al llegar) su evento
[RequireComponent(typeof(ColorElement))]
public class PowerSwitch : MonoBehaviour
{
    [Header("Aspecto")]
    [Tooltip("Mallas que cambian de material al encenderse (el núcleo, una luz...)")]
    public Renderer[] indicators;
    public Material offMaterial;
    public Material onMaterial;
    [Tooltip("(Opcional) parte que se hunde al activarse")]
    public Transform pressPart;
    [Tooltip("Cuánto se mueve la parte que se hunde (en sus ejes locales)")]
    public Vector3 pressOffset = new Vector3(0f, 0f, -0.12f);
    public float pressTime = 0.12f;

    [Header("Conexiones")]
    [Tooltip("Cables que salen de este interruptor. Cada uno avisa a su objetivo cuando llega el pulso")]
    public PowerCable[] cables;
    [Tooltip("Espera antes de mandar el pulso (deja oír el 'clic' del interruptor)")]
    public float delay = 0.15f;

    [Header("Eventos")]
    [Tooltip("Al momento: sonido del interruptor, partículas... (lo que no lleva cable va aquí)")]
    public UnityEvent onActivated;

    public bool IsOn { get; private set; }

    ColorElement element;

    // Al añadir el componente: deja el ColorElement listo para ser un interruptor rojo
    void Reset()
    {
        ColorElement ce = GetComponent<ColorElement>();
        if (ce == null) return;
        ce.requiredMode = ColorMode.Red;
        ce.allowedTypes = AttackTypeMask.Charged;
        ce.onBreak = ColorElement.BreakBehaviour.EventOnly;
        ce.health = 1f;
        ce.orbPass = ColorElement.OrbPass.Block;   // el orbe explota en el interruptor (se ve que le ha dado)
    }

    void Awake()
    {
        element = GetComponent<ColorElement>();
        element.onBroken.AddListener(Activate);
        SetMaterial(offMaterial);
    }

    void OnDestroy()
    {
        if (element != null) element.onBroken.RemoveListener(Activate);
    }

    /// También se puede llamar desde otro evento (para probar sin disparar)
    public void Activate()
    {
        if (IsOn) return;
        IsOn = true;
        SetMaterial(onMaterial);
        if (pressPart != null) StartCoroutine(Press());
        onActivated?.Invoke();
        StartCoroutine(SendPulses());
    }

    IEnumerator SendPulses()
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        foreach (PowerCable c in cables) if (c != null) c.SendPulse();
    }

    IEnumerator Press()
    {
        Vector3 from = pressPart.localPosition;
        Vector3 to = from + pressOffset;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(pressTime, 0.01f);
            pressPart.localPosition = Vector3.Lerp(from, to, t);
            yield return null;
        }
    }

    void SetMaterial(Material m)
    {
        if (m == null || indicators == null) return;
        foreach (Renderer r in indicators) if (r != null) r.sharedMaterial = m;
    }
}
