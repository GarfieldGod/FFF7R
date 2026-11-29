using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class UIUtils
{
    public static void SetAlpha(this Image target, float a, float duration = 0)
    {
        if (target == null) return;

        if (duration > 0) { target.DOKill(); target.DOFade(a, duration); }
        else
        {
            var c = target.color;
            c.a = a;
            target.color = c;
        }
    }

    public static void SetAlpha(this TMP_Text target, float a, float duration = 0)
    {
        if (target == null) return;

        if (duration > 0) { target.DOKill(); target.DOFade(a, duration); }
        else target.alpha = a;
    }

    public static void SetAlpha(this CanvasGroup target, float a, float duration = 0)
    {
        if (target == null) return;

        if (duration > 0) { target.DOKill(); target.DOFade(a, duration); }
        else target.alpha = a;
    }

    public static void SetColor(this TMP_Text target, Color targetColor, float duration = 0)
    {
        if (target == null) return;

        if (duration > 0) { target.DOKill(); target.DOColor(targetColor, duration); }
        else target.color = targetColor;
    }

    public static void SetColor(this Image target, Color targetColor, float duration = 0)
    {
        if (target == null) return;

        if (duration > 0) { target.DOKill(); target.DOColor(targetColor, duration); }
        else target.color = targetColor;
    }
}
