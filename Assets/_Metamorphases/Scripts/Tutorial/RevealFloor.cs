using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// El suelo infinito del inicio del tutorial: controla HASTA DÓNDE se ve (el radio)
// del material SH_RevealFloor alrededor del jugador.
//   Boot()     -> el suelo "arranca": el radio crece desde 0 (al empezar la partida)
//   Collapse() -> el suelo "se apaga": el radio baja a 0 y el objeto se desactiva
//                 (también su collider, para que no te pare al caer al vacío más adelante)
//
// Uso: en el plano grande del suelo (con su Collider y el material M_RevealFloor).
[RequireComponent(typeof(Renderer))]
public class RevealFloor : MonoBehaviour
{
    [Tooltip("Radio visible alrededor del jugador (m)")]
    public float radius = 14f;
    [Tooltip("Arranca solo al darle a Play")]
    public bool bootOnStart = true;
    [Tooltip("Segundos que tarda en arrancar")]
    public float bootTime = 2.5f;
    [Tooltip("Segundos de espera antes de arrancar (pantalla en blanco)")]
    public float bootDelay = 0.5f;

    [Header("Eventos (sonido de arranque, glitch...)")]
    public UnityEvent onBootStarted;
    public UnityEvent onCollapsed;

    static readonly int RadiusID = Shader.PropertyToID("_Radius");
    Renderer rend;
    MaterialPropertyBlock block;
    float current;
    Coroutine routine;

    public float CurrentRadius => current;

    void Awake()
    {
        rend = GetComponent<Renderer>();
        block = new MaterialPropertyBlock();
        SetRadius(bootOnStart ? 0f : radius);
    }

    void Start()
    {
        if (bootOnStart) Boot();
    }

    public void Boot() => Animate(radius, bootTime, bootDelay, false, onBootStarted);

    public void Collapse() => Collapse(1.5f);
    public void Collapse(float seconds) => Animate(0f, seconds, 0f, true, null);

    /// Cambia el radio poco a poco (p. ej. para ver menos o más en un momento concreto).
    public void SetRadiusSmooth(float newRadius) => Animate(newRadius, 1.5f, 0f, false, null);

    void Animate(float target, float seconds, float delay, bool disableAtEnd, UnityEvent onStart)
    {
        if (!gameObject.activeInHierarchy) gameObject.SetActive(true);
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(AnimateRoutine(target, seconds, delay, disableAtEnd, onStart));
    }

    IEnumerator AnimateRoutine(float target, float seconds, float delay, bool disableAtEnd, UnityEvent onStart)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        onStart?.Invoke();
        float from = current;
        for (float t = 0; t < seconds; t += Time.deltaTime)
        {
            SetRadius(Mathf.Lerp(from, target, Mathf.SmoothStep(0, 1, t / seconds)));
            yield return null;
        }
        SetRadius(target);
        if (disableAtEnd)
        {
            onCollapsed?.Invoke();
            gameObject.SetActive(false);
        }
    }

    void SetRadius(float r)
    {
        current = r;
        rend.GetPropertyBlock(block);
        block.SetFloat(RadiusID, r);
        rend.SetPropertyBlock(block);
    }
}
