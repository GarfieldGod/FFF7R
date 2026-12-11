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
    public event Action OnCountScoreStart;
    public event Action<int> OnCountLineStart;
    public event Action OnCountScoreComplete;

    public void ResetState()
    {
        reDispensePanel.Hide();
        gamingPanel.ResetState();
        pausePanel.Resume();
        resultPanel.ResetState();
    }

    public void OnStageChanged(MatchStatus state)
    {
        // 准备阶段（确认卡组 → 重抽）播 Menu；重抽提交进 Gaming 才切对局三首循环。
        // 注意 OnMatchStart 是 MatchStarted 事件、发生在进入 Gaming 之后，不能拿来判准备阶段。
        if (state == MatchStatus.ReDispense) BgmPlayer.I?.Play(BgmId.Prepare);
        else if (state == MatchStatus.Gaming) BgmPlayer.I?.Play(BgmId.Combat);

        if (state == MatchStatus.ReDispense) reDispensePanel.Show();
        else reDispensePanel.Hide();
    }

    public void OnMatchStart(IGameQuery q)
    {
        AudioDirector.I?.StartGame();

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

    public void OnTurnStart(IGameQuery q)
    {
        gamingPanel.OnTurnBegin(q);
    }

    public void OnTurnEnd(IGameQuery q)
    {
        
    }

    public void SetPlayerAndRival(string playerName, string rivalName) => resultPanel.SetPlayerAndRival(playerName, rivalName);

    private void CountScoreStart() => OnCountScoreStart?.Invoke();
    void CountScoreComplete()
    {
        gamingPanel.SetHandVisibility(false);
        pausePanel.ShowButtons();
        OnCountScoreComplete?.Invoke();
    }
    private void CountLineStart(int i) => OnCountLineStart?.Invoke(i);

    private void Restart() => RequestRestart?.Invoke();
    private void Quit() => RequestQuit?.Invoke();
    private void Pass() => PassRequested?.Invoke();
    private void SubmitReDispense() => ReDispenseRequested?.Invoke();
    private void OnPauseStateChanged(bool paused) => PauseChanged?.Invoke(paused);

    void Awake()
    {
        gamingPanel.PassRequested += Pass;
        reDispensePanel.ReDispenseRequested += SubmitReDispense;
        resultPanel.OnCountScoreStart += CountScoreStart;
        resultPanel.OnCountScoreComplete += CountScoreComplete;
        resultPanel.OnCountLineStart += CountLineStart;
        pausePanel.RequestRestart += Restart;
        pausePanel.RequestQuit += Quit;
        pausePanel.PauseChanged += OnPauseStateChanged;
    }

    // Update is called once per frame
    void OnDestroy()
    {
        gamingPanel.PassRequested -= Pass;
        reDispensePanel.ReDispenseRequested -= SubmitReDispense;
        resultPanel.OnCountScoreStart -= CountScoreStart;
        resultPanel.OnCountScoreComplete -= CountScoreComplete;
        resultPanel.OnCountLineStart -= CountLineStart;
        pausePanel.RequestRestart -= Restart;
        pausePanel.RequestQuit -= Quit;
        pausePanel.PauseChanged -= OnPauseStateChanged;
    }
}
