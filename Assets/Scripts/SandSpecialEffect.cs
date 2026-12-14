using UnityEngine;

/// <summary>
/// 沙子：锁定后若正下方无稳固支撑，会变为棋盘内下落块，落到支撑上再锁定。
/// 支撑含盘底，以及非沙占用（固体/玻璃/树叶等）；火焰不算支撑，沙子会落下并覆盖火焰。
/// 未吞噬的硫格也不算支撑：沙子落入该格并进入被吞噬态（与活动块落在硫格上一致）。
/// 多格悬空时同帧一并下落（保留动画）；硬降时沙子立刻落地，再结算硬降形状。
/// 创建：Tools → Tetris → 特殊效果 → 沙子
/// </summary>
public class SandSpecialEffect : PieceEffect
{
    [Header("标签")]
    [ChineseLabel("沙子标签")]
    [SerializeField] private string sandTag = PieceShape.EffectSand;

    [Header("下落")]
    [ChineseLabel("下落速度(格/秒)")]
    [SerializeField, Min(0.1f)] private float fallCellsPerSecond = 12f;

    public override string EffectId =>
        string.IsNullOrWhiteSpace(sandTag)
            ? PieceShape.EffectSand
            : sandTag.Trim();

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public string SandTag => EffectId;

    public float FallCellsPerSecond => Mathf.Max(0.1f, fallCellsPerSecond);

    public override void OnAfterBoardChanged(TetrisBoard board)
    {
        if (board == null)
            return;

        SandRuntime runtime = SandRuntime.GetOrCreate(board);
        runtime.BindEffect(this);
        runtime.ScanAndStartFalling();
    }

    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(sandTag))
            sandTag = PieceShape.EffectSand;
        if (fallCellsPerSecond < 0.1f)
            fallCellsPerSecond = 0.1f;
    }
}
