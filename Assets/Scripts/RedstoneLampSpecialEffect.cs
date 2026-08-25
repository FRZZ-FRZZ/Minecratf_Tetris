using UnityEngine;

/// <summary>
/// 红石灯：上下左右四邻中至少有一格「红石充能」时切换为点亮贴图，否则用熄灭贴图（默认库底图）。
/// 创建：Tools → Tetris → 特殊效果 → 红石灯
/// </summary>
public class RedstoneLampSpecialEffect : PieceEffect
{
    [Header("贴图")]
    [ChineseLabel("熄灭贴图(可空=库底图)")]
    [SerializeField] private Sprite offSprite;

    [ChineseLabel("点亮贴图")]
    [SerializeField] private Sprite onSprite;

    [Header("充能检测")]
    [ChineseLabel("红石充能标签")]
    [SerializeField] private string chargeTag = PieceShape.EffectRedstone;

    [ChineseLabel("红石灯标签")]
    [SerializeField] private string lampTag = PieceShape.EffectRedstoneLamp;

    public override string EffectId =>
        string.IsNullOrWhiteSpace(lampTag)
            ? PieceShape.EffectRedstoneLamp
            : lampTag.Trim();

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public Sprite OffSprite => offSprite;
    public Sprite OnSprite => onSprite;

    public string ChargeTag =>
        string.IsNullOrWhiteSpace(chargeTag)
            ? PieceShape.EffectRedstone
            : chargeTag.Trim();

    public override void OnAfterBoardChanged(TetrisBoard board)
    {
        if (board == null || onSprite == null)
            return;

        int activated = board.RefreshRedstoneLampVisuals(this);
        if (activated <= 0)
            return;

        if (board.DeferRedstoneLampAchievementNotify)
        {
            board.AddPendingRedstoneLampActivations(activated);
            return;
        }

        AchievementSystem.Instance?.NotifyRedstoneLampActivated(activated);
    }

    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(chargeTag))
            chargeTag = PieceShape.EffectRedstone;
        if (string.IsNullOrWhiteSpace(lampTag))
            lampTag = PieceShape.EffectRedstoneLamp;
    }
}
