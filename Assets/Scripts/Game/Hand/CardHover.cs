using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using FFF7R;

[Serializable]
public sealed class CardHover
{
    public Card Current;
    public (Card card, Int2 pos) BoardHover;

    /// <summary>返回本帧被指到的卡；null 表示没有。单出口，不会残留上一帧的值。</summary>
    public void Tick(IReadOnlyList<Card> cards, GameObject go, Camera cam, bool selecting)
    {
        if (go == null || selecting)
        {
            Current = null;
            BoardHover = (null, default);
            return;
        }

        if (go.CompareTag("CardInHand") && go.TryGetComponent<Card>(out var c) && cards.Contains(c)) {
            Current = c;
        }
        else
            Current = null;

        if (go.CompareTag("GridInBoard") && go.TryGetComponent<BoardGrid>(out var b)
            && b.currentCard != null && b.currentCard.gameObject.activeSelf)
            BoardHover = (b.currentCard, b.Pos);
        else
            BoardHover = (null, default);
    }
}