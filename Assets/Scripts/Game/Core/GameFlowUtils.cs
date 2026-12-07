using System.Collections.Generic;
using FFF7R;
using UnityEngine;

public static class GameFlowUtils
{
    public static void PreLoadCardAssets(IReadOnlyList<string> PlayerPool, IReadOnlyList<string> RivalPool)
    {
        foreach (var code in PlayerPool) GameAssets.Sprites.Request(code, _ => { });
        foreach (var code in RivalPool)  GameAssets.Sprites.Request(code, _ => { });
    }

    public static int MaxCopies(CardType type) => type == CardType.Normal ? 2 : 1;

    public static bool TryGetUsable(string code, bool allowAdvanced, out CardDefView def)
    {
        def = null;
        if (!App.VerifyCardCode(code)) return false;
        def = App.Cards.Get(code);
        if (def == null) return false;
        return allowAdvanced || def.Type == CardType.Normal;
    }

    public static void EnsurePool(List<string> pool, System.Random rng, bool allowAdvanced = false)
    {
        int deck = DeckRules.DECK_SIZE;
        if (pool.Count > deck)
        {
            Debug.LogWarning($"[GameHost] 牌池超量 {pool.Count}/{deck}，截断尾部 {pool.Count - deck} 张");
            pool.RemoveRange(deck, pool.Count - deck);
        }
        if (pool.Count == deck) return;

        Debug.Log($"[GameHost] 补充牌池 {pool.Count}/{deck}");

        // 候选池：普通卡展开 2 份，其余 1 份
        var candidate = new List<string>();
        var caps = new Dictionary<string, int>();
        foreach (var code in App.Cards.AllCodes)
        {
            if (!TryGetUsable(code, allowAdvanced, out var def)) continue; // 如果不允许高级卡，且code是高级卡，跳过
            int copies = MaxCopies(def.Type); // 普通卡最多 2 份，高级卡 1 份
            caps[code] = copies;
            for (int i = 0; i < copies; i++) candidate.Add(code);
        }

        // 洗牌
        for (int i = candidate.Count - 1; i > 0; i--)
        {
            int r = rng.Next(i + 1);
            var tmp = candidate[i];
            candidate[i] = candidate[r];
            candidate[r] = tmp;
        }

        // 池里已有的卡也占配额
        var used = new Dictionary<string, int>();
        foreach (var code in pool)
            used[code] = used.TryGetValue(code, out var n) ? n + 1 : 1;

        foreach (var code in candidate)
        {
            if (pool.Count >= deck) break;
            int cap  = caps[code]; // 最大容量
            int have = used.TryGetValue(code, out var n) ? n : 0; // 已有数量
            if (have >= cap) continue; // 满额跳过
            pool.Add(code);
            used[code] = have + 1;
        }
    }

    public static void AddPreset(List<string> pool, IReadOnlyList<string> presets)
    {
        if (presets == null || presets.Count == 0) return;

        var used = new Dictionary<string, int>();
        foreach (var code in pool)
            used[code] = used.TryGetValue(code, out var n) ? n + 1 : 1;

        foreach (var code in presets)
        {
            if (pool.Count >= DeckRules.DECK_SIZE) break;
            if (!TryGetUsable(code, true, out var def))
            {
                Debug.LogWarning($"[GameHost] 预置卡无效，已跳过：{code}");
                continue;
            }
            int cap  = MaxCopies(def.Type);
            int have = used.TryGetValue(code, out var n) ? n : 0;
            if (have >= cap) continue;
            pool.Add(code);
            used[code] = have + 1;
        }
    }
}