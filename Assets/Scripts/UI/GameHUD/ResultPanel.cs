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

    /// <summary>结算面板淡入时长。按钮要等它走完才亮——否则面板还在淡入就能点重开，
    /// 重置和那条 DOFade 撞在一起（虽然 ResetState 现在会 DOKill，但手感也不该这样）。</summary>
    private const float ResultFadeIn = 1f;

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

        // 面板淡入完再放按钮：否则「面板还在出现」就能点重开/返回，手感像点空
        yield return new WaitForSeconds(ResultFadeIn);

        OnCountScoreComplete?.Invoke();
    }

    void ShowResult(PlayerSeat winner)
    {
        if (winner == PlayerSeat.None) resultText.text = "DRAW";
        else resultText.text = me == winner ? "WIN" : "LOSE";

        // 只播 UI 版；Fire 版是 3D 模型上的，等模型接进来再挂
        // BGM 同步切到结算曲（Combat → Result 交叉淡化 0.8s；Result 组 loop=false，播完淡出停）
        if (winner == PlayerSeat.None)
        {
            AudioDirector.I?.ResultDraw();
            BgmPlayer.I?.Play(BgmId.ResultDraw);
        }
        else if (me == winner)
        {
            AudioDirector.I?.ResultWin();
            BgmPlayer.I?.Play(BgmId.ResultWin);
        }
        else
        {
            AudioDirector.I?.ResultLose();
            BgmPlayer.I?.Play(BgmId.ResultLose);
        }

        resultText.color = me == winner ? WIN_COLOR : LOSE_COLOR;
    
        if (me == winner) winBg.SetAlpha(1);
        else loseBg.SetAlpha(1);

        resultLayer.SetAlpha(1, ResultFadeIn);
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
