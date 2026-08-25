using UnityEngine;

/// <summary>
/// 可燃火焰配置：为棋盘绑定 FireProfile（点燃/烧毁/传播用）。
/// 「是否可燃」由形状库实体标签「可燃」控制，本效果不写入 effectId。
/// 创建：Tools → Tetris → 特殊效果 → 可燃
/// </summary>
public class CombustibleSpecialEffect : PieceEffect
{
    [Header("火焰")]
    [ChineseLabel("火焰配置")]
    [SerializeField] private FireProfile fireProfile;

    public override string EffectId => string.Empty;

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public FireProfile Profile => fireProfile;

    public override void OnAfterBoardChanged(TetrisBoard board)
    {
        if (board == null || fireProfile == null)
            return;
        board.EnsureFireRuntime(fireProfile);
        board.BindFireBurnSfx(fireProfile);
    }
}
