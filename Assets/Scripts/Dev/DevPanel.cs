// Assets/Scripts/Dev/DevPanel.cs
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

#if UNITY_EDITOR || DEVELOPMENT_BUILD

/// <summary>
/// DevKit 的唯一渲染端。自己建 Canvas，不依赖任何场景，所以 Lobby 里和在 GameScene 直接 Play 都有。
/// </summary>
public class DevPanel : MonoBehaviour
{
    const float Width           = 340f;
    const float HeaderH         = 26f;
    const float RowH            = 24f;
    const float GroupH          = 20f;
    const float Pad             = 8f;
    const float MaxPanelHeight  = 1000f;
    const float RefreshInterval = 0.1f;

    static readonly Color PanelColor     = new Color(0.05f, 0.06f, 0.07f, 0.90f);
    static readonly Color ValueRowColor  = new Color(1f, 1f, 1f, 0.03f);
    static readonly Color ActionRowColor = new Color(0.42f, 0.68f, 1f, 0.12f);
    static readonly Color ClearRowColor  = new Color(1f, 1f, 1f, 0f);

    static readonly Color TitleColor = new Color(0.55f, 0.72f, 0.90f);
    static readonly Color LabelColor = new Color(0.90f, 0.92f, 0.94f);
    static readonly Color ValueColor = new Color(0.60f, 0.86f, 0.70f);
    static readonly Color KeyColor   = new Color(0.55f, 0.64f, 0.72f);
    static readonly Color GroupColor = new Color(0.68f, 0.70f, 0.74f);

    const string ProjectFontPath = "Assets/Fonts/MSYH/MSYH.TTC";

    static readonly string[] FontCandidates =
    {
        "Microsoft YaHei", "Microsoft YaHei UI", "SimHei",
        "Noto Sans CJK SC", "PingFang SC", "WenQuanYi Micro Hei"
    };

    static DevPanel _instance;

    RectTransform _panel;
    Font _font;

    readonly List<Row> _rows = new List<Row>();
    int _used;
    bool _dirty = true;
    float _nextRefresh;

    // 重建时用的分桶，保证同 group 的行连续
    readonly List<string> _groupOrder = new List<string>();
    readonly Dictionary<string, List<DevKit.Entry>> _buckets = new Dictionary<string, List<DevKit.Entry>>();

    sealed class Row
    {
        public RectTransform rt;
        public Image bg;
        public Button btn;
        public Text key;
        public Text label;
        public Text value;
        public DevKit.Entry entry;
        public Action act;

        public void ShowGroup(string name)
        {
            entry = null;
            act = null;
            rt.gameObject.SetActive(true);
            bg.color = ClearRowColor;
            key.enabled = false;
            label.text = name;
            label.color = GroupColor;
            label.fontStyle = FontStyle.Normal;
            label.fontSize = 11;
            value.enabled = false;
            btn.enabled = false;
        }

        public void ShowEntry(DevKit.Entry e)
        {
            entry = e;
            bool isValue = e.IsValue;
            act = isValue ? null : e.Act;

            rt.gameObject.SetActive(true);
            bg.color = isValue ? ValueRowColor : ActionRowColor;

            key.enabled = !isValue && e.Key > 0;
            key.text = key.enabled ? e.Key.ToString() : "";

            label.text = e.Label;
            label.color = LabelColor;
            label.fontStyle = FontStyle.Normal;
            label.fontSize = 13;

            value.enabled = isValue;
            value.text = "";

            btn.enabled = !isValue;
        }
    }

    // ── 生命周期 ────────────────────────────────────────────────

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (_instance != null) return;   // DontDestroyOnLoad，每次进 Play 只建一次

        var go = new GameObject("Canvas_Dev", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<DevPanel>();
    }

    void Awake()
    {
        _instance = this;
        Build();
        DevKit.Changed += MarkDirty;
        DevActions.Register(this);
    }

    void OnDestroy()
    {
        DevKit.Changed -= MarkDirty;
        DevActions.Unregister(this);
        if (_instance == this) _instance = null;
    }

    // ── 输入与刷新 ──────────────────────────────────────────────

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F1)) Toggle();
        if (!Visible) return;

        if (_dirty) { _dirty = false; Rebuild(); }

        // unscaled：暂停时也要能看
        if (Time.unscaledTime >= _nextRefresh)
        {
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            Refresh();
        }

        for (int k = 1; k <= 9; k++)
        {
            // KeyCode 是枚举，加减必须强转 int（直接写 Alpha1 + n 编译不过）
            var main = (KeyCode)((int)KeyCode.Alpha1 + (k - 1));
            var num  = (KeyCode)((int)KeyCode.Keypad1 + (k - 1));

            if (Input.GetKeyDown(main) || Input.GetKeyDown(num))
            {
                FireKey(k);
                return;
            }
        }
    }

    bool Visible => _panel != null && _panel.gameObject.activeSelf;

    void Toggle()
    {
        bool on = !_panel.gameObject.activeSelf;
        _panel.gameObject.SetActive(on);   // 只关面板子节点，Canvas 与 Update 都还在，F1 才能开回来
        if (on) _dirty = true;
    }

    void MarkDirty() => _dirty = true;

    void FireKey(int k)
    {
        var list = DevKit.Entries;
        for (int i = 0; i < list.Count; i++)
        {
            var e = list[i];
            if (e.IsValue || e.Key != k) continue;
            if (DevKit.IsDead(e)) continue;

            // 调试工具不该把游戏弄崩
            try { e.Act?.Invoke(); }
            catch (Exception ex) { Debug.LogException(ex); }
            return;
        }
    }

    void Refresh()
    {
        bool hasDead = false;

        for (int i = 0; i < _used; i++)
        {
            var r = _rows[i];
            var e = r.entry;
            if (e == null || !e.IsValue) continue;

            if (DevKit.IsDead(e)) { hasDead = true; continue; }

            string s;
            try { s = e.Get() ?? ""; }
            catch (Exception ex) { s = "<" + ex.GetType().Name + ">"; }

            // 每赋一次 text 都会重建 Text mesh，所以只在真变了才写
            if (r.value.text != s) r.value.text = s;
        }

        if (hasDead) _dirty = true;
    }

    // ── 构建 ────────────────────────────────────────────────────

    void EnsureEventSystem()
    {
        // 场景里已经有一个（两个场景各带一个，Additive 后会重复），不再建第三个
        if (FindObjectOfType<EventSystem>() != null) return;

        var go = new GameObject("EventSystem_Dev", typeof(EventSystem), typeof(StandaloneInputModule));
        UnityEngine.Object.DontDestroyOnLoad(go);
    }

    void Build()
    {
        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;          // 压过 Canvas_Overlay 的 100

        var scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;

        EnsureEventSystem();
        _font = ResolveFont();

        var panelGo = new GameObject("Panel", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        panelGo.transform.SetParent(transform, false);

        _panel = (RectTransform)panelGo.transform;
        _panel.anchorMin = new Vector2(1f, 1f);
        _panel.anchorMax = new Vector2(1f, 1f);
        _panel.pivot = new Vector2(1f, 1f);
        _panel.anchoredPosition = new Vector2(-16f, -16f);
        _panel.sizeDelta = new Vector2(Width, 160f);

        var bg = panelGo.GetComponent<Image>();
        bg.color = PanelColor;
        bg.raycastTarget = true;   // 吃掉面板上的点击，不穿透到游戏

        var title = NewText("Title", _panel, 13, TextAnchor.MiddleLeft, TitleColor);
        title.text = "DevKit   F1 隐藏   1-9 执行";
        var trt = title.rectTransform;
        trt.anchorMin = new Vector2(0f, 1f);
        trt.anchorMax = new Vector2(1f, 1f);
        trt.pivot = new Vector2(0.5f, 1f);
        trt.offsetMin = new Vector2(Pad, -HeaderH);
        trt.offsetMax = new Vector2(-Pad, 0f);
    }

    void Rebuild()
    {
        ReleaseAll();

        _groupOrder.Clear();
        _buckets.Clear();

        var list = DevKit.Entries;
        for (int i = 0; i < list.Count; i++)
        {
            var e = list[i];
            if (DevKit.IsDead(e)) continue;

            if (!_buckets.TryGetValue(e.Group, out var bucket))
            {
                bucket = new List<DevKit.Entry>();
                _buckets[e.Group] = bucket;
                _groupOrder.Add(e.Group);
            }
            bucket.Add(e);
        }

        float y = HeaderH + 4f;

        for (int gi = 0; gi < _groupOrder.Count; gi++)
        {
            var g = Take();
            g.ShowGroup(_groupOrder[gi]);
            PlaceTop(g.rt, y, GroupH, Pad, Pad);
            y += GroupH;

            var bucket = _buckets[_groupOrder[gi]];
            for (int i = 0; i < bucket.Count; i++)
            {
                var r = Take();
                r.ShowEntry(bucket[i]);
                PlaceTop(r.rt, y, RowH, Pad, Pad);
                y += RowH;
            }
        }

        _panel.sizeDelta = new Vector2(Width, Mathf.Min(y + Pad, MaxPanelHeight));
    }

    Row Take()
    {
        if (_used < _rows.Count)
        {
            var r = _rows[_used];
            _used++;
            r.rt.gameObject.SetActive(true);
            return r;
        }

        var nr = CreateRow();
        _rows.Add(nr);
        _used++;
        return nr;
    }

    void ReleaseAll()
    {
        for (int i = 0; i < _rows.Count; i++) _rows[i].rt.gameObject.SetActive(false);
        _used = 0;
    }

    Row CreateRow()
    {
        var go = new GameObject("Row", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(_panel, false);

        var r = new Row();
        r.rt = (RectTransform)go.transform;

        r.bg = go.GetComponent<Image>();
        r.bg.raycastTarget = true;

        r.btn = go.GetComponent<Button>();
        r.btn.transition = Selectable.Transition.None;
        r.btn.targetGraphic = r.bg;
        r.btn.onClick.AddListener(() => r.act?.Invoke());   // 只注册一次，之后换 act 字段

        r.key   = NewText("Key",   r.rt, 12, TextAnchor.MiddleLeft, KeyColor);
        r.label = NewText("Label", r.rt, 13, TextAnchor.MiddleLeft, LabelColor);
        r.value = NewText("Value", r.rt, 13, TextAnchor.MiddleRight, ValueColor);

        AnchorLeft(r.key.rectTransform, 18f, 8f);
        AnchorStretch(r.label.rectTransform, 30f, 88f);
        AnchorRight(r.value.rectTransform, 80f, 8f);

        return r;
    }

    // ── 小工具 ──────────────────────────────────────────────────

    Text NewText(string name, RectTransform parent, int size, TextAnchor align, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        var t = go.GetComponent<Text>();
        t.font = _font;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.supportRichText = false;
        return t;
    }

    // 顶部横条：上边距 top，高度 height
    static void PlaceTop(RectTransform rt, float top, float height, float padL, float padR)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(padL, -top - height);
        rt.offsetMax = new Vector2(-padR, -top);
    }

    static void AnchorLeft(RectTransform rt, float width, float padding)
    {
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(padding, 0f);
        rt.sizeDelta = new Vector2(width, 0f);
    }

    static void AnchorRight(RectTransform rt, float width, float padding)
    {
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 0.5f);
        rt.anchoredPosition = new Vector2(-padding, 0f);
        rt.sizeDelta = new Vector2(width, 0f);
    }

    static void AnchorStretch(RectTransform rt, float left, float right)
    {
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, 0f);
        rt.offsetMax = new Vector2(-right, 0f);
    }

    /// <summary>
    /// 面板是运行期代码创建的，没有 Inspector 可拖引用，字体也不在 Resources 下，
    /// 所以按路径取工程自带的微软雅黑（Assets/Fonts/MSYH/MSYH.TTC，importer fontNames: Microsoft YaHei）。
    /// TMP 那套（MSYH SDF.asset）故意不用：开发包里 AssetDatabase 不可用，
    /// 退到 TMP_Settings.defaultFontAsset 会缺中文字形，而 UGUI Text 还能退系统字体。
    /// </summary>
    static Font ResolveFont()
    {
#if UNITY_EDITOR
        var project = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>(ProjectFontPath);
        if (project != null) return project;
        Debug.LogWarning($"[DevPanel] 找不到工程字体 {ProjectFontPath}，退回系统字体");
#endif
        var installed = Font.GetOSInstalledFontNames();
        for (int i = 0; i < FontCandidates.Length; i++)
        {
            for (int j = 0; j < installed.Length; j++)
            {
                if (installed[j] != FontCandidates[i]) continue;
                var f = Font.CreateDynamicFontFromOSFont(FontCandidates[i], 13);
                if (f != null) return f;
            }
        }

        // 2022.3 已经没有 Arial.ttf，内置字体名是 LegacyRuntime.ttf（中文字形仍然缺，兜底不崩）
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }
}

#endif
