using System;
using System.Collections.Generic;
using UnityEngine;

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

    [Tooltip("通关奖励卡牌Code, 可空")]
    public string rewardCardCode;

    [Tooltip("前置节点， 可空")]
    public List<string> unlockRequires;
}

public struct NodeInfo
{
    public readonly LevelNodeDef Def;
    public readonly MapNodeState State;
    public readonly Vector2 PosOnMap;

    public NodeInfo(LevelNodeDef def, MapNodeState state, Vector2 posOnMap)
    { Def = def; State = state; PosOnMap = posOnMap; }

    public string Name => Def.TaskName;
    public string RewardCardCode => Def.rewardCardCode;
}
