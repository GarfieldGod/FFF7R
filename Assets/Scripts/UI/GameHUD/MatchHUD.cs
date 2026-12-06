using System;
using System.Collections;
using System.Collections.Generic;
using FFF7R;
using UnityEngine;

public class MatchHUD : MonoBehaviour
{
    [SerializeField] private ReDispensePanel reDispensePanel;
    [SerializeField] private GamingPanel gamingPanel;
    [SerializeField] private PausePanel pausePanel;
    [SerializeField] private ResultPanel resultPanel;

    public event Action ReDispenseRequested;
    public event Action PassRequested;
    public event Action RequestQuit;
    public event Action RequestRestart;
    public event Action<bool> PauseChanged;

    public void ResetState()
    {
        reDispensePanel.Hide();
        gamingPanel.ResetState();
        pausePanel.Resume();
        resultPanel.ResetState();
    }

    public void OnStageChanged(MatchStatus state)
    {
        if (state == MatchStatus.ReDispense) reDispensePanel.Show();
        else reDispensePanel.Hide();
    }

    public void OnMatchStart(IGameQuery q)
    {
        gamingPanel.Show();

        resultPanel.ResetState();
        resultPanel.ShowName();

        pausePanel.IsGaming = true;
        pausePanel.Resume();
    }

    public void OnMatchEnd(IGameQuery q)
    {
        pausePanel.Resume();
        pausePanel.IsGaming = false;

        gamingPanel.Hide();

        resultPanel.OnMatchEnd(q);
    }

    public void OnTurnStart(PlayerSeat seat)
    {
        gamingPanel.OnTurnBegin(seat);
    }

    public void OnTurnEnd(PlayerSeat seat)
    {
        
    }

    public void SetPlayerAndRival(string playerName, string rivalName) => resultPanel.SetPlayerAndRival(playerName, rivalName);

    void OnCountScoreComplete()
    {
        pausePanel.ShowButtons();
    }

    private void Restart() => RequestRestart?.Invoke();
    private void Quit() => RequestQuit?.Invoke();
    private void Pass() => PassRequested?.Invoke();
    private void SubmitReDispense() => ReDispenseRequested?.Invoke();
    private void OnPauseStateChanged(bool paused) => PauseChanged?.Invoke(paused);

    void Awake()
    {
        gamingPanel.PassRequested += Pass;
        reDispensePanel.ReDispenseRequested += SubmitReDispense;
        resultPanel.OnCountScoreComplete += OnCountScoreComplete;
        pausePanel.RequestRestart += Restart;
        pausePanel.RequestQuit += Quit;
        pausePanel.PauseChanged += OnPauseStateChanged;
    }

    // Update is called once per frame
    void OnDestroy()
    {
        gamingPanel.PassRequested -= Pass;
        reDispensePanel.ReDispenseRequested -= SubmitReDispense;
        resultPanel.OnCountScoreComplete -= OnCountScoreComplete;
        pausePanel.RequestRestart -= Restart;
        pausePanel.RequestQuit -= Quit;
        pausePanel.PauseChanged -= OnPauseStateChanged;
    }
}
