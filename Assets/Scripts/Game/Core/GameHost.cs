using UnityEngine;
using FFF7R;
using System.Collections.Generic;
using System.Text.RegularExpressions;

public sealed class GameHost : MonoBehaviour
{
    [Header("对局参数")]
    [SerializeField] private int boardWidth = 3;
    [SerializeField] private int boardHeight = 5;
    [SerializeField] private int turnLimit = 0;
    [SerializeField] private int seed = 0;

    [Header("视图")]
    [SerializeField] private CardBoard board;
    [SerializeField] private CardSelector[] hands;
    [SerializeField] private ResultPanel resultPanel;
    [SerializeField] private GamingPanel gamingPanel;
    [SerializeField] private ReDispensePanel reDispensePanel;

    [Header("卡牌确认")]
    [SerializeField] private CardPage cardConfirmPanel;
    [SerializeField] TriggerButton navButton;

    private GameBootstrap _boot;
    private GameRuntime _runtime;
    private TurnCoordinator _turn;

    void Awake()
    {
        FFF7RCore.Log.PrintToConsole = false;

        var localAct = new LocalPlayerActionSource(hands[0]);
        var aiAct = new DelayedActionSource(new AiActionSource(hands[1]), 3f);

        _boot = new GameBootstrap();
        _runtime = new GameRuntime();
        _turn    = new TurnCoordinator(_runtime, new ISeatActionSource[] {null, localAct, aiAct});

        _runtime.Register(board);
        _runtime.Register(hands[0]);
        _runtime.Register(hands[1]);

        _boot.SessionCreated += _runtime.Bind;
        _boot.SessionDisposed += _runtime.Dispose;

        _turn.TurnBegan += gamingPanel.OnTurnBegin;
        _turn.MatchEnded += gamingPanel.OnMatchEnd;
        _turn.MatchEnded += resultPanel.OnMatchEnd;
        _turn.MatchStarted += resultPanel.OnMatchStart;

        gamingPanel.PassRequested += localAct.RequestPass;
        reDispensePanel.ReDispenseRequested += SubmitReDispense;
        board.Anim = _runtime.Anim;

        navButton.OnClick += StartMatch;
    }

    private static void PreLoadCardAssets(IReadOnlyList<string> PlayerPool, IReadOnlyList<string> RivalPool)
    {
        foreach (var code in PlayerPool) GameAssets.Sprites.Request(code, _ => { });
        foreach (var code in RivalPool)  GameAssets.Sprites.Request(code, _ => { });
    }

    GameSetup BuildSetup(int deckIndex, MatchDef m)
    {
        var player = App.Save.CardDeck(deckIndex);
        var rival = m == null ? player : (m.rivalHand != null && m.rivalHand.Count > 0) ? m.rivalHand : m.rivalPool;
        PreLoadCardAssets(player, rival);
        return new GameSetup(
            playerPool: player, rivalPool: rival,
            boardWidth: boardWidth, boardHeight: boardHeight,
            standardBoard: true, firstSeat: PlayerSeat.Player,
            turnLimit: m == null ? turnLimit : m.turnLimit, seed: m == null ? seed : m.seed);
    }

    void StartMatch(TriggerButton button)
    {
        if (App.Save.CardDeck(cardConfirmPanel.CurrentIndex).Count != DeckRules.DECK_SIZE)
        {
            Debug.LogWarning($"[GameHost] 卡组不可用！卡牌数量必须为 {DeckRules.DECK_SIZE} 张");
            return;
        }

        var match = MatchRequest.Take();
        if (match == null) Debug.LogWarning("[GameHost] 无 MatchRequest，使用调试配置");

        var setup = BuildSetup(cardConfirmPanel.CurrentIndex, match);
        StartGame(setup);
        cardConfirmPanel.gameObject.SetActive(false);
    }

    public void StartGame(GameSetup setup)
    {
        _boot.Create(setup);
        reDispensePanel.OnStageChanged(MatchStatus.ReDispense);
    }

    public void SubmitReDispense()
    {
        if (_boot.Session == null) return;
        if (_boot.Session.State.Status != MatchStatus.ReDispense) return;

        if (!_boot.ReDispense(
            hands[0].TakeReDispense(), 
            new List<int>() // AI 先不换
            ))
            return;

        _runtime.Refresh();        // ReDispense 不 raise 事件，必须手动刷新
        if (!_boot.Start()) return;

        reDispensePanel.OnStageChanged(MatchStatus.Gaming);
    }

    void Update() {
        _runtime.Anim.Tick(Time.deltaTime);
        _turn.Tick(); // 逻辑：先跑
    }
    // LateUpdate 留给 view（CardSelector / CardMotion）
    void OnDestroy() { _boot.Dispose(); _runtime.Dispose(); }
}
