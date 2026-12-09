Shader "FFF7/VFX/CardCrumble"
{
    // 卡牌焚毁·烧尽 —— CardBurn 的完整版：**火包住卡 → 烧透成灰 → 灰被一块块吃掉，什么也不剩**。
    //
    // 和 CardBurn 的关系：
    //   CardBurn 只有前两段（火包裹 + 烧穿），末帧停在"一整块灰卡"上 —— 但销毁不会停在
    //   一块完整的灰上，灰自己也会被烧掉。这个 shader 把进度轴切成三段：
    //
    //     p 0.00 ─ 0.26   包裹：火从四边涌入盖满整卡，卡面还是完整的（人物隐约可见）
    //     p 0.26 ─ 0.70   烧穿：等深线往里啃，最后被焦层压成一块灰（同 CardBurn）
    //     p 0.66 ─ 1.00   烧尽：灰从**轮廓四边往里退**，退到的那条边在发亮（还在烧），
    //                     底边先退顶边后剩，最后什么都不剩
    //
    // 第三段的两条死路（都试过，都废了，别再走）：
    //   · "裂开 / 碎块飞散"（第一版）：碎块有几何边缘，读起来是"卡片被打碎了"，是**外力**。
    //     而且缝一挖空就露出下面那张完整卡面，必须先垫一层不透明暗底才不穿帮。
    //   · "在整卡上撒噪声取等值线"（第二版）：等值线是一圈圈闭合的细亮线，读作
    //     "裂纹 / 熔岩纹"——**看起来像卡裂了，不是像卡烧没了**。
    //   唯一正确的读法：剩下的材料是**一整块**，轮廓不规则、越来越小。所以进度轴就用
    //   CardBurn 的 en（0 = 卡轮廓，1 = 卡心），只是这里它是"退到哪"，而不是"烧到哪"。
    //
    // 混合：预乘 over（Blend One OneMinusSrcAlpha），同 CardBurn —— 焦层要能压暗卡面。
    //
    // 坐标口径：**本地米**。quad 网格本身就是目标尺寸（Transform 恒 1,1,1）。
    Properties
    {
        [Header(Appearance)]
        _AshColor       ("焦色（烧完的颜色）", Color)       = (0.070, 0.026, 0.020, 1)
        // 火焰色要**亮**：over 混合下输出上限就是 src 的颜色，
        // 大面积铺一张 (0.9,0.17,0.06) 的深红，结果只会读成一层红漆，不会发光。
        _FireColor      ("火焰颜色",           Color)       = (1.000, 0.360, 0.090, 1)
        _HotColor       ("白热核颜色",         Color)       = (1.000, 0.780, 0.420, 1)
        _RimColor       ("卡边灼烧颜色",       Color)       = (1.000, 0.380, 0.120, 1)

        [Header(Common)]
        _Tint           ("色调",               Color)       = (1, 1, 1, 1)
        _Intensity      ("整体亮度",           Range(0.05, 4)) = 1.00
        _Level          ("等级 0-3",           Range(0, 3)) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("深度测试（3D 用 4）", Float) = 4

        // ---- 以下由 CardCrumbleFX.cs 通过 MPB 写入，材质上不显示 ----
        [HideInInspector] _On         ("开关 0-1",             Range(0, 1))  = 1
        [HideInInspector] _Progress   ("总进度 0-1",            Range(0, 1))  = 0
        [HideInInspector] _Seed       ("随机种子",              Range(0, 1))  = 0.35
        [HideInInspector] _CharOpacity("焦层遮盖度",            Range(0, 1))  = 0.72
        [HideInInspector] _FireOpacity("火焰遮盖度",            Range(0, 1))  = 0.68
        [HideInInspector] _FireScale  ("火焰尺度（越大越碎）",   Range(0.3, 3)) = 1.00
        [HideInInspector] _FireSpeed  ("火焰上升速度",           Float)        = 0.35
        [HideInInspector] _Flicker    ("白热核闪烁速度",         Float)        = 6.00
        [HideInInspector] _HotGain    ("白热核亮度",             Float)        = 1.00
        [HideInInspector] _RimWidth   ("卡边灼烧宽度（× 短边）", Float)        = 0.032
        [HideInInspector] _RimGain    ("卡边灼烧亮度",           Float)        = 0.55
        [HideInInspector] _AuraReach  ("卡外光晕距离（米）",      Float)        = 0.014
        [HideInInspector] _AuraGain   ("卡外光晕亮度",           Float)        = 0.35
        [HideInInspector] _Ember      ("火星亮度",               Float)        = 0.55
        [HideInInspector] _HalfW      ("卡牌半宽",               Float)        = 0.16
        [HideInInspector] _HalfD      ("卡牌半深",               Float)        = 0.22
        [HideInInspector] _Corner     ("卡牌圆角",               Float)        = 0.0174
        [HideInInspector] _QuadW      ("Quad 宽",                Float)        = 0.3584
        [HideInInspector] _QuadH      ("Quad 高",                Float)        = 0.4928
        [HideInInspector] _Unit        ("卡牌短边",              Float)        = 0.32

        // ---- 烧尽段 ----
        [HideInInspector] _AshStart   ("烧尽起点 0-1",           Range(0.40, 0.95)) = 0.66
        [HideInInspector] _AshScale   ("烧尽轮廓参差尺度",        Range(0.2, 4.0))   = 1.00
        [HideInInspector] _AshEdge    ("烧尽边缘宽度",            Range(0.02, 0.40)) = 0.13
        [HideInInspector] _AshGlow    ("烧尽边缘余烬亮度",        Range(0, 4))       = 0.95
        [HideInInspector] _AshRise    ("烧尽向上推进",            Range(0, 2))       = 1.00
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

            float4 _AshColor, _FireColor, _HotColor, _RimColor, _Tint;
            float _Intensity, _Level;
            float _On, _Progress, _Seed, _CharOpacity, _FireOpacity;
            float _FireScale, _FireSpeed, _Flicker, _HotGain;
            float _RimWidth, _RimGain, _AuraReach, _AuraGain, _Ember;
            float _HalfW, _HalfD, _Corner, _QuadW, _QuadH, _Unit;
            float _AshStart, _AshScale, _AshEdge, _AshGlow, _AshRise;

            // 时间轴：三段的分界。改这里要同步 CardCrumbleFX.cs 的默认 duration 与 README。
            #define BURN_START 0.26
            #define BURN_END   0.70

            float RoundBox(float2 p, float2 halfSize, float r)
            {
                float2 q = abs(p) - (halfSize - r);
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            // ---- 值噪声 / fbm ----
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

            // 火星：格子里一颗上浮的小亮点，只有一部分格有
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

                float p    = saturate(_Progress);
                float unit = max(_Unit, 1e-4);

                float2 q  = (i.uv - 0.5) * float2(_QuadW, _QuadH);
                float2 hs = float2(_HalfW, _HalfD);
                float2 hq = float2(_QuadW, _QuadH) * 0.5;

                float t = _Time.y;

                // ---- 三段进度 ----
                // pBurn：烧穿段的内部进度（0 = 还没开始啃，1 = 整卡成灰）
                float pBurn = saturate((p - BURN_START) / (BURN_END - BURN_START));
                // pAsh：烧尽段。起点比烧穿结束**早 0.04** —— 灰刚烧满就已经在掉了，
                // 严格等 pBurn=1 才开始的话，中间会有一帧"完整的灰卡"愣在那儿。
                float pAsh  = saturate((p - _AshStart) / max(1.0 - _AshStart, 1e-3));

                // 卡牌 SDF（负 = 卡内）
                float d      = RoundBox(q, hs, _Corner);
                float inside = saturate(-d / (0.0015 * unit));

                // 画布四边：归一化 + 软收。固定 12 mm 收边，外晕不会在 quad 边界切出直边
                float2 padM  = max(hq - hs, 1e-4);
                float  fadeW = max(0.55 * min(padM.x, padM.y), 0.003);
                float2 e2    = saturate((hq - abs(q)) / fadeW);
                float  edge  = (e2.x * e2.x * (3.0 - 2.0 * e2.x)) *
                               (e2.y * e2.y * (3.0 - 2.0 * e2.y));
                // 硬归零：像素中心永远差半像素到边，只靠 smoothstep 会在四边留 ~7e-4 的残光
                edge *= step(abs(q.x), hq.x - 0.0015) * step(abs(q.y), hq.y - 0.0015);

                // ---- 火焰场 ----
                float2 flow  = float2(0.0, -_FireSpeed * t);          // 热气流上升
                float2 np    = q * (6.0 * max(_FireScale, 0.05) / unit) * float2(1.0, 0.50) + _Seed * 37.0;

                float  warp  = FBM(np * 1.7 + flow * 0.6);
                float2 wp    = np + float2((warp - 0.5) * 1.8, 0.0) + flow;
                float  n     = FBM(wp);

                // ---- 燃尽覆盖率：0 = 还没烧到，1 = 已烧穿 ----
                // **全包围**：沿整条卡轮廓同时往里啃（en：0 = 卡轮廓，1 = 卡心，按短边归一）
                float2 uvC   = q / float2(max(_HalfW * 2.0, 1e-4), max(_HalfD * 2.0, 1e-4)) + 0.5;
                float  edgeD = max(-d, 0.0);
                float  en    = saturate(edgeD / max(min(_HalfW, _HalfD), 1e-4));

                // -0.16 起：p < BURN_START 时 W 还深在卡外，cov 恰好 0（"包裹段"卡一根毛都不掉）
                float  W     = lerp(-0.16, 1.20, pow(pBurn, 1.25));

                // 撕口：低频出大舌头、高频出碎齿
                float2 wq    = np * 2.35 + float2((warp - 0.5) * 2.0, (warp - 0.5) * 1.2) + flow;
                float  nIn   = FBM(wq);
                float  nIn2  = FBM(np * 6.4 + flow * 1.8 + 11.0);
                float  thr   = W + (nIn - 0.5) * 0.42 + (nIn2 - 0.5) * 0.14;
                float  cov   = 1.0 - smoothstep(thr, thr + 0.12, en);

                float  field = saturate(0.72 * n + 0.28 * (1.0 - en));

                float tendril = smoothstep(0.28, 0.84, FBM(np * 3.6 + flow * 1.5 + 23.0));
                float comp    = smoothstep(0.90, 1.0, pBurn);
                // 用「减」而不是「乘」：乘只把洞变暗，洞还是红的；减下去才是真的破洞
                cov = max(saturate(cov - (1.0 - tendril) * 0.55 * (1.0 - cov)), comp);

                float  nearFront = saturate(1.0 - abs(en - thr) / 0.55);

                // ---- 火力 ----
                // 包裹段（0→0.16）点燃；0.58 之后转焦（余烬），给烧尽段留 0.20 的底
                float blaze = (0.34 + 0.66 * smoothstep(0.0, 0.16, p))
                            * (1.0 - 0.80 * smoothstep(0.58, 0.82, p));

                float detail = smoothstep(0.38, 0.92, FBM(np * 4.2 + flow * 2.0));
                // 纵向偏置收着用（0.82+0.34）：四边同时烧，底边不该比顶边亮一倍
                float rise   = 0.82 + 0.34 * (1.0 - uvC.y);
                // 烧过多久：0 = 正好在前锋上，1 = 早就烧成炭。火全亮在**前锋**上才读作"火在往里走"
                float backD  = saturate((thr - en) / 0.50);
                float glowL  = pow(1.0 - backD, 1.7);
                float heat   = saturate(cov * (0.26 + 0.92 * glowL * (0.45 + 0.55 * field))
                                             * (0.78 + 0.32 * detail) * rise);

                // 余烬纹：火还没到的那一圈被"烤"出来的龟裂/爬行纹
                float veinWarp = FBM(np * 1.3 + flow * 0.45);
                float vein     = smoothstep(0.52, 0.94,
                                   FBM(np * 2.1 + veinWarp * 2.6 + flow * 0.7 + 31.0));

                float fine   = smoothstep(0.35, 0.85, FBM(np * 9.0 + flow * 3.0));
                float front  = 4.0 * cov * (1.0 - cov) * (0.30 + 0.70 * detail) * (0.55 + 0.90 * fine);
                float fire   = saturate((pow(heat, 1.15) + front * 0.55) * blaze * 1.15);

                // 火面：铺满整卡的一层火焰纹理（"全包围"的正面），烧穿完成就退场。
                // 系数是这张卡全部观感的关键：火面太弱（0.30）时包裹段只有卡边一圈橙，
                // 卡心还是原来的白卡 —— 那读作"边缘着火了"，不是"卡被火包住"。
                // 1.30 的饱和抬升把 sheet 的中值从 0.35 提到 0.5 左右，卡心才有火。
                // ⚠ 这三个数和 CardBurn **必须一样**。这里调强过一版（0.32/0.60 ×1.30、底 0.42），
                // 结果火面铺满整卡、只剩零碎灰点透出来 —— 读作"一层橙色硬壳"，不是"卡在烧"。
                // 卡面必须能从火缝里看见，那张卡才还是"卡"。
                float  sn1    = FBM(np * 2.60 + flow * 1.10 + 5.0);
                float  sn2    = FBM(np * 6.20 + flow * 2.30 + 17.0);
                float  sheet  = smoothstep(0.36, 0.70, 0.52 * sn1 + 0.48 * sn2);
                float  ign    = smoothstep(0.02, 0.24, p);
                float  aSheet = sheet * ign * (0.30 + 0.55 * (1.0 - en)) * blaze
                              * (1.0 - smoothstep(0.60, 0.74, p));

                // 白热核：稀疏的亮芯（噪声门保证「白」只出现在几团）
                float flick   = 0.80 + 0.20 * sin(t * _Flicker + n * 14.0);
                float hotMask = smoothstep(0.62, 0.94, FBM(np * 2.3 + flow * 0.9));
                float hot     = pow(saturate(fire), 3.4) * hotMask * _HotGain * flick;

                // 卡边灼烧：贴卡轮廓的一圈，亮暗沿边长出来
                // 烧尽段要**早退**（0.64→0.82，不是 0.70→0.92）：卡边是侵蚀最先吃掉的地方，
                // 卡边已经没了还亮着一圈，就是"轮廓被描了道橙线"。
                float rimW  = max(_RimWidth * unit, 1e-4);
                float rimWave = smoothstep(0.25, 0.85, FBM(np * 2.2 + flow * 0.4));
                float rim   = exp(-abs(d) / rimW) * _RimGain * blaze
                            * smoothstep(0.10, 0.45, p) * (0.45 + 0.95 * rimWave)
                            * (1.0 - smoothstep(0.64, 0.82, p));

                // 卡外光晕：只算卡外（d > 0），否则卡内会被叠两遍
                float auraNoise = 0.62 + 0.62 * FBM(q * (4.0 / unit) + flow * 0.35);
                float outside = smoothstep(0.0, 0.0015 * unit, d);
                float aura = exp(-max(d, 0.0) / max(_AuraReach, 1e-4)) * _AuraGain
                           * blaze * auraNoise * outside * (1.0 - 0.55 * pAsh);

                // 火星：烧穿的地方溅；烧尽段整体加强（灰烬正在往上散）
                // ⚠ keep 还没算出来，这里不能乘 —— 留到加色层再乘（见下面的 emb * keep）。
                float emb = Embers(q, t, 34.0 / unit, 1.6, _Seed * 91.0)
                          + 0.65 * Embers(q, t, 21.0 / unit, 1.05, _Seed * 53.0);
                emb *= _Ember * blaze * smoothstep(0.15, 0.75, cov) * inside
                     * (1.0 + 1.30 * pAsh);

                // ---- 烧尽：从卡轮廓往里退 ----
                // ⚠ 上一版是在**整张卡**上撒一层噪声、再取它的等值线（阈值从卡外推到 1.0）。
                //    那得到的是**网状的细亮线** —— 读作"裂开 / 熔岩纹"，不是"被烧掉"。
                //    烧掉只有一个读法：剩下的材料是**一整块**，轮廓不规则、越来越小，最后不剩。
                //    所以这里不再有第二张噪声阈值，只让 en（0 = 卡轮廓，1 = 卡心）的边界往里爬。
                //    reach 就是"退到哪"：0 → 一点没退，>1.4 → 连卡心都退完。
                float  asF   = -1.25 * _AshRise * pAsh;        // 采样坐标上移 = 整条边界往上带
                float  asK   = 2.05 * max(_AshScale, 0.10);
                float  nAsh  = FBM(np * asK + float2(0.34 * pAsh, asF) + 71.0);
                float  nAsh2 = FBM(np * (asK * 2.70) + float2(-0.62 * pAsh, asF * 1.55) + 19.0);
                // 边缘参差：低频决定"哪一边先退"（大缺口），高频只加碎齿。
                // 全是低频 → 边界是一条光滑的云边（像烟）；全是高频 → 变成一团毛刺。
                // 整体再抬 +0.08：不留这一抬，噪声的负半周会让某些边"一点没退"，
                // 于是那一段直接沿用卡牌自己的轮廓 —— 直边 + 圆角，一眼假。
                float  rag    = (nAsh - 0.5) * 0.46 + (nAsh2 - 0.5) * 0.11 + 0.08;
                // 底边先退、顶边最后退 —— 灰烬被上升气流带走，剩下的部分往上爬。
                // 幅度只有 0.22（不是 0.5）：偏置太大时顶边正好停在卡轮廓上，
                // 那条直边会原样保留下来，"侵蚀"立刻变成"裁剪"。
                float  upBias = (0.5 - uvC.y) * 0.22 * _AshRise;
                // 起手门：pAsh=0 时参差必须真的是 0，否则 ashStart 那一帧会凭空掉一圈皮
                float  ragOn  = smoothstep(0.0, 0.20, pAsh);
                rag    *= ragOn;
                upBias *= ragOn;
                // 面积大致线性：剩下的线性尺寸 ≈ (1-pAsh)^0.65，平方才是面积
                float  reach  = 1.0 - pow(saturate(1.0 - pAsh), 0.65);
                // 末段硬兜底：1.95 大过 en 上界(1) + 参差/上偏的负偏差(0.30+0.25)，
                // 保证 pAsh=1 时无论噪声取什么值都一个像素不剩。0.92 起才开始收。
                reach = lerp(reach, 1.95, smoothstep(0.92, 1.0, pAsh));

                float  eW    = reach + rag + upBias;
                // pAsh=0 必须与"没有侵蚀"完全一致：否则 ashStart 那一帧卡边会凭空半透明掉一圈
                eW = lerp(-1.0, eW, smoothstep(0.0, 0.015, pAsh));
                float  soft  = 0.032;
                // en 小 = 贴边（先被吃掉），en 大 = 卡心（最后才没）→ 剩下的是 en > eW 的那块
                float  keep  = smoothstep(eW - soft, eW + soft, en);

                // 燃烧前沿：整段**只有一条**，贴着剩余材料的内侧边缘（不是网状）。
                // 用高斯而不是三角峰：三角峰在阈值处会切出一条硬边，放大看像"描的线"。
                // 带子中心放在 eW 内侧 0.62 个带宽处 —— 正好压在被 keep 半透明化的那圈上。
                float  gon   = max(_AshEdge, 0.02) * 0.34;
                float  gd    = (en - (eW + gon * 0.62)) / max(gon, 1e-4);
                float  band  = exp(-gd * gd) * keep;
                // 边界自己闪：不加这个，等值线是一条静止的亮线，读作"描了个边"
                // 一闪一暗要**拉得开**：整圈均匀亮 = "描了个边"，一段亮一段灭才是还在烧
                float  edgeFlick = 0.22 + 1.30 * smoothstep(0.30, 0.86,
                                     FBM(np * 3.2 + float2(0.0, -2.4 * _AshRise * pAsh) + 53.0));
                float  ashGlow = _AshGlow * band * edgeFlick
                               * smoothstep(0.0, 0.02, pAsh) * inside;

                // ---- 合成（预乘 over）----
                float3 tintRGB = _Tint.rgb;
                float3 ashC    = _AshColor.rgb  * tintRGB;
                float3 fireC   = _FireColor.rgb * tintRGB;
                float3 hotC    = _HotColor.rgb  * tintRGB;
                float3 rimC    = _RimColor.rgb  * tintRGB;

                // 0) 从全透明开始。**被吃掉的地方必须是真空的**：alpha 归零就是 alpha 归零，
                //    不垫任何"焦痕底"。垫过一层 a=0.62 的暗灰红（早期版本），结果整块烧掉的
                //    区域一直挂着一层半透明黑纱，看起来像"卡上蒙了块脏玻璃"，而不是"卡没了"。
                //    → 下面的卡面由调用方在 AshProgress 刚过 0 时销毁，不靠这一层遮。
                float3 c = float3(0.0, 0.0, 0.0);
                float  a = 0.0;

                // 0a) 熏烤层：火还没烧到、但已经被烤黄烤黑的那一圈（带 a → 能真的压暗卡面）
                float  aScorch = saturate((1.0 - cov) * nearFront * 0.50) * inside * keep;
                float3 scorchC = ashC * (2.4 + 2.0 * vein) + fireC * (0.14 * vein);
                c = scorchC * aScorch + c * (1.0 - aScorch);
                a = aScorch + a * (1.0 - aScorch);

                // 0b) 烤色薄雾：整卡的暖色底，把冷灰卡面和暖橙火拉到同一色温
                float  aHaze  = (1.0 - cov) * ign * blaze * 0.16 * inside * keep;
                float3 hazeC  = lerp(ashC * 3.0, fireC * 0.85, 0.55);
                c = hazeC * aHaze + c * (1.0 - aHaze);
                a = aHaze + a * (1.0 - aHaze);

                // 1) 焦层：把卡面吃掉（被烧掉的地方没有灰 → 乘 keep）
                float  grain  = FBM(np * 8.0 + flow * 1.4 + 40.0);
                float  charOp = lerp(_CharOpacity, 0.96, smoothstep(0.80, 1.0, pBurn));
                float  aChar  = saturate(cov * charOp * (0.72 + 0.56 * grain)) * inside * keep;
                // 中频斑驳：炭化后表面是不均匀的（有的地方烧成粉、有的地方还是硬壳）。
                // 只做明暗起伏，**不做裂纹** —— 裂纹一出现就变成"卡裂开了"。
                float  mottle = FBM(np * 5.6 + flow * 0.9 + 8.0);
                float3 ashShade = ashC * (0.55 + 0.85 * field) * (0.72 + 0.62 * mottle);
                // 烧尽段往中性灰拉：刚烧完的炭是红棕的，冷下来是灰的。
                // 一直红棕会读成"烤肉/皮革"；但也不能一把拉到底 —— 还在烧的地方必须留红。
                // ⚠ 亮度是硬指标：ASH 只有 0.07，乘以 0.55~1.4 之后是 0.04~0.10，
                //    和棋盘底板（0.052）几乎一样 —— 深色底上整张灰卡会"看不见"，
                //    看上去像"卡已经被吃光了、只剩几点余烬"。中性灰必须给到 0.15 起。
                ashShade = lerp(ashShade,
                                float3(0.150, 0.143, 0.137) * (0.62 + 1.10 * field)
                                    * (0.72 + 0.62 * mottle),
                                pAsh * 0.80);
                c = ashShade * aChar + c * (1.0 - aChar);
                a = aChar + a * (1.0 - aChar);

                // 火焰（被烧掉的地方没有火，同上）
                float  fAll  = saturate(max(fire, aSheet));
                float  aFire = saturate(fAll * _FireOpacity) * inside * keep;
                // 三段色阶：暗褐 → 火焰色 → 白热。单色乘 alpha 会读成一块红漆
                float3 fireRamp = lerp(fireC * 0.28, fireC, saturate(fAll * 2.40));
                fireRamp = lerp(fireRamp, hotC, saturate(pow(fAll, 2.40) * hotMask * 0.85));
                c = fireRamp * aFire + c * (1.0 - aFire);
                a = aFire + a * (1.0 - aFire);

                // ---- 加色层（a = 0，只加光不遮挡）----
                c += hotC * (hot * inside * keep);
                // 灰里的余烬红：必须**成斑**。整卡均匀的一层暗红读作"棕色的纸"，
                // 只有一块块还热着的斑才读作"刚刚烧完的炭"。
                float patch = smoothstep(0.30, 0.78, FBM(np * 3.1 + flow * 1.1 + 61.0));
                c += fireC * (0.13 * cov * (0.30 + 0.95 * field) * (0.25 + 1.45 * patch)
                              * inside * keep);
                // 灰表面的细裂：极细的一条，只当质地，不当"裂缝"。烧尽段必须退干净 ——
                // 这些线一多就变成"网状裂纹"，正是第三段要避开的东西。
                float crack = smoothstep(0.94, 0.999, FBM(np * 3.4 + flow * 0.6));
                c += fireC * (crack * cov * 0.24 * inside * keep * (1.0 - smoothstep(0.10, 0.45, pAsh)));
                // 烤纹发光：只在前锋前面那一圈亮 —— "火正在往里啃"的唯一读法
                c += lerp(fireC, hotC, 0.35)
                   * (vein * (1.0 - cov) * nearFront * 0.55 * inside * keep);

                // 烧掉的那条边界：整段唯一的高光，也是"这块灰正在被烧掉"的唯一读法。
                // 颜色压在橙白之间（偏白就成了"熔金"，偏红就看不见）。
                c += lerp(fireC, hotC, 0.45) * ashGlow;

                c += rimC * rim;
                c += rimC * aura;
                // **火星必须乘 keep**：不乘的话，已经被吃掉的那片区域还挂着星星点点，
                // 画面上"空掉的地方有小火在飘"，一眼看出底下还垫着一层东西。
                c += lerp(fireC, hotC, 0.55) * (emb * keep);

                // ---- 包络 ----
                float lv  = saturate(_Level / 3.0);
                // 末段整体收掉：烧尽段尾声 keep 已经接近全 0，这层只负责把残渣清干净，
                // 保证末帧是 float4(0,0,0,0) —— 一点灰印子都不留。
                float ashFade = 1.0 - smoothstep(0.88, 1.0, pAsh);

                // 起手门。**p = 0 必须是纯 0 输出**（"没在播"就等于不该有这个特效），
                // 但下面每一项都收不干净：blaze 的底是 0.34（包裹段还没点燃时也要有底），
                // cov 在卡边一圈本来就 > 0（等深线 W 从 -0.16 起步），于是 fire / vein /
                // emb 全在卡边留了一圈橙 —— 静止时卡上挂着一圈常亮的火边，正是这个。
                // 与其把七八个式子各自除一遍，不如在出口上一道总门：p ≤ 0 直接归零。
                float startGate = smoothstep(0.0, 0.05, p);

                float k   = _Intensity * (0.90 + 0.22 * lv) * edge * ashFade * startGate;
                float aScale = saturate(_Intensity) * edge * ashFade * startGate;

                return float4(c * k * on, saturate(a * aScale * on));
            }
            ENDCG
        }
    }

    Fallback Off
}
