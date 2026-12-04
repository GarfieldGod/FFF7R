using UnityEngine;
using FFF7R;
using System;


[RequireComponent(typeof(CanvasGroup))]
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
        if (cardSelector != null) passButton.OnClick -= PassTurn;
    }

    void PassTurn() => PassRequested?.Invoke();

    public void OnTurnBegin(PlayerSeat seat)
    {
        turnBanner.Show(seat);
        passButton.Active(seat == localSeat);
    }

    public void OnMatchEnd(IGameQuery q) => Hide();

    public void OnFocusChanged(Card card) => CardText.SetText(card == null ? string.Empty : card.Description);
}