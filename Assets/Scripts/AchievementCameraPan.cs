using System.Collections;
using UnityEngine;

/// <summary>
/// 进入/退出成就墙时，将摄像机沿 Y 轴平移指定距离，以露出屏外成就墙区域。
/// </summary>
[AddComponentMenu("Tetris/Achievement Camera Pan")]
public class AchievementCameraPan : MonoBehaviour
{
    [Header("摄像机")]
    [ChineseLabel("目标摄像机")]
    [SerializeField] private Camera targetCamera;

    [ChineseLabel("成就墙视图")]
    [SerializeField] private AchievementWallView wallView;

    [Header("位移")]
    [ChineseLabel("过渡时长(秒)")]
    [SerializeField, Min(0.01f)] private float duration = 0.35f;

    [ChineseLabel("过渡曲线")]
    [SerializeField] private AnimationCurve panCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    private Transform _cameraTransform;
    private Coroutine _playing;
    private int _activePanId;

    private void OnEnable()
    {
        AchievementViewMode.Changed += OnAchievementViewModeChanged;
    }

    private void OnDisable()
    {
        AchievementViewMode.Changed -= OnAchievementViewModeChanged;
        CancelPan();
        if (UiCameraPanState.HasGameplayRestY)
            ApplyCameraY(UiCameraPanState.GameplayRestY);
    }

    private void Awake()
    {
        ResolveWallView();
        if (!EnsureCamera())
            return;

        UiCameraPanState.EnsureGameplayRest(targetCamera);
    }

    private void OnAchievementViewModeChanged(bool open)
    {
        if (!EnsureCamera())
            return;

        UiCameraPanState.EnsureGameplayRest(targetCamera);

        float restY = UiCameraPanState.GameplayRestY;
        float targetY = open ? restY + ResolvePanY() : restY;
        StartPan(targetY);
    }

    private float ResolvePanY()
    {
        ResolveWallView();
        return wallView != null ? wallView.AchievementPanY : 0f;
    }

    private void ResolveWallView()
    {
        if (wallView != null)
            return;

        wallView = GetComponentInParent<AchievementWallView>();
    }

    private void StartPan(float targetY)
    {
        _activePanId = UiCameraPanState.BeginPan();
        if (_playing != null)
            StopCoroutine(_playing);
        _playing = StartCoroutine(PanRoutine(_activePanId, targetY));
    }

    private void CancelPan()
    {
        UiCameraPanState.BeginPan();
        if (_playing != null)
        {
            StopCoroutine(_playing);
            _playing = null;
        }
    }

    private IEnumerator PanRoutine(int panId, float targetY)
    {
        float startY = _cameraTransform.position.y;
        float elapsed = 0f;
        float dur = Mathf.Max(0.01f, duration);

        while (elapsed < dur)
        {
            if (UiCameraPanState.IsCancelled(panId))
                yield break;

            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / dur);
            if (panCurve != null && panCurve.length > 0)
                u = panCurve.Evaluate(u);

            ApplyCameraY(Mathf.Lerp(startY, targetY, u));
            yield return null;
        }

        if (UiCameraPanState.IsCancelled(panId))
            yield break;

        ApplyCameraY(targetY);
        _playing = null;
        UiCameraPanState.NotifyPanCompleted(panId);
    }

    private void ApplyCameraY(float y)
    {
        if (_cameraTransform == null)
            return;

        Vector3 p = _cameraTransform.position;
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

#if UNITY_EDITOR
    private void OnValidate()
    {
        ResolveWallView();
    }
#endif
}
