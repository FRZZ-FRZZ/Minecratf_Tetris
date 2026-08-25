using UnityEngine;

/// <summary>
/// 手动解锁：仅通过脚本调用 TryUnlock 或测试按键解锁。
/// </summary>
public class ManualAchievementUnlockCondition : AchievementUnlockCondition
{
    public override string GetSummary() => "手动解锁（测试或脚本调用）";
}
