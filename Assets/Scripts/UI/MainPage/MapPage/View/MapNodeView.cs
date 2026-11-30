using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public enum MapNodeState { Locked, Available, Finished }

[RequireComponent(typeof(CanvasGroup))]
public class MapNodeView : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] Image _iconImage;
    [SerializeField] float _baseAlpha = 1f;
    [SerializeField] float _fadeInTime = 0.5f;

    CanvasGroup _canvasGroup;
    int _token = 0;

    bool _ready;
    NodeInfo _context;

    public MapNodeState State => _context.State;
    public LevelNodeDef Def => _context.Def;
    public event Action<NodeInfo> OnClicked; 

    void Awake()
    {
        _canvasGroup = GetComponent<CanvasGroup>();
        _canvasGroup.SetAlpha(0);
        _canvasGroup.SetActive(false);
    }

    public void Bind(NodeInfo context)
    {
        _context = context;
        Flush();
    }

    public void SetState(MapNodeState state)
    {
        if (_context.Def == null || _context.State == state) return;
        _context = new NodeInfo(_context.Def, state, _context.PosOnMap);
        Bind(_context);
    }

    void Flush()
    {
        if (_context.Def == null) return;

        int level = _context.Def.level;
        MapNodeState state = _context.State;
        string iconName = UIUtils.LevelToIcon(level, state);
        if (iconName == null) {
            Debug.LogError($"[MapNodeView] 图标加载失败: {level}, {state}", this);
            return;
        };

        int token = ++_token;
        GameAssets.Sprites.Request(iconName, (s) =>
        {
            if (token != _token) return;        // 已被更新的 Bind 取代
            if (this == null || _iconImage == null) return;

            if (s == null)
            {
                Debug.LogError($"[MapNodeView] 图标加载失败: {iconName}", this);
                return;
            }

            _iconImage.sprite = s;
            _ready = true;
            FlushVisible();
        });
    }

    void FlushVisible()
    {
        bool valid = _ready && _context.State != MapNodeState.Locked;
        _canvasGroup.SetAlpha(valid ? _baseAlpha : 0, valid ? _fadeInTime : 0);
        _canvasGroup.SetActive(valid);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!_ready || _context.Def == null) return;
        if (_context.State == MapNodeState.Locked) return;

        if (eventData.button != PointerEventData.InputButton.Left) return;
        OnClicked?.Invoke(_context);
    }
}