using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneFlow : MonoBehaviour
{
    [SerializeField] LobbyFlow lobbyFlow;  // Canvas_MainMenu + Canvas_MainPage
    [SerializeField] string gameSceneName = "GameScene";
    [SerializeField] float fadeTime = 0.3f;
    [SerializeField] MapPage mapPage;

    bool _busy;
    Coroutine _coEnter;
    Coroutine _coExit;

    void Awake()
    {
        mapPage.OnMatchRequested += EnterMatch;
    }

    void OnDestroy()
    {
        mapPage.OnMatchRequested -= EnterMatch;
        if (_coEnter != null) StopCoroutine(_coEnter);
        if (_coExit != null) StopCoroutine(_coExit);
    }

    public void EnterMatch(MatchDef match)
    {
        if (_busy) return;
        _coEnter = StartCoroutine(EnterRoutine(match));
    }

    IEnumerator EnterRoutine(MatchDef match)
    {
        _busy = true;
        MatchRequest.Set(match);

        var fadeIn = ScreenFader.FadeIn(fadeTime);
        if (fadeIn != null) yield return fadeIn.WaitForCompletion();

        var op = SceneManager.LoadSceneAsync(gameSceneName, LoadSceneMode.Additive);
        while (!op.isDone) yield return null;

        // ★ 关键：让新场景成为 active，否则运行时 Instantiate 的对象会落进 LobbyScene
        var scene = SceneManager.GetSceneByName(gameSceneName);
        if (scene.IsValid()) SceneManager.SetActiveScene(scene);

        lobbyFlow.HideLobby();
        var fadeOut = ScreenFader.FadeOut(fadeTime);
        if (fadeOut != null) yield return fadeOut.WaitForCompletion();
        _busy = false;
    }

    public void ExitMatch()
    {
        if (_busy) return;
        _coExit = StartCoroutine(ExitRoutine());
    }

    IEnumerator ExitRoutine()
    {
        _busy = true;
        var fadeIn = ScreenFader.FadeIn(fadeTime);
        if (fadeIn != null) yield return fadeIn.WaitForCompletion();

        var op = SceneManager.UnloadSceneAsync(gameSceneName);
        while (op != null && !op.isDone) yield return null;

        var scene = SceneManager.GetSceneByName("LobbyScene");
        SceneManager.SetActiveScene(scene);

        lobbyFlow.ShowMainPage();

        var fadeOut = ScreenFader.FadeOut(fadeTime);
        if (fadeOut != null) yield return fadeOut.WaitForCompletion();
        _busy = false;
    }
}
