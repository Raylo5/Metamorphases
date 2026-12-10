using UnityEngine;
using UnityEngine.UI;

// (11/12) · Mira central + anillo de carga de los ataques especiales.
// - Mira: siempre en el centro (con cualquier arma o sin arma), del color del arma equipada.
// - Anillo: aparece al empezar a cargar y se llena en el sentido de las agujas del reloj (desde arriba) con la carga.
//   Lleno = especial listo: parpadea y "late". Al soltar se desvanece.
// - Se oculta en la pausa y con la rueda de colores abierta.
// Si no se le asignan imágenes, las crea solas con sprites pixelados generados por código (para probar ya).
// No bloquea clics (como StaminaBarUI).
public class CrosshairUI : MonoBehaviour
{
    [Header("Imágenes (vacío = se crean solas)")]
    [Tooltip("La mira. Si pones tu PNG: Sprite (2D and UI), Point, sin compresión")]
    public Image crosshair;
    [Tooltip("Anillo de carga: Image Type = Filled · Radial 360 · Origin Top · Clockwise ✅")]
    public Image chargeRing;
    [Tooltip("Opcional: el mismo anillo, apagado, detrás del de carga (para ver el hueco que falta)")]
    public Image ringBackground;

    [Header("Tamaño de las generadas (px en pantalla)")]
    public float crosshairSize = 21f;
    public float ringSize = 72f;
    [Tooltip("Resolución del sprite generado (más bajo = píxeles más gordos)")]
    public int ringPixels = 24;
    [Tooltip("Grosor del anillo generado (en píxeles del sprite)")]
    public int ringThickness = 3;

    [Header("Colores")]
    [Tooltip("Sin arma (el mundo es blanco: mejor oscuro)")]
    public Color neutralColor = new Color(0.12f, 0.12f, 0.12f, 1f);
    public Color blueColor = new Color(0.2f, 0.45f, 1f, 1f);
    public Color redColor = new Color(1f, 0.2f, 0.15f, 1f);
    public Color yellowColor = new Color(1f, 0.8f, 0.1f, 1f);
    public Color readyBlinkColor = Color.white;
    [Range(0f, 1f)] public float backgroundAlpha = 0.25f;

    [Header("Animación")]
    public float fadeInSpeed = 10f;
    public float fadeOutSpeed = 5f;
    public float readyBlinkSpeed = 10f;
    [Tooltip("Cuánto crece el anillo al latir cuando está listo")]
    public float readyPulseScale = 1.15f;
    public float readyPulseSpeed = 8f;
    [Tooltip("La pone la primera del Canvas para que la pausa y la rueda se dibujen encima")]
    public bool drawBehindMenus = true;

    WeaponController weapons;
    ColorWheelUI wheel;
    CanvasGroup group, ringGroup;
    float ringAlpha;
    bool initialized;

    void Start()
    {
        weapons = FindAnyObjectByType<WeaponController>();
        wheel = FindAnyObjectByType<ColorWheelUI>();

        // Tiene que estar dentro de un Canvas (si no, no se ve nada y no hay RectTransform)
        if (GetComponentInParent<Canvas>() == null)
        {
            Debug.LogError("CrosshairUI: el objeto '" + name + "' tiene que estar DENTRO del Canvas (arrástralo como hijo del Canvas).", this);
            enabled = false;
            return;
        }
        RectTransform rt = transform as RectTransform;
        if (rt == null) rt = gameObject.AddComponent<RectTransform>();   // objeto vacío creado fuera de la UI
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;

        if (ringBackground == null && chargeRing == null)
            ringBackground = CreateImage("RingBackground", MakeRingSprite(), ringSize);
        if (chargeRing == null) chargeRing = CreateImage("ChargeRing", MakeRingSprite(), ringSize);
        if (crosshair == null) crosshair = CreateImage("Crosshair", MakeCrosshairSprite(), crosshairSize);

        chargeRing.type = Image.Type.Filled;
        chargeRing.fillMethod = Image.FillMethod.Radial360;
        chargeRing.fillOrigin = (int)Image.Origin360.Top;
        chargeRing.fillClockwise = true;
        chargeRing.fillAmount = 0f;

        // Grupo del anillo (para el fundido) y grupo general (para ocultarlo todo)
        ringGroup = chargeRing.GetComponent<CanvasGroup>();
        if (ringGroup == null) ringGroup = chargeRing.gameObject.AddComponent<CanvasGroup>();
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        foreach (CanvasGroup g in new[] { group, ringGroup }) { g.interactable = false; g.blocksRaycasts = false; }
        foreach (Graphic g in GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
        ringGroup.alpha = 0f;

        if (drawBehindMenus) transform.SetAsFirstSibling();
        initialized = true;
    }

    void Update()
    {
        if (!initialized) return;
        bool hidden = PauseMenu.IsPaused || (wheel != null && wheel.IsOpen);
        group.alpha = hidden ? 0f : 1f;

        WeaponBase w = weapons != null ? weapons.Current : null;
        Color c = w != null ? ColorFor(w.mode) : neutralColor;
        crosshair.color = c;

        bool charging = w != null && w.IsCharging;
        bool ready = w != null && w.IsChargeReady;

        // Relleno (al soltar se queda como estaba mientras se desvanece)
        if (charging) chargeRing.fillAmount = w.ChargeProgress;
        ringAlpha = Mathf.MoveTowards(ringAlpha, charging ? 1f : 0f,
                                      (charging ? fadeInSpeed : fadeOutSpeed) * Time.unscaledDeltaTime);
        ringGroup.alpha = ringAlpha;
        if (ringBackground != null)
        {
            Color b = c; b.a = backgroundAlpha * ringAlpha;
            ringBackground.color = b;
        }

        // Lleno: parpadeo + latido
        Color rc = c;
        float scale = 1f;
        if (ready)
        {
            if (Mathf.Repeat(Time.unscaledTime * readyBlinkSpeed, 1f) < 0.5f) rc = readyBlinkColor;
            scale = Mathf.Lerp(1f, readyPulseScale, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * readyPulseSpeed * Mathf.PI * 2f));
        }
        chargeRing.color = rc;
        chargeRing.rectTransform.localScale = Vector3.one * scale;
    }

    Color ColorFor(ColorMode mode)
    {
        switch (mode)
        {
            case ColorMode.Blue: return blueColor;
            case ColorMode.Red: return redColor;
            case ColorMode.Yellow: return yellowColor;
            default: return neutralColor;
        }
    }

    // ---------- Imágenes generadas (provisionales) ----------

    Image CreateImage(string name, Sprite sprite, float size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.localScale = Vector3.one;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(size, size);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    Sprite MakeRingSprite()
    {
        int n = Mathf.Max(8, ringPixels);
        var tex = NewTexture(n);
        float center = (n - 1) * 0.5f, outer = n * 0.5f, inner = outer - Mathf.Max(1, ringThickness);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) + 0.5f;
                tex.SetPixel(x, y, d <= outer && d > inner ? Color.white : Color.clear);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    Sprite MakeCrosshairSprite()
    {
        // 7x7: punto central + 4 rayitas con hueco
        const int n = 7;
        var tex = NewTexture(n);
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) tex.SetPixel(x, y, Color.clear);
        tex.SetPixel(3, 3, Color.white);
        foreach (int i in new[] { 0, 1, 5, 6 }) { tex.SetPixel(i, 3, Color.white); tex.SetPixel(3, i, Color.white); }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    static Texture2D NewTexture(int n)
    {
        return new Texture2D(n, n, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
    }
}
