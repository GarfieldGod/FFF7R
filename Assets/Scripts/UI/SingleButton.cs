using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using Microsoft.Unity.VisualStudio.Editor;
using TMPro;
using UnityEngine;

public class SingleButton : NavButton
{
    [Header("SingleButton")]
    [SerializeField] private TMP_Text Text;
    [SerializeField] private RectTransform LCursor;
    [SerializeField] private RectTransform RCursor;
    [SerializeField] private CanvasGroup BgGroup;
    [SerializeField] private float animeDuration = 0.3f;
    [SerializeField] private float cursorMoveOffset = 10f;
    [SerializeField] private float BgMinAlpha = 0.5f;

    Sequence _seq;
    float _baseLX;
    float _baseRX;

    protected override void Reset()
    {
        base.Reset();
        _baseLX = LCursor.anchoredPosition.x;
        _baseRX = RCursor.anchoredPosition.x;
    }

    protected override void StartHoverEffect()
    {
        base.StartHoverEffect();
        PlayHoverFx();
    }

    protected override void StopHoverEffect()
    {
        base.StopHoverEffect();
         _seq?.Kill();
    }

    void PlayHoverFx()
    {
        _seq?.Kill();
        _seq = DOTween.Sequence();
        LCursor.anchoredPosition = new Vector2(_baseLX - cursorMoveOffset, LCursor.anchoredPosition.y);
        RCursor.anchoredPosition = new Vector2(_baseRX + cursorMoveOffset, RCursor.anchoredPosition.y);
        BgGroup.alpha = BgMinAlpha;

        _seq.Append(LCursor.DOAnchorPosX(_baseLX + cursorMoveOffset, animeDuration));
        _seq.Join(RCursor.DOAnchorPosX(_baseRX - cursorMoveOffset, animeDuration));
        _seq.Join(BgGroup.DOFade(1f, animeDuration));

        _seq.SetLoops(-1, LoopType.Yoyo);
        _seq.SetEase(Ease.InOutSine);
        _seq.SetLink(gameObject);
    }

    public void SetText(string text) => Text.text = text;
}
