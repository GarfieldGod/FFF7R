using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FFF7R;
using UnityEngine;

public class CardSelector : MonoBehaviour, IGameView
{
    public List<Card> cards = new List<Card>();
    public SeatAction Action => select.Action;
    public Action<Card> FocusChanged;
    public Action<(Card card, Int2 pos)> BoardFocusChanged;
    public Action CanNotInput;

    [Header("设置")]
    [SerializeField] private bool hidden;
    [SerializeField] private CardBoard board;
    [SerializeField] private Card cardPrefab;
    [SerializeField] private Transform DispenseCardSrc;
    [SerializeField] private Camera cam;
    [SerializeField] private CardReDispense reDispense = new CardReDispense();
    [SerializeField] private CardLayout layout = new CardLayout();
    [SerializeField] private CardSelect select = new CardSelect();

    private CardHover hover = new CardHover();

    public PlayerSeat seat = PlayerSeat.Player;
    public bool isLocal = true;
    public bool faceUp = true;
    public bool InputBlocked { get; set; }

    private IGameQuery _gameQuery;
    private Quaternion ForwardToCam;

    private int  _lastHand = -1;
    private Int2 _lastPos  = Int2.Unknown;
    private bool _hadPreview;
    private Card _lastFocus;
    private List<Card> _canInput = new List<Card>();

    // 棋盘预览
    private (Card card, Int2 pos) _lastBoardFocus;
    private Int2 _selectPos = Int2.Unknown;
    private int  _selectPosFrame = -1;
    private BoardSnapshot _previewBefore;
    private BoardSnapshot _previewAfter;
    private int _hintKey = -1;
    private Card _played;

    // 打出卡时 select.UnSelect() 也会走「取消选中」分支，但那一刻已经有落地音了，别再叠一个
    private bool _suppressHandSound;

    public bool Hidden
    {
        get => hidden;
        set
        {
            if (hidden == value) return;
            hidden = value;

            for (int i = 0; i < cards.Count; i++)
                if (cards[i] != null) cards[i].SetCardHidden(value);

            if (value)
            {
                if (select.Current != null) select.UnSelect();
                if (_hadPreview) { board.ClearPreview(); _hadPreview = false; }
                if (board != null) board.ClearHint();
                _hintKey = -1;
            }
            else
            {
                RefreshPlayableFx();
            }
        }
    }

    public void Start()
    {
        ForwardToCam = isLocal ? 
            cam.transform.rotation * Quaternion.Euler(0, 180f, 0f) :
            cam.transform.rotation * Quaternion.Euler(0, 180f, 180f);

        transform.rotation = ForwardToCam;
    }

    public void Bind(IGameQuery gameQuery)
    {
        bool newSession = !ReferenceEquals(_gameQuery, gameQuery);
        _gameQuery = gameQuery;
        if (newSession) ResetSessionState();
        Resync();
    }

    public void Unbind()
    {
        _gameQuery = null;
    }

    public void Resync()
    {
        if (_gameQuery == null) return;
        UpdateHand(_gameQuery.Hand(seat));
    }

    // 重开游戏时重置状态
    void ResetSessionState()
    {
        _canInput.Clear();
        _lastHand = -1; _lastPos = Int2.Unknown; _hadPreview = false;
        _hintKey = -1;

        if (select.Current != null) { select.Current.Collider.enabled = true; select.Current = null; }
        select.Action = SeatAction.None;
        hover.Current = null;
        if (_lastFocus != null) { _lastFocus = null; FocusChanged?.Invoke(null); }

        if (board != null) { board.ClearPreview(); board.ClearHint(); }

        for (int i = 0; i < cards.Count; i++)
        {
            if (cards[i] == null) continue;
            cards[i].Fx.SetAuraFx(false, CardFx.Blue, true);   // 第三参 immediately，别在 ReDispense 里慢慢淡出
            cards[i].Fx.SetBanFx(false);
        }

        reDispense.Reset();
    }

    public void OnEvents(GameEventBatch batch)
    {
        if (_gameQuery == null) return;
        UpdateHand(_gameQuery.Hand(seat));
    }

    public void UpdateHand(HandSnapshot hand)
    {
        cards.RemoveAll(c => c == null);

        if (_played != null)
        {
            Card p = _played; _played = null;
            cards.Remove(p);
            _canInput.Remove(p);
            reDispense.Selected.Remove(p);
            if (p == hover.Current) hover.Current = null;
            if (p == _lastFocus) { _lastFocus = null; FocusChanged?.Invoke(null); }
            if (p == select.Current) select.Current = null;    // 不走 UnSelect，它会碰 Collider
            Destroy(p.gameObject);
        }

        var pool = new List<CardView>(hand.Cards);
        var keep = new List<Card>(cards.Count);

        foreach (Card c in cards)
        {
            int idx = pool.FindIndex(v => v.CardCode == c.CardCode);
            if (idx < 0)
            {
                // 快照里没有 → 它已经不在这手牌里（打出了 / 被效果去掉）
                if (c == select.Current) select.Current = null;   // 别走 UnSelect，它会碰 Collider
                if (c == _lastFocus) { _lastFocus = null; FocusChanged?.Invoke(null); }
                reDispense.Selected.Remove(c);
                Destroy(c.gameObject);
                continue;
            }

            c.HandIndex = pool[idx].HandIndex;
            pool.RemoveAt(idx);
            keep.Add(c);
        }

        cards.Clear();
        cards.AddRange(keep);

        foreach (CardView v in pool) AddCard(v);
        cards.Sort((a, b) => a.HandIndex.CompareTo(b.HandIndex));
    }

    public void AddCard(CardView cardView)
    {
        Card card = Instantiate(cardPrefab, transform);
        card.SetCardInHand(cardView, seat, faceUp);
        card.transform.position = DispenseCardSrc.position;
        card.Motion.TargetPos   = DispenseCardSrc.position;
        card.Motion.TargetRot   = ForwardToCam;
        card.Motion.TargetScale = Vector3.one * layout.baseScale;
        cards.Add(card);

        // 开局一次发 5 张 → 靠 AudioService 的同 clip 节流合成 1 声
        if (isLocal) AudioDirector.I?.CardDraw();
    }

    // --------------------------------------------------------------------------------------------------------TickSelect
    public void TickSelect()
    {
        if (isLocal && _gameQuery.State.IsGaming) {
            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            GameObject hitObj = null;
            if (Physics.Raycast(ray, out var hit, Mathf.Infinity, ~0, QueryTriggerInteraction.Collide)) {
                hitObj = hit.collider.gameObject;
            }

            CardSelect.TickContext ctx = new CardSelect.TickContext {
                gameQuery = _gameQuery,
                cards = cards,
                canInput = _canInput,
                hit = hitObj,
                cam = cam,
                facing = ForwardToCam,
                baseScale = layout.baseScale,
                RefreshPlayableFx = RefreshPlayableFx,
                seat = seat,
                board = board
            };

            Card prevCurrent = select.Current;
            select.Tick(ctx, out var pos);
            TickSelectBoardPreview(pos);

            // 选中态变化才有声音；同一张卡 hover→select 不会重复播（UpdateFocus 那侧也做了过滤）
            if (select.Current != prevCurrent)
            {
                if (select.Current != null) AudioDirector.I?.HandSelect();
                else if (!_suppressHandSound) AudioDirector.I?.HandUnselect();
                _suppressHandSound = false;
            }
            else _suppressHandSound = false;      // 没发生转换就清掉，避免压制下一次真的取消
        }
    }

    void TickSelectBoardPreview(Int2 pos)
    {
        // 拖动跨格才响一次。同格每帧都播会糊成一片——OnDrag 是每帧触发的，不能挂在它上面
        if (pos != _selectPos && pos != Int2.Unknown && select.Current != null)
            AudioDirector.I?.CardDrag();

        _selectPos      = pos;
        _selectPosFrame = Time.frameCount;

        bool want = select.Current != null && pos != Int2.Unknown;
        if (!want)
        {
            if (_hadPreview) { board.ClearPreview(); _hadPreview = false; }
            _lastHand = -1; _lastPos = Int2.Unknown;
            return;
        }

        bool changed = !_hadPreview || pos != _lastPos || select.Current.HandIndex != _lastHand;
        if (!changed) return; // 目标没变，什么都不做

        var snapshot = _gameQuery.Preview(seat, select.Current.HandIndex, pos);
        _lastHand = select.Current.HandIndex;
        _lastPos  = pos;

        if (!_hadPreview) _previewBefore = _gameQuery.Board;   // 盘面没变才取一次
        _previewAfter = snapshot;

        if (snapshot == null)
        {
            _hadPreview = false;
            board.ClearPreview();
            return;
        }
        _hadPreview = true;
        board.ShowPreview(_gameQuery.Preview(seat, _lastHand, pos));
    }

    public SeatAction TakeAction()
    {
        var a = select.Action;
        select.Action = SeatAction.None;
        if (a.ActionKind == SeatAction.Kind.Place) _played = select.Current;
        return a;
    }

    public void OnInputSuccess() { _played = null; _suppressHandSound = true; select.UnSelect(); }

    public void OnInputFailed() { _played = null; AudioDirector.I?.InvalidInput(); }

    // --------------------------------------------------------------------------------------------------------TickReDispense
    public void TickReDispense()
    {
        if (!isLocal)
        {
            layout.Refresh(cards, null, null, ForwardToCam);
            return;
        }
        if (_gameQuery.State.Status != MatchStatus.ReDispense) return;

        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        GameObject hitObj = null;
        if (Physics.Raycast(ray, out var hit, Mathf.Infinity, ~0, QueryTriggerInteraction.Collide)) {
            hitObj = hit.collider.gameObject;
        }
        hover.Tick(cards, hitObj, cam, false);                  // ← 新增。换牌没有拖拽，selecting 恒 false
        reDispense.Tick(cards, hitObj, ForwardToCam, 
            hover.Current, layout.baseScale, layout.hoverScale);          // 点击切换选中

        layout.Refresh(reDispense.UnSelected, null, hover.Current, ForwardToCam);   // ← 第三个参数不再传 null
        UpdateFocus();
    }

    public List<int> TakeReDispense()
    {
        var ret = reDispense.Selected.Select(c => c.HandIndex).ToList();

        foreach (var c in reDispense.Selected)
        {
            cards.Remove(c);
            _canInput.Remove(c);
            if (c == select.Current) select.Current = null;
            if (c == _lastFocus) { _lastFocus = null; FocusChanged?.Invoke(null); }
            if (c == hover.Current) hover.Current = null;
            Destroy(c.gameObject);
        }

        reDispense.Selected.Clear();
        reDispense.UnSelected.Clear();
        return ret;
    }

    // --------------------------------------------------------------------------------------------------------TickHover
    public void TickHover()
    {
        if (isLocal) {
            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            GameObject hitObj = null;
            if (Physics.Raycast(ray, out var hit, Mathf.Infinity, ~0, QueryTriggerInteraction.Collide)) {
                hitObj = hit.collider.gameObject;
            }

            hover.Tick(cards, hitObj, cam, select.Current != null);
        }
    }

    //--------------------------------------------------------------------------------------------------------Tick
    public void TurnStart()
    {
        if (_gameQuery == null) return;
        _canInput.Clear();

        var st = _gameQuery.State;
        bool active = isLocal && faceUp && st.IsGaming && st.Current == seat;

        for (int i = 0; i < cards.Count; i++)
        {
            var c = cards[i];
            bool ok = active
                && c.CardCode != "__back"
                && HasAnyLegalPos(c.HandIndex);

            if (ok) _canInput.Add(c);
        }

        RefreshPlayableFx();
    }

    public void TurnTick()
    {
        TickSelect();
    }

    public void TurnEnd()
    {
        ClearPlayableFx();
        if (board != null) board.ClearHint();
        _hintKey = -1;   // 盘面要变了，下一帧重算
    }

    // 非己方回合也Tick的事件
    void LateUpdate()
    {
        if (_gameQuery == null || InputBlocked) return;
        var st = _gameQuery.State;

        if (st.Status == MatchStatus.ReDispense)
        {
            TickReDispense();
            return;
        }

        if (!st.IsGaming) return;
        TickHover();

        layout.Refresh(cards, select.Current, hover.Current, ForwardToCam);
        UpdateFocus();
        UpdateBoardHover();
        RefreshHint();
    }

    void RefreshHint()
    {
        // 落点只在 select.Tick 那一帧可信，其余帧一律视为无
        Int2 pos = _selectPosFrame == Time.frameCount ? _selectPos : Int2.Unknown;

        int mode;  // 0 无 / 1 悬停棋盘卡 / 2 选牌未指格（或预览不可用）/ 3 选牌 + 落点
        if (select.Current != null)
        {
            // 非法格 / 有卡格 / 快照还没到: Preview 会是 null。
            // 这时不能什么都不做，否则上一格的框会原地冻住。
            bool previewReady = pos != Int2.Unknown && _hadPreview && _previewAfter != null;
            mode = previewReady ? 3 : 2;
        }
        else if (hover.BoardHover.card != null) mode = 1;
        else mode = 0;
    
        // 计算key是否变化，不变表示上一帧已经计算过，无需重复计算
        int key = HintKey(mode, select.Current?.HandIndex ?? -1, select.Current, pos);
        if (key == _hintKey) return;
        _hintKey = key;

        if (mode == 0) { board.ClearHint(); return; }

        CellHint[][] hints = null;
        switch (mode)
        {
            case 3:
                hints = CellHintBuilder.BuildPreview(
                            _previewBefore, _previewAfter, pos,
                            App.Cards.Get(select.Current.CardCode),
                            _gameQuery, seat, select.Current.HandIndex);
                break;

            case 2:
                hints = CellHintBuilder.BuildPlayable(
                            _gameQuery.Board, _gameQuery, seat, select.Current.HandIndex);
                break;

            case 1:
                var bh = hover.BoardHover;
                hints = CellHintBuilder.BuildScope(
                            _gameQuery.Board, bh.pos, App.Cards.Get(bh.card.CardCode));
                break;
        }

        if (hints != null) board.ShowHint(hints);
        else board.ClearHint();
    }

    // 计算Hint输入指纹，22bit
    static int HintKey(int mode, int hand, Card card, Int2 pos)
    {
        int cardId = card != null ? card.GetInstanceID() & 0xFFF : 0;
        return (mode & 0x3)                          // bit 0-1
            | (((hand + 1) & 0x7) << 2)             // bit 2-4：-1..4 → 0..5
            | ((cardId & 0xFFF) << 5)               // bit 5-16
            | (((pos.X + 1) & 0x3) << 17)           // bit 17-18：-1..2 → 0..3
            | (((pos.Y + 1) & 0x7) << 19);          // bit 19-21：-1..4 → 0..5
    }

    void UpdateFocus()
    {
        Card focus = select.Current != null ? select.Current : hover.Current;
        if (focus == _lastFocus) return;
        _lastFocus = focus;

        // 只在「没拿卡」的时候算悬浮音；拿起/放下的声响由 TickSelect 的选中态变化负责
        if (focus != null && select.Current == null) AudioDirector.I?.HandHover();

        FocusChanged?.Invoke(focus);
    }

    void UpdateBoardHover()
    {
        (Card card, Int2 pos) focus = (select.Current != null || hover.Current != null) ? (null, default) : hover.BoardHover;
        if (focus == _lastBoardFocus) return;
        _lastBoardFocus = focus;
        BoardFocusChanged?.Invoke(focus);
    }

    void RefreshPlayableFx()
    {
        foreach(var c in cards) {
            if (c != select.Current && _canInput.Contains(c)) c.Fx.SetAuraFx(true, CardFx.Blue);
            else c.Fx.SetAuraFx(false);
        }
        if (_canInput.Count == 0) CanNotInput?.Invoke();
    }

    void ClearPlayableFx()
    {
        for (int i = 0; i < cards.Count; i++) cards[i].Fx.SetAuraFx(false);
    }

    bool HasAnyLegalPos(int handIndex)
    {
        var b = _gameQuery.Board;
        foreach (var cell in b.Cells)
            if (_gameQuery.CanPlace(seat, handIndex, cell.Pos, out _))
                return true;
        return false;
    }
}