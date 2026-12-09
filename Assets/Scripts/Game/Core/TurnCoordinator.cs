using FFF7R;
using System;

public class TurnCoordinator
{
    readonly GameRuntime _runtime;
    readonly ISeatActionSource[] _sources;
    readonly SeatPlayer[] _seats = new SeatPlayer[3];

    int _lastTurn = -1;
    bool _ended = false;

    public bool Suspended { get; set; }

    public event Action<IGameQuery> TurnBegan;
    public event Action<IGameQuery> TurnEnd;
    public event Action<IGameQuery> MatchStarted;
    public event Action<IGameQuery> MatchEnded;

    public TurnCoordinator(GameRuntime runtime, ISeatActionSource[] sources)
    {
        _runtime = runtime;
        _sources = sources;
        _seats[(int)PlayerSeat.Player] = new SeatPlayer(PlayerSeat.Player);
        _seats[(int)PlayerSeat.Rival]  = new SeatPlayer(PlayerSeat.Rival);
    }

    public void Tick()
    {
        if (Suspended) return;
        if (_runtime == null || _runtime.IsBusy) return;
        if (_runtime.Query == null) return;

        if (_runtime.Anim == null || _runtime.Anim.IsBusy) return;

        var st = _runtime.Query.State;

        if (st.IsOver)
        {
            if (!_ended) { _ended = true; MatchEnded?.Invoke(_runtime.Query); }
            return;
        }
        if (!st.IsGaming) return;

        var seat = _seats[(int)st.Current];
        var actionSrc = _sources[(int)st.Current];

        if (st.Turns != _lastTurn)
        {
            if (st.Turns == 0) { MatchStarted?.Invoke(_runtime.Query); }
            _lastTurn = st.Turns;
            TurnBegan?.Invoke(_runtime.Query);
            seat.OnTurnStart(actionSrc);
        }

        seat.Tick(_runtime.Query, _runtime, actionSrc);

        var newSt = _runtime.Query.State;
        if (st.Turns != newSt.Turns)
        {
            TurnEnd?.Invoke(_runtime.Query);
            seat.OnTurnEnd(actionSrc);
        }
    }

    public void Reset()
    {
        _lastTurn = -1;
        _ended = false;
    }
}
