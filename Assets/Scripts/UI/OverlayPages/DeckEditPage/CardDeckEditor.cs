using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class CardDeckEditor : MonoBehaviour
{
    [SerializeField] CardSlotsView CardList;
    [SerializeField] CardSlotsView DeckList;
    [SerializeField] DeckInfoPanel deckInfoPanel;
    [SerializeField] TriggerButton saveButton;

    DeckSlot _tmpDeckSlot;

    public IReadOnlyList<string> DeckCodes => _tmpDeckSlot.cards;

    public IReadOnlyList<string> OwnedCodes => App.Save.OwnedCards;

    public bool IsReady => !CardList.IsBuilding && !DeckList.IsBuilding && GameAssets.Sprites.PendingCount == 0;
    public bool IsDirty => _tmpDeckSlot != null && !_tmpDeckSlot.cards.SequenceEqual(App.Save.CardDeck(_tmpDeckSlot.index));

    public IReadOnlyList<string> AvailableCodes
    {
        get {
            var list = new List<string>(OwnedCodes);
            foreach (var c in _tmpDeckSlot.cards) list.Remove(c);
            return list;
        }
    }

    void Awake()
    {
        CardList.OnCardClick += AddCardToDeck;
        DeckList.OnCardClick += RemoveCardFromDeck;
        saveButton.OnClick += SaveDeck;
    }

    void OnDestroy()
    {
        CardList.OnCardClick -= AddCardToDeck;
        DeckList.OnCardClick -= RemoveCardFromDeck;
        saveButton.OnClick -= SaveDeck;
    }

    public void EditDeck(int index)
    {
        var cardCodes = App.Save.CardDeck(index);

        _tmpDeckSlot = new DeckSlot(index);
        foreach (var code in cardCodes) _tmpDeckSlot.Add(code);

        Flush();
        CardList.ScrollToTop();
    }

    public void Flush()
    {
        deckInfoPanel.SetDeckInfo(_tmpDeckSlot);
        CardList.ShowCards(OwnedCodes, AvailableCodes);
        DeckList.ShowCards(DeckCodes, DeckCodes);
    }

    void SaveDeck(TriggerButton button)
    {
        if (_tmpDeckSlot == null) return;
        bool valid = _tmpDeckSlot.cards.Count == DeckRules.DECK_SIZE;
        if (valid)
        {
            App.Save.SetDeck(_tmpDeckSlot.index, _tmpDeckSlot.cards);
            OverlayPageStack.Close(true);
        }
        else
        {
            var buttons = new List<(string, Action)>
            {
                ("不保存内容结束变更", () =>
                {
                    OverlayPageStack.Close(false);
                }
                ),
                ("继续编辑牌组", null)
            };
            Popup.Show("此牌组无法参加卡片对战。\n请将15张卡片编成牌组以参加卡片对战。\n是否要结束编辑牌组？", buttons);
        }
    }

    void AddCardToDeck(string code)
    {
        if (_tmpDeckSlot.cards.Count >= DeckRules.DECK_SIZE) return;
        if (!AvailableCodes.Contains(code)) return;

        _tmpDeckSlot.Add(code);
        Flush();
        DeckList.PlayEnter(code);
    }

    void RemoveCardFromDeck(string code)
    {
        _tmpDeckSlot.Remove(code);
        Flush();
    }
}