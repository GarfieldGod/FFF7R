using System;
using DG.Tweening;
using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public class UIPanel : MonoBehaviour
{
    [Header("淡入淡出")]
    [SerializeField] protected bool startVisible; // 起始是否可见
    [SerializeField] public float fadeTime = 0.2f;
    [SerializeField] public Vector2 hiddenOffset;

    public bool IsVisible { get; private set; }
    public event Action<bool> Changed;

    protected virtual RectTransform Body => (RectTransform)transform;

    protected CanvasGroup _group;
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

    public Tween Show(bool immediate = false) => Apply(true, immediate);
    public Tween Hide(bool immediate = false) => Apply(false, immediate);

    Tween Apply(bool show, bool immediate)
    {
        IsVisible = show;
        _group.blocksRaycasts = show;
        _group.interactable = show;

        _seq?.Kill();
        _seq = null;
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

        return _seq;
    }

    protected virtual void OnShown() { }
    protected virtual void OnHidden() { }

    public void Rebase() { _basePos = Body.anchoredPosition; }
}
