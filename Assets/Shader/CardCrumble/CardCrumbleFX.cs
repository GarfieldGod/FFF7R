using UnityEngine;
using UnityEngine.Rendering;

namespace FFF7R.VFX
{
    /// <summary>
    /// 卡牌焚毁·烧尽 —— CardBurn 的完整销毁流程：**火包住卡 → 烧透成灰 → 灰从轮廓往里退干净**。
    /// 挂在卡牌**中心正上方**（Y ≈ 0.0265，和 CardBan / CardAura 同一个高度）。
    ///
    /// 三段进度（同一个 progress 0..1，内部切成三段）：
    ///   0.00 – 0.26  包裹   火从四边涌入盖满整卡，卡面还是完整的（人物隐约可见）
    ///   0.26 – 0.70  烧穿   等深线往里啃，整卡被焦层压成一块灰
    ///   0.66 – 1.00  烧尽   灰从轮廓四边往里退，退到的那条边在发亮（还在烧），
    ///                      底边先退顶边后剩，p=1 时一个像素都不剩
    ///
    /// 第三段**不是**"裂开 / 碎块飞散"（试过，废了）：碎块有几何边缘，读起来是"卡被打碎了"，
    /// 是外力；而且缝一挖空就露出下面那张完整卡面。也**不是**"整卡撒噪声取等值线"
    /// （也试过，也废了）：那是一圈圈闭合的细亮线，读作"裂纹 / 熔岩纹"。
    /// 唯一对的读法：剩下的材料是**一整块**，轮廓不规则、越来越小，最后不剩。
    ///
    /// 用法（菜单 GameObject / VFX / Card Crumble 一键建）：
    ///   1. 把对象放到卡牌中心，Y 抬到卡面特效层（0.0265）
    ///   2. 颜色 / 亮度只在材质（CardCrumble.mat）上改
    ///   3. 焦层遮盖度、火焰遮盖度、烧尽参差尺度、边缘亮度都在本组件上
    ///      （不进材质 —— 同一个材质可以被 N 张卡用不同的节奏）
    ///
    /// **尺寸由组件拥有，但烘在网格顶点里，Transform 恒为 (1,1,1)**：
    /// 想改大小只改 cardSize / padding，1,1,1 就是正确比例。
    ///
    /// 这是"一次性"特效（烧完这张卡就没了），三种驱动方式：
    ///   · Play()            按 duration 自己跑完（默认 1.9 s），跑完自动淡出并关渲染器
    ///   · SetProgress(p)    外部驱动 0..1（战斗逻辑自己算节奏时用）
    ///   · 编辑器里拖 progress 直接看任意一帧（不影响运行时）
    ///
    /// ⚠ 本特效**不会**让卡牌对象消失：它只是一层火与灰。
    ///    真正的"卡没了"由调用方做 —— **AshProgress 刚过 0 就该销毁卡牌**（默认 p≈0.66）：
    ///    从那一刻起灰从边缘被吃掉，alpha 逐块归零，露出来的就是底板。
    ///    shader 里**没有**任何"焦痕底"兜底（早期版本垫过一层 a=0.62 的暗灰红，
    ///    结果烧掉的区域一直挂着半透明黑纱，已经删掉）：忘销毁就是忘销毁，会看见卡面。
    ///
    /// 编辑器注意：**任何给 sharedMesh 赋值的代码都不能在 OnValidate / OnEnable 里同步执行**，
    /// 详见 ScheduleRefresh 的注释（预制体里 m_Mesh 永远是空的，每次导入都会重赋一次）。
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    [AddComponentMenu("FFF7R/VFX/Card Crumble FX")]
    public class CardCrumbleFX : MonoBehaviour
    {
        /// <summary>烧穿段起点（与 shader 里的 BURN_START 一致）。</summary>
        public const float BurnStart = 0.26f;
        /// <summary>烧穿段终点 = 整卡成灰（与 shader 里的 BURN_END 一致）。</summary>
        public const float BurnEnd   = 0.70f;

        [Header("配色")]
        [Tooltip("整套火焰配色（暗部 / 火焰 / 白热核 / 卡边）。\n" +
                 "**这是主色**：四个要一起换，只换火焰色会留下橙色焦层和橙色卡边。\n" +
                 "运行时用 SetPalette() 切换 —— 走 MPB，多张卡可以各烧各的颜色不互相串")]
        public Palette palette = new Palette(
            new Color(0.070f, 0.026f, 0.020f, 1f),   // deep 焦
            new Color(1.000f, 0.360f, 0.090f, 1f),   // core 火焰
            new Color(1.000f, 0.780f, 0.420f, 1f),   // hot  白热核
            new Color(1.000f, 0.380f, 0.120f, 1f));  // rim  卡边
        // 上面这份就是 Palette.Ember。字段初始化器里不能用 static 属性，只能重写一遍。

        [Header("外观")]
        [Tooltip("**叠加**在 palette 上的染色，默认纯白 = 不染色。\n" +
                 "想整体偏一点色温用它；要换一整套火色请用 palette / SetPalette()。\n" +
                 "注意它是乘法：紫色会连白热核一起压成暗品红，高光就没了")]
        public Color tint = Color.white;
        [Tooltip("亮度，乘在材质亮度上。调低会同时变淡（发光物变暗 = 变更透明）")]
        [Range(0f, 4f)] public float intensity = 1f;
        [Tooltip("等级 0-3，只影响亮度，不改形状")]
        [Range(0, 3)] public int level = 1;

        [Header("卡牌形状（8:11 + 圆角）")]
        [Tooltip("卡牌尺寸（米）。0.32 × 0.44 就是卡牌本身的尺寸")]
        public Vector2 cardSize = new Vector2(0.32f, 0.44f);
        [Tooltip("圆角半径（米）。0.0174 就是卡牌几何上的那个圆角，焦层/火焰会被它裁掉，不会溢到卡外")]
        public float cornerRadius = 0.0174f;
        [Tooltip("quad 比卡牌每边大多少（按卡牌短边的比例）。这圈余量只放卡外光晕与烧尽边界的辉光")]
        [Range(0f, 1.5f)] public float padding = 0.06f;

        [Header("燃烧")]
        [Tooltip("总进度 0..1。0 = 只有卡边几个亮点、0.26 起开始烧穿、0.70 成灰、1 = 烧得一点不剩。\n" +
                 "Play() 会自己推它；外部驱动请调 SetProgress()，别直接改这个字段")]
        [Range(0f, 1f)] public float progress = 0f;

        [Tooltip("焦层遮盖度。烧到的地方用焦色把卡面吃掉多少。\n" +
                 "0.72 = 人物还隐约看得见（参考图就是这样）；1 = 完全盖死；0.4 以下会像一层红雾")]
        [Range(0f, 1f)] public float charOpacity = 0.72f;
        [Tooltip("火焰遮盖度。火焰本身也带 a（它是「烧掉卡的东西」，不是一层光）。\n" +
                 "0.6 = 火焰浓但不死板；1 = 完全盖死（读作一块红漆）")]
        [Range(0f, 1f)] public float fireOpacity = 0.60f;
        [Tooltip("火焰尺度，1 = 短边约 6 团火。越大越碎越像余烬，越小越像整片岩浆")]
        [Range(0.3f, 3f)] public float fireScale = 1f;
        [Tooltip("火焰上升速度（噪声单位/秒）。0 = 死的贴图，0.6 以上会读作「赶时间」")]
        public float fireSpeed = 0.35f;

        [Header("白热核")]
        [Tooltip("白热核亮度。只有火最旺的地方才出（pow 3.4），所以是稀疏几团白心，不是整片白")]
        [Range(0f, 4f)] public float hotGain = 1.30f;
        [Tooltip("白热核闪烁速度（弧度/秒）。6 ≈ 一秒一次明暗")]
        public float flicker = 6f;

        [Header("卡边灼烧")]
        [Tooltip("贴着卡轮廓那圈灼烧光的宽度（按卡牌短边的比例）。0.045 ≈ 1.4 cm")]
        [Range(0f, 0.3f)] public float rimWidth = 0.045f;
        [Tooltip("卡边灼烧亮度。这是「整张卡在烧」最直接的信号，压到 0 就只剩卡内火斑")]
        [Range(0f, 3f)] public float rimGain = 0.55f;

        [Header("卡外光晕")]
        [Tooltip("光晕从卡边往外衰减的距离（米）。0.014 = 14 mm，超出 padding 会被画布边缘收掉")]
        [Range(0f, 0.1f)] public float auraReach = 0.014f;
        [Tooltip("光晕亮度。这一层是加色、不遮挡，负责「火烤到棋盘上」的那点氛围")]
        [Range(0f, 2f)] public float auraGain = 0.35f;

        [Header("火星")]
        [Tooltip("火星亮度。烧尽段会自动加强 2.3 倍（灰烬正在往上散）")]
        [Range(0f, 2f)] public float ember = 0.55f;

        [Header("烧尽")]
        [Tooltip("烧尽从总进度的哪里开始。默认 0.66 —— 比烧穿结束（0.70）早一点点，\n" +
                 "灰刚烧满就已经在掉。**设到 0.72 以上会出现一帧完整的灰卡愣在那儿**")]
        [Range(0.40f, 0.95f)] public float ashStart = 0.66f;
        [Tooltip("烧尽轮廓的参差尺度。1 ≈ 3 cm 一个缺口（边缘像啃出来的）。\n" +
                 "0.5 = 更细更碎（像纸灰一层层剥），2 = 只剩几个大豁口")]
        [Range(0.2f, 4f)] public float ashScale = 1f;
        [Tooltip("烧尽边缘宽度。这是「正在烧的那条线」有多厚（0.13 ≈ 7 mm）：\n" +
                 "0.06 = 细如刀口（干净但偏硬），0.13 = 火舌感，0.25 以上会糊成一片橙雾")]
        [Range(0.02f, 0.4f)] public float ashEdge = 0.13f;
        [Tooltip("烧掉那条边的余烬亮度。**这是第三段唯一的高光**：没有它，灰就是\n" +
                 "「一块块变透明」而不是「一块块被烧掉了」")]
        [Range(0f, 4f)] public float ashGlow = 0.95f;
        [Tooltip("侵蚀前沿向上推进的强度（热气流把灰烬往上带走）。\n" +
                 "0 = 四边均匀往里退，1 = 明显从下往上烧")]
        [Range(0f, 2f)] public float ashRise = 1f;

        [Header("播放")]
        [Tooltip("Play() 不带参数时用的时长（秒）。1.9 = 包裹 0.5 s + 烧穿 0.85 s + 烧尽 0.55 s")]
        [Range(0.1f, 10f)] public float duration = 1.9f;
        [Tooltip("跑完之后自动淡出并关掉渲染器（这时已经烧得一点不剩）。关掉 = 停在末帧等你处理")]
        public bool autoHide = true;
        [Tooltip("跑完之后的淡出时长（秒）。0.30 ≈ 最后一点残灰散掉")]
        [Range(0f, 3f)] public float tailFade = 0.30f;
        [Tooltip("挂上就烧（会随对象池复用反复触发）。默认关：什么时候烧由战斗逻辑决定")]
        public bool playOnEnable = false;
        [Tooltip("Hide() 的收掉速度（每秒走多少 0..1）。6 ≈ 0.17 s；30 ≈ 一帧就没了")]
        [Range(1f, 60f)] public float fadeSpeed = 6f;
        [Tooltip("每张卡的随机种子。同一个材质下不同卡的火斑与侵蚀轮廓都不一样，0.25/0.5/0.75 差别很明显")]
        [Range(0f, 1f)] public float seed = 0.35f;

        [Header("材质")]
        [Tooltip("留空 = 自动找同目录 Materials/CardCrumble.mat，找不到就建一个运行时临时材质")]
        public Material material;

        // 尺寸烘在网格里，Transform 必须是 1 —— 老实例若带着旧 scale 会双重重缩。这个标记只让迁移跑一次。
        [SerializeField, HideInInspector] bool _layoutBaked;

        static readonly int AshId          = Shader.PropertyToID("_AshColor");
        static readonly int CoreId         = Shader.PropertyToID("_FireColor");
        static readonly int HotId          = Shader.PropertyToID("_HotColor");
        static readonly int RimColorId     = Shader.PropertyToID("_RimColor");
        static readonly int TintId        = Shader.PropertyToID("_Tint");
        static readonly int IntensityId   = Shader.PropertyToID("_Intensity");
        static readonly int LevelId       = Shader.PropertyToID("_Level");
        static readonly int OnId          = Shader.PropertyToID("_On");
        static readonly int ProgressId    = Shader.PropertyToID("_Progress");
        static readonly int SeedId        = Shader.PropertyToID("_Seed");
        static readonly int CharOpId      = Shader.PropertyToID("_CharOpacity");
        static readonly int FireOpId      = Shader.PropertyToID("_FireOpacity");
        static readonly int FireScaleId   = Shader.PropertyToID("_FireScale");
        static readonly int FireSpeedId   = Shader.PropertyToID("_FireSpeed");
        static readonly int FlickerId     = Shader.PropertyToID("_Flicker");
        static readonly int HotGainId     = Shader.PropertyToID("_HotGain");
        static readonly int RimWidthId    = Shader.PropertyToID("_RimWidth");
        static readonly int RimGainId     = Shader.PropertyToID("_RimGain");
        static readonly int AuraReachId   = Shader.PropertyToID("_AuraReach");
        static readonly int AuraGainId    = Shader.PropertyToID("_AuraGain");
        static readonly int EmberId       = Shader.PropertyToID("_Ember");
        static readonly int HalfWId       = Shader.PropertyToID("_HalfW");
        static readonly int HalfDId       = Shader.PropertyToID("_HalfD");
        static readonly int CornerId      = Shader.PropertyToID("_Corner");
        static readonly int QuadWId       = Shader.PropertyToID("_QuadW");
        static readonly int QuadHId       = Shader.PropertyToID("_QuadH");
        static readonly int UnitId        = Shader.PropertyToID("_Unit");
        // 烧尽
        static readonly int AshStartId    = Shader.PropertyToID("_AshStart");
        static readonly int AshScaleId    = Shader.PropertyToID("_AshScale");
        static readonly int AshEdgeId     = Shader.PropertyToID("_AshEdge");
        static readonly int AshGlowId     = Shader.PropertyToID("_AshGlow");
        static readonly int AshRiseId     = Shader.PropertyToID("_AshRise");

        const string QuadName = "CardCrumble_Quad";
        const string ShaderName = "FFF7/VFX/CardCrumble";

        // 每个组件一张自己的 quad，尺寸烘在顶点里 —— 不共享，省得拖 padding 时按尺寸
        // 堆出一大堆网格；也不在 MeshFilter 换引用，所以改尺寸不会发 OnMeshFilterChanged。
        Mesh _quad;

        MeshFilter _mf;
        MeshRenderer _mr;
        MaterialPropertyBlock _mpb;
        Material _runtimeMat;              // 只在找不到 .mat 资产时才有（不落盘）

        float _on;                         // 平滑后的存在度（写进 shader 的 _On）
        float _lastPushedOn = -1f;
        float _lastPushedP  = -1f;
        float _quadW = -1f, _quadH = -1f;  // 想要的目标尺寸（米）
        bool _dirty = true;

        // 播放状态。**故意不序列化**：域重载后回到"没在播"，是安全方向
        // （存下来可能一进 Play 就已经过期，表现为"刚出现就没了"）。
        bool _playing;
        float _t0;                         // 开始时刻
        bool _hiding;                      // Hide() 之后正在收掉整层
        bool _completed;

        // ---- 生命周期 -------------------------------------------------

        protected virtual void OnEnable()
        {
            EnsurePalette();
            _playing = false;
            _completed = false;
            _hiding = false;

            // progress 决定亮成什么样。**p=0 就是什么都没有**（shader 出口有一道起手门），
            // 所以挂上之后要等 Play()/SetProgress() 才有画面 —— 不是"淡进来"，是"还没点着"。
            _on = 1f;
            _dirty = true;

            if (playOnEnable && Application.isPlaying) Play();

#if UNITY_EDITOR
            // 编辑器里 OnEnable 也可能是场景加载 / 预制体导入顺带触发的，
            // 那一刻同样还在 CheckConsistency 阶段，碰 sharedMesh 会报错。统一走延迟。
            if (!Application.isPlaying)
            {
                ScheduleRefresh();
                return;
            }
#endif
            FitQuad();                     // 先把尺寸算出来，网格才知道该建多大
            EnsureMesh();
            Apply(true);
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            // 不能在 OnValidate 里碰 sharedMesh：Unity 会立刻发 OnMeshFilterChanged，
            // 而 Awake / CheckConsistency / OnValidate 期间禁止 SendMessage ——
            // 报 "SendMessage cannot be called during Awake, CheckConsistency, or OnValidate"。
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
            if (this == null) return;      // 拖参数时可能已经把物体删了

            // 预制体资产上不建网格：那个网格是 HideAndDontSave，存不进 .prefab
            if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(gameObject))
            {
                FitQuad();
                Apply(true);
                return;
            }

            FitQuad();
            EnsureMesh();
            Apply(true);
        }
#endif

        protected virtual void Update()
        {
            // 兜底：域重载会清空字段，MeshFilter 上的网格也可能被销毁。
            FitQuad();
            if (NeedsMesh()) EnsureMesh();

            StepTimeline();
            Apply(false);
        }

        protected virtual void OnDisable()
        {
            // 组件关掉后不会再 Apply，renderer 还挂着、材质冻在最后一帧 —— 一并关掉
            if (_mr != null) _mr.enabled = false;
        }

        protected virtual void OnDestroy()
        {
            if (_runtimeMat != null)                    // 临时材质要自己收，否则每次重建都漏一个
            {
                if (Application.isPlaying) Destroy(_runtimeMat);
                else DestroyImmediate(_runtimeMat);
                _runtimeMat = null;
            }

            // 网格是 HideAndDontSave 的，不随物体销毁，得自己收
            if (_quad != null)
            {
                if (Application.isPlaying) Destroy(_quad);
                else DestroyImmediate(_quad);
                _quad = null;
            }
        }

        // ---- 对外接口 ------------------------------------------------

        /// <summary>从头烧一遍，按 duration 自己跑完（跑完按 autoHide 淡出并关渲染器）。</summary>
        public void Play() { Play(duration); }

        /// <summary>
        /// 从头烧一遍，用指定的时长（秒）。重复调用 = 重新开始（不会排队叠加）。
        /// 组件不在运行（对象 / 组件被禁用）时无效 —— 没有 Update 就没人推进计时；
        /// 要"立刻停在某一帧"请用 SetProgress。
        /// </summary>
        public void Play(float seconds)
        {
            duration = Mathf.Max(seconds, 1e-3f);
            _playing = true;
            _completed = false;
            _hiding = false;
            _t0 = CurrentTime();
            progress = 0f;
            _on = 1f;                       // 焚毁不该淡入：第一帧就该见火
            _dirty = true;
            Apply(true);
        }

        /// <summary>
        /// 外部驱动：直接给 0..1，停掉自己的计时（战斗逻辑自己算节奏时用）。
        /// 传 1 就是"停在烧尽"，不会再淡出 —— 淡出由调用方决定（调 Hide()）。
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
        }

        /// <summary>淡出并关掉渲染器（卡已经被销毁了，这层火该没了）。</summary>
        public void Hide()
        {
            // 不硬切：火灭了应该是"收掉"而不是"啪一下没了"。速度见 fadeSpeed。
            _playing = false;
            _hiding = true;
            _dirty = true;
        }

        /// <summary>正在播。</summary>
        public bool IsPlaying { get { return _playing; } }

        /// <summary>整段跑完了（含 autoHide 之后）。调用方看到这个该确认卡牌对象已销毁。</summary>
        public bool Completed { get { return _completed; } }

        /// <summary>
        /// 烧穿段的内部进度 0..1（0 = 还没开始啃，1 = 整卡已经成灰）。
        /// 卡牌应该在这之后才"完全看不见"；在此之前它还是被火包着的一张卡。
        /// </summary>
        public float BurnProgress
        {
            get { return Mathf.Clamp01((progress - BurnStart) / (BurnEnd - BurnStart)); }
        }

        /// <summary>
        /// 烧尽段的内部进度 0..1。**它刚越过 0 就是销毁卡牌对象的时机**（默认 p≈0.66）：
        /// 再晚一点，被烧掉的地方就会透出下面那张完整的卡面。
        /// </summary>
        public float AshProgress
        {
            get { return Mathf.Clamp01((progress - ashStart) / Mathf.Max(1f - ashStart, 1e-3f)); }
        }

        /// <summary>
        /// 换一整套配色（紫火 / 紫黑 / 血焰…）。走 MPB，不破合批、不影响共用材质的其它卡。
        /// <para>例：<c>fx.SetPalette(CardCrumbleFX.Palette.Phantom);</c></para>
        /// </summary>
        public void SetPalette(Palette p)
        {
            palette = p;
            _dirty = true;
        }

        /// <summary>
        /// 按名字换色，方便从配置 / 存档读字符串。认 ember/orange、phantom/purple、
        /// abyss/dark/void、blood/red、frost/blue/ice，大小写无所谓。
        /// 名字不认识返回 false（保持原色不变）。
        /// </summary>
        public bool SetPalette(string presetName)
        {
            Palette p;
            if (!TryGetPreset(presetName, out p)) return false;
            SetPalette(p);
            return true;
        }

        /// <summary>按名字取预设。名字不认识时返回 false，p 给默认橙。</summary>
        public static bool TryGetPreset(string presetName, out Palette p)
        {
            switch ((presetName ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "ember":   case "orange":             p = Palette.Ember;   return true;
                case "phantom": case "purple":             p = Palette.Phantom; return true;
                case "abyss":   case "dark":   case "void": p = Palette.Abyss;  return true;
                case "blood":   case "red":                p = Palette.Blood;   return true;
                case "frost":   case "blue":   case "ice":  p = Palette.Frost;  return true;
            }
            p = Palette.Ember;
            return false;
        }

        /// <summary>
        /// 叠加染色（**乘法**）。整套换色请用 SetPalette —— 这个只适合整体偏一点色温，
        /// 因为它会连白热核一起乘，紫一下高光就没了。
        /// </summary>
        public void SetTint(Color c, int lv = -1)
        {
            tint = c;
            if (lv >= 0) level = Mathf.Clamp(lv, 0, 3);
            _dirty = true;
        }

        /// <summary>改完 cardSize / padding 之后需要立刻重算时调一次（Update 里也会追）。</summary>
        public void Refit()
        {
            FitQuad();
            EnsureMesh();          // 尺寸变了要就地改顶点（没建过就建一张）
            Apply(true);
        }

        // ---- 内部 ----------------------------------------------------

        // shader 只读 .rgb，但 Inspector 上那个 alpha 滑块会让人以为能调透明度
        static Color Opaque(Color c)
        {
            c.a = 1f;
            return c;
        }

        // 加这个字段之前就存在的实例，反序列化拿到的是全 0（Color 的 default 连 a 都是 0）
        void EnsurePalette()
        {
            if (palette.core.a <= 1e-4f) palette = Palette.Ember;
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
                    // 跑完的尾段：把整层残灰收掉。不走这里的话，透明 quad 会一直挂在卡位上。
                    _on = Mathf.MoveTowards(_on, 0f, Time.deltaTime / Mathf.Max(tailFade, 0.01f));
                    _dirty = true;
                }
                return;
            }

            float el = CurrentTime() - _t0;
            if (el < 0f) { _t0 = CurrentTime(); el = 0f; }   // 编辑器/暂停时钟跳变时别卡在 0

            progress = Mathf.Clamp01(el / Mathf.Max(duration, 1e-3f));
            _dirty = true;

            if (progress >= 1f)
            {
                _playing = false;
                _completed = true;
                if (!autoHide) { _on = 1f; }                 // 停在末帧，等调用方处理
            }
        }

        /// <summary>
        /// 计时时钟。Play 模式用 Time.time：受 timeScale 影响，暂停时燃烧也跟着停。
        /// 编辑器里（[ExecuteAlways] 非 Play）Time.time 基本不动，改用 realtimeSinceStartup。
        /// </summary>
        static float CurrentTime()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying) return Time.realtimeSinceStartup;
#endif
            return Time.time;
        }

        /// <summary>目标 quad 尺寸 = 卡牌尺寸 × (1 + 2·padding)。只记数字，网格在 EnsureMesh 里改。</summary>
        void FitQuad()
        {
            BakeLayoutOnce();

            float k = 1f + 2f * Mathf.Max(padding, 0f);
            float w = Mathf.Max(cardSize.x, 1e-3f) * k;
            float h = Mathf.Max(cardSize.y, 1e-3f) * k;

            if (Mathf.Abs(w - _quadW) < 1e-5f && Mathf.Abs(h - _quadH) < 1e-5f) return;
            _quadW = w;
            _quadH = h;
            _dirty = true;
        }

        /// <summary>
        /// 把尺寸从 Transform 迁到网格上，只做一次。
        /// 万一这个对象是从旧版（1×1 quad + localScale）复制来的，scale 不是 1 就会双重重缩。
        /// </summary>
        void BakeLayoutOnce()
        {
            if (_layoutBaked) return;
            _layoutBaked = true;
            if (transform.localScale != Vector3.one) transform.localScale = Vector3.one;
        }

        /// <summary>把参数写进渲染器。force = 忽略"没变化"的短路。</summary>
        public void Apply(bool force)
        {
            if (_mr == null) _mr = GetComponent<MeshRenderer>();
            if (_mr == null) return;

            // 进度每帧都在变，必须一起比 —— 只看 _on 会让火焰冻在第一帧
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

            float unit = Mathf.Max(Mathf.Min(cardSize.x, cardSize.y), 1e-4f);

            // 配色：四个都写 MPB，所以材质上的颜色不再生效（以组件为准）。
            // 走 MPB 而不是 mat.SetColor —— 后者会让所有共用这个材质的卡一起变色。
            _mpb.SetColor(AshId,      Opaque(palette.deep));
            _mpb.SetColor(CoreId,     Opaque(palette.core));
            _mpb.SetColor(HotId,      Opaque(palette.hot));
            _mpb.SetColor(RimColorId, Opaque(palette.rim));

            _mpb.SetColor(TintId, tint);
            _mpb.SetFloat(IntensityId, intensity);
            _mpb.SetFloat(LevelId, level);
            _mpb.SetFloat(OnId, _on);
            _mpb.SetFloat(ProgressId, Mathf.Clamp01(progress));
            _mpb.SetFloat(SeedId, Mathf.Repeat(seed, 1f));
            _mpb.SetFloat(CharOpId, Mathf.Clamp01(charOpacity));
            _mpb.SetFloat(FireOpId, Mathf.Clamp01(fireOpacity));
            _mpb.SetFloat(FireScaleId, Mathf.Max(fireScale, 0.05f));
            _mpb.SetFloat(FireSpeedId, fireSpeed);
            _mpb.SetFloat(FlickerId, Mathf.Max(flicker, 0f));
            _mpb.SetFloat(HotGainId, Mathf.Max(hotGain, 0f));
            _mpb.SetFloat(RimWidthId, Mathf.Max(rimWidth, 0f));
            _mpb.SetFloat(RimGainId, Mathf.Max(rimGain, 0f));
            _mpb.SetFloat(AuraReachId, Mathf.Max(auraReach, 0f));
            _mpb.SetFloat(AuraGainId, Mathf.Max(auraGain, 0f));
            _mpb.SetFloat(EmberId, Mathf.Max(ember, 0f));
            _mpb.SetFloat(HalfWId, Mathf.Max(cardSize.x, 1e-3f) * 0.5f);
            _mpb.SetFloat(HalfDId, Mathf.Max(cardSize.y, 1e-3f) * 0.5f);
            _mpb.SetFloat(CornerId, Mathf.Max(cornerRadius, 1e-5f));
            _mpb.SetFloat(QuadWId, Mathf.Max(_quadW, 1e-3f));
            _mpb.SetFloat(QuadHId, Mathf.Max(_quadH, 1e-3f));
            _mpb.SetFloat(UnitId, unit);
            // 烧尽
            _mpb.SetFloat(AshStartId, Mathf.Clamp(ashStart, 0.4f, 0.95f));
            _mpb.SetFloat(AshScaleId, Mathf.Clamp(ashScale, 0.2f, 4f));
            _mpb.SetFloat(AshEdgeId, Mathf.Clamp(ashEdge, 0.02f, 0.4f));
            _mpb.SetFloat(AshGlowId, Mathf.Max(ashGlow, 0f));
            _mpb.SetFloat(AshRiseId, Mathf.Max(ashRise, 0f));

            _mr.SetPropertyBlock(_mpb);
            // 全透明就彻底不画。**p=0 也当"没有"**：没在播、也没停在任何一帧时，
            // 这个 quad 连 draw call 都不该有（shader 那边 p=0 的输出本来就是 0,
            // 这里只是不让一个空 quad 挂在卡位上、还进透明队列）。
            bool visible = _on > 1e-3f && (progress > 1e-4f || _playing || _hiding);
            _mr.enabled = visible;
        }

        bool NeedsMesh()
        {
            if (_mf == null) _mf = GetComponent<MeshFilter>();
            if (_mf == null) return false;
            var m = _mf.sharedMesh;
            if (!IsOurMesh(m)) return true;
            return !SizeMatches(m, _quadW, _quadH);
        }

        void EnsureMesh()
        {
            if (_mf == null) _mf = GetComponent<MeshFilter>();
            if (_mr == null) _mr = GetComponent<MeshRenderer>();
            if (_mf == null) return;

            ConfigureRenderer(_mr);

#if UNITY_EDITOR
            // 预制体资产上不建网格：那个网格是 HideAndDontSave，存不进 .prefab
            if (!Application.isPlaying && UnityEditor.PrefabUtility.IsPartOfPrefabAsset(gameObject)) return;
#endif

            var existing = _mf.sharedMesh;
            if (IsOurMesh(existing))
            {
                // 域重载会把字段清空，但网格对象本身还挂在 MeshFilter 上 —— 认回来，别再赋一次。
                // 尺寸不对时**就地改顶点**，也不换引用。
                _quad = existing;
                ReshapeQuad(_quad, _quadW, _quadH);
                return;
            }

            _quad = BuildQuad(_quadW, _quadH);
            _mf.sharedMesh = _quad;        // 只有这一行会发 OnMeshFilterChanged
        }

        static bool IsOurMesh(Mesh m)
        {
            return m != null && m.name.StartsWith(QuadName, System.StringComparison.Ordinal);
        }

        /// <summary>网格自带的尺寸对不对得上。quad 躺在 XZ 平面，所以看 bounds 的 x / z。</summary>
        static bool SizeMatches(Mesh m, float w, float h)
        {
            var s = m.bounds.size;
            return Mathf.Abs(s.x - w) < 1e-4f && Mathf.Abs(s.z - h) < 1e-4f;
        }

        static Vector3[] QuadVerts(float w, float h)
        {
            float hw = w * 0.5f, hh = h * 0.5f;
            return new[]
            {
                new Vector3(-hw, 0f, -hh),
                new Vector3( hw, 0f, -hh),
                new Vector3( hw, 0f,  hh),
                new Vector3(-hw, 0f,  hh),
            };
        }

        /// <summary>改尺寸只改顶点（渲染器重新读几何，不发消息，也不会把预制体弄脏）。</summary>
        static void ReshapeQuad(Mesh m, float w, float h)
        {
            if (SizeMatches(m, w, h)) return;
            m.vertices = QuadVerts(w, h);
            m.RecalculateBounds();
        }

        static Mesh BuildQuad(float w, float h)
        {
            // 网格**本身就是目标尺寸**（不是 1×1 再靠 scale 拉），所以 Transform 是 1,1,1。
            var m = new Mesh
            {
                name = QuadName + "_" + w.ToString("F3") + "x" + h.ToString("F3"),
                hideFlags = HideFlags.HideAndDontSave,
            };

            m.vertices = QuadVerts(w, h);          // 中心在原点，躺在 XZ 平面，法线 +Y
            m.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(1f, 1f), new Vector2(0f, 1f),
            };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };   // 这个绕序才是 +Y 朝上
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
            if (asset != null) { material = asset; return asset; }   // 落进字段，此后就能在 Inspector 上改
#endif
            if (_runtimeMat == null) _runtimeMat = FallbackMaterial();
            return _runtimeMat;
        }

        Material FallbackMaterial()
        {
            var sh = Shader.Find(ShaderName);
            if (sh == null)
            {
                Debug.LogWarning("[CardCrumble] 找不到 shader " + ShaderName +
                                 "，请确认它已导入工程，或用菜单 GameObject/VFX/Card Crumble 生成。");
                return null;
            }
            return new Material(sh) { name = ShaderName + "_Runtime", hideFlags = HideFlags.HideAndDontSave };
        }

#if UNITY_EDITOR
        static Material FindMaterialAsset()
        {
            var guids = UnityEditor.AssetDatabase.FindAssets("CardCrumble t:Material");
            for (int i = 0; i < guids.Length; i++)
            {
                var path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                if (System.IO.Path.GetFileNameWithoutExtension(path) != "CardCrumble") continue;
                var m = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m != null && m.shader != null && m.shader.name == ShaderName) return m;
            }
            return null;
        }
#endif

        // ---- 配色预设 -------------------------------------------------
        /// <summary>
        /// 一套火焰配色。四色**必须成组换**：只改 core 不改 deep / rim，
        /// 会得到「紫火 + 橙色焦层 + 橙色卡边」的怪东西。
        ///
        /// 嵌套在本类里，是为了不和 CardBurnFX / CardBurnWrapFX 的同名 struct 抢名字 ——
        /// 三个特效可以同时拷进工程。
        /// </summary>
        [System.Serializable]
        public struct Palette
        {
            [Tooltip("焦层 + 烤色薄雾。要深 —— 它是「已经烧过的地方」")]
            public Color deep;
            [Tooltip("火焰中段，面积最大 —— 整体色相基本由它决定")]
            public Color core;
            [Tooltip("白热核 + 裂缝余烬。**别给纯白**：无彩色读作霜，要给一点偏冷或偏暖")]
            public Color hot;
            [Tooltip("卡边灼烧 + 卡外光晕")]
            public Color rim;

            public Palette(Color deep, Color core, Color hot, Color rim)
            {
                this.deep = deep;
                this.core = core;
                this.hot  = hot;
                this.rim  = rim;
            }

            static Color Rgb(float r, float g, float b) { return new Color(r, g, b, 1f); }

            /// <summary>橙 —— 普通火（默认）</summary>
            public static Palette Ember
            {
                get
                {
                    return new Palette(Rgb(0.070f, 0.026f, 0.020f), Rgb(1.000f, 0.360f, 0.090f),
                                       Rgb(1.000f, 0.780f, 0.420f), Rgb(1.000f, 0.380f, 0.120f));
                }
            }

            /// <summary>紫火 —— 法术 / 灵体</summary>
            public static Palette Phantom
            {
                get
                {
                    return new Palette(Rgb(0.040f, 0.015f, 0.060f), Rgb(0.450f, 0.100f, 0.850f),
                                       Rgb(0.900f, 0.750f, 1.000f), Rgb(0.550f, 0.200f, 1.000f));
                }
            }

            /// <summary>
            /// 紫黑 —— 幽冥 / 诅咒。比 Phantom 整体暗一半，
            /// 暗背景上氛围正好，亮背景要配 intensity 1.2~1.3。
            /// </summary>
            public static Palette Abyss
            {
                get
                {
                    return new Palette(Rgb(0.012f, 0.004f, 0.020f), Rgb(0.220f, 0.040f, 0.400f),
                                       Rgb(0.620f, 0.350f, 0.850f), Rgb(0.300f, 0.050f, 0.550f));
                }
            }

            /// <summary>血焰 —— 红。红色亮度天然低、容易读成「红漆」，靠 hot 的橙黄撑体积</summary>
            public static Palette Blood
            {
                get
                {
                    return new Palette(Rgb(0.050f, 0.012f, 0.010f), Rgb(0.850f, 0.090f, 0.050f),
                                       Rgb(1.000f, 0.620f, 0.420f), Rgb(0.950f, 0.160f, 0.060f));
                }
            }

            /// <summary>
            /// 幽蓝 —— 鬼火 / 冰焰。**这是能用的最冷一档**：再往白走（core 逼近无彩色）
            /// 整张就读作雾了 —— 试过三档冷白，全部像水汽而不是火。
            /// </summary>
            public static Palette Frost
            {
                get
                {
                    return new Palette(Rgb(0.015f, 0.030f, 0.055f), Rgb(0.280f, 0.550f, 1.000f),
                                       Rgb(0.850f, 0.950f, 1.000f), Rgb(0.220f, 0.550f, 1.000f));
                }
            }
        }
    }
}
