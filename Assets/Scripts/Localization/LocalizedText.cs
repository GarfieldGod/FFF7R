using TMPro;
using UnityEngine;
using FFF7R.Localization;

/// <summary>
/// 把场景里的一个 TMP_Text 绑到文本表的 key 上。
///
/// 两条使用规矩：
///   1. key 为空 = 这个控件没接入本地化，组件什么都不做。迁移可以逐个来，不会一次性炸。
///   2. 换语言时若开了 switchFont，**必须同时配 fontMaterial**，
///      否则 TMP 换 fontAsset 时会退回字体自带的默认材质，描边/发光预设全丢
///      （项目里的 "MSYH Atlas Material Glow" 就是这么丢的）。
/// </summary>
[DisallowMultipleComponent][RequireComponent(typeof(TMP_Text))]
public class LocalizedText : MonoBehaviour
{
    [Tooltip("文本表的 key，例如 ui.deck.confirm。空 = 不接入")]
    [SerializeField] private string key;

    [Tooltip("换语言时是否切换字体。中英共用 MSYH 时保持关闭；要让英文走 Bahnschrift 才打开")]
    [SerializeField] private bool switchFont;

    [Tooltip("切字体时一起换的材质（保留描边/发光预设）。switchFont 打开时必须填")]
    [SerializeField] private Material fontMaterial;

    private TMP_Text _text;
    private bool _subscribed;

    public string Key
    {
        get => key;
        // 编辑器里批量挂组件时不立刻刷新，否则表没加载会把整屏文本变成 [key]
        set { key = value; if (Application.isPlaying) Refresh(); }
    }

    private TMP_Text Text => _text != null ? _text : (_text = GetComponent<TMP_Text>());

    private void Awake()
    {
        Bind();
        Refresh();
    }

    private void OnEnable()
    {
        Bind();
        Refresh();      // Awake 时表可能还没加载完，这里再补一次
    }

    private void OnDestroy()
    {
        if (!_subscribed) return;
        Loc.Changed -= Refresh;     // 静态事件必须退订，否则销毁后仍被调用
        _subscribed = false;
    }

    private void Bind()
    {
        if (_subscribed) return;
        Loc.Changed += Refresh;
        _subscribed = true;
    }

    /// <summary>语言变化时由 Loc 事件驱动；也可以手动调（比如列表项复用时）。</summary>
    public void Refresh()
    {
        if (string.IsNullOrEmpty(key)) return;

        // 表还没装载就什么都不做。LocBootstrap 没进场景时，界面保持原样而不是整屏 [key]。
        if (!Loc.IsLoaded) return;

        TMP_Text t = Text;
        if (t == null) return;

        if (switchFont) ApplyFont(t);

        string value = Loc.T(key);
        if (t.text != value) t.text = value;
    }

    private void ApplyFont(TMP_Text t)
    {
        LocFontSet set = LocBootstrap.FontSet;
        if (set == null) return;

        TMP_FontAsset font = set.Get(Loc.Current);
        if (font == null || t.font == font) return;

        t.font = font;
        if (fontMaterial != null) t.fontSharedMaterial = fontMaterial;
    }

#if UNITY_EDITOR
    /// <summary>编辑器预览：改 key 立刻看到文案，不用运行。找不到表就保持原样。</summary>
    private void OnValidate()
    {
        if (Application.isPlaying) return;
        if (_text == null) _text = GetComponent<TMP_Text>();
        if (_text == null || string.IsNullOrEmpty(key)) return;

        LocBootstrap.EditorEnsureLoaded();

        string value = Loc.T(key);
        if (value.StartsWith("[") && value.EndsWith("]")) return;    // 表里没有，不覆盖手填内容
        if (_text.text != value) _text.text = value;
    }
#endif
}
