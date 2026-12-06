using System;
using TMPro;
using UnityEngine;
using FFF7R.Localization;

public class MapPage : UIPanel
{
    [SerializeField] WorldDef world;
    [SerializeField] MapView mapView;
    [SerializeField] MapNodeLayer mapNodeLayer;
    [SerializeField] MapCursor mapCursor;
    [SerializeField] StageInfoPanel stageInfoPanel;
    [SerializeField] Vector2 focusOffset = default;
    [SerializeField] TMP_Text mapNameText;

    public event Action<MatchDef> OnMatchRequested;

    void Start()
    {
        LoadMap();

        mapNodeLayer.NodeClicked += OnNodeClick;
        stageInfoPanel.RequestMatch += MatchRequested;
    }

    void Update()
    {
        if (Input.GetMouseButtonDown(1))
        {
            Unfocus();
        }
    }

    void OnEnable()
    {
        if (mapNodeLayer != null) mapNodeLayer.UpdateState();
    }

    void OnDestroy()
    {
        mapNodeLayer.NodeClicked -= OnNodeClick;
        stageInfoPanel.RequestMatch -= MatchRequested;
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
        mapNameText.text = Loc.RegionName(region.displayName);
        mapView.LoadMap(region.bgKey, () => mapNodeLayer.Build(region, mapView.MapSize));
    }

    // pos是某一点在地图未缩放时的坐标（相对于地图中心），与视窗无关
    void OnNodeClick(NodeInfo info) => Focus(info);

    void Focus(NodeInfo info)
    {
        stageInfoPanel.ShowNode(info);
        mapView.SetFocus(info.PosOnMap, focusOffset);
        mapCursor.EnableCursor(info.PosOnMap);
    }

    void Unfocus()
    {
        mapCursor.DisableCursor();
        stageInfoPanel.Hide();
    }

    public void MatchRequested(MatchDef match) => OnMatchRequested?.Invoke(match);

    protected override void OnShown()
    {
        if (mapNodeLayer != null) mapNodeLayer.UpdateState();
    }
}
