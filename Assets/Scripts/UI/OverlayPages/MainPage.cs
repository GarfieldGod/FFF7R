using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MainPage : OverlayPage<bool>
{
    public override void OnBack()
        => Popup.ShowConfirm("返回主菜单?", () => OverlayPageStack.Close());
}
