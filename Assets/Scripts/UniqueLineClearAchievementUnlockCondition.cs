using UnityEngine;

/// <summary>
/// 消除一行且该行每种方块贴图均不重复时解锁。
/// </summary>
[CreateAssetMenu(
    fileName = "UniqueLineClearAchievementUnlockCondition",
    menuName = "Tetris/各行不重复消行解锁条件",
    order = 5)]
public class UniqueLineClearAchievementUnlockCondition : AchievementUnlockCondition
{
    public override string GetSummary() => "消除一行，且该行方块互不重复";

    public override void OnUniqueLineCleared(AchievementSystem system)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || system.IsUnlocked(def))
            return;

        system.TryUnlock(def);
    }
}
