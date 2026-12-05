using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class CardDeckEditor : MonoBehaviour
{
    [SerializeField] CardSlotsView CardList;
    [SerializeField] CardSlotsView DeckList;
    [SerializeField] DeckInfoPanel deckInfoPanel;
    [SerializeField] TriggerButton saveButton;
    [SerializeField] CardDetailPanel cardDetailPanel;
    [SerializeField] bool detailOnHover = true;
    [SerializeField] KeyCode detailToggleKey = KeyCode.H;

    DeckSlot _tmpDeckSlot;
    CardUISlot _hovered;
    readonly Vector3[] _corners = new Vector3[4];
    RectTransform _panelRT, _panelParent;
    OverlayPage _page;

    public IReadOnlyList<string> DeckCodes => _tmpDeckSlot.cards;

    public IReadOnlyList<string> OwnedCodes => App.Save.OwnedCards;

    public bool IsReady => !CardList.IsBuilding && !DeckList.IsBuilding && GameAssets.Sprites.PendingCount == 0;
    public bool IsDirty => _tmpDeckSlot != null && !_tmpDeckSlot.cards.SequenceEqual(App.Save.CardDeck(_tmpDeckSlot.index));

    public IReadOnlyList<string> AvailableCodes
    {
        get {
            var list = new List<string>(OwnedCodes);
            foreach (var c in _tmpDeckSlot.cards) list.Remove(c);
            return list;
        }
    }

    void Awake()
    {
        CardList.OnCardClick += AddCardToDeck;
        DeckList.OnCardClick += RemoveCardFromDeck;
        saveButton.OnClick += SaveDeck;

        CardList.OnCardHover += ShowCardDetail;
        DeckList.OnCardHover += ShowCardDetail;
        CardList.Scrolled += FollowHover;
        DeckList.Scrolled += FollowHover;

        _panelRT = (RectTransform)cardDetailPanel.transform;
        _panelParent = _panelRT.parent as RectTransform;

        _page = GetComponentInParent<OverlayPage>();
    }

    void Update()
    {
        if (!Input.GetKeyDown(detailToggleKey)) return;
        if (_page != null && !_page.Visible) return;
        ToggleDetail(!detailOnHover);
    }

    void OnDestroy()
    {
        CardList.OnCardClick -= AddCardToDeck;
        DeckList.OnCardClick -= RemoveCardFromDeck;
        saveButton.OnClick -= SaveDeck;

        CardList.OnCardHover -= ShowCardDetail;
        DeckList.OnCardHover -= ShowCardDetail;
        CardList.Scrolled -= FollowHover;
        DeckList.Scrolled -= FollowHover;
    }

    void ToggleDetail(bool on)
    {
        detailOnHover = on;
        if (!on) { cardDetailPanel.Hide(); return; }

        if (_hovered != null)
        {
            PlacePanel(_hovered);
            cardDetailPanel.ShowCardDetail(_hovered.CardCode);
        }
    }

    void FollowHover()
    {
        if (_hovered == null || !cardDetailPanel.IsVisible) return;
        PlacePanel(_hovered);
    }

    void ShowCardDetail(CardUISlot slot, string code)
    {
        if (string.IsNullOrEmpty(code) || slot == null)
        {
            _hovered = null;
            cardDetailPanel.Hide();
            return;
        }

        _hovered = slot;
        if (!detailOnHover) return; // 关闭态：只记引用
        PlacePanel(slot);
        cardDetailPanel.ShowCardDetail(code);
    }

    void PlacePanel(CardUISlot slot)
    {
        var cardRT = slot != null ? slot.Visual?.RectT : null;
        if (cardRT == null || _panelRT == null || _panelParent == null) return;

        // 卡片的4个角
        cardRT.GetWorldCorners(_corners);
        // Overlay：世界坐标就是屏幕像素
        Vector2 leftBottom = _corners[0]; // 左下角
        Vector2 rightTop = _corners[2]; // 右上角
        Vector2 mid = new Vector2((leftBottom.x + rightTop.x) * 0.5f, (leftBottom.y + rightTop.y) * 0.5f); // 卡片中心

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _panelParent, mid, null, out var midLocal); // 卡片中心在面板局部坐标中的位置
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _panelParent, new Vector2(rightTop.x, mid.y), null, out var rightLocal); // 卡片右边缘中心在面板局部坐标中的位置
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _panelParent, new Vector2(leftBottom.x, mid.y), null, out var leftLocal); // 卡片左边缘中心在面板局部坐标中的位置

        bool onRight = mid.x < Screen.width * 0.5f; // 卡片在屏幕左侧还是右侧
        const float gap = 12f; // 卡片与详情面板之间的距离
        float halfW = _panelRT.rect.width * 0.5f * _panelRT.localScale.x; // 详情面板的宽度的一半

        float x = onRight ? rightLocal.x + gap + halfW : leftLocal.x - gap - halfW; // 详情面板中心的x坐标

        var target = new Vector2(x, midLocal.y); // 详情面板中心的目标位置
        if ((_panelRT.anchoredPosition - target).sqrMagnitude < 0.01f) return;   // 静止时不写

        _panelRT.anchoredPosition = target; // 移动面板
    }

    public void EditDeck(int index)
    {
        var cardCodes = App.Save.CardDeck(index);

        _tmpDeckSlot = new DeckSlot(index);
        foreach (var code in cardCodes) _tmpDeckSlot.Add(code);

        Flush();
        CardList.ScrollToTop();
    }

    public void Flush()
    {
        _hovered = null;
        cardDetailPanel.Hide();

        deckInfoPanel.SetDeckInfo(_tmpDeckSlot);
        CardList.ShowCards(OwnedCodes, AvailableCodes);
        DeckList.ShowCards(DeckCodes, DeckCodes);
    }

    void SaveDeck(TriggerButton button)
    {
        if (_tmpDeckSlot == null) return;
        bool valid = _tmpDeckSlot.cards.Count == DeckRules.DECK_SIZE;
        if (valid)
        {
            App.Save.SetDeck(_tmpDeckSlot.index, _tmpDeckSlot.cards);
            OverlayPageStack.Close(true);
        }
        else
        {
            var buttons = new List<(string, Action)>
            {
                ("不保存内容结束变更", () =>
                {
                    OverlayPageStack.Close(false);
                }
                ),
                ("继续编辑牌组", null)
            };
            Popup.Show("此牌组无法参加卡片对战。\n请将15张卡片编成牌组以参加卡片对战。\n是否要结束编辑牌组？", buttons);
        }
    }

    void AddCardToDeck(string code)
    {
        if (_tmpDeckSlot.cards.Count >= DeckRules.DECK_SIZE) return;
        if (!AvailableCodes.Contains(code)) return;

        _tmpDeckSlot.Add(code);
        Flush();
        DeckList.PlayEnter(code);
    }

    void RemoveCardFromDeck(string code)
    {
        _tmpDeckSlot.Remove(code);
        Flush();
    }
}