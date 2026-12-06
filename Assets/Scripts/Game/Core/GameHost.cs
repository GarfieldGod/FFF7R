using UnityEngine;
using FFF7R;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Linq;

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

        MatchRequest.Bind(StartMatch);
    }

    GameSetup BuildSetup(MatchDef m, int deckIndex)
    {
        var player = new List<string>();
        foreach (var code in App.Save.CardDeck(deckIndex))
        {
            if (player.Count >= DeckRules.DECK_SIZE) break;
            if (!App.VerifyCardCode(code))
            {
                Debug.LogWarning($"[GameHost] 玩家卡组含无效卡，已跳过：{code}");
                continue;
            }
            player.Add(code);
        }
        if (player.Count != DeckRules.DECK_SIZE)
        {
            Debug.LogWarning($"[GameHost] 卡组不可用：有效卡 {player.Count}/{DeckRules.DECK_SIZE}");
            return null;
        }

        int actualSeed = m == null ? seed : m.seed;
        if (actualSeed == 0) actualSeed = new System.Random().Next(1, int.MaxValue);

        // 对手卡组：预置卡过滤 + 限份，不足再用卡库补齐
        var rival = new List<string>();
        if (m != null) GameFlowUtils.AddPreset(rival, m.rivalPool);
        GameFlowUtils.EnsurePool(rival, new System.Random(actualSeed), allowAdvanced: m.level > 6);

        GameFlowUtils.PreLoadCardAssets(player, rival);
        return new GameSetup(
            playerPool: player, rivalPool: rival,
            boardWidth: boardWidth, boardHeight: boardHeight,
            standardBoard: true, firstSeat: PlayerSeat.Player,
            turnLimit: m == null ? turnLimit : m.turnLimit, seed: m == null ? seed : m.seed);
    }

    void StartMatch(MatchDef match, int deckIndex)
    {
        if (deckIndex < 0 || deckIndex >= DeckRules.DECK_COUNT) {
            Debug.LogWarning("[GameHost] 无效的卡组索引");
            MatchRequest.InterruptMatch();
            return;
        }
        if (App.Save.CardDeck(deckIndex).Count != DeckRules.DECK_SIZE) {
            Debug.LogWarning($"[GameHost] 卡组不可用！卡牌数量必须为 {DeckRules.DECK_SIZE} 张");
            MatchRequest.InterruptMatch();
            return;
        }

        var setup = BuildSetup(match, deckIndex);
        if (setup == null)
        {
            Debug.LogWarning("[GameHost] 无法创建对局");
            MatchRequest.InterruptMatch();
            return;
        }
        StartGame(setup);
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
    void OnDestroy() { MatchRequest.Unbind(StartMatch); _boot.Dispose(); _runtime.Dispose(); }
}
