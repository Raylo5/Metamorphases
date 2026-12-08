using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// T032 · Zona de caída: si el jugador entra, vuelve al último Checkpoint.
// Uso: un cubo MUY grande debajo del parkour (p. ej. 500 × 2 × 500 a Y = −40),
//      con el Collider en "Is Trigger" y sin Mesh Renderer.
// Consejo: ponlo más abajo que donde la niebla del vacío ya lo oculta todo
//          (Depth Fog End), para que se vea caer y "perderse" antes de reaparecer.
[RequireComponent(typeof(Collider))]
public class KillZone : MonoBehaviour
{
    [Tooltip("Pequeña espera antes de reaparecer (para un glitch o un fundido)")]
    public float respawnDelay = 0.15f;
    [Header("Eventos (sonido de glitch / desrenderizar, SDD)")]
    public UnityEvent onPlayerFell;

    bool busy;

    void Reset() => GetComponent<Collider>().isTrigger = true;

    void OnTriggerEnter(Collider other)
    {
        if (busy) return;
        PlayerMovement player = other.GetComponentInParent<PlayerMovement>();
        if (player == null) return;
        StartCoroutine(RespawnRoutine(player));
    }

    IEnumerator RespawnRoutine(PlayerMovement player)
    {
        busy = true;
        onPlayerFell?.Invoke();
        if (respawnDelay > 0f) yield return new WaitForSeconds(respawnDelay);
        Checkpoint.Respawn(player);
        busy = false;
    }
}
