using UnityEngine;

/// <summary>
/// 成就注册表（可选）：用于集中查看；运行时以场景内 AchievementSystem 列表为准。
/// </summary>
public class AchievementRegistry : ScriptableObject
{
    [ChineseLabel("成就列表")]
    [SerializeField] private AchievementDefinition[] achievements;

    [ChineseLabel("解锁条件列表")]
    [SerializeField] private AchievementUnlockCondition[] unlockConditions;

    public AchievementDefinition[] Achievements => achievements;

    public AchievementUnlockCondition[] UnlockConditions => unlockConditions;
}
