using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 湿反光材质运行时：整板材质 + 方块蒙版；挂上后交给噪波模块决定是否溶解。
/// 雨天时扫描棋盘固体格，在格上持续一段时间后挂材质（不依赖锁定通知，覆盖沙子等非锁定写入）。
/// </summary>
[AddComponentMenu("Tetris/Rain Wet Material Runtime")]
[DisallowMultipleComponent]
public sealed class RainWetMaterialRuntime : MonoBehaviour
{
    [Header("引用")]
    [ChineseLabel("棋盘")]
    [SerializeField] private TetrisBoard board;

    [ChineseLabel("天气")]
    [SerializeField] private WeatherRuntime weather;

    [ChineseLabel("整板材质")]
    [SerializeField] private RainWetBoardMaterial boardMaterial;

    [ChineseLabel("噪波显现")]
    [SerializeField] private RainWetNoiseAppearRuntime noiseAppear;

    private struct Pending
    {
        public SpriteRenderer Cell;
        public float DueTime;
        public bool IsStrong;
    }

    private readonly List<Pending> _pending = new List<Pending>(64);
    private readonly List<RainWetCellMaterial> _appearBatch = new List<RainWetCellMaterial>(16);
    private readonly List<bool> _appearBatchStrong = new List<bool>(16);
    private readonly HashSet<int> _wetCellIds = new HashSet<int>();
    /// <summary>仅记录强反光湿格；未在此集合中的湿格均为弱反光。</summary>
    private readonly HashSet<int> _strongWetCellIds = new HashSet<int>();
    private readonly HashSet<int> _pendingIds = new HashSet<int>();
    private readonly Dictionary<int, float> _cellSeenAt = new Dictionary<int, float>(128);
    private readonly HashSet<int> _liveScanIds = new HashSet<int>(128);
    private readonly List<int> _pruneBuffer = new List<int>(64);
    private readonly List<Pending> _readyQueue = new List<Pending>(32);
    private bool _wasRaining;
    private bool _wetVisualActive;
    private int _settledCount;

    public RainWetBoardMaterial BoardMaterial => boardMaterial;
    public bool IsStrongWetCell(int cellInstanceId) => _strongWetCellIds.Contains(cellInstanceId);

    public static RainWetMaterialRuntime EnsureOnBoard(TetrisBoard board)
    {
        if (board == null)
            return null;

        var existing = board.GetComponent<RainWetMaterialRuntime>();
        if (existing != null)
        {
            existing.board = board;
            existing.EnsureBoardMaterial();
            existing.EnsureNoiseRuntime();
            return existing;
        }

        var runtime = board.gameObject.AddComponent<RainWetMaterialRuntime>();
        runtime.board = board;
        runtime.EnsureBoardMaterial();
        runtime.EnsureNoiseRuntime();
        return runtime;
    }

    /// <summary>已改为棋盘扫描；保留空实现以免旧调用报错。</summary>
    public void NotifyPieceLocked(PieceShape shape, int originX, int originY)
    {
    }

    /// <summary>噪波播完：蒙版并入已湿层。</summary>
    public void SettleAppearBatch(IReadOnlyList<RainWetCellMaterial> batch)
    {
        float cellSize = board != null && board.Border != null ? board.Border.CellSize : 1f;

        if (boardMaterial == null)
            EnsureBoardMaterial();
        if (boardMaterial != null)
        {
            boardMaterial.EnsureBoardSeed();
            boardMaterial.SetSettledVisible(true);
        }

        if (batch != null)
        {
            for (int i = 0; i < batch.Count; i++)
            {
                RainWetCellMaterial cellMat = batch[i];
                if (cellMat == null)
                    continue;
                SpriteRenderer host = cellMat.GetComponent<SpriteRenderer>();
                if (host == null)
                    continue;
                cellMat.ShowSettled(host, cellSize, cellMat.IsStrongReflect);
                if (cellMat.IsStrongReflect)
                    _strongWetCellIds.Add(host.GetInstanceID());
                _settledCount++;
            }
        }
    }

    private void Awake()
    {
        EnsureRefs();
        EnsureBoardMaterial();
        EnsureNoiseRuntime();
    }

    private void Update()
    {
        EnsureRefs();
        if (weather == null || !weather.WetReflectEnabled)
        {
            if (_wetVisualActive)
                StopWetVisualsImmediate();
            return;
        }

        float rainLevel = Mathf.Clamp01(weather.RainLevel);
        bool raining = IsRainingNow();
        bool keepWetVisual = raining || (_wetVisualActive && rainLevel > 0.001f);

        EnsureBoardMaterial();
        if (boardMaterial != null && keepWetVisual)
            boardMaterial.SetWeatherIntensityScale(rainLevel);

        if (raining != _wasRaining)
        {
            _wasRaining = raining;
            // 雨停：不再立刻 HideAll，随 rainLevel 渐弱；仅停止新挂湿与显现
            if (!raining)
            {
                EnsureNoiseRuntime();
                noiseAppear?.NotifyRainStopped();
            }
        }

        if (raining)
        {
            _wetVisualActive = true;
            ScanBoardForWetCandidates();
            CollectDue();
            FlushReady();
        }

        // 雨强完全落尽后再清湿反光
        if (_wetVisualActive && rainLevel <= 0.001f && !raining)
            StopWetVisualsImmediate();
    }

    private void StopWetVisualsImmediate()
    {
        _wetVisualActive = false;
        _wasRaining = false;
        ClearWetTracking();
        if (boardMaterial != null)
            boardMaterial.HideAll();
        EnsureNoiseRuntime();
        noiseAppear?.NotifyRainStopped();
    }

    /// <summary>
    /// 扫描棋盘格：实体固体与树叶；首次看见时记时，持续满「棋盘上停留」秒数后进入待挂队列。
    /// </summary>
    private void ScanBoardForWetCandidates()
    {
        if (board == null || board.Border == null)
            return;

        float now = Time.time;
        float delay = weather != null ? weather.WetReflectBoardDelay : 1f;
        int w = board.Width;
        int h = board.Border.Height;
        _liveScanIds.Clear();

        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                // 实体固体 + 树叶（树叶为非实体格，但有贴图，也应挂湿反光）
                if (!board.IsSolidEntity(x, y) && !board.IsLeafCell(x, y))
                    continue;
                if (board.IsSulfurAlreadyDevouredCell(x, y))
                    continue;

                SpriteRenderer cell = board.GetLockedCell(x, y);
                if (cell == null)
                    continue;

                int id = cell.GetInstanceID();
                _liveScanIds.Add(id);

                if (_wetCellIds.Contains(id) || _pendingIds.Contains(id))
                    continue;

                var existingMat = cell.GetComponent<RainWetCellMaterial>();
                if (existingMat != null && existingMat.IsActive)
                {
                    _wetCellIds.Add(id);
                    if (existingMat.IsStrongReflect)
                        _strongWetCellIds.Add(id);
                    continue;
                }

                if (!_cellSeenAt.TryGetValue(id, out float seenAt))
                {
                    _cellSeenAt[id] = now;
                    seenAt = now;
                }

                if (now - seenAt < delay)
                    continue;

                bool strong = weather != null && weather.IsStrongWetReflectCell(board, x, y);
                _pendingIds.Add(id);
                _pending.Add(new Pending { Cell = cell, DueTime = now, IsStrong = strong });
            }
        }

        PruneMissingSeenCells();
    }

    private void PruneMissingSeenCells()
    {
        _pruneBuffer.Clear();
        foreach (var kv in _cellSeenAt)
        {
            if (!_liveScanIds.Contains(kv.Key))
                _pruneBuffer.Add(kv.Key);
        }

        for (int i = 0; i < _pruneBuffer.Count; i++)
        {
            int id = _pruneBuffer[i];
            _cellSeenAt.Remove(id);
            _pendingIds.Remove(id);
        }
    }

    private void ClearWetTracking()
    {
        _pending.Clear();
        _readyQueue.Clear();
        _appearBatch.Clear();
        ClearAllCellMasks();
        _wetCellIds.Clear();
        _strongWetCellIds.Clear();
        _pendingIds.Clear();
        _cellSeenAt.Clear();
        _liveScanIds.Clear();
        _appearBatchStrong.Clear();
        _settledCount = 0;
    }

    private void CollectDue()
    {
        if (_pending.Count == 0)
            return;

        float now = Time.time;
        for (int i = _pending.Count - 1; i >= 0; i--)
        {
            Pending p = _pending[i];
            if (now < p.DueTime)
                continue;
            _pending.RemoveAt(i);
            if (p.Cell == null || !IsRainingNow())
            {
                if (p.Cell != null)
                    _pendingIds.Remove(p.Cell.GetInstanceID());
                continue;
            }

            int id = p.Cell.GetInstanceID();
            if (_wetCellIds.Contains(id))
            {
                _pendingIds.Remove(id);
                continue;
            }

            _readyQueue.Add(p);
        }
    }

    private void FlushReady()
    {
        if (_readyQueue.Count == 0)
            return;

        EnsureBoardMaterial();
        EnsureNoiseRuntime();
        if (boardMaterial == null)
            return;

        float cellSize = board != null && board.Border != null ? board.Border.CellSize : 1f;
        bool useNoise = weather != null && weather.WetAppearNoiseEnabled;

        if (useNoise)
        {
            if (noiseAppear != null && noiseAppear.IsPlaying)
                return;

            boardMaterial.ForceResetAppearLayer();

            _appearBatch.Clear();
            _appearBatchStrong.Clear();
            for (int i = 0; i < _readyQueue.Count; i++)
            {
                Pending ready = _readyQueue[i];
                SpriteRenderer cell = ready.Cell;
                if (cell == null)
                    continue;
                int id = cell.GetInstanceID();
                if (_wetCellIds.Contains(id))
                    continue;

                var cellMat = cell.GetComponent<RainWetCellMaterial>();
                if (cellMat == null)
                    cellMat = cell.gameObject.AddComponent<RainWetCellMaterial>();
                if (cellMat.IsActive)
                    continue;

                _wetCellIds.Add(id);
                _pendingIds.Remove(id);
                if (ready.IsStrong)
                    _strongWetCellIds.Add(id);
                else
                    _strongWetCellIds.Remove(id);
                _appearBatch.Add(cellMat);
                _appearBatchStrong.Add(ready.IsStrong);
            }

            _readyQueue.Clear();
            if (_appearBatch.Count == 0)
                return;

            if (noiseAppear != null)
            {
                if (!noiseAppear.TryStartAppearBatch(boardMaterial, _appearBatch, this))
                {
                    for (int i = 0; i < _appearBatch.Count; i++)
                    {
                        RainWetCellMaterial cellMat = _appearBatch[i];
                        if (cellMat == null)
                            continue;
                        SpriteRenderer host = cellMat.GetComponent<SpriteRenderer>();
                        bool strong = i < _appearBatchStrong.Count && _appearBatchStrong[i];
                        if (host != null)
                        {
                            int id = host.GetInstanceID();
                            _wetCellIds.Remove(id);
                            _strongWetCellIds.Remove(id);
                            _pendingIds.Add(id);
                            _readyQueue.Add(new Pending { Cell = host, DueTime = Time.time, IsStrong = strong });
                        }

                        cellMat.Hide();
                    }
                }
                else if (noiseAppear.IsPlaying)
                {
                    boardMaterial.SetAppearReveal(0f);
                    for (int i = 0; i < _appearBatch.Count; i++)
                    {
                        RainWetCellMaterial cellMat = _appearBatch[i];
                        if (cellMat == null)
                            continue;
                        SpriteRenderer host = cellMat.GetComponent<SpriteRenderer>();
                        bool strong = i < _appearBatchStrong.Count && _appearBatchStrong[i];
                        if (host != null)
                            cellMat.ShowAppearing(host, cellSize, strong);
                    }
                }

                _appearBatch.Clear();
                _appearBatchStrong.Clear();
            }
            else
            {
                for (int i = 0; i < _appearBatch.Count; i++)
                {
                    RainWetCellMaterial cellMat = _appearBatch[i];
                    if (cellMat == null)
                        continue;
                    SpriteRenderer host = cellMat.GetComponent<SpriteRenderer>();
                    bool strong = i < _appearBatchStrong.Count && _appearBatchStrong[i];
                    if (host != null)
                        cellMat.ShowAppearing(host, cellSize, strong);
                }

                SettleAppearBatch(_appearBatch);
                _appearBatch.Clear();
                _appearBatchStrong.Clear();
            }
        }
        else
        {
            bool any = false;
            for (int i = 0; i < _readyQueue.Count; i++)
            {
                Pending ready = _readyQueue[i];
                SpriteRenderer cell = ready.Cell;
                if (cell == null)
                    continue;
                int id = cell.GetInstanceID();
                if (_wetCellIds.Contains(id))
                    continue;

                var cellMat = cell.GetComponent<RainWetCellMaterial>();
                if (cellMat == null)
                    cellMat = cell.gameObject.AddComponent<RainWetCellMaterial>();
                if (cellMat.IsActive)
                    continue;

                _wetCellIds.Add(id);
                _pendingIds.Remove(id);
                if (ready.IsStrong)
                    _strongWetCellIds.Add(id);
                else
                    _strongWetCellIds.Remove(id);
                cellMat.ShowSettled(cell, cellSize, ready.IsStrong);
                _settledCount++;
                any = true;
            }

            _readyQueue.Clear();
            if (any)
            {
                boardMaterial.CancelAppear();
                boardMaterial.SetSettledVisible(_settledCount > 0 && HasWetRainIntensity());
            }
        }
    }

    private bool HasWetRainIntensity()
    {
        return weather != null && weather.RainLevel > 0.001f;
    }

    private void ClearAllCellMasks()
    {
        if (board == null)
            return;
        var cells = board.GetComponentsInChildren<RainWetCellMaterial>(true);
        for (int i = 0; i < cells.Length; i++)
            cells[i]?.Hide();
    }

    private void EnsureBoardMaterial()
    {
        EnsureRefs();
        if (board == null || board.Border == null)
            return;

        if (boardMaterial == null)
        {
            boardMaterial = board.Border.GetComponent<RainWetBoardMaterial>();
            if (boardMaterial == null)
                boardMaterial = board.Border.gameObject.AddComponent<RainWetBoardMaterial>();
        }

        Material mat = weather != null ? weather.WetReflectMaterial : null;
        if (mat == null)
            mat = RainWetReflectAssets.ResolveDefaultTemplate();
        boardMaterial.Bind(board.Border, mat, weather);

        if (_settledCount > 0 && HasWetRainIntensity())
            boardMaterial.SetSettledVisible(true);
    }

    private void EnsureNoiseRuntime()
    {
        if (noiseAppear == null && board != null)
            noiseAppear = RainWetNoiseAppearRuntime.EnsureOnBoard(board);
        else if (noiseAppear == null)
            noiseAppear = GetComponent<RainWetNoiseAppearRuntime>();
    }

    private bool IsRainingNow()
    {
        EnsureRefs();
        return weather != null && weather.IsVisuallyRaining;
    }

    private void EnsureRefs()
    {
        if (board == null)
            board = GetComponent<TetrisBoard>();
        if (board == null)
            board = FindObjectOfType<TetrisBoard>();

        if (weather == null)
            weather = FindObjectOfType<WeatherRuntime>();
        if (weather == null && board != null && board.Border != null)
            weather = WeatherRuntime.EnsureInScene(board.Border);
    }
}
