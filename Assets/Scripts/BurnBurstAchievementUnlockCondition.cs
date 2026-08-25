using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 在指定时间窗口内累计足够次数的可燃方块着火时解锁（含已烧毁的格，仅成就统计）。
/// </summary>
[CreateAssetMenu(
    fileName = "BurnBurstAchievementUnlockCondition",
    menuName = "Tetris/燃烧爆发解锁条件",
    order = 7)]
public class BurnBurstAchievementUnlockCondition : AchievementUnlockCondition
{
    [ChineseLabel("时间窗口（秒）")]
    [SerializeField, Min(0.1f)] private float windowSeconds = 10f;

    [ChineseLabel("需要着火次数")]
    [SerializeField, Min(1)] private int requiredIgnitionCount = 8;

    public float WindowSeconds => windowSeconds;

    public int RequiredIgnitionCount => requiredIgnitionCount;

    public override string GetSummary() =>
        $"{windowSeconds:0.#} 秒内累计着火 ≥ {requiredIgnitionCount} 次";

    public override void OnBlocksIgnited(AchievementSystem system, int ignitedCount)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || ignitedCount <= 0 || system.IsUnlocked(def))
            return;

        int total = AchievementIgnitionTracker.AddAndCountInWindow(ignitedCount, windowSeconds);
        if (total >= requiredIgnitionCount)
            system.TryUnlock(def);
    }
}

/// <summary>成就专用：滑动时间窗口内累计着火次数（已烧毁的格仍计入，不存档）。</summary>
public static class AchievementIgnitionTracker
{
    private static readonly List<float> IgnitionTimes = new List<float>(64);

    public static int AddAndCountInWindow(int newIgnitions, float windowSeconds)
    {
        if (newIgnitions <= 0)
            return CountInWindow(windowSeconds);

        float now = Time.time;
        float window = Mathf.Max(0.1f, windowSeconds);
        PruneOlderThan(now - window);

        for (int i = 0; i < newIgnitions; i++)
            IgnitionTimes.Add(now);

        return IgnitionTimes.Count;
    }

    public static int CountInWindow(float windowSeconds)
    {
        PruneOlderThan(Time.time - Mathf.Max(0.1f, windowSeconds));
        return IgnitionTimes.Count;
    }

    public static void Clear() => IgnitionTimes.Clear();

    private static void PruneOlderThan(float cutoff)
    {
        int removeCount = 0;
        for (int i = 0; i < IgnitionTimes.Count; i++)
        {
            if (IgnitionTimes[i] >= cutoff)
                break;
            removeCount++;
        }

        if (removeCount <= 0)
            return;

        IgnitionTimes.RemoveRange(0, removeCount);
    }
}
