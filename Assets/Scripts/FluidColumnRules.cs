using UnityEngine;

/// <summary>
/// 列级竖落/横流互斥规则：
/// 1. 落点低于列底 → 整列禁止横流；
/// 2. 列底待横流 → 暂停向列底以下漏出；列底可横流，列内上层仍可灌入列底。
/// </summary>
internal sealed class FluidColumnRules
{
    private readonly TetrisBoard _board;
    private readonly FluidKind _kind;
    private readonly FluidFlowNeeds _needs;

    public FluidColumnRules(TetrisBoard board, FluidKind kind, FluidFlowNeeds needs)
    {
        _board = board;
        _kind = kind;
        _needs = needs;
    }

    public int FindBottomFluidY(int x)
    {
        if (_board == null || _board.Border == null)
            return -1;

        for (int y = 0; y < _board.Height; y++)
        {
            if (_board.GetFluidAmount(_kind, x, y) >= FluidConstants.MinAmount)
                return y;
        }

        return -1;
    }

    /// <summary>该列是否仍可整体向下落（落点低于列底流体行）。</summary>
    public bool CanFlowDown(int x)
    {
        if (_board == null || _board.Border == null)
            return false;

        int bottomY = FindBottomFluidY(x);
        if (bottomY < 0)
            return false;

        for (int y = 0; y < _board.Height; y++)
        {
            if (_board.GetFluidAmount(_kind, x, y) < FluidConstants.MinAmount)
                continue;

            int targetY = _board.FindFluidFallTargetY(_kind, x, y);
            if (targetY >= 0 && targetY < bottomY)
                return true;
        }

        return false;
    }

    public bool IsBottomHorizontalPriority(int x)
    {
        if (CanFlowDown(x))
            return false;

        int bottomY = FindBottomFluidY(x);
        if (bottomY < 0)
            return false;

        return _needs.NeedsHorizontalFlowCore(x, bottomY);
    }

    /// <summary>
    /// 该格此刻是否可竖落：列底优先时仅允许列内上层（y &gt; 列底）向列底灌入。
    /// </summary>
    public bool CanFallVerticallyNow(int x, int y)
    {
        if (_board.GetFluidFallCapacity(_kind, x, y) <= 0)
            return false;

        if (!IsBottomHorizontalPriority(x))
            return true;

        int bottomY = FindBottomFluidY(x);
        return bottomY >= 0 && y > bottomY;
    }

    public bool CanSpreadHorizontalNow(int x, int y)
    {
        if (CanFlowDown(x))
            return false;

        if (IsBottomHorizontalPriority(x))
        {
            int bottomY = FindBottomFluidY(x);
            return bottomY >= 0 && y == bottomY;
        }

        return _board.GetFluidFallCapacity(_kind, x, y) <= 0;
    }
}
