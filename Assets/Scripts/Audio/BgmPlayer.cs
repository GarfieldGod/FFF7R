using System;
using UnityEngine;
using UnityEngine.Audio;

public enum BgmId
{
    None = 0,
    Prepare = 1,      // 确认卡组 → 重抽阶段（bgm_CardGame_Menu）
    Combat = 2,       // 重抽完成 → 对局（InGame_001/002/003 顺序循环）
    ResultWin = 3,
    ResultLose = 4,
    ResultDraw = 5,
}

/// <summary>一组曲目。loop = false 用于结算音乐：最后一首播完淡出停。</summary>
[Serializable]
public sealed class BgmSet
{
    public BgmId id;
    public AudioClip[] tracks;
    public bool loop = true;
}

/// <summary>
/// 背景音乐。跟一次性音效完全分开：
///   · 不走 AudioService 的 20 个池 —— BGM 要整段长播、要列表循环、要专用总线
///   · 不用 AudioSource.loop —— 「列表循环」由代码在曲末切下一首
///   · 两个 AudioSource 轮换，曲末交叉淡化，避免硬切的断口
///   · 组与组之间切换也走同一条淡化，不会「啪」一声换曲
///
/// Play(id) 幂等：同一个组正在播就什么都不做（重开一局 / 重抽面板反复开都不会重启音乐）。
/// </summary>
public sealed class BgmPlayer : MonoBehaviour
{
    [Header("总线")]
    [SerializeField] private AudioMixerGroup bgmGroup;

    [Header("各组曲目")]
    [SerializeField] private BgmSet[] sets;

    [Range(0f, 1f)]
    [SerializeField] private float volume = 0.6f;

    [Tooltip("切换时的交叉淡化时长（秒）。0 = 硬切。")]
    [SerializeField] private float crossfade = 0.8f;

    [Tooltip("Stop() 时的淡出时长（秒）。")]
    [SerializeField] private float stopFade = 0.4f;

    /// <summary>跨场景常驻，场景内的代码靠它访问。</summary>
    public static BgmPlayer I { get; private set; }

    private AudioSource _a, _b;
    private bool _useA = true;
    private bool _playing;

    private BgmSet _set;
    private BgmId _currentId = BgmId.None;
    private int _index;

    private float _xFadeT = -1f;      // >= 0 表示正在交叉淡化
    private float _stopT = -1f;       // >= 0 表示正在淡出停止
    private float _stopFromA, _stopFromB;

    /// <summary>当前发声的那个 source（交叉淡化期间是正在退出的那个）。</summary>
    private AudioSource Cur { get { return _useA ? _a : _b; } }
    private AudioSource Next { get { return _useA ? _b : _a; } }

    public bool IsPlaying { get { return _playing; } }
    public BgmId Current { get { return _currentId; } }

    private void Awake()
    {
        if (I != null && I != this)
        {
            Destroy(gameObject);          // 后加载的那份自杀（子物体上的 source 一起走）
            return;
        }

        I = this;
        _a = MakeSource("bgm_a");
        _b = MakeSource("bgm_b");
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
    }

    private AudioSource MakeSource(string n)
    {
        GameObject go = new GameObject(n);
        go.transform.SetParent(transform, false);

        AudioSource s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = false;                   // 列表循环靠代码切
        s.volume = 0f;
        s.spatialBlend = 0f;              // 音乐永远 2D
        s.outputAudioMixerGroup = bgmGroup;
        return s;
    }

    /// <summary>切到某一组曲目。该组已在播 → 不动。</summary>
    public void Play(BgmId id)
    {
        if (id == BgmId.None) { Stop(); return; }
        if (id == _currentId && _playing) return;

        BgmSet set = Find(id);
        if (set == null || set.tracks == null || set.tracks.Length == 0)
        {
            Debug.LogWarning("[BgmPlayer] 没有配置曲目: " + id);
            return;
        }

        // 正在淡出停止时被要求切曲：先把淡出收干净。
        // 否则下面的交叉淡化会拿一条正在减音量的 source 当起点，音量瞬间弹回满再往下降（听感一声「噗」）。
        if (_stopT >= 0f) HardStop();

        _set = set;
        _currentId = id;
        _index = 0;
        _stopT = -1f;
        _xFadeT = -1f;

        if (!_playing)
        {
            _playing = true;
            AudioSource src = Cur;
            src.Stop();
            src.clip = set.tracks[0];
            src.volume = volume;
            src.Play();
        }
        else
        {
            StartOnNext(set.tracks[0]);   // 从别的组切过来：交叉淡化
        }
    }

    /// <summary>淡出停止。fade = 0 → 立即停；不传 → 用 stopFade。</summary>
    public void Stop(float fade = -1f)
    {
        if (!_playing) return;

        float f = fade >= 0f ? fade : stopFade;
        if (f <= 0f) { HardStop(); return; }

        _stopFromA = _a.volume;
        _stopFromB = _b.volume;
        _stopT = 0f;
        _xFadeT = -1f;                    // 放弃正在进行的交叉淡化
    }

    private void HardStop()
    {
        _a.Stop();
        _b.Stop();
        _a.volume = 0f;
        _b.volume = 0f;
        _playing = false;
        _currentId = BgmId.None;
        _xFadeT = -1f;
        _stopT = -1f;
    }

    private void Update()
    {
        if (!_playing || _set == null || _set.tracks == null || _set.tracks.Length == 0) return;

        // 音乐不受 timeScale 影响：暂停菜单里也要继续放、继续淡
        float dt = Time.unscaledDeltaTime;

        // ① 淡出停止优先
        if (_stopT >= 0f)
        {
            _stopT += dt;
            float k = Mathf.Clamp01(_stopT / Mathf.Max(0.01f, stopFade));
            _a.volume = Mathf.Lerp(_stopFromA, 0f, k);
            _b.volume = Mathf.Lerp(_stopFromB, 0f, k);
            if (k >= 1f) HardStop();
            return;
        }

        // ② 交叉淡化推进
        if (_xFadeT >= 0f)
        {
            _xFadeT += dt;
            float k = Mathf.Clamp01(_xFadeT / Mathf.Max(0.01f, crossfade));
            Cur.volume = volume * (1f - k);
            Next.volume = volume * k;

            if (k >= 1f)
            {
                Cur.Stop();
                _useA = !_useA;           // 交棒
                _xFadeT = -1f;
            }
            return;
        }

        // ③ 判断该切下一首：剩余时长进入淡化窗口（提前 overlap），或已经播完（crossfade = 0 走这条）
        AudioSource src = Cur;
        if (src.clip == null) return;

        // 窗口不超过半首：短素材（< 2×crossfade）否则一开播就满足条件，会疯狂轮转
        float window = Mathf.Min(src.clip.length * 0.5f, Mathf.Max(0.05f, crossfade));
        float remain = src.clip.length - src.time;
        if (!src.isPlaying || remain <= window)
            Advance();
    }

    /// <summary>列表内前进一首；到末尾按 loop 决定回到开头还是停下。</summary>
    private void Advance()
    {
        int len = _set.tracks.Length;
        if (len == 0) { HardStop(); return; }

        if (_index + 1 >= len)
        {
            if (!_set.loop) { Stop(); return; }   // 结算类：最后一首播完淡出
            _index = 0;
        }
        else
        {
            _index++;
        }

        StartOnNext(_set.tracks[_index]);
    }

    /// <summary>在「备用的那个」source 上起播，然后交叉淡化过去。</summary>
    private void StartOnNext(AudioClip clip)
    {
        AudioSource nxt = Next;
        nxt.Stop();
        nxt.clip = clip;
        nxt.volume = 0f;
        nxt.Play();

        if (crossfade <= 0f)
        {
            Cur.Stop();
            nxt.volume = volume;
            _useA = !_useA;
            _xFadeT = -1f;
            return;
        }

        _xFadeT = 0f;
    }

    private BgmSet Find(BgmId id)
    {
        if (sets == null) return null;
        for (int i = 0; i < sets.Length; i++)
            if (sets[i] != null && sets[i].id == id) return sets[i];
        return null;
    }
}
