using System;
using FFF7R;

sealed class CardUpgradeStep : IAnimStep
{
    readonly CardBoard _board;
    readonly Int2 _pos;
    readonly int _value;

    readonly Action _onFinished;
    GridAnim _anim;
    float _duration = 0;
    float _t;

    public CardUpgradeStep(CardBoard board, Int2 pos, int value, Action onFinished) {
        _board = board;
        _pos = pos;
        _onFinished = onFinished; 
        _value = value;
    }

    public void Begin()
    {
        _anim = _board[_pos].Anim;
        _anim.CardUpgradeVFX(_value);
        _duration = _value == 0 ? 0 : _anim.CardUpgradeVfxDuration;
    }

    public bool Tick(float dt) { 
        _t += dt; 
        return _t >= _duration;
    }

    public void Finish()
    {
        _onFinished?.Invoke();
        _anim.StopCardUpgradeVFX();
    }
}