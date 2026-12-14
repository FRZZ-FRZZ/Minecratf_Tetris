using UnityEngine;

/// <summary>
/// 挂在音量页控件上：仅音量设置打开时可点。
/// Icon 长按时长以本组件为准，会下发到各行 VolumeIconHoldAdjust。
/// </summary>
[AddComponentMenu("Tetris/Volume Panel Element")]
public class VolumePanelElement : MonoBehaviour
{
    [Header("碰撞")]
    [ChineseLabel("碰撞体列表")]
    [SerializeField] private Collider[] colliders3D;

    [ChineseLabel("2D碰撞体列表")]
    [SerializeField] private Collider2D[] colliders2D;

    [Header("Icon 长按调音")]
    [ChineseLabel("升到最大所需秒数")]
    [SerializeField, Min(0.05f)] private float iconSecondsToMax = 2f;

    [ChineseLabel("变黑全覆盖秒数")]
    [Tooltip("长按多久后 Icon 黑色蒙版涨满；与升到最大所需秒数独立。只改这里，不要改各 Icon 上的同名字段。")]
    [SerializeField, Min(0.05f)] private float iconChargeBlackFullSeconds = 2f;

    [ChineseLabel("Icon调试日志")]
    [SerializeField] private bool iconDebugLog = true;

    public float IconSecondsToMax => Mathf.Max(0.05f, iconSecondsToMax);
    public float IconChargeBlackFullSeconds => Mathf.Max(0.05f, iconChargeBlackFullSeconds);
    public bool IconDebugLog => iconDebugLog;

    private void Awake()
    {
        PushIconHoldSettings("Awake");
        RecaptureColliders();
        Refresh(VolumeSettingsMode.IsOpen);
    }

    private void OnEnable()
    {
        VolumeSettingsMode.Changed += Refresh;
        PushIconHoldSettings("OnEnable");
        RecaptureColliders();
        Refresh(VolumeSettingsMode.IsOpen);
    }

    private void OnDisable()
    {
        VolumeSettingsMode.Changed -= Refresh;
    }

    /// <summary>把面板上的时长/调试开关下发到三行 Icon。</summary>
    public void PushIconHoldSettings(string reason = null)
    {
        if (iconDebugLog)
        {
            Debug.Log(
                $"[VolumePanel] 下发Icon设置{(string.IsNullOrEmpty(reason) ? "" : $"({reason})")} | " +
                $"升满={IconSecondsToMax:F2}s | 变黑={IconChargeBlackFullSeconds:F2}s | debug={iconDebugLog}",
                this);
        }

        VolumeIconHoldAdjust.EnsureUnder(
            transform,
            IconSecondsToMax,
            IconChargeBlackFullSeconds,
            iconDebugLog);
    }

    private void Refresh(bool open)
    {
        SetCollidersEnabled(open);
        if (open)
            PushIconHoldSettings("VolumeOpen");
    }

    private void SetCollidersEnabled(bool enabled)
    {
        if (colliders3D != null)
        {
            for (int i = 0; i < colliders3D.Length; i++)
            {
                if (colliders3D[i] != null)
                    colliders3D[i].enabled = enabled;
            }
        }

        if (colliders2D != null)
        {
            for (int i = 0; i < colliders2D.Length; i++)
            {
                if (colliders2D[i] != null)
                    colliders2D[i].enabled = enabled;
            }
        }
    }

    private void RecaptureColliders()
    {
        colliders3D = GetComponentsInChildren<Collider>(true);
        colliders2D = GetComponentsInChildren<Collider2D>(true);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        iconSecondsToMax = Mathf.Max(0.05f, iconSecondsToMax);
        iconChargeBlackFullSeconds = Mathf.Max(0.05f, iconChargeBlackFullSeconds);
        if (colliders3D == null || colliders3D.Length == 0)
            colliders3D = GetComponentsInChildren<Collider>(true);
        if (colliders2D == null || colliders2D.Length == 0)
            colliders2D = GetComponentsInChildren<Collider2D>(true);

        // 禁止在 OnValidate 里 AddComponent / EnsureUnder（会触发 SendMessage 报错）
        // Play 中改参数：下次按下 Icon 时 SyncSettingsFromPanel 会拉最新值
    }
#endif
}
