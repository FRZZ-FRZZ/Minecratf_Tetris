using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 成就墙 List：SpriteMask 裁剪 + 滚轮上下滚动内容。
/// 挂在 List 物体上；子级 Content 为可滚动内容，Mask 为蒙版。
/// </summary>
[ExecuteAlways]
[AddComponentMenu("Tetris/Achievement Wall List Scroll")]
public class AchievementWallListScroll : MonoBehaviour
{
    private const string ContentName = "Content";
    private const string MaskName = "Mask";
    private const string ScrollbarRootName = "Scrollbar";
    private const string ScrollbarTrackName = "Track";
    private const string ScrollbarThumbName = "Thumb";

    [Header("蒙版")]
    [ChineseLabel("蒙版宽度")]
    [SerializeField, Min(0.1f)] private float maskWidth = 4.5f;

    [ChineseLabel("蒙版高度")]
    [SerializeField, Min(0.1f)] private float maskHeight = 7f;

    [ChineseLabel("蒙版前排序")]
    [SerializeField] private int maskFrontSortingOrder = 400;

    [ChineseLabel("蒙版后排序")]
    [SerializeField] private int maskBackSortingOrder = 300;

    [Header("滚动")]
    [ChineseLabel("内容根节点")]
    [SerializeField] private Transform contentRoot;

    [ChineseLabel("滚轮灵敏度")]
    [SerializeField] private float scrollSensitivity = 0.35f;

    [ChineseLabel("仅指针在蒙版上时滚轮")]
    [SerializeField] private bool scrollOnlyWhenPointerOverMask = true;

    [ChineseLabel("裁切文字")]
    [SerializeField] private bool clipTextMeshes = true;

    [ChineseLabel("裁切 Shader")]
    [SerializeField] private Shader textRectClipShader;

    [Header("触摸滚动")]
    [ChineseLabel("启用拖动滚动")]
    [SerializeField] private bool enableDragScroll = true;

    [ChineseLabel("拖动需在蒙版内")]
    [SerializeField] private bool dragScrollOnlyWhenPointerOverMask;

    [ChineseLabel("启用惯性")]
    [SerializeField] private bool enableInertia = true;

    [ChineseLabel("惯性减速度")]
    [SerializeField, Min(1f)] private float inertiaDeceleration = 10f;

    [ChineseLabel("边缘弹性")]
    [SerializeField] private bool enableEdgeRubberBand = true;

    [ChineseLabel("边缘弹性强度")]
    [SerializeField, Range(0.05f, 1f)] private float edgeRubberBandStrength = 0.32f;

    [ChineseLabel("最大边缘拉伸")]
    [SerializeField, Min(0.05f)] private float maxEdgeOverscroll = 0.75f;

    [ChineseLabel("回弹平滑时间")]
    [SerializeField, Min(0.01f)] private float snapBackSmoothTime = 0.12f;

    [Header("滚动条")]
    [ChineseLabel("显示滚动条")]
    [SerializeField] private bool showScrollbar = true;

    [ChineseLabel("滚动条宽度")]
    [SerializeField, Min(0.05f)] private float scrollbarWidth = 0.18f;

    [ChineseLabel("与蒙版间距")]
    [SerializeField, Min(0f)] private float scrollbarGap = 0f;

    [ChineseLabel("滑块最小高度")]
    [SerializeField, Min(0.05f)] private float scrollbarMinThumbHeight = 0.35f;

    [ChineseLabel("轨道颜色")]
    [SerializeField] private Color scrollbarTrackColor = new Color(0.2f, 0.2f, 0.2f, 0.55f);

    [ChineseLabel("滑块颜色")]
    [SerializeField] private Color scrollbarThumbColor = new Color(0.75f, 0.75f, 0.75f, 0.9f);

    [ChineseLabel("滚动条排序")]
    [SerializeField] private int scrollbarSortingOrder = 310;

    [Header("激活条件")]
    [ChineseLabel("界面门控")]
    [SerializeField] private ActiveUiGate activeUiGate = ActiveUiGate.AchievementWall;

    [Header("引用")]
    [ChineseLabel("检测用摄像机")]
    [SerializeField] private Camera pointerCamera;

    public enum ActiveUiGate
    {
        [InspectorName("成就墙")] AchievementWall = 0,
        [InspectorName("更多设置")] MoreSettings = 1,
    }

    private SpriteMask _mask;
    private static Sprite _maskSprite;
    private float _scrollY;
    private float _minScrollY;
    private float _maxScrollY;
    private float _contentHeight;
    private float _currentThumbHeight;
    private float _resolvedMaskWidth;
    private float _resolvedMaskHeight;
    private bool _scrollbarDragging;
    private float _thumbDragGrabOffsetY;

    /// <summary>更多设置：场景里摆好的 Content.localPosition.y，滚动只在此基础上加减。</summary>
    private float _contentRestLocalY;
    private bool _hasContentRestLocalY;

    private bool _contentDragActive;
    private float _contentDragStartScrollY;
    private float _contentDragStartPointerY;
    private int _contentDragFingerId = -1;
    private float _scrollVelocity;
    private float _snapVelocity;

    private Transform _scrollbarRoot;
    private Transform _scrollbarTrack;
    private Transform _scrollbarThumb;
    private SpriteRenderer _trackRenderer;
    private SpriteRenderer _thumbRenderer;
    private BoxCollider2D _trackCollider;
    private BoxCollider2D _thumbCollider;
    private AchievementWallScrollBarHandle _trackHandle;
    private AchievementWallScrollBarHandle _thumbHandle;

    private Coroutine _hideScrollbarAfterPanRoutine;
    private bool _awaitingHideScrollbarAfterSettingsPan;
    private SettingsCameraPan _settingsCameraPan;

    public Transform ContentRoot => contentRoot;
    public float MaskWidth => maskWidth;
    public float ScrollbarWidth => scrollbarWidth;
    public float ScrollbarGap => scrollbarGap;
    public bool HasScrollRange => _maxScrollY - _minScrollY > 0.001f;
    public bool AcceptsPointer => IsGateOpen;

    /// <summary>克隆列表后重绑内容与滚动条，避免仍指向原来的 List。</summary>
    public void PrepareClonedInstance(AchievementWallListScroll source)
    {
        Transform content = transform.Find(ContentName);
        if (content != null)
            contentRoot = content;

        _scrollY = 0f;
        _mask = null;
        _scrollbarRoot = null;
        _scrollbarTrack = null;
        _scrollbarThumb = null;
        _trackRenderer = null;
        _thumbRenderer = null;
        _trackCollider = null;
        _thumbCollider = null;
        _trackHandle = null;
        _thumbHandle = null;

        CacheHierarchyReferences();
        EnsureScrollbarHierarchy(createIfMissing: true);
        if (_trackHandle != null)
            _trackHandle.Setup(this, AchievementWallScrollBarHandle.HandleKind.Track);
        if (_thumbHandle != null)
            _thumbHandle.Setup(this, AchievementWallScrollBarHandle.HandleKind.Thumb);

        if (contentRoot != null && source != null)
        {
            Vector3 pos = contentRoot.localPosition;
            pos.y = source.ContentRestLocalY;
            contentRoot.localPosition = pos;
            _contentRestLocalY = pos.y;
            _hasContentRestLocalY = true;
        }
        else
        {
            _hasContentRestLocalY = false;
        }

        RebuildMask();
    }

    public float ContentRestLocalY =>
        _hasContentRestLocalY && contentRoot != null
            ? _contentRestLocalY
            : (contentRoot != null ? contentRoot.localPosition.y : 0f);

    private bool IsGateOpen =>
        activeUiGate == ActiveUiGate.MoreSettings
            ? MoreSettingsMode.IsOpen
            : AchievementViewMode.IsOpen;

    /// <summary>
    /// 更多设置：不自动迁移/改挂场景手摆层级；仍允许滚动 Content、更新 Mask 尺寸与滚动条。
    /// </summary>
    private bool SkipHierarchyMigrate => activeUiGate == ActiveUiGate.MoreSettings;

    private void Awake()
    {
        RegisterClipShader();
        if (SkipHierarchyMigrate)
        {
            CacheHierarchyReferences();
            CaptureContentRestLocalY();
            EnsureScrollbarHierarchy(createIfMissing: Application.isPlaying);
            RebuildMask();
        }
        else
        {
            EnsureHierarchy(migrateLayout: Application.isPlaying);
            RebuildMask();
        }
    }

    private void OnEnable()
    {
        RegisterClipShader();
        AchievementViewMode.Changed += OnAchievementViewModeChanged;
        MoreSettingsMode.Changed += OnMoreSettingsModeChanged;
        SettingsMode.Changed += OnSettingsModeChanged;
        if (!IsGateOpen)
            ResetScroll();
    }

    private void OnDisable()
    {
        AchievementViewMode.Changed -= OnAchievementViewModeChanged;
        MoreSettingsMode.Changed -= OnMoreSettingsModeChanged;
        SettingsMode.Changed -= OnSettingsModeChanged;
        CancelScheduledHideScrollbar();
        EndContentDrag();
    }

    private void Update()
    {
        if (!Application.isPlaying || !IsGateOpen)
            return;

        HandleScrollbarDragInput();
        HandleDragScroll();
        HandleMouseWheelScroll();
        UpdateScrollPhysics();
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying || !IsGateOpen)
            return;

        if (clipTextMeshes && _mask != null)
            ApplyClipToTextMeshes();
    }

    private void HandleScrollbarDragInput()
    {
        if (_scrollbarDragging && Input.GetMouseButton(0))
            NotifyScrollbarDrag(ResolvePointerWorld());

        if (_scrollbarDragging && Input.GetMouseButtonUp(0))
            NotifyScrollbarRelease();
    }

    private void HandleMouseWheelScroll()
    {
        float wheel = Input.mouseScrollDelta.y;
        if (Mathf.Abs(wheel) <= 0.0001f)
            return;

        if (scrollOnlyWhenPointerOverMask && !IsPointerOverMask(Input.mousePosition))
            return;

        SetScrollY(_scrollY - wheel * scrollSensitivity);
    }

    private void HandleDragScroll()
    {
        if (!enableDragScroll || !HasScrollRange || _scrollbarDragging)
            return;

        if (Input.touchCount > 0)
        {
            HandleTouchDragScroll();
            return;
        }

        HandleMouseDragScroll();
    }

    private void HandleTouchDragScroll()
    {
        Touch touch = Input.GetTouch(0);

        if (touch.phase == TouchPhase.Began)
        {
            if (IsPointerOverScrollbar(touch.position) || IsPointerOverForeignScrollbar(touch.position))
                return;

            if (dragScrollOnlyWhenPointerOverMask && !IsPointerOverMask(touch.position))
                return;

            if (!OwnsContentDragSide(touch.position))
                return;

            _contentDragActive = true;
            _contentDragFingerId = touch.fingerId;
            _contentDragStartScrollY = _scrollY;
            _contentDragStartPointerY = ScreenToWorldY(touch.position);
            BeginContentDrag();
            return;
        }

        if (!_contentDragActive || touch.fingerId != _contentDragFingerId)
            return;

        if (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary)
        {
            float pointerY = ScreenToWorldY(touch.position);
            SetScrollYFromDrag(_contentDragStartScrollY + (pointerY - _contentDragStartPointerY));
        }
        else if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
        {
            EndContentDrag();
        }
    }

    private void HandleMouseDragScroll()
    {
        if (Input.GetMouseButtonDown(0))
        {
            if (IsPointerOverScrollbar(Input.mousePosition) || IsPointerOverForeignScrollbar(Input.mousePosition))
                return;

            if (dragScrollOnlyWhenPointerOverMask && !IsPointerOverMask(Input.mousePosition))
                return;

            if (!OwnsContentDragSide(Input.mousePosition))
                return;

            _contentDragActive = true;
            _contentDragFingerId = -1;
            _contentDragStartScrollY = _scrollY;
            _contentDragStartPointerY = ScreenToWorldY(Input.mousePosition);
            BeginContentDrag();
            return;
        }

        if (!_contentDragActive || !Input.GetMouseButton(0))
        {
            if (!Input.GetMouseButton(0))
                EndContentDrag();
            return;
        }

        float pointerY = ScreenToWorldY(Input.mousePosition);
        SetScrollYFromDrag(_contentDragStartScrollY + (pointerY - _contentDragStartPointerY));
    }

    private void BeginContentDrag()
    {
        _scrollVelocity = 0f;
        _snapVelocity = 0f;
    }

    private void EndContentDrag()
    {
        _contentDragActive = false;
        _contentDragFingerId = -1;

        if (!enableInertia)
            _scrollVelocity = 0f;
    }

    private float ScreenToWorldY(Vector2 screenPosition)
    {
        Camera cam = pointerCamera != null ? pointerCamera : Camera.main;
        if (cam == null)
            return 0f;

        Vector3 world = cam.ScreenToWorldPoint(screenPosition);
        return world.y;
    }

    private void RegisterClipShader()
    {
        if (textRectClipShader != null)
            TextMeshRectClip.RegisterShader(textRectClipShader);
    }

    private void OnAchievementViewModeChanged(bool open)
    {
        if (activeUiGate != ActiveUiGate.AchievementWall)
            return;

        if (open)
        {
            RefreshAfterRebuild();
            ScrollToTop();
        }
        else
        {
            EndContentDrag();
            ResetScroll();
            UpdateScrollbarVisual();
        }
    }

    private void OnMoreSettingsModeChanged(bool open)
    {
        if (activeUiGate != ActiveUiGate.MoreSettings)
            return;

        if (open)
        {
            RefreshAfterRebuild();
            ScrollToTop();
        }
        else
        {
            EndContentDrag();
            ResetScroll();
            UpdateScrollbarVisual();
        }
    }

    private void OnSettingsModeChanged(bool open)
    {
        if (activeUiGate != ActiveUiGate.AchievementWall)
            return;

        if (open)
            ScheduleHideScrollbarAfterSettingsPan();
        else
            CancelScheduledHideScrollbar();
    }

    private void ScheduleHideScrollbarAfterSettingsPan()
    {
        CancelScheduledHideScrollbar();
        _awaitingHideScrollbarAfterSettingsPan = true;
        UpdateScrollbarVisual();
        UiCameraPanState.PanCompleted += OnUiPanCompletedForHideScrollbar;
        _hideScrollbarAfterPanRoutine = StartCoroutine(HideScrollbarFallbackAfterPan());
    }

    private void CancelScheduledHideScrollbar()
    {
        _awaitingHideScrollbarAfterSettingsPan = false;
        UiCameraPanState.PanCompleted -= OnUiPanCompletedForHideScrollbar;
        if (_hideScrollbarAfterPanRoutine != null)
        {
            StopCoroutine(_hideScrollbarAfterPanRoutine);
            _hideScrollbarAfterPanRoutine = null;
        }
    }

    private void OnUiPanCompletedForHideScrollbar()
    {
        FinishScheduledHideScrollbar();
    }

    private IEnumerator HideScrollbarFallbackAfterPan()
    {
        yield return new WaitForSeconds(ResolveSettingsPanDuration());
        FinishScheduledHideScrollbar();
    }

    private void FinishScheduledHideScrollbar()
    {
        if (!_awaitingHideScrollbarAfterSettingsPan)
            return;

        CancelScheduledHideScrollbar();
        DestroyScrollbar();
    }

    private float ResolveSettingsPanDuration()
    {
        if (_settingsCameraPan == null)
            _settingsCameraPan = FindObjectOfType<SettingsCameraPan>();

        return _settingsCameraPan != null ? _settingsCameraPan.PanDuration : 0.35f;
    }

    private bool IsScrollbarUiVisible()
    {
        if (!showScrollbar || !HasScrollRange)
            return false;

        if (IsGateOpen)
            return true;

        if (SettingsMode.IsTransitioningFromAchievement)
            return true;

        return _awaitingHideScrollbarAfterSettingsPan;
    }

    /// <summary>成就条目生成并布局完成后调用。</summary>
    public void RefreshAfterRebuild()
    {
        if (SkipHierarchyMigrate)
        {
            CacheHierarchyReferences();
            CaptureContentRestLocalY();
        }
        else
            EnsureHierarchy(migrateLayout: false);

        RebuildMask();
        ApplyMaskToSprites();
        RecalculateScrollBounds();
        _scrollY = Mathf.Clamp(_scrollY, _minScrollY, _maxScrollY);
        ApplyScroll();
        ApplyClipToTextMeshes();
        UpdateScrollbarVisual();
    }

    public void ResetScroll() => ScrollToTop();

    /// <summary>将列表滚动到最上方（首条）。更多设置未溢出时保持场景里的 Content 原位。</summary>
    public void ScrollToTop()
    {
        StopScrollMotion();
        CaptureContentRestLocalY();
        RecalculateScrollBounds();
        ApplyScrollPosition(HasScrollRange ? _minScrollY : 0f, allowRubberBand: false);
        CommitScrollVisual();
    }

    public void NotifyScrollbarTrackPressed(Vector3 worldPoint)
    {
        if (!HasScrollRange)
            return;

        StopScrollMotion();
        SetScrollY(WorldPointToScrollY(worldPoint));
        _scrollbarDragging = true;
        SyncThumbDragOffset(worldPoint);
    }

    public void NotifyScrollbarThumbPressed(Vector3 worldPoint)
    {
        if (!HasScrollRange)
            return;

        StopScrollMotion();
        _scrollbarDragging = true;
        SyncThumbDragOffset(worldPoint);
    }

    public void NotifyScrollbarDrag(Vector3 worldPoint)
    {
        if (!_scrollbarDragging || !HasScrollRange)
            return;

        SetScrollY(WorldPointToScrollY(worldPoint + Vector3.up * _thumbDragGrabOffsetY));
    }

    public void NotifyScrollbarRelease()
    {
        _scrollbarDragging = false;
        _thumbDragGrabOffsetY = 0f;
    }

    private void SetScrollY(float value)
    {
        StopScrollMotion();
        ApplyScrollPosition(value, allowRubberBand: false);
        CommitScrollVisual();
    }

    private void SetScrollYFromDrag(float rawValue)
    {
        float previous = _scrollY;
        ApplyScrollPosition(rawValue, allowRubberBand: enableEdgeRubberBand);
        RecordDragVelocity(previous);
        CommitScrollVisual();
    }

    private void StopScrollMotion()
    {
        _scrollVelocity = 0f;
        _snapVelocity = 0f;
    }

    private void ApplyScrollPosition(float value, bool allowRubberBand)
    {
        if (!HasScrollRange)
        {
            _scrollY = 0f;
            return;
        }

        if (allowRubberBand && enableEdgeRubberBand)
            _scrollY = ApplyRubberBandScroll(value);
        else
            _scrollY = Mathf.Clamp(value, _minScrollY, _maxScrollY);
    }

    private float ApplyRubberBandScroll(float value)
    {
        if (value >= _minScrollY && value <= _maxScrollY)
            return value;

        if (value < _minScrollY)
        {
            float overshoot = _minScrollY - value;
            return _minScrollY - CalculateRubberBandOffset(overshoot);
        }

        float overshootAbove = value - _maxScrollY;
        return _maxScrollY + CalculateRubberBandOffset(overshootAbove);
    }

    private float CalculateRubberBandOffset(float overshoot)
    {
        overshoot = Mathf.Max(0f, overshoot);
        if (overshoot <= 0.0001f)
            return 0f;

        float normalized = overshoot * edgeRubberBandStrength / Mathf.Max(0.0001f, maxEdgeOverscroll);
        return maxEdgeOverscroll * (1f - 1f / (normalized + 1f));
    }

    private void RecordDragVelocity(float previousScrollY)
    {
        if (Time.deltaTime <= 0.0001f)
            return;

        float instantVelocity = (_scrollY - previousScrollY) / Time.deltaTime;
        _scrollVelocity = Mathf.Lerp(_scrollVelocity, instantVelocity, 0.45f);
    }

    private void UpdateScrollPhysics()
    {
        if (_contentDragActive || _scrollbarDragging || !HasScrollRange)
            return;

        bool changed = false;

        if (enableEdgeRubberBand && IsOverscrolled())
        {
            float target = Mathf.Clamp(_scrollY, _minScrollY, _maxScrollY);
            float next = Mathf.SmoothDamp(_scrollY, target, ref _snapVelocity, snapBackSmoothTime);
            if (Mathf.Abs(next - _scrollY) > 0.0001f)
            {
                _scrollY = next;
                changed = true;
            }

            if (Mathf.Abs(_scrollY - target) <= 0.001f)
            {
                _scrollY = target;
                _snapVelocity = 0f;
            }

            _scrollVelocity = 0f;
        }
        else if (enableInertia && Mathf.Abs(_scrollVelocity) > 0.02f)
        {
            float next = _scrollY + _scrollVelocity * Time.deltaTime;
            float clamped = Mathf.Clamp(next, _minScrollY, _maxScrollY);
            if (Mathf.Abs(clamped - _scrollY) > 0.0001f)
            {
                _scrollY = clamped;
                changed = true;
            }

            if (Mathf.Abs(clamped - next) > 0.0001f)
                _scrollVelocity = 0f;
            else
                _scrollVelocity *= Mathf.Exp(-inertiaDeceleration * Time.deltaTime);
        }
        else
        {
            _scrollVelocity = 0f;
        }

        if (changed)
            CommitScrollVisual();
    }

    private bool IsOverscrolled() =>
        _scrollY < _minScrollY - 0.0001f || _scrollY > _maxScrollY + 0.0001f;

    private void CommitScrollVisual()
    {
        ApplyScroll();
        ApplyClipToTextMeshes();
        UpdateScrollbarVisual();
    }

    private void ApplyScroll()
    {
        if (contentRoot == null)
            return;

        Vector3 local = contentRoot.localPosition;
        local.y = ResolveContentLocalY(_scrollY);
        contentRoot.localPosition = local;
    }

    private float ResolveContentLocalY(float scrollY)
    {
        if (SkipHierarchyMigrate && _hasContentRestLocalY)
            return _contentRestLocalY + scrollY;
        return scrollY;
    }

    private void CaptureContentRestLocalY()
    {
        if (!SkipHierarchyMigrate || contentRoot == null || _hasContentRestLocalY)
            return;

        _contentRestLocalY = contentRoot.localPosition.y;
        _hasContentRestLocalY = true;
    }

    private void RecalculateScrollBounds()
    {
        if (contentRoot == null || contentRoot.childCount == 0)
        {
            ClearScrollMetrics();
            return;
        }

        float top = float.NegativeInfinity;
        float bottom = float.PositiveInfinity;
        for (int i = 0; i < contentRoot.childCount; i++)
        {
            Transform child = contentRoot.GetChild(i);
            if (child == null)
                continue;

            float halfH = MeasureEntryHalfHeight(child);
            float y = child.localPosition.y;
            top = Mathf.Max(top, y + halfH);
            bottom = Mathf.Min(bottom, y - halfH);
        }

        if (float.IsInfinity(top) || float.IsInfinity(bottom))
        {
            ClearScrollMetrics();
            return;
        }

        float contentHeight = top - bottom;
        _contentHeight = contentHeight;

        ResolveMaskLocalSize(out _, out float viewportHeight);
        if (contentHeight <= viewportHeight + 0.001f)
        {
            ClearScrollMetrics();
            return;
        }

        float halfMask = viewportHeight * 0.5f;
        float absMin = halfMask - top;
        float absMax = -halfMask - bottom;
        if (absMin > absMax)
            (absMin, absMax) = (absMax, absMin);

        if (SkipHierarchyMigrate && _hasContentRestLocalY)
        {
            _minScrollY = absMin - _contentRestLocalY;
            _maxScrollY = absMax - _contentRestLocalY;
        }
        else
        {
            _minScrollY = absMin;
            _maxScrollY = absMax;
        }
    }

    private void ClearScrollMetrics()
    {
        _contentHeight = 0f;
        _minScrollY = 0f;
        _maxScrollY = 0f;
    }

    private static float MeasureEntryHalfHeight(Transform entry)
    {
        if (entry == null)
            return 0.5f;

        SpriteRenderer sr = entry.GetComponent<SpriteRenderer>();
        if (sr == null)
            sr = entry.GetComponentInChildren<SpriteRenderer>(true);
        if (sr == null || sr.sprite == null)
            return 0.7f;

        float worldHeight = sr.bounds.size.y;
        float parentScaleY = Mathf.Abs(entry.parent != null ? entry.parent.lossyScale.y : 1f);
        if (parentScaleY <= 1e-6f)
            return worldHeight * 0.5f;

        return worldHeight / parentScaleY * 0.5f;
    }

    public void ApplyMaskToSprites()
    {
        if (contentRoot == null)
            return;

        int back = maskBackSortingOrder;
        int front = maskFrontSortingOrder;
        if (back > front)
            (back, front) = (front, back);

        SpriteRenderer[] renderers = contentRoot.GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer sr = renderers[i];
            if (sr == null)
                continue;

            sr.enabled = true;
            // SpriteMask 自定义区间外的 VisibleInsideMask 会被裁没：把条目底图/按钮拉进区间
            if (sr.sortingOrder <= back || sr.sortingOrder >= front)
            {
                int span = Mathf.Max(1, front - back - 1);
                // 背景偏后、复选框偏前：按原相对顺序挤进 (back, front)
                int preferred = sr.sortingOrder < back
                    ? back + 1 + (sr.sortingOrder % span + span) % span
                    : front - 1;
                if (string.Equals(sr.gameObject.name, "Checkbox", StringComparison.OrdinalIgnoreCase))
                    preferred = Mathf.Min(front - 1, back + 2);
                else if (string.Equals(sr.gameObject.name, "Background", StringComparison.OrdinalIgnoreCase))
                    preferred = back + 1;
                sr.sortingOrder = preferred;
            }

            sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        }
    }

    public void ApplyClipToTextMeshes()
    {
        if (contentRoot == null)
            return;

        TextMesh[] texts = contentRoot.GetComponentsInChildren<TextMesh>(true);
        if (texts.Length == 0)
            return;

        if (!clipTextMeshes || _mask == null)
        {
            for (int i = 0; i < texts.Length; i++)
                TextMeshRectClip.Clear(texts[i]);
            return;
        }

        Bounds clipBounds = _mask.bounds;
        for (int i = 0; i < texts.Length; i++)
            TextMeshRectClip.Apply(texts[i], clipBounds);
    }

    public Bounds MaskWorldBounds => _mask != null ? _mask.bounds : default;

    private void RebuildMask()
    {
        if (_mask == null)
            return;

        _mask.sprite = GetMaskSprite();
        _mask.alphaCutoff = 0.1f;
        _mask.isCustomRangeActive = true;
        _mask.frontSortingLayerID = 0;
        _mask.backSortingLayerID = 0;
        _mask.frontSortingOrder = maskFrontSortingOrder;
        _mask.backSortingOrder = maskBackSortingOrder;

        Vector3 spriteSize = _mask.sprite != null ? _mask.sprite.bounds.size : Vector3.one;
        float sx = spriteSize.x > 1e-4f ? maskWidth / spriteSize.x : maskWidth;
        float sy = spriteSize.y > 1e-4f ? maskHeight / spriteSize.y : maskHeight;
        _mask.transform.localScale = new Vector3(sx, sy, 1f);
        // 更多设置：不强制把 Mask 拉回原点，只更新尺寸
        if (!SkipHierarchyMigrate)
        {
            _mask.transform.localPosition = Vector3.zero;
            _mask.transform.localRotation = Quaternion.identity;
        }
    }

    private void EnsureHierarchy(bool migrateLayout)
    {
        if (SkipHierarchyMigrate)
        {
            CacheHierarchyReferences();
            EnsureScrollbarHierarchy(createIfMissing: true);
            return;
        }

        EnsureMaskHierarchy(createIfMissing: true);
        EnsureContentHierarchy(createIfMissing: true);
        MigrateDirectChildrenToContent();
        EnsureScrollbarHierarchy(createIfMissing: true);

        if (migrateLayout)
            TryMigrateLayoutToContent();
    }

    private void CacheHierarchyReferences()
    {
        EnsureMaskHierarchy(createIfMissing: false);
        EnsureContentHierarchy(createIfMissing: false);
        CacheScrollbarReferences();
    }

    private void EnsureMaskHierarchy(bool createIfMissing)
    {
        Transform maskTransform = transform.Find(MaskName);
        if (maskTransform != null)
            _mask = maskTransform.GetComponent<SpriteMask>();

        if (_mask != null || !createIfMissing)
            return;

        var maskGo = new GameObject(MaskName);
        maskGo.transform.SetParent(transform, false);
        _mask = maskGo.AddComponent<SpriteMask>();
    }

    private void EnsureContentHierarchy(bool createIfMissing)
    {
        if (contentRoot == null)
        {
            Transform existing = transform.Find(ContentName);
            if (existing != null)
                contentRoot = existing;
        }

        if (contentRoot != null || !createIfMissing)
            return;

        var contentGo = new GameObject(ContentName);
        contentGo.transform.SetParent(transform, false);
        contentGo.transform.localPosition = Vector3.zero;
        contentRoot = contentGo.transform;
    }

    private void EnsureScrollbarHierarchy(bool createIfMissing)
    {
        CacheScrollbarReferences();

        if (_scrollbarRoot == null && createIfMissing)
        {
            var rootGo = new GameObject(ScrollbarRootName);
            rootGo.transform.SetParent(transform, false);
            _scrollbarRoot = rootGo.transform;
        }

        if (_scrollbarRoot == null)
            return;

        EnsureScrollbarPart(
            ScrollbarTrackName,
            ref _scrollbarTrack,
            ref _trackRenderer,
            ref _trackCollider,
            ref _trackHandle,
            AchievementWallScrollBarHandle.HandleKind.Track,
            createIfMissing);

        EnsureScrollbarPart(
            ScrollbarThumbName,
            ref _scrollbarThumb,
            ref _thumbRenderer,
            ref _thumbCollider,
            ref _thumbHandle,
            AchievementWallScrollBarHandle.HandleKind.Thumb,
            createIfMissing);

        if (_trackHandle != null)
            _trackHandle.Setup(this, AchievementWallScrollBarHandle.HandleKind.Track);
        if (_thumbHandle != null)
            _thumbHandle.Setup(this, AchievementWallScrollBarHandle.HandleKind.Thumb);
    }

    private void CacheScrollbarReferences()
    {
        if (_scrollbarRoot == null)
        {
            Transform existing = transform.Find(ScrollbarRootName);
            if (existing != null)
                _scrollbarRoot = existing;
        }

        if (_scrollbarRoot == null)
        {
            _scrollbarTrack = null;
            _scrollbarThumb = null;
            _trackRenderer = null;
            _thumbRenderer = null;
            _trackCollider = null;
            _thumbCollider = null;
            _trackHandle = null;
            _thumbHandle = null;
            return;
        }

        if (_scrollbarTrack == null)
            _scrollbarTrack = _scrollbarRoot.Find(ScrollbarTrackName);
        if (_scrollbarThumb == null)
            _scrollbarThumb = _scrollbarRoot.Find(ScrollbarThumbName);

        _trackRenderer = _scrollbarTrack != null
            ? _scrollbarTrack.GetComponent<SpriteRenderer>()
            : null;
        _thumbRenderer = _scrollbarThumb != null
            ? _scrollbarThumb.GetComponent<SpriteRenderer>()
            : null;
        _trackCollider = _scrollbarTrack != null
            ? _scrollbarTrack.GetComponent<BoxCollider2D>()
            : null;
        _thumbCollider = _scrollbarThumb != null
            ? _scrollbarThumb.GetComponent<BoxCollider2D>()
            : null;
        _trackHandle = _scrollbarTrack != null
            ? _scrollbarTrack.GetComponent<AchievementWallScrollBarHandle>()
            : null;
        _thumbHandle = _scrollbarThumb != null
            ? _scrollbarThumb.GetComponent<AchievementWallScrollBarHandle>()
            : null;
    }

    private void EnsureScrollbarPart(
        string objectName,
        ref Transform partTransform,
        ref SpriteRenderer renderer,
        ref BoxCollider2D collider,
        ref AchievementWallScrollBarHandle handle,
        AchievementWallScrollBarHandle.HandleKind kind,
        bool createIfMissing)
    {
        if (partTransform == null && _scrollbarRoot != null)
        {
            Transform existing = _scrollbarRoot.Find(objectName);
            if (existing != null)
                partTransform = existing;
        }

        if (partTransform == null)
        {
            if (!createIfMissing)
                return;

            var go = new GameObject(objectName);
            go.transform.SetParent(_scrollbarRoot, false);
            partTransform = go.transform;
        }

        if (renderer == null)
            renderer = partTransform.GetComponent<SpriteRenderer>();
        if (renderer == null && createIfMissing)
            renderer = partTransform.gameObject.AddComponent<SpriteRenderer>();

        if (collider == null)
            collider = partTransform.GetComponent<BoxCollider2D>();
        if (collider == null && createIfMissing)
            collider = partTransform.gameObject.AddComponent<BoxCollider2D>();

        if (handle == null)
            handle = partTransform.GetComponent<AchievementWallScrollBarHandle>();
        if (handle == null && createIfMissing)
            handle = partTransform.gameObject.AddComponent<AchievementWallScrollBarHandle>();

        if (handle != null)
            handle.Setup(this, kind);
    }

    private bool IsScrollbarReady =>
        _scrollbarRoot != null && _trackRenderer != null && _thumbRenderer != null;

    private void UpdateScrollbarVisual()
    {
        if (Application.isPlaying)
            EnsureScrollbarHierarchy(createIfMissing: true);
        else
            CacheScrollbarReferences();

        if (!IsScrollbarReady)
            return;

        bool visible = IsScrollbarUiVisible();
        _scrollbarRoot.gameObject.SetActive(visible);
        if (!visible)
            return;

        ResolveMaskLocalSize(out _resolvedMaskWidth, out _resolvedMaskHeight);

        float trackX = ResolveTrackLocalX();
        _scrollbarRoot.localPosition = Vector3.zero;

        Sprite sprite = GetMaskSprite();
        _trackRenderer.sprite = sprite;
        _thumbRenderer.sprite = sprite;
        int trackOrder = ResolveScrollbarTrackSortingOrder();
        _trackRenderer.sortingOrder = trackOrder;
        _thumbRenderer.sortingOrder = trackOrder + 1;
        _trackRenderer.color = scrollbarTrackColor;
        _thumbRenderer.color = scrollbarThumbColor;
        _trackRenderer.maskInteraction = SpriteMaskInteraction.None;
        _thumbRenderer.maskInteraction = SpriteMaskInteraction.None;

        Vector3 trackScale = GetSpriteScale(sprite, scrollbarWidth, _resolvedMaskHeight);
        _scrollbarTrack.localPosition = new Vector3(trackX, 0f, -0.01f);
        _scrollbarTrack.localScale = trackScale;

        _currentThumbHeight = CalculateThumbHeight();
        Vector3 thumbScale = GetSpriteScale(sprite, scrollbarWidth, _currentThumbHeight);
        _scrollbarThumb.localScale = thumbScale;
        _scrollbarThumb.localPosition = new Vector3(trackX, CalculateThumbLocalY(), -0.02f);

        _trackCollider.size = Vector2.one;
        _thumbCollider.size = Vector2.one;
    }

    private void ResolveMaskLocalSize(out float width, out float height)
    {
        width = maskWidth;
        height = maskHeight;

        if (_mask == null)
            return;

        Vector3 scale = _mask.transform.localScale;
        if (_mask.sprite != null)
        {
            Vector3 spriteSize = _mask.sprite.bounds.size;
            width = Mathf.Abs(spriteSize.x * scale.x);
            height = Mathf.Abs(spriteSize.y * scale.y);
        }
    }

    private float ResolveTrackLocalX()
    {
        float halfBar = scrollbarWidth * 0.5f;
        return _resolvedMaskWidth * 0.5f + scrollbarGap + halfBar;
    }

    /// <summary>滚动条始终低于 Content 内成就精灵/文字。</summary>
    private int ResolveScrollbarTrackSortingOrder()
    {
        int contentMin = GetContentMinSortingOrder();
        int belowContent = contentMin - 2;
        int capped = Mathf.Min(scrollbarSortingOrder, belowContent);
        return Mathf.Clamp(capped, maskBackSortingOrder + 1, contentMin - 1);
    }

    private int GetContentMinSortingOrder()
    {
        if (contentRoot == null)
            return maskFrontSortingOrder;

        int min = int.MaxValue;

        SpriteRenderer[] sprites = contentRoot.GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < sprites.Length; i++)
        {
            if (sprites[i] == null)
                continue;
            min = Mathf.Min(min, sprites[i].sortingOrder);
        }

        TextMesh[] texts = contentRoot.GetComponentsInChildren<TextMesh>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] == null)
                continue;
            MeshRenderer mr = texts[i].GetComponent<MeshRenderer>();
            if (mr == null)
                continue;
            min = Mathf.Min(min, mr.sortingOrder);
        }

        if (min == int.MaxValue)
            return maskFrontSortingOrder;

        return min;
    }

    private float CalculateThumbHeight()
    {
        if (_contentHeight <= _resolvedMaskHeight + 0.001f)
            return _resolvedMaskHeight;

        float ratio = _resolvedMaskHeight / _contentHeight;
        return Mathf.Max(scrollbarMinThumbHeight, _resolvedMaskHeight * ratio);
    }

    private float CalculateThumbLocalY()
    {
        float trackHalf = _resolvedMaskHeight * 0.5f;
        float thumbHalf = _currentThumbHeight * 0.5f;
        float travel = Mathf.Max(0f, trackHalf - thumbHalf);
        if (travel <= 0.0001f)
            return 0f;

        float t = HasScrollRange
            ? Mathf.InverseLerp(_minScrollY, _maxScrollY, _scrollY)
            : 0f;
        return Mathf.Lerp(travel, -travel, t);
    }

    private float WorldPointToScrollY(Vector3 worldPoint)
    {
        if (_scrollbarTrack == null || !HasScrollRange)
            return _scrollY;

        Vector3 local = _scrollbarTrack.InverseTransformPoint(worldPoint);
        float trackHalf = _resolvedMaskHeight * 0.5f;
        float thumbHalf = _currentThumbHeight * 0.5f;
        float travel = Mathf.Max(0f, trackHalf - thumbHalf);
        if (travel <= 0.0001f)
            return _scrollY;

        float clampedY = Mathf.Clamp(local.y, -travel, travel);
        float t = Mathf.InverseLerp(travel, -travel, clampedY);
        return Mathf.Lerp(_minScrollY, _maxScrollY, t);
    }

    private void SyncThumbDragOffset(Vector3 worldPoint)
    {
        if (_scrollbarThumb == null)
        {
            _thumbDragGrabOffsetY = 0f;
            return;
        }

        Vector3 thumbWorld = _scrollbarThumb.position;
        _thumbDragGrabOffsetY = thumbWorld.y - worldPoint.y;
    }

    private void DestroyScrollbar()
    {
        NotifyScrollbarRelease();
        CacheScrollbarReferences();

        if (_scrollbarRoot == null)
            return;

        if (Application.isPlaying)
            Destroy(_scrollbarRoot.gameObject);
        else
            DestroyImmediate(_scrollbarRoot.gameObject);

        _scrollbarRoot = null;
        _scrollbarTrack = null;
        _scrollbarThumb = null;
        _trackRenderer = null;
        _thumbRenderer = null;
        _trackCollider = null;
        _thumbCollider = null;
        _trackHandle = null;
        _thumbHandle = null;
    }

    private static Vector3 GetSpriteScale(Sprite sprite, float width, float height)
    {
        Vector3 spriteSize = sprite != null ? sprite.bounds.size : Vector3.one;
        float sx = spriteSize.x > 1e-4f ? width / spriteSize.x : width;
        float sy = spriteSize.y > 1e-4f ? height / spriteSize.y : height;
        return new Vector3(sx, sy, 1f);
    }

    private Vector3 ResolvePointerWorld()
    {
        Camera cam = pointerCamera != null ? pointerCamera : Camera.main;
        if (cam == null)
            return Vector3.zero;

        Vector3 world = cam.ScreenToWorldPoint(Input.mousePosition);
        world.z = 0f;
        return world;
    }

    private void TryMigrateLayoutToContent()
    {
        if (contentRoot == null)
            return;

        SpriteVerticalLayout layoutOnList = GetComponent<SpriteVerticalLayout>();
        if (layoutOnList == null)
            return;

        SpriteVerticalLayout layoutOnContent = contentRoot.GetComponent<SpriteVerticalLayout>();
        if (layoutOnContent == null)
            layoutOnContent = contentRoot.gameObject.AddComponent<SpriteVerticalLayout>();

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.EditorUtility.CopySerialized(layoutOnList, layoutOnContent);
            UnityEditor.Undo.DestroyObjectImmediate(layoutOnList);
            return;
        }
#endif

        Destroy(layoutOnList);
    }

    private void MigrateDirectChildrenToContent()
    {
        if (contentRoot == null)
            return;

        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child == null || child == contentRoot || child == _mask.transform)
                continue;
            if (child == _scrollbarRoot || child.name == ScrollbarRootName)
                continue;
            if (child.GetComponent<SpriteMask>() != null)
                continue;

            child.SetParent(contentRoot, true);
        }
    }

    /// <summary>
    /// 同时存在左右两列时，指针在两列中线左侧只拖左侧列表，右侧只拖右侧列表。
    /// </summary>
    private bool OwnsContentDragSide(Vector2 screenPosition)
    {
        AchievementWallListScroll other = FindOtherOpenList();
        if (other == null)
            return true;

        Camera cam = pointerCamera != null ? pointerCamera : Camera.main;
        float thisX;
        float otherX;
        if (cam != null)
        {
            thisX = cam.WorldToScreenPoint(transform.position).x;
            otherX = cam.WorldToScreenPoint(other.transform.position).x;
        }
        else
        {
            thisX = transform.position.x;
            otherX = other.transform.position.x;
        }

        if (Mathf.Abs(thisX - otherX) < 1f)
            return GetInstanceID() < other.GetInstanceID();

        float midX = (thisX + otherX) * 0.5f;
        bool thisIsLeft = thisX < otherX;
        bool pointerOnLeft = screenPosition.x < midX;
        return pointerOnLeft == thisIsLeft;
    }

    private AchievementWallListScroll FindOtherOpenList()
    {
        AchievementWallListScroll[] all = FindObjectsOfType<AchievementWallListScroll>();
        for (int i = 0; i < all.Length; i++)
        {
            AchievementWallListScroll other = all[i];
            if (other == null || other == this || !other.isActiveAndEnabled)
                continue;
            if (other.activeUiGate != activeUiGate || !other.IsGateOpen)
                continue;
            return other;
        }

        return null;
    }

    private bool IsPointerOverMask()
    {
        return IsPointerOverMask(Input.mousePosition);
    }

    private bool IsPointerOverMask(Vector2 screenPosition)
    {
        if (_mask == null || _mask.sprite == null)
            return true;

        Camera cam = pointerCamera != null ? pointerCamera : Camera.main;
        if (cam == null)
            return true;

        Vector3 world = cam.ScreenToWorldPoint(screenPosition);
        Bounds bounds = _mask.bounds;
        return bounds.Contains(new Vector3(world.x, world.y, bounds.center.z));
    }

    private bool IsPointerOverScrollbar(Vector2 screenPosition)
    {
        if (_trackCollider == null && _thumbCollider == null)
            return false;

        Camera cam = pointerCamera != null ? pointerCamera : Camera.main;
        if (cam == null)
            return false;

        Vector3 world = cam.ScreenToWorldPoint(screenPosition);
        Vector2 point = new Vector2(world.x, world.y);

        if (_trackCollider != null && _trackCollider.enabled && _trackCollider.OverlapPoint(point))
            return true;

        if (_thumbCollider != null && _thumbCollider.enabled && _thumbCollider.OverlapPoint(point))
            return true;

        return false;
    }

    private bool IsPointerOverForeignScrollbar(Vector2 screenPosition)
    {
        Camera cam = pointerCamera != null ? pointerCamera : Camera.main;
        if (cam == null)
            return false;

        Vector3 world = cam.ScreenToWorldPoint(screenPosition);
        Collider2D[] hits = Physics2D.OverlapPointAll(new Vector2(world.x, world.y));
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == null)
                continue;
            AchievementWallScrollBarHandle handle = hits[i].GetComponent<AchievementWallScrollBarHandle>();
            if (handle == null)
                continue;
            if (handle.transform == _scrollbarTrack || handle.transform == _scrollbarThumb)
                continue;
            return true;
        }

        return false;
    }

    private static Sprite GetMaskSprite()
    {
        if (_maskSprite != null)
            return _maskSprite;

        Texture2D texture = Texture2D.whiteTexture;
        _maskSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            texture.width);
        return _maskSprite;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (maskWidth < 0.1f)
            maskWidth = 0.1f;
        if (maskHeight < 0.1f)
            maskHeight = 0.1f;

        if (textRectClipShader == null)
        {
            textRectClipShader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>(
                "Assets/Scripts/Shaders/TextMeshRectClip.shader");
        }

        CacheHierarchyReferences();
        if (_mask != null)
            RebuildMask();
        UpdateScrollbarVisual();

        if (!Application.isPlaying)
        {
            UnityEditor.EditorApplication.delayCall -= OnEditorDeferredValidate;
            UnityEditor.EditorApplication.delayCall += OnEditorDeferredValidate;
        }
    }

    private void OnEditorDeferredValidate()
    {
        if (this == null)
            return;

        if (SkipHierarchyMigrate)
        {
            CacheHierarchyReferences();
            return;
        }

        EnsureHierarchy(migrateLayout: true);
        RebuildMask();
        UpdateScrollbarVisual();
    }
#endif
}
