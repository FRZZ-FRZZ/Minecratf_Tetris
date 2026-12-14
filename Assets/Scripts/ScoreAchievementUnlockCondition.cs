using UnityEngine;

/// <summary>
/// 分数达到指定值时解锁。
/// 本局得分或历史最高分达标均可解锁。
/// </summary>
public class ScoreAchievementUnlockCondition : AchievementUnlockCondition
{
    [ChineseLabel("需要分数")]
    [SerializeField, Min(1)] private int requiredScore = 1000;

    [ChineseLabel("跟随历史最高分")]
    [SerializeField] private bool followHistoricalHighScore;

    public int RequiredScore => requiredScore;

    /// <summary>成就墙/弹出描述用；跟随历史最高时取 max(底线, 历史最高)。</summary>
    public int ResolveDisplayScore() =>
        followHistoricalHighScore
            ? Mathf.Max(requiredScore, ScoreHistoryStore.HighScore)
            : requiredScore;

    public override string GetSummary()
    {
        if (!followHistoricalHighScore)
            return $"分数/历史最高 ≥ {requiredScore}";

        int displayTarget = ResolveDisplayScore();
        return $"解锁：分数/历史最高 ≥ {requiredScore}；描述随历史最高（当前 {displayTarget}）";
    }

    /// <summary>跟随历史最高分时返回动态描述，否则返回 null。</summary>
    public string GetDynamicDescription()
    {
        if (!followHistoricalHighScore)
            return null;

        return $"历史最高得分 {ResolveDisplayScore()} !!!";
    }

    public override void OnScoreChanged(AchievementSystem system, int score)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || system.IsUnlocked(def))
            return;

        if (system.DebugUnlockEventsEnabled)
        {
            Debug.Log(
                $"[AchievementUnlock][Score] id={def.Id} score={score}/{requiredScore}",
                system);
        }

        if (score >= requiredScore)
            system.TryUnlock(def);
    }
}
