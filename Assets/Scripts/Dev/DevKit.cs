// Assets/Scripts/Dev/DevKit.cs
using System;
using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR || DEVELOPMENT_BUILD

/// <summary>
/// 开发期运行期注册表。组件在 OnEnable 里登记一个要看的值或一个要触发的动作，
/// DevPanel 每 0.1 秒拉一次渲染到屏幕上。
///
/// 依赖是单向的：组件认识 DevKit，DevKit 不认识任何组件。
/// 所以整段删掉只会少掉观察入口，不影响任何游戏逻辑。
/// </summary>
public static class DevKit
{
    public sealed class Entry
    {
        public object Owner;        // 注册方，用于 RemoveAll；可以是 null（全局条目）
        public string Group = "值";  // 面板上的分节标题
        public string Label;        // 行首文字
        public Func<string> Get;    // 非空 = 值条目
        public Action Act;          // 非空 = 动作条目
        public int Key;             // 1~9：按该数字键直接执行

        public bool IsValue => Get != null;
    }

    static readonly List<Entry> _entries = new List<Entry>();

    public static IReadOnlyList<Entry> Entries => _entries;

    /// <summary>只在增删条目时触发；值刷新不走这里（值走 0.1s 轮询）。</summary>
    public static event Action Changed;

    public static void AddValue(object owner, string label, Func<string> get, string group = "值")
    {
        if (get == null) return;

        // 幂等：OnEnable 可能被调多次（SetActive 反复），重复注册只替换委托，不新增行
        if (TryFind(owner, label, true, out var exist))
        {
            exist.Get = get;
            exist.Group = group;
            return;
        }

        _entries.Add(new Entry { Owner = owner, Group = group, Label = label, Get = get });
        Changed?.Invoke();
    }

    public static void AddAction(object owner, string label, Action act, int key = 0, string group = "动作")
    {
        if (act == null) return;

        if (TryFind(owner, label, false, out var exist))
        {
            exist.Act = act;
            exist.Key = key;
            exist.Group = group;
            return;
        }

        _entries.Add(new Entry { Owner = owner, Group = group, Label = label, Act = act, Key = key });
        Changed?.Invoke();
    }

    public static void RemoveAll(object owner)
    {
        if (owner == null) return;

        int removed = 0;
        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            if (!ReferenceEquals(_entries[i].Owner, owner)) continue;
            _entries.RemoveAt(i);
            removed++;
        }

        if (removed > 0) Changed?.Invoke();
    }

    /// <summary>
    /// Unity 的 == 把已销毁对象当 null，但引用还留在表里。
    /// 面板渲染前必须过滤，否则每 0.1 秒一条 MissingReferenceException。
    /// </summary>
    public static bool IsDead(Entry e) => e.Owner is UnityEngine.Object uo && uo == null;

    static bool TryFind(object owner, string label, bool value, out Entry found)
    {
        for (int i = 0; i < _entries.Count; i++)
        {
            var e = _entries[i];
            if (!ReferenceEquals(e.Owner, owner)) continue;
            if (e.Label != label) continue;
            if (e.IsValue != value) continue;
            found = e;
            return true;
        }
        found = null;
        return false;
    }

    // 关掉 Domain Reload 时静态字段跨 Play 不重置，上一局的残骸会留在表里。
    // SubsystemRegistration 早于所有 AfterSceneLoad，所以面板建起来时表是干净的。
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        _entries.Clear();
        Changed = null;
    }
}

#else

/// <summary>
/// 正式包里的空实现。接入点照常写 AddValue / AddAction，不需要包 #if。
/// </summary>
public static class DevKit
{
    public static void AddValue(object owner, string label, Func<string> get, string group = "值") { }
    public static void AddAction(object owner, string label, Action act, int key = 0, string group = "动作") { }
    public static void RemoveAll(object owner) { }
}

#endif
