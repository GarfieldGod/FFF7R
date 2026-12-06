using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FFF7R.Localization
{
    public enum Lang
    {
        Zh = 0,
        En = 1,
        // Ja = 2,
    }

    public static class Loc
    {
        public const Lang DefaultLanguage = Lang.Zh;

        private static readonly Dictionary<string, string> Primary = new Dictionary<string, string>(512);
        private static readonly Dictionary<string, string> Fallback = new Dictionary<string, string>(512);
        private static readonly HashSet<string> Missing = new HashSet<string>();

        public static Lang Current { get; private set; } = DefaultLanguage;
        public static bool IsLoaded { get; private set; }
        public static event Action Changed;
        public static int MissingCount => Missing.Count;

        /// <summary>
        /// 解析出错次数：整份 JSON 解析失败记 1；值不是字符串的条目各记 1。
        /// JSON 不会"静默丢条目"，出错必然是文件整体有问题，所以这里通常只有 0 或 1。
        /// </summary>
        public static int ParseErrors { get; private set; }
        /// <summary>最近一次解析失败的原因（Newtonsoft 会给出行列号）；null 表示没出错。</summary>
        public static string LastError { get; private set; }

        public static string Code(Lang lang) => lang == Lang.En ? "en" : "zh";
        public static Lang Parse(string code)
            => string.Equals(code, "en", StringComparison.OrdinalIgnoreCase) ? Lang.En : Lang.Zh;

        public static void Load(Lang lang, string primaryJson, string fallbackJson)
        {
            Primary.Clear();
            Fallback.Clear();
            Missing.Clear();
            ParseErrors = 0;
            LastError = null;

            ParseInto(fallbackJson, Fallback);
            ParseInto(primaryJson, Primary);

            Current = lang;
            IsLoaded = Primary.Count > 0 || Fallback.Count > 0;
            Changed?.Invoke();
        }

        public static bool Has(string key)
            => !string.IsNullOrEmpty(key) && (Primary.ContainsKey(key) || Fallback.ContainsKey(key));

        /// <summary>取文案。缺条目时返回 "[key]"，肉眼立刻能看出没配。</summary>
        public static string T(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;

            if (Primary.TryGetValue(key, out var v) && !string.IsNullOrEmpty(v)) return v;
            if (Fallback.TryGetValue(key, out var f) && !string.IsNullOrEmpty(f)) return f;

            Missing.Add(key);
            return "[" + key + "]";
        }

        /// <summary>带参数的文案，用 string.Format 的 {0}/{1} 语法。</summary>
        public static string T(string key, params object[] args)
        {
            string raw = T(key);
            if (args == null || args.Length == 0) return raw;
            try
            {
                return string.Format(raw, args);
            }
            catch (FormatException)
            {
                return raw;      // 翻译把 {0} 写坏了，宁可显示原文也不要崩
            }
        }

        /// <summary>带兜底的取值：表里没有就用调用方给的默认值，且不记入缺失统计。</summary>
        public static string Get(string key, string fallback)
        {
            if (!string.IsNullOrEmpty(key))
            {
                if (Primary.TryGetValue(key, out var v) && !string.IsNullOrEmpty(v)) return v;
                if (Fallback.TryGetValue(key, out var f) && !string.IsNullOrEmpty(f)) return f;
            }
            return fallback ?? string.Empty;
        }

        public static string CardName(string cardCode)
            => Get("card." + cardCode + ".name", cardCode);

        public static string CardDesc(string cardCode)
            => Get("card." + cardCode + ".desc", string.Empty);

        public static string LevelTitle(string levelId)
            => Get("level." + levelId + ".title", levelId);

        public static string LevelPlace(string levelId)
            => Get("level." + levelId + ".place", levelId);

        public static string LevelRival(string levelId)
            => Get("level." + levelId + ".rival", levelId);

        public static string RegionName(string regionId)
            => Get("region." + regionId + ".name", regionId);

        private static void ParseInto(string json, Dictionary<string, string> into)
        {
            if (string.IsNullOrEmpty(json)) return;

            try
            {
                JObject obj = JObject.Parse(json);
                foreach (JProperty p in obj.Properties())
                {
                    if (p.Value.Type != JTokenType.String)
                    {
                        ParseErrors++;
                        continue;
                    }
                    into[p.Name] = (string)p.Value;
                }
            }
            catch (JsonException e)
            {
                ParseErrors++;
                if (LastError == null) LastError = e.Message;
            }
        }
    }
}
