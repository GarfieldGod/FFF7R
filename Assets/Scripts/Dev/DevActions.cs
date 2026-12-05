// Assets/Scripts/Dev/DevActions.cs
using UnityEngine;
using UnityEngine.SceneManagement;

#if UNITY_EDITOR || DEVELOPMENT_BUILD

/// <summary>
/// 一屏通用条目：不该由任何具体组件负责的那些。
/// owner 传 DevPanel 自己，所以整个面板销毁时一起清掉。
/// </summary>
public static class DevActions
{
    public static void Register(object owner)
    {
        DevKit.AddValue(owner, "FPS",                 () => (1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime)).ToString("0"), "环境");
        DevKit.AddValue(owner, "timeScale",           () => Time.timeScale.ToString("0.##"), "环境");
        DevKit.AddValue(owner, "ScreenFader.IsBusy",  () => ScreenFader.IsBusy.ToString(), "环境");
        DevKit.AddValue(owner, "ScreenFader.Covered", () => ScreenFader.IsCovered.ToString(), "环境");
        DevKit.AddValue(owner, "OverlayStack.Open",   () => OverlayPageStack.IsOpen.ToString(), "环境");
        DevKit.AddValue(owner, "OverlayStack.Susp",   () => OverlayPageStack.IsSuspended.ToString(), "环境");
        DevKit.AddValue(owner, "当前卡组索引",         () => App.Save.CurrentDeckIndex.ToString(), "环境");

        DevKit.AddAction(owner, "开一局（当前卡组）", StartMatch, 1);
        DevKit.AddAction(owner, "重载当前场景",       ReloadScene, 2);
        DevKit.AddAction(owner, "退出 Play",         QuitPlay, 3);
    }

    public static void Unregister(object owner) => DevKit.RemoveAll(owner);

    /// <summary>
    /// 两路分叉。判据是「这个场景里有没有 MatchFlow 实例」——
    /// MatchFlow / MainMenuFlow / OverlayPageStack 都只在 LobbyScene 挂了一份，
    /// 直接在 GameScene 点 Play 时它们全都不存在。
    /// </summary>
    static void StartMatch()
    {
        int deck = App.Save.CurrentDeckIndex;

        // 有 Flow：走完整转场（黑幕 → 载入 GameScene → 卡组页 → 重抽）
        var flow = Object.FindObjectOfType<MatchFlow>();
        if (flow != null)
        {
            flow.EnterMatch(null);   // null = 用 GameHost 里的调试参数（棋盘尺寸 / 回合上限 / seed）
            return;
        }

        // 没有 Flow：直接把请求喂给 GameHost 的订阅，跳过卡组页与黑幕
        int count = App.Save.CardDeck(deck).Count;
        if (count != DeckRules.DECK_SIZE)
            Debug.LogWarning($"[DevKit] 卡组 {deck} 只有 {count} 张，GameHost.StartMatch 会静默拒绝开局");

        MatchRequest.StartMatch(null, deck);
    }

    static void ReloadScene()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;
        SceneManager.LoadScene(scene.buildIndex);
    }

    static void QuitPlay()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}

#endif
