using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class ControlAudio : MonoBehaviour, IPointerEnterHandler, IPointerDownHandler, IPointerUpHandler
{
    Selectable control;
    void Awake()
    {
        control = GetComponent<Selectable>();
        if (control is Button button) button.onClick.AddListener(() => Sfx.UI("ui_press", .22f));
        if (control is Slider slider) slider.onValueChanged.AddListener(_ =>
            Sfx.Play("slider_drag", gain: .28f, gap: .1f, ui: true));
    }
    public void OnPointerEnter(PointerEventData e)
    {
        if (control is Button && control.IsInteractable()) Sfx.UI("ui_over", .2f);
    }
    public void OnPointerDown(PointerEventData e)
    {
        if (control is TMP_Dropdown && control.IsInteractable()) Sfx.UI("ui_drop");
    }
    public void OnPointerUp(PointerEventData e)
    {
        if (control is Slider && control.IsInteractable()) Sfx.UI("slider_up");
    }
}
