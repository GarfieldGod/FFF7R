using UnityEngine;

public class DeckEditPage : OverlayPage<bool>
{
    [SerializeField] CardDeckEditor editor;

    public override bool IsReady => editor.IsReady;
    public void BeginEdit(int deckIndex) => editor.EditDeck(deckIndex);

    public override void OnBack()
    {
        if (!editor.IsDirty) { OverlayPageStack.Close(false); return; }
        Popup.ShowConfirmKey("ui.popup.exit_edit", () => OverlayPageStack.Close(false));
    }
}
