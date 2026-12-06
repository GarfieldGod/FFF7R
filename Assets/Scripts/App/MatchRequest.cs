using System;

public static class MatchRequest
{
    public static event Action<MatchDef, int> Requested;
    public static event Action Cancelled;
    // 由 MatchFlow 订阅, 触发转场和开始
    public static event Action DeckConfirmed;
    public static event Action Quit;
    public static event Action<MatchDef> Cleared;

    public static void StartMatch(MatchDef matchDef, int deckIndex) => Requested?.Invoke(matchDef, deckIndex);
    public static void ConfirmDeck() => DeckConfirmed?.Invoke();
    public static void CancelMatch() => Cancelled?.Invoke();
    public static void QuitMatch() => Quit?.Invoke();
    public static void MatchCleared(MatchDef matchDef) => Cleared?.Invoke(matchDef);

    public static void Bind(Action<MatchDef, int> handler)
    {
        Requested -= handler;          // 防重复绑定
        Requested += handler;
    }

    public static void Unbind(Action<MatchDef, int> handler) => Requested -= handler;
}
