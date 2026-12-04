using System;
using DG.Tweening;
using UnityEngine;

public class PageSwitcher : MonoBehaviour
{
    [Header("设置")]
    [SerializeField] private int defaultPageIndex = 0;

    [Header("黑幕切换")]
    [SerializeField] private bool useBlackMask = false;
    [SerializeField] private float maskFadeTime = 0.15f;

    [Header("浅入浅出切换")]
    [SerializeField] private UIPanel[] pages;
    [SerializeField] [Tooltip("该设置会覆盖所有被管理的页面")] private float pageFadeTime = 0.2f;
    [SerializeField] private bool pageSwitchMix = false;
    [SerializeField] float yOffset = 50;

    private int _index = -1;

    public event Action<int, int> OnSwitchComplete;

    void Awake()
    {
        if (pages != null)
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].fadeTime = pageFadeTime;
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
        // 无动画 / 首次进入 硬切
        if (!animate || _index < 0)
        {
            DoSwitch(index, false);
            return;
        }

        // _index 保持旧值，等全黑那一帧再交给 DoSwitch 更新
        int target = index;
        ScreenFader.Cover(() => DoSwitch(target, false), null, maskFadeTime);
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
