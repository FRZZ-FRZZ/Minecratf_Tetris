using UnityEngine;

/// <summary>天气成就种类：持续指定天气若干秒后解锁。</summary>
public enum WeatherAchievementKind
{
    [InspectorName("下雨（含雷暴）")] Rain = 0,
    [InspectorName("下雪")] Snow = 1,
}

/// <summary>
/// 切换到对应天气并持续指定秒数后解锁。
/// 下雨成就在纯雨与雷暴期间均累计。
/// </summary>
[CreateAssetMenu(
    fileName = "WeatherHoldAchievementUnlockCondition",
    menuName = "Tetris/天气持续解锁条件",
    order = 11)]
public class WeatherHoldAchievementUnlockCondition : AchievementUnlockCondition
{
    [ChineseLabel("天气种类")]
    [SerializeField] private WeatherAchievementKind weatherKind = WeatherAchievementKind.Rain;

    [ChineseLabel("持续秒数")]
    [SerializeField, Min(0.1f)] private float holdSeconds = 10f;

    public WeatherAchievementKind WeatherKind => weatherKind;

    public float HoldSeconds => holdSeconds;

    public override string GetSummary()
    {
        string name = weatherKind == WeatherAchievementKind.Snow ? "下雪" : "下雨（含雷暴）";
        return $"切换到{name}并持续 ≥ {holdSeconds:0.#} 秒";
    }

    public override void OnWeatherHoldTick(
        AchievementSystem system,
        float rainHoldSeconds,
        float snowHoldSeconds)
    {
        AchievementDefinition def = Achievement;
        if (system == null || def == null || system.IsUnlocked(def))
            return;

        float elapsed = weatherKind == WeatherAchievementKind.Snow
            ? snowHoldSeconds
            : rainHoldSeconds;

        if (elapsed >= Mathf.Max(0.1f, holdSeconds))
            system.TryUnlock(def);
    }
}

/// <summary>成就专用：雨/雪连续开启累计秒数（切走清零，不存档）。</summary>
public static class WeatherAchievementHoldTracker
{
    private static float _rainHold;
    private static float _snowHold;

    public static void Clear()
    {
        _rainHold = 0f;
        _snowHold = 0f;
    }

    public static void Tick(bool rainActive, bool snowActive, float deltaSeconds)
    {
        float dt = Mathf.Max(0f, deltaSeconds);

        if (rainActive)
            _rainHold += dt;
        else
            _rainHold = 0f;

        if (snowActive)
            _snowHold += dt;
        else
            _snowHold = 0f;
    }

    public static float RainHoldSeconds => _rainHold;
    public static float SnowHoldSeconds => _snowHold;
}
