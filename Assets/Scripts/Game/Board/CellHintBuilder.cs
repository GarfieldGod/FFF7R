using FFF7R;

public static class CellHintBuilder
{
    // ① 悬停棋盘卡：只看效果范围（绿），已落下的卡不再看地形
    public static CellHint[][] BuildScope(BoardSnapshot board, Int2 center, CardDefView def)
    {
        var h = NewGrid(board.Height, board.Width);
        Stamp(h, def?.EffectScope, center, board, true);
        for (int x = 0; x < board.Height; x++)
            for (int y = 0; y < board.Width; y++)
            {
                h[x][y] = h[x][y].WithTint(def?.EffectSign ?? 0).WithShowNumber(false);
            }
        return h;
    }

    // ② 选中未指格：只标可落
    public static CellHint[][] BuildPlayable(BoardSnapshot board, IGameQuery q, PlayerSeat seat, int hand)
    {
        var h = NewGrid(board.Height, board.Width);
        for (int x = 0; x < board.Height; x++)
            for (int y = 0; y < board.Width; y++)
            {
                var c = board[x, y];
                bool ok = q.CanPlace(seat, hand, c.Pos, out _);
                h[x][y] = new CellHint(ok, false, false, false, NumberOf(c, seat));
            }
        return h;
    }

    // ③ 落点预览：范围 + 数值 + 死亡
    public static CellHint[][] BuildPreview(BoardSnapshot before, BoardSnapshot after,
                                            Int2 placed, CardDefView def, IGameQuery q,
                                            PlayerSeat seat, int hand)
    {
        var h = NewGrid(after.Height, after.Width);

        for (int x = 0; x < after.Height; x++)
            for (int y = 0; y < after.Width; y++)
            {
                CellView b = before[x, y], a = after[x, y];

                // 数字：这格打出后的净 buff；染色：这张卡让这格变了多少。
                // 两者必须分开 —— 净 buff 的符号可能和卡的方向相反（比如减益打进
                // 一片 +2 地形里，打出来还是正的），拿它染色就会把减益画成绿。
                bool died = b.CardCode != null && a.CardCode != b.CardCode;
                int na = NumberOf(a, seat);
                int nb = NumberOf(b, seat);

                h[x][y] = new CellHint(
                    canPlace:     q.CanPlace(seat, hand, a.Pos, out _),
                    cardEffected: false,
                    posEffected:  false,
                    hasDeath:     died,
                    buffNumber: na,
                    tint:       def?.EffectSign ?? 0);
            }

        Stamp(h, def?.PosEffect,   placed, after, false);   // 蓝：地形，跳过有卡格
        Stamp(h, def?.EffectScope, placed, after, true);    // 绿：效果，只留有卡格
        return h;
    }

    // 对于空格，表示这一格对当前seat方的卡，能给予的buff数量
    static int NumberOf(CellView c, PlayerSeat seat)
    {
        PlayerSeat who = c.CardCode != null ? c.Owner : seat;
        return who == PlayerSeat.Rival ? c.BuffForRival : c.BuffForPlayer;
    }

    static void Stamp(CellHint[][] h, GridPattern p, Int2 c, BoardSnapshot board, bool asCardEffect)
    {
        if (p == null || p.Width == 0) return;

        int rows = h.Length, cols = h[0].Length;

        for (int gx = 0; gx < p.Width; gx++)
            for (int gy = 0; gy < p.Height; gy++)
            {
                if (p[gx, gy] == 0) continue;

                int row = c.X + (gy - p.CenterY);
                int col = c.Y + (gx - p.CenterX);
                if (row < 0 || row >= rows || col < 0 || col >= cols) continue;

                bool hasCard = board[row, col].CardCode != null;
                if (!asCardEffect && hasCard) continue;   // 地形：有卡格无效；效果：有卡无卡都画

                h[row][col] = asCardEffect ? h[row][col].WithCardEffect()
                                        : h[row][col].WithPosEffect();
            }
    }

    static CellHint[][] NewGrid(int rows, int cols)
    {
        var h = new CellHint[rows][];
        for (int i = 0; i < rows; i++) h[i] = new CellHint[cols];
        return h;
    }
}
