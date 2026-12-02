using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasGroup))]
public class StageInfoPanel : MonoBehaviour
{
    [Header("面板设置")]
    [SerializeField] Vector2 panelFadeOffset = default;
    [SerializeField] float panelFadeTime = 0.5f;

    [Header("任务信息")]
    [SerializeField] TMP_Text stageNameText;
    [SerializeField] Image stageLevelIcon;

    [Header("任务奖励")]
    [SerializeField] CardDetailPanel rewardCardDetail;

    [Header("地图位置")]
    [SerializeField] MapView mapView;
    [SerializeField] Image mapImage;
    [SerializeField] RectTransform mapViewPort;  // 显示区域（挂 RectMask2D）
    [SerializeField] float mapViewRatio = 1;

    [Header("开始按钮")]
    [SerializeField] NavButton startButton;

    private CanvasGroup canvasGroup;
    private RectTransform rectTransform;
    private Vector2 basePos;
    private int _token = 0;
    private MatchDef _match;

    public event Action<MatchDef> RequestMatch;

    void Awake()
    {
        var rt = mapImage.rectTransform;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);

        canvasGroup = GetComponent<CanvasGroup>();
        rectTransform = GetComponent<RectTransform>();

        basePos = rectTransform.anchoredPosition;

        startButton.OnClick += StartMatch;
    }

    void OnDestroy()
    {
        startButton.OnClick -= StartMatch;
    }

    void Start() => Display(false, true);

    public void Show(NodeInfo nodeInfo)
    {
        FlushStageMapView(nodeInfo.PosOnMap);
        FlushRewardView(nodeInfo.RewardCardCode);
        stageNameText.text = nodeInfo.Name;
        _match = nodeInfo.Def.match;

        string iconName = UIUtils.LevelToIcon(nodeInfo.Def.level, nodeInfo.State);
        if (iconName != null)
        {
            int token = _token++;
            GameAssets.Sprites.Request(iconName, (s) =>
            {
                if (token != _token) return;
                if (this == null || stageLevelIcon == null) return;

                if (s == null)
                {
                    Debug.LogError($"[StageInfoPanel] 图标加载失败: {iconName}", this);
                    return;
                }
                stageLevelIcon.sprite = s;
            });
        }
        Display(true);
    }

    public void Hide() { Display(false); _match = null; }

    public void Display(bool show, bool immediate = false)
    {
        var targetAlpha = show ? 1 : 0;
        var targetPos = show ? basePos : basePos + panelFadeOffset;
        var targetTime = immediate ? 0 : panelFadeTime;
        canvasGroup.SetAlpha(targetAlpha, targetTime);
        canvasGroup.blocksRaycasts = show;
        canvasGroup.interactable = show;
        rectTransform.SetAnchorPos(targetPos, targetTime);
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

    public void FlushRewardView(string cardCode)
    {
        if (App.VerifyCardCode(cardCode))
        {
            rewardCardDetail.gameObject.SetActive(true);
            rewardCardDetail.ShowCardDetail(cardCode);
        }
        else rewardCardDetail.gameObject.SetActive(false);
    }

    public void StartMatch(NavButton btn) => RequestMatch?.Invoke(_match);
}