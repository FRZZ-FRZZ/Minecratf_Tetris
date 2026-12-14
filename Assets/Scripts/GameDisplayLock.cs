using UnityEngine;

/// <summary>
/// 显示设置：帧率（不改 Screen 分辨率、不裁摄像机视口）。
/// </summary>
[AddComponentMenu("Tetris/Game Display Lock")]
[DefaultExecutionOrder(-200)]
public class GameDisplayLock : MonoBehaviour
{
    [Header("显示帧率")]
    [ChineseLabel("启用显示帧率设置")]
    [SerializeField] private bool applyDisplayFrameRate = true;

    [ChineseLabel("不限显示帧率")]
    [SerializeField] private bool uncappedFrameRate = true;

    [ChineseLabel("目标帧率(0=屏幕刷新)")]
    [SerializeField, Min(0)] private int targetFrameRate;

    private void Awake()
    {
        // 清除旧版 1920×1080 黑边适配留下的视口裁剪
        RestoreFullViewport();

        if (applyDisplayFrameRate)
            ApplyDisplayFrameRate(targetFrameRate, uncappedFrameRate);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus && applyDisplayFrameRate)
            ApplyDisplayFrameRate(targetFrameRate, uncappedFrameRate);
    }

    /// <summary>
    /// 双端显示帧率不封顶：关 VSync。
    /// PC 用 -1；手机上 -1 会被当成约 30FPS，因此改用足够大的目标值。
    /// </summary>
    public static void ApplyDisplayFrameRate(int targetFps = 0, bool uncapped = true)
    {
        QualitySettings.vSyncCount = 0;

#if UNITY_ANDROID || UNITY_IOS
        ApplyMobileQuality();
        Application.targetFrameRate = 1000;
#else
        Application.targetFrameRate = -1;
#endif
    }

    private static void ApplyMobileQuality()
    {
        QualitySettings.vSyncCount = 0;
        QualitySettings.antiAliasing = 0;
        QualitySettings.shadows = ShadowQuality.Disable;
        QualitySettings.pixelLightCount = 0;
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
        QualitySettings.softParticles = false;
        QualitySettings.realtimeReflectionProbes = false;
    }

    /// <summary>兼容旧调用。</summary>
    public static void ApplyHighFrameRate(int targetFps = 0) =>
        ApplyDisplayFrameRate(targetFps, uncapped: true);

    private static void RestoreFullViewport()
    {
        Camera cam = Camera.main;
        if (cam == null)
            return;

        var full = new Rect(0f, 0f, 1f, 1f);
        if (cam.rect != full)
            cam.rect = full;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (targetFrameRate < 0)
            targetFrameRate = 0;
    }
#endif
}
