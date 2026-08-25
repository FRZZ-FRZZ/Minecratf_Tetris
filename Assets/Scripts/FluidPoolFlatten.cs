/// <summary>连通液池行铺平（InstantSettle / 可选每 tick 铺平）。</summary>
internal sealed class FluidPoolFlatten
{
    private readonly IFluidSimHost _host;
    private readonly FluidFlowNeeds _needs;

    public FluidPoolFlatten(IFluidSimHost host, FluidFlowNeeds needs)
    {
        _host = host;
        _needs = needs;
    }

    public bool FlattenSupportedRows(System.Action flushPending)
    {
        TetrisBoard board = _host.Board;
        FluidKind kind = _host.Kind;

        if (board == null || board.Border == null)
            return false;

        bool any = false;
        int h = board.Height;
        for (int y = 0; y < h; y++)
        {
            int w = board.Width;
            int x = 0;
            while (x < w)
            {
                while (x < w && !IsFlattenPoolCell(x, y))
                    x++;
                if (x >= w)
                    break;

                int start = x;
                while (x < w && IsFlattenPoolCell(x, y))
                    x++;

                if (PoolRunHasVerticalFallCapacity(start, x - 1, y))
                    continue;

                if (RedistributeRun(start, x - 1, y))
                    any = true;
            }
        }

        if (!any)
            return false;

        int bw = board.Width;
        int bh = board.Height;
        for (int cy = bh - 1; cy >= 0; cy--)
        {
            for (int cx = 0; cx < bw; cx++)
            {
                if (board.GetFluidAmount(kind, cx, cy) < FluidConstants.MinAmount)
                    continue;

                if (!_needs.NeedsFlowSimulation(cx, cy))
                    continue;

                _host.MarkPending(cx, cy);
            }
        }

        flushPending?.Invoke();
        board.QueueLavaWaterReactionScan();
        return true;
    }

    public bool RedistributeAllPools()
    {
        TetrisBoard board = _host.Board;
        if (board == null || board.Border == null)
            return false;

        bool any = false;
        int w = board.Width;
        int h = board.Height;
        for (int y = 0; y < h; y++)
        {
            int x = 0;
            while (x < w)
            {
                while (x < w && !IsFlattenPoolCell(x, y))
                    x++;
                if (x >= w)
                    break;

                int start = x;
                while (x < w && IsFlattenPoolCell(x, y))
                    x++;

                if (RedistributeRun(start, x - 1, y))
                    any = true;
            }
        }

        return any;
    }

    private bool RedistributeRun(int x0, int x1, int y)
    {
        int count = x1 - x0 + 1;
        if (count <= 1)
            return false;

        TetrisBoard board = _host.Board;
        FluidKind kind = _host.Kind;

        int total = 0;
        for (int x = x0; x <= x1; x++)
            total += board.GetFluidAmount(kind, x, y);

        if (total < FluidConstants.MinAmount)
            return false;

        int baseAmt = total / count;
        int remainder = total % count;

        bool alreadyFlat = true;
        for (int i = 0; i < count; i++)
        {
            int target = baseAmt + (i < remainder ? 1 : 0);
            if (board.GetFluidAmount(kind, x0 + i, y) != target)
            {
                alreadyFlat = false;
                break;
            }
        }

        if (alreadyFlat)
            return false;

        bool changed = false;
        for (int i = 0; i < count; i++)
        {
            int x = x0 + i;
            byte target = (byte)(baseAmt + (i < remainder ? 1 : 0));
            byte current = board.GetFluidAmount(kind, x, y);
            if (current == target)
                continue;

            board.SetFluidAmount(kind, x, y, target);
            changed = true;
        }

        if (changed)
        {
            for (int i = 0; i < count; i++)
                board.RefreshFluidCellVisual(kind, x0 + i, y);
        }

        return changed;
    }

    private bool IsFlattenPoolCell(int x, int y)
    {
        TetrisBoard board = _host.Board;
        FluidKind kind = _host.Kind;

        if (!board.IsInside(x, y))
            return false;

        if (board.BlocksCollision(x, y))
            return false;

        return board.GetFluidAmount(kind, x, y) >= FluidConstants.MinAmount ||
               board.CanReceiveFluid(kind, x, y);
    }

    private bool PoolRunHasVerticalFallCapacity(int x0, int x1, int y)
    {
        TetrisBoard board = _host.Board;
        FluidKind kind = _host.Kind;

        for (int x = x0; x <= x1; x++)
        {
            if (board.GetFluidAmount(kind, x, y) < FluidConstants.MinAmount)
                continue;

            if (board.GetFluidFallCapacity(kind, x, y) > 0)
                return true;
        }

        return false;
    }
}
