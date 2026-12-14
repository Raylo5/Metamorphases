using UnityEngine;
using UnityEngine.UI;

// T027 (10/12) · Barra de stamina de los guantes en el HUD.
// Rellena una Image (Image Type = Filled) con la stamina. Solo se ve en modo Amarillo y cuando no está llena
// (se desvanece al llenarse). Agotada: parpadea con el color de "agotado".
// (10/12 v2) Es solo informativa: apaga 'Raycast Target' de todas sus imágenes y no bloquea clics
// (antes tapaba los botones del menú de pausa). Se coloca la primera del Canvas para dibujarse detrás de los menús.
public class StaminaBarUI : MonoBehaviour
{
    [Tooltip("Los guantes. Vacío = los busca solo")]
    public GlovesWeapon gloves;
    [Tooltip("Image con Image Type = Filled (Horizontal o Radial)")]
    public Image fill;
    [Tooltip("CanvasGroup de la barra entera (para el fundido). Vacío = usa el de este objeto si lo hay")]
    public CanvasGroup group;

    public Color normalColor = new Color(1f, 0.85f, 0.2f, 1f);
    public Color exhaustedColor = new Color(0.55f, 0.45f, 0.1f, 1f);
    public float exhaustedBlinkSpeed = 6f;

    [Tooltip("Se oculta cuando la stamina está llena")]
    public bool hideWhenFull = true;
    [Tooltip("Rapidez del fundido (alfa por segundo)")]
    public float fadeSpeed = 4f;
    [Tooltip("La pone la primera del Canvas para que la pausa, la rueda y los fundidos se dibujen encima")]
    public bool drawBehindMenus = true;
    [Tooltip("(14/12) Anillo: el relleno sigue el círculo desde arriba y se vacía en sentido antihorario")]
    public bool radialFill = true;

    void Start()
    {
        if (gloves == null) gloves = FindAnyObjectByType<GlovesWeapon>(FindObjectsInactive.Include);
        if (group == null) group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
        foreach (Graphic g in GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
        if (drawBehindMenus) transform.SetAsFirstSibling();
        if (radialFill && fill != null)
        {
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Radial360;
            fill.fillOrigin = (int)Image.Origin360.Top;
            fill.fillClockwise = true;   // lleno desde arriba en sentido horario -> al gastarse retrocede (antihorario)
        }
    }

    void Update()
    {
        if (gloves == null || fill == null) return;

        fill.fillAmount = gloves.Stamina01;
        if (gloves.IsExhausted)
            fill.color = Mathf.Repeat(Time.unscaledTime * exhaustedBlinkSpeed, 1f) < 0.5f ? exhaustedColor : normalColor;
        else
            fill.color = normalColor;

        if (group != null)
        {
            bool show = gloves.IsEquipped && (!hideWhenFull || gloves.Stamina01 < 0.999f || gloves.IsSprinting);
            group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, fadeSpeed * Time.unscaledDeltaTime);
        }
    }
}
