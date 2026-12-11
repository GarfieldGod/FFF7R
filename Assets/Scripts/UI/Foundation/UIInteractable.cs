using System;
using UnityEngine;
using UnityEngine.EventSystems;

public class UIInteractable : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    [SerializeField] bool interactable = true;

    bool _inside;

    public bool Interactable
    {
        get => interactable;
        set
        {
            if (interactable == value) return;
            interactable = value;
            if (value) { if (_inside) SetHover(true); }
            else       { SetHover(false); SetPress(false); }
        }
    }

    public bool Hovered { get; private set; }
    public bool Pressed { get; private set; }

    public event Action Clicked;
    public event Action<bool> HoverChanged;
    public event Action<bool> PressChanged;

    public void OnPointerEnter(PointerEventData e) { _inside = true; if (interactable) SetHover(true); }
    public void OnPointerExit(PointerEventData e)  { _inside = false; SetHover(false); }
    public void OnPointerDown(PointerEventData e)  { if (interactable) SetPress(true); }
    public void OnPointerUp(PointerEventData e)    { SetPress(false); }
    public void OnPointerClick(PointerEventData e) { if (interactable) OnClicked(); }

    void SetHover(bool on)
    {
        if (Hovered == on) return;
        Hovered = on;
        HoverChanged?.Invoke(on);
        OnHover(on);
    }

    void SetPress(bool on)
    {
        if (Pressed == on) return;
        Pressed = on;
        PressChanged?.Invoke(on);
        OnPress(on);
    }

    protected virtual void OnHover(bool on) { }
    protected virtual void OnPress(bool on) { }

    /// <summary>所有按钮的统一点击出口——UI 音挂这里，一处覆盖全部。</summary>
    protected virtual void OnClicked()
    {
        AudioDirector.I?.UiClick();
        Clicked?.Invoke();
    }
}
