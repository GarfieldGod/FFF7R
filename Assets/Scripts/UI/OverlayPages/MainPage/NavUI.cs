using UnityEngine;

[RequireComponent(typeof(SwitchGroup))]
public class NavUI : MonoBehaviour
{
    [SerializeField] PageSwitcher pageSwitcher;
    SwitchGroup _group;

    void Awake()
    {
        _group = GetComponent<SwitchGroup>();
        _group.Selected += OnSelected;
        if (pageSwitcher != null) pageSwitcher.OnSwitchComplete += OnPageChanged;
    }

    void OnDestroy()
    {
        if (_group != null) _group.Selected -= OnSelected;
        if (pageSwitcher != null) pageSwitcher.OnSwitchComplete -= OnPageChanged;
    }

    void OnSelected(int index) { if (pageSwitcher != null) pageSwitcher.SwitchToPage(index); }
    void OnPageChanged(int prev, int next) => _group.SelectSilent(next);   // 反向同步
}
