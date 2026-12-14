using UnityEngine;

/// <summary>
/// 沙子下落落地后消行时解锁。
/// </summary>
[CreateAssetMenu(
    fileName = "SandFallLineClearAchievementUnlockCondition",
    menuName = "Tetris/沙尘暴解锁条件",
    order = 21)]
public class SandFallLineClearAchievementUnlockCondition : AchievementUnlockCondition
{
    public override string GetSummary() => "沙子下落途中消掉一行";

    public override void OnSandFallLineCleared(AchievementSystem system)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || system.IsUnlocked(def))
            return;

        system.TryUnlock(def);
    }
}
