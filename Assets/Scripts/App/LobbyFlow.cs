using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public class LobbyFlow : MonoBehaviour
{
    [SerializeField] MainMenuController menu;
    [SerializeField] CanvasGroup mainMenuCanvas;
    [SerializeField] CanvasGroup mainPageCanvas;
    [SerializeField] Image fadeMask;
    [SerializeField] float revealTime = 0.3f;

    Sequence _seq;

    void Awake()  => menu.OnFadeOutFinished += OnMenuFadedOut;
    void OnDestroy() => menu.OnFadeOutFinished -= OnMenuFadedOut;

    void Start()
    {
        Reset();

        EnterGame(() => menu.AnimeIn());
    }

    void OnMenuFadedOut(int index)
    {
        if (index == 0)
        {
            
        }
        LobbyTransform(() => {
            SetCanvasVisible(mainMenuCanvas, false);
            SetCanvasVisible(mainPageCanvas, true);
        });
    }

    void EnterGame(Action after = null)
    {
        fadeMask.SetAlpha(1);
        fadeMask.raycastTarget = true;

        _seq?.Kill();
        _seq = DOTween.Sequence();

        _seq.Append(fadeMask.DOFade(0f, revealTime));

        _seq.OnComplete(() => { fadeMask.raycastTarget = false; after?.Invoke();});
        _seq.SetLink(gameObject);
    }

    public void ReturnToMenu() => LobbyTransform(() => Reset(), () => menu.AnimeIn());

    void LobbyTransform(Action onTransforming = null, Action after = null)
    {
        fadeMask.SetAlpha(0);
        fadeMask.raycastTarget = true;

        _seq?.Kill();
        _seq = DOTween.Sequence();

        _seq.Append(fadeMask.DOFade(1f, revealTime));
        _seq.AppendCallback(() => onTransforming?.Invoke());
        _seq.Append(fadeMask.DOFade(0f, revealTime));

        _seq.OnComplete(() => { fadeMask.raycastTarget = false; after?.Invoke();});
        _seq.SetLink(gameObject);
    }

    public void QuitGame()
    {
        _seq?.Kill();
        fadeMask.raycastTarget = true;
        _seq = DOTween.Sequence();
        _seq.Append(fadeMask.DOFade(1f, revealTime));
        _seq.OnComplete(() =>
        {
            App.Save.Flush();
    #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
    #else
            Application.Quit();
    #endif
        });
        _seq.SetLink(gameObject);
    }

    void SetCanvasVisible(CanvasGroup canvas, bool active)
    {
        canvas.gameObject.SetActive(active);
        canvas.SetInteractable(active);
    }

    void Reset()
    {
        SetCanvasVisible(mainMenuCanvas, true);
        SetCanvasVisible(mainPageCanvas, false);
    }
}
