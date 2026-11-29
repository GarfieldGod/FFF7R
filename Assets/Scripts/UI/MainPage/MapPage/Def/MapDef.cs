using System;
using UnityEngine;

[Serializable]
public class LevelNodeDef
{
    public string levelId;
    public int level;

    [Tooltip("归一化坐标，左下角 (0,0)，右上角 (1,1)")]
    public Vector2 normalizedPos;
}

public struct NodeInfo
{
    public LevelNodeDef nodeDef;
    public Vector2 mapSize;
    public Vector2 posOnMap;
    public string reward;
    public NodeInfo(LevelNodeDef nodeDef, Vector2 mapSize, Vector2 posOnMap, string reward)
    {
        this.nodeDef = nodeDef;
        this.mapSize = mapSize;
        this.posOnMap = posOnMap;
        this.reward = reward;
    }
}
