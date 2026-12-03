using System;
using UnityEngine;

[RequireComponent(typeof(UIPanel), typeof(TriggerButton))]
public class VisibilityButton : MonoBehaviour
{
    public event Action OnClick;

    UIPanel _panel;
    TriggerButton _button;

    void Awake()
    {
        _panel = GetComponent<UIPanel>();
        _button = GetComponent<TriggerButton>();

        _button.OnClick += OnButtonClick;
    }

    void OnDestroy() => _button.OnClick -= OnButtonClick;

    public void Active(bool active)
    {
        if (active) Show();
        else Hide();
    }

    public void Show()
    {
        _panel.Show();
        _button.Interactable = true;
    }

    public void Hide()
    {
        _panel.Hide();
        _button.Interactable = false;
    }

    public void OnButtonClick(TriggerButton button)
    {
        if (!_panel.IsVisible) return;
        OnClick?.Invoke();
    }
}
