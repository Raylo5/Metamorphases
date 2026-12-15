using UnityEngine;

// T022/T030 (15/12) · Proyectil del DummyThrower. Lo crea el dummy; no hace falta añadirlo a mano.
// Avanza recto y en cada frame mira con un SphereCast el tramo que recorre (como el orbe del cañón):
//   · Jugador bloqueando (y mirándolo) → REBOTA hacia donde mira el jugador (v5; con ayuda de puntería al dummy).
//   · Jugador sin bloquear → lo empuja (PlayerHurt) y desaparece.
//   · Rebotado: si golpea algo golpeable (el dummy, una diana, un muro azul...) le hace OnHit (Azul, Special) y desaparece.
//   · Pared → desaparece.
public class DummyProjectile : MonoBehaviour
{
    DummyThrower owner;
    Vector3 dir;
    float speed, radius, life;
    bool reflected, launched;
    const float MaxLife = 8f;

    public void Launch(DummyThrower owner, Vector3 direction, float speed, float radius)
    {
        this.owner = owner;
        dir = direction.normalized;
        this.speed = speed;
        this.radius = radius;
        foreach (Collider c in GetComponentsInChildren<Collider>()) Destroy(c);   // solo visual
        launched = true;
    }

    void Update()
    {
        if (!launched) return;
        life += Time.deltaTime;
        if (life > MaxLife || owner == null) { Destroy(gameObject); return; }

        float step = speed * Time.deltaTime;
        Vector3 from = transform.position;
        RaycastHit[] hits = Physics.SphereCastAll(from, radius, dir, step, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit h in hits)
        {
            bool isOwner = h.collider.transform.IsChildOf(owner.transform);
            if (isOwner && !reflected) continue;   // al salir no choca con su propio dummy

            PlayerMovement pm = h.collider.GetComponentInParent<PlayerMovement>();
            if (pm != null)
            {
                if (reflected) continue;
                if (owner.IsBlocking(dir))
                {
                    owner.NotifyBlocked();
                    reflected = true;
                    dir = owner.GetReflectDirection(transform.position);   // (v5) hacia donde miras
                    speed *= owner.reflectSpeedMultiplier;
                    life = 0f;
                    return;
                }
                owner.NotifyPlayerHit(pm, dir);
                Destroy(gameObject);
                return;
            }

            if (reflected)
            {
                IHittable target = h.collider.GetComponentInParent<IHittable>();
                Vector3 point = h.distance <= 0f ? from : h.point;
                target?.OnHit(new HitInfo(ColorMode.Blue, AttackType.Special, 1f, point, dir));
            }
            Destroy(gameObject);
            return;
        }

        transform.position = from + dir * step;
        if (dir.sqrMagnitude > 0f) transform.rotation = Quaternion.LookRotation(dir);
    }
}
