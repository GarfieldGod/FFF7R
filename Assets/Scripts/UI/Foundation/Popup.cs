using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using FFF7R.Localization;

public class Popup : UIPanel
{
    static Popup _instance;

    [SerializeField] TriggerButton[] buttons;
    [SerializeField] TMP_Text popupText;

    private List<Action> _actions;
    public int ButtonCount => buttons.Length;
    public static bool Visible => _instance != null && _instance.IsVisible;

    public static void ShowKey(string tipKey, List<(string textKey, Action func)> buttons)
    {
        if (_instance == null) { Debug.LogWarning("[Popup] 未找到实例"); return; }

        var list = new List<(string, Action)>(buttons.Count);
        foreach (var b in buttons) list.Add((Loc.T(b.textKey), b.func));
        _instance.DoShow(Loc.T(tipKey), list);
    }

    public static void ShowTipKey(string tipKey, string okKey = "ui.common.ok", Action onOk = null)
        => ShowTip(Loc.T(tipKey), Loc.T(okKey), onOk);

    public static void ShowConfirmKey(string tipKey, Action onYes, Action onNo = null,
                                      string yesKey = "ui.common.ok", string noKey = "ui.common.cancel")
        => ShowConfirm(Loc.T(tipKey), onYes, onNo, Loc.T(yesKey), Loc.T(noKey));

    public static void Show(string tip, List<(string text, Action func)> buttonContext)
    {
        if (_instance == null) { Debug.LogWarning("[Popup] 未找到实例"); return; }
        _instance.DoShow(tip, buttonContext);
    }

    public static void ShowTip(string tip, string ok = "确定", Action onOk = null)
    {
        if (_instance == null) { Debug.LogWarning("[Popup] 未找到实例"); return; }
        _instance.DoShow(tip, new List<(string, Action)> { (ok, onOk) });
    }

    public static void ShowConfirm(string tip, Action onYes, Action onNo = null,
                                   string yes = "确定", string no = "取消")
    {
        if (_instance == null) { Debug.LogWarning("[Popup] 未找到实例"); return; }
        _instance.DoShow(tip, new List<(string, Action)> { (yes, onYes), (no, onNo) });
    }

    protected override void Awake()
    {
        base.Awake();

        if (_instance != null && _instance != this)
            Debug.LogError("[Popup] 场景里有多个 Popup，后一个会覆盖前一个");
        _instance = this;

        for (int i = 0; i < ButtonCount; i++)
        {
            int idx = i;
            buttons[i].OnClick += _ => OnButtonClick(idx);
        }

        Hide(true);
    }

    void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    void OnButtonClick(int index)
    {
        Action cb = (_actions != null && index < _actions.Count) ? _actions[index] : null;

        _actions = null;
        Hide(true);

        cb?.Invoke();
    }

    public void DoShow(string tip, List<(string text, Action func)> buttonContext)
    {
        if (buttonContext == null || buttonContext.Count > ButtonCount)
        {
            Debug.LogError("buttonContext is null or too long");
            return;
        }

        popupText.text = tip;
        _actions = buttonContext.ConvertAll(x => x.func);
        for (int i = 0; i < ButtonCount; i++)
        {
            bool isActive = i < buttonContext.Count;
            buttons[i].gameObject.SetActive(isActive);
            if (isActive)
            {
                buttons[i].SetText(buttonContext[i].text);
            }
        }

        Show(true);
    }
}