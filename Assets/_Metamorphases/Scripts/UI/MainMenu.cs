using UnityEngine;
using UnityEngine.Events;

// T019 · Menú principal: Iniciar / Créditos / Salir.
// + Botón de la escena de prueba de colores (para la revisión del profesor mientras el tutorial no está acabado).
// Va en la escena SC_MainMenu. Los botones llaman a los métodos públicos (On Click).
// Esc / B del mando cierra los créditos.
public class MainMenu : MonoBehaviour
{
    [Header("Escena del juego")]
    [Tooltip("Nombre EXACTO de la escena que carga 'Iniciar' (tiene que estar en Build Profiles > Scene List)")]
    public string gameScene = "SC_Tutorial";
    [Tooltip("Nombre EXACTO de la escena de prueba de colores (botón de la esquina). También en Scene List")]
    public string testScene = "SC_Test_Core";

    [Header("Paneles")]
    public GameObject mainPanel;
    public GameObject creditsPanel;

    [Header("Selección con mando / teclado")]
    [Tooltip("Botón marcado al abrir el menú (Iniciar)")]
    public GameObject firstSelected;
    [Tooltip("Botón marcado al abrir los créditos (Volver)")]
    public GameObject creditsFirstSelected;

    [Header("Eventos (sonidos de la UI)")]
    public UnityEvent onStartGame;
    public UnityEvent onPanelChanged;

    void Start()
    {
        // En el menú, el ratón se ve y se mueve libre
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        ShowMain();
    }

    void Update()
    {
        bool inCredits = creditsPanel != null && creditsPanel.activeSelf;
        if (inCredits && GameInput.Actions.UI.Cancel.WasPressedThisFrame())
            CloseCredits();

        MenuNavigation.KeepSelection(inCredits ? creditsFirstSelected : firstSelected);
    }

    // ---------- Botones ----------

    public void StartGame()
    {
        if (SceneFlow.IsLoading) return;
        onStartGame?.Invoke();
        SceneFlow.Load(gameScene);
    }

    // Botón de la esquina: escena de prueba con los 3 colores
    public void StartTestScene()
    {
        if (SceneFlow.IsLoading || string.IsNullOrEmpty(testScene)) return;
        onStartGame?.Invoke();
        SceneFlow.Load(testScene);
    }

    public void OpenCredits()
    {
        if (mainPanel != null) mainPanel.SetActive(false);
        if (creditsPanel != null) creditsPanel.SetActive(true);
        MenuNavigation.Select(creditsFirstSelected);
        onPanelChanged?.Invoke();
    }

    public void CloseCredits()
    {
        ShowMain();
        onPanelChanged?.Invoke();
    }

    public void QuitGame() => SceneFlow.Quit();

    // ---------- Interno ----------

    void ShowMain()
    {
        if (creditsPanel != null) creditsPanel.SetActive(false);
        if (mainPanel != null) mainPanel.SetActive(true);
        MenuNavigation.Select(firstSelected);
    }
}
