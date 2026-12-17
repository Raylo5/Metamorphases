using UnityEngine;
using TMPro;

// (17/12 · v3) · Créditos que suben solos, estilo película. Se reinician cada vez que se abre el panel.
// v3: mide el TEXTO que se ve de verdad (TextMeshPro textBounds), no el recuadro del objeto:
//     así da igual el tamaño del recuadro, el ancla, el pivote o si hay Content Size Fitter.
// Montaje: CreditsPanel → hijo "Viewport" (Rect Mask 2D, la zona visible)
//          → dentro "CreditsText" (TextMeshPro con los créditos) → este script.
// En nodos:  OnEnable ─► medir el texto ─► su línea de arriba = borde de abajo de la zona
//            ─► [cada frame] subir Speed × dt ─► ¿su línea de abajo ha pasado el borde de arriba?
//            ─► Loop ? volver a empezar : quedarse quieto
[RequireComponent(typeof(TMP_Text))]
public class CreditsScroll : MonoBehaviour
{
    [Tooltip("Píxeles por segundo (con el Canvas a 1920×1080)")]
    public float speed = 60f;
    [Tooltip("Al terminar, vuelve a empezar")]
    public bool loop = true;
    [Tooltip("Mantener pulsado (clic, flecha abajo o S) para ir más rápido")]
    public float fastMultiplier = 4f;
    [Tooltip("Segundos de espera antes de empezar a subir")]
    public float startDelay = 0.5f;
    [Tooltip("Espacio extra (px) antes de volver a empezar")]
    public float loopGap = 80f;

    RectTransform rt, viewport;
    TMP_Text text;
    float wait, textTop, textBottom;   // bordes del texto visible, en el espacio del propio texto
    bool pendingReset;

    void Awake()
    {
        rt = (RectTransform)transform;
        viewport = rt.parent as RectTransform;
        text = GetComponent<TMP_Text>();
    }

    void OnEnable()
    {
        if (rt == null) Awake();
        pendingReset = true;   // la primera vez el texto puede no estar generado aún
    }

    void Measure()
    {
        text.ForceMeshUpdate();
        Bounds b = text.textBounds;          // caja de las letras, relativa al pivote del texto
        if (b.size.y <= 0.01f) { textTop = rt.rect.yMax; textBottom = rt.rect.yMin; return; }
        textTop = b.max.y;
        textBottom = b.min.y;
    }

    public void ResetPosition()
    {
        if (rt == null) Awake();
        Measure();
        float viewBottom = viewport != null ? viewport.rect.yMin : -540f;
        Vector3 p = rt.localPosition;
        p.y = viewBottom - textTop;          // la primera línea justo debajo de la zona visible
        rt.localPosition = p;
        wait = startDelay;
        pendingReset = false;
    }

    void LateUpdate()
    {
        if (pendingReset) { ResetPosition(); return; }

        float dt = Time.unscaledDeltaTime;
        if (wait > 0f) { wait -= dt; return; }

        Vector3 p = rt.localPosition;
        p.y += speed * (IsHeld() ? fastMultiplier : 1f) * dt;
        rt.localPosition = p;

        float viewTop = viewport != null ? viewport.rect.yMax : 540f;
        if (rt.localPosition.y + textBottom > viewTop + loopGap)   // la última línea ya ha salido por arriba
        {
            if (loop) ResetPosition();
            else enabled = false;
        }
    }

    static bool IsHeld()
    {
        // (Enter / Espacio / botón A no: esos pulsan el botón Volver)
        var kb = UnityEngine.InputSystem.Keyboard.current;
        var ms = UnityEngine.InputSystem.Mouse.current;
        var gp = UnityEngine.InputSystem.Gamepad.current;
        return (kb != null && (kb.downArrowKey.isPressed || kb.sKey.isPressed))
            || (ms != null && ms.leftButton.isPressed)
            || (gp != null && gp.leftStick.down.isPressed);
    }
}
