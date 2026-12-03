using UnityEngine;
using FFF7R;
using System;


[RequireComponent(typeof(CanvasGroup))]
public class GamingPanel : MonoBehaviour
{
    [SerializeField] private TurnBanner turnBanner;
    [SerializeField] private VisibilityButton passButton;
    [SerializeField] private DetailText CardText;
    [SerializeField] private PlayerSeat localSeat = PlayerSeat.Player;
    [SerializeField] private CardSelector cardSelector;

    public event Action PassRequested;

    void Awake()
    {
        var cg = GetComponent<CanvasGroup>();
        cg.SetAlpha(1);
        cg.SetActive(true);

        cardSelector.FocusChanged += OnFocusChanged;
        passButton.OnClick += PassTurn;

        passButton.Hide();
        CardText.Show();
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

        bool myTurn = seat == localSeat;
        passButton.Active(myTurn);
    }

    public void OnMatchEnd(IGameQuery q){
        passButton.Hide();
        CardText.Hide();
    }

    public void OnFocusChanged(Card card)
    {
        if (card == null)
        {
            CardText.SetText(string.Empty);
            return;
        }

        CardText.SetText(card.Description);
    }
}