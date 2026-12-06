using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using FFF7R.Localization;

public class StageInfoPanel : UIPanel
{
    [Header("任务信息")]
    [SerializeField] TMP_Text stageNameText;
    [SerializeField] Image stageLevelIcon;

    [Header("任务奖励")]
    [SerializeField] CardDetailPanel rewardCardDetail;

    [Header("地图位置")]
    [SerializeField] MapView mapView;
    [SerializeField] Image mapImage;
    [SerializeField] RectTransform mapViewPort;
    [SerializeField] float mapViewRatio = 1;

    [Header("开始按钮")]
    [SerializeField] TriggerButton startButton;

    SpriteBinder _icon;
    MatchDef _match;

    public event Action<MatchDef> RequestMatch;

    protected override void Awake()
    {
        base.Awake();

        var rt = mapImage.rectTransform;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);

        _icon = new SpriteBinder(stageLevelIcon);
        startButton.OnClick += StartMatch;
    }

    void OnDestroy() => startButton.OnClick -= StartMatch;

    public void ShowNode(NodeInfo node)
    {
        FlushStageMapView(node.PosOnMap);
        FlushRewardView(node.RewardCardCode);
        stageNameText.text = Loc.LevelTitle(node.Def.levelId);
        _match = node.Def.match;

        _icon.Set(UIUtils.LevelToIcon(node.Def.match.level, node.State));
        Show();
    }

    protected override void OnHidden() => _match = null;

    // 相对地图中心的坐标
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

    public void FlushRewardView(string cardCode)
    {
        if (App.VerifyCardCode(cardCode))
        {
            rewardCardDetail.gameObject.SetActive(true);
            rewardCardDetail.ShowCardDetail(cardCode);
        }
        else rewardCardDetail.gameObject.SetActive(false);
    }

    void StartMatch(TriggerButton btn) => RequestMatch?.Invoke(_match);
}
