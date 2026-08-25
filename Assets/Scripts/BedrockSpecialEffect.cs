using UnityEngine;

/// <summary>
/// 基岩：计入消行；自身不下落，且基岩上方方块不受「基岩下方消行」影响而下落。
/// 创建：Tools → Tetris → 特殊效果 → 基岩
/// </summary>
public class BedrockSpecialEffect : PieceEffect
{
    [Header("标签")]
    [ChineseLabel("基岩标签")]
    [SerializeField] private string bedrockTag = PieceShape.EffectBedrock;

    public override string EffectId =>
        string.IsNullOrWhiteSpace(bedrockTag)
            ? PieceShape.EffectBedrock
            : bedrockTag.Trim();

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public string BedrockTag => EffectId;

    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(bedrockTag))
            bedrockTag = PieceShape.EffectBedrock;
    }
}
