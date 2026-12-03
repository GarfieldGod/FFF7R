using DG.Tweening;
using FFF7R;
using TMPro;
using UnityEngine;

public class CardDetailPanel : UIPanel
{
    [SerializeField] private TMP_Text typeText;
    [SerializeField] private TMP_Text codeText;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text detailText;
    [SerializeField] private CardUI cardUI;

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

        FlushCardInfo(def);
        Show();
    }

    public void FlushCardInfo(CardDefView def)
    {
        cardUI.Bind(def);
        codeText.text = "卡片No." + def.CardCode.Substring(4);
        switch (def.Type) {
            case CardType.Advance:
                typeText.text = "传说";
                break;
            default:
                typeText.text = "普通";
                break;
        }
        nameText.text = def.Name;
        detailText.text = def.Description;
    }
}
