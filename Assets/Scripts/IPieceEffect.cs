/// <summary>
/// 方块特殊效果接口；由 PieceEffect 可配置资源实现，挂在材质形状库上。
/// </summary>
public interface IPieceEffect
{
    string EffectId { get; }

    void OnBeforeLock(TetrisBoard board, PieceShape lockingShape, int originX, int originY);

    void OnShapeDrawn(
        PieceShape drawn,
        PieceShapeLibrary library,
        PieceShapeLibrarySelector selector);

    void OnAfterBoardChanged(TetrisBoard board);
}
