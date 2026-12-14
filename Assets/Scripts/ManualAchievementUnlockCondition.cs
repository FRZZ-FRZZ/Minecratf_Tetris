using UnityEngine;

/// <summary>
/// 手动解锁：无对局内自动触发；可通过调试键 / 改存档 txt / 脚本调用解锁。
/// </summary>
public class ManualAchievementUnlockCondition : AchievementUnlockCondition
{
    public override string GetSummary() => "无对局入口（调试键或修改存档）";
}
