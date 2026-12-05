using UnityEngine;

public class DeckEditPage : OverlayPage<bool>
{
    [SerializeField] CardDeckEditor editor;

    public override bool IsReady => editor.IsReady;
    public void BeginEdit(int deckIndex) => editor.EditDeck(deckIndex);

    public override void OnBack()
    {
        if (!editor.IsDirty) { OverlayPageStack.Close(false); return; }
        Popup.ShowConfirm("是否结束编辑?\n未保存的修改将会丢失", () => OverlayPageStack.Close(false));
    }
}
