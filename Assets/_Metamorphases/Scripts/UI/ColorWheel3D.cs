using UnityEngine;
using UnityEngine.Rendering;

// T009 / T053 · La rueda de colores con el modelo 3D de la muñequera (SM_HUD_Wheel).
// Es solo la parte VISUAL: la lógica (mantener R, elegir con el ratón, cámara lenta) sigue en ColorWheelUI.
//  - Cerrada: pequeña abajo a la izquierda. El color activo arriba, encendido; (12/12) los otros colores
//    desbloqueados se ven APAGADOS en su sitio (donde saldrán al abrir la rueda con R).
//    En cooldown, ese segmento se ve apagado y se va encendiendo; si pulsas R en cooldown, la rueda tiembla.
//  - Abierta (R): crece hasta el centro de la pantalla y enseña los colores desbloqueados.
//    El activo arriba; el que apuntas se agranda y los demás se oscurecen.
//  - Al cambiar de color, la rueda pequeña gira hasta dejar el nuevo color arriba.
// Va en la Main Camera (o en cualquier objeto); el modelo se coloca como hijo de la cámara.
public class ColorWheel3D : MonoBehaviour
{
    [Header("Modelo")]
    [Tooltip("La instancia de SM_HUD_Wheel (hija de la Main Camera)")]
    public Transform wheel;
    [Tooltip("Cámara del jugador. Vacío = Camera.main")]
    public Camera cam;

    [Header("Rueda pequeña (cerrada)")]
    [Tooltip("Posición en pantalla (0,0 = abajo izquierda · 1,1 = arriba derecha)")]
    public Vector2 cornerViewport = new Vector2(0.09f, 0.16f);
    [Tooltip("Tamaño: fracción de la altura de la pantalla")]
    [Range(0.03f, 0.5f)] public float cornerSize = 0.14f;

    [Header("Rueda grande (manteniendo R)")]
    public Vector2 openViewport = new Vector2(0.5f, 0.5f);
    [Range(0.1f, 0.9f)] public float openSize = 0.55f;

    [Header("Animación")]
    [Tooltip("Distancia a la cámara de la rueda pequeña (m). Muy cerca para quedar por DELANTE de brazos y armas. " +
             "Tiene que ser mayor que el Near Clip Plane de la cámara (ponlo a 0,03)")]
    public float cornerDistance = 0.06f;
    [Tooltip("Distancia a la cámara de la rueda grande (m)")]
    public float openDistance = 0.3f;
    [Tooltip("Rapidez de la transición pequeña ↔ grande (tiempo real, no le afecta la cámara lenta)")]
    public float openSpeed = 14f;
    [Tooltip("Rapidez del giro al cambiar de color")]
    public float spinSpeed = 10f;
    [Tooltip("Inclinación de la rueda pequeña (grados) para que se lea como un objeto 3D")]
    public Vector2 cornerTilt = new Vector2(15f, -20f);

    [Header("Disposición (14/12)")]
    [Tooltip("Cada color siempre en el mismo sitio (la rueda no gira). Desmarcado = el activo siempre arriba (como antes)")]
    public bool fixedLayout = true;
    [Tooltip("Color que va arriba")]
    public ColorMode topColor = ColorMode.Yellow;
    [Tooltip("Color que va abajo a la DERECHA (el que queda va abajo a la izquierda)")]
    public ColorMode rightColor = ColorMode.Red;

    [Header("Colores")]
    [Tooltip("Cuánto brilla (se aclara) el color activo: 0 = nada, 1 = blanco")]
    [Range(0f, 1f)] public float activeGlow = 0.2f;
    [Tooltip("Brillo de los segmentos no señalados con la rueda abierta")]
    [Range(0f, 1f)] public float dimFactor = 0.45f;
    [Tooltip("Rueda pequeña: brillo de los colores que no son el activo (0 = negro, 1 = como el activo)")]
    [Range(0f, 1f)] public float closedOthersFactor = 0.3f;
    [Tooltip("Rueda pequeña: enseñar también (apagados) los colores aún no desbloqueados")]
    public bool closedShowLocked = false;
    [Tooltip("Brillo del segmento activo al empezar el cooldown")]
    [Range(0f, 1f)] public float cooldownFactor = 0.3f;
    public float hoverScale = 1.25f;
    [Tooltip("Cuánto se acerca a la cámara el segmento señalado (fracción del radio de la rueda). Evita que se solape con los otros")]
    public float hoverLift = 0.25f;
    [Tooltip("Cuánto se aclara (se 'ilumina') el segmento señalado: 0 = nada, 1 = blanco")]
    [Range(0f, 1f)] public float hoverGlow = 0.35f;

    [Header("Temblor (pulsar R en cooldown)")]
    public float shakeAmount = 8f;
    public float shakeTime = 0.3f;

    class Segment
    {
        public ColorMode mode;
        public Transform t;
        public Renderer r;
        public Color baseColor;
        public float angle;          // ángulo en el modelo, en sentido horario desde arriba
        public Vector3 baseScale;
        public Vector3 basePos;      // posición original (en el padre)
        public Vector3 center;       // centro del segmento (en el padre): se agranda desde aquí
        public float k = 1f;         // escala actual (1 = normal)
    }

    readonly Segment[] segs = new Segment[3];
    ColorWheelUI logic;
    MaterialPropertyBlock mpb;
    float openT;                     // 0 = pequeña, 1 = grande
    float spin;                      // giro actual (grados)
    float shakeT = 999f;
    float modelRadius = 0.02f;
    bool mirror;                     // disposición fija: el modelo se ve en espejo si el orden lo pide
    float fixedSpin;
    ColorMode hovered = ColorMode.None;
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    void Awake()
    {
        if (cam == null) cam = Camera.main;
        logic = FindAnyObjectByType<ColorWheelUI>();
        mpb = new MaterialPropertyBlock();
        if (wheel == null) { Debug.LogWarning("ColorWheel3D: falta asignar el modelo (Wheel)."); enabled = false; return; }

        // Busca los segmentos por nombre (Seg_Blue / Seg_Red / Seg_Yellow, con o sin prefijo HUD_)
        // Todo se mide en el espacio del modelo (sin importar cómo esté colocado ahora)
        float maxR = 0f;
        foreach (MeshFilter mf in wheel.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Matrix4x4 toWheel = wheel.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            Bounds b = mf.sharedMesh.bounds;
            for (int c = 0; c < 8; c++)
            {
                Vector3 corner = b.center + Vector3.Scale(b.extents,
                    new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                Vector3 p = toWheel.MultiplyPoint3x4(corner);
                maxR = Mathf.Max(maxR, new Vector2(p.x, p.y).magnitude);
            }

            Renderer r = mf.GetComponent<Renderer>();
            string n = mf.name.ToLower();
            int i = n.Contains("blue") ? 0 : n.Contains("red") ? 1 : n.Contains("yellow") ? 2 : -1;
            if (i < 0 || r == null) continue;
            Vector3 local = toWheel.MultiplyPoint3x4(b.center);
            float ang = Mathf.Atan2(local.x, local.y) * Mathf.Rad2Deg;   // sentido horario desde arriba
            if (ang < 0f) ang += 360f;
            Color col = r.sharedMaterial != null && r.sharedMaterial.HasProperty(BaseColorId)
                ? r.sharedMaterial.GetColor(BaseColorId) : Color.white;
            segs[i] = new Segment
            {
                mode = (ColorMode)(i + 1), t = mf.transform, r = r,
                baseColor = col, angle = ang, baseScale = mf.transform.localScale,
                basePos = mf.transform.localPosition,
                // El origen de los segmentos está lejos de su forma (venían del brazo):
                // para agrandarlos "en su sitio" se escala desde el centro de la forma.
                center = mf.transform.parent != null
                    ? mf.transform.parent.InverseTransformPoint(mf.transform.TransformPoint(b.center))
                    : mf.transform.TransformPoint(b.center)
            };
        }
        for (int i = 0; i < 3; i++)
            if (segs[i] == null) Debug.LogWarning($"ColorWheel3D: no encuentro el segmento {(ColorMode)(i + 1)} (Seg_Blue/Seg_Red/Seg_Yellow).");

        modelRadius = Mathf.Max(0.001f, maxR);   // radio en unidades del modelo (escala 1)

        // Disposición fija: qué giro deja 'topColor' arriba y 'rightColor' abajo a la derecha.
        // Si en el modelo el orden es el contrario, la rueda se ve en espejo (sin tocar Blender).
        Segment top = Get(topColor), right = Get(rightColor);
        if (top != null && right != null)
        {
            float rel = Mathf.Repeat(right.angle - top.angle, 360f);
            mirror = rel > 180f;
            fixedSpin = mirror ? -top.angle : top.angle;
        }
    }

    // Ángulo en pantalla (horario desde arriba) de un ángulo del modelo, sin contar el giro
    float Local(float a) => fixedLayout && mirror ? -a : a;

    // (14/12) La rueda se coloca JUSTO ANTES de dibujar la cámara, no en LateUpdate:
    // Cinemachine mueve la cámara en su propio LateUpdate y, según el orden, la rueda se quedaba
    // un frame atrás y "vibraba" al moverse o girar.
    void OnEnable() => RenderPipelineManager.beginCameraRendering += OnBeginCamera;
    void OnDisable() => RenderPipelineManager.beginCameraRendering -= OnBeginCamera;

    void OnBeginCamera(ScriptableRenderContext ctx, Camera c)
    {
        if (c == cam) Place();
    }

    void Start()
    {
        // (14/12) A la capa HUD (si existe): se dibuja encima de todo con el Render Objects del renderer
        if (wheel != null) CameraHUDCanvas.SetLayerRecursive(wheel, LayerMask.NameToLayer("HUD"));
        ModeManager mm = ModeManager.Instance;
        if (mm != null) mm.onChangeRejected.AddListener(Shake);
        spin = TargetSpin(mm != null ? mm.CurrentMode : ColorMode.None);
    }

    void OnDestroy()
    {
        if (ModeManager.Instance != null) ModeManager.Instance.onChangeRejected.RemoveListener(Shake);
    }

    void Shake() => shakeT = 0f;

    // Ángulo en pantalla (sentido horario desde arriba) que tendrá un color cuando 'active' esté arriba.
    // ColorWheelUI lo usa para que los tercios de la pantalla coincidan con el modelo.
    public float ScreenAngle(ColorMode mode, ColorMode active)
    {
        Segment s = Get(mode), a = Get(active);
        if (s == null) return 0f;
        if (fixedLayout) return Mathf.Repeat(Local(s.angle) - fixedSpin, 360f);
        float baseAng = a != null ? a.angle : (segs[0] != null ? segs[0].angle : 0f);
        return Mathf.Repeat(s.angle - baseAng, 360f);
    }

    public void SetHovered(ColorMode mode) => hovered = mode;

    Segment Get(ColorMode m)
    {
        int i = (int)m - 1;
        return i >= 0 && i < 3 ? segs[i] : null;
    }

    float TargetSpin(ColorMode active)
    {
        if (fixedLayout) return fixedSpin;
        Segment a = Get(active);
        if (a == null) a = segs[0];
        return a != null ? a.angle : 0f;
    }

    void Place()
    {
        ModeManager mm = ModeManager.Instance;
        if (mm == null || cam == null) return;

        bool visible = mm.HasWristband;
        if (wheel.gameObject.activeSelf != visible) wheel.gameObject.SetActive(visible);
        if (!visible) return;

        float dt = Time.unscaledDeltaTime;
        bool open = logic != null && logic.IsOpen;
        if (!open) hovered = ColorMode.None;
        openT = Mathf.Lerp(openT, open ? 1f : 0f, 1f - Mathf.Exp(-openSpeed * dt));
        float k = openT;

        // Posición y tamaño: de la esquina al centro
        Vector2 vp = Vector2.Lerp(cornerViewport, openViewport, k);
        float size = Mathf.Lerp(cornerSize, openSize, k);
        // Cerrada: muy cerca de la cámara (delante de los brazos). Abierta: a su distancia normal.
        // El tamaño se calcula con la distancia, así que en pantalla se ve igual de grande.
        float distance = Mathf.Max(Mathf.Lerp(cornerDistance, openDistance, k), cam.nearClipPlane + 0.01f);
        float worldHeight = 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float scale = (size * worldHeight * 0.5f) / modelRadius;

        // (14/12) Si la rueda es hija de la cámara, se coloca en coordenadas LOCALES de la cámara:
        // números pequeños y exactos (en el mundo, lejos del origen, los decimales no llegan y tiembla)
        bool local = wheel.parent == cam.transform;
        float halfH = distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        Vector3 localPos = new Vector3((vp.x - 0.5f) * 2f * halfH * cam.aspect, (vp.y - 0.5f) * 2f * halfH, distance);
        if (local) wheel.localPosition = localPos;
        else wheel.position = cam.ViewportToWorldPoint(new Vector3(vp.x, vp.y, distance));
        wheel.localScale = new Vector3(fixedLayout && mirror ? -scale : scale, scale, scale);

        // Giro: disposición fija (siempre igual) o el color activo arriba (con un giro suave al cambiar)
        spin = Mathf.LerpAngle(spin, TargetSpin(mm.CurrentMode), 1f - Mathf.Exp(-spinSpeed * dt));
        Vector2 tilt = cornerTilt * (1f - k);

        // Temblor si se pulsa R en cooldown
        float shake = 0f;
        if (shakeT < shakeTime)
        {
            shakeT += dt;
            float f = 1f - shakeT / shakeTime;
            shake = Mathf.Sin(shakeT * 60f) * shakeAmount * f;
        }

        // El modelo mira a la cámara: su eje Z apunta hacia delante de la cámara
        Quaternion rel = Quaternion.Euler(tilt.x, tilt.y, 0f)
                         * Quaternion.AngleAxis(spin + shake, Vector3.forward);   // + = antihorario visto desde la cámara
        if (local) wheel.localRotation = rel;
        else wheel.rotation = cam.transform.rotation * rel;

        // Segmentos: cuáles se ven y con qué brillo
        foreach (Segment s in segs)
        {
            if (s == null) continue;
            bool isActive = s.mode == mm.CurrentMode;
            bool show = open ? mm.IsUnlocked(s.mode)
                             : isActive || (mm.CurrentMode != ColorMode.None && (closedShowLocked || mm.IsUnlocked(s.mode)));
            if (s.r.enabled != show) s.r.enabled = show;
            if (!show) continue;

            float bright = 1f;
            if (open && hovered != ColorMode.None && s.mode != hovered) bright = dimFactor;
            if (!open && !isActive) bright = closedOthersFactor;
            else if (!open && mm.IsOnCooldown) bright = Mathf.Lerp(cooldownFactor, 1f, mm.CooldownProgress);

            Color c = s.baseColor * bright;
            bool isHovered = open && s.mode == hovered;
            if (isHovered) c = Color.Lerp(s.baseColor, Color.white, hoverGlow);   // se ilumina
            else if (isActive) c = Color.Lerp(c, Color.white, activeGlow);         // el activo brilla un poco
            c.a = s.baseColor.a;
            s.r.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColorId, c);
            s.r.SetPropertyBlock(mpb);

            float target = isHovered ? hoverScale : 1f;
            s.k = Mathf.Lerp(s.k, target, 1f - Mathf.Exp(-20f * dt));
            s.t.localScale = s.baseScale * s.k;
            // Escalar alrededor del centro + acercarlo a la cámara (eje -Z de la rueda) en proporción
            float lift01 = hoverScale > 1.001f ? Mathf.Clamp01((s.k - 1f) / (hoverScale - 1f)) : 0f;
            Vector3 lift = Vector3.back * (hoverLift * modelRadius * lift01);
            s.t.localPosition = s.center + (s.basePos - s.center) * s.k + lift;
        }
    }
}
