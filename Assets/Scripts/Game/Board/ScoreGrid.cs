using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using FFF7R;
using FFF7R.VFX;

public class ScoreGrid : MonoBehaviour
{
    [SerializeField] private GameObject scoreRoot;
    [SerializeField] private ScoreVanishFX vanishFX;
    [SerializeField] private float invalidAlpha = 0.2f;

    [Header("数字")]
    [SerializeField] private WorldNum num;

    [Header("背景")]
    [SerializeField] private SpriteRenderer seatBg;

    [SerializeField] private Sprite playerSeatBg, rivalSeatBg;

    [Header("边框")]
    [SerializeField] private SpriteRenderer frame;
    [SerializeField] private Sprite validBorderFame, invalidBorderFame;

    [Header("背景光效")]
    [SerializeField] private SpriteRenderer bgLight;

    public int Value => num.Value;
    private bool _invalid;

    void Start()
    {
        Invalid = true;
    }

    public void SetScore(int value) => num.SetNumber(value);

    public void SetSeat(PlayerSeat seat)
    {
        seatBg.sprite = seat == PlayerSeat.Player ? playerSeatBg : rivalSeatBg;
    }

    public bool Invalid
    {
        get { return _invalid; }
        set {
            seatBg.color = new Color (seatBg.color.r, seatBg.color.g, seatBg.color.b, value ? invalidAlpha : 1f);
            frame.color = new Color (frame.color.r, frame.color.g, frame.color.b, value ? invalidAlpha : 1f);
            frame.sprite = value ? invalidBorderFame : validBorderFame;
            bgLight.enabled = !value;
            num.SetAlpha(value ? invalidAlpha : 1f);
            _invalid = value;
        }
    }

    public void Vanish()
    {
        vanishFX.Play(() => scoreRoot.SetActive(false));
    }

    public void ResetState()
    {
        scoreRoot.SetActive(true);

        // 特效必须一起归零，否则它是「一次性」的：
        // 覆盖阶段把目标 SpriteRenderer 全 enabled=false，且播完**不自动恢复**；
        // _covered 一旦为 true，SweepTargets 每 4 帧会把它们再关一遍，
        // 表现就是「消失过的分数格下一局再也回不来」。
        if (vanishFX != null)
        {
            vanishFX.RestoreTargets();   // 先按 _baseOn 放回来（_covered=false 时也强制恢复）
            vanishFX.SetProgress(0f);    // 再清进度：清掉灰壳、停掉还在跑的那一次
        }

        Invalid = true;
    }
}