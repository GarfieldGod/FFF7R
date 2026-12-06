using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using FFF7R.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public enum MapNodeState { Locked, Available, Finished }

public class MapNodeView : UIPanel, IPointerClickHandler
{
    [SerializeField] Image _iconImage;
    [SerializeField] TMP_Text _displayName;

    NodeInfo _context;
    SpriteBinder _icon;

    public MapNodeState State => _context.State;
    public LevelNodeDef Def => _context.Def;
    public event Action<NodeInfo> OnClicked; 

    protected override void Awake()
    {
        base.Awake();

        _icon = new SpriteBinder(_iconImage);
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

        int level = _context.Def.match.level;
        MapNodeState state = _context.State;
        string iconName = App.Save.CurrentLevelId == _context.Def.levelId ? 
            UIUtils.LevelToIcon(11) : UIUtils.LevelToIcon(level, state);
        _displayName.text = Loc.LevelPlace(_context.Def.levelId);
        if (iconName == null) {
            Debug.LogError($"[MapNodeView] 图标加载失败: {level}, {state}", this);
            _icon.Clear(s => FlushVisible());
            return;
        };

        _icon.Set(iconName, s => FlushVisible());
    }

    void FlushVisible()
    {
        bool valid = _icon.IsReady && _context.State != MapNodeState.Locked;
        if (valid) Show(); else Hide();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!_icon.IsReady || _context.Def == null) return;
        if (_context.State == MapNodeState.Locked) return;

        if (eventData.button != PointerEventData.InputButton.Left) return;
        OnClicked?.Invoke(_context);
    }
}