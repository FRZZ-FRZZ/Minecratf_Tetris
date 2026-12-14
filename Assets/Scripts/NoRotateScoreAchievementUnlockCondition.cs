using UnityEngine;

/// <summary>
/// 本局未旋转且分数达到阈值时解锁。
/// </summary>
[CreateAssetMenu(
    fileName = "NoRotateScoreAchievementUnlockCondition",
    menuName = "Tetris/无旋转达分解锁条件",
    order = 17)]
public class NoRotateScoreAchievementUnlockCondition : AchievementUnlockCondition
{
    [ChineseLabel("需要分数")]
    [SerializeField, Min(1)] private int requiredScore = 1000;

    public int RequiredScore => requiredScore;

    public override string GetSummary() =>
        $"本局 0 次旋转且分数 ≥ {requiredScore}";

    public override void OnScoreChanged(AchievementSystem system, int score)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || system.IsUnlocked(def))
            return;

        if (AchievementSystem.HasRotatedThisMatch)
            return;

        if (score >= requiredScore)
            system.TryUnlock(def);
    }
}
