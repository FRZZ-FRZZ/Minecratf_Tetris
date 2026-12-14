using UnityEngine;

/// <summary>
/// 手机短震动：锁定、开屏落地等冲击反馈。编辑器与非移动端无效果。
/// </summary>
public static class MobileHaptics
{
    /// <summary>短促一震。amplitude 为 Android 强度 1～255；iOS 走系统默认震动；其它平台无效果。</summary>
    public static void Pulse(int amplitude)
    {
        if (!MoreSettingsStore.Vibrate)
            return;
        if (!Application.isMobilePlatform)
            return;

#if UNITY_ANDROID && !UNITY_EDITOR
        // Android 用自定义强度振动；自定义实现失败则静默（Handheld 在部分平台的目标程序集里不存在）
        TryAndroidOneShot(milliseconds: 28, amplitude: Mathf.Clamp(amplitude, 1, 255));
#elif UNITY_IOS && !UNITY_EDITOR
        // iOS 无强度参数，走系统默认震动
        Handheld.Vibrate();
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static AndroidJavaObject _vibrator;
    private static int _sdkInt = -1;
    private static bool _resolved;

    private static bool TryAndroidOneShot(long milliseconds, int amplitude)
    {
        try
        {
            EnsureAndroidVibrator();
            if (_vibrator == null)
                return false;

            if (_sdkInt >= 26)
            {
                using (var vibrationEffectClass = new AndroidJavaClass("android.os.VibrationEffect"))
                using (var effect = vibrationEffectClass.CallStatic<AndroidJavaObject>(
                           "createOneShot", milliseconds, amplitude))
                {
                    _vibrator.Call("vibrate", effect);
                }
            }
            else
            {
                _vibrator.Call("vibrate", milliseconds);
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void EnsureAndroidVibrator()
    {
        if (_resolved)
            return;

        _resolved = true;
        using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
        using (var context = activity.Call<AndroidJavaObject>("getApplicationContext"))
        {
            _vibrator = context.Call<AndroidJavaObject>("getSystemService", "vibrator");
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                _sdkInt = version.GetStatic<int>("SDK_INT");
        }
    }
#endif
}
