using UnityEngine;

/// <summary>
/// 铁砧落到基岩或屏障上时解锁。
/// </summary>
[CreateAssetMenu(
    fileName = "AnvilIndestructibleLandAchievementUnlockCondition",
    menuName = "Tetris/铁砧落坚固块解锁条件",
    order = 14)]
public class AnvilIndestructibleLandAchievementUnlockCondition : AchievementUnlockCondition
{
    public override string GetSummary() => "铁砧落到基岩或屏障上";

    public override void OnAnvilLandedOnIndestructible(AchievementSystem system)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || system.IsUnlocked(def))
            return;

        system.TryUnlock(def);
    }
}
