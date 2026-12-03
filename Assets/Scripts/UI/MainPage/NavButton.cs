using System;
using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public enum NavButtonMode
{
    NavButton,      // 选中态由外部管理
    SingleButton,   // 按下亮起，保持一段时间后自动恢复
}

public class NavButton : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    [Header("常态")]
    [SerializeField] protected Image normalImage;
    [SerializeField] protected bool hideNormalWhenSelected = false;

    [Header("点击特效")]
    [SerializeField] protected CanvasGroup selectedEffect;
    [SerializeField] protected float selectedEffectDuration = 0.5f;
    [SerializeField] protected float selectedEffectMaxAlpha = 1f;
    [SerializeField] protected float selectedEffectMinAlpha = 0f;

    [Header("悬浮特效")]
    [SerializeField] protected CanvasGroup hoverEffect;
    [SerializeField] protected bool hideHoverWhenSelected = false;
    [SerializeField] protected float hoverEffectDuration = 0.5f;
    [SerializeField] protected float hoverEffectMaxAlpha = 1f;
    [SerializeField] protected float hoverEffectMinAlpha = 0f;

    [Header("点击文本特效")]
    [SerializeField] protected TMP_Text text;
    [SerializeField] protected float textColorDuration = 0.5f;
    [SerializeField] protected Color textColorSelected = Color.black;
    [SerializeField] protected Color textColorDeselected = Color.white;
    [SerializeField] protected string textDeselected = string.Empty;
    [SerializeField] protected string textSelected = string.Empty;

    [Header("模式")]
    [SerializeField] protected NavButtonMode mode = NavButtonMode.NavButton;
    [SerializeField] protected float momentaryHoldTime = 0.15f;  // 亮着的时间

    public event Action<NavButton> OnClick;

    private Coroutine _momentaryRoutine;
    private bool _selected = false;

    public void Awake() => Reset();

    protected virtual void Reset()
    {
        if (selectedEffect != null) selectedEffect.alpha = selectedEffectMinAlpha;
        if (hoverEffect != null) hoverEffect.alpha = hoverEffectMinAlpha;
        if (text != null) text.color = textColorDeselected;
    }

    public void Select(bool animate = true)
    {
        _selected = true;
        if (normalImage != null && hideNormalWhenSelected) normalImage.SetAlpha(0, 0);
        selectedEffect.SetAlpha(selectedEffectMaxAlpha, animate ? selectedEffectDuration : 0);

        text.SetColor(textColorSelected, animate ? textColorDuration : 0);
        if (text != null && !string.IsNullOrEmpty(textSelected)) text.text = textSelected;

        if (hideHoverWhenSelected) hoverEffect.SetAlpha(0, 0);
    }

    public void Deselect(bool animate = true)
    {
        _selected = false;
        if (normalImage != null && hideNormalWhenSelected) normalImage.SetAlpha(1, 0);
        selectedEffect.SetAlpha(selectedEffectMinAlpha, animate ? selectedEffectDuration : 0);

        text.SetColor(textColorDeselected, animate ? textColorDuration : 0);
        if (text != null && !string.IsNullOrEmpty(textDeselected)) text.text = textDeselected;
    }

    public void OnPointerClick(PointerEventData pointer)
    {
        if (mode == NavButtonMode.SingleButton) {
            if (_momentaryRoutine != null) StopCoroutine(_momentaryRoutine);
            _momentaryRoutine = StartCoroutine(MomentaryRoutine());
        }
        OnClick?.Invoke(this);
    }

    public void OnPointerEnter(PointerEventData pointer) => StartHoverEffect();

    public void OnPointerExit(PointerEventData pointer) => StopHoverEffect();

    protected virtual void StartHoverEffect()
    {
        if (_selected && hideHoverWhenSelected) return;
        hoverEffect.SetAlpha(hoverEffectMaxAlpha, hoverEffectDuration);
    }

    protected virtual void StopHoverEffect()
    {
        hoverEffect.SetAlpha(hoverEffectMinAlpha, hoverEffectDuration);
    }

    IEnumerator MomentaryRoutine()
    {
        Select();
        yield return new WaitForSecondsRealtime(momentaryHoldTime);
        Deselect();
        _momentaryRoutine = null;
    }
}