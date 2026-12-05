using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public class MainMenuFlow : MonoBehaviour
{
    [SerializeField] MainMenuController menu;
    [SerializeField] CanvasGroup mainMenuCanvas;
    [SerializeField] float revealTime = 0.3f;

    void Awake()  => menu.OnFadeOutFinished += OnMenuFadedOut;
    void OnDestroy() => menu.OnFadeOutFinished -= OnMenuFadedOut;

    void Start()
    {
        EnterGame();
    }

    void OnMenuFadedOut(int index)
    {
        switch (index)
        {
            case 0:
                OpenMainPage();
                break;
            case 1:
                OpenMultiPlay();
                break;
            case 2:
                OpenCardDeck();
                break;
            case 3:
                OpenSettings();
                break;
            case 4:
                ExitGame();
                break;
            default:
                break;
        }
    }

    void EnterGame()
    {
        ScreenFader.Cut(true);
        ScreenFader.FadeOut(revealTime, () => menu.AnimeIn());
        Show();
    }

    void OpenMainPage()
    {
        OverlayPageStack.Open<MainPage>(p => p.Closed = _ => menu.AnimeIn());
    }

    void OpenMultiPlay() {}

    void OpenCardDeck()
    {
        OverlayPageStack.Open<CardDeckPage>(p =>
        {
            p.BeginSelect(App.Save.CurrentDeckIndex);
            p.Closed = (s) => menu.AnimeIn();
        });
    }

    void OpenSettings() {}

    public void ExitGame()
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

    public void Show()
    {
        mainMenuCanvas.gameObject.SetActive(true);
        mainMenuCanvas.SetInteractable(true);
    }

    public void Hide()
    {
        mainMenuCanvas.gameObject.SetActive(false);
        mainMenuCanvas.SetInteractable(false);
    }
}
