using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FFF7R.VFX
{
    /// <summary>
    /// 分数消散 —— 圆形分数牌（背景 / 边框 / 数字，3~8 个 SpriteRenderer 叠成）的删除特效。
    /// 挂在分数牌的**根节点下**（父级 = 分数牌根，自己抬一点点避免 z-fighting）。
    ///
    /// 四段进度（同一个 progress 0..1，内部切开）：
    ///   0.00 – 0.12  覆盖   整个圆盘一起淡入（alpha 0 → 1，形状不动，牌被逐渐蒙住）
    ///   = 0.12       隐藏   **所有子 SpriteRenderer 一次性关掉**（此刻整盘 alpha 正好 = 1）
    ///   0.12 – 0.46  炭化   壳压成灰、表面斑驳
    ///   0.40 – 1.00  消散   壳从外沿往里退，退到的那条边在发亮，碎屑上浮、下面冒烟
    ///   = 1.00       全 0
    ///
    /// 为什么不是"直接在分数牌上做侵蚀"：
    ///   · SpriteRenderer 的网格紧贴图像边缘，像素往外飞就被 quad 裁掉 —— 单层做不出消散。
    ///   · 三层各自侵蚀，边界各啃各的，读作"三个图层分别消失"，不是"一块牌子没了"。
    ///   所以这里走"覆盖 → 隐藏 → 在这块壳上消散"，覆盖层是**自带留白的不透明圆盘**。
    ///
    /// 用法（菜单 GameObject / VFX / Score Vanish 一键建）：
    ///   1. 选中分数牌根节点再执行菜单 → 自动挂到它下面（否则放在世界原点）
    ///   2. 半径**自动量**：取所有 SpriteRenderer bounds 的并集（含 lightBg 那圈光晕）
    ///   3. 颜色只在材质（ScoreVanish.mat）上改；节奏 / 参差 / 边缘亮度在本组件上
    ///   4. 播放：fx.Play()（默认 1.6 s）或 fx.SetProgress(0..1)；跑完自动淡出并关渲染器
    ///   5. 要在"盖满的那一帧"回话：fx.Play(() => { … }) —— 回调在**下层已隐藏之后**才发
    ///
    /// **尺寸烘在网格顶点里，Transform 恒为 (1,1,1)**：想改大小只改 radiusOverride / padding。
    ///
    /// ⚠ 覆盖阶段会把子 SpriteRenderer 关掉（这是方案的核心）；`Hide()` / 玩完不会自动恢复，
    ///    因为那时分数本来就该没了。对象池复用前调一次 `Restore()`（或直接 Play()，它会先恢复）。
    ///
    /// 编辑器注意：**任何给 sharedMesh 赋值的代码都不能在 OnValidate / OnEnable 里同步执行**，
    /// 详见 ScheduleRefresh 的注释。
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    [AddComponentMenu("FFF7R/VFX/Score Vanish FX")]
    public class ScoreVanishFX : MonoBehaviour
    {
        /// <summary>覆盖结束 = 隐藏下层的时刻（与 shader 的 _CoverEnd 默认值一致）。</summary>
        public const float CoverEnd    = 0.12f;
        /// <summary>炭化结束（与 shader 的 _CharEnd 默认值一致）。</summary>
        public const float CharEnd     = 0.46f;
        /// <summary>消散起点（与 shader 的 _VanishStart 默认值一致）。</summary>
        public const float VanishStart = 0.40f;

        [Header("配色")]
        [Tooltip("覆盖壳的颜色。**取分数牌自己的主色**（背景/边框的中性色）：\n" +
                 "读作「分数的残留壳」，而不是「凭空一块灰砖」。\n" +
                 "紫/蓝底的牌就填紫蓝，别留默认色，否则覆盖那一刻颜色会跳")]
        public Color shellColor = new Color(0.215f, 0.235f, 0.285f, 1f);
        [Tooltip("焦色。炭化后壳的暖色底（会被下面那档中性灰冲淡，只留一点红棕）")]
        public Color ashColor = new Color(0.070f, 0.026f, 0.020f, 1f);
        [Tooltip("余温 / 侵蚀边缘的颜色。要亮 —— over 混合下输出上限就是它本身的颜色")]
        public Color fireColor = new Color(1.000f, 0.360f, 0.090f, 1f);
        [Tooltip("白热核。只出现在火最旺的几团，别给纯白（无彩色会读作霜）")]
        public Color hotColor = new Color(1.000f, 0.780f, 0.420f, 1f);
        [Tooltip("烟色。中性偏冷灰最稳；偏暖会跟余温混成一片橙雾")]
        public Color smokeColor = new Color(0.310f, 0.300f, 0.310f, 1f);
        [Tooltip("**叠加**在四个颜色上的染色，默认纯白 = 不染色。要整块偏色请直接改上面的颜色")]
        public Color tint = Color.white;

        [Header("外观")]
        [Tooltip("亮度，乘在材质亮度上。调低会同时变淡（发光物变暗 = 变更透明）")]
        [Range(0f, 4f)] public float intensity = 1f;
        [Tooltip("等级 0-3，只影响亮度，不改形状")]
        [Range(0, 3)] public int level = 1;

        [Header("尺寸")]
        [Tooltip("分数牌半径（米）。**0 = 自动**：取 targetRoot 下所有 SpriteRenderer bounds\n" +
                 "的并集（含 lightBg 外圈光晕）。只有自动量不准时才手填")]
        [Range(0f, 2f)] public float radiusOverride = 0f;
        [Tooltip("quad 比牌半径大多少（按半径的比例）。这圈余量放烟、碎屑与画布收边。\n" +
                 "0.30 = quad 半宽是牌半径的 1.6 倍")]
        [Range(0f, 1.5f)] public float padding = 0.30f;
        [Tooltip("分数牌根节点。留空 = 自动用本对象的父级。\n" +
                 "**必须是所有 SpriteRenderer 的共同祖先**（ScoreGrid 那一层），不是特效自己")]
        public Transform targetRoot;

        [Header("节奏")]
        [Tooltip("总进度 0..1。0 = 什么都没有、0.12 覆盖完成并隐藏下层、0.46 成灰、1 = 一点不剩。\n" +
                 "Play() 会自己推它；外部驱动请调 SetProgress()，别直接改这个字段")]
        [Range(0f, 1f)] public float progress = 0f;
        [Tooltip("覆盖结束（= 隐藏下层的时刻）。0.12 ≈ 总时长的 12%")]
        [Range(0.04f, 0.4f)] public float coverEnd = CoverEnd;
        [Tooltip("炭化结束。0.46 —— 之后是「一整块灰停在那儿等消散」")]
        [Range(0.15f, 0.8f)] public float charEnd = CharEnd;
        [Tooltip("消散起点。0.40 —— 比炭化结束（0.46）早一点，灰刚压满就已经在退，\n" +
                 "严格等 0.46 会出现几帧「完整的灰饼愣在那儿」")]
        [Range(0.1f, 0.9f)] public float vanishStart = VanishStart;

        [Header("消散")]
        [Tooltip("侵蚀轮廓的参差尺度。1 ≈ 牌半径的 1/12 一个缺口。\n" +
                 "0.5 = 更细更碎（像灰粉一层层剥），2 = 只剩几个大豁口")]
        [Range(0.2f, 4f)] public float ashScale = 1f;
        [Tooltip("侵蚀边缘宽度（0.13 ≈ 牌半径的 1.5%）：0.06 = 细如刀口，0.25 以上会糊成一片橙雾")]
        [Range(0.02f, 0.4f)] public float ashEdge = 0.13f;
        [Tooltip("侵蚀边缘的余烬亮度。**这是消散段唯一的高光**：\n" +
                 "没有它，壳就是「一圈圈变透明」而不是「被烧掉了」")]
        [Range(0f, 4f)] public float ashGlow = 0.95f;
        [Tooltip("侵蚀前沿向上推进的强度（热气流把灰烬往上带走）。0 = 均匀往里退，1 = 明显从下往上烧")]
        [Range(0f, 2f)] public float ashRise = 1f;
        [Tooltip("烟浓度。0 = 只烧不冒烟（更干净，但读作「蒸发」）；0.85 = 明显在冒烟")]
        [Range(0f, 2f)] public float smoke = 0.60f;
        [Tooltip("碎屑（上浮的小火星）亮度")]
        [Range(0f, 2f)] public float ember = 0.55f;

        [Header("播放")]
        [Tooltip("Play() 不带参数时用的时长（秒）。1.6 = 覆盖 0.19 s + 炭化 0.55 s + 消散 0.86 s")]
        [Range(0.1f, 10f)] public float duration = 1.6f;
        [Tooltip("跑完之后自动淡出并关掉渲染器。关掉 = 停在末帧等你处理")]
        public bool autoHide = true;
        [Tooltip("跑完之后的淡出时长（秒）。0.25 ≈ 最后一点烟散掉")]
        [Range(0f, 3f)] public float tailFade = 0.25f;
        [Tooltip("挂上就播（会随对象池复用反复触发）。默认关：什么时候删分数由战斗逻辑决定")]
        public bool playOnEnable = false;
        [Tooltip("Hide() 的收掉速度（每秒走多少 0..1）。6 ≈ 0.17 s；30 ≈ 一帧就没了")]
        [Range(1f, 60f)] public float fadeSpeed = 6f;
        [Tooltip("每块牌的随机种子。同一个材质下不同牌的侵蚀轮廓与烟都不一样")]
        [Range(0f, 1f)] public float seed = 0.35f;
        [Tooltip("覆盖完成时把下层 SpriteRenderer 关掉。**关掉就等于没有这个特效的遮罩**，\n" +
                 "只在调试「隐藏前后有没有跳变」时临时关")]
        public bool hideWhenCovered = true;

        [Header("材质")]
        [Tooltip("留空 = 自动找工程里的 ScoreVanish.mat，找不到就建一个运行时临时材质")]
        public Material material;

        // 尺寸烘在网格里，Transform 必须是 1 —— 老实例若带着旧 scale 会双重重缩。只让迁移跑一次。
        [SerializeField, HideInInspector] bool _layoutBaked;

        static readonly int ShellId      = Shader.PropertyToID("_ShellColor");
        static readonly int AshId        = Shader.PropertyToID("_AshColor");
        static readonly int FireId       = Shader.PropertyToID("_FireColor");
        static readonly int HotId        = Shader.PropertyToID("_HotColor");
        static readonly int SmokeCId     = Shader.PropertyToID("_SmokeColor");
        static readonly int TintId       = Shader.PropertyToID("_Tint");
        static readonly int IntensityId  = Shader.PropertyToID("_Intensity");
        static readonly int LevelId      = Shader.PropertyToID("_Level");
        static readonly int OnId         = Shader.PropertyToID("_On");
        static readonly int ProgressId   = Shader.PropertyToID("_Progress");
        static readonly int SeedId       = Shader.PropertyToID("_Seed");
        static readonly int RadiusId     = Shader.PropertyToID("_Radius");
        static readonly int QuadSizeId   = Shader.PropertyToID("_QuadSize");
        static readonly int CoverEndId   = Shader.PropertyToID("_CoverEnd");
        static readonly int CharEndId    = Shader.PropertyToID("_CharEnd");
        static readonly int VanishId     = Shader.PropertyToID("_VanishStart");
        static readonly int AshScaleId   = Shader.PropertyToID("_AshScale");
        static readonly int AshEdgeId    = Shader.PropertyToID("_AshEdge");
        static readonly int AshGlowId    = Shader.PropertyToID("_AshGlow");
        static readonly int AshRiseId    = Shader.PropertyToID("_AshRise");
        static readonly int SmokeId      = Shader.PropertyToID("_Smoke");
        static readonly int EmberId      = Shader.PropertyToID("_Ember");

        const string QuadName   = "ScoreVanish_Quad";
        const string ShaderName = "FFF7/VFX/ScoreVanish";

        // 每个组件一张自己的 quad，尺寸烘在顶点里 —— 不共享，也不换 MeshFilter 引用
        Mesh _quad;

        MeshFilter _mf;
        MeshRenderer _mr;
        MaterialPropertyBlock _mpb;
        Material _runtimeMat;              // 只在找不到 .mat 资产时才有（不落盘）

        float _on;                         // 平滑后的存在度（写进 shader 的 _On）
        float _lastPushedOn = -1f;
        float _lastPushedP  = -1f;
        float _quadHalf = -1f;             // 想要的 quad 半宽（米）
        float _radius = 0.12f;             // 当前的牌半径（米）
        bool _dirty = true;

        bool _playing;
        float _t0;
        bool _hiding;
        bool _completed;

        // 本次播放的「已覆盖」回调。委托不序列化 —— 编辑器域重载会把正在播的那次丢掉（可接受）。
        // 只对**这一次** Play 有效：对象池复用时不会留下上一位的订阅（这是它比 event 稳的地方）。
        Action _onCover;
        bool _coverFired;                  // 本次已跨过覆盖阈值；回退到阈值以下会复位，可再触发

        // 被覆盖隐藏的目标。_covered 期间每几帧刷一次（WorldNum 会在运行时 AddComponent 出新数字）
        readonly List<SpriteRenderer> _srs = new List<SpriteRenderer>();
        readonly List<bool> _baseOn = new List<bool>();
        bool _covered;
        int _lastSweepFrame = -99;

        // ---- 生命周期 -------------------------------------------------

        protected virtual void OnEnable()
        {
            _playing = false;
            _completed = false;
            _hiding = false;
            // 重新启用 = 新的一轮：上一轮挂在进度上的 lambda 不许再响一次
            _onCover = null;
            _coverFired = false;

            // progress 决定亮成什么样。**p = 0 就是什么都没有**（shader 出口有起手门），
            // 所以挂上之后要等 Play()/SetProgress() 才有画面。
            _on = 1f;
            _dirty = true;

            RefreshTargets();
            FitToTargets();

            if (playOnEnable && Application.isPlaying) Play();

#if UNITY_EDITOR
            // 编辑器里 OnEnable 也可能是场景加载 / 预制体导入顺带触发的，
            // 那一刻还在 CheckConsistency 阶段，碰 sharedMesh 会报错。统一走延迟。
            if (!Application.isPlaying)
            {
                ScheduleRefresh();
                return;
            }
#endif
            FitQuad();
            EnsureMesh();
            Apply(true);
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            // 不能在 OnValidate 里碰 sharedMesh：Unity 会立刻发 OnMeshFilterChanged，
            // 而 Awake / CheckConsistency / OnValidate 期间禁止 SendMessage。
            _dirty = true;
            ScheduleRefresh();
        }

        void ScheduleRefresh()
        {
            UnityEditor.EditorApplication.delayCall -= DelayedRefresh;
            UnityEditor.EditorApplication.delayCall += DelayedRefresh;
        }

        void DelayedRefresh()
        {
            if (this == null) return;

            // 预制体资产上不建网格：那个网格是 HideAndDontSave，存不进 .prefab
            if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(gameObject))
            {
                FitQuad();
                Apply(true);
                return;
            }

            RefreshTargets();
            FitToTargets();
            FitQuad();
            EnsureMesh();
            Apply(true);
        }
#endif

        protected virtual void Update()
        {
            // 兜底：域重载会清空字段，MeshFilter 上的网格也可能被销毁
            FitQuad();
            if (NeedsMesh()) EnsureMesh();

            StepTimeline();
            StepCover();
            Apply(false);
        }

        protected virtual void OnDisable()
        {
            if (_mr != null) _mr.enabled = false;
            // 组件关掉后不会再 Apply；目标还藏着就永远看不见了 —— 恢复
            RestoreTargets();
        }

        protected virtual void OnDestroy()
        {
            if (_runtimeMat != null)
            {
                if (Application.isPlaying) Destroy(_runtimeMat);
                else DestroyImmediate(_runtimeMat);
                _runtimeMat = null;
            }

            if (_quad != null)
            {
                if (Application.isPlaying) Destroy(_quad);
                else DestroyImmediate(_quad);
                _quad = null;
            }
        }

        // ---- 对外接口 ------------------------------------------------

        /// <summary>从头播一遍，按 duration 自己跑完（跑完按 autoHide 淡出并关渲染器）。</summary>
        public void Play() { Play(null, duration); }

        /// <summary>从头播一遍，用指定的时长（秒）。重复调用 = 重新开始。</summary>
        public void Play(float seconds) { Play(null, seconds); }

        /// <summary>
        /// 从头播一遍，并在**整盘盖满、下层已隐藏**的那一帧调一次 onCover。
        /// 回调只属于这一次播放（池子复用时不会残留），可传 null = 不要回调。
        /// </summary>
        public void Play(Action onCover) { Play(onCover, duration); }

        /// <summary>
        /// 从头播一遍，用指定的时长（秒），盖满时回调一次。
        /// **会先把被隐藏的 SpriteRenderer 恢复**（对象池复用时不恢复就永远是空的）。
        /// </summary>
        public void Play(Action onCover, float seconds)
        {
            RestoreTargets();          // ⚠ 必须先于赋值：它会把 _coverFired 复位
            RefreshTargets();          // WorldNum 可能在池里重建过位数
            FitToTargets();

            duration = Mathf.Max(seconds, 1e-3f);
            _playing = true;
            _completed = false;
            _hiding = false;
            _covered = false;
            _coverFired = false;
            _onCover = onCover;        // ← 一定在 RestoreTargets 之后（否则被清空）
            _t0 = CurrentTime();
            progress = 0f;
            _on = 1f;                  // 不该淡入：覆盖要立刻见
            _dirty = true;
            Apply(true);
        }

        /// <summary>
        /// 外部驱动：直接给 0..1，停掉自己的计时。传 1 就是"消散完"，不会再淡出。
        /// 传小于 coverEnd 的值会把目标恢复。
        /// 跨过 coverEnd 时照常回话 —— 用的是**上一次 Play 挂的那个回调**（编辑模式拖进度就是这么测的）。
        /// </summary>
        public void SetProgress(float t)
        {
            _playing = false;
            _hiding = false;
            _completed = t >= 0.999f;
            progress = Mathf.Clamp01(t);
            _on = 1f;
            _dirty = true;
            Apply(true);
            StepCover();               // 立刻生效，别等下一帧（编辑器拖进度时手感差一半）
        }

        /// <summary>淡出并关掉渲染器（这块分数已经没了）。不恢复目标 —— 那时它们本来就不该出现。</summary>
        public void Hide()
        {
            _playing = false;
            _hiding = true;
            _dirty = true;
        }

        /// <summary>把被隐藏的 SpriteRenderer 按原始状态放回来（对象池回收 / 取消特效时用）。</summary>
        public void RestoreTargets()
        {
            for (int i = 0; i < _srs.Count; i++)
            {
                var sr = _srs[i];
                if (sr == null) continue;
                sr.enabled = i < _baseOn.Count ? _baseOn[i] : true;
            }
            _covered = false;
            _coverFired = false;       // 回到"未覆盖"，下次跨过阈值还能再发一次
            _lastSweepFrame = -99;
        }

        /// <summary>手动指定要隐藏的 SpriteRenderer（留空走自动：targetRoot 下全部）。</summary>
        public void SetTargets(SpriteRenderer[] list)
        {
            _srs.Clear();
            _baseOn.Clear();
            if (list != null)
            {
                for (int i = 0; i < list.Length; i++)
                {
                    if (list[i] == null) continue;
                    _srs.Add(list[i]);
                    _baseOn.Add(list[i].enabled);
                }
            }
            _covered = false;
        }

        /// <summary>正在播。</summary>
        public bool IsPlaying { get { return _playing; } }
        /// <summary>整段跑完了（含 autoHide 之后）。</summary>
        public bool Completed { get { return _completed; } }
        /// <summary>下层已经被覆盖层藏起来了。</summary>
        public bool Covered { get { return _covered; } }

        /// <summary>消散段的内部进度 0..1（0 = 还是完整一块灰，1 = 一点不剩）。</summary>
        public float VanishProgress
        {
            get { return Mathf.Clamp01((progress - vanishStart) / Mathf.Max(1f - vanishStart, 1e-3f)); }
        }

        /// <summary>牌半径（米）。自动量出来的值也可以读一下，做 UI 对齐时有用。</summary>
        public float Radius { get { return radiusOverride > 0f ? radiusOverride : _radius; } }

        /// <summary>改完尺寸 / 换过分数牌之后需要立刻重算时调一次（Update 里也会追 quad）。</summary>
        public void Refit()
        {
            RefreshTargets();
            FitToTargets();
            FitQuad();
            EnsureMesh();
            Apply(true);
        }

        // ---- 内部 ----------------------------------------------------

        static Color Opaque(Color c)
        {
            c.a = 1f;
            return c;
        }

        void RefreshTargets()
        {
            var root = targetRoot != null ? targetRoot : transform.parent;
            if (root == null) root = transform;

            var found = root.GetComponentsInChildren<SpriteRenderer>(true);
            _srs.Clear();
            _baseOn.Clear();
            for (int i = 0; i < found.Length; i++)
            {
                var sr = found[i];
                if (sr == null) continue;
                if (sr.transform.IsChildOf(transform)) continue;   // 跳过自己这一支（万一挂了 SR）
                _srs.Add(sr);
                _baseOn.Add(sr.enabled);
            }
        }

        /// <summary>
        /// 量半径：所有 SpriteRenderer bounds 的并集 → 外接圆。
        /// **必须是并集**：lightBg（外圈光晕）比边框大一圈，只按边框算的话，
        /// 覆盖盘盖满边框时把光晕关掉，外圈那道光会突然消失。
        /// </summary>
        void FitToTargets()
        {
            if (radiusOverride > 0f) { _radius = radiusOverride; return; }
            if (_srs.Count == 0) return;         // 一颗都没抓到：别把半径清成 0，保留上一次的值

            float worldR = 0f;
            Vector3 c = transform.position;
            for (int i = 0; i < _srs.Count; i++)
            {
                var sr = _srs[i];
                if (sr == null) continue;
                var b = sr.bounds;               // 世界轴对齐盒
                // 牌可能平躺（水平）也可能竖着：三个轴取最大那个就是半径
                float rr = Mathf.Max(b.extents.x, Mathf.Max(b.extents.y, b.extents.z));
                if (rr <= 1e-6f) continue;
                // 层与层可能不同心（光晕层常常偏一点）
                // 平面 = 本对象的局部 XY（SpriteRenderer 也在这张平面上）
                Vector3 dl = transform.InverseTransformDirection(b.center - c);
                float off = Mathf.Sqrt(dl.x * dl.x + dl.y * dl.y);
                worldR = Mathf.Max(worldR, rr + off);
            }
            if (worldR <= 1e-5f) return;

            float s = Mathf.Max(Mathf.Abs(transform.lossyScale.x), 1e-4f);
            // 1.03：半个像素级的余量，覆盖盘必须**真的**压住最外沿那圈半透明的光
            _radius = worldR / s * 1.03f;
        }

        void StepTimeline()
        {
            if (!_playing)
            {
                if (_hiding && _on > 0f)
                {
                    _on = Mathf.MoveTowards(_on, 0f, Mathf.Max(fadeSpeed, 1e-3f) * Time.deltaTime);
                    if (_on <= 1e-3f) { _on = 0f; _hiding = false; }
                    _dirty = true;
                }
                else if (_completed && autoHide && _on > 1e-3f)
                {
                    _on = Mathf.MoveTowards(_on, 0f, Time.deltaTime / Mathf.Max(tailFade, 0.01f));
                    _dirty = true;
                }
                return;
            }

            float el = CurrentTime() - _t0;
            if (el < 0f) { _t0 = CurrentTime(); el = 0f; }

            progress = Mathf.Clamp01(el / Mathf.Max(duration, 1e-3f));
            _dirty = true;

            if (progress >= 1f)
            {
                _playing = false;
                _completed = true;
                if (!autoHide) { _on = 1f; }
            }
        }

        /// <summary>
        /// 隐藏下层 + 发「已覆盖」。**时机用进度阈值，不用定时器**：外部 SetProgress 拖到 0.5 时，
        /// 定时器还在数，会和画面对不上。
        /// </summary>
        void StepCover()
        {
            // 阈值跟**组件上**的 coverEnd 走（shader 那边同一个值），不是跟常量。
            // 调小 coverEnd = 覆盖更快、隐藏更早，两边永远同步。
            bool reached = progress >= coverEnd - 1e-4f && _on > 0.01f;

            // 回退到阈值以下（拖进度 / 重播）→ 允许再触发一次
            if (progress < coverEnd - 1e-4f) _coverFired = false;

            if (hideWhenCovered && reached)
            {
                if (!_covered)
                {
                    _covered = true;
                    SweepTargets(true);
                }
                else if (Time.frameCount - _lastSweepFrame >= 4)
                {
                    // WorldNum 在消散期间可能 AddComponent 出新位数（默认 enabled），
                    // 那个数字会在覆盖层上突然冒出来。每 4 帧扫一次，成本几乎为零。
                    SweepTargets(false);
                }
            }
            // 恢复不看 hideWhenCovered：运行时把它改成 false 时，已经藏起来的牌也得回来
            else if (_covered && progress < coverEnd - 1e-4f)
            {
                RestoreTargets();
            }

            // 覆盖时刻 = 整盘 alpha 到 1 的那一帧。**排在隐藏之后**：回调里查 SR 已是关的，
            // 不必再等一帧。与 hideWhenCovered 无关 —— 那个开关只管 SR，不管"时刻"本身。
            if (reached && !_coverFired)
            {
                _coverFired = true;
                var cb = _onCover;
                if (cb != null) cb();
            }
        }

        void SweepTargets(bool includeNew)
        {
            _lastSweepFrame = Time.frameCount;

            if (includeNew)
            {
                for (int i = 0; i < _srs.Count; i++)
                {
                    var sr = _srs[i];
                    if (sr != null) sr.enabled = false;
                }
            }

            // 新长出来的 SR（不在 _srs 里）也要关。这一条是给 WorldNum 的位数变化兜底
            var root = targetRoot != null ? targetRoot : transform.parent;
            if (root == null) return;
            var live = root.GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < live.Length; i++)
            {
                var sr = live[i];
                if (sr == null || !sr.enabled) continue;
                if (sr.transform.IsChildOf(transform)) continue;
                sr.enabled = false;
            }
        }

        static float CurrentTime()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying) return Time.realtimeSinceStartup;
#endif
            return Time.time;
        }

        /// <summary>quad 半宽 = 牌半径 × (1 + 2·padding)。只记数字，网格在 EnsureMesh 里改。</summary>
        void FitQuad()
        {
            BakeLayoutOnce();

            float qh = Mathf.Max(Radius, 1e-3f) * (1f + 2f * Mathf.Max(padding, 0f));
            if (Mathf.Abs(qh - _quadHalf) < 1e-5f) return;
            _quadHalf = qh;
            _dirty = true;
        }

        void BakeLayoutOnce()
        {
            if (_layoutBaked) return;
            _layoutBaked = true;
            if (transform.localScale != Vector3.one) transform.localScale = Vector3.one;
        }

        public void Apply(bool force)
        {
            if (_mr == null) _mr = GetComponent<MeshRenderer>();
            if (_mr == null) return;

            bool same = Mathf.Approximately(_on, _lastPushedOn) &&
                        Mathf.Approximately(progress, _lastPushedP);
            if (!force && !_dirty && same) return;
            _dirty = false;
            _lastPushedOn = _on;
            _lastPushedP = progress;

            var mat = ResolveMaterial();
            if (mat != null && _mr.sharedMaterial != mat) _mr.sharedMaterial = mat;

            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _mr.GetPropertyBlock(_mpb);

            _mpb.SetColor(ShellId,  Opaque(shellColor));
            _mpb.SetColor(AshId,    Opaque(ashColor));
            _mpb.SetColor(FireId,   Opaque(fireColor));
            _mpb.SetColor(HotId,    Opaque(hotColor));
            _mpb.SetColor(SmokeCId, Opaque(smokeColor));
            _mpb.SetColor(TintId, tint);

            _mpb.SetFloat(IntensityId, intensity);
            _mpb.SetFloat(LevelId, level);
            _mpb.SetFloat(OnId, _on);
            _mpb.SetFloat(ProgressId, Mathf.Clamp01(progress));
            _mpb.SetFloat(SeedId, Mathf.Repeat(seed, 1f));
            _mpb.SetFloat(RadiusId, Mathf.Max(Radius, 1e-3f));
            _mpb.SetFloat(QuadSizeId, Mathf.Max(_quadHalf, 1e-3f));

            // 时序参数：vanishStart 必须 < charEnd，否则"灰饼愣住"或"还没烧透就开始退"
            float vStart = Mathf.Clamp(vanishStart, 0.1f, 0.9f);
            float cEnd   = Mathf.Clamp(charEnd, vStart + 0.02f, 0.95f);
            float covEnd = Mathf.Clamp(coverEnd, 0.04f, vStart - 0.02f);
            _mpb.SetFloat(CoverEndId, covEnd);
            _mpb.SetFloat(CharEndId, cEnd);
            _mpb.SetFloat(VanishId, vStart);

            _mpb.SetFloat(AshScaleId, Mathf.Clamp(ashScale, 0.2f, 4f));
            _mpb.SetFloat(AshEdgeId, Mathf.Clamp(ashEdge, 0.02f, 0.4f));
            _mpb.SetFloat(AshGlowId, Mathf.Max(ashGlow, 0f));
            _mpb.SetFloat(AshRiseId, Mathf.Max(ashRise, 0f));
            _mpb.SetFloat(SmokeId, Mathf.Max(smoke, 0f));
            _mpb.SetFloat(EmberId, Mathf.Max(ember, 0f));

            _mr.SetPropertyBlock(_mpb);
            // 全透明就彻底不画。**p = 0 也当"没有"**：没在播时连 draw call 都不该有
            bool visible = _on > 1e-3f && (progress > 1e-4f || _playing || _hiding);
            _mr.enabled = visible;
        }

        bool NeedsMesh()
        {
            if (_mf == null) _mf = GetComponent<MeshFilter>();
            if (_mf == null) return false;
            var m = _mf.sharedMesh;
            if (!IsOurMesh(m)) return true;
            return !SizeMatches(m, _quadHalf);
        }

        void EnsureMesh()
        {
            if (_mf == null) _mf = GetComponent<MeshFilter>();
            if (_mr == null) _mr = GetComponent<MeshRenderer>();
            if (_mf == null) return;

            ConfigureRenderer(_mr);

#if UNITY_EDITOR
            if (!Application.isPlaying && UnityEditor.PrefabUtility.IsPartOfPrefabAsset(gameObject)) return;
#endif

            var existing = _mf.sharedMesh;
            if (IsOurMesh(existing))
            {
                // 域重载会把字段清空，但网格对象本身还挂在 MeshFilter 上 —— 认回来，别再赋一次
                _quad = existing;
                ReshapeQuad(_quad, _quadHalf);
                return;
            }

            _quad = BuildQuad(_quadHalf);
            _mf.sharedMesh = _quad;        // 只有这一行会发 OnMeshFilterChanged
        }

        static bool IsOurMesh(Mesh m)
        {
            return m != null && m.name.StartsWith(QuadName, System.StringComparison.Ordinal);
        }

        /// <summary>quad 与 SpriteRenderer **共面**（局部 XY 平面），边长 2·half，所以看 bounds 的 x / y。</summary>
        static bool SizeMatches(Mesh m, float half)
        {
            var s = m.bounds.size;
            float e = half * 2f;
            return Mathf.Abs(s.x - e) < 1e-4f && Mathf.Abs(s.y - e) < 1e-4f;
        }

        static Vector3[] QuadVerts(float half)
        {
            // ⚠ 必须躺在**局部 XY**、不是 XZ：分数牌的 SpriteRenderer 也在局部 XY 上，
            // 只有共面才能贴着它盖；建在 XZ 时父级一旦有旋转（俯视牌常带 -90°X），
            // 这层就会歪出牌面，读作"一团灰飘在旁边"。
            return new[]
            {
                new Vector3(-half, -half, 0f),
                new Vector3( half, -half, 0f),
                new Vector3( half,  half, 0f),
                new Vector3(-half,  half, 0f),
            };
        }

        /// <summary>改尺寸只改顶点（渲染器重新读几何，不发消息，也不会把预制体弄脏）。</summary>
        static void ReshapeQuad(Mesh m, float half)
        {
            if (SizeMatches(m, half)) return;
            m.vertices = QuadVerts(half);
            m.RecalculateBounds();
        }

        static Mesh BuildQuad(float half)
        {
            // 网格**本身就是目标尺寸**（不是 1×1 再靠 scale 拉），所以 Transform 是 1,1,1
            var m = new Mesh
            {
                name = QuadName + "_" + half.ToString("F3"),
                hideFlags = HideFlags.HideAndDontSave,
            };

            m.vertices = QuadVerts(half);          // 中心在原点，躺在局部 XY 平面
            m.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(1f, 1f), new Vector2(0f, 1f),
            };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            // 法线朝 -Z（SpriteRenderer 的正面方向）；本 shader 不打光，只是为了别留一堆零法线
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateBounds();

            return m;
        }

        static void ConfigureRenderer(MeshRenderer r)
        {
            if (r == null) return;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        // ---- 材质 ----------------------------------------------------

        Material ResolveMaterial()
        {
            if (material != null) return material;

#if UNITY_EDITOR
            var asset = FindMaterialAsset();
            if (asset != null) { material = asset; return asset; }
#endif
            if (_runtimeMat == null) _runtimeMat = FallbackMaterial();
            return _runtimeMat;
        }

        Material FallbackMaterial()
        {
            var sh = Shader.Find(ShaderName);
            if (sh == null)
            {
                Debug.LogWarning("[ScoreVanish] 找不到 shader " + ShaderName +
                                 "，请确认它已导入工程，或用菜单 GameObject/VFX/Score Vanish 生成。");
                return null;
            }
            return new Material(sh) { name = ShaderName + "_Runtime", hideFlags = HideFlags.HideAndDontSave };
        }

#if UNITY_EDITOR
        static Material FindMaterialAsset()
        {
            var guids = UnityEditor.AssetDatabase.FindAssets("ScoreVanish t:Material");
            for (int i = 0; i < guids.Length; i++)
            {
                var path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                if (System.IO.Path.GetFileNameWithoutExtension(path) != "ScoreVanish") continue;
                var m = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m != null && m.shader != null && m.shader.name == ShaderName) return m;
            }
            return null;
        }
#endif
    }
}
