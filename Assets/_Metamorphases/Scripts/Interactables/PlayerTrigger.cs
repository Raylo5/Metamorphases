using UnityEngine;
using UnityEngine.Events;

// Zona invisible genérica: cuando el jugador entra, lanza un evento.
// Sirve para casi todo sin programar: un mensaje del SISTEMA (SystemMessages → Say),
// entrar en el edificio (TutorialIntro → EnterBuilding), abrir el vacío
// (SimulationFog → FadeVoid), un sonido, encender objetos...
// Uso: un cubo con el Collider en "Is Trigger" (sin Mesh Renderer) + este script.
[RequireComponent(typeof(Collider))]
public class PlayerTrigger : MonoBehaviour
{
    public bool onlyOnce = true;
    public UnityEvent onPlayerEnter;
    public UnityEvent onPlayerExit;

    bool used;

    void Reset() => GetComponent<Collider>().isTrigger = true;

    void OnTriggerEnter(Collider other)
    {
        if (used && onlyOnce) return;
        if (other.GetComponentInParent<PlayerMovement>() == null) return;
        used = true;
        onPlayerEnter?.Invoke();
    }

    void OnTriggerExit(Collider other)
    {
        if (other.GetComponentInParent<PlayerMovement>() == null) return;
        onPlayerExit?.Invoke();
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.3f, 1f, 0.6f, 0.2f);
        Gizmos.matrix = transform.localToWorldMatrix;
        if (GetComponent<BoxCollider>() is BoxCollider b) Gizmos.DrawCube(b.center, b.size);
        else Gizmos.DrawCube(Vector3.zero, Vector3.one);
    }
}
