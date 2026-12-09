using UnityEngine;
using FFF7R;
using System;
using FFF7R.Localization;

public class GamingPanel : UIPanel
{
    [SerializeField] private TurnBanner turnBanner;
    [SerializeField] private DetailText CardText;
    [SerializeField] private PlayerSeat localSeat = PlayerSeat.Player;
    [SerializeField] private CardSelector cardSelector;
    [SerializeField] private CardDetailPanel cardDetailPanel;
    [SerializeField] private PassTurnButton passButton;

    public event Action PassRequested;

    protected override void Awake()
    {
        base.Awake();

        cardSelector.FocusChanged += OnFocusChanged;
        cardSelector.BoardFocusChanged += OnBoardFocusChanged;
        cardSelector.CanNotInput += OnCanNotInput;
        passButton.OnClick += PassTurn;
    }

    void OnDestroy()
    {
        if (cardSelector != null) {
            cardSelector.FocusChanged -= OnFocusChanged;
            cardSelector.BoardFocusChanged -= OnBoardFocusChanged;
            cardSelector.CanNotInput -= OnCanNotInput;
        }
        if (passButton != null) passButton.OnClick -= PassTurn;
    }

    void PassTurn() => PassRequested?.Invoke();

    public void OnTurnBegin(IGameQuery q)
    {
        var state = q.State;
        passButton.ResetState();

        turnBanner.Show(state.Current);
        passButton.ActiveButton(state.Current == localSeat);

        if (state.SkipTurnCausesGameOver)
        {
            passButton.ShowTip("hud.fold_end");
        }
    }

    public void OnCanNotInput()
    {
        passButton.ShowTip("hud.fold_no_card");
        passButton.PlayButtonFx();
    }

    public void OnFocusChanged(Card card) => CardText.SetText(card == null ? string.Empty : Loc.CardDesc(card.CardCode));

    public void OnBoardFocusChanged((Card card, Int2 pos) boardCard) {
        if (boardCard.card != null)
        {
            cardDetailPanel.Show();
            cardDetailPanel.ShowCardDetail(boardCard.card.CardCode);
        }
        else cardDetailPanel.Hide();
    }

    public void SetHandVisibility(bool visible) => cardSelector.Hidden = !visible;

    public void ResetState()
    {
        CardText.ResetState();
        turnBanner.ResetState();
        passButton.ResetState();
        cardSelector.Hidden = false;
    }
}