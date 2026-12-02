using System.Collections;
using DG.Tweening;
using FFF7R.Adapter;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SceneFlow : MonoBehaviour
{
    [SerializeField] Image fadeMask;              // sortingOrder = 2 那张
    [SerializeField] GameObject[] lobbyCanvases;  // Canvas_MainMenu + Canvas_MainPage
    [SerializeField] string gameSceneName = "GameScene";
    [SerializeField] float fadeTime = 0.3f;
    [SerializeField] MapPage mapPage;

    bool _busy;
    Coroutine _co;

    void Awake()
    {
        mapPage.OnMatchRequested += EnterMatch;
    }

    void OnDestroy()
    {
        mapPage.OnMatchRequested -= EnterMatch;
        if (_co != null) StopCoroutine(_co);
    }

    public void EnterMatch(MatchDef match)
    {
        if (_busy) return;
        _co = StartCoroutine(EnterRoutine(match));
    }

    IEnumerator EnterRoutine(MatchDef match)
    {
        _busy = true;
        MatchRequest.Set(match);

        fadeMask.raycastTarget = true;
        yield return fadeMask.DOFade(1f, fadeTime).WaitForCompletion();

        var op = SceneManager.LoadSceneAsync(gameSceneName, LoadSceneMode.Additive);
        while (!op.isDone) yield return null;

        // ★ 关键：让新场景成为 active，否则运行时 Instantiate 的对象会落进 LobbyScene
        var scene = SceneManager.GetSceneByName(gameSceneName);
        if (scene.IsValid()) {
            SceneManager.SetActiveScene(scene);
        }

        foreach (var c in lobbyCanvases) c.gameObject.SetActive(false);   // 关掉大厅 UI
        yield return fadeMask.DOFade(0f, fadeTime).WaitForCompletion();
        fadeMask.raycastTarget = false;
        _busy = false;
    }

    public void ExitMatch()
    {
        if (_busy) return;
        StartCoroutine(ExitRoutine());
    }

    IEnumerator ExitRoutine()
    {
        _busy = true;
        fadeMask.raycastTarget = true;
        yield return fadeMask.DOFade(1f, fadeTime).WaitForCompletion();

        var op = SceneManager.UnloadSceneAsync(gameSceneName);
        while (op != null && !op.isDone) yield return null;

        SceneManager.SetActiveScene(SceneManager.GetSceneByName("LobbyScene"));
        foreach (var c in lobbyCanvases) c.SetActive(true);

        yield return fadeMask.DOFade(0f, fadeTime).WaitForCompletion();
        fadeMask.raycastTarget = false;
        _busy = false;
    }
}
