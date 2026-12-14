using UnityEngine;
using UnityEngine.UI;

// HUD · Anillo de vida (14/12). Por ahora solo se muestra (la lógica de vida llegará con PlayerHealth).
//  - Aparece (fundido) cuando consigues la PRIMERA ARMA / color, no con la muñequera.
//  - SetHealth01(0..1) rellena el anillo desde arriba; al perder vida se vacía en sentido antihorario.
// Uso: en el objeto HealthBar (padre de Background y Fill). Fill = Image con la textura T_UI_Health_Fill.
public class HealthBarUI : MonoBehaviour
{
    public enum ShowFrom { FirstWeapon, Wristband, Always }

    [Tooltip("Image del relleno (se configura sola como anillo)")]
    public Image fill;
    [Tooltip("CanvasGroup para el fundido. Vacío = lo crea")]
    public CanvasGroup group;
    [Tooltip("Desde cuándo se ve")]
    public ShowFrom showFrom = ShowFrom.FirstWeapon;
    [Tooltip("Rapidez del fundido de entrada (alfa por segundo)")]
    public float fadeSpeed = 2f;

    [Header("Colores")]
    public Color healthyColor = new Color(0.24f, 0.82f, 0.35f, 1f);
    [Tooltip("Color con poca vida (se mezcla por debajo de Low Threshold)")]
    public Color lowColor = new Color(0.9f, 0.25f, 0.2f, 1f);
    [Range(0f, 1f)] public float lowThreshold = 0.3f;

    float health01 = 1f;

    void Start()
    {
        if (group == null) group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        foreach (Graphic g in GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
        group.alpha = ShouldShow() ? 1f : 0f;

        if (fill != null)
        {
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Radial360;
            fill.fillOrigin = (int)Image.Origin360.Top;
            fill.fillClockwise = true;
        }
        Refresh();
    }

    /// Para PlayerHealth (más adelante): 0 = muerto · 1 = vida llena
    public void SetHealth01(float value)
    {
        health01 = Mathf.Clamp01(value);
        Refresh();
    }

    void Refresh()
    {
        if (fill == null) return;
        fill.fillAmount = health01;
        float k = lowThreshold > 0f ? Mathf.Clamp01(health01 / lowThreshold) : 1f;
        fill.color = Color.Lerp(lowColor, healthyColor, k);
    }

    bool ShouldShow()
    {
        ModeManager mm = ModeManager.Instance;
        switch (showFrom)
        {
            case ShowFrom.Always: return true;
            case ShowFrom.Wristband: return mm != null && mm.HasWristband;
            default: return mm != null && mm.UnlockedCount > 0;   // primera arma / color
        }
    }

    void Update()
    {
        if (group == null) return;
        // unscaled: que no se congele con la cámara lenta de la rueda
        group.alpha = Mathf.MoveTowards(group.alpha, ShouldShow() ? 1f : 0f, fadeSpeed * Time.unscaledDeltaTime);
    }
}
