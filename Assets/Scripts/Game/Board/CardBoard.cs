using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using FFF7R;
using UnityEngine.SocialPlatforms.Impl;
using System;
using System.Linq;

public class CardBoard : MonoBehaviour, IGameView
{
    [Header("分数格配置")]
    [SerializeField] private GameObject ScoreGridGroup;
    [SerializeField] private GameObject ScoreGridPrefab;
    [SerializeField] private float ScoreGridOffset = 5f;
    [SerializeField] private float ScoreGridHeight = 0.5f;

    [Header("棋盘格配置")]
    [SerializeField] private GameObject BoardModel;
    [SerializeField] private GameObject BoardGridGroup;
    [SerializeField] private GameObject BoardGridPrefab;
    [SerializeField] private float colliderHeight = 0.1f;

    private IGameQuery _gameQuery;
    private List<List<BoardGrid>> _boardCells;
    private List<ScoreGrid> _playerScores;
    private List<ScoreGrid> _rivalScores;
    private bool _previewing;
    private BoardSnapshot _previewBase;

    public AnimQueue Anim;

    public BoardGrid this[Int2 p]
    {
        get { return _boardCells[p.X][p.Y]; }
    }

    // Start is called before the first frame update
    public void Bind(IGameQuery gameQuery)
    {
        Anim.Clear();
        _gameQuery = gameQuery;

        ResetScoreGrids();
        Resync();
    }

    public void Unbind()
    {
        Anim.Clear();
        _gameQuery = null;
    }

    public void Resync()
    {
        ApplySnapshot(_gameQuery.Board);
    }

    public void ApplySnapshot(BoardSnapshot s)
    {
        if (s == null) return;
        _previewing = false;
        _previewBase = null;
        UpdateBoard(s);
    }

    public void OnEvents(GameEventBatch batch)
    {
        if (_gameQuery == null) return;
        ClearPreview();
        ClearHint();
        BoardSnapshot final = _gameQuery.Board;

        // 预扫描可能的棋子死亡
        var deadSet = new HashSet<Int2>();
        foreach (var e in batch.Events)
            if (e is ChessDeadEvent d) deadSet.Add(d.Pos);

        // 预扫描：Grid 按落子位置分桶。用 Queue，防止同 Pos 出现两次
        var gridByPos = new Dictionary<Int2, Queue<IAnimStep>>();
        foreach (var e in batch.Events)
        {
            if (e is not GridLevelsChangedEvent g) continue;

            IReadOnlyList<CellDelta> cells = g.Cells;
            if (deadSet.Count > 0) // 跳过死棋位置的地形等级变化事件
            {
                var list = new List<CellDelta>(g.Cells.Count);
                foreach (var c in g.Cells) if (!deadSet.Contains(c.Pos)) list.Add(c);
                if (list.Count == 0) continue;          // 全死 → 这条事件没有可播内容，整条不入队
                cells = list;
            }

            if (!gridByPos.TryGetValue(g.Pos, out var q))
                gridByPos[g.Pos] = q = new Queue<IAnimStep>();

            // 棋盘格升级动画步
            Action onBegin = () => {
                foreach (var c in cells) this[c.Pos].SetGridLevel(c.After, c.Owner);
            };
            q.Enqueue(new CellUpgradeStep(this, cells, onBegin));
        }

        // 处理各类事件
        foreach (var e in batch.Events)
        {
            if (e is ChessPlacedEvent p)
            {
                // 棋子放置动画步
                Action onBegin = () => { 
                    this[p.Pos].SetGridCard(p.CardCode, p.Owner, p.BasePower);
                    this[p.Pos].SetPower(p.CurrentPower);
                };

                var placed = new CardPlacedStep(this, p.Pos, p.CardCode, p.Owner, onBegin);
                if (placed != null) Anim.Enqueue(placed);

                if (gridByPos.TryGetValue(p.Pos, out var q))
                    while (q.Count > 0) Anim.Enqueue(q.Dequeue());
            }
            else if (e is GridLevelsChangedEvent g)
            {
                continue;
            }
            else if (e is ChessDeadEvent d)
            {
                Action onFinished = () => {
                    var cv = final != null ? final[d.Pos] : default;
                    this[d.Pos].SetGridLevel(cv.State.ToLevel(), cv.Owner);
                };
                var s = new CardDeathStep(this, d.Pos, d.CardCode, onFinished);
                if (s != null) Anim.Enqueue(s);
            }
            else if (e is ChessBuffedEvent b)
            {
                Action onBegin = () => { this[b.Pos].SetPower(b.AfterPower); };
                var s = new CardUpgradeStep(this, b.Pos, b.Value, onBegin);
                if (s != null) Anim.Enqueue(s);
            }
            else if (e is BuffsExpiredEvent x)
            {
                Action onBegin = () => { foreach (var c in x.Cells) this[c.Pos].SetPower(c.After); };
                var s = new ActionStep(onBegin);
                if (s != null) Anim.Enqueue(s);
            }
            else if (e is TurnEndedEvent t)
            {
                continue;
            }
            else if (e is GameEndedEvent end)
            {
                continue;
            }
            else
                continue;
        }

        foreach (var q in gridByPos.Values)                   // 兜底 flush，完全刷新整个棋盘
            while (q.Count > 0) Anim.Enqueue(q.Dequeue());

        SyncScoreGrids(final);
        Anim.Enqueue(new ActionStep(() => ApplySnapshot(final)));
    }

    public void ShowPreview(BoardSnapshot snapshot)
    {
        if (snapshot == null) return;
        if (!_previewing) _previewBase = _gameQuery.Board;
        _previewing = true;

        BoardSnapshot basis = _previewBase ?? _gameQuery.Board;
        UpdateBoard(basis);
        UpdateBoard(snapshot, DeathKeepSet(basis, snapshot));
    }

    static HashSet<Int2> DeathKeepSet(BoardSnapshot b, BoardSnapshot a)
    {
        var keep = new HashSet<Int2>();
        for (int x = 0; x < b.Height; x++)
            for (int y = 0; y < b.Width; y++)
                if (b[x, y].CardCode != null && a[x, y].CardCode == null) keep.Add(new Int2(x, y));
        return keep;
    }

    public void ShowHint(CellHint[][] hints)
    {
        if (_boardCells == null || hints == null) return;
        for (int x = 0; x < _boardCells.Count; x++)
            for (int y = 0; y < _boardCells[x].Count; y++)
                _boardCells[x][y].SetHint(hints[x][y]);
    }

    public void ClearHint()
    {
        if (_boardCells == null) return;
        for (int x = 0; x < _boardCells.Count; x++)
            for (int y = 0; y < _boardCells[x].Count; y++)
                _boardCells[x][y].ClearHint();
    }

    public void ClearPreview()
    {
        if (!_previewing) return;
        _previewing = false;

        BoardSnapshot back = _previewBase;
        _previewBase = null;
        if (back != null) UpdateBoard(back);
        else if (_gameQuery != null) UpdateBoard(_gameQuery.Board);   // 兜底
    }

    private void UpdateBoard(BoardSnapshot board, HashSet<Int2> keep = null)
    {
        if (board == null) return;
        SyncGrids(board, keep);
        SyncScoreGrids(board);
    }

    // 分数格子 更新与创建
    private void SyncScoreGrids(BoardSnapshot board)
    {
        if (_playerScores == null || _playerScores.Count != board.Height || 
            _rivalScores == null || _rivalScores.Count != board.Height)
        {
            GenerateScoreGrids(board);
        }

        for (int x = 0; x < board.Height; x++)
        {
            _playerScores[x].SetScore(board.PlayerScoreList[x]);
            _rivalScores[x].SetScore(board.RivalScoreList[x]);

            _playerScores[x].Invalid = board.PlayerScoreList[x] <= board.RivalScoreList[x] ? true : false;
            _rivalScores[x].Invalid = board.PlayerScoreList[x] >= board.RivalScoreList[x] ? true : false;
        }
    }

    private void GenerateScoreGrids(BoardSnapshot board)
    {
        Transform parent = ScoreGridGroup.transform;
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform child = parent.GetChild(i);
            child.SetParent(null);
            Destroy(child.gameObject);
        }

        _playerScores = new List<ScoreGrid>();
        _rivalScores = new List<ScoreGrid>();
        for (int i = 0; i < board.Height; i++)
        {
            var goP = Instantiate(ScoreGridPrefab, ScoreGridGroup.transform, false);
            var gridP = goP.GetComponent<ScoreGrid>();
            gridP.SetSeat(PlayerSeat.Player);
            _playerScores.Add(gridP);
            goP.transform.localPosition = _boardCells[i][0].transform.localPosition + new Vector3(ScoreGridOffset, ScoreGridHeight, 0);

            var goR = Instantiate(ScoreGridPrefab, ScoreGridGroup.transform, false);
            var gridR = goR.GetComponent<ScoreGrid>();
            gridR.SetSeat(PlayerSeat.Rival);
            _rivalScores.Add(gridR);
            goR.transform.localPosition = _boardCells[i][^1].transform.localPosition + new Vector3(-ScoreGridOffset, ScoreGridHeight, 0);
        }
    }

    private void SyncGrids(BoardSnapshot board, HashSet<Int2> keep = null)
    {
        if (board == null) return;
        if (_boardCells == null || _boardCells.Count != board.Height || (_boardCells.Count > 0 && _boardCells[0].Count != board.Width))
        {
            GenerateBoardGirds(board);
        }

        for (int x = 0; x < board.Height; x++)
        {
            for (int y = 0; y < board.Width; y++)
            {
                CellView cellView = board[x, y];
                _boardCells[x][y].SyncGrid(cellView, keep != null && keep.Contains(new Int2(x, y)));
            }
        }
    }

    // 棋盘格子 更新与创建
    private void GenerateBoardGirds(BoardSnapshot board)
    {
        Debug.Log($"[Rebuild BoardGirds] {Time.frameCount} {board.Width}x{board.Height} cells={_boardCells?.Count}");
        int rowCount= board.Height; 
        int colCount= board.Width;
        MeshFilter mf = BoardModel.GetComponent<MeshFilter>();

        Transform modelT = BoardModel.transform;
        Transform groupT = BoardGridGroup.transform;

        Bounds meshLocalBounds = mf.sharedMesh.bounds;
        Vector3 worldMin = modelT.TransformPoint(meshLocalBounds.min);
        Vector3 worldMax = modelT.TransformPoint(meshLocalBounds.max);

        Vector3 gMin = groupT.InverseTransformPoint(worldMin);
        Vector3 gMax = groupT.InverseTransformPoint(worldMax);
        Bounds localBoardBounds = new Bounds();
        localBoardBounds.SetMinMax(gMin, gMax);

        float boardW = Mathf.Abs(localBoardBounds.size.x);
        float boardH = Mathf.Abs(localBoardBounds.size.z);

        // 清空子对象
        Transform parent = groupT;
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform child = parent.GetChild(i);
            Destroy(child.gameObject);
        }

        // 核心公式：总可用长度 = boardW，分给 colCount 个格子 + (colCount-1) 个间隙
        float cellW = boardW  / colCount;
        float cellD = boardH  / rowCount;

        float halfBoardW = boardW / 2f;
        float halfBoardH = boardH / 2f;

        // 阵列起始位置：第一个格子的中心
        float startX = -halfBoardW + cellW * 0.5f;
        float startZ = -halfBoardH + cellD * 0.5f;

        _boardCells = new List<List<BoardGrid>>();
        for (int x = 0; x < rowCount; x++)
        {
            List<BoardGrid> rowCells = new List<BoardGrid>();
            for (int y = 0; y < colCount; y++)
            {
                GameObject go = Instantiate(BoardGridPrefab, parent, false);

                var boardGrid = go.GetComponent<BoardGrid>();
                boardGrid.Pos = board[x, y].Pos;
                rowCells.Add(boardGrid);

                SetCustomBoxCollider(go, cellW, cellD, colliderHeight);
                go.name = $"BoardGrid_{x}_{y}";

                float posX = startX + y * cellW;
                float posZ = startZ + x * cellD;
                go.transform.localPosition = new Vector3(-posX, 0, posZ);
            }
            _boardCells.Add(rowCells);
        }

        Debug.Log($"棋盘格子生成完成：{colCount}列 × {rowCount}行 | cellW={cellW:F4}");
    }

    private void SetCustomBoxCollider(GameObject go, float sizeX, float sizeZ, float heightY)
    {
        BoxCollider col = go.GetComponent<BoxCollider>();
        if (col == null)
        {
            col = go.AddComponent<BoxCollider>();
        }
        col.center = new Vector3(0, 0, 0);
        col.size = new Vector3(sizeX, heightY, sizeZ);
        col.isTrigger = true;
    }

    public void DoLineScoreFx(int index)
    {
        if (_playerScores.Count != _rivalScores.Count) return;
        if (index >= _playerScores.Count || index < 0) return;

        // 一行只响一次：两边同时消失也只播一下
        bool vanished = false;
        if (_playerScores[index].Invalid) { _playerScores[index].Vanish(); vanished = true; }
        if (_rivalScores[index].Invalid)  { _rivalScores[index].Vanish();  vanished = true; }
        if (vanished) AudioDirector.I?.ScoreVanish();
    }

    void ResetScoreGrids()
    {
        if (_playerScores != null)
            foreach (var g in _playerScores) if (g != null) g.ResetState();
        if (_rivalScores != null)
            foreach (var g in _rivalScores) if (g != null) g.ResetState();
    }
}
