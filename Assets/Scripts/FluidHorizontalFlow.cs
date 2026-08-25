using UnityEngine;

/// <summary>横流：铺平、寻路台阶、残液合并。</summary>
internal sealed class FluidHorizontalFlow
{
    private readonly IFluidSimHost _host;
    private readonly FluidColumnRules _columns;
    private readonly FluidFlowNeeds _needs;

    public FluidHorizontalFlow(IFluidSimHost host, FluidColumnRules columns, FluidFlowNeeds needs)
    {
        _host = host;
        _columns = columns;
        _needs = needs;
    }

    public bool TryEqualize(int x, int y)
    {
        TetrisBoard board = _host.Board;
        FluidKind kind = _host.Kind;

        if (HasPathfindDropColumn(x, y, out _))
            return false;

        int bottomY = _columns.FindBottomFluidY(x);
        bool bottomPrioritySpread =
            _columns.IsBottomHorizontalPriority(x) &&
            bottomY >= 0 &&
            y == bottomY;

        if (board.GetFluidFallCapacity(kind, x, y) > 0 && !bottomPrioritySpread)
            return false;

        if (!_columns.CanSpreadHorizontalNow(x, y))
            return false;

        byte amount = board.GetFluidAmount(kind, x, y);
        if (amount < FluidConstants.MinAmount)
            return false;

        bool changed = false;

        for (int dir = -1; dir <= 1; dir += 2)
        {
            int nx = x + dir;
            if (!board.IsInside(nx, y))
                continue;

            if (!board.CanReceiveFluid(kind, nx, y))
                continue;

            if (!board.CanStackFluidAtForHorizontalSpread(kind, nx, y))
                continue;

            int neighbor = board.GetFluidAmount(kind, nx, y);
            if (amount <= neighbor)
                continue;

            int preferred = FluidMoveMath.ComputeEqualizePreferredMove(amount, neighbor);
            int move = FluidMoveMath.ResolveHorizontalEqualizeMove(
                amount,
                neighbor,
                preferred,
                _host.StepMoveCap);
            if (move <= 0)
                continue;

            if (!board.TransferFluid(kind, x, y, nx, y, (byte)move))
                continue;

            amount = board.GetFluidAmount(kind, x, y);
            changed = true;
            _host.MarkPending(nx, y);
            _host.MarkPending(x, y);
            _host.MarkVisual(nx, y);
            _host.MarkVisual(x, y);
            if (amount < FluidConstants.MinAmount)
                break;
        }

        return changed;
    }

    public bool TryTowardDrop(int x, int y)
    {
        TetrisBoard board = _host.Board;
        FluidKind kind = _host.Kind;

        byte amount = board.GetFluidAmount(kind, x, y);
        if (amount < FluidConstants.MinAmount)
            return false;

        if (!HasPathfindDropColumn(x, y, out int dropX))
            return false;

        if (!_columns.CanSpreadHorizontalNow(x, y))
            return false;

        int stepX = dropX > x ? x + 1 : x - 1;
        if (!board.IsInside(stepX, y) || !IsHorizontallyPassable(stepX, y))
            return false;

        int neighbor = board.GetFluidAmount(kind, stepX, y);
        int move = FluidMoveMath.ComputePathfindHorizontalMove(
            amount,
            neighbor,
            _host.FlowAmountPerStep,
            _host.StepMoveCap);
        if (move <= 0)
            return false;

        if (!board.TransferFluid(kind, x, y, stepX, y, (byte)move))
            return false;

        _host.MarkPending(stepX, y);
        _host.MarkPending(x, y);
        _host.MarkVisual(stepX, y);
        _host.MarkVisual(x, y);
        return true;
    }

    public bool WouldSpread(int x, int y)
    {
        TetrisBoard board = _host.Board;
        FluidKind kind = _host.Kind;

        byte amount = board.GetFluidAmount(kind, x, y);
        if (amount < FluidConstants.MinAmount)
            return false;

        if (HasPathfindDropColumn(x, y, out int dropX) && dropX != x)
        {
            int stepX = dropX > x ? x + 1 : x - 1;
            if (board.IsInside(stepX, y) && IsHorizontallyPassable(stepX, y))
            {
                int neighbor = board.GetFluidAmount(kind, stepX, y);
                if (FluidMoveMath.ComputePathfindHorizontalMove(
                        amount,
                        neighbor,
                        _host.FlowAmountPerStep,
                        _host.StepMoveCap) > 0)
                    return true;
            }
        }

        if (HasPathfindDropColumn(x, y, out _))
            return false;

        for (int dir = -1; dir <= 1; dir += 2)
        {
            int nx = x + dir;
            if (!board.IsInside(nx, y))
                continue;

            if (!board.CanReceiveFluid(kind, nx, y))
                continue;

            if (!board.CanStackFluidAtForHorizontalSpread(kind, nx, y))
                continue;

            int neighbor = board.GetFluidAmount(kind, nx, y);
            if (amount <= neighbor)
                continue;

            int preferred = FluidMoveMath.ComputeEqualizePreferredMove(amount, neighbor);
            if (FluidMoveMath.ResolveHorizontalEqualizeMove(
                    amount,
                    neighbor,
                    preferred,
                    _host.StepMoveCap) > 0)
                return true;
        }

        return false;
    }

    public bool HasPathfindDropColumn(int x, int y, out int dropX)
    {
        dropX = x;
        byte amount = _host.Board.GetFluidAmount(_host.Kind, x, y);
        if (amount < FluidConstants.MinAmount)
            return false;

        return TryFindNearestDropColumn(x, y, amount, out dropX) && dropX != x;
    }

    public bool TryMergeSubMinimumIntoNeighbor(int x, int y, byte amount)
    {
        TetrisBoard board = _host.Board;
        FluidKind kind = _host.Kind;

        for (int dir = -1; dir <= 1; dir += 2)
        {
            int nx = x + dir;
            if (!board.IsInside(nx, y))
                continue;

            if (!board.CanReceiveFluid(kind, nx, y) &&
                board.GetFluidAmount(kind, nx, y) < FluidConstants.MinAmount)
                continue;

            if (!board.CanStackFluidAtForHorizontalSpread(kind, nx, y))
                continue;

            int neighbor = board.GetFluidAmount(kind, nx, y);
            int preferred = FluidMoveMath.ComputeEqualizePreferredMove(amount, neighbor);
            int move = FluidMoveMath.ResolveHorizontalEqualizeMove(
                amount,
                neighbor,
                preferred,
                _host.StepMoveCap);
            if (move <= 0)
                move = amount;

            if (move <= 0)
                continue;

            if (board.TransferFluid(kind, x, y, nx, y, (byte)move))
                return true;
        }

        return false;
    }

    private bool TryFindNearestDropColumn(int fromX, int y, int srcAmount, out int dropX)
    {
        dropX = fromX;
        bool hasLeft = TryFindDropColumnInDirection(fromX, y, -1, out int leftX, out int leftDist);
        bool hasRight = TryFindDropColumnInDirection(fromX, y, 1, out int rightX, out int rightDist);

        if (!hasLeft && !hasRight)
            return false;

        if (hasLeft && !hasRight)
        {
            dropX = leftX;
            return true;
        }

        if (!hasLeft && hasRight)
        {
            dropX = rightX;
            return true;
        }

        if (hasLeft && hasRight)
        {
            TetrisBoard board = _host.Board;
            FluidKind kind = _host.Kind;
            int leftTarget = board.FindFluidFallTargetY(kind, leftX, y);
            int rightTarget = board.FindFluidFallTargetY(kind, rightX, y);

            if (leftTarget != rightTarget)
            {
                dropX = leftTarget < rightTarget ? leftX : rightX;
                return true;
            }

            if (srcAmount >= FluidConstants.HalfAmount)
            {
                dropX = Random.value < 0.5f ? leftX : rightX;
                return true;
            }

            if (leftDist == rightDist)
            {
                dropX = Random.value < 0.5f ? leftX : rightX;
                return true;
            }

            dropX = leftDist < rightDist ? leftX : rightX;
            return true;
        }

        return false;
    }

    /// <summary>侧向落点比本格竖落更深，或本格当前无法竖落。</summary>
    private bool IsBeneficialDropColumn(int fromX, int y, int columnX)
    {
        TetrisBoard board = _host.Board;
        FluidKind kind = _host.Kind;

        if (!board.IsInside(columnX, y))
            return false;

        if (board.GetFluidFallCapacity(kind, columnX, y) <= 0)
            return false;

        int sideTarget = board.FindFluidFallTargetY(kind, columnX, y);
        if (sideTarget < 0)
            return false;

        if (board.GetFluidFallCapacity(kind, fromX, y) <= 0)
            return true;

        int localTarget = board.FindFluidFallTargetY(kind, fromX, y);
        if (localTarget < 0)
            return true;

        return sideTarget < localTarget;
    }

    private bool TryFindDropColumnInDirection(int fromX, int y, int dir, out int columnX, out int dist)
    {
        columnX = fromX;
        dist = 0;
        TetrisBoard board = _host.Board;
        FluidKind kind = _host.Kind;
        int w = board.Width;

        bool found = false;
        int bestTargetY = int.MaxValue;
        int bestX = fromX;

        if (dir < 0)
        {
            for (int nx = fromX - 1; nx >= 0; nx--)
            {
                if (!IsHorizontallyPassable(nx, y))
                    break;

                if (!IsBeneficialDropColumn(fromX, y, nx))
                    continue;

                int targetY = board.FindFluidFallTargetY(kind, nx, y);
                if (!found || targetY < bestTargetY || (targetY == bestTargetY && nx < bestX))
                {
                    bestTargetY = targetY;
                    bestX = nx;
                    found = true;
                }
            }
        }
        else
        {
            for (int nx = fromX + 1; nx < w; nx++)
            {
                if (!IsHorizontallyPassable(nx, y))
                    break;

                if (!IsBeneficialDropColumn(fromX, y, nx))
                    continue;

                int targetY = board.FindFluidFallTargetY(kind, nx, y);
                if (!found || targetY < bestTargetY || (targetY == bestTargetY && nx > bestX))
                {
                    bestTargetY = targetY;
                    bestX = nx;
                    found = true;
                }
            }
        }

        if (!found)
            return false;

        columnX = bestX;
        dist = Mathf.Abs(bestX - fromX);
        return true;
    }

    private bool IsHorizontallyPassable(int x, int y)
    {
        TetrisBoard board = _host.Board;
        FluidKind kind = _host.Kind;

        if (!board.IsInside(x, y))
            return false;

        if (board.BlocksCollision(x, y))
            return false;

        if (board.GetFluidAmount(kind, x, y) >= FluidConstants.MinAmount)
            return true;

        if (!board.CanReceiveFluid(kind, x, y))
            return false;

        return board.CanStackFluidAtForHorizontalSpread(kind, x, y);
    }
}
