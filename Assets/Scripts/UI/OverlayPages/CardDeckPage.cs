using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CardDeckPage : OverlayPage<int>
{
    [SerializeField] CardDeckViewer cardDeckViewer;
    [SerializeField] TriggerButton startButton;

    bool _pickForBattle;

    void Awake() => startButton.OnClick += OnStartClicked;

    void OnDestroy() => startButton.OnClick -= OnStartClicked;

    void OnStartClicked(TriggerButton btn)
    {
        var deck = App.Save.CardDeck(cardDeckViewer.CurrentIndex);
        if (deck == null || deck.Count != DeckRules.DECK_SIZE)
        {
            Popup.ShowTipKey("ui.deck.invalid_body");
        }
        else
        {
            MatchRequest.ConfirmDeck();
            HideStartButton();
        }
    }

    public void BeginSelect(int index) => cardDeckViewer.ShowDeck(index);
    public void ShowStartButton() { _pickForBattle = true; startButton.gameObject.SetActive(true); }
    public void HideStartButton() => startButton.gameObject.SetActive(false);

    public override void OnBack()
    {
        if (_pickForBattle) { Popup.ShowConfirmKey("ui.popup.exit_battle", () => MatchRequest.CancelMatch()); return; }
        OverlayPageStack.Close();
    }
}
