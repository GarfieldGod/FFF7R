using System;
using System.Collections.Generic;
using UnityEngine;

public class OverlayPageStack : MonoBehaviour
{
    static OverlayPageStack _instance;
    [SerializeField] OverlayPage[] pages;
    [SerializeField] float fadeTime = 0.5f;

    readonly List<OverlayPage> _stack = new();
    readonly Dictionary<Type, OverlayPage> _byType = new();
    const int BaseOrder = 10;
    static bool _suspended;

    public static bool IsOpen => _instance != null && _instance._stack.Count > 0;
    public static bool IsSuspended => _suspended;
    public static OverlayPage Current => IsOpen ? _instance._stack[^1] : null;

    void Awake()
    {
        if (_instance != null && _instance != this)
            Debug.LogError("[OverlayPageStack] 场景里有多份页栈，后一个会覆盖前一个（每场景只留一份）");
        _instance = this;
        _byType.Clear();

        foreach (var p in pages)
        {
            if (p == null) continue;
            var t = p.GetType();

            if (_byType.ContainsKey(t))
                Debug.LogError($"[OverlayStack] {t.Name} 注册了多个实例，只保留第一个");
            else _byType[t] = p;

            p.SetVisible(false);
        }
    }

    void OnDestroy() { if (_instance == this) _instance = null; }

    public static T Open<T>(Action<T> init = null, bool immediately = false) where T : OverlayPage
    {
        if (_instance == null) return null;
        if (!immediately && ScreenFader.IsBusy) return null;

        if (!_instance._byType.TryGetValue(typeof(T), out var page))
        {
            Debug.LogError($"[OverlayStack] {typeof(T).Name} 未注册");
            return null;
        }
        Open(page, init == null ? null : () => init((T)page), immediately);
        return (T)page;
    }

    public static void Open(OverlayPage page, Action onCovered = null, bool immediately = false)
    {
        if (_instance == null) return;
        if (!immediately && ScreenFader.IsBusy) return;

        if (page == null || _instance._stack.Contains(page)) return;

        var prev = Current;
        _instance.Push(page);

        Action func = () => {
            onCovered?.Invoke();
            prev?.SetVisible(false);
            page.SetVisible(true);
        };

        if (immediately) func.Invoke();
        else ScreenFader.CoverUntil(func, () => page.IsReady, null, _instance.fadeTime);
    }

    public static void Close(object result = null, bool immediately = false)
    {
        
        if (!IsOpen || ScreenFader.IsBusy) return;
        var page = _instance._stack[^1];

        Action func = () => {
            _instance._stack.RemoveAt(_instance._stack.Count - 1);
            if (!_suspended) Current?.SetVisible(true);
            page.SetVisible(false);
            page.InvokeClosed(result);
        };

        if (immediately) func.Invoke();
        else ScreenFader.Cover(func, null, _instance.fadeTime);
    }

    public static void Back() { if (IsOpen) Current.OnBack(); }

    public static void Suspend() { if (_suspended) return; _suspended = true;  Current?.SetVisible(false); }
    public static void Resume()  { if (!_suspended) return; _suspended = false; Current?.SetVisible(true); }

    public void Push(OverlayPage page) { _stack.Add(page); ReorderStack(); }

    void ReorderStack()
    {
        for (int i = 0; i < _stack.Count; i++)
            _stack[i].SetSortingOrder(BaseOrder + i);
    }
}
