using UnityEngine;

/// <summary>流体格间转移（水/熔岩统一路径）。</summary>
public partial class TetrisBoard
{
    /// <summary>水格间转移；等价于 <see cref="TransferFluid"/>（Water）。</summary>
    public bool TransferLiquid(int fromX, int fromY, int toX, int toY, byte amount) =>
        TransferFluid(FluidKind.Water, fromX, fromY, toX, toY, amount);

    /// <summary>
    /// 在棋盘格之间转移流体。竖直下落会触发下落动画；逻辑液量即时入账。
    /// </summary>
    public bool TransferFluid(FluidKind kind, int fromX, int fromY, int toX, int toY, byte amount)
    {
        byte[,] amounts = GetFluidAmountArray(kind);
        if (amount == 0 || amounts == null ||
            !IsInside(fromX, fromY) || !IsInside(toX, toY))
            return false;

        byte src = amounts[fromX, fromY];
        if (src < FluidConstants.MinAmount)
            return false;

        byte dst = amounts[toX, toY];
        if (kind == FluidKind.Lava && IsWaterCapableOccupiedCell(toX, toY))
            return false;

        if (!CanReceiveFluid(kind, toX, toY) && dst < FluidConstants.MinAmount)
            return false;

        if (IsSulfurAlreadyDevouredCell(toX, toY))
            return false;

        bool horizontal = fromY == toY;
        if (horizontal)
        {
            if (!CanStackFluidAtForHorizontalSpread(kind, toX, toY))
                return false;
        }
        else if (!CanStackFluidAt(kind, toX, toY))
        {
            return false;
        }

        byte space = (byte)(FluidConstants.MaxAmount - dst);
        if (space == 0)
            return false;

        if (amount > src)
            amount = src;
        if (amount > space)
            amount = space;
        if (amount == 0)
            return false;

        if (!ValidateFluidTransferAmount(src, dst, amount))
            return false;

        ApplyFluidTransferFireClear(kind, toX, toY);

        Color[,] tints = GetFluidTintArray(kind);
        Color tint = tints != null ? tints[fromX, fromY] : default;
        amounts[fromX, fromY] = (byte)(src - amount);
        amounts[toX, toY] = (byte)(dst + amount);

        if (tints != null &&
            tints[toX, toY].a <= 0.0001f &&
            tint.a > 0.0001f)
        {
            tints[toX, toY] = tint;
        }

        RefreshFluidTransferSourceVisual(kind, fromX, fromY);
        CompleteFluidTransferTargetVisual(kind, fromX, fromY, toX, toY, amount, tint);
        NotifyFluidTransferSimulation(kind, fromX, fromY, toX, toY);
        return true;
    }

    private static bool ValidateFluidTransferAmount(byte src, byte dst, byte amount)
    {
        bool dstHasPool = dst >= FluidConstants.MinAmount;
        bool dstHasSubMinDregs = dst > 0 && dst < FluidConstants.MinAmount;
        bool drainsSource = (src - amount) < FluidConstants.MinAmount;
        if (amount >= FluidConstants.MinAmount || dstHasPool || drainsSource)
            return true;

        return dstHasSubMinDregs &&
               (dst + amount >= FluidConstants.MinAmount || drainsSource);
    }

    private void ApplyFluidTransferFireClear(FluidKind kind, int toX, int toY)
    {
        if (_kinds == null || _kinds[toX, toY] != BoardCellKind.Fire)
            return;

        if (kind == FluidKind.Water)
            ClearFireCellByWater(toX, toY);
        else if (kind != FluidKind.Lava)
            ClearCellContentSilent(toX, toY);
    }

    private void RefreshFluidTransferSourceVisual(FluidKind kind, int fromX, int fromY)
    {
        if (GetFluidAmount(kind, fromX, fromY) < FluidConstants.MinAmount)
        {
            ClearFluidSilent(kind, fromX, fromY);
            return;
        }

        if (kind == FluidKind.Water)
            TryExtinguishBurningByWater(fromX, fromY);

        RefreshFluidCellVisual(kind, fromX, fromY);
    }

    private void CompleteFluidTransferTargetVisual(
        FluidKind kind,
        int fromX,
        int fromY,
        int toX,
        int toY,
        byte amount,
        Color tint)
    {
        if (kind == FluidKind.Water)
        {
            TryExtinguishBurningByWater(toX, toY);
            TryExtinguishBurningLeafBelowByWaterAbove(toX, toY);
        }

        bool isVerticalFall = fromX == toX && fromY > toY;
        FluidFallVisualCoordinator fallVisual = FluidRuntime.Find(this)?.FallVisual;
        if (isVerticalFall && fallVisual != null)
            fallVisual.BeginFall(kind, fromX, fromY, toX, toY, amount, tint);
        else
            RefreshFluidCellVisual(kind, toX, toY);

        if (kind == FluidKind.Water)
        {
            SyncLeafCombustibleFlag(fromX, fromY);
            SyncLeafCombustibleFlag(toX, toY);
        }
    }

    private void NotifyFluidTransferSimulation(FluidKind kind, int fromX, int fromY, int toX, int toY)
    {
        FluidRuntime fluid = FluidRuntime.Find(this);
        if (fluid != null)
        {
            fluid.EnqueueFluidCell(kind, fromX, fromY);
            fluid.EnqueueFluidCell(kind, toX, toY);
            fluid.EnqueueFluidColumnAbove(kind, fromX, fromY);
        }

        if (kind == FluidKind.Water || kind == FluidKind.Lava)
            QueueLavaWaterReactionScan();
    }
}
