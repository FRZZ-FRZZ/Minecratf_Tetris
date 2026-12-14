using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 玻璃特殊效果：开启特殊效果时不挡碰撞，锁定时打碎压住格与四邻接玻璃；
/// 关闭「启用方块特殊效果」时玻璃按实心挡（见 TetrisBoard.BlocksCollision），且不碎裂。
/// 创建：Tools → Tetris → 特殊效果 → 玻璃
/// </summary>
public class GlassPieceEffect : PieceEffect
{
    private static readonly int[] NeighborDx = { 0, 0, -1, 1 };
    private static readonly int[] NeighborDy = { 1, -1, 0, 0 };

    [Header("破碎音效")]
    [ChineseLabel("破碎音效列表")]
    [SerializeField] private AudioClip[] breakSfxClips;

    public override string EffectId => PieceShape.EffectGlass;

    public override BoardCellKind PlaceCellKind => BoardCellKind.Glass;

    public IReadOnlyList<AudioClip> BreakSfxClips => breakSfxClips;

    public override void OnBeforeLock(
        TetrisBoard board,
        PieceShape lockingShape,
        int originX,
        int originY)
    {
        if (board == null || lockingShape == null)
            return;

        if (PieceShape.TryGetFluidPieceKind(lockingShape, out _))
            return;

        int broken = BreakGlassAffectedByLock(board, lockingShape, originX, originY);
        if (broken > 0)
            PlayBreakSfx();
    }

    public void PlayBreakSfx()
    {
        if (breakSfxClips == null || breakSfxClips.Length == 0)
            return;

        AudioController audio = Object.FindObjectOfType<AudioController>();
        if (audio == null)
            return;

        audio.PlaySfxBreakOverlay(breakSfxClips);
    }

    /// <summary>打碎形状当前占用格上的玻璃（下落穿过时用，不含邻格）。</summary>
    public static int BreakGlassOverlapping(
        TetrisBoard board,
        PieceShape shape,
        int originX,
        int originY)
    {
        if (board == null || shape == null)
            return 0;

        if (PieceShape.TryGetFluidPieceKind(shape, out _))
            return 0;

        shape.EnsureCells();
        int broken = 0;
        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;

                int bx = originX + lx;
                int by = originY + ly;
                if (BreakGlassCell(board, shape, originX, originY, bx, by))
                    broken++;
            }
        }

        if (broken > 0)
            board.FinishBatchBoardEdit();

        return broken;
    }

    /// <summary>
    /// 打碎：新锁定格本身上的玻璃，以及四邻接的玻璃格。
    /// </summary>
    public static int BreakGlassAffectedByLock(
        TetrisBoard board,
        PieceShape shape,
        int originX,
        int originY)
    {
        if (board == null || shape == null)
            return 0;

        if (PieceShape.TryGetFluidPieceKind(shape, out _))
            return 0;

        shape.EnsureCells();
        var toBreak = new HashSet<long>();

        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;

                int bx = originX + lx;
                int by = originY + ly;
                TryMarkGlassBreak(board, bx, by, toBreak);

                for (int i = 0; i < 4; i++)
                    TryMarkGlassBreak(board, bx + NeighborDx[i], by + NeighborDy[i], toBreak);
            }
        }

        int broken = 0;
        foreach (long key in toBreak)
        {
            int x = (int)(key >> 32);
            int y = (int)(key & 0xffffffffL);
            if (BreakGlassCell(board, shape, originX, originY, x, y))
                broken++;
        }

        if (broken > 0)
            board.FinishBatchBoardEdit();

        return broken;
    }

    private static void TryMarkGlassBreak(TetrisBoard board, int x, int y, HashSet<long> toBreak)
    {
        if (!CanBreakGlassAt(board, x, y))
            return;
        toBreak.Add(PackCell(x, y));
    }

    private static bool CanBreakGlassAt(TetrisBoard board, int x, int y) =>
        board != null &&
        board.IsGlass(x, y) &&
        !board.IsProtectedFromGlassBreak(x, y);

    /// <summary>碎裂单格；硫块若将吞噬该格则先缓存 release 再清空。</summary>
    private static bool BreakGlassCell(
        TetrisBoard board,
        PieceShape shape,
        int originX,
        int originY,
        int x,
        int y)
    {
        if (!CanBreakGlassAt(board, x, y))
            return false;

        if (shape != null && PieceShape.IsSulfurMonsterEffect(shape.effectId))
        {
            board.CaptureSulfurDevouredReleaseBeforeGlassBreak(shape, originX, originY, x, y);
            board.ClearCellSilentPreservingSulfurDevouredRelease(x, y);
        }
        else
        {
            board.ClearCellSilent(x, y);
        }

        return true;
    }

    private static long PackCell(int x, int y) => ((long)x << 32) | (uint)y;
}
