using UnityEngine;

/// <summary>
/// 游戏 UI 总控：汇总底部文字与场景操控按钮，统一绑定 GameController。
/// </summary>
[AddComponentMenu("Tetris/Game UI")]
[DefaultExecutionOrder(-200)]
public class GameUI : MonoBehaviour
{
    [Header("绑定")]
    [ChineseLabel("游戏控制器")]
    [SerializeField] private GameController gameController;

    [ChineseLabel("底部文字")]
    [SerializeField] private BottomText bottomText;

    [ChineseLabel("操控按钮列表")]
    [SerializeField] private GameControlButton[] controlButtons;

    [Header("输入")]
    [ChineseLabel("触控检测摄像机")]
    [SerializeField] private Camera pointerCamera;

    /// <summary>失败出现动画播完后才可重开；开始文案显示后即可开始。</summary>
    public bool CanAcceptAction =>
        bottomText != null && bottomText.CanAcceptAction;

    public bool IsSettingsOpen => SettingsMode.IsOpen;

    public bool IsAchievementViewOpen => AchievementViewMode.IsOpen;

    public bool IsVolumeSettingsOpen => VolumeSettingsMode.IsOpen;

    public bool IsMoreSettingsOpen => MoreSettingsMode.IsOpen;

    public BottomText BottomText => bottomText;

    public GameController Controller => gameController;

    private void Awake()
    {
        Resolve();
        WireButtons();
        VolumeSettingsCameraPan.EnsureInScene(pointerCamera != null ? pointerCamera : Camera.main);
        MoreSettingsCameraPan.EnsureInScene(pointerCamera != null ? pointerCamera : Camera.main);
    }

    private void OnEnable()
    {
        SettingsMode.Changed += OnSettingsModeChanged;
        AchievementViewMode.Changed += OnAchievementViewModeChanged;
        VolumeSettingsMode.Changed += OnVolumeSettingsModeChanged;
        MoreSettingsMode.Changed += OnMoreSettingsModeChanged;
        LayoutEditMode.Changed += OnLayoutEditModeChanged;
    }

    private void OnDisable()
    {
        SettingsMode.Changed -= OnSettingsModeChanged;
        AchievementViewMode.Changed -= OnAchievementViewModeChanged;
        VolumeSettingsMode.Changed -= OnVolumeSettingsModeChanged;
        MoreSettingsMode.Changed -= OnMoreSettingsModeChanged;
        LayoutEditMode.Changed -= OnLayoutEditModeChanged;
    }

    private void OnValidate()
    {
        Resolve();
    }

    private void OnSettingsModeChanged(bool open)
    {
        CancelAllControlButtons();
    }

    private void OnAchievementViewModeChanged(bool open)
    {
        CancelAllControlButtons();
    }

    private void OnVolumeSettingsModeChanged(bool open)
    {
        CancelAllControlButtons();
        if (!open)
            CancelVolumeSettingsInteraction();
    }

    private void OnMoreSettingsModeChanged(bool open)
    {
        CancelAllControlButtons();
        if (!open)
            MoreSettingsToggleItem.CancelAllInteraction();
    }

    private void OnLayoutEditModeChanged(bool editing)
    {
        CancelAllControlButtons();
    }

    private void Update()
    {
        Camera cam = pointerCamera != null ? pointerCamera : Camera.main;

        // 开屏未结束：挡住 Panel 下操控键，避免点穿遮挡层
        if (SplashOpeningController.BlocksGameplay)
        {
            CancelAllControlButtons();
            return;
        }

        GameControlButton.ProcessPointerInput(cam);

        if (MoreSettingsMode.IsOpen)
        {
            MoreSettingsToggleItem.ProcessPointerInput(cam);
            return;
        }

        // 音量设置页关闭时不跑滑条/图标/数值输入逻辑
        if (!VolumeSettingsMode.IsOpen)
            return;

        VolumeIconHoldAdjust.ProcessPointerInput(cam);
        VolumeValueInput.ProcessPointerInput(cam);
        VolumeSlider.ProcessPointerInput(cam);
    }

    private static void CancelVolumeSettingsInteraction()
    {
        VolumeIconHoldAdjust.CancelAllInteraction();
        VolumeValueInput.CancelAllInteraction();
        VolumeSlider.CancelAllInteraction();
    }

    public void ShowStartPrompt()
    {
        Resolve();
        if (bottomText != null)
            bottomText.ShowStartPrompt();
    }

    public void ShowFail()
    {
        Resolve();
        if (bottomText != null)
            bottomText.ShowFail();
    }

    public void Hide()
    {
        Resolve();
        if (bottomText != null)
            bottomText.Hide();
    }

    /// <summary>把控制器下发给所有操控按钮。</summary>
    public void WireButtons()
    {
        Resolve();
        if (controlButtons == null)
            return;

        for (int i = 0; i < controlButtons.Length; i++)
        {
            if (controlButtons[i] == null)
                continue;
            controlButtons[i].Bind(this, gameController);
        }
    }

    /// <summary>进入/退出设置时取消所有按住中的操控键。</summary>
    public void CancelAllControlButtons()
    {
        Resolve();
        if (controlButtons == null)
            return;

        for (int i = 0; i < controlButtons.Length; i++)
        {
            if (controlButtons[i] == null)
                continue;
            controlButtons[i].CancelPress();
        }
    }

    /// <summary>按键盘状态同步对应操控按钮的按下/默认贴图。</summary>
    public void SyncKeyboardButtonVisuals()
    {
        Resolve();
        if (controlButtons == null)
            return;

        // 与 GameController.PollKeyboard 映射一致；
        // Oreui_interact（顺时针）在 Q/E 任一旋转键按下时都切贴图，点击仍只顺时针。
        SetActionKeyboardVisual(GameControlButton.ActionType.MoveLeft, Input.GetKey(KeyCode.A));
        SetActionKeyboardVisual(GameControlButton.ActionType.MoveRight, Input.GetKey(KeyCode.D));
        SetActionKeyboardVisual(
            GameControlButton.ActionType.RotateClockwise,
            Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.E));
        SetActionKeyboardVisual(GameControlButton.ActionType.RotateCounterClockwise, Input.GetKey(KeyCode.E));
        SetActionKeyboardVisual(GameControlButton.ActionType.SoftDrop, Input.GetKey(KeyCode.S));
        SetActionKeyboardVisual(GameControlButton.ActionType.HardDrop, Input.GetKey(KeyCode.Space));
    }

    private void SetActionKeyboardVisual(GameControlButton.ActionType action, bool pressed)
    {
        if (controlButtons == null)
            return;

        for (int i = 0; i < controlButtons.Length; i++)
        {
            GameControlButton button = controlButtons[i];
            if (button == null || button.Action != action)
                continue;
            button.SetKeyboardPressedVisual(pressed);
        }
    }

    private void Resolve()
    {
        if (gameController == null)
            gameController = FindObjectOfType<GameController>();

        if (bottomText == null)
            bottomText = GetComponentInChildren<BottomText>(true);

        if (controlButtons == null || controlButtons.Length == 0)
            controlButtons = GetComponentsInChildren<GameControlButton>(true);
    }
}
