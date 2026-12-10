Shader "FFF7/VFX/ScoreVanish"
{
    // 分数消散 —— 圆形分数牌（背景 / 边框 / 数字，3~8 个 SpriteRenderer 叠成）的删除特效。
    //
    // 为什么是"先覆盖、再隐藏、再消散"，而不是直接在分数牌上做侵蚀：
    //   · SpriteRenderer 的网格**紧贴图像边缘**（Full Rect 也是），像素往外飞就被 quad 裁掉，
    //     所以单层做不出"消散"，只能做"被吃掉"。
    //   · 三层各自做侵蚀，边界各啃各的，读作"三个图层分别消失"，不是"一块牌子没了"。
    //   · 覆盖层是一个**自带留白的不透明圆盘**：它先把整块牌盖死，盖满的那一帧由调用方
    //     把下面的 SR 一次性关掉（几何上已经看不见跳变），然后这块"壳"自己炭化、被烧散。
    //
    // 时间轴（同一个 progress 0..1）：
    //     p 0.00 – 0.12   覆盖   整个圆盘从 alpha 0 淡到 1（下面那张牌逐渐被蒙住，形状不动）
    //     p = 0.12        隐藏   调用方关掉所有 SpriteRenderer（此刻整盘 alpha 正好 = 1）
    //     p 0.12 – 0.46   炭化   壳压成灰、表面斑驳，极轻微呼吸
    //     p 0.40 – 1.00   消散   壳从外沿往里退，退到的那条边在发亮；碎屑上浮、下面冒烟
    //     p = 1           全 0（一个像素都不剩）
    //
    // 混合：预乘 over（Blend One OneMinusSrcAlpha）—— 壳必须能**真的**遮住下层；
    // 加色层（边缘余温 / 碎屑 / 边界发光）把 a 留 0，只叠光不遮挡。
    //
    // 坐标口径：**本地米**。quad 网格本身就是目标尺寸（Transform 恒 1,1,1）。
    // 牌是圆的，所以这里用 rn = r / R 而不是 SDF：0 = 牌心，1 = 牌的外沿（含 lightBg 光晕）。
    Properties
    {
        [Header(Appearance)]
        _ShellColor     ("覆盖壳颜色（取分数牌主色）", Color)       = (0.215, 0.235, 0.285, 1)
        _AshColor       ("焦色（炭化后）",             Color)       = (0.070, 0.026, 0.020, 1)
        // 余温色要**亮**：over 混合下输出上限就是 src 颜色，
        // 大面积铺一张 (0.9,0.17,0.06) 的深红，结果只会读成一层红漆，不会发光。
        _FireColor      ("余温 / 边缘发光颜色",         Color)       = (1.000, 0.360, 0.090, 1)
        _HotColor       ("白热核颜色",                 Color)       = (1.000, 0.780, 0.420, 1)
        _SmokeColor     ("烟色",                       Color)       = (0.310, 0.300, 0.310, 1)

        [Header(Common)]
        _Tint           ("色调",                       Color)       = (1, 1, 1, 1)
        _Intensity      ("整体亮度",                   Range(0.05, 4)) = 1.00
        _Level          ("等级 0-3",                   Range(0, 3)) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("深度测试（3D 用 4）", Float) = 4

        // ---- 以下由 ScoreVanishFX.cs 通过 MPB 写入，材质上不显示 ----
        [HideInInspector] _On         ("开关 0-1",             Range(0, 1))  = 1
        [HideInInspector] _Progress   ("总进度 0-1",            Range(0, 1))  = 0
        [HideInInspector] _Seed       ("随机种子",              Range(0, 1))  = 0.35

        // 尺寸：牌半径（米）与 quad 半宽（米）。两者之比 = 1 + 2·padding
        [HideInInspector] _Radius     ("分数牌半径（米）",       Float)        = 0.1200
        [HideInInspector] _QuadSize   ("Quad 半宽（米）",        Float)        = 0.1920

        [HideInInspector] _CoverEnd   ("覆盖结束 0-1",          Range(0.04, 0.4)) = 0.12
        [HideInInspector] _CharEnd    ("炭化结束 0-1",          Range(0.15, 0.8)) = 0.46
        [HideInInspector] _VanishStart("消散起点 0-1",          Range(0.10, 0.9)) = 0.40

        // ---- 消散段 ----
        [HideInInspector] _AshScale   ("侵蚀轮廓参差尺度",       Range(0.2, 4.0))  = 1.00
        [HideInInspector] _AshEdge    ("侵蚀边缘宽度",           Range(0.02, 0.40)) = 0.13
        [HideInInspector] _AshGlow    ("侵蚀边缘余烬亮度",       Range(0, 4))      = 0.95
        [HideInInspector] _AshRise    ("侵蚀向上推进",           Range(0, 2))      = 1.00
        [HideInInspector] _Smoke      ("烟浓度",                 Range(0, 2))      = 0.60
        [HideInInspector] _Ember      ("碎屑亮度",               Range(0, 2))      = 0.55
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest [_ZTest]
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv     : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv  : TEXCOORD0;
            };

            float4 _ShellColor, _AshColor, _FireColor, _HotColor, _SmokeColor, _Tint;
            float _Intensity, _Level;
            float _On, _Progress, _Seed, _Radius, _QuadSize;
            float _CoverEnd, _CharEnd, _VanishStart;
            float _AshScale, _AshEdge, _AshGlow, _AshRise, _Smoke, _Ember;

            // ---- 值噪声 / fbm（与 CardCrumble 同一份实现）----
            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float VNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);          // 平滑插值，否则格子边缘是折线
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float FBM(float2 p)
            {
                float s = 0.0, amp = 0.5;
                [unroll] for (int k = 0; k < 4; k++)
                {
                    s += VNoise(p) * amp;
                    // 每次转一点再放大，纯缩放会残留轴向对齐的"方格"
                    p = float2(p.x * 1.6 - p.y * 1.2, p.x * 1.2 + p.y * 1.6);
                    amp *= 0.5;
                }
                return s / 0.9375;                    // 归一化到 0..1
            }

            // 碎屑：格子里一颗上浮的小亮点，只有一部分格有
            float Embers(float2 q, float t, float scale, float speed, float salt)
            {
                float2 g = q * scale;
                g.y += t * speed;
                float2 id = floor(g);
                float2 f  = frac(g) - 0.5;
                float rnd = Hash21(id + salt);
                float2 off = float2(Hash21(id + salt + 13.1), Hash21(id + salt + 7.7)) - 0.5;
                float r = 0.05 + 0.10 * rnd;
                float m = smoothstep(r, r * 0.30, length(f - off * 0.55));
                m *= 0.55 + 0.45 * sin(t * 9.0 + rnd * 31.0);   // 各自闪
                return m * step(0.86, rnd);
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv  = v.uv;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float on = saturate(_On);
                if (on <= 1e-4) return float4(0, 0, 0, 0);

                float p  = saturate(_Progress);
                float R  = max(_Radius, 1e-4);
                float2 q = (i.uv - 0.5) * (2.0 * _QuadSize);
                float  r = length(q);
                float  rn = r / R;                 // 0 = 牌心，1 = 牌外沿
                float  t  = _Time.y;

                // ---- 画布收边 ----
                // 固定按 padding 收软边，烟与碎屑不会在 quad 边界切出一条直线
                float padM  = max(_QuadSize - R, 1e-4);
                float fadeW = max(0.60 * padM, 0.003);
                float e1    = saturate((_QuadSize - r) / fadeW);
                float edge  = e1 * e1 * (3.0 - 2.0 * e1);
                // 硬归零：像素中心永远差半像素到边，只靠 smoothstep 会在四边留 ~7e-4 的残光
                edge *= step(r, _QuadSize - 0.0015);

                // 盘形遮罩：覆盖壳不许溢出到 R 外（否则会盖到棋盘上）。
                // **必须很陡（1.015 → 0.995）**：软边留 1.5% 的半径宽时，
                // 牌的最外沿一圈 alpha 只有 0.86 —— 隐藏下层那一瞬间，那圈会透出下面的光晕，
                // 读作"边上一闪"。0.5% 的半径 ≈ 0.6 mm，肉眼看不出台阶。
                float plate = smoothstep(1.022, 1.004, rn);

                // ---- 三段进度 ----
                float pCov  = saturate(p / max(_CoverEnd, 1e-3));
                float pChar = saturate((p - _CoverEnd) / max(_CharEnd - _CoverEnd, 1e-3));
                float pV    = saturate((p - _VanishStart) / max(1.0 - _VanishStart, 1e-3));

                // ---- 覆盖：整个圆盘一起淡入（alpha 0 → 1）----
                // 不做"从牌心往外铺"。铺的过程里，边界是一条一直在动的线、外沿迟一步才出现，
                // 读作「一个圆在长大」；而这里要的是「这张牌被一层壳整个盖住」——
                // 壳一开始就在、形状不动，只是**越来越实**。
                // 半透明期间能看见下面的牌一点点被蒙住，pCov = 1 时正好全实，
                // 那一刻才隐藏下层，所以隐藏本身看不见。
                //
                // 曲线用 pow 1.25（略 ease-in）：线性淡入在中段那两三帧像"亮度跳了一档"，
                // 1.25 次方让起步慢、收尾快，读作「被浸没」而不是「淡入一张贴图」。
                float  covA  = pow(pCov, 1.25);
                float  cover = plate * covA;
                // 起手门：p = 0 必须一个像素都没有（"没在播"就等于不该有这个特效）
                cover *= smoothstep(0.0, 0.02, p);

                // ---- 炭化：壳压成灰 ----
                // 同上：1.8/R → 侵蚀缺口约 3 cm 一个（2.05 倍之后再乘，落在 3 cm 上下）
                float2 npq  = q * (1.8 / R) + _Seed * 37.0;
                float  mott = FBM(npq * 1.15 + float2(0.0, t * 0.08) + 8.0);
                float  charK = smoothstep(0.0, 0.62, pChar);

                // 壳底色：覆盖时是分数牌的主色，炭化后往中性灰拉。
                // ⚠ 灰的亮度是硬指标：ASH 只有 0.07，直接乘出来是 0.04~0.10，和棋盘底板
                //    （0.052）一样暗 —— 深色底上整块灰会"看不见"，看上去像"已经吃光了、
                //    只剩几点余烬"。中性灰必须给到 0.15 起。
                // 覆盖壳保持接近牌本身的亮度（0.86~1.14 的起伏很小）：它要读作「牌被盖住了」；
                // 炭化后才压到 0.16 左右 —— 中间这段「明显变暗、表面起斑」才是炭化的读数。
                float3 shellBase = _ShellColor.rgb * (0.86 + 0.28 * mott);
                // 0.175 / 暖色权重 0.12：牌本身约 0.21 亮度，灰壳落在 0.17 ——
                // 比牌暗一点、色相从蓝转灰，才读作「烧成灰了」而不是「牌被涂黑了」。
                float3 neutral   = float3(0.155, 0.150, 0.146);
                // 暖色底只留 22%：ash 乘 3.4 之后是 (0.24, 0.09, 0.07)，权重一高整块就
                // 读作「烤肉 / 皮革」。炭灰应该是中性灰，红棕只当一点点余温。
                float3 ashTone   = lerp(_AshColor.rgb * 2.2, neutral, 0.88) * (0.78 + 0.50 * mott);
                float3 shell     = lerp(shellBase, ashTone, charK);
                // 极轻微的呼吸（±4%）：炭化段完全静止的壳读作"一张贴图"，动多了又变成"画面在滑"
                // 边框痕迹：分数牌的边框在 rn ≈ 0.88 上（画出来是那一圈亮环）。
                // 覆盖盘把边框一起盖掉之后，整块变成"没有轮廓的灰球"—— 读作"牌膨胀成一团雾"。
                // 留一条略亮的环，眼睛才认得"这还是那块牌，只是被熏黑了"。
                // 炭化后逐渐减弱（灰壳不该还有一圈亮边），但不完全消失。
                float  rimTrace = exp(-pow((rn - 0.878) / 0.034, 2.0));
                shell *= 1.0 + 0.62 * rimTrace * (1.0 - 0.70 * charK);
                shell *= 0.96 + 0.08 * sin(t * 2.1 + mott * 9.0) * charK;
                // 淡入时壳本身也比终态暗 12%：半透明 + 偏暗 = "一层东西从暗处浮上来"。
                // 只压暗 12%，再多就变成"牌先黑一下再亮"，读作闪烁。
                shell *= 0.88 + 0.12 * covA;

                // ---- 消散：从外沿往里退 ----
                // en：0 = 牌外沿（先被吃掉），1 = 牌心（最后才没）。剩下的是 en > eW 的那块。
                float  en    = saturate(1.0 - rn);
                float  uvcY  = 0.5 + 0.5 * (q.y / R);        // 0 = 下，1 = 上
                float  asF   = -1.25 * _AshRise * pV;        // 采样坐标上移 = 整条边界往上带
                float  asK   = 2.05 * max(_AshScale, 0.10);
                float  nA    = FBM(npq * asK + float2(0.34 * pV, asF) + 71.0);
                float  nA2   = FBM(npq * (asK * 2.70) + float2(-0.62 * pV, asF * 1.55) + 19.0);
                // 边缘参差：低频决定"哪一边先退"，高频只加碎齿。
                // 整体抬 +0.08：不留这一抬，噪声的负半周会让某些边"一点没退"，
                // 于是那一段直接沿用牌自己的圆周轮廓 —— 一个完美圆弧，一眼假。
                float  rag   = (nA - 0.5) * 0.46 + (nA2 - 0.5) * 0.11 + 0.08;
                // 底边先退、顶边最后退（灰烬被上升气流带走）；幅度只有 0.22，
                // 再大顶边就停在圆周上，"侵蚀"会退化成"裁剪"。
                float  upBias = (0.5 - uvcY) * 0.22 * _AshRise;
                // 起手门：pV = 0 时参差必须真的是 0，否则消散起点那一帧会凭空掉一圈皮
                // 0.20 → 0.05：起手 5% 就走满，否则消散开头那几帧边界是一个**完美圆弧**
                // （参差还没长出来），一圈均匀橙光读作「给牌描了个金边」。
                float  ragOn  = smoothstep(0.0, 0.05, pV);
                rag    *= ragOn;
                upBias *= ragOn;

                // 面积大致线性：剩下的线性尺寸 ≈ (1-pV)^0.65
                float  reach = 1.0 - pow(saturate(1.0 - pV), 0.65);
                // 末段硬兜底：1.95 大过 en 上界(1) + 参差/上偏的负偏差，保证 pV = 1 一个像素不剩
                reach = lerp(reach, 1.95, smoothstep(0.92, 1.0, pV));

                float  eW = reach + rag + upBias;
                // pV = 0 必须与"没有侵蚀"完全一致
                eW = lerp(-1.0, eW, smoothstep(0.0, 0.015, pV));
                float  soft = 0.032;
                float  keep = smoothstep(eW - soft, eW + soft, en);

                // 侵蚀前沿：整段**只有一条**，贴着剩余材料的内侧边缘（不是网状）。
                // 高斯而不是三角峰：三角峰在阈值处会切出一条硬边，放大看像"描的线"。
                // 带宽 0.34 → 0.46：0.34 时那条带只有 4 mm，一圈连续的细亮线读作「描了个金边」，
                // 加粗到 0.46 才有火舌的体积。
                float  gon   = max(_AshEdge, 0.02) * 0.46;
                float  gd    = (en - (eW + gon * 0.62)) / max(gon, 1e-4);
                float  band  = exp(-gd * gd) * keep;
                // 一闪一暗要拉得开：整圈均匀亮 = "描了个边"，一段亮一段灭才是还在烧
                // 段长也要够：npq 已经是 1.8/R，再乘 3.2 → 波长 2 cm，圆周长 75 cm 上有 37 段，
                // 平均下来就是「整圈一样亮」。乘 1.5 → 4 cm 一段，一段亮一段灭才读得出来。
                // 门限抬到 0.45 起：0.34 时 FBM 均值(0.5)那一段也亮着，整圈就是均匀的一环；
                // 0.45 起一半以上的弧段直接灭掉，才是"这一段在烧、那一段已经熄了"。
                float  edgeFlick = 0.05 + 1.70 * smoothstep(0.45, 0.82,
                                     FBM(npq * 1.5 + float2(0.0, -2.4 * _AshRise * pV) + 53.0));
                // 开火弧段：消散刚起步时只烧 2~3 段弧，30% 之后才铺满整圈。
                // 不加这一层的话，第一帧就是"整个圆周同时亮起来" —— 读作描边，不是烧。
                float  ignite = smoothstep(0.0, 0.30, pV);
                float  seg    = smoothstep(0.42, 0.78, FBM(npq * 0.55 + 77.0));
                float  bandOn = lerp(seg, 1.0, ignite);
                float  ashGlow = _AshGlow * band * bandOn * edgeFlick * smoothstep(0.0, 0.02, pV);

                // ---- 烟：被吃掉的地方往上冒 ----
                // 采样坐标上升 = 烟往上走；只出现在已经空掉的那片（1 - keep），
                // 允许飘出 R 一点（1.00 → 1.35 软收），但不许飘到画布边被切直。
                float2 ns    = q * (3.0 / R) + float2(0.0, -t * 0.55 - pV * 1.20) + _Seed * 61.0;
                float  smN   = FBM(ns);
                float  smGate = smoothstep(0.06, 0.30, pV) * (1.0 - smoothstep(0.88, 1.0, pV));
                // 门限 0.50 起（不是 0.36）：烟铺满整片「已吃掉」的区域 = 蒙了一层灰纱
                float  aSmk  = smoothstep(0.50, 0.92, smN) * 0.26 * _Smoke * smGate
                             * (1.0 - keep) * smoothstep(1.35, 1.00, rn) * plate;

                // ---- 碎屑：烧掉的地方往上飘的小火星 ----
                float emb = Embers(q, t, 12.0 / R, 1.40, _Seed * 91.0)
                          + 0.65 * Embers(q, t, 19.0 / R, 0.95, _Seed * 53.0);
                // 只在「已经被吃掉」的地方密集（壳中间留 22%）：不乘的话整块壳上
                // 撒满静止的白点，读作「星空」而不是「灰烬在往上飘」。
                emb *= _Ember * smoothstep(0.08, 0.50, pV) * (1.0 + 0.60 * pV)
                     * (0.22 + 0.78 * (1.0 - keep));

                // ---- 合成（预乘 over）----
                float3 tintRGB = _Tint.rgb;
                float3 shellC  = shell     * tintRGB;
                float3 fireC   = _FireColor.rgb  * tintRGB;
                float3 hotC    = _HotColor.rgb   * tintRGB;
                float3 smokeC  = _SmokeColor.rgb * tintRGB;

                // 0) 覆盖壳：淡入期按 alpha 半透明（下面的牌还在，看得见），
                //    到 pCov = 1 时 alpha = 1、牌正好被完全蒙住 —— 隐藏下层就在那一刻，无跳变。
                //    外沿压暗 40%：读作"原来的光晕被吃掉了"，同时给隐藏那一刻留同样的暗边
                float  aShell = cover;
                float3 c = shellC * aShell;
                float  a = aShell;
                // 压暗 0.40（不是 0.52）：压太狠外圈就糊成一团雾，读作「云」而不是「牌」
                c *= 1.0 - 0.40 * smoothstep(0.82, 1.0, rn);

                // 1) 消散：keep 同时压颜色与 alpha。预乘下必须一起乘，
                //    只压 alpha 会让"被吃掉的地方"留一圈半透明的炭色（脏玻璃）。
                c *= keep;
                a *= keep;

                // 2) 烟（被吃掉的地方，半透明 over）
                float aS = saturate(aSmk);
                c = smokeC * aS + c * (1.0 - aS);
                a = aS + a * (1.0 - aS);

                // 3) 加色层（a = 0，只加光不遮挡）
                //    炭化中的余烬斑：必须**成斑**，整片均匀的暗红读作"棕色的饼"
                // 门限 0.68 起（不是 0.55）：0.55 时约 30% 面积挂着一层暗橙，
                // 叠在灰壳上整块读作「红棕色的饼 / 烤肉」。要的是**稀疏的亮热点**，
                // 面积小、亮度高 —— 眼睛才读作"还有几处在烧"。
                float patch = smoothstep(0.68, 0.96,
                                  FBM(npq * 2.4 + float2(0.0, t * 0.20) + 41.0));
                c += fireC * (patch * charK * (1.0 - 0.80 * pV) * 0.34 * keep * plate);
                //    侵蚀前沿：整段唯一的高光，也是"这块灰正在被烧掉"的唯一读法
                c += lerp(fireC, hotC, 0.45) * ashGlow;
                //    碎屑必须乘 keep：不乘的话，空掉的地方还挂着星星点点，一眼看出有层底
                c += lerp(fireC, hotC, 0.55) * (emb * keep * plate);

                // ---- 包络 ----
                float lv = saturate(_Level / 3.0);
                // 起手门 + 收尾门。p = 0 纯 0（未播放不许有任何常驻效果）；
                // p = 1 纯 0（消散完就该什么都不剩，不靠调用方擦屁股）。
                float startGate = smoothstep(0.0, 0.02, p);
                float endGate   = 1.0 - smoothstep(0.985, 1.0, p);

                float k      = _Intensity * (0.90 + 0.22 * lv) * edge * startGate * endGate;
                float aScale = saturate(_Intensity) * edge * startGate * endGate;

                return float4(c * k * on, saturate(a * aScale * on));
            }
            ENDCG
        }
    }

    Fallback Off
}
