public static class MatchRequest
{
    static MatchDef _pending;
    public static void Set(MatchDef m) => _pending = m;
    public static MatchDef Take() { var m = _pending; _pending = null; return m; }
}
