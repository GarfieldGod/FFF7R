using UnityEngine;

public class BackRouter : MonoBehaviour
{
    [SerializeField] MainMenuFlow menuFlow;

    void Update()
    {
        if (!Input.GetKeyDown(KeyCode.Escape)) return;
        if (ScreenFader.IsBusy) return;               // 转场中
        if (OverlayPageStack.IsSuspended) return;     // 战斗中
        if (Popup.Visible) return;                    // 正在Backing
        if (OverlayPageStack.IsOpen) { OverlayPageStack.Back(); return; }
        Popup.ShowConfirmKey("ui.popup.quit_title", menuFlow.ExitGame);
    }
}
