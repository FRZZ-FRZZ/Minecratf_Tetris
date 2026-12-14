using System;
using UnityEngine;

/// <summary>
/// 设置 / 成就墙 / 音量设置等 UI 态共用的摄像机静止位置（Gameplay 基准），避免切换态时互相覆盖归位目标。
/// </summary>
public static class UiCameraPanState
{
    public static float GameplayRestY { get; private set; }
    public static float GameplayRestX { get; private set; }
    public static bool HasGameplayRestY { get; private set; }
    public static bool HasGameplayRestX { get; private set; }
    public static int PanGeneration { get; private set; }

    /// <summary>当前一代 UI 摄像机平移正常结束时触发（被取消的不触发）。</summary>
    public static event Action PanCompleted;

    public static void EnsureGameplayRest(Camera camera)
    {
        if (camera == null)
            return;

        if (!HasGameplayRestY)
        {
            GameplayRestY = camera.transform.position.y;
            HasGameplayRestY = true;
        }

        if (!HasGameplayRestX)
        {
            GameplayRestX = camera.transform.position.x;
            HasGameplayRestX = true;
        }
    }

    /// <summary>开始新的 UI 摄像机平移，并取消其它 UI 态未完成的平移。</summary>
    public static int BeginPan()
    {
        PanGeneration++;
        return PanGeneration;
    }

    public static bool IsCancelled(int panId) => panId != PanGeneration;

    public static void NotifyPanCompleted(int panId)
    {
        if (IsCancelled(panId))
            return;

        PanCompleted?.Invoke();
    }

    /// <summary>无平移可播时（例如未找到摄像机）立即通知完成。</summary>
    public static void NotifyPanCompletedImmediate()
    {
        PanGeneration++;
        PanCompleted?.Invoke();
    }

    public static void SnapGameplayRest(Camera camera)
    {
        if (camera == null)
            return;

        GameplayRestY = camera.transform.position.y;
        GameplayRestX = camera.transform.position.x;
        HasGameplayRestY = true;
        HasGameplayRestX = true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        GameplayRestY = 0f;
        GameplayRestX = 0f;
        HasGameplayRestY = false;
        HasGameplayRestX = false;
        PanGeneration = 0;
        PanCompleted = null;
    }
}
