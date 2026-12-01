using UnityEngine;
using UnityEngine.UI;

public class MapPage : MonoBehaviour, IPage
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

    void Update()
    {
        if (Input.GetMouseButtonDown(1))
        {
            Unfocus();
        }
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
    void OnNodeClick(NodeInfo info) => Focus(info);

    void Focus(NodeInfo info)
    {
        stageInfoPanel.Show(info);
        mapView.SetFocus(info.PosOnMap, focusOffset);
        mapCursor.EnableCursor(info.PosOnMap);
    }

    void Unfocus()
    {
        mapCursor.DisableCursor();
        stageInfoPanel.Hide();
    }

    public void OnPageShow() => mapNodeLayer.UpdateState();
    public void OnPageHide() {}
}
