using UnityEngine;
using UnityEngine.EventSystems;

// Ayudas para que los menús se puedan usar con mando y teclado (no solo con ratón).
public static class MenuNavigation
{
    /// Selecciona un botón (el que se ve "marcado" al moverse con flechas / stick).
    public static void Select(GameObject go)
    {
        if (EventSystem.current == null) return;
        EventSystem.current.SetSelectedGameObject(null);   // fuerza a refrescar el resaltado
        if (go != null) EventSystem.current.SetSelectedGameObject(go);
    }

    /// Si se ha perdido la selección (por ejemplo, al hacer clic en un hueco vacío) y el
    /// jugador usa flechas o stick, vuelve a seleccionar el botón por defecto del panel.
    public static void KeepSelection(GameObject fallback)
    {
        if (EventSystem.current == null || fallback == null) return;
        GameObject current = EventSystem.current.currentSelectedGameObject;
        if (current != null && current.activeInHierarchy) return;
        Vector2 nav = GameInput.Actions.UI.Navigate.ReadValue<Vector2>();
        if (nav.sqrMagnitude > 0.25f) Select(fallback);
    }
}
