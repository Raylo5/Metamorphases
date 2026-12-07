using UnityEngine;
using UnityEngine.Events;

// T032 · Punto de reaparición. Al pasar por él, pasa a ser el checkpoint activo.
// Si el jugador cae a una KillZone, vuelve al último checkpoint por el que pasó
// (o a donde empezó la partida, si aún no ha pasado por ninguno).
// Uso: cubo con Collider "Is Trigger" + este script, encima de una plataforma segura.
//      El punto de aparición es este objeto (o "Spawn Point" si lo rellenas).
[RequireComponent(typeof(Collider))]
public class Checkpoint : MonoBehaviour
{
    [Tooltip("Dónde aparece el jugador. Vacío = el centro de este objeto")]
    public Transform spawnPoint;
    public UnityEvent onActivated;

    // Checkpoint activo (compartido por todos)
    static Vector3? activePosition;
    public static event System.Action OnRespawn;

    void Reset() => GetComponent<Collider>().isTrigger = true;

    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<PlayerMovement>() == null) return;
        Vector3 p = spawnPoint != null ? spawnPoint.position : transform.position;
        if (activePosition.HasValue && (activePosition.Value - p).sqrMagnitude < 0.01f) return;
        activePosition = p;
        onActivated?.Invoke();
    }

    /// Devuelve al jugador al checkpoint activo.
    public static void Respawn(PlayerMovement player)
    {
        if (player == null) return;
        if (!activePosition.HasValue) activePosition = player.StartPosition;
        player.Teleport(activePosition.Value);
        OnRespawn?.Invoke();
    }

    /// v2 · Olvida el checkpoint activo (lo llama SceneFlow al cambiar de escena:
    /// si vuelves al menú y empiezas otra vez, no reapareces en el de la partida anterior).
    public static void ClearActive() => activePosition = null;

    // Al empezar una partida nueva no debe quedar el checkpoint de la anterior
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { activePosition = null; OnRespawn = null; }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 1f, 1f, 0.6f);
        Vector3 p = spawnPoint != null ? spawnPoint.position : transform.position;
        Gizmos.DrawWireSphere(p, 0.4f);
        Gizmos.DrawLine(p, p + Vector3.up * 2f);
    }
}
