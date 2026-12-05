using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CardDeckViewer : MonoBehaviour
{
    [Header("查看页")]
    [SerializeField] CardDeckPanel deckPanel;
    [SerializeField] CardDetailPanel detailPanel;

    public int CurrentIndex => deckPanel.CurrentDeckIndex;

    void Awake()
    {
        deckPanel.OnCardSelected += detailPanel.ShowCardDetail;
    }

    void OnDestroy()
    {
        deckPanel.OnCardSelected -= detailPanel.ShowCardDetail;
    }

    public void ShowDeck(int index) => deckPanel.ShowDeck(index);
}
