using UnityEngine;

/// <summary>
/// 干海绵吸水变成湿海绵时解锁。
/// </summary>
[CreateAssetMenu(
    fileName = "SpongeWetAchievementUnlockCondition",
    menuName = "Tetris/海绵吸水解锁条件",
    order = 20)]
public class SpongeWetAchievementUnlockCondition : AchievementUnlockCondition
{
    public override string GetSummary() => "海绵变成湿海绵";

    public override void OnSpongeBecameWet(AchievementSystem system)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || system.IsUnlocked(def))
            return;

        system.TryUnlock(def);
    }
}
