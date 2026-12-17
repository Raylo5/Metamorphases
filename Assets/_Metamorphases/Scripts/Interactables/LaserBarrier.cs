using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// (15/12 v2) Contorno BLANCO en los rayos: "Rim Material" = un material con el shader Metamorphases/DangerRimLine.
// (15/12) · Barrera de láseres "código corrupto": rayos oscuros que tiemblan con glitch entre dos postes.
// No te deja pasar: si la tocas, te empuja hacia atrás (corta el dash) y avisa de que te ha dañado
// (PlayerHurt; la vida llegará con PlayerHealth). NO para los disparos: se puede disparar a través
// de ella (p. ej. al interruptor que la apaga).
// Deactivate() la apaga con un parpadeo de "desenchufado"; Activate() la vuelve a encender.
//
// Montaje:
//   Laser_1             ← Empty + este script
//    ├─ Emitter_A       ← poste o Empty en un lado (a ras de suelo)
//    └─ Emitter_B       ← el otro lado
// Los rayos salen apilados hacia arriba: el 1º a "First Beam Height", luego cada "Beam Spacing".
// No necesita Collider: la zona de daño la calcula sola (caja verde en la escena).
//
// En nodos:  [cada paso de física] OverlapBox (caja que envuelve los rayos) ─► ¿jugador? ─► ¿cooldown?
//               ─► lado del que viene ─► PlayerHurt.Hurt(empujón hacia ese lado) ─► On Player Hurt
//            [cada frame] por rayo: puntos con temblor aleatorio + grosor con ruido + destellos
public class LaserBarrier : MonoBehaviour
{
    [Header("Forma")]
    public Transform emitterA;
    public Transform emitterB;
    [Min(1)] public int beamCount = 3;
    [Tooltip("Altura del primer rayo sobre los emisores (m)")]
    public float firstBeamHeight = 0.35f;
    [Tooltip("Distancia vertical entre rayos (m)")]
    public float beamSpacing = 0.7f;
    [Tooltip("Grosor de la zona que hace daño (m)")]
    public float zoneThickness = 0.5f;
    [Tooltip("Margen arriba y abajo de los rayos para la zona de daño (m)")]
    public float zonePadding = 0.35f;

    [Header("Aspecto")]
    [Tooltip("Material URP/Unlit (vacío = crea uno)")]
    public Material material;
    public Color beamColor = new Color(0.08f, 0.08f, 0.09f);
    [Tooltip("Color de los destellos del glitch")]
    public Color flashColor = Color.white;
    [Tooltip("Grosor de cada rayo. Con el pixelado, mejor ≥ 0,06")]
    public float beamWidth = 0.08f;
    [Tooltip("Puntos por rayo (más = temblor más fino)")]
    [Range(2, 24)] public int segments = 10;
    [Tooltip("Cuánto se separan los puntos de la línea recta (m)")]
    public float jitter = 0.025f;
    [Tooltip("Cada cuánto cambia el temblor (s)")]
    public float glitchInterval = 0.05f;
    [Tooltip("Probabilidad por cambio de que un rayo dé un salto grande o un destello")]
    [Range(0f, 1f)] public float glitchChance = 0.08f;
    [Tooltip("(v2) Material con el shader Metamorphases/DangerRimLine: contorno blanco del rayo. Vacío = sin contorno")]
    public Material rimMaterial;
    public Color rimColor = Color.white;
    [Tooltip("Ancho del contorno respecto al rayo (2 = el doble de ancho: borde de medio rayo a cada lado)")]
    public float rimWidthMultiplier = 2f;
    [Tooltip("(Opcional) Luces de los emisores: cambian de material al apagarse")]
    public Renderer[] emitterLights;
    public Material lightOnMaterial;
    public Material lightOffMaterial;

    [Header("Daño")]
    public bool startOn = true;
    [Tooltip("Daño (para cuando haya vida)")]
    public float damage = 1f;
    public float pushForce = 7f;
    public float upForce = 3.5f;
    [Tooltip("Tiempo mínimo entre dos golpes")]
    public float hurtCooldown = 0.5f;

    [Header("Apagado")]
    [Tooltip("Duración del parpadeo al apagarse / encenderse (s)")]
    public float switchTime = 0.6f;

    [Header("Eventos")]
    public UnityEvent onPlayerHurt;      // golpe + sonido de "zap"
    public UnityEvent onDeactivated;     // "desenchufado" (al empezar a apagarse)
    public UnityEvent onActivated;

    public bool IsOn { get; private set; }

    readonly List<LineRenderer> beams = new List<LineRenderer>();
    readonly List<LineRenderer> rims = new List<LineRenderer>();
    readonly List<Vector3[]> offsets = new List<Vector3[]>();
    MaterialPropertyBlock mpbNormal, mpbFlash;
    float glitchTimer, lastHurt = -99f, widthScale = 1f;
    bool switching;
    readonly Collider[] overlap = new Collider[16];

    void Awake()
    {
        if (material == null) material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        mpbNormal = MakeBlock(beamColor);
        mpbFlash = MakeBlock(flashColor);
        for (int i = 0; i < beamCount; i++)
        {
            GameObject go = new GameObject("Beam_" + i);
            go.transform.SetParent(transform, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;   // se recalcula cada frame desde los emisores
            lr.sharedMaterial = material;
            lr.positionCount = segments;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.SetPropertyBlock(mpbNormal);
            beams.Add(lr);
            offsets.Add(new Vector3[segments]);

            if (rimMaterial != null)
            {
                GameObject rg = new GameObject("BeamRim_" + i);
                rg.transform.SetParent(transform, false);
                LineRenderer rl = rg.AddComponent<LineRenderer>();
                rl.useWorldSpace = true;
                rl.sharedMaterial = rimMaterial;
                rl.positionCount = segments;
                rl.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rl.receiveShadows = false;
                rl.SetPropertyBlock(MakeBlock(rimColor));
                rims.Add(rl);
            }
        }
        IsOn = startOn;
        SetVisible(IsOn);
        SetLights(IsOn);
    }

    static MaterialPropertyBlock MakeBlock(Color c)
    {
        var b = new MaterialPropertyBlock();
        b.SetColor("_BaseColor", c);
        b.SetColor("_Color", c);
        return b;
    }

    // ---------- Para eventos (cable, interruptor, trigger...) ----------
    public void Deactivate()
    {
        if (!IsOn && !switching) return;
        IsOn = false;   // deja de hacer daño al momento (más justo)
        onDeactivated?.Invoke();
        SetLights(false);
        StopAllCoroutines();
        StartCoroutine(SwitchRoutine(false));
    }

    public void Activate()
    {
        if (IsOn) return;
        onActivated?.Invoke();
        SetLights(true);
        StopAllCoroutines();
        StartCoroutine(SwitchRoutine(true));
    }

    public void Toggle() { if (IsOn) Deactivate(); else Activate(); }

    IEnumerator SwitchRoutine(bool on)
    {
        switching = true;
        SetVisible(true);
        float t = 0f;
        while (t < switchTime)
        {
            float k = Mathf.Clamp01(t / switchTime);
            float alive = on ? k : 1f - k;                    // 1 = encendido del todo
            widthScale = Mathf.Lerp(0.3f, 1f, alive);
            // Parpadeo: cada rayo se ve o no al azar, con más probabilidad cuanto más "vivo"
            foreach (LineRenderer lr in beams) lr.enabled = Random.value < Mathf.Lerp(0.15f, 0.9f, alive);
            yield return new WaitForSeconds(0.04f);
            t += 0.04f;
        }
        widthScale = 1f;
        switching = false;
        IsOn = on;
        SetVisible(on);
    }

    void SetVisible(bool on) { foreach (LineRenderer lr in beams) lr.enabled = on; }

    void SetLights(bool on)
    {
        Material m = on ? lightOnMaterial : lightOffMaterial;
        if (m == null || emitterLights == null) return;
        foreach (Renderer r in emitterLights) if (r != null) r.sharedMaterial = m;
    }

    // ---------- Geometría ----------
    bool GetFrame(out Vector3 a, out Vector3 b, out Vector3 up)
    {
        up = transform.up;
        a = emitterA != null ? emitterA.position : transform.position;
        b = emitterB != null ? emitterB.position : transform.position + transform.right * 3f;
        return (b - a).sqrMagnitude > 0.0001f;
    }

    void GetZone(out Vector3 center, out Vector3 halfExtents, out Quaternion rot)
    {
        GetFrame(out Vector3 a, out Vector3 b, out Vector3 up);
        float span = (beamCount - 1) * beamSpacing;
        center = (a + b) * 0.5f + up * (firstBeamHeight + span * 0.5f);
        Vector3 along = b - a;
        rot = Quaternion.LookRotation(along.normalized, up);
        halfExtents = new Vector3(zoneThickness * 0.5f, span * 0.5f + zonePadding, along.magnitude * 0.5f);
    }

    // ---------- Daño ----------
    void FixedUpdate()
    {
        if (!IsOn) return;
        if (Time.time - lastHurt < hurtCooldown) return;

        GetZone(out Vector3 center, out Vector3 half, out Quaternion rot);
        int n = Physics.OverlapBoxNonAlloc(center, half, overlap, rot, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            PlayerMovement player = overlap[i].GetComponentInParent<PlayerMovement>();
            if (player == null) continue;

            // Empujar hacia el lado del que viene (según hacia dónde se movía, o dónde está)
            Vector3 normal = rot * Vector3.right;
            float vDot = Vector3.Dot(player.HorizontalVelocity, normal);
            float side = Mathf.Abs(vDot) > 0.5f ? -Mathf.Sign(vDot)
                                                : Mathf.Sign(Vector3.Dot(player.transform.position - center, normal));
            if (side == 0f) side = 1f;

            lastHurt = Time.time;
            PlayerHurt.Hurt(player, damage, normal * side, pushForce, upForce);
            onPlayerHurt?.Invoke();
            break;
        }
    }

    // ---------- Aspecto (glitch) ----------
    void Update()
    {
        if (beams.Count == 0 || !GetFrame(out Vector3 a, out Vector3 b, out Vector3 up)) return;
        Vector3 side = Vector3.Cross(up, (b - a).normalized);

        glitchTimer -= Time.deltaTime;
        bool reroll = glitchTimer <= 0f;
        if (reroll) glitchTimer = glitchInterval;

        for (int i = 0; i < beams.Count; i++)
        {
            LineRenderer lr = beams[i];
            Vector3[] off = offsets[i];
            Vector3 h = up * (firstBeamHeight + i * beamSpacing);

            if (reroll)
            {
                bool big = Random.value < glitchChance;
                for (int s = 1; s < segments - 1; s++)
                {
                    float amount = jitter * (big && Random.value < 0.3f ? 5f : 1f);
                    off[s] = side * Random.Range(-amount, amount) + up * Random.Range(-amount, amount);
                }
                // Destello: el rayo se invierte a blanco un instante
                lr.SetPropertyBlock(Random.value < glitchChance * 0.5f ? mpbFlash : mpbNormal);
            }

            for (int s = 0; s < segments; s++)
            {
                float k = segments > 1 ? s / (float)(segments - 1) : 0f;
                lr.SetPosition(s, Vector3.Lerp(a, b, k) + h + off[s]);
            }
            float noise = Mathf.PerlinNoise(Time.time * 9f, i * 3.1f);
            lr.widthMultiplier = beamWidth * widthScale * Mathf.Lerp(0.7f, 1.3f, noise);

            // Contorno blanco: mismos puntos, más ancho, y se ve/oculta con el rayo
            if (i < rims.Count)
            {
                LineRenderer rl = rims[i];
                rl.enabled = lr.enabled;
                for (int s = 0; s < segments; s++) rl.SetPosition(s, lr.GetPosition(s));
                rl.widthMultiplier = lr.widthMultiplier * rimWidthMultiplier;
            }
        }
    }

    void OnDrawGizmos()
    {
        if (!GetFrame(out Vector3 a, out Vector3 b, out Vector3 up)) return;
        Gizmos.color = new Color(0.1f, 0.1f, 0.1f, 1f);
        for (int i = 0; i < beamCount; i++)
        {
            Vector3 h = up * (firstBeamHeight + i * beamSpacing);
            Gizmos.DrawLine(a + h, b + h);
        }
        GetZone(out Vector3 c, out Vector3 half, out Quaternion rot);
        Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.6f);
        Gizmos.matrix = Matrix4x4.TRS(c, rot, Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, half * 2f);
    }
}
