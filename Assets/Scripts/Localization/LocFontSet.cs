using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace FFF7R.Localization
{
    /// <summary>
    /// 语言 → 字体映射
    /// </summary>
    [CreateAssetMenu(menuName = "FFF7/Localization/Font Set", fileName = "LocFontSet")]
    public class LocFontSet : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public Lang lang;
            public TMP_FontAsset font;
        }

        [SerializeField] private List<Entry> entries = new List<Entry>();

        public TMP_FontAsset Get(Lang lang)
        {
            if (entries == null) return null;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] != null && entries[i].lang == lang) return entries[i].font;
            }
            return null;
        }
    }
}
