using System;
using UnityEngine;

/// <summary>
/// 全局：是否处于成就墙界面。
/// </summary>
public static class AchievementViewMode
{
    public static bool IsOpen { get; private set; }

    public static event Action<bool> Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsOpen = false;
        Changed = null;
    }

    public static void Toggle() => SetOpen(!IsOpen);

    public static void SetOpen(bool open)
    {
        if (IsOpen == open)
            return;

        if (open && LayoutEditMode.IsEditing)
            LayoutEditMode.SetEditing(false);

        if (open && SettingsMode.IsOpen)
            SettingsMode.SetOpen(false);

        IsOpen = open;
        Changed?.Invoke(IsOpen);
    }
}
