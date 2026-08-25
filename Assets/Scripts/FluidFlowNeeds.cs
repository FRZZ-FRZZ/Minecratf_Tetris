using UnityEngine;

/// <summary>检测格是否仍需竖落/横流（扫描入队用）。</summary>
internal sealed class FluidFlowNeeds
{
    private readonly TetrisBoard _board;
    private readonly FluidKind _kind;
    private FluidColumnRules _columns;
    private FluidHorizontalFlow _horizontal;

    public FluidFlowNeeds(TetrisBoard board, FluidKind kind)
    {
        _board = board;
        _kind = kind;
    }

    public void Bind(FluidColumnRules columns, FluidHorizontalFlow horizontal)
    {
        _columns = columns;
        _horizontal = horizontal;
    }

    public bool NeedsVerticalFlow(int x, int y) =>
        _board.GetFluidFallCapacity(_kind, x, y) > 0 ||
        _board.IsSuspendedPoolFluid(_kind, x, y);

    public bool NeedsFlowSimulation(int x, int y) =>
        NeedsVerticalFlow(x, y) || NeedsHorizontalFlow(x, y);

    public bool NeedsHorizontalFlow(int x, int y)
    {
        if (_board.GetFluidAmount(_kind, x, y) < FluidConstants.MinAmount)
            return false;

        if (_columns == null || !_columns.CanSpreadHorizontalNow(x, y))
            return false;

        return NeedsHorizontalFlowCore(x, y);
    }

    public bool NeedsHorizontalFlowCore(int x, int y)
    {
        if (_board.GetFluidAmount(_kind, x, y) < FluidConstants.MinAmount)
            return false;

        if (HasEmptySameRowNeighbor(x, y))
            return true;

        if (HasSpreadableHorizontalImbalance(x, y))
            return true;

        if (_horizontal != null && _horizontal.WouldSpread(x, y))
            return true;

        return PoolCellNeedsHorizontalFlatten(x, y);
    }

    public bool HasIncomingFallVisual(int x, int y)
    {
        FluidRuntime runtime = FluidRuntime.Find(_board);
        return runtime != null && runtime.GetHiddenFallAmount(_kind, x, y) > 0;
    }

    public bool HasSpreadableHorizontalImbalance(int x, int y) =>
        GetMaxHorizontalEqualizeDiff(x, y) >= FluidConstants.MinAmount ||
        HasHorizontalPoolImbalance(x, y);

    private static int GetSurfaceAmount(TetrisBoard board, FluidKind kind, int x, int y) =>
        board.IsInside(x, y) ? board.GetFluidAmount(kind, x, y) : 0;

    private int GetMaxHorizontalEqualizeDiff(int x, int y)
    {
        int amount = GetSurfaceAmount(_board, _kind, x, y);
        if (amount < FluidConstants.MinAmount)
            return 0;

        int maxDiff = 0;
        for (int dir = -1; dir <= 1; dir += 2)
        {
            int nx = x + dir;
            if (!_board.IsInside(nx, y))
                continue;

            if (!_board.CanReceiveFluid(_kind, nx, y) &&
                _board.GetFluidAmount(_kind, nx, y) < FluidConstants.MinAmount)
                continue;

            if (!_board.CanStackFluidAtForHorizontalSpread(_kind, nx, y))
                continue;

            int neighbor = GetSurfaceAmount(_board, _kind, nx, y);
            if (amount > neighbor)
                maxDiff = Mathf.Max(maxDiff, amount - neighbor);
        }

        return maxDiff;
    }

    private bool HasHorizontalPoolImbalance(int x, int y)
    {
        int amount = GetSurfaceAmount(_board, _kind, x, y);
        if (amount < FluidConstants.MinAmount)
            return false;

        for (int dir = -1; dir <= 1; dir += 2)
        {
            int nx = x + dir;
            if (!_board.IsInside(nx, y))
                continue;

            if (!_board.CanReceiveFluid(_kind, nx, y) &&
                _board.GetFluidAmount(_kind, nx, y) < FluidConstants.MinAmount)
                continue;

            if (!_board.CanStackFluidAtForHorizontalSpread(_kind, nx, y))
                continue;

            int neighbor = GetSurfaceAmount(_board, _kind, nx, y);
            if (amount <= neighbor)
                continue;

            int preferred = FluidMoveMath.ComputeEqualizePreferredMove(amount, neighbor);
            if (FluidMoveMath.ResolveHorizontalEqualizeMove(
                    amount,
                    neighbor,
                    preferred,
                    _stepMoveCap) > 0)
                return true;
        }

        return false;
    }

    private byte _stepMoveCap = FluidConstants.MaxAmount;

    public void SetStepMoveCap(byte cap) => _stepMoveCap = cap;

    private bool HasEmptySameRowNeighbor(int x, int y)
    {
        for (int dir = -1; dir <= 1; dir += 2)
        {
            int nx = x + dir;
            if (!_board.IsInside(nx, y))
                continue;

            if (_board.GetFluidAmount(_kind, nx, y) >= FluidConstants.MinAmount)
                continue;

            if (!_board.CanReceiveFluid(_kind, nx, y))
                continue;

            if (!_board.CanStackFluidAtForHorizontalSpread(_kind, nx, y))
                continue;

            return true;
        }

        return false;
    }

    private bool PoolCellNeedsHorizontalFlatten(int x, int y)
    {
        if (_board.GetFluidAmount(_kind, x, y) < FluidConstants.MinAmount ||
            !IsFlattenPoolCell(x, y))
            return false;

        int w = _board.Width;
        int x0 = x;
        while (x0 > 0 && IsFlattenPoolCell(x0 - 1, y))
            x0--;

        int x1 = x;
        while (x1 + 1 < w && IsFlattenPoolCell(x1 + 1, y))
            x1++;

        if (x1 <= x0)
            return false;

        if (PoolRunHasVerticalFallCapacity(x0, x1, y))
            return false;

        int count = x1 - x0 + 1;
        int total = 0;
        for (int cx = x0; cx <= x1; cx++)
            total += _board.GetFluidAmount(_kind, cx, y);

        if (total < FluidConstants.MinAmount)
            return false;

        int baseAmt = total / count;
        int remainder = total % count;
        for (int i = 0; i < count; i++)
        {
            int cx = x0 + i;
            int target = baseAmt + (i < remainder ? 1 : 0);
            if (_board.GetFluidAmount(_kind, cx, y) != target)
                return true;
        }

        return false;
    }

    private bool IsFlattenPoolCell(int x, int y)
    {
        if (!_board.IsInside(x, y))
            return false;

        if (_board.BlocksCollision(x, y))
            return false;

        return _board.GetFluidAmount(_kind, x, y) >= FluidConstants.MinAmount ||
               _board.CanReceiveFluid(_kind, x, y);
    }

    private bool PoolRunHasVerticalFallCapacity(int x0, int x1, int y)
    {
        for (int x = x0; x <= x1; x++)
        {
            if (_board.GetFluidAmount(_kind, x, y) < FluidConstants.MinAmount)
                continue;

            if (_board.GetFluidFallCapacity(_kind, x, y) > 0)
                return true;
        }

        return false;
    }
}
