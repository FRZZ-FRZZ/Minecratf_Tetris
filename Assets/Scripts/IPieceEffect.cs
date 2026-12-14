/// <summary>
/// 方块特殊效果接口；由 PieceEffect 可配置资源实现，挂在材质形状库上。
/// 运行时仅经 <see cref="PieceShapeLibrary.NotifyBeforeLock"/> /
/// <see cref="PieceShapeLibrary.NotifyAfterBoardChanged"/> /
/// <see cref="PieceShapeLibrary.NotifyShapeDrawn"/> 派发；
/// 「启用方块特殊效果」关闭时上述入口不调用本接口。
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
