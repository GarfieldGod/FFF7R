using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class StageInfoPanel : MonoBehaviour
{
    [Header("地图位置显示")]
    [SerializeField] MapView mapView;
    [SerializeField] Image mapImage;
    [SerializeField] RectTransform mapViewPort;  // 显示区域（挂 RectMask2D）
    [SerializeField] float mapViewRatio = 1;

    [Header("任务奖励")]
    [SerializeField] CardDetailPanel cardDetailPanel;

    void Awake()
    {
        var rt = mapImage.rectTransform;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
    }

    public void ShowNodeInfo(NodeInfo nodeInfo)
    {
        FlushStageMapView(nodeInfo.posOnMap);

        if (App.VerifyCadeCode(nodeInfo.reward))
        {
            cardDetailPanel.gameObject.SetActive(true);
            cardDetailPanel.ShowCardDetail(nodeInfo.reward);
        }
        else cardDetailPanel.gameObject.SetActive(false);
    }

    /// <param name="pos">相对地图中心的坐标 —— 与 MapNodeLayer / MapView.SetFocus 同一套</param>
    public void FlushStageMapView(Vector2 pos)
    {
        if (mapView == null || !mapView.IsReady) return;

        var mapSize = mapView.MapSize;
        mapImage.sprite = mapView.MapSprite;

        float vw = mapViewPort != null ? mapViewPort.rect.width : 0f;
        float scale = vw > 0f ? vw / (mapSize.x * mapViewRatio) : 1f / mapViewRatio;

        var rt = mapImage.rectTransform;
        rt.sizeDelta = mapSize * scale;
        rt.anchoredPosition = -pos * scale;
    }
}