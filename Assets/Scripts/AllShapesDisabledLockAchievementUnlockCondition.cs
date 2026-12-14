using UnityEngine;

/// <summary>
/// 更多设置里自定义形状库已禁用全部形状时，硬降解锁。
/// </summary>
[CreateAssetMenu(
    fileName = "AllShapesDisabledLockAchievementUnlockCondition",
    menuName = "Tetris/禁用全部形状后硬降解锁条件",
    order = 15)]
public class AllShapesDisabledLockAchievementUnlockCondition : AchievementUnlockCondition
{
    public override string GetSummary() => "自定义形状库禁用全部形状后硬降";

    public override void OnHardDropWithAllShapeLibrariesDisabled(AchievementSystem system)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || system.IsUnlocked(def))
            return;

        system.TryUnlock(def);
    }
}
