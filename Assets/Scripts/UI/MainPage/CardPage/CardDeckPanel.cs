using System;
using System.Linq;
using FFF7R;
using UnityEngine;

public class CardDeckPanel : MonoBehaviour
{
    [SerializeField] private SwitchGroup deckGroup;
    [SerializeField] private CardUI[] cardUI;
    [SerializeField] private DeckInfoPanel deckInfoPanel;
    [SerializeField] private TriggerButton editButton;

    public event Action<string> OnCardSelected;

    public int CurrentDeckIndex => deckGroup.CurrentIndex;
    // Start is called before the first frame update
    void Awake()
    {
        deckGroup.Selected += OnDeckSelected;
        editButton.OnClick += OpenEditPage;

        for (int i = 0; i < cardUI.Length; i++)
            cardUI[i].Selected += SelectCard;
    }

    void OnDestroy()
    {
        deckGroup.Selected -= OnDeckSelected;
        editButton.OnClick -= OpenEditPage;

        for (int i = 0; i < cardUI.Length; i++)
            cardUI[i].Selected -= SelectCard;
    }

    void SelectCard(string cardCode) => OnCardSelected?.Invoke(cardCode);

    void OpenEditPage(TriggerButton btn)
    {
        OverlayPageStack.Open<DeckEditPage>(p =>
        {
            p.BeginEdit(CurrentDeckIndex);
            p.Closed = saved => { if (saved) Flush(); };
        });
    }

    public void ShowDeck(int index) {
        deckGroup.SelectSilent(index);
        Flush();
    }

    public void OnDeckSelected(int index) {
        App.Save.CurrentDeckIndex = index;
        Flush();
    }

    public void Flush()
    {
        var cardList = App.Save.CardDeck(CurrentDeckIndex);
        if (cardList == null) return;

        var sorted = cardList.OrderBy(App.Cards.RankOf).ToList();
    
        int n = Mathf.Min(sorted.Count, cardUI.Length);
        for (int i = 0; i < n; i++)
            cardUI[i].Bind(sorted[i]);

        for (int i = n; i < cardUI.Length; i++)
            cardUI[i].Bind((CardDefView)null);

        deckInfoPanel.SetDeckInfo(CurrentDeckIndex, cardList.Count);
    }
}
