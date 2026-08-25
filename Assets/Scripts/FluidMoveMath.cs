using UnityEngine;

/// <summary>流体单步转移量计算（竖落/横流共用，保证守恒边界一致）。</summary>
internal static class FluidMoveMath
{
    public static int ComputeEqualizePreferredMove(int srcAmount, int dstAmount)
    {
        if (dstAmount <= 0)
            return srcAmount;

        int diff = srcAmount - dstAmount;
        if (diff <= 0)
            return 0;

        return Mathf.Max(1, (diff + 1) / 2);
    }

    public static int ResolveHorizontalMove(int srcAmount, int dstAmount, int preferredMove, int stepMoveCap)
    {
        if (srcAmount < FluidConstants.MinAmount)
            return 0;

        int space = FluidConstants.MaxAmount - dstAmount;
        if (space <= 0)
            return 0;

        int move = Mathf.Min(preferredMove, space, srcAmount, stepMoveCap);
        if (move >= FluidConstants.MinAmount)
            return move;

        if (dstAmount == 0)
            return Mathf.Min(srcAmount, space, stepMoveCap);

        return 0;
    }

    public static int ResolveHorizontalEqualizeMove(
        int srcAmount,
        int dstAmount,
        int preferredMove,
        int stepMoveCap)
    {
        if (srcAmount < FluidConstants.MinAmount)
            return 0;

        int space = FluidConstants.MaxAmount - dstAmount;
        if (space <= 0)
            return 0;

        int move = Mathf.Min(preferredMove, space, srcAmount, stepMoveCap);
        if (move <= 0)
            return 0;

        if (move >= FluidConstants.MinAmount)
            return move;

        if (dstAmount == 0)
            return Mathf.Min(srcAmount, space, stepMoveCap);

        if (srcAmount - move >= FluidConstants.MinAmount &&
            dstAmount + move >= FluidConstants.MinAmount)
            return move;

        return 0;
    }

    public static int ComputePathfindHorizontalMove(
        int srcAmount,
        int dstAmount,
        int flowAmountPerStep,
        int stepMoveCap)
    {
        if (dstAmount >= srcAmount)
            return 0;

        int slopeCap = (srcAmount - dstAmount) / 2;
        if (slopeCap < FluidConstants.MinAmount && dstAmount > 0)
            return 0;

        int chunk = Mathf.Max(FluidConstants.MinAmount, flowAmountPerStep);
        int preferred = slopeCap < FluidConstants.MinAmount
            ? Mathf.Min(srcAmount, stepMoveCap)
            : Mathf.Min(chunk, slopeCap, stepMoveCap);

        return ResolveHorizontalMove(srcAmount, dstAmount, preferred, stepMoveCap);
    }
}
