using System;
using UnityEngine;

/// <summary>
/// 全局：是否处于「编辑按键位置」模式。
/// </summary>
public static class LayoutEditMode
{
    public static bool IsEditing { get; private set; }

    /// <summary>OreUI 贴图是否可见（切换后保持并写入本地存档；碰撞不受影响）。</summary>
    public static bool IsOreuiVisible { get; private set; } = true;

    public static event Action<bool> Changed;

    public static event Action<bool> OreuiVisibilityChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsEditing = false;
        IsOreuiVisible = LayoutPositionStore.LoadOreuiVisible(true);
        Changed = null;
        OreuiVisibilityChanged = null;
    }

    public static void Toggle() => SetEditing(!IsEditing);

    public static void ToggleOreuiVisible()
    {
        if (!IsEditing)
            return;
        SetOreuiVisible(!IsOreuiVisible);
    }

    public static void SetOreuiVisible(bool visible)
    {
        if (IsOreuiVisible == visible)
            return;
        IsOreuiVisible = visible;
        LayoutPositionStore.SaveOreuiVisible(visible);
        OreuiVisibilityChanged?.Invoke(IsOreuiVisible);
    }

    public static void SetEditing(bool editing)
    {
        if (IsEditing == editing)
            return;

        if (editing && SettingsMode.IsOpen)
            SettingsMode.SetOpen(false);

        if (editing && AchievementViewMode.IsOpen)
            AchievementViewMode.SetOpen(false);

        IsEditing = editing;
        Changed?.Invoke(IsEditing);
    }
}
