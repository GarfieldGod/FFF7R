using DG.Tweening;
using FFF7R;
using TMPro;
using UnityEngine;
using FFF7R.Localization;

public class CardDetailPanel : UIPanel
{
    [SerializeField] private TMP_Text typeText;
    [SerializeField] private TMP_Text codeText;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text detailText;
    [SerializeField] private CardUI cardUI;

    protected override void Awake()
    {
        base.Awake();
        _group.blocksRaycasts = false;
    }

    public void ShowCardDetail(string cardCode)
    {
        if (cardCode == null) {
            Hide();
            return;
        }

        CardDefView def = App.Cards.Get(cardCode);
        if (def == null) {
            Hide();
            return;
        }

        Show();
        FlushCardInfo(def);
    }

    public void FlushCardInfo(CardDefView def)
    {
        if (cardUI != null) cardUI.Bind(def);
        codeText.text   = Loc.T("ui.card.code", def.CardCode.Substring(4)); 
        switch (def.Type) {
            case CardType.Advance:
                typeText.text   = Loc.T("ui.card.rarity.legend");
                break;
            default:
                typeText.text   = Loc.T("ui.card.rarity.normal");
                break;
        }
        nameText.text   = Loc.CardName(def.CardCode);
        detailText.text = Loc.CardDesc(def.CardCode);
    }

    protected override void OnShown() => _group.blocksRaycasts = false;
}
