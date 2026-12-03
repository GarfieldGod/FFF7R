using System;
using DG.Tweening;
using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public class UIPanel : MonoBehaviour
{
    [Header("淡入淡出")]
    [SerializeField] protected bool startVisible; // 起始是否可见
    [SerializeField] protected float fadeTime = 0.2f;
    [SerializeField] protected Vector2 hiddenOffset;

    public bool IsVisible { get; private set; }
    public event Action<bool> Changed;

    protected virtual RectTransform Body => (RectTransform)transform;

    CanvasGroup _group;
    Vector2 _basePos;
    Sequence _seq;
    bool _ready = false;

    protected virtual void Awake()
    {
        if (_group == null) _group = GetComponent<CanvasGroup>();
        _basePos = Body.anchoredPosition;

        Apply(startVisible, true);
        _ready = true;
    }

    public void Show(bool immediate = false) => Apply(true, immediate);
    public void Hide(bool immediate = false) => Apply(false, immediate);

    void Apply(bool show, bool immediate)
    {
        IsVisible = show;
        _group.blocksRaycasts = show;
        _group.interactable = show;

        _seq?.Kill();
        float t = immediate ? 0f : fadeTime;

        if (t <= 0f)
        {
            _group.alpha = show ? 1f : 0f;
            if (hiddenOffset != Vector2.zero)
                Body.anchoredPosition = show ? _basePos : _basePos + hiddenOffset;
        }
        else
        {
            _seq = DOTween.Sequence().SetLink(gameObject);
            _seq.Join(_group.DOFade(show ? 1f : 0f, t));
            if (hiddenOffset != Vector2.zero)
                _seq.Join(Body.DOAnchorPos(show ? _basePos : _basePos + hiddenOffset, t));
        }

        if (_ready)
        {
            Changed?.Invoke(show);
            if (show) OnShown(); else OnHidden();
        }
    }

    protected virtual void OnShown() { }
    protected virtual void OnHidden() { }

    public void Rebase() { _basePos = Body.anchoredPosition; }
}
