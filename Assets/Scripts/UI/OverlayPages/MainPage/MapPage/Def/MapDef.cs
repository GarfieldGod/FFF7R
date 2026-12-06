using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class MatchDef
{
    [Tooltip("对手名，留空则用 TaskName")]
    public string opponentName;

    [Tooltip("对手立绘 / 头像，Addressables key，可空")]
    public string portraitKey;

    [Header("对手牌组")]
    [Tooltip("候选牌组池，手牌从这里抽")]
    public List<string> rivalPool = new List<string>();

    [Tooltip("非空 = 直接发这几张，跳过抽牌")]
    public List<string> rivalHand = new List<string>();

    [Tooltip("通关奖励卡牌Code, 可空")]
    public string rewardCardCode;

    [Header("规则")]
    public int turnLimit;          // 0 = 不限
    public int seed;               // 0 = 随机
}

[Serializable]
public class LevelNodeDef
{
    [Tooltip("存档 key, 唯一且稳定, 不要用数组下标")]
    public string levelId;

    [Tooltip("节点显示名")]
    public string displayName;

    [Tooltip("任务显示名")]
    public string TaskName;

    [Tooltip("难度等级 1-12")]
    public int level;

    [Tooltip("归一化坐标, 左下角 (0,0), 右上角 (1,1)")]
    public Vector2 normalizedPos;

    [Tooltip("前置节点， 可空")]
    public List<string> unlockRequires;

    [Tooltip("对手配置")]
    public MatchDef match;
}

public struct NodeInfo
{
    public readonly LevelNodeDef Def;
    public readonly MapNodeState State;
    public readonly Vector2 PosOnMap;

    public NodeInfo(LevelNodeDef def, MapNodeState state, Vector2 posOnMap)
    { Def = def; State = state; PosOnMap = posOnMap; }

    public string Name => Def.TaskName;
    public string RewardCardCode => Def.match.rewardCardCode;
}
