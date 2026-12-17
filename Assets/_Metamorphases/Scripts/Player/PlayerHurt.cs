using UnityEngine;

// (15/12) · Punto único para "hacer daño al jugador".
// Todavía no hay sistema de vida: de momento EMPUJA al jugador (corta el dash) y AVISA con un evento.
// Cuando exista PlayerHealth, solo tendrá que escuchar PlayerHurt.OnHurt y restar 'damage'.
// Lo usan: LaserBarrier (láseres) y DummyProjectile (lo que lanza el dummy).
//
// En nodos:  [Hurt(jugador, daño, dirección)] ─► CancelDash ─► Launch(dirección × fuerza + arriba) ─► OnHurt(daño)
public static class PlayerHurt
{
    /// daño, punto desde el que viene el golpe (para un indicador o un sonido 3D)
    public static event System.Action<float, Vector3> OnHurt;

    /// Momento del último golpe (para invulnerabilidad corta o efectos de pantalla)
    public static float LastHurtTime { get; private set; } = -99f;

    public static void Hurt(PlayerMovement player, float damage, Vector3 pushDirection, float pushForce, float upForce)
    {
        if (player == null) return;

        Vector3 d = pushDirection;
        d.y = 0f;
        if (d.sqrMagnitude < 0.0001f) d = -player.transform.forward;
        d.Normalize();

        // Launch (y no AddImpulse) para que no se sume lo que el jugador estaba andando hacia el peligro
        player.CancelDash();
        player.Launch(d * pushForce + Vector3.up * upForce, refillExtraJumps: false);

        LastHurtTime = Time.time;
        OnHurt?.Invoke(damage, player.transform.position - d);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { OnHurt = null; LastHurtTime = -99f; }
}
