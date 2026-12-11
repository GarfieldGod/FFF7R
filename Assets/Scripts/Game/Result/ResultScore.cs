using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public class ResultScore : MonoBehaviour
{
    [SerializeField] private PowerNumDisplay _score;
    [SerializeField] private Image _numPulsFx;
    [SerializeField] private float pulseTimes = 2;
    [SerializeField] private float pulseScale = 1.5f;

    private Sequence _seq;
    private float pulseDuration = 1;

    public event Action OnScoreSet;

    void Awake()
    {
        pulseDuration = _score.animDuration / pulseTimes;
        _score.OnAnimeEnd += OnScoreOK;
        _score.OnValueChanged += OnValueTick;
    }

    void OnDestroy()
    {
        _score.OnAnimeEnd -= OnScoreOK;
        _score.OnValueChanged -= OnValueTick;
    }

    /// <summary>滚动中每跳一个数响一下；密度由 SfxBank 里 ScoreTick 的 cooldown 压住。</summary>
    void OnValueTick(int value) => AudioDirector.I?.ScoreTick();

    void Start() => _score.SetNumber(0, false);

    public Tween SetScore(int score)
    {
        PlayPulse();
        return _score.SetNumberAnimated(score);
    }

    public void OnScoreOK()
    {
        _seq?.Kill();
        _numPulsFx.SetAlpha(0f);
        OnScoreSet?.Invoke();
    }

    void PlayPulse()
    {
        var rt = _numPulsFx.rectTransform;
        rt.localScale = Vector3.one;
        _numPulsFx.SetAlpha(1f);

        _seq?.Kill();
        _seq = DOTween.Sequence()
            .Append(rt.DOScale(pulseScale, pulseDuration))
            .Join(_numPulsFx.DOFade(0f, pulseDuration))
            .SetLoops(-1, LoopType.Restart)
            .SetLink(gameObject);
    }

    public void ResetScore()
    {
        _seq?.Kill();
        _numPulsFx.rectTransform.localScale = Vector3.one;
        _numPulsFx.SetAlpha(0f);
        _score.SetNumber(0, false);
    }
}
