using System;
using UnityEngine;

/// <summary>
/// 全局：是否处于「更多设置」界面（设置子页；不关闭 SettingsMode）。
/// 与音量设置互斥。
/// </summary>
public static class MoreSettingsMode
{
    public static bool IsOpen { get; private set; }

    public static event Action<bool> Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsOpen = false;
        Changed = null;
        SettingsSubPageSwitch.SuppressCameraClosePan = false;
    }

    public static void Toggle() => SetOpen(!IsOpen);

    public static void SetOpen(bool open)
    {
        if (IsOpen == open)
            return;

        if (open && LayoutEditMode.IsEditing)
            LayoutEditMode.SetEditing(false);

        if (open && !SettingsMode.IsOpen)
            SettingsMode.SetOpen(true);

        if (open && VolumeSettingsMode.IsOpen)
        {
            SettingsSubPageSwitch.SuppressCameraClosePan = true;
            VolumeSettingsMode.SetOpen(false);
            SettingsSubPageSwitch.SuppressCameraClosePan = false;
        }

        MoreSettingsCameraPan.EnsureInScene();

        IsOpen = open;
        Changed?.Invoke(IsOpen);
    }
}

/// <summary>
/// 音量 / 更多设置互相顶替时，关闭方不把摄像机 X 拉回休息位，由打开方继续平移。
/// </summary>
public static class SettingsSubPageSwitch
{
    public static bool SuppressCameraClosePan { get; set; }
}
