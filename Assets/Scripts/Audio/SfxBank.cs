using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一条音效的播放参数。全是数字，改音色不用碰任何代码。
/// </summary>
[Serializable]
public struct SfxDef
{
    public SfxId id;

    /// <summary>
    /// 素材。只有一个就填 1 个；CardPlaceP/E 填 3 个（索引 = 地形等级 - 1）。
    /// 留空表示「还没做」，播放时静默跳过，不会报错。
    /// </summary>
    public AudioClip[] clips;

    public AudioService.Bus bus;

    [Range(0f, 3f)] public float volume;

    /// <summary>pitch 随机区间，(1,1) 表示不抖动。同一个音连播十次不抖会像破音。</summary>
    public Vector2 pitch;

    /// <summary>同 ID 节流，秒。负数 = 用 AudioService 的默认值（0.04）。</summary>
    public float cooldown;

    public AudioClip Pick(int variant)
    {
        if (clips == null || clips.Length == 0) return null;
        if (variant < 0) variant = 0;
        return clips[variant % clips.Length];
    }
}

/// <summary>
/// SfxId → 素材 + 参数的映射表。纯数据，不播放。
/// 在 Project 里右键 Create → FFF7 → Sfx Bank 建一份，然后拖 AudioDirector 上引用。
///
/// 四个数组只是**显示上的分组**（Inspector 的数组没有搜索，30 条挤在一起找不到），
/// 索引是跨组合并的：条目放错组照样能查到，只是你自己找的时候会找不着。
/// 分组边界与 SfxId.cs 里的注释分区严格一致，往组里塞别的类别没有意义。
/// </summary>
[CreateAssetMenu(menuName = "FFF7/Sfx Bank", fileName = "SfxBank")]
public sealed class SfxBank : ScriptableObject
{
    [Header("棋盘（3D，单声道）")]
    [SerializeField] private SfxDef[] board;

    [Header("手牌（2D）")]
    [SerializeField] private SfxDef[] hand;

    [Header("换牌 Mulligan")]
    [SerializeField] private SfxDef[] mulligan;

    [Header("UI / 结算（2D）")]
    [SerializeField] private SfxDef[] ui;

    private readonly Dictionary<SfxId, SfxDef> _index = new Dictionary<SfxId, SfxDef>();
    private bool _built;

    public bool TryGet(SfxId id, out SfxDef def)
    {
        BuildIndex();
        return _index.TryGetValue(id, out def);
    }

    /// <summary>缺素材时静默；只在你主动查的时候才警告，避免每帧刷屏。</summary>
    public bool HasClip(SfxId id)
    {
        return TryGet(id, out SfxDef d) && d.clips != null && d.clips.Length > 0 && d.clips[0] != null;
    }

    /// <summary>已配置的条目数（填了素材的）。调试用。</summary>
    public int Count
    {
        get
        {
            BuildIndex();
            return _index.Count;
        }
    }

    private void BuildIndex()
    {
        if (_built) return;

        _built = true;
        _index.Clear();

        AddGroup(board);
        AddGroup(hand);
        AddGroup(mulligan);
        AddGroup(ui);
    }

    private void AddGroup(SfxDef[] defs)
    {
        if (defs == null) return;

        for (int i = 0; i < defs.Length; i++)
        {
            // 没填素材的条目跳过：那是「留了位还没做」，播放时本来就该静默
            if (defs[i].clips == null || defs[i].id == SfxId.None) continue;

            if (_index.ContainsKey(defs[i].id))
            {
                Debug.LogWarning("[SfxBank] 重复的 SfxId: " + defs[i].id + "（后一条覆盖前一条）");
            }

            _index[defs[i].id] = defs[i];
        }
    }

    /// <summary>Inspector 改完清索引。运行时不会调 OnValidate，所以 _built 只在编辑器里会翻回去。</summary>
    private void OnValidate()
    {
        _built = false;
        _index.Clear();

        ValidateGroup(board);
        ValidateGroup(hand);
        ValidateGroup(mulligan);
        ValidateGroup(ui);
    }

    private static void ValidateGroup(SfxDef[] defs)
    {
        if (defs == null) return;

        for (int i = 0; i < defs.Length; i++)
        {
            SfxDef d = defs[i];

            // 只在「有素材但音量没填」时补 1；想静音就写 0.01，别写 0
            if (d.volume <= 0f && d.clips != null && d.clips.Length > 0) d.volume = 1f;
            if (d.pitch == Vector2.zero) d.pitch = Vector2.one;

            defs[i] = d;
        }
    }
}
