using FFF7R;
using UnityEngine;

/// <summary>
/// 把「动画走到哪一步」翻译成「播哪个音」。
/// 唯一知道「卡牌落地该播什么」的地方——各个 step 本身不含任何音频代码
/// （CardPlacedStep 只抛一个 Landed 事件，不关心谁听）。
/// </summary>
public sealed class AudioDirector : MonoBehaviour
{
    [SerializeField] private AudioService audio;
    [SerializeField] private SfxBank bank;
    [SerializeField] private CardBoard board;

    private CardPlacedStep _landing;
    private bool _hooked;

    /// <summary>
    /// 2D + panStereo 的左右量。相机固定、只有一块棋面：3D 线性衰减下各格到相机的距离
    /// 只差约 0.7 单位（≈0.15 dB，听不出来），所以不用 3D 定位，改用 pan 表达「谁打出的」。
    /// </summary>
    private const float PanSelf  =  0.28f;
    private const float PanRival = -0.28f;

    private static float PanOf(PlayerSeat seat)
    {
        if (seat == PlayerSeat.Player) return PanSelf;
        if (seat == PlayerSeat.Rival)  return PanRival;
        return 0f;
    }

    /// <summary>场景内的唯一实例。手牌/UI 这些「不在 AnimStep 里」的交互靠它直达音频层。</summary>
    public static AudioDirector I { get; private set; }

    private AudioService Svc
    {
        get { return audio != null ? audio : AudioService.I; }
    }

    private void Start()
    {
        I = this;
        Hook();
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
        Unhook();
    }

    // ── 手牌：2D，不传坐标 ────────────────────────────
    public void HandHover() { Play(SfxId.HandHover); }
    public void HandSelect() { Play(SfxId.HandSelect); }
    public void HandUnselect() { Play(SfxId.HandUnselect); }
    public void CardDraw() { Play(SfxId.CardDraw); }

    // ── 换牌 ──────────────────────────────────────────
    public void MulliganSelect() { Play(SfxId.MulliganSelect); }
    public void MulliganCancel() { Play(SfxId.MulliganCancel); }
    public void MulliganFinish() { Play(SfxId.MulliganFinish); }

    // ── 拖拽 / 输入 ───────────────────────────────────
    /// <summary>拖动跨格才调（不是每帧）。同格每帧播会糊成一片噪声墙。</summary>
    public void CardDrag() { Play(SfxId.CardDrag); }
    /// <summary>非法落子 / 点一张打不出的卡。</summary>
    public void InvalidInput() { Play(SfxId.InvalidInput); }

    // ── UI / 流程（2D）────────────────────────────────
    public void UiClick() { Play(SfxId.UiClick); }
    public void Pass() { Play(SfxId.Pass); }
    public void TurnTip() { Play(SfxId.TurnTip); }
    public void StartGame() { Play(SfxId.StartGame); }

    // ── 结算 ──────────────────────────────────────────
    /// <summary>结算数字滚动。每变一次调一次，密度由 Bank 的 cooldown 压。</summary>
    public void ScoreTick() { Play(SfxId.ScoreTick); }
    /// <summary>落后一方的分数格消失。</summary>
    public void ScoreVanish() { Play(SfxId.ScoreVanish); }
    public void ResultWin() { Play(SfxId.ResultWinUI); }
    public void ResultLose() { Play(SfxId.ResultLoseUI); }
    public void ResultDraw() { Play(SfxId.ResultDraw); }

    /// <summary>重开一局不会换队列，所以只需要挂一次；换过队列再调用一次即可。</summary>
    public void Hook()
    {
        if (_hooked || board == null || board.Anim == null) return;
        board.Anim.OnStepBegin += OnStepBegin;
        _hooked = true;
    }

    public void Unhook()
    {
        if (!_hooked) return;
        if (board != null && board.Anim != null) board.Anim.OnStepBegin -= OnStepBegin;
        _hooked = false;
    }

    private void OnStepBegin(IAnimStep step)
    {
        switch (step)
        {
            case CardDeathStep _:
                // step 里没有 Owner（只有 Pos），死亡当格属性变化处理，居中
                Play(SfxId.CardDeath);
                break;

            case CardUpgradeStep u:
                if (u.Value > 0) Play(SfxId.BuffUp);
                else if (u.Value < 0) Play(SfxId.BuffDown);
                // Value == 0 什么都不播：那是「状态动过但净战力没变」，不是一次可见的变化
                break;

            case CellUpgradeStep c:
                PlayGridUp(c);
                break;

            case CardPlacedStep p:
                // 落地不在这一步播——Begin 时卡还在飞。挂它自己的 Landed 回调。
                _landing = p;
                p.Landed -= OnLanded;
                p.Landed += OnLanded;
                break;
        }
    }

    private void OnLanded()
    {
        CardPlacedStep p = _landing;
        if (p == null) return;

        _landing = null;
        p.Landed -= OnLanded;

        // TODO 地形等级：等 ChessPlacedEvent 带上落子前该格的 Level 后，
        //      把 variant: 0 改成 variant: 该格 Level - 1。
        Play(p.Owner == PlayerSeat.Player ? SfxId.CardPlaceP : SfxId.CardPlaceE,
             pan: PanOf(p.Owner), variant: 0);
    }

    /// <summary>一整步只播一次。deltas 里可能 1~3 个格（还混着双方），逐格播会连响三声。</summary>
    private void PlayGridUp(CellUpgradeStep step)
    {
        if (step.Cells == null || step.Cells.Count == 0) return;

        CellDelta first = step.Cells[0];
        Play(first.Owner == PlayerSeat.Player ? SfxId.GridUpP : SfxId.GridUpE,
             pan: PanOf(first.Owner));
    }

    private void Play(SfxId id, Vector3? pos = null, int variant = 0, float pan = 0f)
    {
        AudioService svc = Svc;
        if (svc == null || bank == null) return;
        if (!bank.TryGet(id, out SfxDef def)) return;

        AudioClip clip = def.Pick(variant);
        if (clip == null) return;                     // 素材还没填：静默，不报错

        Vector2? pitch = def.pitch == Vector2.zero ? (Vector2?)null : def.pitch;
        float volume = def.volume <= 0f ? 1f : def.volume;
        float cooldown = def.cooldown <= 0f ? -1f : def.cooldown;   // 0 → 用 AudioService 的默认节流

        svc.Play(clip, def.bus, volume, pitch, cooldown, pos, pan);
    }

    /// <summary>3D 备用：整个工程现在都不传坐标，保留是为了以后真需要空间化时不用改结构。</summary>
    private Vector3 Pos(Int2 p)
    {
        return board != null ? board[p].transform.position : Vector3.zero;
    }
}
