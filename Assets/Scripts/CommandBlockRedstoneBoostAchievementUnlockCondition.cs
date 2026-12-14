using UnityEngine;

/// <summary>
/// 命令方块上下左右邻接红石充能（双倍填充生效）时解锁。
/// </summary>
[CreateAssetMenu(
    fileName = "CommandBlockRedstoneBoostAchievementUnlockCondition",
    menuName = "Tetris/命令方块双倍效率解锁条件",
    order = 24)]
public class CommandBlockRedstoneBoostAchievementUnlockCondition : AchievementUnlockCondition
{
    public override string GetSummary() => "命令方块邻接红石充能（双倍效率）";

    public override void OnCommandBlockRedstoneBoosted(AchievementSystem system)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || system.IsUnlocked(def))
            return;

        system.TryUnlock(def);
    }
}
