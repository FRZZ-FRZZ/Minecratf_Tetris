using UnityEngine;

/// <summary>
/// TNT 爆炸达到指定次数时解锁。
/// </summary>
[CreateAssetMenu(
    fileName = "TntExplosionAchievementUnlockCondition",
    menuName = "Tetris/TNT爆炸解锁条件",
    order = 4)]
public class TntExplosionAchievementUnlockCondition : AchievementUnlockCondition
{
    [ChineseLabel("需要爆炸次数")]
    [SerializeField, Min(1)] private int requiredExplosionCount = 1;

    public int RequiredExplosionCount => requiredExplosionCount;

    public override string GetSummary() =>
        requiredExplosionCount <= 1
            ? "TNT 爆炸时解锁"
            : $"TNT 爆炸 ≥ {requiredExplosionCount} 次";

    public override void OnTntExploded(AchievementSystem system)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || system.IsUnlocked(def))
            return;

        if (AchievementStore.TntExplosionCount >= requiredExplosionCount)
            system.TryUnlock(def);
    }
}
