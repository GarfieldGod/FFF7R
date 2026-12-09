using UnityEngine;
using UnityEngine.Rendering;

namespace FFF7R.VFX
{
    /// <summary>
    /// 卡牌焚毁 · **常驻全包围**版 —— 整张卡被火包住，形状不动，只有内部火焰在流动。
    ///
    /// 和 <see cref="CardBurnFX"/> 的分工：
    ///   CardBurnFX      进度 0→1 在**改形状**：四边点着 → 环形前锋往里啃 → 成灰。适合"销毁动作"。
    ///   CardBurnWrapFX  形状恒定：从第一帧起就全包围，火在卡面和卡边上一直舔。适合"持续在烧"。
    ///
    /// 所以本组件**没有"烧完"**：
    ///   · Play()   直接把包络拉到 1（第一帧就是全包围），一直烧着
    ///   · Hide()   淡出并关渲染器（卡被拿走了 / 特效该撤了）
    ///   · progress 只做淡入包络，不参与"烧到哪"；编辑器里拖它看淡入
    ///
    /// 尺寸由组件拥有但**烘在网格顶点里**，Transform 恒为 (1,1,1)。
    /// 想改大小只改 cardSize / padding，别去动 scale。
    ///
    /// 动感分工（别混）：**低频 1~2×** 驱动微位移（8 s 一圈，负责"流动"）；
    /// **高频 5~7×** 驱动明暗涨落与门限蠕动（1~1.5 s 一轮，负责"火苗在跳"）。
    /// 位移必须小 —— 大幅同向位移会让整幅画面看起来在滑，正是这一版被退回来的原因。
    ///
    /// 无缝循环：shader 里**所有**时间项都写成 loopPeriod 的整数倍频率
    /// （相位用 frac(t/T) 取到 0，位移 1~2×、明暗与门限蠕动 5~7×、闪烁 8×，火星也走闭环位移），
    /// 所以 t 与 t+loopPeriod 的输出逐位相同，没有"跳一下"的接缝。
    /// 要改快慢只改 loopPeriod；**别去改公式里的频率倍数**（改成非整数就闭合不了）。
    ///
    /// ⚠ 编辑器注意：**任何给 sharedMesh 赋值的代码都不能在 OnValidate / OnEnable 里同步执行**
    ///    （Unity 会立刻发 OnMeshFilterChanged，而这个阶段禁止 SendMessage）。
    ///    所有刷新都走 EditorApplication.delayCall，见 ScheduleRefresh。
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    [AddComponentMenu("FFF7R/VFX/Card Burn Wrap FX")]
    public class CardBurnWrapFX : MonoBehaviour
    {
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
        [Tooltip("圆角半径（米）。0.0174 就是卡牌几何上的那个圆角")]
        public float cornerRadius = 0.0174f;
        [Tooltip("quad 比卡牌每边大多少（按卡牌短边的比例）。这圈余量只放卡外光晕")]
        [Range(0f, 1.5f)] public float padding = 0.05f;

        [Header("包络")]
        [Tooltip("淡入包络 0..1。**只管淡入**，不决定烧到哪（本版形状恒定）。\n" +
                 "Play() 会直接置 1；想手动淡入就 SetProgress()")]
        [Range(0f, 1f)] public float progress = 1f;

        [Header("火焰")]
        [Tooltip("包围火环的厚度（× 卡牌短边半宽）。0.26 ≈ 短边的 13%，约 4 cm 的一条火带")]
        [Range(0f, 0.6f)] public float ringWidth = 0.26f;
        [Tooltip("内部火面浓度。0.92 = 整卡铺满但仍有明暗起伏；1 = 糊死（读作一张橙纸）")]
        [Range(0f, 1f)] public float sheetOpacity = 0.92f;
        [Tooltip("焦层遮盖度。0.36 = 卡面被烤暗、纹理还隐约可见；0.7 以上会读成「卡没了」")]
        [Range(0f, 1f)] public float charOpacity = 0.36f;
        [Tooltip("火焰遮盖度。火焰本身也带 a（它是「烧掉卡的东西」，不是一层光）")]
        [Range(0f, 1f)] public float fireOpacity = 0.64f;
        [Tooltip("火焰尺度，1 = 短边约 6 团火。越大越碎，越小越像整片岩浆")]
        [Range(0.3f, 3f)] public float fireScale = 1f;
        [Tooltip("火焰**微变形**幅度（噪声单位）。0.55 ≈ 位移约 1 cm，只是轻微蠕动。\n" +
                 "别调大：整幅画面在滑的观感就是大幅位移造成的。\n" +
                 "真正「火在跳」来自内部的明暗涨落，快慢由 loopPeriod 决定")]
        [Range(0f, 2f)] public float fireSpeed = 0.55f;
        [Tooltip("内部各层噪声的错开幅度。0 = 各层同步（显得整块）；0.3 = 互相错动")]
        [Range(0f, 2f)] public float churn = 0.30f;
        [Tooltip("循环周期（秒）。**所有**时间项都是它的整数倍频率，\n" +
                 "所以 t 与 t+loopPeriod 逐像素相同 —— 可以首尾相接无限循环。\n" +
                 "调小 = 火跳得更快（8 s 时局部明暗约 1~1.5 s 一轮）")]
        [Range(1f, 30f)] public float loopPeriod = 8f;

        [Header("白热核")]
        [Tooltip("白热核亮度。只有火最旺的地方才出（pow 3），所以是稀疏几团白心")]
        [Range(0f, 4f)] public float hotGain = 1.20f;
        [Tooltip("白热核闪烁速度（弧度/秒）。6 ≈ 一秒一次明暗；会四舍五入成 loopPeriod 的整数谐波")]
        public float flicker = 6f;

        [Header("卡边灼烧")]
        [Tooltip("贴着卡轮廓那圈灼烧光的宽度（按卡牌短边的比例）。0.040 ≈ 1.3 cm")]
        [Range(0f, 0.3f)] public float rimWidth = 0.040f;
        [Tooltip("卡边灼烧亮度。这是「整张卡在烧」最直接的信号")]
        [Range(0f, 3f)] public float rimGain = 0.50f;

        [Header("卡外光晕")]
        [Tooltip("光晕从卡边往外衰减的距离（米）。0.014 = 14 mm，超出 padding 会被画布边缘收掉")]
        [Range(0f, 0.1f)] public float auraReach = 0.014f;
        [Tooltip("光晕亮度。这一层是加色、不遮挡，负责「火烤到棋盘上」的那点氛围")]
        [Range(0f, 2f)] public float auraGain = 0.35f;

        [Header("火星")]
        [Tooltip("火星亮度。0 = 没有；0.9 以上会明显抢主体")]
        [Range(0f, 2f)] public float ember = 0.55f;

        [Header("播放")]
        [Tooltip("挂上就烧（会随对象池复用反复触发）。默认关：什么时候烧由战斗逻辑决定")]
        public bool playOnEnable = false;
        [Tooltip("Hide() 的收掉速度（每秒走多少 0..1）。6 ≈ 0.17 s；30 ≈ 一帧就没了")]
        [Range(1f, 60f)] public float fadeSpeed = 6f;
        [Tooltip("每张卡的随机种子。同一个材质下不同卡的火斑长得不一样，0.25/0.5/0.75 差别就很明显")]
        [Range(0f, 1f)] public float seed = 0.35f;

        [Header("材质")]
        [Tooltip("留空 = 自动找同目录 Materials/CardBurnWrap.mat，找不到就建一个运行时临时材质")]
        public Material material;

        // 尺寸烘在网格里，Transform 必须是 1 —— 老实例若带着旧 scale 会双重重缩。这个标记只让迁移跑一次。
        [SerializeField, HideInInspector] bool _layoutBaked;

        static readonly int AshId       = Shader.PropertyToID("_AshColor");
        static readonly int CoreId      = Shader.PropertyToID("_FireColor");
        static readonly int HotId       = Shader.PropertyToID("_HotColor");
        static readonly int RimColorId  = Shader.PropertyToID("_RimColor");
        static readonly int TintId      = Shader.PropertyToID("_Tint");
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int LevelId     = Shader.PropertyToID("_Level");
        static readonly int OnId        = Shader.PropertyToID("_On");
        static readonly int ProgressId  = Shader.PropertyToID("_Progress");
        static readonly int SeedId      = Shader.PropertyToID("_Seed");
        static readonly int CharOpId    = Shader.PropertyToID("_CharOpacity");
        static readonly int FireOpId    = Shader.PropertyToID("_FireOpacity");
        static readonly int FireScaleId = Shader.PropertyToID("_FireScale");
        static readonly int FireSpeedId = Shader.PropertyToID("_FireSpeed");
        static readonly int ChurnId     = Shader.PropertyToID("_Churn");
        static readonly int FlickerId   = Shader.PropertyToID("_Flicker");
        static readonly int LoopPeriodId = Shader.PropertyToID("_LoopPeriod");
        static readonly int HotGainId   = Shader.PropertyToID("_HotGain");
        static readonly int RimWidthId  = Shader.PropertyToID("_RimWidth");
        static readonly int RimGainId   = Shader.PropertyToID("_RimGain");
        static readonly int AuraReachId = Shader.PropertyToID("_AuraReach");
        static readonly int AuraGainId  = Shader.PropertyToID("_AuraGain");
        static readonly int EmberId     = Shader.PropertyToID("_Ember");
        static readonly int RingWId     = Shader.PropertyToID("_RingWidth");
        static readonly int SheetOpId   = Shader.PropertyToID("_SheetOpacity");
        static readonly int HalfWId     = Shader.PropertyToID("_HalfW");
        static readonly int HalfDId     = Shader.PropertyToID("_HalfD");
        static readonly int CornerId    = Shader.PropertyToID("_Corner");
        static readonly int QuadWId     = Shader.PropertyToID("_QuadW");
        static readonly int QuadHId     = Shader.PropertyToID("_QuadH");
        static readonly int UnitId      = Shader.PropertyToID("_Unit");

        const string QuadName = "CardBurnWrap_Quad";
        const string ShaderName = "FFF7/VFX/CardBurnWrap";

        Mesh _quad;
        MeshFilter _mf;
        MeshRenderer _mr;
        MaterialPropertyBlock _mpb;
        Material _runtimeMat;

        float _on;                         // 平滑后的存在度（写进 shader 的 _On）
        float _lastPushedOn = -1f;
        float _lastPushedP  = -1f;
        float _quadW = -1f, _quadH = -1f;
        bool _dirty = true;

        bool _playing;
        bool _hiding;
        bool _completed;

        // ---- 生命周期 -------------------------------------------------

        protected virtual void OnEnable()
        {
            EnsurePalette();
            _playing = false;
            _completed = false;
            _hiding = false;

            _on = 1f;              // 挂上就亮：本版是"一直在烧"，不该从透明淡进来
            progress = 1f;
            _dirty = true;

            if (playOnEnable && Application.isPlaying) Play();

#if UNITY_EDITOR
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
            FitQuad();
            if (NeedsMesh()) EnsureMesh();

            StepFade();
            Apply(false);
        }

        protected virtual void OnDisable()
        {
            if (_mr != null) _mr.enabled = false;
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

        /// <summary>开始烧（**立刻**全包围，不等淡入）。重复调用 = 从最亮重新开始。</summary>
        public void Play()
        {
            _playing = true;
            _completed = false;
            _hiding = false;
            progress = 1f;
            _on = 1f;
            _dirty = true;
            Apply(true);
        }

        /// <summary>淡出并关掉渲染器（卡被拿走了 / 特效该撤了）。收完 Completed 变 true。</summary>
        public void Hide()
        {
            _playing = false;
            _hiding = true;
            _dirty = true;
        }

        /// <summary>
        /// 外部驱动淡入包络 0..1（不是"烧到哪"，本版形状恒定）。
        /// 传 0 = 透明、1 = 全亮。想让火"慢慢浮出来"就自己推这个。
        /// </summary>
        public void SetProgress(float t)
        {
            progress = Mathf.Clamp01(t);
            _on = 1f;
            _playing = false;
            _dirty = true;
            Apply(true);
        }

        /// <summary>正在烧。</summary>
        public bool IsPlaying { get { return _playing; } }

        /// <summary>已经收了（Hide 淡出结束）。本版没有"烧完"，只有"被撤掉"。</summary>
        public bool Completed { get { return _completed; } }

        /// <summary>
        /// 换一整套配色（紫火 / 紫黑 / 血焰…）。走 MPB，不破合批、不影响共用材质的其它卡。
        /// <para>例：<c>fx.SetPalette(CardBurnWrapFX.Palette.Phantom);</c></para>
        /// </summary>
        public void SetPalette(Palette p)
        {
            palette = p;
            _dirty = true;
        }

        /// <summary>
        /// 按名字换色，方便从配置 / 存档读字符串。认 ember/orange、phantom/purple、
        /// abyss/dark/void、blood/red、wraith/white/pale，大小写无所谓。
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
            EnsureMesh();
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

        void StepFade()
        {
            if (!_hiding) return;

            if (_on > 0f)
            {
                _on = Mathf.MoveTowards(_on, 0f, Mathf.Max(fadeSpeed, 1e-3f) * Time.deltaTime);
                if (_on <= 1e-3f) { _on = 0f; _hiding = false; _completed = true; }
                _dirty = true;
            }
            else
            {
                _hiding = false;
                _completed = true;
            }
        }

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
            _mpb.SetFloat(FireSpeedId, Mathf.Max(fireSpeed, 0f));
            _mpb.SetFloat(ChurnId, Mathf.Max(churn, 0f));
            _mpb.SetFloat(FlickerId, Mathf.Max(flicker, 0f));
            _mpb.SetFloat(LoopPeriodId, Mathf.Max(loopPeriod, 0.5f));
            _mpb.SetFloat(HotGainId, Mathf.Max(hotGain, 0f));
            _mpb.SetFloat(RimWidthId, Mathf.Max(rimWidth, 0f));
            _mpb.SetFloat(RimGainId, Mathf.Max(rimGain, 0f));
            _mpb.SetFloat(AuraReachId, Mathf.Max(auraReach, 0f));
            _mpb.SetFloat(AuraGainId, Mathf.Max(auraGain, 0f));
            _mpb.SetFloat(EmberId, Mathf.Max(ember, 0f));
            _mpb.SetFloat(RingWId, Mathf.Max(ringWidth, 0f));
            _mpb.SetFloat(SheetOpId, Mathf.Clamp01(sheetOpacity));
            _mpb.SetFloat(HalfWId, Mathf.Max(cardSize.x, 1e-3f) * 0.5f);
            _mpb.SetFloat(HalfDId, Mathf.Max(cardSize.y, 1e-3f) * 0.5f);
            _mpb.SetFloat(CornerId, Mathf.Max(cornerRadius, 1e-5f));
            _mpb.SetFloat(QuadWId, Mathf.Max(_quadW, 1e-3f));
            _mpb.SetFloat(QuadHId, Mathf.Max(_quadH, 1e-3f));
            _mpb.SetFloat(UnitId, unit);

            _mr.SetPropertyBlock(_mpb);
            _mr.enabled = _on > 1e-3f;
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
            if (!Application.isPlaying && UnityEditor.PrefabUtility.IsPartOfPrefabAsset(gameObject)) return;
#endif

            var existing = _mf.sharedMesh;
            if (IsOurMesh(existing))
            {
                // 域重载会把字段清空，但网格还挂在 MeshFilter 上 —— 认回来，别再赋一次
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

            m.vertices = QuadVerts(w, h);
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
                Debug.LogWarning("[CardBurnWrap] 找不到 shader " + ShaderName +
                                 "，请确认它已导入工程，或用菜单 GameObject/VFX/Card Burn Wrap 生成。");
                return null;
            }
            return new Material(sh) { name = ShaderName + "_Runtime", hideFlags = HideFlags.HideAndDontSave };
        }

#if UNITY_EDITOR
        static Material FindMaterialAsset()
        {
            var guids = UnityEditor.AssetDatabase.FindAssets("CardBurnWrap t:Material");
            for (int i = 0; i < guids.Length; i++)
            {
                var path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                if (System.IO.Path.GetFileNameWithoutExtension(path) != "CardBurnWrap") continue;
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
        /// 为什么不给「一个颜色染全部」：火焰走预乘 over，暗部是「同色相压暗」，
        /// 纯白乘 0.30 得到灰 —— 无彩色没有「极热」的读数，整张卡读作白霜。
        /// 所以白焰必须靠 hot 给一点暖黄、core 给一点冷蓝才撑得起来。
        ///
        /// 嵌套在本类里，是为了让 CardBurnFX 那份同名 struct 不跟它抢名字 ——
        /// 两个特效可以同时拷进工程。
        /// </summary>
        [System.Serializable]
        public struct Palette
        {
            [Tooltip("焦层 + 烤色薄雾。要深 —— 它是「已经烧过的地方」")]
            public Color deep;
            [Tooltip("火焰中段，面积最大 —— 整体色相基本由它决定")]
            public Color core;
            [Tooltip("白热核。**别给纯白**：无彩色读作霜，要给一点偏冷或偏暖")]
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

            /// <summary>紫火 —— 法术 / 灵体。火焰区实测 0.35 / 0.12 / 0.62</summary>
            public static Palette Phantom
            {
                get
                {
                    return new Palette(Rgb(0.040f, 0.015f, 0.060f), Rgb(0.450f, 0.100f, 0.850f),
                                       Rgb(0.900f, 0.750f, 1.000f), Rgb(0.550f, 0.200f, 1.000f));
                }
            }

            /// <summary>
            /// 紫黑 —— 幽冥 / 诅咒。比 Phantom 整体暗一半（卡内亮度 0.17 vs 0.35），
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
            /// 根因是形状：内部火面是连续的一片，低饱和时失去「火舌」的读数。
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
