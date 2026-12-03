using System;
using UnityEngine;

public class TriggerButton : UIButton
{
    [Tooltip("点击后禁用时间")]
    [Range(0f, 5f)][SerializeField] float flashTime = 0.15f;

    [Tooltip("闪烁时是否连文字一起换。要保留原文的按钮关掉")]
    [SerializeField] bool flashChangesText;

    public event Action<TriggerButton> OnClick;

    bool _lit;
    float _until;

    protected override bool ShouldBeLit => _selected || _lit;

    protected override void OnClicked()
    {
        if (_lit) return;

        base.OnClicked();
        OnClick?.Invoke(this);

        if (flashTime < 0f) return;
        _lit = true;
        _until = Time.unscaledTime + flashTime;
        Refresh(true, flashChangesText);
    }

    void Update()
    {
        if (!_lit || Time.unscaledTime < _until) return;
        _lit = false;
        Refresh(true, flashChangesText);
        if (Hovered) OnHover(true);     // 鼠标还停在上面 → hover 必须接回来
    }

    void OnDisable()
    {
        if (!_lit) return;
        _lit = false;
        Refresh(false, false);
    }
}
