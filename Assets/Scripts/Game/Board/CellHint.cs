// Assets/Scripts/Game/Board/CellHint.cs
using UnityEngine;

public readonly struct CellHint
{
    public readonly bool canPlace;       // 外部设置：这格能不能落
    public readonly bool cardEffected;   // Stamp：卡效果范围
    public readonly bool posEffected;    // Stamp：地形范围
    public readonly bool hasDeath;       // before/after 比对：卡会死
    public readonly int  buffNumber;     // 该格净数值（显示用，0 = 不显示）
    public readonly bool showNumber;     // 是否显示数值
    public readonly int  tint;           // 染色方向：+1 增益 / -1 减益 / 0 = 不染色
    public readonly int  key;

    public static readonly CellHint None = default;

    public CellHint(bool canPlace, bool cardEffected, bool posEffected,
                    bool hasDeath, int buffNumber, bool showNumber = true, int tint = 0)
    {
        this.canPlace     = canPlace;      // 这一格是否可下
        this.cardEffected = cardEffected;  // 这一格是否被选中的卡的卡片效果影响
        this.posEffected  = posEffected;   // 这一格是否被选中的卡的地形效果影响
        this.hasDeath     = hasDeath;      // 这一格是否会被选中卡的卡片效果杀死
        this.buffNumber   = buffNumber;    // 这一格的净数值
        this.showNumber   = showNumber;    // 这一格是否显示数值
        this.tint         = tint;          // 这一格的染色方向，取决于卡片的buff是正面的还是负面的

        // n：8 bit（0 = 无数字，其余 Clamp 到 -127..127 后 +128）
        // t：2 bit（0 中性 / 1 增益 / 2 减益）
        int n = buffNumber == 0 ? 0 : Mathf.Clamp(buffNumber, -127, 127) + 128;
        int t = tint > 0 ? 1 : tint < 0 ? 2 : 0;
        int boolNum = 5; // 5个bool值
        key = (n << boolNum)
            | (t << boolNum + 8) // n是8bit
            | (canPlace     ? 1 : 0)
            | (cardEffected ? 2 : 0)
            | (posEffected  ? 4 : 0)
            | (hasDeath     ? 8 : 0)
            | (showNumber   ? 16 : 0);
    }

    public CellHint WithCanPlace()     => new CellHint(true,  cardEffected, posEffected, hasDeath, buffNumber, showNumber, tint);
    public CellHint WithCardEffect()   => new CellHint(canPlace, true,  posEffected, hasDeath, buffNumber, showNumber, tint);
    public CellHint WithPosEffect()    => new CellHint(canPlace, cardEffected, true,  hasDeath, buffNumber, showNumber, tint);
    public CellHint WithDeath()        => new CellHint(canPlace, cardEffected, posEffected, true, buffNumber, showNumber, tint);
    public CellHint WithNumber(int n)  => new CellHint(canPlace, cardEffected, posEffected, hasDeath, n, showNumber, tint);
    public CellHint WithShowNumber(bool v) => new CellHint(canPlace, cardEffected, posEffected, hasDeath, buffNumber, v, tint);
    public CellHint WithTint(int t)    => new CellHint(canPlace, cardEffected, posEffected, hasDeath, buffNumber, showNumber, t);
}
