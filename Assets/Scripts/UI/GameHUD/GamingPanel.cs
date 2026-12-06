using UnityEngine;
using FFF7R;
using System;
using FFF7R.Localization;

public class GamingPanel : UIPanel
{
    [SerializeField] private TurnBanner turnBanner;
    [SerializeField] private VisibilityButton passButton;
    [SerializeField] private DetailText CardText;
    [SerializeField] private PlayerSeat localSeat = PlayerSeat.Player;
    [SerializeField] private CardSelector cardSelector;

    public event Action PassRequested;

    protected override void Awake()
    {
        base.Awake();

        cardSelector.FocusChanged += OnFocusChanged;
        passButton.OnClick += PassTurn;
    }

    void OnDestroy()
    {
        if (cardSelector != null) cardSelector.FocusChanged -= OnFocusChanged;
        if (passButton != null) passButton.OnClick -= PassTurn;
    }

    void PassTurn() => PassRequested?.Invoke();

    public void OnTurnBegin(PlayerSeat seat)
    {
        turnBanner.Show(seat);
        passButton.Active(seat == localSeat);
    }

    public void OnFocusChanged(Card card) => CardText.SetText(card == null ? string.Empty : Loc.CardDesc(card.CardCode));

    public void ResetState()
    {
        CardText.ResetState();
        turnBanner.ResetState();
        passButton.Active(false);
    }
}