using System;
using UnityEngine;

public class SwitchButton : UIButton
{
    [Tooltip("再次点击是否取消选中")]
    [SerializeField] bool toggleOff = false;

    public event Action<SwitchButton> OnClick;

    protected override void OnClicked()
    {
        base.OnClicked();
        OnClick?.Invoke(this);

        if (_selected && !toggleOff) return; // 单次，由外部管理
        if (_selected) Deselect(); else Select();
    }
}