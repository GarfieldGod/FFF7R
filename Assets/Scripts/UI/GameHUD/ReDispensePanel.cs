using System;
using FFF7R;
using UnityEngine;

public class ReDispensePanel : UIPanel
{
    [SerializeField] private TriggerButton rDButton;

    public event Action ReDispenseRequested;

    protected override void Awake() {
        base.Awake();
        rDButton.OnClick += ReDispense;
    }

    void OnDestroy() => rDButton.OnClick -= ReDispense;

    void ReDispense(TriggerButton btn) => ReDispenseRequested?.Invoke();

    public void OnStageChanged(MatchStatus s)
    {
        if (s == MatchStatus.ReDispense) Show();
        else Hide();
    }
}
