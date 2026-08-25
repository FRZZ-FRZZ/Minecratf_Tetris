using UnityEngine;

/// <summary>
/// 脚手架：可含水（水流入格内后保留，与树叶同类）；左右与下方均无支撑时会像沙子一样下落；
/// 下方有非脚手架方块或触及盘底边界时切换为落地贴图；下方仍是脚手架时用基础贴图。
/// 创建：Tools → Tetris → 特殊效果 → 脚手架
/// </summary>
public class ScaffoldingSpecialEffect : PieceEffect
{
    [Header("标签")]
    [ChineseLabel("脚手架标签")]
    [SerializeField] private string scaffoldingTag = PieceShape.EffectScaffolding;

    [Header("贴图")]
    [ChineseLabel("落地贴图")]
    [SerializeField] private Sprite bracedSprite;

    [Header("下落")]
    [ChineseLabel("下落速度(格/秒)")]
    [SerializeField, Min(0.1f)] private float fallCellsPerSecond = 12f;

    public override string EffectId =>
        string.IsNullOrWhiteSpace(scaffoldingTag)
            ? PieceShape.EffectScaffolding
            : scaffoldingTag.Trim();

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public string ScaffoldingTag => EffectId;

    public Sprite BracedSprite => bracedSprite;

    public float FallCellsPerSecond => Mathf.Max(0.1f, fallCellsPerSecond);

    public override void OnAfterBoardChanged(TetrisBoard board)
    {
        if (board == null)
            return;

        board.RefreshScaffoldingVisuals(this);

        ScaffoldingRuntime runtime = ScaffoldingRuntime.GetOrCreate(board);
        runtime.BindEffect(this);
        runtime.ScanAndStartFalling();
    }

    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(scaffoldingTag))
            scaffoldingTag = PieceShape.EffectScaffolding;
        if (fallCellsPerSecond < 0.1f)
            fallCellsPerSecond = 0.1f;
    }
}
