using UnityEngine;

/// <summary>
/// 水柱连续液面渲染：按列总量自底向上分配每格 fill01。
/// </summary>
public static class FluidWaterColumnVisual
{
    public static float GetFill01(TetrisBoard board, int x, int y)
    {
        if (board == null || !HasPoolWater(board, x, y))
            return 0f;

        int baseY = FindColumnBaseY(board, x, y);
        int bottom = baseY + 1;
        int top = FindColumnTopY(board, x, y);
        int total = SumColumnAmount(board, x, bottom, top);
        int below = y > bottom ? SumColumnAmount(board, x, bottom, y - 1) : 0;
        return Mathf.Clamp01((total - below) / (float)FluidConstants.MaxAmount);
    }

    public static int FindSegmentBottom(TetrisBoard board, int x, int fromY) =>
        FindColumnBaseY(board, x, fromY) + 1;

    public static int FindSegmentTop(TetrisBoard board, int x, int fromY) =>
        FindColumnTopY(board, x, fromY);

    private static bool HasPoolWater(TetrisBoard board, int x, int y) =>
        board.IsInside(x, y) &&
        board.GetFluidAmount(FluidKind.Water, x, y) >= FluidConstants.MinAmount;

    private static int FindColumnBaseY(TetrisBoard board, int x, int fromY)
    {
        for (int ty = fromY - 1; ty >= 0; ty--)
        {
            if (board.BlocksVerticalFluidPassage(x, ty))
                return ty;

            if (board.GetFluidAmount(FluidKind.Water, x, ty) < FluidConstants.MinAmount)
                return ty;
        }

        return -1;
    }

    private static int FindColumnTopY(TetrisBoard board, int x, int fromY)
    {
        if (!board.IsInside(x, fromY) || board.Border == null)
            return fromY;

        int top = fromY;
        int h = board.Border.Height;
        for (int ty = fromY + 1; ty < h; ty++)
        {
            if (board.BlocksVerticalFluidPassage(x, ty))
                break;

            if (board.GetFluidAmount(FluidKind.Water, x, ty) < FluidConstants.MinAmount)
                break;

            top = ty;
        }

        return top;
    }

    private static int SumColumnAmount(TetrisBoard board, int x, int yBottom, int yTop)
    {
        int sum = 0;
        for (int ty = yBottom; ty <= yTop; ty++)
            sum += board.GetFluidVisualDisplayAmount(FluidKind.Water, x, ty);

        return sum;
    }
}
