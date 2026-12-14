using UnityEngine;

/// <summary>
/// 锁定命令方块时解锁。
/// </summary>
[CreateAssetMenu(
    fileName = "CommandBlockLockAchievementUnlockCondition",
    menuName = "Tetris/命令方块锁定解锁条件",
    order = 22)]
public class CommandBlockLockAchievementUnlockCondition : AchievementUnlockCondition
{
    public override string GetSummary() => "锁定一个命令方块";

    public override void OnPieceLocked(AchievementSystem system, PieceShape lockedShape)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || system.IsUnlocked(def) || lockedShape == null)
            return;

        if (!IsCommandBlockShape(lockedShape))
            return;

        system.TryUnlock(def);
    }

    private static bool IsCommandBlockShape(PieceShape shape)
    {
        if (string.Equals(
                shape.effectId,
                PieceShape.EffectCommandBlock,
                System.StringComparison.OrdinalIgnoreCase))
            return true;

        return shape.sourceLibrary != null &&
               shape.sourceLibrary.TryGetEffect<CommandBlockSpecialEffect>(out _);
    }
}
