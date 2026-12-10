using UnityEngine;

// Va en el jugador. Escucha a ModeManager y equipa el arma del color activo:
// Azul -> Espada, Rojo -> Cañón, Amarillo -> Guantes,
// None -> brazos sin arma (si ya tiene la muñequera) o nada (si aún no la tiene).
// Cada frame le pasa al arma equipada el estado del botón de ataque.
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

    public WeaponBase Current { get; private set; }

    ColorWheelUI wheel;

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
        unarmedModel.SetActive(Current == null && (hasWristband || showArmsBeforeWristband));
    }

    void OnModeChanged(ColorMode mode)
    {
        WeaponBase next = null;
        foreach (WeaponBase w in weapons)
            if (w != null && w.mode == mode) next = w;

        if (next == Current) return;
        if (Current != null) Current.Unequip();
        Current = next;
        if (Current != null) Current.Equip();
        RefreshUnarmed();
    }

    void Update()
    {
        if (Current == null) return;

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
