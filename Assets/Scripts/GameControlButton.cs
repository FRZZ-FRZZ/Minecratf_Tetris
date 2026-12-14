using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 场景实体操控按钮：挂在带 Collider/Collider2D 的方块或精灵上，点击调用 GameController 对应 Input*。
/// 「编辑布局」在鼠标抬起时切换编辑模式（避免按下瞬间父碰撞箱启用抢走事件）。
/// </summary>
[AddComponentMenu("Tetris/Game Control Button")]
public class GameControlButton : MonoBehaviour
{
    public enum ActionType
    {
        [InspectorName("左移")] MoveLeft = 0,
        [InspectorName("右移")] MoveRight = 1,
        [InspectorName("顺时针旋转")] RotateClockwise = 2,
        [InspectorName("软降")] SoftDrop = 3,
        [InspectorName("硬降(兼开局/重开)")] HardDrop = 4,
        [InspectorName("空占位")] None = 5,
        [InspectorName("编辑布局")] ToggleLayoutEdit = 6,
        [InspectorName("设置")] ToggleSettings = 7,
        [InspectorName("退出设置")] CloseSettings = 8,
        [InspectorName("切换OreUI显示")] ToggleOreuiVisibility = 9,
        [InspectorName("成就")] ToggleAchievements = 10,
        [InspectorName("退出成就墙")] CloseAchievements = 11,
        [InspectorName("音量设置")] ToggleVolumeSettings = 12,
        [InspectorName("返回设置")] BackToSettings = 13,
        [InspectorName("重新开始(结算本局)")] RestartMatch = 14,
        [InspectorName("更多设置")] ToggleMoreSettings = 15,
        [InspectorName("逆时针旋转")] RotateCounterClockwise = 16,
    }

    [Header("绑定")]
    [ChineseLabel("游戏 UI 总控")]
    [SerializeField] private GameUI gameUI;

    [ChineseLabel("游戏控制器")]
    [SerializeField] private GameController gameController;

    [ChineseLabel("按钮功能")]
    [SerializeField] private ActionType action = ActionType.HardDrop;

    public ActionType Action => action;

    public Sprite PressedSprite => pressedSprite;

    [Header("图标")]
    [ChineseLabel("精灵渲染")]
    [SerializeField] private SpriteRenderer spriteRenderer;

    [ChineseLabel("默认图标")]
    [SerializeField] private Sprite normalSprite;

    [ChineseLabel("按下图标")]
    [SerializeField] private Sprite pressedSprite;

    [Header("编辑布局")]
    [ChineseLabel("长按重置布局(秒)")]
    [SerializeField, Min(0.5f)] private float layoutResetHoldSeconds = 3f;

    private const int MousePointerId = -1;

    private static readonly Dictionary<int, GameControlButton> PointerOwners =
        new Dictionary<int, GameControlButton>();

    private static bool IgnoreMouseUntilRelease;

    private bool _held;
    private bool _pointerDown;
    private bool _keyboardDown;
    private bool _toggleArmed;
    private bool _layoutResetTriggered;
    private float _toggleHoldTime;
    private Collider _editOnlyCollider3D;
    private Collider2D _editOnlyCollider2D;
    private GameControlButton _layoutEditButton;
    private Vector3 _iconBaseLocalScale = Vector3.one;
    private bool _iconBaseScaleCaptured;
    private int _activePointerId = int.MinValue;

    /// <summary>多指触摸路由：由 GameUI 每帧调用，避免 OnMouse* 只认第一根手指。</summary>
    public static void ProcessPointerInput(Camera camera)
    {
        if (camera == null)
            camera = Camera.main;
        if (camera == null)
            return;

        // 同一帧可能同时有 Began+Ended（轻点）。必须先按下再抬起，否则抬起被丢掉、或轻点从未落到方块。
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (touch.phase == TouchPhase.Began)
                BeginPointer(camera, touch.fingerId, touch.position);
            else if (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary)
                CheckPointerMovedOff(camera, touch.fingerId, touch.position);
        }

        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                ReleasePointer(touch.fingerId);
        }

        if (Input.touchCount > 0)
        {
            IgnoreMouseUntilRelease = true;
            return;
        }

        if (IgnoreMouseUntilRelease)
        {
            if (!Input.GetMouseButton(0))
                IgnoreMouseUntilRelease = false;
            return;
        }

        if (Input.GetMouseButtonDown(0))
            BeginPointer(camera, MousePointerId, Input.mousePosition);
        else if (Input.GetMouseButton(0))
            CheckPointerMovedOff(camera, MousePointerId, Input.mousePosition);
        else if (Input.GetMouseButtonUp(0))
            ReleasePointer(MousePointerId);
    }

    private static void BeginPointer(Camera camera, int pointerId, Vector2 screenPosition)
    {
        if (PointerOwners.ContainsKey(pointerId))
            return;

        GameControlButton button = RaycastButton(camera, screenPosition);
        if (button == null)
            return;

        PointerOwners[pointerId] = button;
        if (!button.PointerDown(pointerId))
            PointerOwners.Remove(pointerId);
    }

    private static void ReleasePointer(int pointerId)
    {
        if (!PointerOwners.TryGetValue(pointerId, out GameControlButton button))
            return;

        PointerOwners.Remove(pointerId);
        button.PointerUp(pointerId);
    }

    private static void CheckPointerMovedOff(Camera camera, int pointerId, Vector2 screenPosition)
    {
        if (!PointerOwners.TryGetValue(pointerId, out GameControlButton button))
            return;
        if (!IsToggleAction(button.action))
            return;

        GameControlButton current = RaycastButton(camera, screenPosition);
        if (current == button)
            return;

        PointerOwners.Remove(pointerId);
        button.PointerCancel(pointerId);
    }

    private static GameControlButton RaycastButton(Camera camera, Vector2 screenPosition)
    {
        Vector2 world2D = ScreenToWorld2D(camera, screenPosition);
        var filter = new ContactFilter2D
        {
            useTriggers = true,
            useDepth = false,
            useLayerMask = false,
        };

        Collider2D[] hits2D = new Collider2D[16];
        int count2D = Physics2D.OverlapPoint(world2D, filter, hits2D);
        GameControlButton best = null;
        int bestOrder = int.MinValue;

        for (int i = 0; i < count2D; i++)
        {
            Collider2D col = hits2D[i];
            if (col == null)
                continue;

            GameControlButton button = col.GetComponentInParent<GameControlButton>();
            if (button == null || !button.isActiveAndEnabled)
                continue;

            int order = 0;
            SpriteRenderer sr = button.spriteRenderer;
            if (sr == null)
                sr = button.GetComponent<SpriteRenderer>();
            if (sr == null)
                sr = button.GetComponentInChildren<SpriteRenderer>(true);
            if (sr != null)
                order = sr.sortingOrder;

            if (best == null || order >= bestOrder)
            {
                best = button;
                bestOrder = order;
            }
        }

        if (best != null)
            return best;

        Ray ray = camera.ScreenPointToRay(screenPosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, 5000f))
            return null;

        return hit.collider.GetComponentInParent<GameControlButton>();
    }

    private static Vector2 ScreenToWorld2D(Camera camera, Vector2 screenPosition)
    {
        float depth = Mathf.Abs(camera.transform.position.z);
        if (depth < 0.01f)
            depth = 10f;

        Vector3 screen = new Vector3(screenPosition.x, screenPosition.y, depth);
        Vector3 world = camera.ScreenToWorldPoint(screen);
        return new Vector2(world.x, world.y);
    }

    private static bool IsToggleAction(ActionType type) =>
        type == ActionType.ToggleLayoutEdit ||
        type == ActionType.ToggleSettings ||
        type == ActionType.ToggleAchievements ||
        type == ActionType.ToggleOreuiVisibility ||
        type == ActionType.ToggleVolumeSettings ||
        type == ActionType.ToggleMoreSettings;

    private static void UnregisterAllPointersFor(GameControlButton button)
    {
        if (button == null)
            return;

        var remove = new List<int>();
        foreach (KeyValuePair<int, GameControlButton> pair in PointerOwners)
        {
            if (pair.Value == button)
                remove.Add(pair.Key);
        }

        for (int i = 0; i < remove.Count; i++)
            PointerOwners.Remove(remove[i]);

        button._activePointerId = int.MinValue;
    }

    private bool PointerDown(int pointerId)
    {
        if (_activePointerId != int.MinValue)
            return false;

        if (action == ActionType.ToggleOreuiVisibility && !LayoutEditMode.IsEditing)
            return false;

        if (action == ActionType.CloseSettings && !SettingsMode.IsOpen)
            return false;

        if (action == ActionType.CloseAchievements && !AchievementViewMode.IsOpen)
            return false;

        if (action == ActionType.BackToSettings &&
            !VolumeSettingsMode.IsOpen &&
            !MoreSettingsMode.IsOpen)
            return false;

        if (action == ActionType.RestartMatch && !SettingsMode.IsOpen)
            return false;

        if (ShouldIgnoreGameplayInput())
            return false;

        _activePointerId = pointerId;
        ApplyPressedVisual();

        if (action == ActionType.ToggleLayoutEdit)
        {
            _toggleArmed = true;
            _layoutResetTriggered = false;
            _toggleHoldTime = 0f;
            return true;
        }

        if (action == ActionType.ToggleSettings)
        {
            _toggleArmed = true;
            _layoutResetTriggered = false;
            _toggleHoldTime = 0f;
            return true;
        }

        if (action == ActionType.ToggleAchievements)
        {
            _toggleArmed = true;
            _layoutResetTriggered = false;
            _toggleHoldTime = 0f;
            return true;
        }

        if (action == ActionType.ToggleVolumeSettings)
        {
            _toggleArmed = true;
            _layoutResetTriggered = false;
            _toggleHoldTime = 0f;
            return true;
        }

        if (action == ActionType.ToggleMoreSettings)
        {
            _toggleArmed = true;
            _layoutResetTriggered = false;
            _toggleHoldTime = 0f;
            return true;
        }

        if (action == ActionType.ToggleOreuiVisibility)
        {
            if (!LayoutEditMode.IsEditing)
                return false;
            _toggleArmed = true;
            _layoutResetTriggered = false;
            _toggleHoldTime = 0f;
            return true;
        }

        if (action == ActionType.CloseSettings)
            return true;

        if (action == ActionType.CloseAchievements)
            return true;

        if (action == ActionType.BackToSettings)
            return true;

        if (action == ActionType.RestartMatch)
            return true;

        Press();
        return true;
    }

    private void PointerUp(int pointerId)
    {
        if (_activePointerId != pointerId)
            return;

        _activePointerId = int.MinValue;

        if (_toggleArmed && action == ActionType.ToggleLayoutEdit)
        {
            bool resetOnly = _layoutResetTriggered;
            ClearToggleArm();

            if (resetOnly)
            {
                RestoreVisual();
                RefreshToggleEditVisual();
                return;
            }

            LayoutEditMode.Toggle();
            if (LayoutEditMode.IsEditing &&
                FindObjectOfType<LayoutDraggableGroup>() == null)
            {
                Debug.LogWarning(
                    "[编辑布局] 已进入编辑模式，但场景中没有 Layout Draggable Group。" +
                    "请在 OreUI 父物体上添加该组件与碰撞箱。",
                    this);
            }

            RefreshToggleEditVisual();
            return;
        }

        if (_toggleArmed && action == ActionType.ToggleSettings)
        {
            ClearToggleArm();

            if (LayoutEditMode.IsEditing)
                LayoutEditMode.SetEditing(false);
            else
                SettingsMode.Toggle();

            RefreshToggleSettingsVisual();
            RestoreVisual();
            return;
        }

        if (_toggleArmed && action == ActionType.ToggleAchievements)
        {
            ClearToggleArm();
            AchievementViewMode.Toggle();
            RefreshToggleAchievementsVisual();
            RestoreVisual();
            return;
        }

        if (_toggleArmed && action == ActionType.ToggleVolumeSettings)
        {
            ClearToggleArm();
            VolumeSettingsMode.Toggle();
            RefreshToggleVolumeSettingsVisual();
            RestoreVisual();
            return;
        }

        if (_toggleArmed && action == ActionType.ToggleMoreSettings)
        {
            ClearToggleArm();
            MoreSettingsMode.Toggle();
            RefreshToggleMoreSettingsVisual();
            RestoreVisual();
            return;
        }

        if (_toggleArmed && action == ActionType.ToggleOreuiVisibility)
        {
            ClearToggleArm();
            LayoutEditMode.ToggleOreuiVisible();
            RefreshToggleOreuiVisual();
            RestoreVisual();
            return;
        }

        if (action == ActionType.CloseSettings)
        {
            RestoreVisual();
            if (SettingsMode.IsOpen)
                SettingsMode.SetOpen(false);
            return;
        }

        if (action == ActionType.CloseAchievements)
        {
            RestoreVisual();
            if (AchievementViewMode.IsOpen)
                SettingsMode.SetOpen(true);
            return;
        }

        if (action == ActionType.BackToSettings)
        {
            RestoreVisual();
            VolumeSettingsCameraPan.EnsureInScene();
            MoreSettingsCameraPan.EnsureInScene();
            if (MoreSettingsMode.IsOpen)
                MoreSettingsMode.SetOpen(false);
            else if (VolumeSettingsMode.IsOpen)
                VolumeSettingsMode.SetOpen(false);
            if (!SettingsMode.IsOpen)
                SettingsMode.SetOpen(true);
            return;
        }

        if (action == ActionType.RestartMatch)
        {
            RestoreVisual();
            Resolve();
            gameController?.InputSettleAndRestart();
            return;
        }

        ClearToggleArm();
        ReleaseIfHeld();
        RestoreVisual();
        RefreshToggleEditVisual();
    }

    private void PointerCancel(int pointerId)
    {
        if (_activePointerId != pointerId)
            return;

        _activePointerId = int.MinValue;

        if (_toggleArmed &&
            (action == ActionType.ToggleLayoutEdit ||
             action == ActionType.ToggleSettings ||
             action == ActionType.ToggleAchievements ||
             action == ActionType.ToggleVolumeSettings ||
             action == ActionType.ToggleMoreSettings ||
             action == ActionType.ToggleOreuiVisibility))
        {
            ClearToggleArm();
            RestoreVisual();
            RefreshToggleEditVisual();
            RefreshToggleSettingsVisual();
            RefreshToggleAchievementsVisual();
            RefreshToggleVolumeSettingsVisual();
            RefreshToggleMoreSettingsVisual();
            RefreshToggleOreuiVisual();
            return;
        }

        ReleaseIfHeld();
        RestoreVisual();
        RefreshToggleEditVisual();
    }

    private void OnEnable()
    {
        LayoutEditMode.Changed += OnLayoutEditModeChanged;
        LayoutEditMode.OreuiVisibilityChanged += OnOreuiVisibilityChanged;
        SettingsMode.Changed += OnSettingsModeChanged;
        AchievementViewMode.Changed += OnAchievementViewModeChanged;
        VolumeSettingsMode.Changed += OnVolumeSettingsModeChanged;
        MoreSettingsMode.Changed += OnMoreSettingsModeChanged;
        RefreshLayoutEditOnlyVisibility();
    }

    private void OnDisable()
    {
        LayoutEditMode.Changed -= OnLayoutEditModeChanged;
        LayoutEditMode.OreuiVisibilityChanged -= OnOreuiVisibilityChanged;
        SettingsMode.Changed -= OnSettingsModeChanged;
        AchievementViewMode.Changed -= OnAchievementViewModeChanged;
        VolumeSettingsMode.Changed -= OnVolumeSettingsModeChanged;
        MoreSettingsMode.Changed -= OnMoreSettingsModeChanged;
        UnregisterAllPointersFor(this);
        ClearToggleArm();
        ReleaseIfHeld();
        RestoreVisual();
    }

    private void Awake()
    {
        // Option 下常建名为 Volume 的按钮；未改功能时默认是硬降，点了不会开音量页
        if (action != ActionType.ToggleVolumeSettings &&
            string.Equals(gameObject.name, "Volume", System.StringComparison.OrdinalIgnoreCase))
        {
            action = ActionType.ToggleVolumeSettings;
        }

        if (action != ActionType.ToggleMoreSettings && IsMoreSettingsButtonName(gameObject.name))
            action = ActionType.ToggleMoreSettings;

        if (action != ActionType.RestartMatch && IsRestartButtonName(gameObject.name))
            action = ActionType.RestartMatch;

        Resolve();
        CaptureNormalSpriteIfNeeded();
        CaptureIconBaseLocalScale();
        ApplyNormalVisual();
        RefreshToggleEditVisual();
        RefreshToggleSettingsVisual();
        RefreshToggleAchievementsVisual();
        RefreshToggleVolumeSettingsVisual();
        RefreshToggleMoreSettingsVisual();
        RefreshLayoutEditOnlyVisibility();
    }

    private void Update()
    {
        if (!_toggleArmed || action != ActionType.ToggleLayoutEdit || _layoutResetTriggered)
            return;

        _toggleHoldTime += Time.deltaTime;
        if (_toggleHoldTime < Mathf.Max(0.5f, layoutResetHoldSeconds))
            return;

        _layoutResetTriggered = true;
        LayoutDraggableGroup.ResetAllToSceneLayout();
    }

    /// <summary>取消当前按住输入。</summary>
    public void CancelPress()
    {
        UnregisterAllPointersFor(this);
        ClearToggleArm();
        ReleaseIfHeld();
        _keyboardDown = false;
        RestoreVisual();
        RefreshToggleEditVisual();
        RefreshToggleSettingsVisual();
        RefreshToggleAchievementsVisual();
        RefreshToggleVolumeSettingsVisual();
        RefreshToggleMoreSettingsVisual();
        RefreshLayoutEditOnlyVisibility();
    }

    /// <summary>由 GameUI 总控下发绑定。</summary>
    public void Bind(GameUI ui, GameController controller)
    {
        if (ui != null)
            gameUI = ui;
        if (controller != null)
            gameController = controller;
    }

    private void ClearToggleArm()
    {
        _toggleArmed = false;
        _layoutResetTriggered = false;
        _toggleHoldTime = 0f;
    }

    /// <summary>键盘按下/松开时同步按钮贴图（不重复触发 Input*）。</summary>
    public void SetKeyboardPressedVisual(bool pressed)
    {
        if (action == ActionType.None ||
            action == ActionType.ToggleLayoutEdit ||
            action == ActionType.ToggleSettings ||
            action == ActionType.ToggleAchievements ||
            action == ActionType.ToggleVolumeSettings ||
            action == ActionType.ToggleMoreSettings ||
            action == ActionType.CloseSettings ||
            action == ActionType.CloseAchievements ||
            action == ActionType.BackToSettings ||
            action == ActionType.ToggleOreuiVisibility)
            return;

        Resolve();
        CaptureNormalSpriteIfNeeded();

        if (pressed)
        {
            _keyboardDown = true;
            if (spriteRenderer != null && pressedSprite != null)
                spriteRenderer.sprite = pressedSprite;
            return;
        }

        _keyboardDown = false;
        if (_pointerDown)
            return;

        ApplyNormalVisual();
        RefreshToggleEditVisual();
    }

    private void OnLayoutEditModeChanged(bool _)
    {
        RefreshToggleEditVisual();
        RefreshToggleSettingsVisual();
        RefreshLayoutEditOnlyVisibility();
    }

    private void OnOreuiVisibilityChanged(bool _)
    {
        RefreshToggleOreuiVisual();
    }

    private void OnSettingsModeChanged(bool _)
    {
        RefreshToggleSettingsVisual();
        RefreshToggleVolumeSettingsVisual();
        RefreshToggleMoreSettingsVisual();
    }

    private void OnAchievementViewModeChanged(bool _)
    {
        RefreshToggleAchievementsVisual();
    }

    private void OnVolumeSettingsModeChanged(bool _)
    {
        RefreshToggleVolumeSettingsVisual();
    }

    private void OnMoreSettingsModeChanged(bool _)
    {
        RefreshToggleMoreSettingsVisual();
    }

    private bool ShouldIgnoreGameplayInput()
    {
        if (LayoutDraggableGroup.IsAnyDragging)
            return true;
        if (LayoutEditMode.IsEditing &&
            action != ActionType.ToggleLayoutEdit &&
            action != ActionType.ToggleOreuiVisibility &&
            action != ActionType.ToggleSettings)
            return true;
        if (SettingsMode.IsOpen &&
            action != ActionType.ToggleSettings &&
            action != ActionType.CloseSettings &&
            action != ActionType.ToggleVolumeSettings &&
            action != ActionType.ToggleMoreSettings &&
            action != ActionType.BackToSettings &&
            action != ActionType.RestartMatch &&
            IsGameplayAction(action))
            return true;
        if (AchievementViewMode.IsOpen &&
            action != ActionType.ToggleAchievements &&
            action != ActionType.CloseAchievements &&
            IsGameplayAction(action))
            return true;
        return false;
    }

    private static bool IsGameplayAction(ActionType type) =>
        type == ActionType.MoveLeft ||
        type == ActionType.MoveRight ||
        type == ActionType.RotateClockwise ||
        type == ActionType.RotateCounterClockwise ||
        type == ActionType.SoftDrop ||
        type == ActionType.HardDrop;

    private void Press()
    {
        if (ShouldIgnoreGameplayInput())
            return;

        if (action == ActionType.None ||
            action == ActionType.ToggleLayoutEdit ||
            action == ActionType.ToggleSettings ||
            action == ActionType.ToggleAchievements ||
            action == ActionType.ToggleVolumeSettings ||
            action == ActionType.ToggleMoreSettings ||
            action == ActionType.CloseSettings ||
            action == ActionType.CloseAchievements ||
            action == ActionType.BackToSettings ||
            action == ActionType.RestartMatch ||
            action == ActionType.ToggleOreuiVisibility)
            return;

        Resolve();
        if (gameController == null)
            return;

        switch (action)
        {
            case ActionType.MoveLeft:
                gameController.InputMoveLeftPressed();
                _held = true;
                break;
            case ActionType.MoveRight:
                gameController.InputMoveRightPressed();
                _held = true;
                break;
            case ActionType.RotateClockwise:
                gameController.InputRotateCwPressed();
                _held = true;
                break;
            case ActionType.RotateCounterClockwise:
                gameController.InputRotateCcwPressed();
                _held = true;
                break;
            case ActionType.SoftDrop:
                gameController.InputSoftDropPressed();
                _held = true;
                break;
            case ActionType.HardDrop:
                gameController.InputHardDropOrConfirm();
                break;
        }
    }

    private void ReleaseIfHeld()
    {
        if (!_held)
            return;
        _held = false;

        if (gameController == null)
            return;

        switch (action)
        {
            case ActionType.MoveLeft:
                gameController.InputMoveLeftReleased();
                break;
            case ActionType.MoveRight:
                gameController.InputMoveRightReleased();
                break;
            case ActionType.RotateClockwise:
                gameController.InputRotateCwReleased();
                break;
            case ActionType.RotateCounterClockwise:
                gameController.InputRotateCcwReleased();
                break;
            case ActionType.SoftDrop:
                gameController.InputSoftDropReleased();
                break;
        }
    }

    private void ApplyPressedVisual()
    {
        _pointerDown = true;
        if (spriteRenderer == null)
            return;

        if (action == ActionType.ToggleSettings && LayoutEditMode.IsEditing)
        {
            Sprite editPressed = GetLayoutEditPressedSprite();
            if (editPressed != null)
                ApplySpritePreservingNormalDisplaySize(editPressed);
            return;
        }

        if (pressedSprite == null)
            return;

        spriteRenderer.sprite = pressedSprite;
        if (action == ActionType.ToggleSettings)
            RestoreIconLocalScale();
    }

    private void RestoreVisual()
    {
        if (!_pointerDown)
            return;
        _pointerDown = false;

        // 键盘仍按着时保持按下贴图
        if (_keyboardDown)
        {
            if (spriteRenderer != null && pressedSprite != null)
                spriteRenderer.sprite = pressedSprite;
            return;
        }

        RefreshToggleVisualForAction();
        if (!UsesToggleVisualRefresh())
            ApplyNormalVisual();
    }

    private bool UsesToggleVisualRefresh() =>
        action == ActionType.ToggleSettings ||
        action == ActionType.ToggleLayoutEdit ||
        action == ActionType.ToggleAchievements ||
        action == ActionType.ToggleVolumeSettings ||
        action == ActionType.ToggleMoreSettings ||
        action == ActionType.ToggleOreuiVisibility;

    private void RefreshToggleVisualForAction()
    {
        switch (action)
        {
            case ActionType.ToggleSettings:
                RefreshToggleSettingsVisual();
                break;
            case ActionType.ToggleAchievements:
                RefreshToggleAchievementsVisual();
                break;
            case ActionType.ToggleVolumeSettings:
                RefreshToggleVolumeSettingsVisual();
                break;
            case ActionType.ToggleMoreSettings:
                RefreshToggleMoreSettingsVisual();
                break;
            case ActionType.ToggleLayoutEdit:
                RefreshToggleEditVisual();
                break;
            case ActionType.ToggleOreuiVisibility:
                RefreshToggleOreuiVisual();
                break;
        }
    }

    private void ApplyNormalVisual()
    {
        if (spriteRenderer == null || normalSprite == null)
            return;

        spriteRenderer.sprite = normalSprite;
        if (action == ActionType.ToggleSettings)
            RestoreIconLocalScale();
    }

    private void CaptureIconBaseLocalScale()
    {
        if (_iconBaseScaleCaptured || spriteRenderer == null)
            return;

        _iconBaseLocalScale = spriteRenderer.transform.localScale;
        _iconBaseScaleCaptured = true;
    }

    /// <summary>换用其它按钮的贴图时，按默认图标的显示尺寸缩放，避免大小不一致。</summary>
    private void ApplySpritePreservingNormalDisplaySize(Sprite sprite)
    {
        if (spriteRenderer == null || sprite == null)
            return;

        CaptureIconBaseLocalScale();
        spriteRenderer.sprite = sprite;

        if (normalSprite == null || sprite == normalSprite)
        {
            RestoreIconLocalScale();
            return;
        }

        Vector2 normalSize = normalSprite.bounds.size;
        Vector2 targetSize = sprite.bounds.size;
        if (targetSize.x <= 0f || targetSize.y <= 0f)
            return;

        float sx = normalSize.x / targetSize.x;
        float sy = normalSize.y / targetSize.y;
        spriteRenderer.transform.localScale = new Vector3(
            _iconBaseLocalScale.x * sx,
            _iconBaseLocalScale.y * sy,
            _iconBaseLocalScale.z);
    }

    private void RestoreIconLocalScale()
    {
        if (!_iconBaseScaleCaptured || spriteRenderer == null)
            return;

        spriteRenderer.transform.localScale = _iconBaseLocalScale;
    }

    /// <summary>编辑布局开启时，切换键保持按下贴图作为状态提示。</summary>
    private void RefreshToggleEditVisual()
    {
        if (action != ActionType.ToggleLayoutEdit)
            return;
        if (spriteRenderer == null)
            return;

        if (LayoutEditMode.IsEditing && pressedSprite != null)
            spriteRenderer.sprite = pressedSprite;
        else if (normalSprite != null)
            spriteRenderer.sprite = normalSprite;
    }

    /// <summary>设置界面开启时用自身按下图标；编辑按键位置时用「编辑布局」的按下图标。</summary>
    private void RefreshToggleSettingsVisual()
    {
        if (action != ActionType.ToggleSettings)
            return;
        if (spriteRenderer == null)
            return;

        if (LayoutEditMode.IsEditing)
        {
            Sprite editPressed = GetLayoutEditPressedSprite();
            if (editPressed != null)
                ApplySpritePreservingNormalDisplaySize(editPressed);
            else if (normalSprite != null)
                ApplyNormalVisual();
            return;
        }

        if (SettingsMode.IsOpen && pressedSprite != null)
        {
            spriteRenderer.sprite = pressedSprite;
            RestoreIconLocalScale();
        }
        else
            ApplyNormalVisual();
    }

    /// <summary>成就列表开启时，成就键保持按下贴图作为状态提示。</summary>
    private void RefreshToggleAchievementsVisual()
    {
        if (action != ActionType.ToggleAchievements)
            return;
        if (spriteRenderer == null)
            return;

        if (AchievementViewMode.IsOpen && pressedSprite != null)
            spriteRenderer.sprite = pressedSprite;
        else if (normalSprite != null)
            spriteRenderer.sprite = normalSprite;
    }

    /// <summary>音量设置开启时，音量键保持按下贴图作为状态提示。</summary>
    private void RefreshToggleVolumeSettingsVisual()
    {
        if (action != ActionType.ToggleVolumeSettings)
            return;
        if (spriteRenderer == null)
            return;

        if (VolumeSettingsMode.IsOpen && pressedSprite != null)
            spriteRenderer.sprite = pressedSprite;
        else if (normalSprite != null)
            spriteRenderer.sprite = normalSprite;
    }

    /// <summary>更多设置开启时，更多设置键保持按下贴图作为状态提示。</summary>
    private void RefreshToggleMoreSettingsVisual()
    {
        if (action != ActionType.ToggleMoreSettings)
            return;
        if (spriteRenderer == null)
            return;

        if (MoreSettingsMode.IsOpen && pressedSprite != null)
            spriteRenderer.sprite = pressedSprite;
        else if (normalSprite != null)
            spriteRenderer.sprite = normalSprite;
    }

    private Sprite GetLayoutEditPressedSprite()
    {
        ResolveLayoutEditButton();
        return _layoutEditButton != null ? _layoutEditButton.PressedSprite : null;
    }

    private void ResolveLayoutEditButton()
    {
        if (_layoutEditButton != null)
            return;

        var buttons = FindObjectsOfType<GameControlButton>();
        for (int i = 0; i < buttons.Length; i++)
        {
            GameControlButton btn = buttons[i];
            if (btn != this && btn.Action == ActionType.ToggleLayoutEdit)
            {
                _layoutEditButton = btn;
                return;
            }
        }
    }

    /// <summary>编辑布局时，OreUI 隐藏则保持按下贴图。</summary>
    private void RefreshToggleOreuiVisual()
    {
        if (action != ActionType.ToggleOreuiVisibility)
            return;
        if (spriteRenderer == null || !LayoutEditMode.IsEditing)
            return;

        if (!LayoutEditMode.IsOreuiVisible && pressedSprite != null)
            spriteRenderer.sprite = pressedSprite;
        else if (normalSprite != null)
            spriteRenderer.sprite = normalSprite;
    }

    /// <summary>「切换OreUI显示」仅在编辑按键位置时可见、可点。</summary>
    private void RefreshLayoutEditOnlyVisibility()
    {
        if (action != ActionType.ToggleOreuiVisibility)
            return;

        bool show = LayoutEditMode.IsEditing;
        CacheEditOnlyColliders();

        if (spriteRenderer != null)
            spriteRenderer.enabled = show;

        if (_editOnlyCollider3D != null)
            _editOnlyCollider3D.enabled = show;
        if (_editOnlyCollider2D != null)
            _editOnlyCollider2D.enabled = show;

        if (show)
            RefreshToggleOreuiVisual();
    }

    private void CacheEditOnlyColliders()
    {
        if (_editOnlyCollider3D == null)
            _editOnlyCollider3D = GetComponent<Collider>();
        if (_editOnlyCollider2D == null)
            _editOnlyCollider2D = GetComponent<Collider2D>();
    }

    private void CaptureNormalSpriteIfNeeded()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>(true);

        if (normalSprite == null && spriteRenderer != null)
            normalSprite = spriteRenderer.sprite;
    }

    private static bool IsRestartButtonName(string name)
    {
        if (string.IsNullOrEmpty(name))
            return false;

        return string.Equals(name, "Restart", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "RestartMatch", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "重新开始", System.StringComparison.Ordinal);
    }

    private static bool IsMoreSettingsButtonName(string name)
    {
        if (string.IsNullOrEmpty(name))
            return false;

        return string.Equals(name, "MoreSettings", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "More", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "更多设置", System.StringComparison.Ordinal);
    }

    private void Resolve()
    {
        if (gameUI == null)
            gameUI = GetComponentInParent<GameUI>();

        if (gameController == null && gameUI != null)
            gameController = gameUI.Controller;

        if (gameController == null)
            gameController = FindObjectOfType<GameController>();

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer == null)
                spriteRenderer = GetComponentInChildren<SpriteRenderer>(true);
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (layoutResetHoldSeconds < 0.5f)
            layoutResetHoldSeconds = 0.5f;

        if (GetComponent<Collider>() == null && GetComponent<Collider2D>() == null)
            Debug.LogWarning("GameControlButton 需要 Collider 或 Collider2D 才能点击。", this);

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer == null)
                spriteRenderer = GetComponentInChildren<SpriteRenderer>(true);
        }

        if (normalSprite == null && spriteRenderer != null)
            normalSprite = spriteRenderer.sprite;
    }
#endif
}
