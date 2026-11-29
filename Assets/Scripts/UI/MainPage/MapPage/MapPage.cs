using UnityEngine;
using UnityEngine.UI;

public class MapPage : MonoBehaviour
{
    [SerializeField] WorldDef world;
    [SerializeField] MapView mapView;
    [SerializeField] MapNodeLayer mapNodeLayer;
    [SerializeField] MapCursor mapCursor;
    [SerializeField] StageInfoPanel stageInfoPanel;
    [SerializeField] Vector2 focusOffset = default;

    void Start()
    {
        LoadMap();

        mapNodeLayer.NodeClicked += OnNodeClick;
    }

    void OnDestroy()
    {
        mapNodeLayer.NodeClicked -= OnNodeClick;
    }

    void LoadMap()
    {
        if (world == null || mapView == null || mapNodeLayer == null)
        {
            Debug.LogError("[MapPage] 引用未配齐");
            return;
        }

        if (world.regions == null || world.regions.Count == 0) {
            Debug.LogError("[MapPage] 区域未配置");
            return;
        }

        RegionDef region = world.regions[0];
        mapView.LoadMap(region.bgKey, () => mapNodeLayer.Build(region, mapView.MapSize));
    }

    // pos是某一点在地图未缩放时的坐标（相对于地图中心），与视窗无关
    void OnNodeClick(LevelNodeDef def, Vector2 pos)
    {
        Debug.Log($"[MapPage] 点击节点: {def.levelId}");
        mapView.SetFocus(pos, focusOffset);
        mapCursor.EnableCursor(pos);

        NodeInfo info = new NodeInfo(def, mapView.MapSize, pos, "Card001");
        stageInfoPanel.ShowNodeInfo(info);
    }
}
