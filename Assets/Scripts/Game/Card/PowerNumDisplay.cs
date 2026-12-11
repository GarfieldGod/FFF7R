using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public class PowerNumDisplay : MonoBehaviour
{
    [SerializeField] private int testValue = -1;
    [Header("0~9 精灵数组，顺序 0,1,2,3...9")]
    public Sprite[] digitSprites;
    [Header("数字的大小")]
    public List<float> digitSizeList = new List<float>() { 55, 45, 35};
    public float digitHeightRate = 1.6f;
    public float digitOffset = 0;

    [Header("数字之间的间距")]
    public float spacing = 0;

    public float animDuration = 2f;
    public Ease animEase = Ease.OutQuad;
    public event Action OnAnimeEnd;

    /// <summary>滚动动画中整数位每变一次触发（不含直接 SetNumber 的瞬时值）。结算的数字跳动音靠它。</summary>
    public event Action<int> OnValueChanged;

    readonly List<Image> _digits = new List<Image>();
    int   _layoutCount = -1;
    int   _target;
    float _shown;
    Tween _tween;

    public Tween SetNumberAnimated(int value)
    {
        SetNumber(value, true);
        return (_tween != null && _tween.IsActive()) ? _tween : null;
    }

    public void SetNumber(int value, bool animate = false)
    {
        _tween?.Kill();                      // 旧动画直接扔掉
        _target = value;

        if (!animate || !isActiveAndEnabled || Mathf.Approximately(_shown, value))
        {
            _shown = value;
            Render(value);
            return;
        }

        _tween = DOTween.To(
            () => _shown, // 起点 = 当前显示值
            x =>
            {
                int prev = Mathf.RoundToInt(_shown);
                _shown = x;
                int now = Mathf.RoundToInt(x);
                if (now != prev) OnValueChanged?.Invoke(now);
                Render(now);
            },
            (float)value, // 终点
            animDuration
        ).SetEase(animEase).SetLink(gameObject).OnComplete(() => OnAnimeEnd?.Invoke());
    }

    void Render(int value)
    {
        if (value < 0) value = 0;
        string s = Mathf.Abs(value).ToString();
        EnsureLayout(s.Length);

        for (int i = 0; i < s.Length; i++)
        {
            int idx = s[i] - '0';
            if (idx < 0 || idx >= digitSprites.Length) continue;
            _digits[i].sprite  = digitSprites[idx];
            _digits[i].enabled = true;
        }
        for (int i = s.Length; i < _digits.Count; i++) _digits[i].enabled = false;
    }

    void EnsureLayout(int count)
    {
        if (count == _layoutCount) return;
        _layoutCount = count;

        float digitSize = digitSizeList[Mathf.Min(count, digitSizeList.Count) - 1];
        float startX    = -(count - 1) * (digitSize + spacing) / 2f + digitOffset;

        // 确保足够
        while (_digits.Count < count)
        {
            var go = new GameObject($"Digit_{_digits.Count}", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _digits.Add(go.AddComponent<Image>());
        }

        // 调整布局
        for (int i = 0; i < count; i++)
        {
            var rt = _digits[i].rectTransform;
            rt.sizeDelta        = new Vector2(digitSize, digitSize * digitHeightRate);
            rt.anchoredPosition = new Vector2(startX + i * (digitSize + spacing), 0f);
            _digits[i].enabled  = true;
        }
    }

    private void Update()
    {
        if (testValue != -1 && testValue != _target) SetNumber(testValue);
    }
}
