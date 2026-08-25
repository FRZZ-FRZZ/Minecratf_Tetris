using UnityEngine;

/// <summary>
/// 显示帧率设置（与流体/逻辑模拟频率分离）。
/// </summary>
[AddComponentMenu("Tetris/Game Display Lock")]
public class GameDisplayLock : MonoBehaviour
{
    [Header("显示帧率")]
    [ChineseLabel("启用显示帧率设置")]
    [SerializeField] private bool applyDisplayFrameRate = true;

    [ChineseLabel("不限显示帧率")]
    [SerializeField] private bool uncappedFrameRate;

    [ChineseLabel("目标帧率(0=屏幕刷新)")]
    [SerializeField, Min(0)] private int targetFrameRate;

    private void Awake()
    {
        if (applyDisplayFrameRate)
            ApplyDisplayFrameRate(targetFrameRate, uncappedFrameRate);
    }

    /// <summary>
    /// 设置画面渲染帧率。uncapped 为 true 时不限帧；否则 targetFps≤0 时跟随屏幕刷新率（不再强制至少 60）。
    /// </summary>
    public static void ApplyDisplayFrameRate(int targetFps = 0, bool uncapped = false)
    {
        QualitySettings.vSyncCount = 0;

        if (uncapped)
        {
            Application.targetFrameRate = -1;
            return;
        }

        int fps = targetFps;
        if (fps <= 0)
        {
#if UNITY_2022_2_OR_NEWER
            var refresh = Screen.currentResolution.refreshRateRatio;
            double hz = refresh.denominator != 0
                ? refresh.numerator / (double)refresh.denominator
                : 60.0;
            fps = Mathf.Max(1, Mathf.RoundToInt((float)hz));
#else
#pragma warning disable CS0618
            fps = Mathf.Max(1, Screen.currentResolution.refreshRate);
#pragma warning restore CS0618
#endif
        }

        Application.targetFrameRate = fps;
    }

    /// <summary>兼容旧调用。</summary>
    public static void ApplyHighFrameRate(int targetFps = 0) =>
        ApplyDisplayFrameRate(targetFps, uncapped: false);
}
