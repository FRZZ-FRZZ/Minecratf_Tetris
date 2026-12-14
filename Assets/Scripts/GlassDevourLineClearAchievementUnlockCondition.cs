using UnityEngine;

/// <summary>
/// 消行时行内存在「玻璃被吞噬态」格时解锁。
/// </summary>
[CreateAssetMenu(
    fileName = "GlassDevourLineClearAchievementUnlockCondition",
    menuName = "Tetris/玻璃胃解锁条件",
    order = 18)]
public class GlassDevourLineClearAchievementUnlockCondition : AchievementUnlockCondition
{
    public override string GetSummary() => "玻璃被吞噬态后消行";

    public override void OnGlassDevourLineCleared(AchievementSystem system)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || system.IsUnlocked(def))
            return;

        system.TryUnlock(def);
    }
}
