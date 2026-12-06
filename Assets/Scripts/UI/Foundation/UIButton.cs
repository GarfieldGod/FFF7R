using TMPro;
using UnityEngine;
using UnityEngine.UI;
using FFF7R.Localization;

public abstract class UIButton : UIInteractable
{
    [Header("常态")]
    [SerializeField] protected Image normalImage;
    [SerializeField] protected bool hideNormalWhenSelected;

    [Header("选中特效")]
    [SerializeField] protected CanvasGroup selectedEffect;
    [SerializeField] protected float selectedEffectDuration = 0.5f;
    [SerializeField] protected float selectedEffectMaxAlpha = 1f;
    [SerializeField] protected float selectedEffectMinAlpha;

    [Header("悬浮特效")]
    [SerializeField] protected CanvasGroup hoverEffect;
    [SerializeField] protected bool hideHoverWhenSelected;
    [SerializeField] protected float hoverEffectDuration = 0.5f;
    [SerializeField] protected float hoverEffectMaxAlpha = 1f;
    [SerializeField] protected float hoverEffectMinAlpha;

    [Header("文字")]
    [SerializeField] protected TMP_Text text;
    [SerializeField] protected float textColorDuration = 0.5f;
    [SerializeField] protected Color textColorSelected = Color.black;
    [SerializeField] protected Color textColorDeselected = Color.white;
    [Tooltip("可选文本表 key, 不能直接填内容")] [SerializeField] protected string textDeselected = string.Empty;
    [Tooltip("可选文本表 key, 不能直接填内容")] [SerializeField] protected string textSelected = string.Empty;

    public bool Selected => _selected;

    protected bool _selected;
    bool _ready;

    protected virtual bool ShouldBeLit => _selected;

    protected void Awake()
    {
        Refresh(false, true);
        _ready = true;
    }

    public virtual void Select(bool animate = true)
    {
        if (_selected) return;
        _selected = true;
        if (_ready) Refresh(animate, true);
    }

    public virtual void Deselect(bool animate = true)
    {
        if (!_selected) return;
        _selected = false;
        if (_ready) Refresh(animate, true);
        if (Hovered) OnHover(true);
    }

    /// 把当前状态画出来。无幂等检查、不改 _selected，调用方负责。
    protected void Refresh(bool animate, bool withText)
    {
        bool on = ShouldBeLit;
        float t = animate ? selectedEffectDuration : 0f;

        if (normalImage != null && hideNormalWhenSelected)
            normalImage.SetAlpha(on ? 0f : 1f, 0f);

        if (selectedEffect != null)
            selectedEffect.SetAlpha(on ? selectedEffectMaxAlpha : selectedEffectMinAlpha, t);

        if (on && hideHoverWhenSelected && hoverEffect != null)
            hoverEffect.SetAlpha(0f, 0f);

        if (!withText || text == null) return;
        text.SetColor(on ? textColorSelected : textColorDeselected, animate ? textColorDuration : 0f);
        var s = on ? textSelected : textDeselected;
        if (!string.IsNullOrEmpty(s) && Loc.IsLoaded) text.text = Loc.T(s);
    }

    protected override void OnHover(bool on)
    {
        if (hoverEffect == null) return;
        if (on && hideHoverWhenSelected && ShouldBeLit) return;
        hoverEffect.SetAlpha(on ? hoverEffectMaxAlpha : hoverEffectMinAlpha, hoverEffectDuration);
    }

    public void SetText(string value) { if (text != null) text.text = value; }
}
