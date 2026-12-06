using System;
using System.IO;
using System.Text;
using TMPro;
using UnityEngine;

namespace FFF7R.Localization
{
    /// <summary>
    /// 平台限制：Android 把 StreamingAssets 打进 apk 的 assets/，WebGL 是虚拟 FS，
    /// 两者都拿不到真实路径，只能 UnityWebRequest 异步读。本组件是同步装载
    /// （靠 DefaultExecutionOrder 抢在所有 UI 之前），所以这两个平台显式报错，
    /// 而不是静默把整屏文案刷成 [key]。
    ///
    /// 语言偏好存 PlayerPrefs（跨存档共享，不写进 PlayerData）。
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public class LocBootstrap : MonoBehaviour
    {
        private const string PrefKey = "fff7.lang";
        private const string PackedSubDir = "Data/Localization";
        private const string HotfixSubDir = "Localization";
        private const string FilePrefix = "Strings.";
        private const string FileExt = ".json";

        [Tooltip("没有任何偏好时用的语言")]
        [SerializeField] private Lang defaultLanguage = Lang.En;

        [Tooltip("可选。换语言时给 TMP 换字体；不配则所有语言共用原字体")]
        [SerializeField] private LocFontSet fontSet;

        [Tooltip("启动时是否走 Application.systemLanguage 自动判断（仅首次运行时生效）")]
        [SerializeField] private bool autoDetectOnFirstRun = true;

        [Tooltip("编辑器里也优先读 persistentDataPath 的热更副本。默认关：" +
                 "本地残留的测试文件会盖住包内表，让人误以为改了 StreamingAssets 没生效")]
        [SerializeField] private bool useHotfixInEditor;

        private static LocBootstrap _instance;

        /// <summary>供 LocalizedText 取字体集，没有实例时返回 null。</summary>
        public static LocFontSet FontSet => _instance != null ? _instance.fontSet : null;

        public static LocBootstrap Instance => _instance;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Debug.LogError("[LocBootstrap] 场景里有多份语言引导，后一个会覆盖前一个（每场景只留一份）");
                return;
            }
            _instance = this;

            Load(ResolveStartupLanguage());
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private Lang ResolveStartupLanguage()
        {
            string saved = PlayerPrefs.GetString(PrefKey, string.Empty);
            if (!string.IsNullOrEmpty(saved)) return Loc.Parse(saved);

            if (autoDetectOnFirstRun && Application.systemLanguage == SystemLanguage.ChineseSimplified)
                return Lang.Zh;

            return defaultLanguage;
        }

        /// <summary>切换并持久化语言。重复调用同一语言也会重发一次 Changed，方便强制刷新。</summary>
        public static void SetLanguage(Lang lang)
        {
            PlayerPrefs.SetString(PrefKey, Loc.Code(lang));
            PlayerPrefs.Save();
            Load(lang);
        }

        private static void Load(Lang lang)
        {
            if (!FileReadSupported)
            {
                Debug.LogError($"[LocBootstrap] 当前平台 {Application.platform} 无法用 File 直读 StreamingAssets：" +
                               "Android 把它打进 apk 里、WebGL 是虚拟 FS。需要改用 UnityWebRequest 异步装载，" +
                               "或者退回 Resources。现在文案会显示成 [key]。");
            }

            bool preferHotfix = PreferHotfix;
            string primaryJson = ReadTable(Loc.Code(lang), preferHotfix);
            string fallbackJson = lang == Loc.DefaultLanguage
                ? null
                : ReadTable(Loc.Code(Loc.DefaultLanguage), preferHotfix);

            if (primaryJson == null && FileReadSupported)
            {
                Debug.LogError($"[LocBootstrap] 读不到 {PackedPath(Loc.Code(lang))}，" +
                               "文案会全部显示成 [key]。先跑 Tools/export_strings.py，" +
                               "再把产物拷进 Assets/StreamingAssets/Data/Localization/。");
            }

            Loc.Load(lang, primaryJson, fallbackJson);

            if (Loc.ParseErrors > 0)
                Debug.LogError($"[LocBootstrap] Strings.{Loc.Code(lang)}.json 解析失败 {Loc.ParseErrors} 处：" +
                               (Loc.LastError ?? "有条目的值不是字符串") +
                               "。这份表按空处理，文案回落到默认语言或显示 [key]。");
        }

        /// <summary>
        /// 读一份表，优先级：热更副本 → 包内。<paramref name="preferHotfix"/> 为 false 时只读包内。
        /// 返回 null 表示不存在或读不出来 —— 调用方按"这份表没有"处理，不抛异常。
        /// </summary>
        private static string ReadTable(string code, bool preferHotfix)
        {
            if (preferHotfix)
            {
                string hot = HotfixPath(code);
                if (File.Exists(hot))
                {
                    try
                    {
                        return File.ReadAllText(hot, Encoding.UTF8);
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"[LocBootstrap] 热更表读取失败，回落包内：{hot} —— {e.Message}");
                    }
                }
            }

            if (!FileReadSupported) return null;

            string packed = PackedPath(code);
            if (!File.Exists(packed)) return null;

            try
            {
                return File.ReadAllText(packed, Encoding.UTF8);
            }
            catch (Exception e)
            {
                Debug.LogError($"[LocBootstrap] 读表失败：{packed} —— {e.Message}");
                return null;
            }
        }

        private static string PackedPath(string code)
            => Path.Combine(Application.streamingAssetsPath, PackedSubDir, FilePrefix + code + FileExt);

        private static string HotfixPath(string code)
            => Path.Combine(Application.persistentDataPath, HotfixSubDir, FilePrefix + code + FileExt);

        /// <summary>
        /// 是否优先读 persistentDataPath 的热更副本。编辑器里默认关，
        /// 避免本地残留的测试文件盖住包内表（那会让人以为改了 StreamingAssets 却没生效）。
        /// </summary>
        private static bool PreferHotfix
        {
            get
            {
                if (!Application.isEditor) return true;
                return _instance != null && _instance.useHotfixInEditor;
            }
        }

        /// <summary>
        /// 能否用 File 直读 StreamingAssets。Android 打进 apk 的 assets/、WebGL 没有文件系统，
        /// 两者都只有虚拟路径；其余平台（含编辑器）都能直读。
        /// </summary>
        private static bool FileReadSupported
        {
            get
            {
                RuntimePlatform p = Application.platform;
                return p != RuntimePlatform.Android && p != RuntimePlatform.WebGLPlayer;
            }
        }

#if UNITY_EDITOR
        /// <summary>编辑器预览：LocalizedText.OnValidate 里调，让没运行游戏时也能看到 key 对应的文案。</summary>
        public static void EditorEnsureLoaded()
        {
            if (Application.isPlaying) return;

            var saved = PlayerPrefs.GetString(PrefKey, Loc.Code(Loc.DefaultLanguage));
            Lang lang = Loc.Parse(saved);

            // 编辑模式下 _instance 还没 Awake，固定不读热更，保证预览看到的就是包内那份
            string primaryJson = ReadTable(Loc.Code(lang), false);
            if (primaryJson == null) return;      // 没导表就不要刷成 [key]，保持原样

            string fallbackJson = lang == Loc.DefaultLanguage
                ? null
                : ReadTable(Loc.Code(Loc.DefaultLanguage), false);

            Loc.Load(lang, primaryJson, fallbackJson);
        }
#endif
    }
}
