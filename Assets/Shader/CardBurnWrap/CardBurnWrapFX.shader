Shader "FFF7/VFX/CardBurnWrap"
{
    // 卡牌焚毁 · **常驻全包围**版（和 CardBurn 并存，两个独立特效）
    //
    // 和 CardBurn 的唯一区别：**形状不推进**。
    //   CardBurn   = 四边点着 → 环形前锋往里啃 → 成灰，进度在改形状；
    //   CardBurnWrap = 从第一帧起整张卡就被火包住，形状恒定，动的只有内部纹理。
    //
    // 所以这里的数学里**没有"到前锋的距离"**，只有两样恒定形状：
    //   ① 贴卡轮廓的火环（`_RingWidth` 厚，厚度沿边起伏）—— "全包围"的骨架；
    //   ② 铺满整卡的内部火面（`sheet`，噪声留缝）—— "内部有纹理"。
    // 时间只让它们流动 / 呼吸 / 闪烁，不改变覆盖范围。
    //
    // 动的东西一共五路，各管一件事，别互相兼职：
    //   flow   纵向上升 → 火苗朝上舔
    //   drift  横向游走 → 内部纹理横着漂（不加这个，内部只是"原地抖"）
    //   breathe 慢频脉动 → 火面门限呼吸（0.9 rad/s，约 7 秒一轮）
    //   pulse   整体亮度微抖 → 读作"火在喘"，但不改形状
    //   flick   白热核闪 → 高频
    //
    // 混合：预乘 over（Blend One OneMinusSrcAlpha），理由同 CardBurn：
    //   底下是卡面（中明度），加色会把火焰冲成粉白，而且焦层要能**压暗**卡面。
    //
    // a 与 rgb 必须同源：所有层先进 premultiplied 累加器，最后统一乘 _On 和画布边缘。
    //
    // 坐标口径：本地米。quad 网格本身就是目标尺寸（Transform 恒 1,1,1）。
    Properties
    {
        [Header(Appearance)]
        _AshColor       ("焦色",               Color) = (0.070, 0.026, 0.020, 1)
        // 火焰色要亮：over 混合下输出上限就是 src 颜色，深红大面积铺开只会读成红漆
        _FireColor      ("火焰颜色",           Color) = (1.000, 0.360, 0.090, 1)
        _HotColor       ("白热核颜色",         Color) = (1.000, 0.780, 0.420, 1)
        _RimColor       ("卡边灼烧颜色",       Color) = (1.000, 0.380, 0.120, 1)

        [Header(Common)]
        _Tint           ("色调",               Color) = (1, 1, 1, 1)
        _Intensity      ("整体亮度",           Range(0.05, 4)) = 1.00
        _Level          ("等级 0-3",           Range(0, 3)) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("深度测试（3D 用 4）", Float) = 4

        // ---- 以下由 CardBurnWrapFX.cs 通过 MPB 写入，材质上不显示 ----
        [HideInInspector] _On          ("开关 0-1",            Range(0, 1))    = 1
        [HideInInspector] _Progress    ("包络 0-1（只做淡入）",  Range(0, 1))    = 1
        [HideInInspector] _Seed        ("随机种子",             Range(0, 1))    = 0.35
        [HideInInspector] _CharOpacity ("焦层遮盖度",           Range(0, 1))    = 0.36
        [HideInInspector] _FireOpacity ("火焰遮盖度",           Range(0, 1))    = 0.64
        [HideInInspector] _FireScale   ("火焰尺度",             Range(0.3, 3))  = 1.00
        [HideInInspector] _FireSpeed   ("火焰流动幅度",         Float)          = 0.55
        [HideInInspector] _Churn       ("内部错动幅度",         Float)          = 0.30
        [HideInInspector] _Flicker     ("白热核闪烁速度",       Float)          = 6.00
        // 一个完整循环的秒数。**所有**时间项都是它的整数倍频率，
        // 所以 t 与 t+_LoopPeriod 逐像素完全一致 —— 首帧能直接接上末帧无限循环。
        [HideInInspector] _LoopPeriod  ("循环周期（秒）",       Float)          = 8.00
        [HideInInspector] _HotGain     ("白热核亮度",           Float)          = 1.15
        [HideInInspector] _RimWidth    ("卡边灼烧宽度（× 短边）", Float)         = 0.040
        [HideInInspector] _RimGain     ("卡边灼烧亮度",         Float)          = 0.50
        [HideInInspector] _AuraReach   ("卡外光晕距离（米）",    Float)           = 0.014
        [HideInInspector] _AuraGain    ("卡外光晕亮度",         Float)           = 0.35
        [HideInInspector] _Ember       ("火星亮度",             Float)           = 0.55
        [HideInInspector] _RingWidth   ("包围火环厚度（× 短边半宽）", Float)      = 0.26
        [HideInInspector] _SheetOpacity("内部火面浓度",         Range(0, 1))     = 0.92
        [HideInInspector] _HalfW       ("卡牌半宽",             Float)           = 0.16
        [HideInInspector] _HalfD       ("卡牌半深",             Float)           = 0.22
        [HideInInspector] _Corner      ("卡牌圆角",             Float)           = 0.0174
        [HideInInspector] _QuadW       ("Quad 宽",              Float)           = 0.352
        [HideInInspector] _QuadH       ("Quad 高",              Float)           = 0.472
        [HideInInspector] _Unit        ("卡牌短边",             Float)           = 0.32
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
            float _FireScale, _FireSpeed, _Churn, _Flicker, _HotGain, _LoopPeriod;
            float _RimWidth, _RimGain, _AuraReach, _AuraGain, _Ember;
            float _RingWidth, _SheetOpacity;
            float _HalfW, _HalfD, _Corner, _QuadW, _QuadH, _Unit;

            float RoundBox(float2 p, float2 halfSize, float r)
            {
                float2 q = abs(p) - (halfSize - r);
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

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
                f = f * f * (3.0 - 2.0 * f);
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
                    p = float2(p.x * 1.6 - p.y * 1.2, p.x * 1.2 + p.y * 1.6);
                    amp *= 0.5;
                }
                return s / 0.9375;
            }

            // ph = 闭环相位（0..2π），ofs = 闭环位移（t 与 t+T 都回到原点），
            // 两者都按周期闭合，火星跟着一起无缝循环（原版用线性 t*speed 会跳帧）。
            float Embers(float2 q, float ph, float2 ofs, float scale, float salt)
            {
                float2 g = q * scale + ofs;
                float2 id = floor(g);
                float2 f  = frac(g) - 0.5;
                float rnd = Hash21(id + salt);
                float2 off = float2(Hash21(id + salt + 13.1), Hash21(id + salt + 7.7)) - 0.5;
                float r = 0.05 + 0.10 * rnd;
                float m = smoothstep(r, r * 0.30, length(f - off * 0.55));
                m *= 0.55 + 0.45 * sin(ph * 7.0 + rnd * 31.0);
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

                float unit = max(_Unit, 1e-4);
                // 包络只做淡入：本版形状恒定，_Progress 不参与"烧到哪"
                float env  = smoothstep(0.02, 0.20, saturate(_Progress));

                float2 q  = (i.uv - 0.5) * float2(_QuadW, _QuadH);
                float2 hs = float2(_HalfW, _HalfD);
                float2 hq = float2(_QuadW, _QuadH) * 0.5;

                float d      = RoundBox(q, hs, _Corner);
                float inside = saturate(-d / (0.0015 * unit));

                float2 padM  = max(hq - hs, 1e-4);
                float  fadeW = max(0.55 * min(padM.x, padM.y), 0.003);
                float2 e2    = saturate((hq - abs(q)) / fadeW);
                float  edge  = (e2.x * e2.x * (3.0 - 2.0 * e2.x)) *
                               (e2.y * e2.y * (3.0 - 2.0 * e2.y));
                edge *= step(abs(q.x), hq.x - 0.0015) * step(abs(q.y), hq.y - 0.0015);

                // ---- 时间场：**全部按 _LoopPeriod 闭合** ----
                // 用 frac 取相位：t 走到 T 的那一刻 th 精确回到 0（不是 2π），
                // 首末帧因此**逐位相同**。直接写 2π·t/T 的话 t=T 会得到 2π，
                // sin/cos 只剩 1e-16 的末位差，再被噪声的 floor() 在格边界上放大成 1e-4。
                float  T     = max(_LoopPeriod, 0.5);
                float  th    = frac(_Time.y / T) * 6.2831853;
                float2 np    = q * (6.0 * max(_FireScale, 0.05) / unit) * float2(1.0, 0.50) + _Seed * 37.0;

                // 位移场：**相位里带位置**（th + np 的坐标）。
                // 这是"整幅画面在滑"的解药：刚体平移 sin(th) 会让每一处都朝同一边走，
                // 眼睛立刻读成"贴图在平移"；把 np 加进相位之后相邻区域方向相反、
                // 此消彼长，读作火焰在原地翻卷，而整体质心不动。
                // 仍只用 th 的整数倍频率，所以闭合性不受影响。
                // 频率分工：位移走 **1~2×**（8 s 一圈，慢，负责"流动感"）；
                // 明暗涨落走 **5~7×**（约 1~1.6 s 一次，快，负责"火苗在跳"）。
                // 全都用 1~2× 的话整张图像在缓慢蠕动，不像火。
                //
                // 位移幅度**刻意压得很小**：观感上的"整幅画面在滑"就是大幅位移造成的。
                // 火在原地翻卷靠的是下面两样 —— 局部明暗此消彼长（sheet 的 shimmer /
                // breathe 相位沿位置扫）+ warp 场原地扭动，而不是把整块噪声搬来搬去。
                float2 flow  = float2(sin(th + np.y * 1.15) * 0.55,
                                      cos(th + np.x * 0.95))
                             * (0.35 * max(_FireSpeed, 0.05));      // 0.19 单位 ≈ 1 cm，只做微变形
                float2 drift = float2(sin(2.0 * th + np.x * 1.70 + 1.9),
                                      cos(2.0 * th + np.y * 1.40 + 1.9))
                             * (0.30 * max(_Churn, 0.02));
                // warp 自己也在原地扭：twist 只带位置相位、无整体漂移，
                // 所以每条火舌是"被拧了一下"，不是"挪了位置"。
                float2 twist = float2(sin(2.0 * th + np.y * 2.30 + 4.0),
                                      cos(2.0 * th + np.x * 2.10 + 4.0)) * 0.85;

                float  warp  = FBM(np * 1.7 + twist + flow * 0.30);
                float  n     = FBM(np + float2((warp - 0.5) * 2.2, 0.0) + flow + drift * 0.20);

                // ---- ① 包围火环：贴卡轮廓的一条厚火带，厚度自己起伏 ----
                // en：0 = 卡轮廓上，1 = 卡心（按短边半宽归一）
                float  minHalf = max(min(_HalfW, _HalfD), 1e-4);
                float  en      = saturate(max(-d, 0.0) / minHalf);

                // 等厚的一圈读作"描边"，让厚度沿边起伏才是火
                // 环也要在原地动。位移已经压小，光靠 flow 环会僵成一条静止的描边，
                // 所以给厚度和亮度各挂一个**只在原地起伏**的相位（含 np → 沿边跑，不是整体明暗）。
                float  ringPh  = sin(5.0 * th + np.y * 2.80 + np.x * 1.90 + 8.0);
                float  ringJit = FBM(np * 1.30 + flow * 0.55 + drift * 0.45 + ringPh * 0.30);
                float  ringW   = max(_RingWidth * (1.0 + (ringJit - 0.5) * 1.10), 0.016);
                float  ring    = smoothstep(ringW, ringW * 0.28, en);
                // 沿边忽强忽弱（噪声），但始终是连着的 —— 断头的一圈就不叫"包围"了
                float  ringMod = 0.60 + 0.75 * smoothstep(0.20, 0.88,
                                     FBM(np * 1.90 + flow * 0.85 + drift * 0.28 + ringPh * 0.22));
                // 再叠一道高频火舌纹理：等强度的一条厚带读作"橙色塑料包边"，
                // 有明暗断层才读作"一圈火在舔"。别压到 0.4 以下，否则环会断成几截。
                float  streak  = 0.55 + 0.95 * smoothstep(0.28, 0.86,
                                     FBM(np * 4.60 + flow * 1.90 + drift * 0.70 + ringPh * 0.50));
                float  ringPulse = 0.90 + 0.14 * sin(5.0 * th + np.y * 3.20 + np.x * 1.20 + 3.0);
                float  ringLit = saturate(ring * ringMod * streak * ringPulse);

                // ---- ② 内部火面：铺满整卡，**任何位置都不留 0** ----
                // y 频率压到 x 的 0.4（np 已压过 0.5，这里再压 0.8）：
                // 等向的 FBM 读作"龟裂的橙色陶土"，纵向拉长的才是往上舔的火舌。
                float  sn1     = FBM(np * float2(2.20, 1.75) + flow * 1.15 + drift * 0.55 + 5.0);
                float  sn2     = FBM(np * float2(5.40, 4.10) + flow * 2.40 + drift * 1.15 + 17.0);
                // 呼吸相位里带 np.y*2.60：波长缩到约 1.7 个卡高，明暗变成一小块一小块
                // 此消彼长地爬，而不是整张卡一起亮一起暗
                float  breathe = 0.5 + 0.5 * sin(th + np.y * 2.60 + _Seed * 23.0);
                // 0.26 是**底**，不是覆盖门限：底只管"哪里暗哪里亮"，不管"有没有火"。
                // 原来的写法（纯 smoothstep）有 13% 的卡心落到 0，那几块直接露出冷灰白卡 ——
                // 远看就是中间一个大洞。现在最暗的地方也有 0.26，整卡都被火面盖住，
                // 但仍是 0.26→1.00 的起伏（3.8:1），不会糊成一张橙色膜。
                float  sheetN  = 0.55 * sn1 + 0.45 * sn2;
                // 门限自己也在原位上下来回：亮区的**边界**在原处伸缩，
                // 读作火舌前锋在舔，而不是一块图案在平移。这条是"活"的关键。
                float  chew    = 0.11 * sin(5.0 * th + np.y * 4.20 + 2.0)
                               + 0.07 * sin(7.0 * th - np.x * 3.60 + 9.0);
                float  sheetG  = smoothstep(0.22 + 0.14 * breathe + chew, 0.66, sheetN);
                // 局部闪烁：两向空间相位相减 → 亮暗斑在原地互相吞掉又长出来。
                // 这一层才是"火在动"的主力（位移已经不承担动感了）。
                float  shimmer = 0.84 + 0.16 * sin(6.0 * th + np.x * 3.10 - np.y * 2.70 + 6.0);
                float  sheet   = 0.26 + 0.74 * sheetG * shimmer;
                // 卡心只轻收（0.80 底），不收归零 —— 归零就变成"只有一圈火在烧"
                float  sheetLit = saturate(sheet * _SheetOpacity * (0.80 + 0.20 * (1.0 - en)));

                // ---- ③ 火线：在卡面爬的细亮纹 ----
                float  veinWarp = FBM(np * 1.05 + flow * 0.50 + drift * 0.85);
                float  vein     = smoothstep(0.56, 0.96,
                                    FBM(np * 1.90 + veinWarp * 2.90 + flow * 1.05 + 31.0));
                // 火线原地明灭（不位移）：整幅不动的画面里，靠这条让"火在跳"
                vein *= 0.78 + 0.22 * sin(7.0 * th + np.x * 4.20 + np.y * 3.40 + 12.0);

                // ---- 火力 ----
                float  heat  = saturate(ringLit * 1.45 + sheetLit * 1.05 + vein * 0.42);
                // 整体微抖：火在喘。幅度收到 ±6% —— 再大就读成"整块在闪"
                float  pulse = 0.94 + 0.06 * sin(2.0 * th + _Seed * 11.0);
                float  fire  = saturate(pow(heat, 1.08) * pulse * 1.12);

                // 白热核：噪声门保证「白」只在几团。
                // 闪烁频率取周期的整数谐波（6 rad/s @ T=8s → 8 次/循环），否则首末帧对不齐。
                float  fkHarm  = max(1.0, floor(_Flicker * T / 6.2831853 + 0.5));
                float  flick   = 0.78 + 0.22 * sin(th * fkHarm + np.x * 2.30 + np.y * 1.90);
                float  hotMask = smoothstep(0.58, 0.92, FBM(np * 2.3 + flow * 0.9 + drift * 0.4));
                float  hot     = pow(saturate(fire), 3.0) * hotMask * _HotGain * flick;

                // 卡边灼烧（贴轮廓的加色光）+ 卡外光晕
                float  rimW    = max(_RimWidth * unit, 1e-4);
                float  rimWave = smoothstep(0.25, 0.85, FBM(np * 2.2 + flow * 0.4 + drift * 0.2));
                float  rim     = exp(-abs(d) / rimW) * _RimGain * pulse * (0.45 + 0.95 * rimWave);

                float  auraNoise = 0.62 + 0.62 * FBM(q * (4.0 / unit) + flow * 0.35 + drift * 0.15);
                float  outside   = smoothstep(0.0, 0.0015 * unit, d);
                float  aura      = exp(-max(d, 0.0) / max(_AuraReach, 1e-4)) * _AuraGain
                                 * pulse * auraNoise * outside;

                // 火星：位移也带位置相位（整块平移的火星 = 一片星点在滑）
                float2 orbE = float2(sin(th + q.y * 46.0), cos(th + q.x * 38.0)) * 2.2;
                float  emb = Embers(q, th, orbE, 34.0 / unit, _Seed * 91.0)
                           + 0.65 * Embers(q, th, orbE * 0.7, 21.0 / unit, _Seed * 53.0);
                emb *= _Ember * smoothstep(0.10, 0.60, heat) * inside;

                // ---- 合成（预乘 over）----
                float3 tintRGB = _Tint.rgb;
                float3 ashC    = _AshColor.rgb  * tintRGB;
                float3 fireC   = _FireColor.rgb * tintRGB;
                float3 hotC    = _HotColor.rgb  * tintRGB;
                float3 rimC    = _RimColor.rgb  * tintRGB;

                // 烤色薄雾：卡面本身偏冷灰，被暖橙的火包住时两块冷暖打架。
                // 0.40 的暗琥珀把卡面拉到火的色温里，同时**兜住底**：
                // 火面 a 再薄，透上来的也是暗橙而不是刺眼的白卡（0.30 那档仍能看出"灰洞"）。
                float  aHaze  = 0.40 * inside;
                float3 hazeC  = lerp(ashC * 3.2, fireC * 0.62, 0.50);

                // 焦层：恒定轻焦（不是推进）。火旺处焦得更深 —— 读作"这卡正被烧着"，
                // 而不是"卡上盖了层半透明红布"。
                float  grain    = FBM(np * 8.0 + flow * 1.2 + drift * 0.6 + 40.0);
                float  aChar    = saturate(_CharOpacity * (0.58 + 0.42 * heat)
                                           * (0.80 + 0.40 * grain)) * inside;
                float3 ashShade = ashC * (0.60 + 0.90 * heat);
                float3 c = hazeC * aHaze;
                float  a = aHaze;
                c = ashShade * aChar + c * (1.0 - aChar);
                a = aChar + a * (1.0 - aChar);

                // 火焰
                float  aFire = saturate(fire * _FireOpacity) * inside;
                float3 fireRamp = lerp(fireC * 0.30, fireC, saturate(fire * 2.30));
                fireRamp = lerp(fireRamp, hotC, saturate(pow(fire, 2.30) * hotMask * 0.85));
                c = fireRamp * aFire + c * (1.0 - aFire);
                a = aFire + a * (1.0 - aFire);

                // 只加光的层：白热核 / 余温 / 火线 / 卡边 / 外晕 / 火星
                c += hotC * (hot * inside);
                c += fireC * (0.12 * heat * inside);
                c += lerp(fireC, hotC, 0.35) * (vein * 0.55 * inside);
                c += rimC * rim;
                c += rimC * aura;
                c += lerp(fireC, hotC, 0.55) * emb;

                // ---- 包络 ----
                float lv     = saturate(_Level / 3.0);
                float k      = _Intensity * (0.90 + 0.22 * lv) * edge * env;
                float aScale = saturate(_Intensity) * edge * env;

                return float4(c * k * on, saturate(a * aScale * on));
            }
            ENDCG
        }
    }

    Fallback Off
}
