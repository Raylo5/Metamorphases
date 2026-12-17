using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// T016 · Zona invisible que desbloquea la muñequera o un color al entrar el jugador.
// Uso: un cubo con su Collider en "Is Trigger" + este script.
//  - Pasillo inicial: tipo Wristband.
//  - Entrada de cada sala: tipo Color + el color de la sala.
// v2 (17/12): si el objeto se ve (la muñequera flotando del pasillo):
//  - Al empezar esconde los trozos de color (Seg_Blue / Seg_Red / Seg_Yellow): la muñequera
//    se consigue VACÍA, igual que la del brazo.
//  - Al recogerla, encoge y desaparece (antes hacía falta un SetActive en On Triggered).
[RequireComponent(typeof(Collider))]
public class ModeUnlockTrigger : MonoBehaviour
{
    public enum UnlockType { Wristband, Color }

    public UnlockType type = UnlockType.Color;
    public ColorMode mode = ColorMode.Blue;
    [Tooltip("Cambia al color desbloqueado al momento (sin cooldown)")]
    public bool switchToMode = true;
    public bool onlyOnce = true;

    [Header("Objeto visible (muñequera)")]
    [Tooltip("Esconde los trozos de color (objetos 'Seg_...') del modelo: la muñequera se recoge vacía")]
    public bool hideColorSegments = true;
    [Tooltip("Al recogerlo, el modelo (este objeto y sus hijos) encoge y desaparece. Solo si 'Only Once'")]
    public bool hideOnPickup = true;
    [Tooltip("Segundos que tarda en encoger")]
    public float hideTime = 0.25f;
    [Tooltip("Otros objetos a esconder al recogerlo (opcional)")]
    public GameObject[] alsoHide;

    [Header("Eventos (mensaje del SISTEMA, sonido, paredes que aparecen...)")]
    public UnityEvent onTriggered;

    bool used;

    void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    void Start()
    {
        if (!hideColorSegments) return;
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            if (r.name.ToLower().Contains("seg_")) r.enabled = false;
    }

    void OnTriggerEnter(Collider other)
    {
        if (used && onlyOnce) return;
        if (other.GetComponentInParent<PlayerMovement>() == null) return; // solo el jugador

        ModeManager mm = ModeManager.Instance;
        if (mm == null) return;

        if (type == UnlockType.Wristband)
        {
            mm.GiveWristband();
        }
        else
        {
            mm.Unlock(mode);
            if (switchToMode) mm.ForceMode(mode);
        }

        used = true;
        onTriggered?.Invoke();

        if (alsoHide != null) foreach (GameObject g in alsoHide) if (g != null) g.SetActive(false);
        if (hideOnPickup && onlyOnce) StartCoroutine(ShrinkAndHide());
    }

    IEnumerator ShrinkAndHide()
    {
        Renderer[] rends = GetComponentsInChildren<Renderer>();
        if (rends.Length == 0) yield break;   // zona invisible: nada que esconder

        Vector3 start = transform.localScale;
        for (float t = 0f; t < hideTime; t += Time.deltaTime)
        {
            float k = t / Mathf.Max(hideTime, 0.01f);
            // Un pequeño "pop" hacia arriba y luego a cero
            float s = k < 0.3f ? Mathf.Lerp(1f, 1.2f, k / 0.3f) : Mathf.Lerp(1.2f, 0f, (k - 0.3f) / 0.7f);
            transform.localScale = start * s;
            yield return null;
        }
        foreach (Renderer r in rends) if (r != null) r.enabled = false;
        transform.localScale = start;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = type == UnlockType.Wristband ? new Color(1, 1, 1, 0.25f) :
            mode == ColorMode.Blue ? new Color(0.2f, 0.4f, 1f, 0.25f) :
            mode == ColorMode.Red ? new Color(1f, 0.2f, 0.2f, 0.25f) : new Color(1f, 0.85f, 0.2f, 0.25f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawCube(Vector3.zero, Vector3.one);
    }
}
