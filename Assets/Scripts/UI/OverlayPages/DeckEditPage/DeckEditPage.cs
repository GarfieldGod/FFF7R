using UnityEngine;

public class DeckEditPage : OverlayPage<bool>
{
    [SerializeField] CardDeckEditor editor;

    public override bool IsReady => editor.IsReady;
    public void BeginEdit(int deckIndex) => editor.EditDeck(deckIndex);
}
