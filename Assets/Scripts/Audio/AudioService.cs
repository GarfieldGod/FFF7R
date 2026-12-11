using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// 唯一播放入口。只管「怎么播」，不认识任何具体音效
/// （SfxId → 哪个 clip、多大音量、多少 pitch 抖动，都在 SfxBank 里）。
///
/// 用 AudioSource 池而不是 AudioSource.PlayOneShot：
/// PlayOneShot 只能逐次给 volumeScale，pitch 却只能改 source 本身，
/// 叠播时没法单独控制参数。
/// </summary>
public sealed class AudioService : MonoBehaviour
{
    /// <summary>声音走哪条总线。</summary>
    public enum Bus { Sfx, Ui }

    [Header("Mixer 分组")]
    [SerializeField] private AudioMixer mixer;        // 用于 SetVolume，可以留空
    [SerializeField] private AudioMixerGroup sfxGroup;
    [SerializeField] private AudioMixerGroup uiGroup;

    [Header("池")]
    [SerializeField] private int poolSize = 20;
    [SerializeField] private float minDistance = 2f;
    [SerializeField] private float maxDistance = 25f;

    [Header("节流")]
    // 同一个 clip 在这个时间内重复触发会被丢掉。连锁 buff 一次响 8 下就靠它压住。
    [SerializeField] private float defaultCooldown = 0.04f;

    private AudioSource[] _pool;
    private readonly Dictionary<AudioClip, float> _lastPlay = new Dictionary<AudioClip, float>();
    private int _cursor;
    private bool _paused;

    public static AudioService I { get; private set; }

    private void Awake()
    {
        // 单例
        if (I != null && I != this)
        {
            Destroy(gameObject);
            return;
        }

        I = this;
        BuildPool();
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
    }

    private void BuildPool()
    {
        if (poolSize < 1) poolSize = 1;

        _pool = new AudioSource[poolSize];
        for (int i = 0; i < poolSize; i++)
        {
            GameObject go = new GameObject("sfx_" + i);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;               // 默认 2D，播放时按需改
            _pool[i] = src;
        }
    }

    /// <summary>
    /// 播一次。pos 为空 → 2D（用 pan 做左右）；给了世界坐标 → 3D 定位。
    /// pitch 为空 → 直接用 1（不做抖动）。pan 只在 2D 时生效，-1 全左 … +1 全右。
    /// </summary>
    public void Play(AudioClip clip, Bus bus, float volume = 1f,
                     Vector2? pitch = null, float cooldown = -1f,
                     Vector3? pos = null, float pan = 0f)
    {
        if (clip == null || _pool == null) return;

        if (IsThrottled(clip, cooldown)) return; // cd中

        // 暂停中不要占用 source：连属性都别改，否则解冻后会把没播出来的那一条接着播
        // （节流表上面已经更新过，所以不会在解冻瞬间连响）
        if (_paused) return;

        AudioSource src = Rent();

        src.Stop();
        src.clip = clip;
        src.outputAudioMixerGroup = bus == Bus.Ui ? uiGroup : sfxGroup;
        src.volume = Mathf.Clamp01(volume);
        src.pitch = pitch.HasValue
            ? Random.Range(pitch.Value.x, pitch.Value.y)
            : 1f;

        if (pos.HasValue)
        {
            src.transform.position = pos.Value;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = minDistance;
            src.maxDistance = maxDistance;
            src.panStereo = 0f;                  // 左右交给空间化；清掉这个 source 上一轮的残留
        }
        else
        {
            src.spatialBlend = 0f;
            src.panStereo = Mathf.Clamp(pan, -1f, 1f);
        }

        src.Play();
    }

    /// <summary>
    /// 借一个 source。两级策略，避免「20 个都在响 → 直接抢 _cursor 那条」把长音砍掉：
    ///   ① 从 _cursor 往后找第一个空闲的（公平轮转，不会总用同一条）
    ///   ② 全在响 → 抢「离播完最近」的那条，损失最小
    /// 20 条同时响的场景只有连锁 buff 的极端情况，正常一局最多 5~6 条。
    /// </summary>
    private AudioSource Rent()
    {
        AudioSource fallback = null;
        float bestRemain = float.MaxValue;

        for (int i = 0; i < _pool.Length; i++)
        {
            int k = (_cursor + i) % _pool.Length;
            AudioSource s = _pool[k];
            if (s == null) continue;

            if (!s.isPlaying)
            {
                _cursor = (k + 1) % _pool.Length;
                return s;
            }

            float remain = s.clip != null ? s.clip.length - s.time : 0f;
            if (remain < bestRemain)
            {
                bestRemain = remain;
                fallback = s;
            }
        }

        return fallback != null ? fallback : _pool[_cursor];
    }

    // 是否处于cd状态
    private bool IsThrottled(AudioClip clip, float cooldown)
    {
        float cd = cooldown >= 0f ? cooldown : defaultCooldown;
        if (cd <= 0f) return false;

        float now = Time.unscaledTime;
        if (_lastPlay.TryGetValue(clip, out float last) && now - last < cd) return true;

        _lastPlay[clip] = now;
        return false;
    }

    /// <summary>滑条是 0~1 线性，Mixer 收的是 dB。少这一步，滑条前 70% 会几乎没声音。</summary>
    public void SetVolume(string exposedParam, float linear)
    {
        if (mixer == null || string.IsNullOrEmpty(exposedParam)) return;
        mixer.SetFloat(exposedParam, Mathf.Log10(Mathf.Max(linear, 0.0001f)) * 20f);
    }

    /// <summary>
    /// 暂停：逐个 Pause 池里的 source。
    /// 不要用 AudioListener.pause——它会把暂停菜单自己的点击音也冻掉。
    /// </summary>
    public void SetPaused(bool paused)
    {
        if (_paused == paused || _pool == null) return;
        _paused = paused;

        for (int i = 0; i < _pool.Length; i++)
        {
            if (_pool[i] == null) continue;
            if (paused) _pool[i].Pause();
            else _pool[i].UnPause();
        }
    }

    /// <summary>重开一局时调用：节流表跨局残留会让开局第一个音被吃掉。</summary>
    public void ClearCoolDowns()
    {
        _lastPlay.Clear();
    }

    /// <summary>重开时立刻掐掉所有还在响的音（死亡音有 1.8s 尾巴，会带进下一局）。</summary>
    public void StopAll()
    {
        if (_pool == null) return;
        for (int i = 0; i < _pool.Length; i++)
            if (_pool[i] != null) _pool[i].Stop();
        _lastPlay.Clear();
    }
}
