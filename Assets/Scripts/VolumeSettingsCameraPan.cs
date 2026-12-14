using System.Collections;
using UnityEngine;

/// <summary>
/// 进入/退出音量设置时，将摄像机沿 X 轴平移，使 VolumePanel 在画面水平居中。
/// X 平移独立于设置/成就墙的 Y 平移，不调用 <see cref="UiCameraPanState.BeginPan"/>，以免互相取消。
/// </summary>
[AddComponentMenu("Tetris/Volume Settings Camera Pan")]
public class VolumeSettingsCameraPan : MonoBehaviour
{
    [Header("摄像机")]
    [ChineseLabel("目标摄像机")]
    [SerializeField] private Camera targetCamera;

    [Header("位移")]
    [ChineseLabel("音量面板")]
    [Tooltip("为空则按名称 VolumePanel 自动查找；打开音量时摄像机 X 对齐到该面板世界坐标 X")]
    [SerializeField] private Transform volumePanel;

    [ChineseLabel("居中额外X偏移")]
    [Tooltip("在面板对齐后的微调（正=摄像机再往右）")]
    [SerializeField] private float centerExtraOffsetX;

    [ChineseLabel("过渡时长(秒)")]
    [SerializeField, Min(0.01f)] private float duration = 0.35f;

    [ChineseLabel("过渡曲线")]
    [SerializeField] private AnimationCurve panCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    private Transform _cameraTransform;
    private Coroutine _playing;
    private int _panId;

    /// <summary>场景未挂载时自动创建，避免点了音量却无组件监听。</summary>
    public static VolumeSettingsCameraPan EnsureInScene(Camera preferredCamera = null)
    {
        var existing = Object.FindObjectOfType<VolumeSettingsCameraPan>();
        if (existing != null)
        {
            if (preferredCamera != null && existing.targetCamera == null)
                existing.targetCamera = preferredCamera;
            existing.EnsureCamera();
            existing.EnsureVolumePanel();
            return existing;
        }

        var settingsPan = Object.FindObjectOfType<SettingsCameraPan>();
        GameObject host = settingsPan != null
            ? settingsPan.gameObject
            : new GameObject("VolumeSettingsCameraPan");

        var pan = host.GetComponent<VolumeSettingsCameraPan>();
        if (pan == null)
            pan = host.AddComponent<VolumeSettingsCameraPan>();

        if (pan.targetCamera == null)
        {
            pan.targetCamera = preferredCamera != null
                ? preferredCamera
                : Camera.main;
        }

        pan.EnsureCamera();
        pan.EnsureVolumePanel();
        return pan;
    }

    private void OnEnable()
    {
        VolumeSettingsMode.Changed += OnVolumeSettingsModeChanged;
        if (VolumeSettingsMode.IsOpen)
            OnVolumeSettingsModeChanged(true);
    }

    private void OnDisable()
    {
        VolumeSettingsMode.Changed -= OnVolumeSettingsModeChanged;
        CancelPan();
        if (UiCameraPanState.HasGameplayRestX)
            ApplyCameraX(UiCameraPanState.GameplayRestX);
    }

    private void Awake()
    {
        if (!EnsureCamera())
            return;

        EnsureVolumePanel();
        UiCameraPanState.EnsureGameplayRest(targetCamera);
    }

    public static void CancelActive()
    {
        var existing = Object.FindObjectOfType<VolumeSettingsCameraPan>();
        if (existing != null)
            existing.CancelPan();
    }

    private void OnVolumeSettingsModeChanged(bool open)
    {
        if (!EnsureCamera())
            return;

        UiCameraPanState.EnsureGameplayRest(targetCamera);

        if (!open)
        {
            if (SettingsSubPageSwitch.SuppressCameraClosePan || MoreSettingsMode.IsOpen)
            {
                CancelPan();
                return;
            }

            StartPan(UiCameraPanState.GameplayRestX);
            return;
        }

        StartPan(ComputeVolumeCenteredCameraX());
    }

    /// <summary>使 VolumePanel 落在摄像机画面水平中心时的摄像机 X。</summary>
    private float ComputeVolumeCenteredCameraX()
    {
        EnsureVolumePanel();
        if (volumePanel == null)
        {
            Debug.LogWarning("[VolumeSettingsCameraPan] 未找到 VolumePanel，摄像机 X 保持游戏态。", this);
            return UiCameraPanState.GameplayRestX;
        }

        return volumePanel.position.x + centerExtraOffsetX;
    }

    private void StartPan(float targetX)
    {
        _panId++;
        int id = _panId;
        if (_playing != null)
            StopCoroutine(_playing);
        _playing = StartCoroutine(PanRoutine(id, targetX));
    }

    private void CancelPan()
    {
        _panId++;
        if (_playing != null)
        {
            StopCoroutine(_playing);
            _playing = null;
        }
    }

    private IEnumerator PanRoutine(int id, float targetX)
    {
        float startX = _cameraTransform.position.x;
        float elapsed = 0f;
        float dur = Mathf.Max(0.01f, duration);

        while (elapsed < dur)
        {
            if (id != _panId)
                yield break;

            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / dur);
            if (panCurve != null && panCurve.length > 0)
                u = panCurve.Evaluate(u);

            ApplyCameraX(Mathf.Lerp(startX, targetX, u));
            yield return null;
        }

        if (id != _panId)
            yield break;

        ApplyCameraX(targetX);
        _playing = null;
    }

    public float PanDuration => duration;

    private void ApplyCameraX(float x)
    {
        if (_cameraTransform == null)
            return;

        Vector3 p = _cameraTransform.position;
        p.x = x;
        _cameraTransform.position = p;
    }

    private bool EnsureCamera()
    {
        if (_cameraTransform != null)
            return true;

        if (targetCamera == null)
            targetCamera = Camera.main;
        if (targetCamera == null)
            return false;

        _cameraTransform = targetCamera.transform;
        return true;
    }

    private void EnsureVolumePanel()
    {
        if (volumePanel != null)
            return;

        VolumePanelElement element = Object.FindObjectOfType<VolumePanelElement>();
        if (element != null)
        {
            volumePanel = element.transform;
            return;
        }

        GameObject go = GameObject.Find("VolumePanel");
        if (go != null)
            volumePanel = go.transform;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        duration = Mathf.Max(0.01f, duration);
        if (panCurve == null || panCurve.length == 0)
            panCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    }
#endif
}
