using UnityEngine;

/// <summary>
/// 消行时行内存在「命令方块生成」的方块时解锁。
/// </summary>
[CreateAssetMenu(
    fileName = "CommandBlockSpawnLineClearAchievementUnlockCondition",
    menuName = "Tetris/命令方块生成消行解锁条件",
    order = 23)]
public class CommandBlockSpawnLineClearAchievementUnlockCondition : AchievementUnlockCondition
{
    public override string GetSummary() => "命令方块生成的方块参与消行";

    public override void OnCommandBlockSpawnLineCleared(AchievementSystem system)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || system.IsUnlocked(def))
            return;

        system.TryUnlock(def);
    }
}
