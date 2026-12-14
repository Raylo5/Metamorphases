using UnityEngine;
using UnityEngine.InputSystem;

// SOLO PARA PRUEBAS · Modo dios para recorrer el nivel rápido.
//   F1 = volar / atravesar paredes (WASD + ratón · Espacio sube · Ctrl baja · Shift rápido)
//   F2 = muñequera + los 3 colores (y cambia al azul)
//   F3 = saltarse la intro (mensajes del inicio) y colocar el edificio
//   F5 / F6 = ir al punto de salto anterior / siguiente (lista "Warp Points")
// (13/12) Con "Skip Intro On Start" ✅ la intro se salta sola al darle a Play.
// Va en _GameManagers. Solo funciona en el Editor y en builds "Development Build"
// (en la build final no hace nada, salvo que marques "Enabled In Build").
public class DebugGodMode : MonoBehaviour
{
    [Tooltip("Puntos a los que saltar con F5/F6 (Empties al inicio de cada sala, en orden)")]
    public Transform[] warpPoints;
    public float flySpeed = 10f;
    public float fastMultiplier = 3f;
    public bool enabledInBuild = false;

    [Header("Intro")]
    [Tooltip("Al darle a Play, se salta los mensajes del inicio y el edificio aparece ya")]
    public bool skipIntroOnStart = true;
    [Tooltip("Tras saltarse la intro, te lleva al primer Warp Point (y deja atrás el suelo blanco)")]
    public bool warpToFirstOnSkip = true;

    PlayerMovement player;
    Rigidbody rb;
    bool flying;
    int warpIndex = -1;

    bool Allowed =>
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        true;
#else
        enabledInBuild;
#endif

    void Start()
    {
        player = FindAnyObjectByType<PlayerMovement>();
        if (player != null) rb = player.GetComponent<Rigidbody>();
        if (Allowed && skipIntroOnStart) StartCoroutine(SkipIntroNextFrame());
    }

    // Espera un frame para que TutorialIntro haya arrancado su secuencia antes de cortarla
    System.Collections.IEnumerator SkipIntroNextFrame()
    {
        yield return null;
        SkipIntro();
    }

    void SkipIntro()
    {
        TutorialIntro intro = FindAnyObjectByType<TutorialIntro>();
        bool warp = warpToFirstOnSkip && warpPoints != null && warpPoints.Length > 0 && warpPoints[0] != null;
        if (intro != null) intro.SkipIntro(enterToo: warp);
        if (warp) { warpIndex = -1; Warp(+1); }
        Debug.Log("[GodMode] Intro saltada" + (warp ? " → " + warpPoints[0].name : ""));
    }

    void Update()
    {
        if (!Allowed || player == null || Keyboard.current == null) return;
        var kb = Keyboard.current;

        if (kb.f1Key.wasPressedThisFrame) SetFlying(!flying);
        if (kb.f2Key.wasPressedThisFrame) UnlockAll();
        if (kb.f3Key.wasPressedThisFrame) SkipIntro();
        if (kb.f5Key.wasPressedThisFrame) Warp(-1);
        if (kb.f6Key.wasPressedThisFrame) Warp(+1);
    }

    void FixedUpdate()
    {
        if (!flying || rb == null || Keyboard.current == null) return;
        var kb = Keyboard.current;
        Transform cam = Camera.main != null ? Camera.main.transform : player.transform;

        Vector3 dir = Vector3.zero;
        if (kb.wKey.isPressed) dir += cam.forward;
        if (kb.sKey.isPressed) dir -= cam.forward;
        if (kb.dKey.isPressed) dir += cam.right;
        if (kb.aKey.isPressed) dir -= cam.right;
        if (kb.spaceKey.isPressed) dir += Vector3.up;
        if (kb.leftCtrlKey.isPressed) dir -= Vector3.up;

        float speed = flySpeed * (kb.leftShiftKey.isPressed ? fastMultiplier : 1f);
        rb.MovePosition(rb.position + dir.normalized * speed * Time.fixedDeltaTime);
    }

    void SetFlying(bool on)
    {
        flying = on;
        player.enabled = !on;              // PlayerMovement apagado mientras vuelas
        if (on) rb.linearVelocity = Vector3.zero;
        rb.isKinematic = on;               // kinematic = atraviesa paredes y no cae
        if (!on) { rb.linearVelocity = Vector3.zero; rb.useGravity = true; }
        Debug.Log($"[GodMode] Volar: {(on ? "ON" : "OFF")}");
    }

    void UnlockAll()
    {
        ModeManager mm = ModeManager.Instance;
        if (mm == null) return;
        mm.GiveWristband();
        mm.Unlock(ColorMode.Blue);
        mm.Unlock(ColorMode.Red);
        mm.Unlock(ColorMode.Yellow);
        if (mm.CurrentMode == ColorMode.None) mm.ForceMode(ColorMode.Blue);
        Debug.Log("[GodMode] Muñequera + 3 colores");
    }

    void Warp(int step)
    {
        if (warpPoints == null || warpPoints.Length == 0) { Debug.Log("[GodMode] No hay Warp Points."); return; }
        warpIndex = (warpIndex + step + warpPoints.Length) % warpPoints.Length;
        Transform p = warpPoints[warpIndex];
        if (p == null) return;
        if (flying) rb.position = p.position;
        else player.Teleport(p.position);
        Debug.Log($"[GodMode] Salto a {p.name}");
    }

    void OnGUI()
    {
        if (!Allowed) return;
        string s = "F1 volar" + (flying ? " [ON]" : "") + " · F2 colores · F3 saltar intro · F5/F6 warps";
        GUI.Label(new Rect(10, 10, 600, 22), s);
    }
}
