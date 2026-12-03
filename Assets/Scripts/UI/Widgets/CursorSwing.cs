using DG.Tweening;
using UnityEngine;

/// <summary>
/// hover 时左右游标反向摆动 + 背景呼吸。纯装饰，挂在任意 UIButton 旁边。
/// 原 SingleButton 的内嵌逻辑搬到这里，按钮本体不再知道游标的存在。
/// </summary>
[RequireComponent(typeof(UIButton))]
public class CursorSwing : MonoBehaviour
{
    [SerializeField] RectTransform leftCursor;
    [SerializeField] RectTransform rightCursor;
    [SerializeField] CanvasGroup background;

    [Tooltip("单程时长")]
    [SerializeField] float duration = 1f;
    [Tooltip("游标向两侧摆开的距离")]
    [SerializeField] float offset = 5f;
    [Tooltip("背景呼吸的最低透明度")]
    [SerializeField, Range(0f, 1f)] float backgroundMinAlpha = 0.5f;

    UIButton _button;
    Sequence _seq;
    float _leftX, _rightX, _bgAlpha;

    void Awake()
    {
        _button = GetComponent<UIButton>();
        if (leftCursor != null) _leftX = leftCursor.anchoredPosition.x;
        if (rightCursor != null) _rightX = rightCursor.anchoredPosition.x;
        if (background != null) _bgAlpha = background.alpha;
    }

    void OnEnable() => _button.HoverChanged += OnHover;

    void OnDisable()
    {
        if (_button != null) _button.HoverChanged -= OnHover;
        _seq?.Kill();
        _seq = null;
        ResetVisual();          // 关掉再打开不能停在半路
    }

    void OnHover(bool on)
    {
        _seq?.Kill();
        _seq = null;

        if (!on) { ResetVisual(); return; }

        // 先收到内侧，再向外摆开，yoyo 循环
        SetX(leftCursor, _leftX - offset);
        SetX(rightCursor, _rightX + offset);
        if (background != null) background.alpha = backgroundMinAlpha;

        _seq = DOTween.Sequence().SetLink(gameObject);
        if (leftCursor != null) _seq.Join(leftCursor.DOAnchorPosX(_leftX + offset, duration));
        if (rightCursor != null) _seq.Join(rightCursor.DOAnchorPosX(_rightX - offset, duration));
        if (background != null) _seq.Join(background.DOFade(1f, duration));
        _seq.SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine);
    }

    void ResetVisual()
    {
        SetX(leftCursor, _leftX);
        SetX(rightCursor, _rightX);
        if (background != null) background.alpha = _bgAlpha;
    }

    static void SetX(RectTransform rt, float x)
    {
        if (rt == null) return;
        rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
    }
}
