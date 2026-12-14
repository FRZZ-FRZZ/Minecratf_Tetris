using UnityEngine;

/// <summary>
/// 铁砧一次下落（含硬降砸列）清除的方块数达到阈值时解锁。
/// </summary>
[CreateAssetMenu(
    fileName = "AnvilSmashAchievementUnlockCondition",
    menuName = "Tetris/铁砧砸穿解锁条件",
    order = 13)]
public class AnvilSmashAchievementUnlockCondition : AchievementUnlockCondition
{
    [ChineseLabel("需要清除方块数")]
    [SerializeField, Min(1)] private int requiredClearCount = 60;

    public int RequiredClearCount => requiredClearCount;

    public override string GetSummary() =>
        $"铁砧一次下落清除 ≥ {requiredClearCount} 个方块";

    public override void OnAnvilSmashFall(AchievementSystem system, int clearedCount)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || clearedCount <= 0 || system.IsUnlocked(def))
            return;

        if (clearedCount >= requiredClearCount)
            system.TryUnlock(def);
    }
}
