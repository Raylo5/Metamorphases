using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// La muñequera del BRAZO (viewmodel) solo enseña los trozos de color que ya tienes.
// Al conseguir la muñequera está vacía (solo la rueda); cada color desbloqueado enciende su trozo
// con un pequeño "pop". Funciona en todos los modelos a la vez (brazos sin arma, espada, cañón, guantes).
//
// Busca por nombre los objetos "Seg_Blue", "Seg_Red", "Seg_Yellow" dentro de los modelos del viewmodel.
// La rueda del HUD (SM_HUD_Wheel, la de ColorWheel3D) NO la toca: esa ya tiene su propia lógica.
//
// Uso: en el objeto Player (o en la Main Camera). Nada obligatorio que rellenar.
// WeaponPickup le pregunta dónde está el trozo para que el fragmento vuele hasta él.
public class WristbandSegments : MonoBehaviour
{
    public static WristbandSegments Instance { get; private set; }

    [Tooltip("Dónde buscar los modelos de los brazos. Vacío = la Main Camera (y todos sus hijos)")]
    public Transform searchRoot;
    [Tooltip("Duración del 'pop' al encender un trozo")]
    public float popTime = 0.35f;
    [Tooltip("Cuánto se agranda en el pop")]
    public float popScale = 1.6f;

    class Seg { public ColorMode mode; public Renderer r; public Transform t; public Vector3 baseScale; }
    readonly List<Seg> segs = new List<Seg>();

    void Awake() => Instance = this;

    void Start()
    {
        if (searchRoot == null && Camera.main != null) searchRoot = Camera.main.transform;
        if (searchRoot == null) { Debug.LogWarning("WristbandSegments: no hay dónde buscar (Search Root)."); return; }

        ColorWheel3D hud = FindAnyObjectByType<ColorWheel3D>();
        Transform hudWheel = hud != null ? hud.wheel : null;

        foreach (Renderer r in searchRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (hudWheel != null && r.transform.IsChildOf(hudWheel)) continue;   // la rueda del HUD no
            string n = r.name.ToLower();
            if (!n.Contains("seg_") || n.StartsWith("hud_")) continue;
            ColorMode m = n.Contains("blue") ? ColorMode.Blue : n.Contains("red") ? ColorMode.Red
                        : n.Contains("yellow") ? ColorMode.Yellow : ColorMode.None;
            if (m == ColorMode.None) continue;
            segs.Add(new Seg { mode = m, r = r, t = r.transform, baseScale = r.transform.localScale });
        }
        if (segs.Count == 0) Debug.LogWarning("WristbandSegments: no encuentro ningún Seg_Blue/Seg_Red/Seg_Yellow en los brazos.");

        ModeManager mm = ModeManager.Instance;
        if (mm != null) mm.onModeUnlocked.AddListener(OnUnlocked);
        Refresh();
    }

    void OnDestroy()
    {
        if (ModeManager.Instance != null) ModeManager.Instance.onModeUnlocked.RemoveListener(OnUnlocked);
        if (Instance == this) Instance = null;
    }

    void OnUnlocked(ColorMode mode)
    {
        Refresh();
        StartCoroutine(Pop(mode));
    }

    // Enciende solo los trozos desbloqueados
    public void Refresh()
    {
        ModeManager mm = ModeManager.Instance;
        foreach (Seg s in segs)
            if (s.r != null) s.r.enabled = mm != null && mm.IsUnlocked(s.mode);
    }

    IEnumerator Pop(ColorMode mode)
    {
        for (float t = 0f; t < popTime; t += Time.deltaTime)
        {
            float k = t / popTime;
            float s = k < 0.4f ? Mathf.Lerp(0f, popScale, k / 0.4f) : Mathf.Lerp(popScale, 1f, (k - 0.4f) / 0.6f);
            foreach (Seg g in segs) if (g.mode == mode && g.t != null) g.t.localScale = g.baseScale * s;
            yield return null;
        }
        foreach (Seg g in segs) if (g.mode == mode && g.t != null) g.t.localScale = g.baseScale;
    }

    /// Punto del mundo donde está ahora el trozo de ese color en el brazo que se ve (aunque esté apagado).
    public bool TryGetTarget(ColorMode mode, out Vector3 position, out float size)
    {
        foreach (Seg s in segs)
        {
            if (s.mode != mode || s.t == null || !s.t.gameObject.activeInHierarchy) continue;
            MeshFilter mf = s.t.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                Bounds b = mf.sharedMesh.bounds;
                position = s.t.TransformPoint(b.center);
                size = s.t.TransformVector(b.size).magnitude;
            }
            else { position = s.t.position; size = 0.03f; }
            return true;
        }
        position = Vector3.zero; size = 0f;
        return false;
    }
}
