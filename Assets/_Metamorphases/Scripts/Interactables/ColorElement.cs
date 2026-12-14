using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// T018 · Elemento de color reutilizable: muro azul, bloque amarillo, interruptor rojo...
// Solo cede ante el ARMA de su color (y, opcionalmente, ante un tipo de ataque concreto).
// Con otra arma suena/tiembla como "no funciona" (onWrongHit).
// Al llegar a 0 de vida: se rompe (desaparece), se desactiva, o solo lanza el evento (interruptores).
// v2 (14/12):
//  - El disparo cargado (orbe rojo) ATRAVIESA los elementos de su mismo color (lo rojo no detiene al rojo):
//    los golpea y sigue. Los de otro color y las paredes lo paran. Se puede forzar con "Orb Pass".
//  - "Regenerate After": el elemento vuelve a aparecer X s después de romperse (dianas que se regeneran).
//    Si tiene Materializer, se desrenderiza al romperse y se vuelve a renderizar al regenerarse.
public class ColorElement : MonoBehaviour, IHittable
{
    public enum BreakBehaviour { Disappear, DisableCollider, EventOnly }
    public enum OrbPass { Auto, Pass, Block }

    [Header("Regla")]
    [Tooltip("Color del arma que lo puede romper/activar")]
    public ColorMode requiredMode = ColorMode.Blue;
    [Tooltip("Tipos de ataque que cuentan (se pueden marcar varios). Muro azul: Basic + Heavy · Interruptor rojo: solo Charged")]
    public AttackTypeMask allowedTypes = AttackTypeMask.All;

    [Header("Vida")]
    [Tooltip("Espada: cortes de 1 y 3er corte de 2 · Cañón: 1 por disparo · Guantes: 0,5 por puñetazo")]
    public float health = 3f;
    public BreakBehaviour onBreak = BreakBehaviour.Disappear;
    [Tooltip("Opcional: prefab que aparece al romperse (trozos, partículas...)")]
    public GameObject brokenPrefab;

    [Header("Disparo cargado (orbe)")]
    [Tooltip("Auto = lo atraviesa si es de su mismo color (rojo) · Pass = siempre · Block = nunca")]
    public OrbPass orbPass = OrbPass.Auto;

    [Header("Regenerarse")]
    [Tooltip("> 0: vuelve a aparecer estos segundos después de romperse (0 = no vuelve)")]
    public float regenerateAfter = 0f;
    public UnityEvent onRegenerated;

    [Header("Feedback provisional")]
    public float shakeAmount = 0.06f;
    public float shakeTime = 0.12f;

    [Header("Eventos")]
    public UnityEvent onCorrectHit;   // golpe que cuenta
    public UnityEvent onWrongHit;     // arma o ataque equivocado ("clonc")
    public UnityEvent onBroken;       // roto / activado (abrir puerta, mensaje del SISTEMA...)

    public bool IsBroken { get; private set; }

    /// ¿Un orbe cargado de este color sigue de largo después de golpearlo?
    public bool LetsOrbPass(ColorMode orbMode)
    {
        if (orbPass == OrbPass.Pass) return true;
        if (orbPass == OrbPass.Block) return false;
        return orbMode == requiredMode;
    }

    float currentHealth;
    Materializer mat;
    Vector3 restPos;
    Coroutine shakeRoutine;

    void Awake()
    {
        currentHealth = health;
        restPos = transform.localPosition;
        mat = GetComponent<Materializer>();
    }

    public void OnHit(HitInfo hit)
    {
        if (IsBroken) return;

        bool rightColor = hit.mode == requiredMode;
        bool rightType = (allowedTypes & hit.type.ToMask()) != 0;
        if (!rightColor || !rightType)
        {
            onWrongHit?.Invoke();
            Shake(shakeAmount * 0.4f);
            return;
        }

        currentHealth -= hit.damage;
        onCorrectHit?.Invoke();
        Shake(shakeAmount);
        // (14/12) Con decimales (0,6 - 0,2 - 0,2 - 0,2) el ordenador no llega a 0 exacto
        // (se queda en 0,00000003): con un pequeño margen, 3 disparos de 0,2 rompen 0,6
        if (currentHealth <= 0.001f) Break();
    }

    void Break()
    {
        IsBroken = true;
        transform.localPosition = restPos;
        if (brokenPrefab != null) Instantiate(brokenPrefab, transform.position, transform.rotation);
        onBroken?.Invoke();

        // Con Materializer: se desrenderiza (y deja pasar al momento) en vez de desaparecer de golpe
        if (mat != null && onBreak != BreakBehaviour.EventOnly)
        {
            mat.Disappear();
            if (regenerateAfter > 0f) StartCoroutine(Regenerate());
            return;
        }

        switch (onBreak)
        {
            case BreakBehaviour.Disappear:
                if (regenerateAfter > 0f) { SetVisible(false); StartCoroutine(Regenerate()); }
                else gameObject.SetActive(false);
                break;
            case BreakBehaviour.DisableCollider:
                foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
                break;
            case BreakBehaviour.EventOnly:
                break;
        }
        if (regenerateAfter > 0f && onBreak != BreakBehaviour.Disappear) StartCoroutine(Regenerate());
    }

    IEnumerator Regenerate()
    {
        yield return new WaitForSeconds(regenerateAfter);
        ResetElement();
        if (mat != null) { mat.HideInstant(); mat.Appear(); }
        onRegenerated?.Invoke();
    }

    void SetVisible(bool on)
    {
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = on;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = on;
    }

    // Para reiniciar la sala (checkpoints, T032)
    public void ResetElement()
    {
        IsBroken = false;
        currentHealth = health;
        transform.localPosition = restPos;
        gameObject.SetActive(true);
        if (mat == null) SetVisible(true);
        else foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = true;
    }

    void Shake(float amount)
    {
        if (!isActiveAndEnabled) return;
        if (shakeRoutine != null) StopCoroutine(shakeRoutine);
        shakeRoutine = StartCoroutine(ShakeRoutine(amount));
    }

    IEnumerator ShakeRoutine(float amount)
    {
        float t = 0f;
        while (t < shakeTime)
        {
            t += Time.deltaTime;
            transform.localPosition = restPos + Random.insideUnitSphere * amount;
            yield return null;
        }
        transform.localPosition = restPos;
        shakeRoutine = null;
    }
}
