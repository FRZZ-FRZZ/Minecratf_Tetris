using UnityEngine;

/// <summary>
/// 红石：锁定后本身即为「红石充能」方块（EffectId 供 TNT 等检测）。
/// 创建：Tools → Tetris → 特殊效果 → 红石
/// </summary>
public class RedstoneSpecialEffect : PieceEffect
{
    [Header("充能")]
    [ChineseLabel("红石充能标签")]
    [SerializeField] private string chargeTag = "红石充能";

    public override string EffectId =>
        string.IsNullOrWhiteSpace(chargeTag)
            ? PieceShape.EffectRedstone
            : chargeTag.Trim();

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public string ChargeTag => EffectId;

    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(chargeTag))
            chargeTag = PieceShape.EffectRedstone;
    }
}
