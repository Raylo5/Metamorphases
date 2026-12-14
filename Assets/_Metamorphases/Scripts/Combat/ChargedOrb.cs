using System.Collections.Generic;
using UnityEngine;

// T025 (10/12 v2) · Orbe del disparo cargado del cañón.
// Lo crea CannonWeapon al soltar la carga. Avanza recto a velocidad fija (no cae) y en cada frame mira con un
// SphereCast lo que hay en el tramo que recorre:
//  - Dianas / enemigos (algo golpeable que NO es un elemento de color): los golpea (una vez) y sigue.
//  - Elementos de color ROJOS (dianas, interruptor...): los golpea y sigue (14/12).
//  - Pared o elemento de otro color: lo golpea si se puede y explota.
// Si recorre "Max Distance" sin chocar, desaparece.
public class ChargedOrb : MonoBehaviour
{
    ColorMode mode;
    float speed, radius, maxDistance, damage, traveled;
    LayerMask mask;
    Vector3 dir;
    GameObject impactPrefab;
    System.Action onHitSomething;
    System.Action<Vector3> onImpact;
    readonly HashSet<IHittable> done = new HashSet<IHittable>();
    bool launched;

    public void Launch(Vector3 direction, float speed, float radius, float maxDistance, float damage, ColorMode mode,
                       LayerMask mask, GameObject impactPrefab, System.Action onHitSomething, System.Action<Vector3> onImpact)
    {
        dir = direction.normalized;
        this.speed = speed; this.radius = radius; this.maxDistance = maxDistance; this.damage = damage;
        this.mode = mode; this.mask = mask; this.impactPrefab = impactPrefab;
        this.onHitSomething = onHitSomething; this.onImpact = onImpact;

        // El orbe es solo visual: fuera colliders (si el prefab trae alguno) para que no empuje nada
        foreach (Collider c in GetComponentsInChildren<Collider>()) Destroy(c);
        if (dir.sqrMagnitude > 0f) transform.rotation = Quaternion.LookRotation(dir);
        launched = true;
    }

    void Update()
    {
        if (!launched) return;
        float step = speed * Time.deltaTime;
        Vector3 from = transform.position;

        RaycastHit[] hits = Physics.SphereCastAll(from, radius, dir, step, mask, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit h in hits)
        {
            if (h.collider.GetComponentInParent<PlayerMovement>() != null) continue;
            // distance 0 = ya estaba tocándolo al empezar el tramo (Unity no da punto): usamos la posición del orbe
            Vector3 point = h.distance <= 0f ? from : h.point;

            IHittable target = h.collider.GetComponentInParent<IHittable>();
            if (target != null && done.Add(target))
            {
                target.OnHit(new HitInfo(mode, AttackType.Charged, damage, point, dir));
                onHitSomething?.Invoke();
            }
            // (14/12) Los elementos de color de su mismo color (rojo) no lo paran: los atraviesa
            bool stops = target == null || (target is ColorElement ce && !ce.LetsOrbPass(mode));
            if (stops) { Impact(point); return; }
        }

        transform.position = from + dir * step;
        traveled += step;
        if (traveled >= maxDistance) Destroy(gameObject);
    }

    void Impact(Vector3 point)
    {
        launched = false;
        if (impactPrefab != null) Instantiate(impactPrefab, point, Quaternion.LookRotation(-dir));
        onImpact?.Invoke(point);
        Destroy(gameObject);
    }
}
