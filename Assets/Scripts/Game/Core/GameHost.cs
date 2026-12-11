using UnityEngine;
using FFF7R;
using System.Collections.Generic;
using FFF7R.Localization;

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
    [SerializeField] private MatchHUD hud;

    private GameBootstrap _boot;
    private GameRuntime _runtime;
    private TurnCoordinator _turn;
    private MatchDef _match;
    private int _deckIndex = -1;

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

        _turn.MatchStarted += hud.OnMatchStart;
        _turn.MatchEnded += hud.OnMatchEnd;
        _turn.MatchEnded += OnMatchEnd;
        _turn.TurnBegan += hud.OnTurnStart;

        hud.PassRequested += localAct.RequestPass;
        hud.ReDispenseRequested += SubmitReDispense;
        hud.RequestRestart += RestartMatch;
        hud.RequestQuit += QuitMatch;
        hud.PauseChanged += OnPauseChanged;
        hud.OnCountLineStart += board.DoLineScoreFx;
        board.Anim = _runtime.Anim;

        MatchRequest.Bind(StartMatch);
    }

    GameSetup BuildSetup(MatchDef m, int deckIndex)
    {
        int actualSeed = m == null ? seed : m.seed;
        if (actualSeed == 0) actualSeed = new System.Random().Next(1, int.MaxValue);

        var player = new List<string>();
        if (m != null) {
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
        } 
        else
        {
            player.AddRange(new string[] { "Card048", "Card001", "Card001","Card006", "Card013", "Card026", "Card061" });
        }

        // 对手卡组：预置卡过滤 + 限份，不足再用卡库补齐
        var rival = new List<string>();
        if (m != null)
        {
            GameFlowUtils.AddPreset(rival, m.rivalPool);
            GameFlowUtils.EnsurePool(rival, new System.Random(actualSeed), allowAdvanced: m == null ?  true : m.level > 6);
        }

        GameFlowUtils.PreLoadCardAssets(player, rival);
        return new GameSetup(
            playerPool: player, rivalPool: rival,
            boardWidth: boardWidth, boardHeight: boardHeight,
            standardBoard: true, firstSeat: PlayerSeat.Player,
            turnLimit: m == null ? turnLimit : m.turnLimit, seed: m == null ? seed : m.seed);
    }

    void StartMatch(MatchDef match, int deckIndex)
    {
        _match = match;
        _deckIndex = deckIndex;
        if (deckIndex < 0 || deckIndex >= DeckRules.DECK_COUNT) {
            Debug.LogWarning("[GameHost] 无效的卡组索引");
            QuitMatch();
            return;
        }
        if (App.Save.CardDeck(deckIndex).Count != DeckRules.DECK_SIZE) {
            Debug.LogWarning($"[GameHost] 卡组不可用！卡牌数量必须为 {DeckRules.DECK_SIZE} 张");
            QuitMatch();
            return;
        }

        hud.SetPlayerAndRival(App.Save.Username, match == null ? "Rival" : Loc.LevelRival(match.id));

        var setup = BuildSetup(match, deckIndex);
        if (setup == null)
        {
            Debug.LogWarning("[GameHost] 无法创建对局");
            QuitMatch();
            return;
        }
        StartGame(setup);
    }

    public void StartGame(GameSetup setup)
    {
        _turn.Reset();
        _boot.Create(setup);
        hud.ResetState();
        hud.OnStageChanged(MatchStatus.ReDispense);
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

        if (!_boot.Start()) return;
        _runtime.Refresh();        // ReDispense 不 raise 事件，必须手动刷新

        hud.OnStageChanged(MatchStatus.Gaming);
    }

    void OnMatchEnd(IGameQuery q)
    {
        if (_match == null) return;
        if (App.Save.IsCleared(_match.id)) return;
        if (q.State.Winner == PlayerSeat.Player)
            MatchRequest.MatchCleared(_match);
    }

    public void RestartMatch()
    {
        if (_deckIndex < 0) { Debug.LogWarning("[GameHost] 没有可重开的对局"); return; }
        StartMatch(_match, _deckIndex);
    }

    public void QuitMatch()
    {
        if (_match == null) { Debug.LogWarning("[GameHost] 无对局上下文，忽略退出"); return; }
        _match = null;
        MatchRequest.QuitMatch();
    }

    void OnPauseChanged(bool paused)
    {
        for (int i = 0; i < hands.Length; i++) hands[i].InputBlocked = paused;
        _turn.Suspended = paused;
    }

    void Update() {
        _runtime.Anim.Tick(Time.deltaTime);
        _turn.Tick(); // 逻辑：先跑
    }

    // LateUpdate 留给 view（CardSelector / CardMotion）
    void OnDestroy() { MatchRequest.Unbind(StartMatch); _runtime.Dispose(); _boot.Dispose(); }
}
