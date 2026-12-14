/// <summary>单格模拟一步：寻路下流 → 竖落 → 横流找平（与 FluidSimulator 主循环配合）。</summary>
internal sealed class FluidCellStep
{
    private readonly IFluidSimHost _host;
    private readonly FluidColumnRules _columns;
    private readonly FluidHorizontalFlow _horizontal;
    private readonly FluidFlowNeeds _needs;

    public FluidCellStep(
        IFluidSimHost host,
        FluidColumnRules columns,
        FluidHorizontalFlow horizontal,
        FluidFlowNeeds needs)
    {
        _host = host;
        _columns = columns;
        _horizontal = horizontal;
        _needs = needs;
    }

    public bool Simulate(int x, int y)
    {
        TetrisBoard board = _host.Board;
        FluidKind kind = _host.Kind;

        if (kind == FluidKind.Lava)
        {
            board.PurgeLavaFromWaterCapableCell(x, y);
            if (board.GetFluidAmount(kind, x, y) == 0)
            {
                _host.MarkVisual(x, y);
                return true;
            }
        }

        byte amount = board.GetFluidAmount(kind, x, y);
        if (amount < FluidConstants.MinAmount)
            return false;

        bool changed = false;

        if (!_columns.CanFlowDown(x) &&
            _columns.CanSpreadHorizontalNow(x, y))
        {
            changed |= TrySpreadHorizontal(x, y);
        }

        amount = board.GetFluidAmount(kind, x, y);
        if (amount < FluidConstants.MinAmount)
            return changed;

        bool movedTowardDrop = false;
        if (_columns.CanSpreadHorizontalNow(x, y) &&
            _horizontal.HasPathfindDropColumn(x, y, out _))
        {
            movedTowardDrop = _horizontal.TryTowardDrop(x, y);
            if (movedTowardDrop)
                changed = true;
        }

        amount = board.GetFluidAmount(kind, x, y);
        if (amount < FluidConstants.MinAmount)
            return changed;

        if (!movedTowardDrop && _columns.CanFallVerticallyNow(x, y))
        {
            int targetY = board.FindFluidFallTargetY(kind, x, y);
            if (targetY >= 0 && board.TryFallFluid(kind, x, y, _host.StepMoveCap))
            {
                changed = true;
                _host.MarkPending(x, targetY);
                _host.MarkVisual(x, targetY);
                _host.MarkPending(x, y);
                _host.MarkVisual(x, y);
            }
        }
        else if (_columns.IsBottomHorizontalPriority(x))
        {
            int bottomY = _columns.FindBottomFluidY(x);
            if (y == bottomY || _columns.CanFallVerticallyNow(x, y))
                _host.MarkPending(x, y);
        }

        amount = board.GetFluidAmount(kind, x, y);
        if (amount < FluidConstants.MinAmount)
            return changed;

        if (!_columns.CanSpreadHorizontalNow(x, y))
            return changed;

        if (TrySpreadHorizontal(x, y))
            changed = true;
        else if (board.GetFluidFallCapacity(kind, x, y) > 0)
        {
            int targetY = board.FindFluidFallTargetY(kind, x, y);
            if (targetY >= 0 && board.TryFallFluid(kind, x, y, _host.StepMoveCap))
            {
                changed = true;
                _host.MarkPending(x, targetY);
                _host.MarkVisual(x, targetY);
                _host.MarkPending(x, y);
                _host.MarkVisual(x, y);
            }
        }
        else if (!_columns.CanFallVerticallyNow(x, y))
            _host.MarkPending(x, y);

        return changed;
    }

    /// <summary>侧向寻路落点与横向找平并行：寻路只朝落点列挪一步，其余方向仍应找平（如右侧空格）。</summary>
    private bool TrySpreadHorizontal(int x, int y)
    {
        bool changed = false;

        if (_horizontal.HasPathfindDropColumn(x, y, out _))
            changed |= _horizontal.TryTowardDrop(x, y);

        if (_needs.HasSpreadableHorizontalImbalance(x, y))
            changed |= _horizontal.TryEqualize(x, y);

        return changed;
    }

    public bool SimulateVerticalOnly(int x, int y)
    {
        TetrisBoard board = _host.Board;
        FluidKind kind = _host.Kind;

        byte amount = board.GetFluidAmount(kind, x, y);
        if (amount < FluidConstants.MinAmount)
            return false;

        int targetY = board.FindFluidFallTargetY(kind, x, y);
        if (targetY < 0)
            return false;

        if (!board.TryFallFluid(kind, x, y, _host.StepMoveCap))
            return false;

        _host.MarkVisual(x, y);
        _host.MarkVisual(x, targetY);
        return true;
    }
}
