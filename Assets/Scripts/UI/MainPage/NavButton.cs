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
    [SerializeField] private Image normalImage;
    [SerializeField] private bool hideNormalWhenSelected = false;

    [Header("点击特效")]
    [SerializeField] private CanvasGroup selectedEffect;
    [SerializeField] private float selectedEffectDuration = 0.5f;
    [SerializeField] private float selectedEffectMaxAlpha = 1f;
    [SerializeField] private float selectedEffectMinAlpha = 0f;

    [Header("悬浮特效")]
    [SerializeField] private CanvasGroup hoverEffect;
    [SerializeField] private bool hideHoverWhenSelected = false;
    [SerializeField] private float hoverEffectDuration = 0.5f;
    [SerializeField] private float hoverEffectMaxAlpha = 1f;
    [SerializeField] private float hoverEffectMinAlpha = 0f;

    [Header("点击文本特效")]
    [SerializeField] private TMP_Text text;
    [SerializeField] private float textColorDuration = 0.5f;
    [SerializeField] private Color textColorSelected = Color.black;
    [SerializeField] private Color textColorDeselected = Color.white;
    [SerializeField] private string textDeselected = string.Empty;
    [SerializeField] private string textSelected = string.Empty;

    [Header("模式")]
    [SerializeField] private NavButtonMode mode = NavButtonMode.NavButton;
    [SerializeField] private float momentaryHoldTime = 0.15f;  // 亮着的时间

    public event Action<NavButton> OnClick;

    private Coroutine _momentaryRoutine;
    private bool _selected = false;

    public void Awake()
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

    public void OnPointerEnter(PointerEventData pointer)
    {
        if (_selected && hideHoverWhenSelected) return;
        hoverEffect.SetAlpha(hoverEffectMaxAlpha, hoverEffectDuration);
    }

    public void OnPointerExit(PointerEventData pointer)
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