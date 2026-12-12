using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// Una OLA de render que cruza varios objetos a la vez: todos los Materializer hijos comparten
// el mismo origen y el mismo radio, así los más cercanos aparecen antes y los lejanos después.
// Ejemplo: al coger la muñequera, las plataformas de la sala se generan una tras otra
// desde la muñequera hacia el fondo de la sala.
//
// Uso: un Empty padre con este script; dentro, cada pieza con su Materializer.
//      Play() desde un evento (ModeUnlockTrigger → On Triggered, ColorElement → On Broken...).
public class MaterializeGroup : MonoBehaviour
{
    public enum StartState { Visible, Hidden }

    [Tooltip("Estado de TODOS los hijos al empezar (manda sobre el de cada Materializer)")]
    public StartState startState = StartState.Hidden;
    [Tooltip("Centro de la ola. Vacío = este objeto")]
    public Transform originPoint;
    [Tooltip("Velocidad de la ola (m/s)")]
    public float speed = 10f;
    [Tooltip("Espera antes de empezar (s)")]
    public float delay = 0f;

    [Header("Eventos")]
    public UnityEvent onStarted;
    public UnityEvent onFinished;

    Materializer[] items;
    Coroutine routine;

    void Start()
    {
        items = GetComponentsInChildren<Materializer>(true);
        foreach (Materializer m in items)
            if (startState == StartState.Hidden) m.HideInstant(); else m.AppearInstant();
    }

    public void Play() => Run(true);          // aparecer
    public void PlayReverse() => Run(false);  // desaparecer

    void Run(bool appear)
    {
        if (items == null) items = GetComponentsInChildren<Materializer>(true);
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Wave(appear));
    }

    IEnumerator Wave(bool appear)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        Vector3 o = originPoint != null ? originPoint.position : transform.position;

        float max = 0f;
        foreach (Materializer m in items)
        {
            m.GetRange(o, out _, out float dMax);
            max = Mathf.Max(max, dMax + MaterializeStyle.Extra);
            m.NotifyGroupStart(appear);
        }
        onStarted?.Invoke();

        float seconds = max / Mathf.Max(speed, 0.01f);
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = t / seconds;
            float r = appear ? k * max : (1f - k) * max;
            foreach (Materializer m in items) m.ApplyShared(o, r, appear);
            yield return null;
        }
        foreach (Materializer m in items)
            if (appear) m.AppearInstant(); else m.HideInstant();
        routine = null;
        onFinished?.Invoke();
    }

    void OnDrawGizmosSelected()
    {
        Vector3 o = originPoint != null ? originPoint.position : transform.position;
        Gizmos.color = new Color(0.2f, 1f, 1f, 0.8f);
        Gizmos.DrawWireSphere(o, 0.3f);
    }
}
