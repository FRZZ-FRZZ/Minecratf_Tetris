using UnityEngine;

/// <summary>
/// 发生打雷（落雷/雷声）时解锁。
/// </summary>
[CreateAssetMenu(
    fileName = "LightningStrikeAchievementUnlockCondition",
    menuName = "Tetris/打雷解锁条件",
    order = 12)]
public class LightningStrikeAchievementUnlockCondition : AchievementUnlockCondition
{
    public override string GetSummary() => "打雷时解锁";

    public override void OnLightningStrike(AchievementSystem system)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || system.IsUnlocked(def))
            return;

        system.TryUnlock(def);
    }
}
