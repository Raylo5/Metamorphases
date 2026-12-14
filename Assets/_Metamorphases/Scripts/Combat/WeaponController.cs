using System.Collections;
using UnityEngine;

// Va en el jugador. Escucha a ModeManager y equipa el arma del color activo:
// Azul -> Espada, Rojo -> Cañón, Amarillo -> Guantes,
// None -> brazos sin arma (si ya tiene la muñequera) o nada (si aún no la tiene).
// Cada frame le pasa al arma equipada el estado del botón de ataque.
// v2 (12/12): "primer equipado" con efecto de render (lo pide WeaponPickup la 1ª vez de cada arma):
//   el brazo actual se queda un momento → se desrenderiza → aparece el arma nueva renderizándose.
//   Necesita un Materializer (Viewmodel ✅, Start State = Visible) en UnarmedModel y en el modelo de cada arma.
public class WeaponController : MonoBehaviour
{
    [Tooltip("Desde dónde se apunta (Main Camera). Si se deja vacío, usa Camera.main")]
    public Transform aim;
    [Tooltip("Las 3 armas (hijas de la cámara). Cada una tiene su 'Mode'")]
    public WeaponBase[] weapons;
    [Tooltip("Qué capas pueden recibir golpes")]
    public LayerMask hitMask = ~0;

    [Header("Brazos sin arma (T035)")]
    [Tooltip("Brazos relajados con la muñequera (UnarmedModel). Se ven cuando hay muñequera y ningún color")]
    public GameObject unarmedModel;
    [Tooltip("Si está marcado, los brazos sin arma se ven también antes de coger la muñequera")]
    public bool showArmsBeforeWristband = false;

    [Header("Primer equipado (12/12)")]
    [Tooltip("Segundos que se queda el brazo actual antes de desrenderizarse")]
    public float firstEquipHold = 1.2f;

    public static WeaponController Instance { get; private set; }
    public WeaponBase Current { get; private set; }
    public bool IsTransitioning { get; private set; }
    /// Durante la presentación de un arma nueva, el brazo NO hace la animación de "sacar arma" (ViewmodelSway).
    public bool SuppressEquipAnimation => firstEquipPending || IsTransitioning;
    bool firstEquipPending;

    ColorWheelUI wheel;

    void Awake() => Instance = this;

    /// WeaponPickup lo llama justo antes de cambiar de color: el próximo equipado será "de presentación".
    public void RequestFirstEquip() => firstEquipPending = true;

    void Start()
    {
        if (aim == null && Camera.main != null) aim = Camera.main.transform;
        wheel = FindAnyObjectByType<ColorWheelUI>();

        foreach (WeaponBase w in weapons)
        {
            if (w == null) continue;
            w.Init(aim, hitMask);
            w.Unequip(silent: true);
        }

        RefreshUnarmed();   // de entrada, oculto (salvo que ya haya muñequera)

        ModeManager mm = ModeManager.Instance;
        if (mm == null) { Debug.LogWarning("WeaponController: no hay ModeManager en la escena."); return; }
        mm.onModeChanged.AddListener(OnModeChanged);
        mm.onWristbandObtained.AddListener(RefreshUnarmed);
        OnModeChanged(mm.CurrentMode);
        RefreshUnarmed();
    }

    void OnDestroy()
    {
        if (ModeManager.Instance == null) return;
        ModeManager.Instance.onModeChanged.RemoveListener(OnModeChanged);
        ModeManager.Instance.onWristbandObtained.RemoveListener(RefreshUnarmed);
    }

    // Brazos sin arma: visibles solo si no hay arma equipada y ya se tiene la muñequera
    void RefreshUnarmed()
    {
        if (unarmedModel == null) return;
        ModeManager mm = ModeManager.Instance;
        bool hasWristband = mm != null && mm.HasWristband;
        bool show = Current == null && (hasWristband || showArmsBeforeWristband);
        if (show && !unarmedModel.activeSelf) { unarmedModel.SetActive(true); ShowInstant(unarmedModel); }
        else if (!show) unarmedModel.SetActive(false);
    }

    static Materializer Mat(GameObject go) => go != null ? go.GetComponent<Materializer>() : null;
    static void ShowInstant(GameObject go) { Materializer m = Mat(go); if (m != null) m.AppearInstant(); }

    void OnModeChanged(ColorMode mode)
    {
        WeaponBase next = null;
        foreach (WeaponBase w in weapons)
            if (w != null && w.mode == mode) next = w;

        if (next == Current)
        {
            // Cambio de color a mitad de la presentación volviendo al mismo arma: que se vea entera
            if (IsTransitioning)
            {
                StopAllCoroutines(); IsTransitioning = false;
                if (Current != null) ShowInstant(Current.model); else ShowInstant(unarmedModel);
            }
            return;
        }

        if (firstEquipPending && next != null)
        {
            firstEquipPending = false;
            StopAllCoroutines();
            StartCoroutine(FirstEquip(next));
            return;
        }

        if (IsTransitioning) { StopAllCoroutines(); IsTransitioning = false; }
        if (Current != null) Current.Unequip();
        Current = next;
        if (Current != null) { Current.Equip(); ShowInstant(Current.model); }
        RefreshUnarmed();
    }

    // Brazo actual (sin arma o el arma de antes) → espera → se desrenderiza → el arma nueva se renderiza
    IEnumerator FirstEquip(WeaponBase next)
    {
        IsTransitioning = true;
        if (Current != null) Current.CancelCharge(true);
        GameObject oldVisual = Current != null ? Current.model
                             : (unarmedModel != null && unarmedModel.activeSelf ? unarmedModel : null);

        yield return new WaitForSeconds(firstEquipHold);

        Materializer oldMat = Mat(oldVisual);
        if (oldMat != null)
        {
            oldMat.Disappear();
            yield return new WaitForSeconds(oldMat.duration);
        }

        if (Current != null) Current.Unequip();
        Current = next;
        Current.Equip();
        RefreshUnarmed();   // apaga los brazos sin arma

        Materializer newMat = Mat(Current.model);
        if (newMat != null)
        {
            newMat.HideInstant();
            newMat.Appear();
            yield return new WaitForSeconds(newMat.duration * 0.6f);   // se puede atacar un poco antes de acabar
        }
        IsTransitioning = false;
    }

    void Update()
    {
        if (Current == null || IsTransitioning) return;

        // Con la rueda abierta (o el juego en pausa) no se ataca
        if ((wheel != null && wheel.IsOpen) || Time.timeScale == 0f)
        {
            Current.CancelCharge();   // abrir la rueda o pausar corta la carga (no dispara el especial)
            Current.TickSecondary(false, false, false);
            Current.Tick(false, false, false);
            return;
        }

        var secondary = GameInput.Actions.Player.SecondaryAttack;
        Current.TickSecondary(secondary.WasPressedThisFrame(), secondary.IsPressed(), secondary.WasReleasedThisFrame());

        var attack = GameInput.Actions.Player.Attack;
        Current.Tick(attack.WasPressedThisFrame(), attack.IsPressed(), attack.WasReleasedThisFrame());
    }
}
