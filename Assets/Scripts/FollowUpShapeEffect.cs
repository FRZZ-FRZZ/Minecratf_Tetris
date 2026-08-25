using UnityEngine;

/// <summary>
/// Follow-Up Shape：抽到本库某一形状后，在接下来 1～3 个形状中随机插入本库的另一个不同形状。
/// 创建：Tools → Tetris → 特殊效果 → Follow-Up Shape
/// </summary>
public class FollowUpShapeEffect : PieceEffect
{
    [Header("后续插入")]
    [ChineseLabel("最少后续位数")]
    [SerializeField, Min(1)] private int minSlots = 1;
    [ChineseLabel("最多后续位数")]
    [SerializeField, Min(1)] private int maxSlots = 3;

    public override string EffectId => PieceShape.EffectFollowUp;

    public override BoardCellKind PlaceCellKind => BoardCellKind.Solid;

    public override void OnShapeDrawn(
        PieceShape drawn,
        PieceShapeLibrary library,
        PieceShapeLibrarySelector selector)
    {
        if (drawn == null || library == null || selector == null)
            return;

        // 跟随插入件本身不再预约，否则会连环不停抽取
        if (drawn.isFollowUpInsert)
            return;

        int min = Mathf.Max(1, minSlots);
        int max = Mathf.Max(min, maxSlots);
        int slots = Random.Range(min, max + 1);
        selector.ScheduleFollowUpShape(library, drawn.name, slots);
    }
}
