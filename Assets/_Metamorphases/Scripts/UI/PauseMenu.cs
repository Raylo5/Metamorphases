using UnityEngine;
using UnityEngine.Events;
using Unity.Cinemachine;

// T020 · Menú de pausa: Reanudar / Opciones / Menú principal / Salir.
// Esc (o Start en el mando) abre y cierra la pausa. Con las opciones abiertas, Esc vuelve atrás.
// Al pausar: tiempo parado, sonidos parados, controles del jugador y cámara apagados, ratón libre.
// Va en el prefab Canvas (así está en todas las escenas de juego).
public class PauseMenu : MonoBehaviour
{
    public static bool IsPaused { get; private set; }

    [Header("Paneles")]
    [Tooltip("Objeto padre de todo el menú de pausa (fondo + paneles). Empieza oculto")]
    public GameObject pauseRoot;
    [Tooltip("Panel con los botones principales")]
    public GameObject mainPanel;
    [Tooltip("Panel de opciones (T052). Puede quedarse vacío por ahora")]
    public GameObject optionsPanel;

    [Header("Selección con mando / teclado")]
    [Tooltip("Botón marcado al pausar (Reanudar)")]
    public GameObject firstSelected;
    [Tooltip("Botón marcado al abrir las opciones (Volver)")]
    public GameObject optionsFirstSelected;
    [Tooltip("Botón que abre las opciones (para volver a marcarlo al salir de ellas)")]
    public GameObject optionsButton;

    [Header("Escenas")]
    [Tooltip("Nombre EXACTO de la escena del menú principal")]
    public string mainMenuScene = "SC_MainMenu";

    [Header("Audio")]
    [Tooltip("Para todos los sonidos del juego. Los AudioSource con 'Ignore Listener Pause' siguen sonando (úsalo en los sonidos de la UI)")]
    public bool pauseAudio = true;

    [Header("Cámara")]
    [Tooltip("El 'Cinemachine Input Axis Controller' de la cámara. Vacío = se busca solo")]
    public CinemachineInputAxisController cameraInputController;

    [Header("Eventos (sonidos, low-pass del SDD...)")]
    public UnityEvent onPaused;
    public UnityEvent onResumed;

    ColorWheelUI wheel;
    float savedTimeScale = 1f;

    void Start()
    {
        IsPaused = false;
        if (pauseRoot != null) pauseRoot.SetActive(false);
        wheel = FindAnyObjectByType<ColorWheelUI>();
        if (cameraInputController == null)
            cameraInputController = FindAnyObjectByType<CinemachineInputAxisController>();
    }

    void OnDestroy()
    {
        // Si se destruye estando en pausa (cambio de escena), no dejar nada colgado
        if (IsPaused) { IsPaused = false; AudioListener.pause = false; }
    }

    void Update()
    {
        if (SceneFlow.IsLoading) return;   // durante el fundido no se toca nada
        var input = GameInput.Actions;

        if (!IsPaused)
        {
            if (input.Player.Pause.WasPressedThisFrame() && CanPause()) Pause();
            return;
        }

        // ---- En pausa ----
        bool back = input.Player.Pause.WasPressedThisFrame() || input.UI.Cancel.WasPressedThisFrame();
        bool inOptions = optionsPanel != null && optionsPanel.activeSelf;
        if (back)
        {
            if (inOptions) CloseOptions();
            else Resume();
            return;
        }

        MenuNavigation.KeepSelection(inOptions ? optionsFirstSelected : firstSelected);
    }

    bool CanPause()
    {
        if (SceneFlow.IsLoading) return false;
        if (wheel != null && wheel.IsOpen) return false;   // la rueda maneja su propia cámara lenta
        return true;
    }

    // ---------- Botones ----------

    public void Pause()
    {
        if (IsPaused) return;
        IsPaused = true;

        savedTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        if (pauseAudio) AudioListener.pause = true;
        GameInput.SetPlayerControls(false);                       // todo menos "Pause"
        if (cameraInputController != null) cameraInputController.enabled = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (pauseRoot != null) pauseRoot.SetActive(true);
        ShowMain(firstSelected);
        onPaused?.Invoke();
    }

    public void Resume()
    {
        if (!IsPaused) return;
        IsPaused = false;

        Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
        AudioListener.pause = false;
        GameInput.SetPlayerControls(true);
        if (cameraInputController != null) cameraInputController.enabled = true;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (pauseRoot != null) pauseRoot.SetActive(false);
        MenuNavigation.Select(null);
        onResumed?.Invoke();
    }

    public void OpenOptions()
    {
        if (optionsPanel == null) return;
        if (mainPanel != null) mainPanel.SetActive(false);
        optionsPanel.SetActive(true);
        MenuNavigation.Select(optionsFirstSelected);
    }

    public void CloseOptions()
    {
        ShowMain(optionsButton != null ? optionsButton : firstSelected);
    }

    public void GoToMainMenu()
    {
        // SceneFlow pone el tiempo, el audio y los controles como al empezar
        SceneFlow.Load(mainMenuScene);
    }

    public void QuitGame() => SceneFlow.Quit();

    // ---------- Interno ----------

    void ShowMain(GameObject select)
    {
        if (optionsPanel != null) optionsPanel.SetActive(false);
        if (mainPanel != null) mainPanel.SetActive(true);
        MenuNavigation.Select(select);
    }
}
