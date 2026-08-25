using UnityEngine;

/// <summary>
/// 地狱传送门激活达到指定次数时解锁。
/// </summary>
[CreateAssetMenu(
    fileName = "NetherPortalAchievementUnlockCondition",
    menuName = "Tetris/地狱传送门解锁条件",
    order = 5)]
public class NetherPortalAchievementUnlockCondition : AchievementUnlockCondition
{
    [ChineseLabel("需要激活次数")]
    [SerializeField, Min(1)] private int requiredActivationCount = 1;

    public int RequiredActivationCount => requiredActivationCount;

    public override string GetSummary() =>
        requiredActivationCount <= 1
            ? "激活地狱传送门时解锁"
            : $"激活地狱传送门 ≥ {requiredActivationCount} 次";

    public override void OnNetherPortalActivated(AchievementSystem system)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || system.IsUnlocked(def))
            return;

        if (AchievementStore.NetherPortalActivationCount >= requiredActivationCount)
            system.TryUnlock(def);
    }
}
