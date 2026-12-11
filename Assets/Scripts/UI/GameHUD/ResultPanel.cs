using UnityEngine;
using TMPro;
using FFF7R;
using DG.Tweening;
using System.Collections;
using System;

public class ResultPanel : UIPanel
{
    [Header("胜者面板")]
    [SerializeField] private PlayerSeat me = PlayerSeat.Player;
    [SerializeField] private CanvasGroup resultLayer;
    [SerializeField] private CanvasGroup winBg;
    [SerializeField] private CanvasGroup loseBg;
    [SerializeField] private TMP_Text resultText;

    [Header("分数")]
    [SerializeField] private CanvasGroup scoreLayer;
    [SerializeField] private ResultScore playerScore;
    [SerializeField] private ResultScore rivalScore;

    [Header("名称")]
    [SerializeField] private CanvasGroup nameLayer;
    [SerializeField] private TMP_Text playerText;
    [SerializeField] private TMP_Text rivalText;

    private static readonly Color WIN_COLOR= new Color(241/255f, 193/255f, 92/255f);
    private static readonly Color LOSE_COLOR= new Color(177/255f, 180/255f, 177/255f);

    public event Action OnCountScoreStart;
    public event Action OnCountScoreComplete;
    public event Action<int> OnCountLineStart;
    public event Action<int> OnCountLineComplete;
    public void ShowName() => nameLayer.SetAlpha(1);

    public void OnMatchEnd(IGameQuery q) {
        scoreLayer.SetAlpha(1);
        StartCoroutine(CountScoreRoutine(q));
    }

    public IEnumerator CountScoreRoutine(IGameQuery q)
    {
        OnCountScoreStart?.Invoke();

        var ps = q.Board.PlayerScoreList;
        var rs = q.Board.RivalScoreList;

        int pcs = 0, rcs = 0;
        for (int i = 0; i < ps.Count; i++)
        {
            OnCountLineStart?.Invoke(i);

            yield return new WaitForSeconds(1f);

            int p = ps[i], r = rs[i];
            if (p == r) {
                yield return new WaitForSeconds(2f);
                continue;
            }

            bool playerWins = p > r;
            if (playerWins) pcs += p;
            else rcs += r;

            var target = playerWins ? playerScore : rivalScore;
            var tween = target.SetScore(playerWins ? pcs : rcs);
            if (tween != null)
                yield return tween.WaitForCompletion();

            yield return new WaitForSeconds(1f);

            OnCountLineComplete?.Invoke(i);
        }

        ShowResult(q.State.Winner);
        OnCountScoreComplete?.Invoke();
    }

    void ShowResult(PlayerSeat winner)
    {
        if (winner == PlayerSeat.None) resultText.text = "DRAW";
        else resultText.text = me == winner ? "WIN" : "LOSE";

        // 只播 UI 版；Fire 版是 3D 模型上的，等模型接进来再挂
        if (winner == PlayerSeat.None) AudioDirector.I?.ResultDraw();
        else if (me == winner) AudioDirector.I?.ResultWin();
        else AudioDirector.I?.ResultLose();

        resultText.color = me == winner ? WIN_COLOR : LOSE_COLOR;
    
        if (me == winner) winBg.SetAlpha(1);
        else loseBg.SetAlpha(1);

        resultLayer.SetAlpha(1, 1);
        resultLayer.SetInteractable(true);
        Debug.Log("Winner: " + winner);
    }

    public void SetPlayerAndRival(string player, string rival)
    {
        playerText.text = player;
        rivalText.text = rival;
    }

    public void ResetState()
    {
        StopAllCoroutines();
        resultLayer.SetAlpha(0);
        resultLayer.SetInteractable(false);
        winBg.SetAlpha(0);
        loseBg.SetAlpha(0);
        scoreLayer.SetAlpha(0);
        resultText.text = string.Empty;
        playerScore.ResetScore();
        rivalScore.ResetScore();
        nameLayer.SetAlpha(0);
    }
}
