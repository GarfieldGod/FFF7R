using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(PageSwitcher))]
public class CardPage : MonoBehaviour
{
    [Header("查看页")]
    [SerializeField] CardDeckPanel deckPanel;
    [SerializeField] CardDetailPanel detailPanel;
    [SerializeField] TriggerButton editButton;

    [Header("编辑页")]
    [SerializeField] CardDeckEditor editPanel;
    [SerializeField] TriggerButton SaveButton;

    [Header("外部引用")]
    [SerializeField] CanvasGroup hud;

    private PageSwitcher pageSwitcher;

    public int CurrentIndex => deckPanel.CurrentDeckIndex;
    // Start is called before the first frame update
    void Awake()
    {
        pageSwitcher = GetComponent<PageSwitcher>();

        pageSwitcher.OnSwitchComplete += OnSubPageSwitch;
        deckPanel.OnCardSelected += detailPanel.ShowCardDetail;
        editButton.OnClick += Edit;
        SaveButton.OnClick += Save;
    }

    void OnDestroy()
    {
        pageSwitcher.OnSwitchComplete -= OnSubPageSwitch;
        deckPanel.OnCardSelected -= detailPanel.ShowCardDetail;
        editButton.OnClick -= Edit;
        SaveButton.OnClick -= Save;
    }

    void Edit(TriggerButton button)
    {
        pageSwitcher.SwitchToPage(1);

        editPanel.EditDeck(deckPanel.CurrentDeckIndex);
    }

    void Save(TriggerButton button)
    {
        bool success = editPanel.SaveDeck();
        if (success)
        {
            pageSwitcher.SwitchToPage(0);
            deckPanel.Flush();
        }
        else
        {
            var buttons = new List<(string, Action)>
            {
                ("不保存内容结束变更", () => { pageSwitcher.SwitchToPage(0); deckPanel.Flush(); }),
                ("继续编辑牌组", null)
            };
            Popup.Show("此牌组无法参加卡片对战。\n请将15张卡片编成牌组以参加卡片对战。\n是否要结束编辑牌组？", buttons);
        }
    }

    void OnSubPageSwitch(int prev, int next) => SetHud(next == 0);

    void SetHud(bool visible)
    {
        if (hud == null) return;
        hud.alpha = visible ? 1 : 0;
        hud.interactable = visible;
        hud.blocksRaycasts = visible;
    }
}