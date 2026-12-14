using System.Collections;
using UnityEngine;

/// <summary>
/// 进入/退出更多设置时，将摄像机平移到 MoreSettingsPanel（X + Y），使其落在画面中心附近。
/// 不调用 <see cref="UiCameraPanState.BeginPan"/>，以免与设置/成就墙的 Y 平移互相取消。
/// </summary>
[AddComponentMenu("Tetris/More Settings Camera Pan")]
public class MoreSettingsCameraPan : MonoBehaviour
{
    [Header("摄像机")]
    [ChineseLabel("目标摄像机")]
    [SerializeField] private Camera targetCamera;

    [Header("位移")]
    [ChineseLabel("更多设置面板")]
    [Tooltip("为空则按名称 MoreSettingsPanel 自动查找；打开时摄像机对齐到该面板世界坐标")]
    [SerializeField] private Transform moreSettingsPanel;

    [ChineseLabel("跟随面板Y")]
    [Tooltip("开启后摄像机 Y 对齐面板世界 Y（改面板高度会跟着走）")]
    [SerializeField] private bool followPanelY = true;

    [ChineseLabel("居中额外X偏移")]
    [Tooltip("在面板对齐后的微调（正=摄像机再往右）")]
    [SerializeField] private float centerExtraOffsetX;

    [ChineseLabel("居中额外Y偏移")]
    [Tooltip("在面板对齐后的微调（正=摄像机再往上）")]
    [SerializeField] private float centerExtraOffsetY;

    [ChineseLabel("过渡时长(秒)")]
    [SerializeField, Min(0.01f)] private float duration = 0.35f;

    [ChineseLabel("过渡曲线")]
    [SerializeField] private AnimationCurve panCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    private Transform _cameraTransform;
    private Coroutine _playing;
    private int _panId;
    private float _returnY;
    private bool _hasReturnY;

    /// <summary>场景未挂载时自动创建，避免点了更多设置却无组件监听。</summary>
    public static MoreSettingsCameraPan EnsureInScene(Camera preferredCamera = null)
    {
        var existing = Object.FindObjectOfType<MoreSettingsCameraPan>();
        if (existing != null)
        {
            if (preferredCamera != null && existing.targetCamera == null)
                existing.targetCamera = preferredCamera;
            existing.EnsureCamera();
            existing.EnsureMoreSettingsPanel();
            return existing;
        }

        var settingsPan = Object.FindObjectOfType<SettingsCameraPan>();
        GameObject host = settingsPan != null
            ? settingsPan.gameObject
            : new GameObject("MoreSettingsCameraPan");

        var pan = host.GetComponent<MoreSettingsCameraPan>();
        if (pan == null)
            pan = host.AddComponent<MoreSettingsCameraPan>();

        if (pan.targetCamera == null)
        {
            pan.targetCamera = preferredCamera != null
                ? preferredCamera
                : Camera.main;
        }

        pan.EnsureCamera();
        pan.EnsureMoreSettingsPanel();
        return pan;
    }

    public static void CancelActive()
    {
        var existing = Object.FindObjectOfType<MoreSettingsCameraPan>();
        if (existing != null)
            existing.CancelPan();
    }

    private void OnEnable()
    {
        MoreSettingsMode.Changed += OnMoreSettingsModeChanged;
        if (MoreSettingsMode.IsOpen)
            OnMoreSettingsModeChanged(true);
    }

    private void OnDisable()
    {
        MoreSettingsMode.Changed -= OnMoreSettingsModeChanged;
        CancelPan();
        if (UiCameraPanState.HasGameplayRestX)
            ApplyCameraXY(UiCameraPanState.GameplayRestX, ResolveCloseY());
        _hasReturnY = false;
    }

    private void Awake()
    {
        if (!EnsureCamera())
            return;

        EnsureMoreSettingsPanel();
        UiCameraPanState.EnsureGameplayRest(targetCamera);
    }

    private void OnMoreSettingsModeChanged(bool open)
    {
        if (!EnsureCamera())
            return;

        UiCameraPanState.EnsureGameplayRest(targetCamera);

        if (!open)
        {
            if (SettingsSubPageSwitch.SuppressCameraClosePan || VolumeSettingsMode.IsOpen)
            {
                CancelPan();
                return;
            }

            StartPan(UiCameraPanState.GameplayRestX, ResolveCloseY());
            _hasReturnY = false;
            return;
        }

        _returnY = _cameraTransform.position.y;
        _hasReturnY = true;
        ComputePanelCenteredCamera(out float targetX, out float targetY);
        StartPan(targetX, targetY);
    }

    private float ResolveCloseY()
    {
        if (_hasReturnY)
            return _returnY;
        if (_cameraTransform != null)
            return _cameraTransform.position.y;
        return UiCameraPanState.GameplayRestY;
    }

    private void ComputePanelCenteredCamera(out float targetX, out float targetY)
    {
        EnsureMoreSettingsPanel();
        if (moreSettingsPanel == null)
        {
            Debug.LogWarning("[MoreSettingsCameraPan] 未找到 MoreSettingsPanel，摄像机保持当前位置。", this);
            targetX = UiCameraPanState.GameplayRestX;
            targetY = _cameraTransform != null ? _cameraTransform.position.y : UiCameraPanState.GameplayRestY;
            return;
        }

        targetX = moreSettingsPanel.position.x + centerExtraOffsetX;
        targetY = followPanelY
            ? moreSettingsPanel.position.y + centerExtraOffsetY
            : (_cameraTransform != null ? _cameraTransform.position.y : UiCameraPanState.GameplayRestY);
    }

    private void StartPan(float targetX, float targetY)
    {
        _panId++;
        int id = _panId;
        if (_playing != null)
            StopCoroutine(_playing);
        _playing = StartCoroutine(PanRoutine(id, targetX, targetY));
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

    private IEnumerator PanRoutine(int id, float targetX, float targetY)
    {
        float startX = _cameraTransform.position.x;
        float startY = _cameraTransform.position.y;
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

            ApplyCameraXY(
                Mathf.Lerp(startX, targetX, u),
                Mathf.Lerp(startY, targetY, u));
            yield return null;
        }

        if (id != _panId)
            yield break;

        ApplyCameraXY(targetX, targetY);
        _playing = null;
    }

    public float PanDuration => duration;

    private void ApplyCameraXY(float x, float y)
    {
        if (_cameraTransform == null)
            return;

        Vector3 p = _cameraTransform.position;
        p.x = x;
        p.y = y;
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

    private void EnsureMoreSettingsPanel()
    {
        if (moreSettingsPanel != null)
            return;

        MoreSettingsPanelElement element = Object.FindObjectOfType<MoreSettingsPanelElement>();
        if (element != null)
        {
            moreSettingsPanel = element.transform;
            return;
        }

        GameObject go = GameObject.Find("MoreSettingsPanel");
        if (go != null)
            moreSettingsPanel = go.transform;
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
