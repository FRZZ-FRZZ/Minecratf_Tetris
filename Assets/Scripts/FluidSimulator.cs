using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 单种流体模拟调度：队列扫描 → <see cref="FluidCellStep"/> 单格步进 → 停流/消行。
/// 规则实现见 FluidColumnRules / FluidHorizontalFlow / FluidFlowNeeds。
/// </summary>
public sealed class FluidSimulator : IFluidSimHost
{
    private readonly TetrisBoard _board;
    private readonly FluidKind _kind;
    private readonly bool _clearLinesWhenSettled;

    private readonly FluidFlowNeeds _needs;
    private readonly FluidColumnRules _columns;
    private readonly FluidHorizontalFlow _horizontal;
    private readonly FluidCellStep _cellStep;
    private readonly FluidPoolFlatten _poolFlatten;

    private readonly Queue<Vector2Int> _queue = new Queue<Vector2Int>(64);
    private readonly HashSet<Vector2Int> _pending = new HashSet<Vector2Int>();
    private readonly HashSet<Vector2Int> _inQueue = new HashSet<Vector2Int>();
    private readonly List<Vector2Int> _scanScratch = new List<Vector2Int>(64);
    private readonly HashSet<Vector2Int> _changedVisuals = new HashSet<Vector2Int>();

    private bool _suppressScan;
    private bool _scanQueued;
    private bool _boardNotifyPending;
    private bool _flowInProgress;
    private byte _flowRatePerStep = FluidConstants.MaxAmount;
    private byte _flowAmountPerStep = FluidConstants.DefaultFlowAmountPerStep;

    public FluidSimulator(TetrisBoard board, FluidKind kind, bool clearLinesWhenSettled)
    {
        _board = board;
        _kind = kind;
        _clearLinesWhenSettled = clearLinesWhenSettled;

        _needs = new FluidFlowNeeds(board, kind);
        _columns = new FluidColumnRules(board, kind, _needs);
        _horizontal = new FluidHorizontalFlow(this, _columns, _needs);
        _needs.Bind(_columns, _horizontal);
        _cellStep = new FluidCellStep(this, _columns, _horizontal, _needs);
        _poolFlatten = new FluidPoolFlatten(this, _needs);
    }

    TetrisBoard IFluidSimHost.Board => _board;

    FluidKind IFluidSimHost.Kind => _kind;

    byte IFluidSimHost.StepMoveCap => StepMoveCap;

    byte IFluidSimHost.FlowAmountPerStep => _flowAmountPerStep;

    void IFluidSimHost.MarkPending(int x, int y) => MarkPending(x, y);

    void IFluidSimHost.MarkVisual(int x, int y) => MarkVisual(x, y);

    public FluidKind Kind => _kind;

    private byte StepMoveCap => (byte)Mathf.Min(_flowRatePerStep, _flowAmountPerStep);

    public bool IsSimulating => _queue.Count > 0 || _pending.Count > 0 || _scanQueued;

    public bool IsFlowInProgress => _flowInProgress;

    public bool CellNeedsFlowSimulation(int x, int y) =>
        _needs.NeedsFlowSimulation(x, y);

    /// <summary>
    /// 消行用更严停稳：本格仍需流动、队列中，或横向仍不平衡（即使此刻被竖落优先挡住）。
    /// </summary>
    public bool CellIsSettledForLineClear(int x, int y)
    {
        if (_board == null || !_board.IsInside(x, y))
            return false;

        if (_board.GetFluidAmount(_kind, x, y) < FluidConstants.FullLineClearMin)
            return false;

        if (_needs.NeedsFlowSimulation(x, y))
            return false;

        // 潜伏横流不平衡：不计入消行，避免未铺平却播消行音效
        if (_needs.NeedsHorizontalFlowCore(x, y))
            return false;

        var cell = new Vector2Int(x, y);
        if (_pending.Contains(cell) || _inQueue.Contains(cell))
            return false;

        return true;
    }

    public void ScanAndStartFalling() => WakeUnsettledCells();

    public void WakeUnsettledCells()
    {
        if (_suppressScan || _board == null)
            return;

        // 流动中也允许并入未稳格，避免漏检导致停住
        EnqueueUnsettledCells();
    }

    public void EnqueueUnsettledCells()
    {
        if (_board == null)
            return;

        if (MarkUnsettledFluidPending())
        {
            MarkFlowActive();
            _boardNotifyPending = true;
        }
    }

    public void EnqueueFluidCell(int x, int y)
    {
        if (_board == null || !_board.IsInside(x, y))
            return;

        if (_board.GetFluidAmount(_kind, x, y) < FluidConstants.MinAmount)
            return;

        MarkFlowActive();
        MarkPending(x, y);
        _boardNotifyPending = true;
    }

    public void ProcessFrame(
        int maxStepsPerTick,
        byte flowRatePerStep,
        byte flowAmountPerStep,
        int queuePassCount = 1,
        bool instantPoolFlatten = false)
    {
        if (_board == null)
            return;

        _flowRatePerStep = flowRatePerStep > 0
            ? flowRatePerStep
            : FluidConstants.MaxAmount;

        _flowAmountPerStep = flowAmountPerStep > 0
            ? flowAmountPerStep
            : FluidConstants.DefaultFlowAmountPerStep;

        _needs.SetStepMoveCap(StepMoveCap);

        // 每 tick 加强扫描：队列非空时也并入新的未稳格，替代假消行外挂唤醒
        if (MarkUnsettledFluidPending())
        {
            MarkFlowActive();
            _boardNotifyPending = true;
        }
        else if (_queue.Count > 0 || _pending.Count > 0)
        {
            MarkFlowActive();
        }

        int stepBudget = Mathf.Max(1, maxStepsPerTick);
        int passes = Mathf.Max(1, queuePassCount);
        for (int pass = 0; pass < passes; pass++)
        {
            if (_queue.Count == 0 && _pending.Count == 0)
                break;

            ProcessSteps(stepBudget);

            if (_scanQueued)
                break;
        }

        if (instantPoolFlatten)
            FlattenSupportedPoolRows();

        TryClearFullLinesIfNeeded();
        TryFinishSimulation();
    }

    public void LateUpdateScan()
    {
        if (!_scanQueued || _suppressScan)
            return;

        _scanQueued = false;
        EnqueueAllFluidCells(clearExisting: true);
    }

    public void InstantSettleAll()
    {
        if (_board == null)
            return;

        _flowRatePerStep = FluidConstants.MaxAmount;
        _flowAmountPerStep = FluidConstants.MaxAmount;
        _needs.SetStepMoveCap(FluidConstants.MaxAmount);

        _scanQueued = false;
        _boardNotifyPending = false;
        _flowInProgress = false;
        _queue.Clear();
        _pending.Clear();
        _inQueue.Clear();
        _changedVisuals.Clear();

        bool changedAny = false;
        for (int guard = 0; guard < 4096; guard++)
        {
            EnqueueAllFluidCells(clearExisting: true);
            bool changedPass = false;
            while (_queue.Count > 0)
            {
                Vector2Int cell = _queue.Dequeue();
                _inQueue.Remove(cell);
                if (_cellStep.Simulate(cell.x, cell.y))
                    changedPass = true;
            }

            FlushPending();
            if (SettleFlatSurface())
                changedPass = true;

            if (changedPass)
            {
                changedAny = true;
                FlushChangedVisuals();
                _board.QueueLavaWaterReactionScan();
                if (_clearLinesWhenSettled && ClearFullLinesIfAny())
                    continue;
            }

            if (!changedPass)
                break;
        }

        TryFinishSimulation(force: true);
        _board.RefreshAllFluidVisuals(_kind);

        if (!changedAny)
            return;

        NotifyBoardAfterFluidEdit();
    }

    private void ProcessSteps(int maxSteps)
    {
        if (maxSteps <= 0 || _board == null)
            return;

        bool changed = false;
        int steps = 0;
        while (steps < maxSteps)
        {
            if (_queue.Count == 0)
            {
                FlushPending();
                if (_queue.Count == 0)
                    break;
            }

            Vector2Int cell = _queue.Dequeue();
            _inQueue.Remove(cell);
            if (_cellStep.Simulate(cell.x, cell.y))
                changed = true;

            FlushPending();
            steps++;
        }

        if (!changed)
            return;

        MarkFlowActive();
        _boardNotifyPending = true;
        FlushChangedVisuals();
        _board.QueueLavaWaterReactionScan();
    }

    private bool SettleFlatSurface()
    {
        if (_board == null || _board.Border == null)
            return false;

        bool any = false;
        for (int guard = 0; guard < 32; guard++)
        {
            bool vertical = RunVerticalPassUntilStable();
            bool flat = _poolFlatten.RedistributeAllPools();
            if (!vertical && !flat)
                break;

            any = true;
        }

        if (any)
            FlushChangedVisuals();

        return any;
    }

    private bool RunVerticalPassUntilStable()
    {
        bool anyChanged = false;
        for (int guard = 0; guard < 64; guard++)
        {
            EnqueueAllFluidCells(clearExisting: true);
            bool changed = false;
            while (_queue.Count > 0)
            {
                Vector2Int cell = _queue.Dequeue();
                _inQueue.Remove(cell);
                if (_cellStep.SimulateVerticalOnly(cell.x, cell.y))
                    changed = true;
            }

            FlushPending();
            if (!changed)
                break;

            anyChanged = true;
        }

        return anyChanged;
    }

    private bool FlattenSupportedPoolRows()
    {
        if (_poolFlatten.FlattenSupportedRows(FlushPending))
        {
            FlushChangedVisuals();
            return true;
        }

        return false;
    }

    private bool MarkUnsettledFluidPending(bool skipPurge = false)
    {
        if (_board == null || _board.Border == null)
            return false;

        bool any = false;
        if (!skipPurge)
            any = PurgeSubMinimumFluidCells();

        int w = _board.Width;
        int h = _board.Height;

        for (int y = h - 1; y >= 0; y--)
        {
            for (int x = 0; x < w; x++)
            {
                if (_board.GetFluidAmount(_kind, x, y) < FluidConstants.MinAmount)
                    continue;

                if (!_needs.NeedsFlowSimulation(x, y))
                    continue;

                MarkPending(x, y);
                any = true;
            }
        }

        if (any)
            FlushPending();

        return any;
    }

    private bool PurgeSubMinimumFluidCells()
    {
        if (_board == null || _board.Border == null)
            return false;

        bool any = false;
        int w = _board.Width;
        int h = _board.Height;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                byte amount = _board.GetFluidAmount(_kind, x, y);
                if (amount == 0 || amount >= FluidConstants.MinAmount)
                    continue;

                if (_horizontal.TryMergeSubMinimumIntoNeighbor(x, y, amount))
                {
                    any = true;
                    continue;
                }

                _board.ClearFluidSilent(_kind, x, y);
                MarkVisual(x, y);
                any = true;
            }
        }

        return any;
    }

    /// <summary>该种类是否仍有格需要流动模拟（供 FluidRuntime 汇总）。</summary>
    public bool HasUnsettledCells() => HasUnsettledFluidCells();

    private bool HasUnsettledFluidCells()
    {
        if (_board == null || _board.Border == null)
            return false;

        int w = _board.Width;
        int h = _board.Height;
        for (int y = h - 1; y >= 0; y--)
        {
            for (int x = 0; x < w; x++)
            {
                if (_board.GetFluidAmount(_kind, x, y) < FluidConstants.MinAmount)
                    continue;

                if (_needs.NeedsFlowSimulation(x, y))
                    return true;
            }
        }

        return false;
    }

    private void TryFinishSimulation(bool force = false)
    {
        if (_board == null)
            return;

        if (!force && (_queue.Count > 0 || _pending.Count > 0 || _scanQueued))
            return;

        if (!force && HasUnsettledFluidCells())
        {
            MarkUnsettledFluidPending(skipPurge: true);
            MarkFlowActive();
            _boardNotifyPending = true;
            return;
        }

        if (!_boardNotifyPending && !force)
        {
            _flowInProgress = false;
            return;
        }

        _boardNotifyPending = false;
        _flowInProgress = false;

        if (_clearLinesWhenSettled &&
            !BoardHasUnsettledFluid() &&
            ClearFullLinesIfAny())
        {
            NotifyBoardAfterFluidEdit();
            EnqueueUnsettledCells();
            return;
        }

        NotifyBoardAfterFluidEdit();
    }

    private void TryClearFullLinesIfNeeded()
    {
        if (!_clearLinesWhenSettled || _board == null)
            return;

        if (BoardHasUnsettledFluid())
            return;

        if (!ClearFullLinesIfAny())
            return;

        MarkFlowActive();
        _boardNotifyPending = true;
        EnqueueUnsettledCells();
    }

    private bool BoardHasUnsettledFluid()
    {
        FluidRuntime runtime = FluidRuntime.Find(_board);
        return runtime != null && runtime.HasAnyUnsettledFluid();
    }

    private void MarkFlowActive() => _flowInProgress = true;

    private void FlushPending()
    {
        if (_pending.Count == 0)
            return;

        _scanScratch.Clear();
        foreach (Vector2Int cell in _pending)
            _scanScratch.Add(cell);
        _pending.Clear();

        _scanScratch.Sort((a, b) =>
        {
            int cy = b.y.CompareTo(a.y);
            return cy != 0 ? cy : a.x.CompareTo(b.x);
        });

        for (int i = 0; i < _scanScratch.Count; i++)
        {
            Vector2Int cell = _scanScratch[i];
            if (!_inQueue.Add(cell))
                continue;

            _queue.Enqueue(cell);
        }
    }

    private void EnqueueAllFluidCells(bool clearExisting)
    {
        if (_board == null || _board.Border == null)
            return;

        if (clearExisting)
        {
            _queue.Clear();
            _inQueue.Clear();
        }

        _scanScratch.Clear();
        int w = _board.Width;
        int h = _board.Height;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (_board.GetFluidAmount(_kind, x, y) < FluidConstants.MinAmount)
                    continue;
                _scanScratch.Add(new Vector2Int(x, y));
            }
        }

        _scanScratch.Sort((a, b) =>
        {
            int cy = a.y.CompareTo(b.y);
            return cy != 0 ? cy : a.x.CompareTo(b.x);
        });

        for (int i = 0; i < _scanScratch.Count; i++)
        {
            Vector2Int cell = _scanScratch[i];
            if (!_inQueue.Add(cell))
                continue;

            _queue.Enqueue(cell);
        }
    }

    private void MarkPending(int x, int y) => _pending.Add(new Vector2Int(x, y));

    private void MarkVisual(int x, int y) => _changedVisuals.Add(new Vector2Int(x, y));

    private void FlushChangedVisuals()
    {
        if (_board == null || _changedVisuals.Count == 0)
            return;

        foreach (Vector2Int cell in _changedVisuals)
            _board.RefreshFluidCellVisual(_kind, cell.x, cell.y);

        _changedVisuals.Clear();
    }

    private bool ClearFullLinesIfAny()
    {
        if (_board == null)
            return false;

        _suppressScan = true;
        int cleared = 0;
        GameController game = Object.FindObjectOfType<GameController>();
        if (game != null)
            cleared = game.ClearFullLinesWithRewards();
        else
        {
            cleared = _board.ClearFullLines(out bool clearedUniqueRow);
            if (clearedUniqueRow)
                AchievementSystem.Instance?.NotifyUniqueLineCleared();
        }

        _suppressScan = false;
        return cleared > 0;
    }

    private void NotifyBoardAfterFluidEdit()
    {
        if (_board == null)
            return;

        _suppressScan = true;
        _board.FinishBatchBoardEdit();
        _suppressScan = false;
    }
}
