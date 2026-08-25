using UnityEngine;

/// <summary>
/// 红石灯被激活达到指定次数时解锁。
/// </summary>
[CreateAssetMenu(
    fileName = "RedstoneLampAchievementUnlockCondition",
    menuName = "Tetris/红石灯解锁条件",
    order = 6)]
public class RedstoneLampAchievementUnlockCondition : AchievementUnlockCondition
{
    [ChineseLabel("需要激活次数")]
    [SerializeField, Min(1)] private int requiredActivationCount = 1;

    public int RequiredActivationCount => requiredActivationCount;

    public override string GetSummary() =>
        requiredActivationCount <= 1
            ? "红石灯被激活时解锁"
            : $"红石灯被激活 ≥ {requiredActivationCount} 次";

    public override void OnRedstoneLampActivated(AchievementSystem system)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || system.IsUnlocked(def))
            return;

        if (AchievementStore.RedstoneLampActivationCount >= requiredActivationCount)
            system.TryUnlock(def);
    }
}
