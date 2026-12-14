using UnityEngine;

/// <summary>
/// 场上存在处于「被硫方怪吞噬态」的史莱姆方块时解锁。
/// </summary>
[CreateAssetMenu(
    fileName = "SlimeDevouredAchievementUnlockCondition",
    menuName = "Tetris/史莱姆被吞噬解锁条件",
    order = 9)]
public class SlimeDevouredAchievementUnlockCondition : AchievementUnlockCondition
{
    public override string GetSummary() => "场上出现处于被吞噬态的史莱姆方块";

    public override void OnBoardCompositionChanged(AchievementSystem system, TetrisBoard board)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || board == null || system.IsUnlocked(def))
            return;

        if (!board.HasSlimeInDevourState())
            return;

        system.TryUnlock(def);
    }
}
