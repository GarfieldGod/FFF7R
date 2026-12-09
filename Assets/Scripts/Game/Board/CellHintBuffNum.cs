using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CellHintBuffNum : MonoBehaviour
{
    [Header("增益数值")]
    [SerializeField] WorldNum buffNum;
    [SerializeField] SpriteRenderer buffNumBg;
    [SerializeField] Sprite buffBg, deBuffBg;

    void SetBuffNum(int num)
    {
        buffNumBg.sprite = num >= 0 ? buffBg : deBuffBg;
        buffNum.SetNumber(num);
    }

    public void Show(int num)
    {
        SetBuffNum(num);
        if (gameObject.activeSelf) return;
        gameObject.SetActive(true);
    }

    public void Hide()
    {
        if (!gameObject.activeSelf) return;
        gameObject.SetActive(false);
    }
}
