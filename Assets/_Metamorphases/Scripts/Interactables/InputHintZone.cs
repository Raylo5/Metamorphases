using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

// T054 (15/12) · Zona que enseña un icono de onboarding (InputHintUI) mientras estás dentro.
// Desaparece cuando HACES la acción (las veces que digas) o al salir de la zona.
// También se puede completar desde otro evento: Complete() (p. ej. el dummy → On Completed).
//
// Montaje: cubo con Collider "Is Trigger" (sin Mesh Renderer) + este script. Ejemplos:
//   Moverse ............ WASD · Tap                    · Perform Count 1
//   Saltar ............. Space · Tap
//   Combo de espada .... LMB · Mash                    · Perform Count 6  (o Complete desde el maniquí)
//   Bloquear ........... RMB · Hold · Hold Time 0      (o Complete desde el lanzador)
//   Dash-estocada ...... LMB · Hold · Hold Time 2
//   Disparo cargado .... LMB · Hold · Hold Time 3
//   Doble salto ........ Space · DoubleTap
//   Correr ............. WASD · Tap · Second Key Shift
//   Shoryuken .......... LMB · Hold · Hold Time 1,5
//   Rueda de color ..... R · HoldAndMoveMouse
//
// En nodos:  OnTriggerEnter ─► dentro ─► (Show Delay) ─► ¿modo correcto? ─► InputHintUI.Show
//            [cada frame] ¿ha hecho la acción? ─► contador ─► ¿≥ Perform Count? ─► Complete ─► Hide + On Performed
//            OnTriggerExit ─► (Hide On Exit) ─► Hide
[RequireComponent(typeof(Collider))]
public class InputHintZone : MonoBehaviour
{
    [Header("Icono")]
    public HintKey key = HintKey.LMB;
    public HintStyle style = HintStyle.Tap;
    [Tooltip("Solo Hold: segundos que hay que mantener (dash 2 · orbe 3 · Shoryuken 1,5 · 0 = mantener sin más)")]
    public float holdTime = 0f;
    [Tooltip("(Opcional) Tecla que se mantiene a la vez, con un '+' (p. ej. Shift para correr)")]
    public HintKey secondKey = HintKey.None;

    [Header("Cuándo se ve")]
    [Tooltip("Espera desde que entras hasta que aparece")]
    public float showDelay = 0.3f;
    [Tooltip("Solo se ve en un modo concreto (p. ej. el dash solo en Azul)")]
    public bool requireMode = false;
    public ColorMode mode = ColorMode.Blue;

    [Header("Cuándo se va")]
    public bool hideOnExit = true;
    [Tooltip("Se va al hacer la acción")]
    public bool hideWhenPerformed = true;
    [Min(1)] public int performCount = 1;
    [Tooltip("Una vez completada, no vuelve a salir")]
    public bool onlyOnce = true;

    [Header("Eventos")]
    public UnityEvent onPerformed;

    bool inside, done, showing;
    float insideTimer, holdTimer, lastPress = -99f, mouseAccum, moveAccum;
    bool countedThisHold, wasMoving;
    int count;

    void Reset() => GetComponent<Collider>().isTrigger = true;

    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<PlayerMovement>() == null) return;
        inside = true; insideTimer = 0f;
    }

    void OnTriggerExit(Collider other)
    {
        if (other.GetComponentInParent<PlayerMovement>() == null) return;
        inside = false;
        if (hideOnExit) SetShowing(false);
    }

    /// Para eventos (dummy completado, puerta abierta...): da el icono por aprendido
    public void Complete()
    {
        if (done) return;
        if (onlyOnce) done = true;
        count = 0;
        SetShowing(false);
        onPerformed?.Invoke();
    }

    /// Para eventos: lo muestra aunque no estés dentro (respeta "Show Delay"; v2 16/12).
    /// Truco: con el Box Collider desactivado, la zona solo sale con esto (al coger un arma, al fallar un disparo...).
    public void ShowNow()
    {
        if (!inside) { inside = true; insideTimer = 0f; }   // si ya estaba en marcha, no reinicia la espera
        done = false;
    }

    /// Lo muestra al momento, sin esperar el "Show Delay"
    public void ShowImmediately() { done = false; inside = true; insideTimer = showDelay; }

    void Update()
    {
        if (done) return;
        if (!inside) { if (!hideOnExit && showing) Detect(); return; }

        insideTimer += Time.unscaledDeltaTime;
        bool modeOk = !requireMode || (ModeManager.Instance != null && ModeManager.Instance.CurrentMode == mode);
        SetShowing(insideTimer >= showDelay && modeOk);
        if (showing) Detect();
    }

    void SetShowing(bool on)
    {
        if (on == showing) return;
        showing = on;
        InputHintUI ui = InputHintUI.Instance;
        if (ui == null) return;
        if (on) ui.Show(key, style, holdTime, secondKey, this);
        else ui.Hide(this);
    }

    // ---------- ¿Ha hecho la acción? ----------
    InputAction Action()
    {
        var p = GameInput.Actions.Player;
        switch (key)
        {
            case HintKey.WASD: return p.Move;
            case HintKey.Space: return p.Jump;
            case HintKey.Shift: return p.Sprint;
            case HintKey.R: return p.ColorWheel;
            case HintKey.LMB: return p.Attack;
            case HintKey.RMB: return p.SecondaryAttack;
            case HintKey.Mouse: return p.Look;
            default: return null;
        }
    }

    void Detect()
    {
        if (!hideWhenPerformed) return;
        InputAction a = Action();
        if (a == null) return;
        float dt = Time.unscaledDeltaTime;
        bool performed = false;

        // Moverse / mirar: cuentan por tiempo o distancia, no por pulsación
        if (key == HintKey.WASD && style != HintStyle.Hold)
        {
            bool moving = a.ReadValue<Vector2>().sqrMagnitude > 0.25f;
            bool secondOk = secondKey == HintKey.None || SecondHeld();
            if (moving && secondOk) moveAccum += dt;
            if (moveAccum >= 0.8f) { moveAccum = 0f; performed = true; }
            wasMoving = moving;
        }
        else if (key == HintKey.Mouse)
        {
            mouseAccum += a.ReadValue<Vector2>().magnitude;
            if (mouseAccum > 400f) { mouseAccum = 0f; performed = true; }
        }
        else switch (style)
        {
            case HintStyle.Tap:
            case HintStyle.Mash:
                performed = a.WasPressedThisFrame() && (secondKey == HintKey.None || SecondHeld());
                break;

            case HintStyle.DoubleTap:
                if (a.WasPressedThisFrame())
                {
                    float now = Time.unscaledTime;
                    performed = now - lastPress < 0.6f;
                    lastPress = performed ? -99f : now;
                }
                break;

            case HintStyle.Hold:
            {
                float need = holdTime > 0f ? holdTime : 0.4f;
                if (a.IsPressed()) { holdTimer += Time.deltaTime; }   // escalado: como la carga de las armas
                else { holdTimer = 0f; countedThisHold = false; }
                if (!countedThisHold && holdTimer >= need) { countedThisHold = true; performed = true; }
                break;
            }

            case HintStyle.HoldAndMoveMouse:
                if (a.IsPressed()) mouseAccum += GameInput.Actions.Player.Look.ReadValue<Vector2>().magnitude;
                else mouseAccum = 0f;
                if (mouseAccum > 150f) { mouseAccum = 0f; performed = true; }
                break;
        }

        if (!performed) return;
        count++;
        if (count >= performCount) Complete();
    }

    bool SecondHeld()
    {
        var p = GameInput.Actions.Player;
        switch (secondKey)
        {
            case HintKey.Shift: return p.Sprint.IsPressed() || p.SecondaryAttack.IsPressed();   // correr: Shift o click dcho.
            case HintKey.Space: return p.Jump.IsPressed();
            case HintKey.R: return p.ColorWheel.IsPressed();
            case HintKey.LMB: return p.Attack.IsPressed();
            case HintKey.RMB: return p.SecondaryAttack.IsPressed();
            default: return true;
        }
    }

    void OnDisable() { if (showing) SetShowing(false); }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.2f);
        Gizmos.matrix = transform.localToWorldMatrix;
        if (GetComponent<BoxCollider>() is BoxCollider b) Gizmos.DrawCube(b.center, b.size);
        else Gizmos.DrawCube(Vector3.zero, Vector3.one);
    }
}
