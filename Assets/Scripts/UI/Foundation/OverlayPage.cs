using System;
using UnityEngine;

[RequireComponent(typeof(Canvas))]
public abstract class OverlayPage : MonoBehaviour
{
    Canvas _canvas;
    Canvas Canvas
    {
        get
        {
            if (_canvas == null) _canvas = GetComponent<Canvas>();
            return _canvas;
        }
    }

    public virtual bool IsReady => true;
    public bool Visible => Canvas != null && Canvas.enabled;

    public void SetVisible(bool on)
    {
        if (on == Visible) return;
        Canvas.enabled = on;
        if (on) OnShown(); else OnHidden();
    }

    public void SetSortingOrder(int order) => Canvas.sortingOrder = order;

    protected virtual void OnShown() { }
    protected virtual void OnHidden() { }

    public virtual void OnBack() => OverlayPageStack.Close();

    internal virtual void InvokeClosed(object result = null) { }   // 无返回值的页不用管
}

public abstract class OverlayPage<TResult> : OverlayPage
{
    public Action<TResult> Closed;

    internal override void InvokeClosed(object result)
    {
        var cb = Closed;
        Closed = null;
        cb?.Invoke(result is TResult typed ? typed : default);
    }
}
