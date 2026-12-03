using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FFF7R;
using DG.Tweening;
using System.Collections;

[RequireComponent(typeof(CanvasGroup))]
public class ResultPanel : MonoBehaviour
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

    private static readonly Color WIN_COLOR= new Color(241/255f, 193/255f, 92/255f);
    private static readonly Color LOSE_COLOR= new Color(177/255f, 180/255f, 177/255f);

    private void Awake()
    {
        var cg = GetComponent<CanvasGroup>();
        cg.SetAlpha(1);
        cg.SetActive(true);

        scoreLayer.SetAlpha(0);
        scoreLayer.SetActive(false);

        nameLayer.SetAlpha(0);
        nameLayer.SetActive(false);

        winBg.SetAlpha(0);
        winBg.SetActive(false);

        loseBg.SetAlpha(0);
        loseBg.SetActive(false);

        resultLayer.SetAlpha(0);
        resultLayer.SetActive(false);
    }

    public void OnMatchStart(IGameQuery q)
    {
        nameLayer.SetAlpha(1);
    }

    public void OnMatchEnd(IGameQuery q) {
        scoreLayer.SetAlpha(1);
        StartCoroutine(CountScoreRoutine(q));
    }

    public IEnumerator CountScoreRoutine(IGameQuery q)
    {
        var ps = q.Board.PlayerScoreList;
        var rs = q.Board.RivalScoreList;

        int pcs = 0, rcs = 0;
        for (int i = 0; i < ps.Count; i++)
        {
            int p = ps[i], r = rs[i];
            if (p == r) continue;

            bool playerWins = p > r;
            if (playerWins) pcs += p;
            else rcs += r;

            var target = playerWins ? playerScore : rivalScore;
            var tween = target.SetScore(playerWins ? pcs : rcs);
            if (tween != null)
                yield return tween.WaitForCompletion();

            yield return new WaitForSeconds(1f);
        }

        ShowResult(q.State.Winner);
    }

    void ShowResult(PlayerSeat winner)
    {
        if (winner == PlayerSeat.None) resultText.text = "DRAW";
        else resultText.text = me == winner ? "WIN" : "LOSE";

        resultText.color = me == winner ? WIN_COLOR : LOSE_COLOR;
    
        if (me == winner) winBg.SetAlpha(1);
        else loseBg.SetAlpha(1);
    
        resultLayer.SetAlpha(1, 1);
        resultLayer.SetActive(true);
        Debug.Log("Winner: " + winner);
    }
}
