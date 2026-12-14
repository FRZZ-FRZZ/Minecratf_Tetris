using UnityEngine;

/// <summary>
/// 累计将方块锁定到棋盘达到指定次数时解锁。
/// </summary>
public class LockCountAchievementUnlockCondition : AchievementUnlockCondition
{
    [ChineseLabel("需要锁定次数")]
    [SerializeField, Min(1)] private int requiredLockCount = 100;

    public int RequiredLockCount => requiredLockCount;

    public override string GetSummary() => $"累计锁定 ≥ {requiredLockCount}";

    public override void OnPieceLocked(AchievementSystem system, PieceShape lockedShape)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || system.IsUnlocked(def))
            return;

        int locks = AchievementStore.PieceLockCount;
        if (system.DebugUnlockEventsEnabled)
        {
            Debug.Log(
                $"[AchievementUnlock][LockCount] id={def.Id} locks={locks}/{requiredLockCount}",
                system);
        }

        if (locks >= requiredLockCount)
            system.TryUnlock(def);
    }
}
