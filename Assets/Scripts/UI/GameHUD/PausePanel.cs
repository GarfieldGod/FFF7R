using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PausePanel : UIPanel
{
    [SerializeField] UIPanel background;
    [SerializeField] UIPanel buttons;
    [SerializeField] TriggerButton restartBtn;
    [SerializeField] TriggerButton menuBtn;

    public bool IsGaming { get; set; } = false;
    public bool IsOpen => background != null && background.IsVisible;

    public event Action<bool> PauseChanged;
    public event Action RequestRestart;
    public event Action RequestQuit;

    protected override void Awake()
    {
        base.Awake();
        restartBtn.OnClick += RestartGame;
        menuBtn.OnClick += ReturnToMenu;
    }

    void OnDestroy()
    {
        restartBtn.OnClick -= RestartGame;
        menuBtn.OnClick -= ReturnToMenu;
    }

    void Update()
    {
        if (IsGaming && Input.GetKeyDown(KeyCode.Escape))
        {
            if (background.IsVisible) Resume();
            else Pause();
        }
    }

    public void ShowButtons() => buttons.Show();
    public void HideButtons() => buttons.Hide();

    public void Pause()  => SetPaused(true);
    public void Resume() => SetPaused(false);

    void SetPaused(bool on)
    {
        if (on) { background.Show(); buttons.Show(); }
        else    { background.Hide(); buttons.Hide(); }
        PauseChanged?.Invoke(on);
    }

    public void RestartGame(TriggerButton btn)
    {
        Resume();
        RequestRestart?.Invoke();
    }

    void ReturnToMenu(TriggerButton btn)
    {
        Resume();
        RequestQuit?.Invoke();
    }
}
