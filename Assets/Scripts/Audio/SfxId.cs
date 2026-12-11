/// <summary>
/// 语义 ID。名字描述「发生了什么」，不描述素材文件名——
/// 换素材、换音色、改映射都只动 SfxBank，调用方一行不用改。
///
/// 素材来源（Assets/AudioAssets/InGame/）见 SfxBank 的注释表。
/// </summary>
public enum SfxId
{
    None = 0,

    // ── 棋盘（3D，单声道）────────────────────────
    CardPlaceP,      // Set_PC_R1/R2/R3      落子，按落点格地形等级 1..3 取变体
    CardPlaceE,      // Set_Enemy_R1/R2/R3
    CardDrag,        // Set_Select_000       在棋盘上拖动，跟「悬浮格变化」触发
    CardDeath,       // CardDead
    GridUpP,         // Flag_OverWrite_PC    地形归属变化，按施加方区分
    GridUpE,         // Flag_OverWrite_Enemy
    BuffUp,          // SpecialEffect_Buff
    BuffDown,        // SpecialEffect_Debuff
    SpecialOther,    // SpecialEffect_Other
    InvalidInput,    // InvalidInput         非法落子

    // ── 手牌 ────────────────────────────────────
    HandHover,       // Hover
    HandSelect,      // Select
    HandUnselect,    // UnSelect
    CardDraw,        // CardDraw

    // ── 换牌（Mulligan）──────────────────────────
    MulliganSelect,  // Mulligan_Select
    MulliganCancel,  // Mulligan_Cancel
    MulliganFinish,  // Mulligan_Finish

    // ── UI / 结算（2D）───────────────────────────
    UiClick,         // 暂时用 Mulligan_Select
    ScoreTick,       // ScoreCount           33ms，结算数字跳动
    ScoreVanish,     // ScoreVanished        落后方分数格消失
    TurnTip,         // TurnTip
    Pass,            // Pass
    StartGame,       // StartGame
    ResultWinUI,     // Result_Win_UI
    ResultWinFire,   // Result_Win_Fire      比 UI 版晚约 0.5s
    ResultLoseUI,    // Result_Lose_UI
    ResultLoseFire,  // Result_Lose_Fire
    ResultDraw,      // Result_Draw_UI
    ResultNewCard,   // Result_NewCard
    ResultCardData,  // Result_CardData
}
