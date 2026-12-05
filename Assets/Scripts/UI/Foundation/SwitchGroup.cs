using System;
using UnityEngine;

public class SwitchGroup : MonoBehaviour
{
    [SerializeField] SwitchButton[] buttons;
    [SerializeField] int defaultIndex;
    [SerializeField] bool selectOnStart = true;

    public event Action<int> Selected;
    public int CurrentIndex { get; private set; } = -1;

    Action<SwitchButton>[] _handlers;

    void Awake()
    {
        _handlers = new Action<SwitchButton>[buttons.Length];
        for (int i = 0; i < buttons.Length; i++)
        {
            int idx = i;
            _handlers[i] = _ => Select(idx);        // lambda 必须存下来才能 -=
            buttons[i].OnClick += _handlers[i];
            buttons[i].Deselect(false);
        }
    }

    void Start() { if (selectOnStart && buttons.Length > defaultIndex) SelectSilent(defaultIndex); }

    void OnDestroy()
    {
        if (_handlers == null) return;
        for (int i = 0; i < buttons.Length; i++) buttons[i].OnClick -= _handlers[i];
    }

    public void Select(int index) { if (Set(index)) Selected?.Invoke(index); }
    /// 只改视觉，不广播。给"外部已经切好了，同步一下按钮"用。
    public void SelectSilent(int index) => Set(index);

    bool Set(int index)
    {
        if (index < 0 || index >= buttons.Length) return false;
        bool changed = index != CurrentIndex;
        if (!changed && buttons[index].Selected) return false;
    
        if (CurrentIndex >= 0) buttons[CurrentIndex].Deselect();
        CurrentIndex = index;

        buttons[index].Select();
        return true;
    }
}
