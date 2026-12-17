using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using TMPro;

// T056 (16/12 · v2) · FINAL DEL TUTORIAL en 3 actos:
//   1. NORMAL: el SISTEMA dice las "Normal Lines" ("Bien. Estás listo." / "Deberás reunir...").
//   2. DISTORSIÓN: dice las "Distorted Lines" ("Pero... No estás listo." / "Tendremos que aplazar...")
//      mientras la pantalla se estropea como una película antigua: grano, líneas de barrido, viñeta,
//      parpadeos y cortes · el mundo pierde el color · el texto del SISTEMA se corrompe · la música baja de tono.
//   3. NEGRO: fundido a negro y la "Final Line" en letras blancas en el centro ("Nos vemos en unos meses...").
//      "{user}" en la frase = el nombre de usuario de Windows del PC.
//   → espera "Final Hold Time" y vuelve al Main Menu.
// Se activa al entrar el jugador en su Collider (Is Trigger), o con Play() desde un evento.
//
// En nodos:  Trigger ─► Say(normales) ─► esperar ─► Say(distorsionadas) + [Timeline 0→1: grano, color→0,
//            corrupción del texto, pitch música↓] ─► esperar ─► negro ─► texto blanco (máquina de escribir)
//            ─► Delay ─► SceneFlow.Load(Main Menu)
[RequireComponent(typeof(Collider))]
public class TutorialEnding : MonoBehaviour
{
    [Header("1 · Frases normales del SISTEMA")]
    [TextArea(1, 3)]
    public string[] normalLines =
    {
        "Bien. Estás listo.",
        "Deberás reunir las tres reliquias y llevarlas al pedestal del centro."
    };
    [Tooltip("(Opcional) Fuente de cada frase normal, en el mismo orden. Vacío = la del SISTEMA")]
    public TMP_FontAsset[] normalFonts;
    public float delayBeforeFirstLine = 0.5f;

    [Header("Texto del SISTEMA durante el final (v3)")]
    [Tooltip("Cambia el color del texto del SISTEMA desde que empieza el final")]
    public bool setSystemTextColor = true;
    public Color systemTextColor = Color.white;

    [Header("2 · Frases con distorsión")]
    [TextArea(1, 3)]
    public string[] distortedLines =
    {
        "Pero... No estás listo.",
        "Tendremos que aplazar este experimento."
    };
    [Tooltip("(Opcional) Fuente de cada frase distorsionada, en el mismo orden. Vacío = la del SISTEMA")]
    public TMP_FontAsset[] distortedFonts;
    [Tooltip("Segundos que tarda la distorsión en llegar al máximo (desde la 1ª frase distorsionada)")]
    public float distortionBuildTime = 7f;
    [Tooltip("Corrupción máxima del texto del SISTEMA (0-1)")]
    [Range(0f, 1f)] public float maxTextGlitch = 0.6f;
    [Tooltip("Tono final de la música (1 = normal · 0,5 = una octava más grave)")]
    public float musicEndPitch = 0.55f;
    [Tooltip("El mundo pierde el color durante la distorsión")]
    public bool drainColor = true;

    [Header("3 · Negro y frase final")]
    [Tooltip("Segundos del fundido a negro tras la última frase distorsionada")]
    public float blackFadeTime = 2f;
    [TextArea(1, 3)]
    [Tooltip("{user} = nombre de usuario de Windows del PC")]
    public string finalLine = "Nos vemos en unos meses, {user}...";
    [Tooltip("Si no se puede leer el nombre del PC, se usa esto")]
    public string userFallback = "";
    public float finalFontSize = 44f;
    [Tooltip("Letras por segundo (máquina de escribir)")]
    public float finalCharsPerSecond = 14f;
    [Tooltip("Segundos con la frase final en pantalla antes de volver al menú")]
    public float finalHoldTime = 3.5f;
    [Tooltip("Fuente de la frase final. Vacío = la del SISTEMA")]
    public TMP_FontAsset finalFont;

    [Header("Menú")]
    public string mainMenuScene = "SC_MainMenu";
    [Tooltip("El jugador deja de moverse al empezar la distorsión")]
    public bool freezePlayerOnDistortion = false;

    [Header("Eventos")]
    public UnityEvent onEndingStarted;
    public UnityEvent onDistortionStarted;
    public UnityEvent onBlack;

    // --- capas de la distorsión ---
    RawImage grain, scanlines, vignette;
    Image black;
    Image[] tears;
    TextMeshProUGUI finalText;
    float distortion;          // 0..1
    float blackAmount;         // 0..1
    bool started, effectsOn;
    float colorStart = 1f;
    float glitchStart;
    MusicLayers[] musics;
    readonly System.Collections.Generic.List<AudioSource> musicSources = new System.Collections.Generic.List<AudioSource>();
    readonly System.Collections.Generic.Queue<TMP_FontAsset> fontQueue = new System.Collections.Generic.Queue<TMP_FontAsset>();
    TMP_FontAsset systemDefaultFont;
    bool fontHooked;

    void Reset() => GetComponent<Collider>().isTrigger = true;

    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<PlayerMovement>() != null) Play();
    }

    public void Play()
    {
        if (started) return;
        started = true;
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        onEndingStarted?.Invoke();
        SystemMessages sys = SystemMessages.Instance;
        if (sys != null && sys.text != null)
        {
            if (setSystemTextColor) sys.text.color = systemTextColor;
            systemDefaultFont = sys.text.font;
            sys.onMessageStarted.AddListener(OnSystemMessageStarted);
            fontHooked = true;
        }
        if (delayBeforeFirstLine > 0f) yield return new WaitForSeconds(delayBeforeFirstLine);

        // ---------- 1 · Normal ----------
        yield return SayAll(sys, normalLines, normalFonts);

        // ---------- 2 · Distorsión ----------
        onDistortionStarted?.Invoke();
        if (freezePlayerOnDistortion) GameInput.SetPlayerControls(false);
        BuildOverlay();
        colorStart = Shader.GetGlobalFloat("_MM_ColorAmount");
        if (sys != null) glitchStart = sys.glitchChance;
        musics = FindObjectsByType<MusicLayers>(FindObjectsInactive.Exclude);
        foreach (MusicLayers m in musics) musicSources.AddRange(m.GetComponents<AudioSource>());
        effectsOn = true;

        Enqueue(sys, distortedLines, distortedFonts);
        yield return null;
        float t = 0f;
        while (sys != null && (sys.IsBusy || sys.Pending > 0) || t < 1.5f)
        {
            t += Time.unscaledDeltaTime;
            distortion = Mathf.Clamp01(t / Mathf.Max(distortionBuildTime, 0.01f));
            if (sys != null) sys.glitchChance = Mathf.Lerp(glitchStart, maxTextGlitch, distortion);
            yield return null;
        }

        // ---------- 3 · Negro ----------
        onBlack?.Invoke();
        GameInput.SetPlayerControls(false);
        foreach (MusicLayers m in musics) if (m != null) m.FadeOut(blackFadeTime);
        float b = 0f;
        while (b < blackFadeTime)
        {
            b += Time.unscaledDeltaTime;
            distortion = Mathf.Max(distortion, Mathf.Clamp01(b / blackFadeTime));
            blackAmount = Mathf.Clamp01(b / Mathf.Max(blackFadeTime, 0.01f));
            yield return null;
        }
        blackAmount = 1f;
        if (sys != null && sys.text != null) sys.text.enabled = false;
        yield return new WaitForSecondsRealtime(0.8f);

        // Frase final, máquina de escribir
        string line = finalLine.Replace("{user}", UserName());
        finalText.text = line;
        finalText.maxVisibleCharacters = 0;
        PlayBlip(sys);
        for (int i = 1; i <= line.Length; i++)
        {
            finalText.maxVisibleCharacters = i;
            yield return new WaitForSecondsRealtime(1f / Mathf.Max(finalCharsPerSecond, 1f));
        }
        yield return new WaitForSecondsRealtime(finalHoldTime);

        // Se apaga el texto y al menú
        float f = 0f;
        while (f < 0.8f) { f += Time.unscaledDeltaTime; finalText.alpha = 1f - f / 0.8f; yield return null; }
        effectsOn = false;
        SceneFlow.Load(mainMenuScene);
    }

    IEnumerator SayAll(SystemMessages sys, string[] lines, TMP_FontAsset[] fonts)
    {
        if (sys == null || lines == null) yield break;
        Enqueue(sys, lines, fonts);
        yield return null;
        while (sys != null && (sys.IsBusy || sys.Pending > 0)) yield return null;
    }

    // Cada frase va a la cola del SISTEMA junto con su fuente (null = la de siempre)
    void Enqueue(SystemMessages sys, string[] lines, TMP_FontAsset[] fonts)
    {
        if (sys == null || lines == null) return;
        for (int i = 0; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) continue;
            fontQueue.Enqueue(fonts != null && i < fonts.Length ? fonts[i] : null);
            sys.Say(lines[i]);
        }
    }

    // El SISTEMA empieza una frase: le ponemos su fuente
    void OnSystemMessageStarted()
    {
        SystemMessages sys = SystemMessages.Instance;
        if (sys == null || sys.text == null) return;
        TMP_FontAsset f = fontQueue.Count > 0 ? fontQueue.Dequeue() : null;
        sys.text.font = f != null ? f : systemDefaultFont;
    }

    void OnDestroy()
    {
        if (fontHooked && SystemMessages.Instance != null) SystemMessages.Instance.onMessageStarted.RemoveListener(OnSystemMessageStarted);
    }

    string UserName()
    {
        string n = "";
        try { n = System.Environment.UserName; } catch { }
        if (string.IsNullOrWhiteSpace(n)) return userFallback;
        return char.ToUpper(n[0]) + n.Substring(1);
    }

    void PlayBlip(SystemMessages sys)
    {
        if (sys == null || sys.blipClip == null) return;
        AudioSource a = gameObject.AddComponent<AudioSource>();
        a.spatialBlend = 0f;
        a.pitch = 0.8f;
        a.volume = sys.volume;
        a.bypassListenerEffects = true;
        a.PlayOneShot(sys.blipClip);
    }

    // ---------- Efectos, cada frame (después de los Update: gana a WorldColorController) ----------
    float grainTimer;
    void LateUpdate()
    {
        if (!effectsOn || grain == null) return;
        float d = distortion;

        // Grano a ~24 imágenes por segundo, como una película
        grainTimer -= Time.unscaledDeltaTime;
        if (grainTimer <= 0f)
        {
            grainTimer = 1f / 24f;
            grain.uvRect = new Rect(Random.value, Random.value, 1f, 1f);
            scanlines.uvRect = new Rect(0f, Random.value * 0.02f, 1f, Screen.height / 3f);
            foreach (Image tr in tears)
            {
                bool on = Random.value < 0.25f * d;
                tr.enabled = on;
                if (on)
                {
                    RectTransform rt = tr.rectTransform;
                    float y = Random.value;
                    float h = Random.Range(0.004f, 0.03f);
                    rt.anchorMin = new Vector2(0f, y); rt.anchorMax = new Vector2(1f, y + h);
                    tr.color = Random.value < 0.5f ? new Color(1f, 1f, 1f, 0.5f * d) : new Color(0f, 0f, 0f, 0.7f * d);
                }
            }
        }
        grain.color = new Color(1f, 1f, 1f, Mathf.Lerp(0f, 0.35f, d) + 0.1f * blackAmount);
        scanlines.color = new Color(1f, 1f, 1f, 0.35f * d);
        vignette.color = new Color(1f, 1f, 1f, d);

        // Parpadeos de la imagen (cada vez más) + fundido a negro
        float flicker = Random.value < 0.12f * d ? Random.Range(0.2f, 0.7f) * d : 0f;
        black.color = new Color(0f, 0f, 0f, Mathf.Max(blackAmount, flicker));

        // El mundo pierde el color
        if (drainColor) Shader.SetGlobalFloat("_MM_ColorAmount", Mathf.Lerp(colorStart, 0f, d));

        // La música baja de tono (cinta que se para)
        float pitch = Mathf.Lerp(1f, musicEndPitch, d) * (1f + (Random.value - 0.5f) * 0.02f * d);
        foreach (AudioSource s in musicSources) if (s != null) s.pitch = pitch;
    }

    // ---------- Construcción de las capas (por encima de todo) ----------
    void BuildOverlay()
    {
        GameObject root = new GameObject("EndingOverlay", typeof(Canvas), typeof(CanvasScaler));
        Canvas c = root.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 32000;
        CanvasScaler cs = root.GetComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920, 1080);

        grain = MakeRaw(root.transform, "Grain", NoiseTexture(320, 180), true);
        scanlines = MakeRaw(root.transform, "Scanlines", ScanlineTexture(), true);
        tears = new Image[4];
        for (int i = 0; i < tears.Length; i++) { tears[i] = MakeImage(root.transform, "Tear" + i); tears[i].enabled = false; }
        vignette = MakeRaw(root.transform, "Vignette", VignetteTexture(256), false);
        black = MakeImage(root.transform, "Black");
        black.color = new Color(0f, 0f, 0f, 0f);

        GameObject tg = new GameObject("FinalLine", typeof(RectTransform), typeof(TextMeshProUGUI));
        tg.transform.SetParent(root.transform, false);
        RectTransform trt = tg.GetComponent<RectTransform>();
        trt.anchorMin = new Vector2(0.1f, 0.3f); trt.anchorMax = new Vector2(0.9f, 0.7f);
        trt.offsetMin = trt.offsetMax = Vector2.zero;
        finalText = tg.GetComponent<TextMeshProUGUI>();
        SystemMessages sys = SystemMessages.Instance;
        TMP_FontAsset font = finalFont != null ? finalFont : (sys != null && sys.text != null ? sys.text.font : null);
        if (font != null) finalText.font = font;
        finalText.fontSize = finalFontSize;
        finalText.color = Color.white;
        finalText.alignment = TextAlignmentOptions.Center;
        finalText.raycastTarget = false;
        finalText.text = "";
    }

    static RawImage MakeRaw(Transform parent, string name, Texture2D tex, bool tile)
    {
        GameObject g = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        g.transform.SetParent(parent, false);
        Stretch(g.GetComponent<RectTransform>());
        RawImage r = g.GetComponent<RawImage>();
        r.texture = tex;
        r.raycastTarget = false;
        r.color = new Color(1f, 1f, 1f, 0f);
        return r;
    }

    static Image MakeImage(Transform parent, string name)
    {
        GameObject g = new GameObject(name, typeof(RectTransform), typeof(Image));
        g.transform.SetParent(parent, false);
        Stretch(g.GetComponent<RectTransform>());
        Image i = g.GetComponent<Image>();
        i.raycastTarget = false;
        return i;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static Texture2D NoiseTexture(int w, int h)
    {
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        Color32[] px = new Color32[w * h];
        for (int i = 0; i < px.Length; i++)
        {
            byte v = (byte)Random.Range(0, 256);
            byte a = (byte)(Random.value < 0.5f ? Random.Range(40, 200) : 0);
            px[i] = new Color32(v, v, v, a);
        }
        t.SetPixels32(px); t.Apply();
        return t;
    }

    static Texture2D ScanlineTexture()
    {
        Texture2D t = new Texture2D(1, 3, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        t.SetPixels32(new[] { new Color32(0, 0, 0, 160), new Color32(0, 0, 0, 0), new Color32(0, 0, 0, 0) });
        t.Apply();
        return t;
    }

    static Texture2D VignetteTexture(int s)
    {
        Texture2D t = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        Color32[] px = new Color32[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x + 0.5f) / s - 0.5f, dy = (y + 0.5f) / s - 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / 0.7071f;
                byte a = (byte)(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, d)) * 230f);
                px[y * s + x] = new Color32(0, 0, 0, a);
            }
        t.SetPixels32(px); t.Apply();
        return t;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 1f, 1f, 0.35f);
        Gizmos.matrix = transform.localToWorldMatrix;
        if (GetComponent<BoxCollider>() is BoxCollider bc) Gizmos.DrawCube(bc.center, bc.size);
    }
}
