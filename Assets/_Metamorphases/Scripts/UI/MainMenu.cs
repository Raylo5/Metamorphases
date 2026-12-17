using UnityEngine;
using UnityEngine.Events;

// T019 · Menú principal: Iniciar / Créditos / Salir.
// + Botón de la escena de prueba de colores (para la revisión del profesor mientras el tutorial no está acabado).
// Va en la escena SC_MainMenu. Los botones llaman a los métodos públicos (On Click).
// Esc / B del mando cierra los créditos o las opciones.
// (17/12) + Panel de Opciones: OpenOptions / CloseOptions (mismo montaje que Créditos).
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
    [Tooltip("Panel de Opciones (hermano de Main Panel y Credits Panel)")]
    public GameObject optionsPanel;
    [Tooltip("Otras cosas a ocultar mientras se ven los créditos o las opciones (logo, botones sueltos, botón de prueba...). Arrástralas aquí si no están dentro de Main Panel")]
    public GameObject[] hideWithCredits;

    [Header("Selección con mando / teclado")]
    [Tooltip("Botón marcado al abrir el menú (Iniciar)")]
    public GameObject firstSelected;
    [Tooltip("Botón marcado al abrir los créditos (Volver)")]
    public GameObject creditsFirstSelected;
    [Tooltip("Control marcado al abrir las opciones (el primer slider o Volver)")]
    public GameObject optionsFirstSelected;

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
        bool inOptions = optionsPanel != null && optionsPanel.activeSelf;
        if ((inCredits || inOptions) && GameInput.Actions.UI.Cancel.WasPressedThisFrame())
            ShowMainAndNotify();

        MenuNavigation.KeepSelection(inCredits ? creditsFirstSelected : inOptions ? optionsFirstSelected : firstSelected);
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

    public void OpenCredits() => OpenSub(creditsPanel, creditsFirstSelected);
    public void CloseCredits() => ShowMainAndNotify();

    public void OpenOptions() => OpenSub(optionsPanel, optionsFirstSelected);
    public void CloseOptions() => ShowMainAndNotify();

    public void QuitGame() => SceneFlow.Quit();

    // ---------- Interno ----------

    void OpenSub(GameObject panel, GameObject select)
    {
        if (panel == null) { Debug.LogWarning("[MainMenu] Falta asignar el panel que intentas abrir", this); return; }
        if (mainPanel == null && (hideWithCredits == null || hideWithCredits.Length == 0))
            Debug.LogWarning("[MainMenu] No hay nada que ocultar: asigna Main Panel o rellena Hide With Credits", this);
        if (mainPanel != null && panel.transform.IsChildOf(mainPanel.transform))
            Debug.LogWarning("[MainMenu] " + panel.name + " está DENTRO de Main Panel: sácalo para que sean hermanos", this);

        if (mainPanel != null) mainPanel.SetActive(false);
        SetHidden(true);
        if (creditsPanel != null) creditsPanel.SetActive(panel == creditsPanel);
        if (optionsPanel != null) optionsPanel.SetActive(panel == optionsPanel);
        MenuNavigation.Select(select);
        onPanelChanged?.Invoke();
    }

    void ShowMainAndNotify()
    {
        ShowMain();
        onPanelChanged?.Invoke();
    }

    void ShowMain()
    {
        if (creditsPanel != null) creditsPanel.SetActive(false);
        if (optionsPanel != null) optionsPanel.SetActive(false);
        if (mainPanel != null) mainPanel.SetActive(true);
        SetHidden(false);
        MenuNavigation.Select(firstSelected);
    }

    void SetHidden(bool hidden)
    {
        if (hideWithCredits == null) return;
        foreach (var go in hideWithCredits)
            if (go != null && go != creditsPanel && go != optionsPanel) go.SetActive(!hidden);
    }
}
