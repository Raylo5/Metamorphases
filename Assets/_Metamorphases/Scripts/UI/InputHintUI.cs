using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

public enum HintKey { None, WASD, Space, Shift, R, LMB, RMB, Mouse }
public enum HintStyle
{
    Tap,               // pulsar (la tecla baja y sube)
    Hold,              // mantener: el anillo se llena en "Hold Time" s y da un destello (= soltar). Hold Time 0 = mantener sin más
    Mash,              // pulsar rápido varias veces (combo, ráfaga)
    DoubleTap,         // dos pulsaciones seguidas (doble salto): se encienden 2 puntos
    HoldAndMoveMouse   // mantener la tecla y mover el ratón (rueda R)
}

// T054 (15/12) · Icono de onboarding SIN TEXTO en el HUD: enseña qué tecla pulsar y cómo.
// Hay uno solo en la pantalla: las InputHintZone le piden que se muestre o se oculte.
// Construye sus imágenes solo al empezar; tú solo pones este componente y los sprites.
//
// Montaje: en el Canvas del HUD → Empty "InputHint" (anclado abajo en el centro, Pos Y ≈ 170) + InputHintUI.
//          En el menú ⋮ del componente → "Auto-asignar sprites" (busca los T_Hint_* del proyecto).
//
// En nodos:  Show(tecla, estilo, tiempo) ─► coloca las imágenes ─► fundido de entrada + "pop"
//            [cada frame, tiempo sin escalar] reloj del estilo ─► sprite arriba/abajo, anillo, puntos, ratón que se mueve
//            Hide(quién) ─► (solo si lo mostraba esa zona) ─► fundido de salida
public class InputHintUI : MonoBehaviour
{
    public static InputHintUI Instance { get; private set; }

    [Header("Sprites (menú ⋮ → Auto-asignar sprites)")]
    public Sprite rUp; public Sprite rDown;
    public Sprite shiftUp; public Sprite shiftDown;
    public Sprite spaceUp; public Sprite spaceDown;
    public Sprite wasdUp; public Sprite wasdDown;
    public Sprite wasdW; public Sprite wasdA; public Sprite wasdS; public Sprite wasdD;
    public Sprite mouse; public Sprite mouseLMB; public Sprite mouseRMB;
    public Sprite ringBack; public Sprite ringFill;
    public Sprite plus; public Sprite pip; public Sprite arrow;

    [Header("Aspecto")]
    [Tooltip("Cada píxel del sprite = X píxeles de pantalla (con el Canvas a 1920×1080)")]
    public float pixelScale = 4f;
    [Tooltip("Color de las teclas (blanco = tal cual)")]
    public Color tint = Color.white;
    [Tooltip("Color del anillo lleno y de los puntos encendidos")]
    public Color accent = Color.white;
    public Color pipOffColor = new Color(0.35f, 0.35f, 0.35f, 1f);
    [Tooltip("Rapidez del fundido (alfa por segundo)")]
    public float fadeSpeed = 6f;
    [Tooltip("Se dibuja detrás de los menús (como la barra de stamina)")]
    public bool drawBehindMenus = true;

    public bool IsShowing => owner != null;

    CanvasGroup group;
    RectTransform root;
    Image ringB, ringF, main, plusImg, second, pip1, pip2, arrowL, arrowR;
    HintKey key, secondKey;
    HintStyle style;
    float holdTime, t, pop;
    object owner;
    float secondBaseX;

    void Awake()
    {
        Instance = this;
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f; group.interactable = false; group.blocksRaycasts = false;
        if (drawBehindMenus) transform.SetAsFirstSibling();

        root = new GameObject("Root", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(transform, false);
        ringB = Make("RingBack"); ringF = Make("RingFill");
        main = Make("Key"); plusImg = Make("Plus"); second = Make("Second");
        pip1 = Make("Pip1"); pip2 = Make("Pip2"); arrowL = Make("ArrowL"); arrowR = Make("ArrowR");
        ringF.type = Image.Type.Filled;
        ringF.fillMethod = Image.FillMethod.Radial360;
        ringF.fillOrigin = (int)Image.Origin360.Top;
        ringF.fillClockwise = true;
        root.gameObject.SetActive(false);
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    Image Make(string n)
    {
        Image img = new GameObject(n, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.rectTransform.SetParent(root, false);
        img.raycastTarget = false;
        img.preserveAspect = true;
        return img;
    }

    // ---------- API para las zonas ----------
    public void Show(HintKey k, HintStyle s, float hold, HintKey second2, object who)
    {
        key = k; style = s; holdTime = hold; secondKey = second2; owner = who;
        t = 0f; pop = 1f;
        root.gameObject.SetActive(true);
        Layout();
    }

    public void Hide(object who)
    {
        if (who != null && who != owner) return;   // otra zona ya ha tomado el icono
        owner = null;
    }

    // ---------- Colocación ----------
    void SetSprite(Image img, Sprite s)
    {
        img.sprite = s;
        img.enabled = s != null;
        if (s != null) img.rectTransform.sizeDelta = s.rect.size * pixelScale;
    }

    void Layout()
    {
        float gap = 3f * pixelScale;
        SetSprite(main, Up(key));
        bool moveMouse = style == HintStyle.HoldAndMoveMouse;
        HintKey sk = moveMouse ? HintKey.Mouse : secondKey;
        bool hasSecond = sk != HintKey.None;
        SetSprite(plusImg, hasSecond ? plus : null);
        SetSprite(second, hasSecond ? Down(sk) : null);
        if (moveMouse) SetSprite(second, mouse);
        SetSprite(arrowL, moveMouse ? arrow : null);
        SetSprite(arrowR, moveMouse ? arrow : null);

        float wMain = main.rectTransform.sizeDelta.x;
        float wPlus = hasSecond ? plusImg.rectTransform.sizeDelta.x : 0f;
        float wSecond = hasSecond ? second.rectTransform.sizeDelta.x : 0f;
        float wArrows = moveMouse ? (arrowL.rectTransform.sizeDelta.x + gap) * 2f : 0f;
        float total = wMain + (hasSecond ? gap * 2f + wPlus + wSecond + wArrows : 0f);

        float x = -total * 0.5f;
        Place(main, x + wMain * 0.5f, 0f); x += wMain;
        if (hasSecond)
        {
            x += gap; Place(plusImg, x + wPlus * 0.5f, 0f); x += wPlus + gap;
            secondBaseX = x + wArrows * 0.5f + wSecond * 0.5f;
            Place(second, secondBaseX, 0f);
            if (moveMouse)
            {
                float aw = arrowL.rectTransform.sizeDelta.x;
                Place(arrowL, secondBaseX - wSecond * 0.5f - gap - aw * 0.5f, 0f);
                Place(arrowR, secondBaseX + wSecond * 0.5f + gap + aw * 0.5f, 0f);
                arrowR.rectTransform.localScale = new Vector3(-1f, 1f, 1f);   // la flecha mira a la derecha
            }
        }

        // Anillo alrededor de la tecla principal (solo para "mantener" con tiempo)
        bool ring = style == HintStyle.Hold && holdTime > 0f;
        SetSprite(ringB, ring ? ringBack : null);
        SetSprite(ringF, ring ? ringFill : null);
        if (ring)
        {
            Vector2 ks = main.rectTransform.sizeDelta;
            float d = Mathf.Max(ringBack.rect.width * pixelScale, Mathf.Max(ks.x, ks.y) + 14f * pixelScale);
            ringB.rectTransform.sizeDelta = ringF.rectTransform.sizeDelta = new Vector2(d, d);
            Place(ringB, main.rectTransform.anchoredPosition.x, 0f);
            Place(ringF, main.rectTransform.anchoredPosition.x, 0f);
        }

        // Puntos debajo (doble pulsación)
        bool pips = style == HintStyle.DoubleTap;
        SetSprite(pip1, pips ? pip : null);
        SetSprite(pip2, pips ? pip : null);
        if (pips)
        {
            float y = -(main.rectTransform.sizeDelta.y * 0.5f + 5f * pixelScale);
            float px = main.rectTransform.anchoredPosition.x;
            Place(pip1, px - 4f * pixelScale, y);
            Place(pip2, px + 4f * pixelScale, y);
        }

        foreach (Image img in new[] { main, plusImg, second, arrowL, arrowR }) img.color = tint;
        ringB.color = Color.white;
        ringF.color = accent;
    }

    static void Place(Image img, float x, float y) => img.rectTransform.anchoredPosition = new Vector2(x, y);

    Sprite Up(HintKey k)
    {
        switch (k)
        {
            case HintKey.R: return rUp;
            case HintKey.Shift: return shiftUp;
            case HintKey.Space: return spaceUp;
            case HintKey.WASD: return wasdUp;
            case HintKey.LMB: case HintKey.RMB: case HintKey.Mouse: return mouse;
            default: return null;
        }
    }

    Sprite Down(HintKey k)
    {
        switch (k)
        {
            case HintKey.R: return rDown;
            case HintKey.Shift: return shiftDown;
            case HintKey.Space: return spaceDown;
            case HintKey.WASD: return wasdDown;
            case HintKey.LMB: return mouseLMB;
            case HintKey.RMB: return mouseRMB;
            case HintKey.Mouse: return mouse;
            default: return null;
        }
    }

    // ---------- Animación ----------
    void Update()
    {
        float dt = Time.unscaledDeltaTime;   // sigue animando con la cámara lenta de la rueda
        group.alpha = Mathf.MoveTowards(group.alpha, owner != null ? 1f : 0f, fadeSpeed * dt);
        if (owner == null && group.alpha <= 0f) { root.gameObject.SetActive(false); return; }

        t += dt;
        pop = Mathf.MoveTowards(pop, 0f, dt * 5f);
        float scale = 1f + 0.15f * pop * pop;   // "pop" al aparecer

        switch (style)
        {
            case HintStyle.Tap:
                if (key == HintKey.WASD)
                {
                    // W, A, S, D por turnos
                    Sprite[] seq = { wasdW, wasdA, wasdS, wasdD };
                    float c = t % 1.6f;
                    int i = (int)(c / 0.4f);
                    main.sprite = c % 0.4f < 0.28f ? seq[i] : wasdUp;
                }
                else main.sprite = (t % 1f) < 0.18f ? Down(key) : Up(key);
                break;

            case HintStyle.Mash:
            {
                float c = t % 1.4f;
                main.sprite = c < 0.9f && (c % 0.15f) < 0.075f ? Down(key) : Up(key);
                break;
            }

            case HintStyle.DoubleTap:
            {
                float c = t % 1.4f;
                bool first = c < 0.12f, secondPress = c >= 0.24f && c < 0.36f;
                main.sprite = first || secondPress ? Down(key) : Up(key);
                pip1.color = c < 1f ? accent : pipOffColor;
                pip2.color = c >= 0.24f && c < 1f ? accent : pipOffColor;
                break;
            }

            case HintStyle.Hold:
                if (holdTime <= 0f)
                {
                    main.sprite = Down(key);
                    scale *= 1f + 0.04f * Mathf.Sin(t * 6f);   // late suave: "sigue apretando"
                    break;
                }
                else
                {
                    float c = t % (holdTime + 1f);
                    if (c < holdTime) { main.sprite = Down(key); ringF.fillAmount = c / holdTime; ringF.color = accent; }
                    else if (c < holdTime + 0.25f)
                    {
                        // ¡Listo! destello y suelta
                        main.sprite = Down(key); ringF.fillAmount = 1f;
                        ringF.color = Color.Lerp(accent, Color.white, 0.5f + 0.5f * Mathf.Sin(t * 60f));
                        scale *= 1.12f;
                    }
                    else { main.sprite = Up(key); ringF.fillAmount = 0f; }
                }
                break;

            case HintStyle.HoldAndMoveMouse:
            {
                main.sprite = Down(key);
                float off = Mathf.Sin(t * 3.5f) * 4f * pixelScale;
                Place(second, secondBaseX + off, 0f);
                break;
            }
        }
        root.localScale = Vector3.one * scale;
    }

#if UNITY_EDITOR
    [ContextMenu("Auto-asignar sprites")]
    void AutoAssign()
    {
        Undo.RecordObject(this, "Auto-asignar sprites");
        rUp = Find("T_Hint_R_Up"); rDown = Find("T_Hint_R_Down");
        shiftUp = Find("T_Hint_Shift_Up"); shiftDown = Find("T_Hint_Shift_Down");
        spaceUp = Find("T_Hint_Space_Up"); spaceDown = Find("T_Hint_Space_Down");
        wasdUp = Find("T_Hint_WASD_Up"); wasdDown = Find("T_Hint_WASD_Down");
        wasdW = Find("T_Hint_WASD_W"); wasdA = Find("T_Hint_WASD_A"); wasdS = Find("T_Hint_WASD_S"); wasdD = Find("T_Hint_WASD_D");
        mouse = Find("T_Hint_Mouse"); mouseLMB = Find("T_Hint_Mouse_LMB"); mouseRMB = Find("T_Hint_Mouse_RMB");
        ringBack = Find("T_Hint_Ring_Back"); ringFill = Find("T_Hint_Ring_Fill");
        plus = Find("T_Hint_Plus"); pip = Find("T_Hint_Pip"); arrow = Find("T_Hint_Arrow");
        EditorUtility.SetDirty(this);
    }

    static Sprite Find(string name)
    {
        foreach (string guid in AssetDatabase.FindAssets(name + " t:Sprite"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == name)
                return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        Debug.LogWarning("[InputHintUI] No encuentro el sprite " + name);
        return null;
    }
#endif
}
