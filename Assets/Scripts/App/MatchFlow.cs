using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MatchFlow : MonoBehaviour
{
    [SerializeField] MainMenuFlow mainMenu;
    [SerializeField] string gameSceneName = "GameScene";
    [SerializeField] string lobbySceneName = "LobbyScene";
    [SerializeField] float fadeTime = 0.3f;
    [SerializeField] MapPage mapPage;

    bool _busy;
    Coroutine _coEnter;
    Coroutine _coExit;
    MatchDef _pending;

    void Awake()
    {
        mapPage.OnMatchRequested += EnterMatch;
        MatchRequest.DeckConfirmed += StartMatch;
        MatchRequest.Cancelled += CancelMatch;
        MatchRequest.Quit += QuitMatch;
    }

    void OnDestroy()
    {
        mapPage.OnMatchRequested -= EnterMatch;
        MatchRequest.DeckConfirmed -= StartMatch;
        MatchRequest.Cancelled -= CancelMatch;
        MatchRequest.Quit -= QuitMatch;

        if (_coEnter != null) StopCoroutine(_coEnter);
        if (_coExit != null) StopCoroutine(_coExit);
    }

    public void EnterMatch(MatchDef match)
    {
        if (_busy) return;
        _pending = match;
        _coEnter = StartCoroutine(EnterRoutine());
    }

    IEnumerator EnterRoutine()
    {
        _busy = true;
        yield return FadeIn();

        var op = SceneManager.LoadSceneAsync(gameSceneName, LoadSceneMode.Additive);
        while (!op.isDone) yield return null;

        // ★ 关键：让新场景成为 active，否则运行时 Instantiate 的对象会落进 LobbyScene
        var scene = SceneManager.GetSceneByName(gameSceneName);
        if (scene.IsValid()) SceneManager.SetActiveScene(scene);

        mainMenu.Hide();
        var page = OverlayPageStack.Open<CardDeckPage>(p => {
            p.BeginSelect(App.Save.CurrentDeckIndex);
            p.ShowStartButton();
            p.Closed = (i) => p.HideStartButton();
        }, true);
        yield return ScreenFader.WaitUntil(() => page.IsReady, 8f);

        yield return FadeOut();
        _busy = false;
    }

    public void StartMatch()
    {
        if (_busy) return;
        _coEnter = StartCoroutine(StartMatchRoutine());
    }

    IEnumerator StartMatchRoutine()
    {
        _busy = true;
        yield return FadeIn();

        OverlayPageStack.Suspend();
        OverlayPageStack.Close(null, true);
        MatchRequest.StartMatch(_pending, App.Save.CurrentDeckIndex);
        _pending = null; // 用掉就清

        yield return FadeOut();
        _busy = false;
    }

    public void ExitMatch(bool cancel = false)
    {
        if (_busy) return;

        // 离开对局清理bgm
        BgmPlayer.I?.Stop(fadeTime);

        _coExit = StartCoroutine(ExitRoutine(cancel));
    }

    IEnumerator ExitRoutine(bool closePage)
    {
        _busy = true;
        yield return FadeIn();

        if (closePage) OverlayPageStack.Close(null, true);

        var op = SceneManager.UnloadSceneAsync(gameSceneName);
        while (op != null && !op.isDone) yield return null;

        var scene = SceneManager.GetSceneByName(lobbySceneName);
        SceneManager.SetActiveScene(scene);

        mainMenu.Show();
        OverlayPageStack.Resume();

        yield return FadeOut();
        _busy = false;
    }

    public void CancelMatch()
    {
        if (_busy) return;
        _pending = null;
        ExitMatch(true);
    }

    public void QuitMatch()
    {
        if (_busy) return;
        _pending = null;
        ExitMatch(false);
    }

    IEnumerator FadeIn()
    {
        var t = ScreenFader.FadeIn(fadeTime);
        if (t == null) yield break;
        while (t.IsActive()) yield return null;
    }

    IEnumerator FadeOut()
    {
        var t = ScreenFader.FadeOut(fadeTime);
        if (t == null) yield break;
        while (t.IsActive()) yield return null;
    }
}
