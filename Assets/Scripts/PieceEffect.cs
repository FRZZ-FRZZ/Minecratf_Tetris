using UnityEngine;

/// <summary>
/// 特殊效果可配置资源基类。拖到材质形状库的「特殊效果列表」。
/// 请用菜单 Tools/Tetris/特殊效果 创建，不要放在 Create/Tetris 下。
/// </summary>
public abstract class PieceEffect : ScriptableObject, IPieceEffect
{
    public abstract string EffectId { get; }

    public virtual BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public virtual void OnBeforeLock(
        TetrisBoard board,
        PieceShape lockingShape,
        int originX,
        int originY)
    {
    }

    /// <summary>从该形状库抽到一颗形状时调用。</summary>
    public virtual void OnShapeDrawn(
        PieceShape drawn,
        PieceShapeLibrary library,
        PieceShapeLibrarySelector selector)
    {
    }

    /// <summary>棋盘格变化后（锁定 / 消行 / 碎玻璃等）。</summary>
    public virtual void OnAfterBoardChanged(TetrisBoard board)
    {
    }
}
