using UnityEngine;

/// <summary>
/// 硫方怪：正下方有可吞噬物或硫格时立刻锁定，整形状下移 1 格；覆盖硫格的格换吞噬贴图。
/// 创建：Tools → Tetris → 特殊效果 → 硫方怪
/// </summary>
public class SulfurMonsterSpecialEffect : PieceEffect
{
    [Header("标签")]
    [ChineseLabel("硫方怪标签")]
    [SerializeField] private string sulfurTag = PieceShape.EffectSulfurMonster;

    [Header("吞噬表现")]
    [ChineseLabel("吞噬后贴图")]
    [Tooltip("硫格吞噬下方时使用此贴图；非硫块落在硫格上并下移覆盖时也使用此贴图（为空则仍用形状原贴图）。下方仍会绘制被吞原方块 14/16 贴图。")]
    [SerializeField] private Sprite devouredSprite;

    public override string EffectId =>
        string.IsNullOrWhiteSpace(sulfurTag)
            ? PieceShape.EffectSulfurMonster
            : sulfurTag.Trim();

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public Sprite DevouredSprite => devouredSprite;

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

        board.PrepareLockDevour(lockingShape, originX, originY, devouredSprite);
    }

    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(sulfurTag))
            sulfurTag = PieceShape.EffectSulfurMonster;
    }
}
