using UnityEngine;

/// <summary>
/// 脚手架连锁掉落后消行时解锁。
/// </summary>
[CreateAssetMenu(
    fileName = "ScaffoldingCollapseLineClearAchievementUnlockCondition",
    menuName = "Tetris/脚手架塌落消行解锁条件",
    order = 19)]
public class ScaffoldingCollapseLineClearAchievementUnlockCondition : AchievementUnlockCondition
{
    public override string GetSummary() => "脚手架连锁掉落并消行";

    public override void OnScaffoldingCollapseLineCleared(AchievementSystem system)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || system.IsUnlocked(def))
            return;

        system.TryUnlock(def);
    }
}
