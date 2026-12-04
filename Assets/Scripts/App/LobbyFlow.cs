using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public class LobbyFlow : MonoBehaviour
{
    [SerializeField] MainMenuController menu;
    [SerializeField] CanvasGroup mainMenuCanvas;
    [SerializeField] CanvasGroup mainPageCanvas;
    [SerializeField] float revealTime = 0.3f;

    void Awake()  => menu.OnFadeOutFinished += OnMenuFadedOut;
    void OnDestroy() => menu.OnFadeOutFinished -= OnMenuFadedOut;

    void Start()
    {
        ShowMainMenu();

        EnterGame(() => menu.AnimeIn());
    }

    void OnMenuFadedOut(int index)
    {
        if (index == 0)
        {
            LobbyTransform(() => {
                SetCanvasVisible(mainMenuCanvas, false);
                SetCanvasVisible(mainPageCanvas, true);
            });
        }
        else
        {
            menu.AnimeIn();
        }
    }

    void EnterGame(Action after = null)
    {
        ScreenFader.Cut(true);
        ScreenFader.FadeOut(revealTime, after);
    }

    public void ReturnToMenu() => LobbyTransform(() => ShowMainMenu(), () => menu.AnimeIn());

    void LobbyTransform(Action onTransforming = null, Action after = null) => ScreenFader.Cover(onTransforming, after, revealTime);

    public void QuitGame()
    {
        Action quit = () =>
        {
            App.Save.Flush();
    #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
    #else
            Application.Quit();
    #endif
        };

        ScreenFader.FadeIn(revealTime, quit);
    }

    void SetCanvasVisible(CanvasGroup canvas, bool active)
    {
        canvas.gameObject.SetActive(active);
        canvas.SetInteractable(active);
    }

    public void ShowMainMenu()
    {
        SetCanvasVisible(mainMenuCanvas, true);
        SetCanvasVisible(mainPageCanvas, false);
    }

    public void ShowMainPage()
    {
        SetCanvasVisible(mainMenuCanvas, false);
        SetCanvasVisible(mainPageCanvas, true);
    }

    public void HideLobby()
    {
        SetCanvasVisible(mainMenuCanvas, false);
        SetCanvasVisible(mainPageCanvas, false);
    }
}
