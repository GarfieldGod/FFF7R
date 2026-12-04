using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public class PageSwitcher : MonoBehaviour
{
    [Header("设置")]
    [SerializeField] private int defaultPageIndex = 0;

    [Header("黑幕切换")]
    [SerializeField] private bool useBlackMask = false;
    [SerializeField] private Image blackMask;
    [SerializeField] private float maskFadeTime = 0.15f;

    [Header("浅入浅出切换")]
    [SerializeField] private UIPanel[] pages;
    [SerializeField] [Tooltip("该设置会覆盖所有被管理的页面")]private float pageFadeTime = 0.2f;
    [SerializeField] private bool pageSwitchMix = false;
    [SerializeField] float yOffset = 50;

    private int _index = -1;
    private Sequence _seq;

    public event Action<int, int> OnSwitchComplete;

    void Awake()
    {
        if (pages != null)
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].fadeTime = pageFadeTime;
            }

        if (blackMask != null)
        {
            UIUtils.SetAlpha(blackMask, 0f);
            blackMask.raycastTarget = false;
        }
    }

    void Start() => SwitchToPage(defaultPageIndex, false);

    public void SwitchToPage(int index, bool animate = true)
    {
        if (pages == null || index < 0 || index >= pages.Length) return;
        if (index == _index) return;

        if (!useBlackMask)
            DoSwitch(index, animate);
        else
            DoBlackMaskSwitch(index, animate);
    }

    void DoBlackMaskSwitch(int index, bool animate = true)
    {
        if (blackMask == null) { DoSwitch(index, animate); return; }

        // 无动画 / 首次进入 → 直接硬切，交给 DoSwitch
        if (!animate || _index < 0)
        {
            DoSwitch(index, false);
            return;
        }

        // 黑幕模式：_index 保持旧值，等全黑那一帧再交给 DoSwitch 更新
        int target = index;

        _seq?.Kill();
        UIUtils.SetAlpha(blackMask, 0f);
        blackMask.raycastTarget = false;

        _seq = DOTween.Sequence().SetLink(gameObject);

        _seq.Append(blackMask.DOFade(1f, maskFadeTime).SetEase(Ease.InQuad));
        _seq.AppendCallback(() => DoSwitch(target, false));      // ← 硬切，不播自带动画
        _seq.Append(blackMask.DOFade(0f, maskFadeTime).SetEase(Ease.OutQuad));

        _seq.OnStart(() => blackMask.raycastTarget = true);
        _seq.OnComplete(() => { blackMask.raycastTarget = false; _seq = null; });
    }

    void DoSwitch(int index, bool animate)
    {
        var prev = _index >= 0 ? pages[_index] : null;
        var next = pages[index];

        if (!animate || prev == null)
        {
            prev?.Hide(true);
            next.Show(true);
        }
        else
        {
            prev.hiddenOffset = new Vector2(0f,  yOffset);
            next.hiddenOffset = new Vector2(0f, -yOffset);

            var t = prev.Hide();
            if (pageSwitchMix) { next.Show(); }
            else if (t != null)
            {
                int target = index;
                t.OnComplete(() => { if (_index == target) next.Show(); });
            }
            else next.Show();
        }

        int old = _index;
        _index = index;
        OnSwitchComplete?.Invoke(old, index);
    }
}
