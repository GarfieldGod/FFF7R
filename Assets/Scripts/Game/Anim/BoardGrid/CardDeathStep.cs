using System;
using FFF7R;

sealed class CardDeathStep : IAnimStep
{
    readonly CardBoard _board;
    readonly Int2 _pos;
    readonly string _cardCode;

    readonly Action _onFinished;
    GridAnim _anim;
    float _duration = 0;
    float _t;
    bool _detached = false;

    public float HideProgress = 0.66f;
    public float delay = 0.3f;

    public Int2 Pos => _pos;

    public CardDeathStep(CardBoard board, Int2 pos, string cardCode, Action onFinished) {
        _board = board;
        _pos = pos;
        _onFinished = onFinished; 
        _cardCode = cardCode;
    }

    public void Begin()
    {
        _anim = _board[_pos].Anim;
        _anim.CardDeathVFX();
        _duration = _board[_pos].Anim.CardDeathVfxDuration + delay;
    }

    public bool Tick(float dt) { 
        _t += dt; 
        if (!_detached && _anim != null && _anim.CardDeathProgress >= HideProgress)
        {
            _detached = true;
            _board[_pos].DetachCard();
        }
        return _t >= _duration;
    }

    public void Finish()
    {
        if (!_detached) { _detached = true; _board[_pos].DetachCard(); }
        _onFinished?.Invoke();
        _anim?.StopCardDeathVFX();
    }
}
