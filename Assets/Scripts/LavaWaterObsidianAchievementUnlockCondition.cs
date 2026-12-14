using UnityEngine;

/// <summary>
/// 水与满熔岩接触反应生成黑曜石时解锁。
/// </summary>
[CreateAssetMenu(
    fileName = "LavaWaterObsidianAchievementUnlockCondition",
    menuName = "Tetris/水熔岩成黑曜石解锁条件",
    order = 16)]
public class LavaWaterObsidianAchievementUnlockCondition : AchievementUnlockCondition
{
    public override string GetSummary() => "水与满熔岩反应生成黑曜石";

    public override void OnLavaWaterObsidianCreated(AchievementSystem system)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || system.IsUnlocked(def))
            return;

        system.TryUnlock(def);
    }
}
