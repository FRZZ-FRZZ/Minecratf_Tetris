using UnityEngine;

/// <summary>
/// 场上存在任意「被硫方怪吞噬态」方块时解锁。
/// </summary>
[CreateAssetMenu(
    fileName = "SulfurDevourAchievementUnlockCondition",
    menuName = "Tetris/硫方怪吞噬解锁条件",
    order = 10)]
public class SulfurDevourAchievementUnlockCondition : AchievementUnlockCondition
{
    public override string GetSummary() => "硫方怪吞噬任意其他方块";

    public override void OnBoardCompositionChanged(AchievementSystem system, TetrisBoard board)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || board == null || system.IsUnlocked(def))
            return;

        if (!board.HasAnySulfurDevouredCell())
            return;

        system.TryUnlock(def);
    }
}
