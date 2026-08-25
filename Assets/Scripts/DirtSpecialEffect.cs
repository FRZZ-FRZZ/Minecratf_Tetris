using UnityEngine;

/// <summary>
/// Dirt Special Effect: when the cell above has no solid entity, use the configured sprite; otherwise restore the base sprite.
/// Create: Tools → Tetris → 特殊效果 → Dirt Special Effect
/// </summary>
public class DirtSpecialEffect : PieceEffect
{
    [Header("Sprite")]
    [ChineseLabel("泥土贴图")]
    [SerializeField] private Sprite exposedSprite;

    public override string EffectId => PieceShape.EffectDirt;

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public Sprite ExposedSprite => exposedSprite;

    public override void OnBeforeLock(
        TetrisBoard board,
        PieceShape lockingShape,
        int originX,
        int originY)
    {
        // Visual swap is applied after lock via TetrisBoard.RefreshTopExposedVisuals
    }
}
