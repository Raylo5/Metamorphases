using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// (16/12) · Lo añade UIButtonSounds a cada botón. No hace falta ponerlo a mano.
public class UIButtonSoundHook : MonoBehaviour, IPointerEnterHandler, ISelectHandler
{
    [HideInInspector] public UIButtonSounds owner;
    [HideInInspector] public bool isBack;
    Button button;

    void Awake()
    {
        button = GetComponent<Button>();
        if (button != null) button.onClick.AddListener(() => { if (owner != null) owner.PlayPress(isBack); });
    }

    public void OnPointerEnter(PointerEventData e) { if (owner != null && button != null && button.interactable) owner.PlayHover(); }
    public void OnSelect(BaseEventData e) { if (owner != null && e is not PointerEventData) owner.PlayHover(); }
}
