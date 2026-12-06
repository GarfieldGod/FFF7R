using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MapNodeLayer : MonoBehaviour
{
    [SerializeField] MapView mapView;
    [SerializeField] RectTransform nodeRoot;      // 上面那个 Nodes
    [SerializeField] MapNodeView nodePrefab;

    public event Action<NodeInfo> NodeClicked;

    readonly List<MapNodeView> _spawned = new();

    public void OnDestroy() => Clear();

    public void Build(RegionDef region, Vector2 mapSize)
    {
        Clear();

        foreach (var def in region.nodes)
        {
            if (def == null) { Debug.LogError("[MapNodeLayer] nodes 中含空元素", this); continue; }
            // 第三参数必须是 false
            var nodeView = Instantiate(nodePrefab, nodeRoot, false);

            var rt = (RectTransform)nodeView.transform;
            var pos = new Vector2(
                (def.normalizedPos.x - 0.5f) * mapSize.x,
                (def.normalizedPos.y - 0.5f) * mapSize.y);

            rt.anchoredPosition = pos;
            nodeView.Rebase();

            MapNodeState state = ResolveState(def, App.Save);
            var nodeInfo = new NodeInfo(def, state, pos);
            nodeView.Bind(nodeInfo);
            nodeView.OnClicked += OnNodeClicked;

            _spawned.Add(nodeView);
        }
    }

    public void UpdateState()
    {
        foreach (var nodeView in _spawned)
        {
            var state = ResolveState(nodeView.Def, App.Save);
            if (nodeView.State != state)
                nodeView.SetState(state);
        }
    }

    public void Clear()
    {
        foreach (var v in _spawned)
        {
            if (v != null) {
                v.OnClicked -= OnNodeClicked;
                Destroy(v.gameObject);
            }
        }
        _spawned.Clear();
    }

    void OnNodeClicked(NodeInfo info) => NodeClicked?.Invoke(info);

    static MapNodeState ResolveState(LevelNodeDef def, PlayerData player)
    {
        if (def == null) return MapNodeState.Locked;
        if (player.IsCleared(def.levelId)) return MapNodeState.Finished;
        if (App.Save.DebugUnlockAll) return MapNodeState.Available;

        bool unlocked = true;
        if (def.unlockRequires != null)
            foreach (var requireId in def.unlockRequires)
            {
                if (!player.IsCleared(requireId))
                {
                    unlocked = false;
                    break;
                }
            }
        return unlocked ? MapNodeState.Available : MapNodeState.Locked;
    }
}
