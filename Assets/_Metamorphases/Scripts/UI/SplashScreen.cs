using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// T051 · Splash screen. Va en la escena SC_Splash (la primera de la Scene List).
// Secuencia "la simulación arranca":
//   pantalla blanca → crédito pequeño → el título se "descodifica" (letras al azar que se fijan
//   de izquierda a derecha, con temblor de glitch) → aparecen los 3 colores uno a uno →
//   pausa → glitch de salida → carga el menú principal.
// Cualquier tecla, click o botón del mando lo salta.
// (17/12) + Logo: al terminar de descodificarse, el texto se convierte en el logo pixel con un destello de glitch
//          (parpadean texto/logo con saltos) y en la salida el logo se rompe a parpadeos.
// En nodos:  descodificar texto ─► [destello] alternar texto↔logo con temblor ─► logo fijo ─► colores
//            ─► pausa ─► salida: logo parpadea cada vez más + temblor ─► menú
public class SplashScreen : MonoBehaviour
{
    [Header("Escena siguiente")]
    [Tooltip("Nombre EXACTO del menú principal (tiene que estar en la Scene List)")]
    public string nextScene = "SC_MainMenu";

    [Header("Elementos (TextMesh Pro / Image)")]
    public TMP_Text title;
    [Tooltip("Texto pequeño (autor, curso). Opcional")]
    public TMP_Text subtitle;
    [Tooltip("(Opcional) Imagen del logo (Metamorphases_Logo_Negro). Si está, sustituye al texto al descodificarse")]
    public Image logo;
    [Tooltip("Los 3 cuadrados de color en orden: azul, rojo, amarillo. Opcional")]
    public Graphic[] colorMarks;

    [Header("Tiempos (s)")]
    public float startDelay = 0.5f;
    public float subtitleFade = 0.5f;
    [Tooltip("Tiempo que tarda en descodificarse el título entero")]
    public float decodeTime = 1.2f;
    [Tooltip("Duración del destello texto → logo")]
    public float logoSwapTime = 0.3f;
    public float colorMarkInterval = 0.18f;
    public float holdTime = 1.3f;
    public float glitchOutTime = 0.35f;

    [Header("Glitch")]
    [Tooltip("Letras que salen mientras se descodifica")]
    public string glitchChars = "#%&@$?!<>/\\|=+*01";
    [Tooltip("Temblor del título (píxeles)")]
    public float shakePixels = 6f;
    [Tooltip("Probabilidad por frame de un salto de glitch una vez descodificado")]
    [Range(0f, 1f)] public float idleGlitchChance = 0.04f;

    [Header("Eventos (sonidos)")]
    public UnityEvent onBoot;            // al empezar
    public UnityEvent onTitleResolved;   // título completo
    public UnityEvent onColorMark;       // cada cuadrado de color
    public UnityEvent onExit;            // glitch de salida

    string finalTitle;
    Vector2 titleBasePos, logoBasePos;
    bool logoShown;
    bool skipping;

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (title != null)
        {
            finalTitle = title.text;
            titleBasePos = title.rectTransform.anchoredPosition;
            title.text = "";
        }
        if (logo != null)
        {
            logoBasePos = logo.rectTransform.anchoredPosition;
            logo.enabled = false;
        }
        SetAlpha(subtitle, 0f);
        if (colorMarks != null) foreach (Graphic g in colorMarks) if (g != null) g.enabled = false;

        StartCoroutine(Sequence());
    }

    void Update()
    {
        if (skipping) return;
        bool pressed =
            (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) ||
            (Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame)) ||
            (Gamepad.current != null && (Gamepad.current.buttonSouth.wasPressedThisFrame || Gamepad.current.startButton.wasPressedThisFrame));
        if (pressed) { skipping = true; StopAllCoroutines(); StartCoroutine(Exit()); }
    }

    IEnumerator Sequence()
    {
        onBoot?.Invoke();
        yield return Wait(startDelay);

        // Crédito pequeño
        for (float t = 0f; t < subtitleFade; t += Time.unscaledDeltaTime)
        {
            SetAlpha(subtitle, t / subtitleFade);
            yield return null;
        }
        SetAlpha(subtitle, 1f);

        // Título: se descodifica de izquierda a derecha
        if (title != null && !string.IsNullOrEmpty(finalTitle))
        {
            var sb = new StringBuilder();
            for (float t = 0f; t < decodeTime; t += Time.unscaledDeltaTime)
            {
                int fixedCount = Mathf.FloorToInt(finalTitle.Length * (t / decodeTime));
                sb.Clear();
                for (int i = 0; i < finalTitle.Length; i++)
                {
                    char c = finalTitle[i];
                    if (i < fixedCount || c == ' ') sb.Append(c);
                    else if (i < fixedCount + 4) sb.Append(glitchChars[Random.Range(0, glitchChars.Length)]);
                }
                title.text = sb.ToString();
                Shake(1f - t / decodeTime);
                yield return null;
            }
            title.text = finalTitle;
            Shake(0f);
            onTitleResolved?.Invoke();
        }

        // Destello: el texto se convierte en el logo
        if (logo != null)
        {
            float flip = 0f;
            bool showLogo = false;
            for (float t = 0f; t < logoSwapTime; t += Time.unscaledDeltaTime)
            {
                flip -= Time.unscaledDeltaTime;
                if (flip <= 0f)
                {
                    showLogo = !showLogo || Random.value < t / logoSwapTime;   // cada vez más logo
                    flip = Random.Range(0.025f, 0.06f);
                    SetLogo(showLogo);
                }
                Shake(1f - t / logoSwapTime);
                yield return null;
            }
            SetLogo(true);
            Shake(0f);
        }

        // Los 3 colores, uno a uno
        if (colorMarks != null)
            foreach (Graphic g in colorMarks)
            {
                if (g == null) continue;
                yield return Wait(colorMarkInterval);
                g.enabled = true;
                onColorMark?.Invoke();
            }

        // Pausa con algún glitch suelto
        for (float t = 0f; t < holdTime; t += Time.unscaledDeltaTime)
        {
            Shake(Random.value < idleGlitchChance ? 1f : 0f);
            yield return null;
        }

        yield return Exit();
    }

    IEnumerator Exit()
    {
        onExit?.Invoke();
        string baseText = finalTitle ?? "";
        for (float t = 0f; t < glitchOutTime; t += Time.unscaledDeltaTime)
        {
            float k = t / glitchOutTime;
            if (logoShown)
            {
                logo.enabled = Random.value > k * 0.8f;   // parpadea cada vez más
            }
            else if (title != null && baseText.Length > 0)
            {
                // Cada vez más letras se rompen
                char[] chars = baseText.ToCharArray();
                for (int i = 0; i < chars.Length; i++)
                    if (chars[i] != ' ' && Random.value < k) chars[i] = glitchChars[Random.Range(0, glitchChars.Length)];
                title.text = new string(chars);
            }
            Shake(1f);
            SetAlpha(subtitle, 1f - k);
            yield return null;
        }
        Shake(0f);
        if (logoShown) logo.enabled = false;
        SceneFlow.Load(nextScene);
    }

    void Shake(float amount)
    {
        Vector2 off = amount > 0f ? Random.insideUnitCircle * shakePixels * amount : Vector2.zero;
        off = new Vector2(Mathf.Round(off.x), Mathf.Round(off.y));   // saltos de píxel entero
        if (title != null) title.rectTransform.anchoredPosition = titleBasePos + off;
        if (logo != null) logo.rectTransform.anchoredPosition = logoBasePos + off;
    }

    void SetLogo(bool on)
    {
        logoShown = on;
        if (logo != null) logo.enabled = on;
        if (title != null) title.enabled = !on;
    }

    static void SetAlpha(TMP_Text t, float a)
    {
        if (t == null) return;
        Color c = t.color; c.a = a; t.color = c;
    }

    static IEnumerator Wait(float s)
    {
        for (float t = 0f; t < s; t += Time.unscaledDeltaTime) yield return null;
    }
}
