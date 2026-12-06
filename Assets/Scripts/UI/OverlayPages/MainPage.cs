using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MainPage : OverlayPage<bool>
{
    public override void OnBack()
        => Popup.ShowConfirmKey("ui.popup.back_menu", () => OverlayPageStack.Close());
}
