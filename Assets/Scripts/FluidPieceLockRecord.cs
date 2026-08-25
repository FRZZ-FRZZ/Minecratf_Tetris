/// <summary>流体形状锁定时灌入液体的记录（供 Debug / 统计）。</summary>
public readonly struct FluidPieceLockRecord
{
    public FluidKind Kind { get; }
    public int OriginX { get; }
    public int OriginY { get; }
    public int CellsAdded { get; }
    public int AmountAdded { get; }
    public string ShapeEffectId { get; }

    public FluidPieceLockRecord(
        FluidKind kind,
        int originX,
        int originY,
        int cellsAdded,
        int amountAdded,
        string shapeEffectId)
    {
        Kind = kind;
        OriginX = originX;
        OriginY = originY;
        CellsAdded = cellsAdded;
        AmountAdded = amountAdded;
        ShapeEffectId = shapeEffectId ?? string.Empty;
    }
}
