using System;
using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class ScreenFader : MonoBehaviour
{
    const float BlockThreshold = 0.001f;

    static ScreenFader _instance;

    [SerializeField] Image mask;
    [SerializeField] [Tooltip("默认转换时间")] float defaultFadeTime = 0.15f;
    [SerializeField] [Tooltip("默认就绪超时")] float defaultReadyTimeout = 15f;
    [SerializeField] [Tooltip("起始黑幕")] bool startBlack;

    Tween _seq;
    Coroutine _coverCo;
    int _coverToken;

    public static bool Exists => _instance != null;
    public static bool IsBusy => _instance != null && (_instance._seq != null || _instance._coverCo != null);
    public static bool IsCovered => _instance != null && _instance.mask.color.a >= 1f - BlockThreshold;

    void Awake()
    {
        if (_instance != null && _instance != this)
            Debug.LogError("[ScreenFader] 场景里有多份黑幕，后一个会覆盖前一个（每场景只留一份）");
        _instance = this;

        if (mask == null) mask = GetComponent<Image>();
        SetAlpha(startBlack ? 1f : 0f);
        mask.raycastTarget = startBlack;
    }

    void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    // 「挡不挡点击」永远由 alpha 推导，不手工配对。
    // 这样任何一次 Kill / 中断都不会留下"透明但仍吃点击"的死状态。
    // 只在跨过阈值时真正赋值，未变化时 Graphic 不会标脏。
    void LateUpdate()
    {
        if (mask == null) return;
        mask.raycastTarget = mask.color.a > BlockThreshold;
    }

    public static void CoverUntil(Action action, Func<bool> ready, Action onComplete = null,
                                float duration = -1f, float timeout = -1f)
    {
        var f = _instance;
        if (f == null) { action?.Invoke(); onComplete?.Invoke(); return; }
        f.StartCover(action, ready, onComplete, f.ResolveDuration(duration),
                    timeout < 0f ? f.defaultReadyTimeout : timeout, 0f);
    }

    /// <summary>变黑（全程挡点击）</summary>
    public static Tween FadeIn(float duration = -1f, Action onDone = null)
    {        
        if (_instance == null) { onDone?.Invoke(); return null; }
        return _instance.DoFade(true, duration, onDone);
    }

    /// <summary>变亮，完全透明后才放开点击</summary>
    public static Tween FadeOut(float duration = -1f, Action onDone = null)
    {        
        if (_instance == null) { onDone?.Invoke(); return null; }
        return _instance.DoFade(false, duration, onDone);
    }

    /// <summary>立即切到全黑 / 全亮，不播动画</summary>
    public static void Cut(bool black)
    {
        if (_instance == null) return;
        _instance._coverToken++; // 让正在等的那条协程失效
        if (_instance._coverCo != null) { _instance.StopCoroutine(_instance._coverCo); _instance._coverCo = null; }
        _instance._seq?.Kill();
        _instance.SetAlpha(black ? 1f : 0f);
    }

    /// <summary>
    /// 黑入 → 执行 action → 亮出。给「遮住做一件同步的事」用（切页、重置状态）。
    /// action 在**全黑之后**执行；场景里没有黑幕时直接执行，并给一次警告。
    /// duration 传负数用 Inspector 的默认值，hold 是全黑停留时间。
    /// </summary>
    public static Sequence Cover(Action action, Action onComplete = null, float duration = -1f, float hold = 0f)
    {
        if (_instance == null)
        {
            Debug.LogWarning("[ScreenFader] 场景里没有黑幕，直接执行");
            action?.Invoke();
            onComplete?.Invoke();
            return null;
        }
        return _instance.DoCover(action, onComplete, duration, hold);
    }

    void SetAlpha(float a) => mask.SetAlpha(a);

    float ResolveDuration(float duration) => duration < 0f ? defaultFadeTime : duration;

    Tween DoFade(bool black, float duration, Action onDone)
    {
        float t = ResolveDuration(duration);
        _seq?.Kill();

        if (t <= 0f)
        {
            SetAlpha(black ? 1f : 0f);
            onDone?.Invoke();
            return null;
        }

        Tween tw = mask.DOFade(black ? 1f : 0f, t)
                       .SetEase(black ? Ease.InQuad : Ease.OutQuad)
                       .SetLink(gameObject);

        tw.OnComplete(() => { if (_seq == tw) _seq = null; onDone?.Invoke();});
        tw.OnKill(() => { if (_seq == tw) _seq = null; });

        _seq = tw;
        return tw;
    }

    // 固定时长转场
    Sequence DoCover(Action action, Action onComplete, float duration, float hold)
    {
        float t = ResolveDuration(duration);

        if (t <= 0f)
        {
            Cut(true);
            action?.Invoke();
            onComplete?.Invoke();
            Cut(false);
            return null;
        }

        _seq?.Kill();

        var seq = DOTween.Sequence().SetLink(gameObject);

        seq.Append(mask.DOFade(1f, t).SetEase(Ease.InQuad));
        if (hold > 0f) seq.AppendInterval(hold);
        seq.AppendCallback(() => action?.Invoke());
        seq.Append(mask.DOFade(0f, t).SetEase(Ease.OutQuad));

        seq.OnComplete(() => { if (_seq == seq) _seq = null; onComplete?.Invoke(); });
        seq.OnKill(() => { if (_seq == seq) _seq = null; });

        _seq = seq;
        return seq;
    }

    // 等待加载转场
    void StartCover(Action action, Func<bool> ready, Action onComplete, float t, float timeout, float hold)
    {
        if (_coverCo != null) StopCoroutine(_coverCo);
        _coverCo = StartCoroutine(
            CoverRoutine(++_coverToken, action, ready, onComplete, t, timeout, hold)
        );
    }

    IEnumerator CoverRoutine(int token, Action action, Func<bool> ready, Action onComplete,
                            float t, float timeout, float hold)
    {
        _seq?.Kill();
        yield return FadeTo(true, t);

        action?.Invoke(); 

        if (ready != null)
        {
            float deadline = Time.unscaledTime + timeout;
            while (!ready())
            {
                if (token != _coverToken) yield break;
                if (Time.unscaledTime >= deadline)
                {
                    Debug.LogWarning($"[ScreenFader] 等待就绪超时 {timeout:0.#}s，强制亮出");
                    break;
                }
                yield return null;
            }
        }

        if (hold > 0f) yield return new WaitForSeconds(hold);

        yield return FadeTo(false, t); 
        _coverCo = null;
        onComplete?.Invoke();
    }

    IEnumerator FadeTo(bool black, float t)
    {
        var tw = DoFade(black, t, null);
        if (tw == null) yield break;                       // t <= 0 已同步设好 alpha
        while (tw.IsActive()) yield return null;           // 不用 WaitForCompletion：被 Kill 会永久挂死
    }

    public static IEnumerator WaitUntil(Func<bool> ready, float timeout = -1f)
    {
        if (ready == null) yield break;
        float deadline = Time.unscaledTime + (timeout < 0f ? 10f : timeout);
        while (!ready() && Time.unscaledTime < deadline) yield return null;
    }
}
