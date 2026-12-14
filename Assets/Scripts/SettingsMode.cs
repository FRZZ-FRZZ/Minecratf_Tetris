using System;
using UnityEngine;

/// <summary>
/// 全局：是否处于设置界面。
/// </summary>
public static class SettingsMode
{
    public static bool IsOpen { get; private set; }

    /// <summary>正在从成就墙切到设置（同步关闭成就墙的中间态）。</summary>
    public static bool IsTransitioningFromAchievement { get; private set; }

    public static event Action<bool> Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsOpen = false;
        IsTransitioningFromAchievement = false;
        Changed = null;
    }

    public static void Toggle() => SetOpen(!IsOpen);

    public static void SetOpen(bool open)
    {
        if (IsOpen == open)
            return;

        if (open && LayoutEditMode.IsEditing)
            LayoutEditMode.SetEditing(false);

        if (open && AchievementViewMode.IsOpen)
        {
            IsTransitioningFromAchievement = true;
            AchievementViewMode.SetOpen(false);
            IsTransitioningFromAchievement = false;
        }

        IsOpen = open;
        if (!IsOpen && MoreSettingsMode.IsOpen)
            MoreSettingsMode.SetOpen(false);
        if (!IsOpen && VolumeSettingsMode.IsOpen)
            VolumeSettingsMode.SetOpen(false);
        Changed?.Invoke(IsOpen);
    }
}
