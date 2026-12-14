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
    [Tooltip("Distancia a la cámara (m). Delante de los brazos y por encima del Near Clip Plane")]
    public float distance = 0.05f;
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
        Fit();
    }

    void OnEnable() => RenderPipelineManager.beginCameraRendering += OnBeginCamera;
    void OnDisable() => RenderPipelineManager.beginCameraRendering -= OnBeginCamera;

    void OnBeginCamera(ScriptableRenderContext ctx, Camera c)
    {
        if (c == cam) Fit();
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
