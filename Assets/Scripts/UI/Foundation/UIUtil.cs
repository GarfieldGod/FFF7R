using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class UIUtils
{
    public static void SetAlpha(this Image target, float a, float duration = 0)
    {
        if (target == null) return;

        if (duration > 0) { target.DOKill(); target.DOFade(a, duration).SetLink(target.gameObject); }
        else
        {
            // 立即赋值必须同时杀掉在跑的补间：否则上一次 DOFade 会在下一帧把它顶回去
            // （结算面板「重置了又自己淡回来」就是这么来的）
            target.DOKill();
            var c = target.color;
            c.a = a;
            target.color = c;
        }
    }

    public static void SetAlpha(this TMP_Text target, float a, float duration = 0)
    {
        if (target == null) return;

        if (duration > 0) { target.DOKill(); target.DOFade(a, duration).SetLink(target.gameObject); }
        else { target.DOKill(); target.alpha = a; }
    }

    public static void SetAlpha(this CanvasGroup target, float a, float duration = 0)
    {
        if (target == null) return;

        if (duration > 0) { target.DOKill(); target.DOFade(a, duration).SetLink(target.gameObject); }
        else { target.DOKill(); target.alpha = a; }
    }

    public static void SetColor(this TMP_Text target, Color targetColor, float duration = 0)
    {
        if (target == null) return;

        if (duration > 0) { target.DOKill(); target.DOColor(targetColor, duration).SetLink(target.gameObject); }
        else target.color = targetColor;
    }

    public static void SetColor(this Image target, Color targetColor, float duration = 0)
    {
        if (target == null) return;

        if (duration > 0) { target.DOKill(); target.DOColor(targetColor, duration).SetLink(target.gameObject); }
        else target.color = targetColor;
    }

    public static void SetAnchorPos(this RectTransform target, Vector2 targetPos, float duration = 0)
    {
        if (target == null) return;

        if (duration > 0) { target.DOKill(); target.DOAnchorPos(targetPos, duration).SetLink(target.gameObject); }
        else target.anchoredPosition = targetPos;
    }

    const string LEVEL_NODE_ICON_PREFIX = "U_Icon_Minigame_Rank";
    const string LEVEL_NODE_ICON_AVAILABLE_SUFFIX = "_00";
    const string LEVEL_NODE_ICON_FINISHED_SUFFIX = "_01";

    public static string LevelToIcon(int level, MapNodeState state = MapNodeState.Available)
    {
        if (level <= 0 || level > Defs.MaxLevel) return null;
        return LEVEL_NODE_ICON_PREFIX +
            level.ToString() +
            (state == MapNodeState.Available ? LEVEL_NODE_ICON_AVAILABLE_SUFFIX : LEVEL_NODE_ICON_FINISHED_SUFFIX);
    }

    public static void SetInteractable(this CanvasGroup target, bool active)
    {
        if (target == null) return;

        target.blocksRaycasts = active;
        target.interactable = active;
    }

    public static void SetVisibility(this UIPanel target, bool active, bool immediate = false)
    {
        if (target == null) return;

        if (active) target.Show(immediate);
        else target.Hide(immediate);
    }

    public static Color WithAlpha(this Color c, float a) => new Color(c.r, c.g, c.b, a);
}