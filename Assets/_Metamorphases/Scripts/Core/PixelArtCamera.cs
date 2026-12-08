using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// T033 · Pixelado de la pantalla (la parte "Megabonk" del estilo).
// Baja la resolución a la que se dibuja el juego y la amplía con escalado "Nearest"
// (sin suavizar), así cada píxel del render se ve como un bloque nítido.
//  - Siempre usa un tamaño de píxel ENTERO (2, 3, 4...): si no, unos píxeles saldrían
//    más anchos que otros. Con 1080p y "Target Height" 360 -> píxeles de 3x3 (640x360).
//  - El contorno y el tramado (SH_PixelArtPost) se calculan ya a esa resolución baja,
//    por eso las líneas salen de 1 píxel grande, como en Obra Dinn.
//  - La UI (Canvas en Screen Space - Overlay) NO se pixela.
//  - Solo actúa en Play. Al salir de Play (o desactivarlo) deja el URP Asset como estaba.
// Va en la Main Camera (prefab FirstPerson).
[RequireComponent(typeof(Camera))]
[DisallowMultipleComponent]
public class PixelArtCamera : MonoBehaviour
{
    [Tooltip("Líneas verticales que quieres ver aprox. 360 = muy pixelado (Obra Dinn), 540 = más fino. " +
             "Se redondea a un tamaño de píxel entero según la pantalla.")]
    [Range(180, 1080)] public int targetHeight = 360;

    [Tooltip("Apágalo para comparar con y sin pixelado (en Play)")]
    public bool pixelate = true;

    [Header("Solo lectura (para ver qué está pasando)")]
    [SerializeField] int pixelSize = 1;
    [SerializeField] Vector2Int renderResolution;

    UniversalRenderPipelineAsset urp;
    float savedScale;
    UpscalingFilterSelection savedFilter;
    bool saved;

    int lastScreenH = -1, lastTarget = -1;
    bool lastPixelate;

    void OnEnable()
    {
        urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp == null)
        {
            Debug.LogWarning("PixelArtCamera: no encuentro el URP Asset activo (Project Settings > Quality).");
            enabled = false;
            return;
        }
        savedScale = urp.renderScale;
        savedFilter = urp.upscalingFilter;
        saved = true;

        // El escalado "Nearest" solo funciona si la cámara tiene el posprocesado activado
        // (si no, URP amplía con suavizado y se ve borroso).
        var camData = GetComponent<Camera>().GetUniversalAdditionalCameraData();
        if (camData != null && !camData.renderPostProcessing)
        {
            camData.renderPostProcessing = true;
            Debug.Log("PixelArtCamera: he activado 'Post Processing' en la cámara (lo necesita el pixelado).");
        }

        Apply();
    }

    void Update()
    {
        // Solo recalcula si cambia algo (tamaño de ventana o valores del Inspector)
        if (Screen.height != lastScreenH || targetHeight != lastTarget || pixelate != lastPixelate)
            Apply();
    }

    void Apply()
    {
        lastScreenH = Screen.height;
        lastTarget = targetHeight;
        lastPixelate = pixelate;

        pixelSize = pixelate ? Mathf.Max(1, Mathf.RoundToInt((float)Screen.height / Mathf.Max(targetHeight, 1))) : 1;

        // +0.0001 para que 1080 x (1/3) dé 360 y no 359 por redondeo
        urp.renderScale = pixelSize > 1 ? (1f / pixelSize) + 0.0001f : savedScale;
        urp.upscalingFilter = pixelSize > 1 ? UpscalingFilterSelection.Point : savedFilter;

        renderResolution = new Vector2Int(Screen.width / pixelSize, Screen.height / pixelSize);
    }

    void OnDisable()
    {
        // Deja el URP Asset como estaba (si no, el cambio se guardaría en el proyecto)
        if (saved && urp != null)
        {
            urp.renderScale = savedScale;
            urp.upscalingFilter = savedFilter;
        }
        saved = false;
    }
}
