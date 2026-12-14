using System;
using UnityEngine;

/// <summary>
/// 全局：是否处于音量设置界面（设置子页；不关闭 SettingsMode）。
/// </summary>
public static class VolumeSettingsMode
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

        // 音量页挂在设置 Option 下：打开时确保处于设置态
        if (open && !SettingsMode.IsOpen)
            SettingsMode.SetOpen(true);

        if (open && MoreSettingsMode.IsOpen)
        {
            SettingsSubPageSwitch.SuppressCameraClosePan = true;
            MoreSettingsMode.SetOpen(false);
            SettingsSubPageSwitch.SuppressCameraClosePan = false;
        }

        // 开/关都需有平移组件，否则返回设置时 X 无法归位
        VolumeSettingsCameraPan.EnsureInScene();

        IsOpen = open;
        Changed?.Invoke(IsOpen);
    }
}
