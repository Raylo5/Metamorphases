using UnityEngine;
using UnityEngine.Rendering;

// HUD que recibe el posprocesado (pixel art / Obra Dinn) sin vibrar (14/12).
// Un Canvas en "Screen Space - Camera" se recoloca con la cámara en un momento distinto al que
// Cinemachine la mueve, y al moverse o girar el HUD temblaba un poco.
// Este script convierte el Canvas en World Space, lo hace HIJO de la cámara (se mueve exactamente con
// ella) y le da el tamaño justo para ocupar la pantalla: las anclas y posiciones de dentro siguen
// funcionando como en un Canvas normal de 1920 × 1080 (Reference Height).
// Uso: en el Canvas HUD_PostFX. Quítale el Canvas Scaler (o déjalo: aquí no hace nada).
[RequireComponent(typeof(Canvas))]
[DisallowMultipleComponent]
public class CameraHUDCanvas : MonoBehaviour
{
    [Tooltip("La Main Camera. Vacío = Camera.main")]
    public Camera cam;
    [Tooltip("Distancia a la cámara (m). (14/12) Con la capa HUD + Render Objects pon 1: muy cerca (0,05) " +
             "los números son tan pequeños que el HUD tiembla lejos del origen del mundo")]
    public float distance = 1f;
    [Tooltip("Pone el Canvas y todo lo de dentro en la capa 'HUD' (si existe)")]
    public bool useHudLayer = true;
    [Tooltip("Alto de referencia del diseño (como el Canvas Scaler: 1080)")]
    public float referenceHeight = 1080f;

    Canvas canvas;
    RectTransform rt;

    void Awake()
    {
        canvas = GetComponent<Canvas>();
        rt = GetComponent<RectTransform>();
        if (cam == null) cam = Camera.main;
        if (cam == null) { Debug.LogWarning("CameraHUDCanvas: no hay cámara."); enabled = false; return; }

        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = cam;
        transform.SetParent(cam.transform, false);
        if (useHudLayer) SetLayerRecursive(transform, LayerMask.NameToLayer("HUD"));
        Fit();
    }

    void OnEnable() => RenderPipelineManager.beginCameraRendering += OnBeginCamera;
    void OnDisable() => RenderPipelineManager.beginCameraRendering -= OnBeginCamera;

    void OnBeginCamera(ScriptableRenderContext ctx, Camera c)
    {
        if (c == cam) Fit();
    }

    public static void SetLayerRecursive(Transform t, int layer)
    {
        if (layer < 0) return;
        t.gameObject.layer = layer;
        foreach (Transform c in t) SetLayerRecursive(c, layer);
    }

    void Fit()
    {
        if (cam == null || rt == null) return;
        float d = Mathf.Max(distance, cam.nearClipPlane + 0.001f);
        float worldH = 2f * d * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float aspect = cam.aspect;

        rt.localPosition = new Vector3(0f, 0f, d);
        rt.localRotation = Quaternion.identity;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(referenceHeight * aspect, referenceHeight);
        rt.localScale = Vector3.one * (worldH / referenceHeight);
    }
}
