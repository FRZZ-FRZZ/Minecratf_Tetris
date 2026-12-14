using UnityEngine;

/// <summary>
/// 开屏动画调试参数（ScriptableObject）。
/// 创建：Assets 右键 → Create → Tetris → 开屏调试参数
/// 拖到 SplashOpeningController 的「调试参数」槽。
/// </summary>
[CreateAssetMenu(
    fileName = "SplashOpeningDebugParams",
    menuName = "Tetris/开屏调试参数",
    order = 40)]
public class SplashOpeningDebugParams : ScriptableObject
{
    [Header("总开关")]
    [ChineseLabel("启用调试")]
    [SerializeField] private bool enableDebug;

    [Header("启动")]
    [ChineseLabel("启动时跳过开屏")]
    [Tooltip("直接进入游戏态并摄像机到位")]
    [SerializeField] private bool skipSplashOnStart;

    [Header("时长")]
    [ChineseLabel("覆盖占位时长")]
    [SerializeField] private bool overrideAnimSeconds;

    [ChineseLabel("调试占位时长(秒)")]
    [SerializeField, Min(0f)] private float debugAnimSeconds = 0.2f;

    [Header("摄像机")]
    [ChineseLabel("摄像机瞬间到位")]
    [Tooltip("结束开屏时不播平移，直接落到游戏位")]
    [SerializeField] private bool instantCameraSnap;

    [Header("快捷键")]
    [ChineseLabel("强制结束开屏键")]
    [SerializeField] private KeyCode forceFinishKey = KeyCode.F6;

    [ChineseLabel("重播开屏键")]
    [SerializeField] private KeyCode restartSplashKey = KeyCode.F7;

    public bool EnableDebug => enableDebug;
    public bool SkipSplashOnStart => enableDebug && skipSplashOnStart;
    public bool InstantCameraSnap => enableDebug && instantCameraSnap;

    public bool TryGetOverrideAnimSeconds(out float seconds)
    {
        seconds = debugAnimSeconds;
        return enableDebug && overrideAnimSeconds;
    }

    public KeyCode ForceFinishKey => enableDebug ? forceFinishKey : KeyCode.None;
    public KeyCode RestartSplashKey => enableDebug ? restartSplashKey : KeyCode.None;

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (debugAnimSeconds < 0f)
            debugAnimSeconds = 0f;
    }
#endif
}
