using UnityEngine;

/// <summary>
/// 铜块：场上铜块每经过 3 次任意方块锁定，氧化阶段 +1。
/// 阶段：铜块 → 斑驳的铜块 → 锈蚀的铜块 → 氧化的铜块（共 4 级，到顶停止）。
/// 创建：Tools → Tetris → 特殊效果 → 铜块
/// </summary>
public class CopperSpecialEffect : PieceEffect
{
    public const int StageCount = 4;

    [Header("标签")]
    [ChineseLabel("铜块标签")]
    [SerializeField] private string copperTag = PieceShape.EffectCopper;

    [Header("氧化")]
    [ChineseLabel("每阶段所需锁定次数")]
    [SerializeField, Min(1)] private int locksPerStage = 3;

    [Header("贴图（4 阶段）")]
    [ChineseLabel("铜块")]
    [SerializeField] private Sprite copperSprite;

    [ChineseLabel("斑驳的铜块")]
    [SerializeField] private Sprite exposedSprite;

    [ChineseLabel("锈蚀的铜块")]
    [SerializeField] private Sprite weatheredSprite;

    [ChineseLabel("氧化的铜块")]
    [SerializeField] private Sprite oxidizedSprite;

    public override string EffectId =>
        string.IsNullOrWhiteSpace(copperTag)
            ? PieceShape.EffectCopper
            : copperTag.Trim();

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public string CopperTag => EffectId;

    public int LocksPerStage => Mathf.Max(1, locksPerStage);

    public Sprite GetStageSprite(int stage)
    {
        switch (Mathf.Clamp(stage, 0, StageCount - 1))
        {
            case 0: return copperSprite;
            case 1: return exposedSprite;
            case 2: return weatheredSprite;
            default: return oxidizedSprite;
        }
    }

    /// <summary>任意方块锁定前：场上已有铜块累计锁定进度并可能切换贴图。</summary>
    public override void OnBeforeLock(
        TetrisBoard board,
        PieceShape lockingShape,
        int originX,
        int originY)
    {
        if (board == null)
            return;
        board.TickCopperWeathering(this);
    }

    /// <summary>锁定后：新落下的铜块规范为阶段 0，并套上对应贴图。</summary>
    public override void OnAfterBoardChanged(TetrisBoard board)
    {
        if (board == null)
            return;
        board.EnsureCopperCellsInitialized(this);
    }

    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(copperTag))
            copperTag = PieceShape.EffectCopper;
        if (locksPerStage < 1)
            locksPerStage = 1;
    }
}
