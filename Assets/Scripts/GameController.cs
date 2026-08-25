using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// 游戏控制器：按权重随机抽取形状，输入，旋转；水平/下落坐标由独立 Coordinator 管理。
/// 根节点绑在旋转中心上，下落只带动轴心，其它格子相对轴心偏移。
/// 锁定判定在每次旋转逻辑提交后结算（长按连转则延后到松手）。
/// </summary>
public class GameController : MonoBehaviour
{
    [Header("形状库")]
    [ChineseLabel("形状库选择器")]
    [SerializeField] private PieceShapeLibrarySelector shapeLibrarySelector;
    [ChineseLabel("游戏棋盘")]
    [SerializeField] private TetrisBoard board;
    [ChineseLabel("旋转动画")]
    [SerializeField] private PieceRotateAnimator rotateAnimator;
    [ChineseLabel("水平坐标")]
    [SerializeField] private PieceHorizontalCoordinator horizontalCoord;
    [ChineseLabel("下落坐标")]
    [SerializeField] private PieceFallCoordinator fallCoord;
    [ChineseLabel("锁定摄像机冲击")]
    [SerializeField] private LockCameraImpulse lockCameraImpulse;
    [ChineseLabel("音频总控")]
    [SerializeField] private AudioController audioController;
    [ChineseLabel("下一个形状预览")]
    [SerializeField] private NextPiecePreview nextPiecePreview;
    [Header("计分")]
    [ChineseLabel("积分板")]
    [SerializeField] private ScoreBoard scoreBoard;
    [ChineseLabel("当前分数")]
    [SerializeField, Min(0)] private int currentScore;
    [ChineseLabel("历史最高分")]
    [SerializeField] private HighScoreBoard highScoreBoard;
    [FormerlySerializedAs("gameOverUI")]
    [FormerlySerializedAs("gameUI")]
    [FormerlySerializedAs("bottomText")]
    [ChineseLabel("游戏 UI")]
    [SerializeField] private GameUI gameUI;
    [ChineseLabel("失败音效")]
    [SerializeField] private AudioClip[] gameOverSfxClips;
    [ChineseLabel("启用下落")]
    [SerializeField] private bool enableFalling = true;
    [ChineseLabel("下落间隔")]
    [SerializeField] private float fallInterval = 0.5f;
    [ChineseLabel("软降间隔")]
    [SerializeField, Min(0.02f)] private float softDropInterval = 0.08f;
    [ChineseLabel("锁定闪白时长")]
    [SerializeField, Min(0f)] private float lockFlashDuration = 0.15f;
    [Header("出生")]
    [ChineseLabel("出生轴心列（从1起）")]
    [SerializeField, Min(1)] private int spawnPivotColumn = 6;
    [Header("显示")]
    [ChineseLabel("不限显示帧率")]
    [SerializeField] private bool uncappedDisplayFrameRate;
    [ChineseLabel("显示目标帧率(0=屏幕刷新)")]
    [SerializeField, Min(0)] private int displayTargetFrameRate;
    [Header("调试")]
    [ChineseLabel("启用调试日志")]
    [SerializeField] private bool enableDebugLog = false;
    [ChineseLabel("打印下落间隔")]
    [SerializeField] private bool logFallInterval = false;
    [ChineseLabel("打印下落旋转抽搐")]
    [SerializeField] private bool logFallRotateJitter = false;
    [ChineseLabel("根节点跳变阈值(格)")]
    [SerializeField, Min(0.01f)] private float fallRotateRootJumpCells = 0.25f;
    [ChineseLabel("输出上一秒帧率")]
    [SerializeField] private bool logLastSecondFps;
    [Header("测试")]
    [ChineseLabel("启用Z键消除下方三行")]
    [SerializeField] private bool enableClearBottomThreeRowsTest;

    private PieceShape _queuedNext;
    private int _shapeDrawPoolVersion = -1;

    private PieceShape _activeShape;
    private PieceShape[] _orientations;
    private int _orientationIndex;
    private Sprite _activeSprite;
    private bool _softDropHeld;
    private bool _playing;
    private bool _waitingToStart;
    private bool _gameOver;
    private bool _busy;
    private bool _locking;
    private bool _rotateAnimating;
    private int _horizontalHoldDx;
    private float _horizontalHoldTimer;
    private bool _horizontalHoldRepeating;
    private bool _moveLeftHeld;
    private bool _moveRightHeld;
    /// <summary>1 = 顺时针，-1 = 逆时针，0 = 未按住。</summary>
    private int _rotateHoldDir;
    private float _rotateHoldTimer;
    private bool _rotateHoldRepeating;
    private bool _rotateCwHeld;
    private bool _rotateCcwHeld;
    private bool _softDropHeldInput;
    /// <summary>下落中旋转时，用当前本地坐标作起点，避免 Sync 拉回错位。</summary>
    private bool _fallRotateKeepLocals;
    private Transform _activeRoot;
    private readonly List<SpriteRenderer> _activeCells = new List<SpriteRenderer>();
    private static Sprite _whiteFlashSprite;
    private float _lastFallTime = -1f;
    private bool _debugHasRootSample;
    private Vector3 _debugLastRootLocal;
    private int _debugLastPivotX;
    private int _debugLastPivotY;
    private int _fpsFrameCount;
    private float _fpsWindowStart = -1f;

    /// <summary>上一完整统计窗口的帧率（仅 logLastSecondFps 开启时有意义）。</summary>
    public float LastSecondFps { get; private set; } = -1f;

    /// <summary>当前局内得分（与积分板同步）。</summary>
    public int CurrentScore => scoreBoard != null ? scoreBoard.Score : currentScore;

    private int PieceX => horizontalCoord != null ? horizontalCoord.LogicX : 0;
    private int PieceY => fallCoord != null ? fallCoord.LogicY : 0;
    private float GridX => horizontalCoord != null ? horizontalCoord.VisualX : 0f;
    private float GridY => fallCoord != null ? fallCoord.VisualY : 0f;
    private bool HorizontalAnimating => horizontalCoord != null && horizontalCoord.IsAnimating;
    private bool FallAnimating => fallCoord != null && fallCoord.IsAnimating;

    private void RefreshBusy()
    {
        _busy = HorizontalAnimating || FallAnimating || _rotateAnimating;
    }

    private void Awake()
    {
        // 移动端 Application.targetFrameRate=-1 约等于 30FPS；显示帧率与流体模拟频率分离配置
        GameDisplayLock.ApplyDisplayFrameRate(displayTargetFrameRate, uncappedDisplayFrameRate);

        ResolveReferences();

        EnsureShapeLibrariesReady();
        if (board != null && shapeLibrarySelector != null)
        {
            board.BindWaterEffect(shapeLibrarySelector.FindWaterEffect());
            LavaSpecialEffect lavaEffect = shapeLibrarySelector.FindLavaEffect();
            board.BindLavaEffect(lavaEffect);
            if (lavaEffect != null)
            {
                LavaWaterReactionRuntime.GetOrCreate(board)?.BindEffect(lavaEffect);
                LavaFireRuntime.GetOrCreate(board)?.BindEffect(lavaEffect);
                if (lavaEffect.FireProfile != null)
                {
                    board.EnsureFireRuntime(lavaEffect.FireProfile);
                    board.BindFireBurnSfx(lavaEffect.FireProfile);
                }
            }
        }
        PrepareQueuedNext();
    }

    private void Start()
    {
        ResolveReferences();

        if (board == null || board.Border == null)
        {
            Debug.LogError(
                "[GameController] Missing TetrisBoard / TetrisBoardBorder. " +
                "请把 TetrisBoardBorder 与 TetrisBoard 挂到场景中（可与 GameController 同物体或分开）。",
                this);
            return;
        }

        board.Initialize();
        EnsureActiveRoot();
        EnterWaitingToStart();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (Application.isPlaying && scoreBoard != null)
            scoreBoard.SetScore(currentScore, notifyAchievements: false);
    }
#endif

    private void OnEnable()
    {
        ResolveReferences();
        if (board != null)
            board.BoardChanged += OnBoardChanged;
        LayoutEditMode.Changed += OnLayoutEditModeChanged;
    }

    private void OnDisable()
    {
        if (board != null)
            board.BoardChanged -= OnBoardChanged;
        LayoutEditMode.Changed -= OnLayoutEditModeChanged;
    }

    private void OnLayoutEditModeChanged(bool editing)
    {
        if (!editing)
            return;

        ClearAllInputHolds();
        if (fallCoord != null)
            fallCoord.ScheduleNext(fallInterval);
    }

    private void OnBoardChanged(TetrisBoard changedBoard)
    {
        if (shapeLibrarySelector != null)
            shapeLibrarySelector.NotifyAfterBoardChanged(changedBoard);

        AchievementSystem.Instance?.NotifyBoardCompositionChanged(changedBoard);
    }

    private void ResolveReferences()
    {
        if (shapeLibrarySelector == null)
        {
            shapeLibrarySelector = GetComponent<PieceShapeLibrarySelector>();
            if (shapeLibrarySelector == null)
                shapeLibrarySelector = FindObjectOfType<PieceShapeLibrarySelector>();
        }

        if (board == null)
        {
            board = GetComponent<TetrisBoard>();
            if (board == null)
                board = FindObjectOfType<TetrisBoard>();
        }

        var border = FindObjectOfType<TetrisBoardBorder>();
        if (board == null && border != null)
            board = border.GetComponent<TetrisBoard>() ?? border.gameObject.AddComponent<TetrisBoard>();

        if (board != null)
            board.ResolveBorder(border);

        if (rotateAnimator == null)
        {
            rotateAnimator = GetComponent<PieceRotateAnimator>();
            if (rotateAnimator == null)
                rotateAnimator = FindObjectOfType<PieceRotateAnimator>();
            if (rotateAnimator == null)
                rotateAnimator = gameObject.AddComponent<PieceRotateAnimator>();
        }

        if (horizontalCoord == null)
        {
            horizontalCoord = GetComponent<PieceHorizontalCoordinator>();
            if (horizontalCoord == null)
                horizontalCoord = FindObjectOfType<PieceHorizontalCoordinator>();
        }

        if (fallCoord == null)
        {
            fallCoord = GetComponent<PieceFallCoordinator>();
            if (fallCoord == null)
                fallCoord = FindObjectOfType<PieceFallCoordinator>();
        }

        if (horizontalCoord != null)
            horizontalCoord.ResolveAnimator();
        else
            Debug.LogWarning("[GameController] 未找到 PieceHorizontalCoordinator，请在场景中手动挂载。", this);

        if (fallCoord != null)
            fallCoord.ResolveAnimator();
        else
            Debug.LogWarning("[GameController] 未找到 PieceFallCoordinator，请在场景中手动挂载。", this);

        if (lockCameraImpulse == null)
        {
            lockCameraImpulse = GetComponent<LockCameraImpulse>();
            if (lockCameraImpulse == null)
                lockCameraImpulse = FindObjectOfType<LockCameraImpulse>();
            if (lockCameraImpulse == null)
                lockCameraImpulse = gameObject.AddComponent<LockCameraImpulse>();
        }

        if (audioController == null)
        {
            audioController = GetComponent<AudioController>();
            if (audioController == null)
                audioController = FindObjectOfType<AudioController>();
        }

        if (audioController != null)
            audioController.ResolveChildren();

        if (nextPiecePreview == null)
            nextPiecePreview = FindObjectOfType<NextPiecePreview>();

        if (scoreBoard == null)
            scoreBoard = FindObjectOfType<ScoreBoard>();

        if (highScoreBoard == null)
            highScoreBoard = FindObjectOfType<HighScoreBoard>();

        if (gameUI == null)
            gameUI = FindObjectOfType<GameUI>();
    }

    private void Update()
    {
        TickFpsDebug();
        InvalidateQueuedNextIfDrawPoolChanged();

        if (SettingsMode.IsOpen || AchievementViewMode.IsOpen || LayoutEditMode.IsEditing)
            return;

        PollKeyboard();

        if (_waitingToStart || _gameOver)
            return;

        if (!_playing || _activeShape == null)
            return;

        TickHorizontalHold();
        TickRotateHold();
        HandleSoftDropHold();

        if (_locking)
            return;

        TryGravity();
    }

    private void TickFpsDebug()
    {
        if (!logLastSecondFps)
            return;

        _fpsFrameCount++;
        float now = Time.unscaledTime;
        if (_fpsWindowStart < 0f)
            _fpsWindowStart = now;

        float elapsed = now - _fpsWindowStart;
        if (elapsed < 1f)
            return;

        LastSecondFps = _fpsFrameCount / elapsed;
        Debug.Log($"[GameController] 显示帧率(上一秒): {LastSecondFps:F1} FPS", this);
        _fpsFrameCount = 0;
        _fpsWindowStart = now;
    }

    /// <summary>键盘映射到行为指令；虚拟按键请直接调下方 Input* 方法。</summary>
    private void PollKeyboard()
    {
        if (_waitingToStart)
        {
            if (Input.GetKeyDown(KeyCode.Space))
                InputStartGame();
            if (gameUI != null)
                gameUI.SyncKeyboardButtonVisuals();
            return;
        }

        if (_gameOver)
        {
            if (Input.GetKeyDown(KeyCode.Space))
                InputRestart();
            if (gameUI != null)
                gameUI.SyncKeyboardButtonVisuals();
            return;
        }

        if (!_playing)
        {
            if (gameUI != null)
                gameUI.SyncKeyboardButtonVisuals();
            return;
        }

        if (Input.GetKeyDown(KeyCode.A))
            InputMoveLeftPressed();
        if (Input.GetKeyUp(KeyCode.A))
            InputMoveLeftReleased();

        if (Input.GetKeyDown(KeyCode.D))
            InputMoveRightPressed();
        if (Input.GetKeyUp(KeyCode.D))
            InputMoveRightReleased();

        if (Input.GetKeyDown(KeyCode.Q))
            InputRotateCwPressed();
        if (Input.GetKeyUp(KeyCode.Q))
            InputRotateCwReleased();

        if (Input.GetKeyDown(KeyCode.E))
            InputRotateCcwPressed();
        if (Input.GetKeyUp(KeyCode.E))
            InputRotateCcwReleased();

        if (Input.GetKeyDown(KeyCode.S))
            InputSoftDropPressed();
        if (Input.GetKeyUp(KeyCode.S))
            InputSoftDropReleased();

        if (Input.GetKeyDown(KeyCode.Space))
            InputHardDrop();

        if (enableClearBottomThreeRowsTest && Input.GetKeyDown(KeyCode.Z))
            TryClearBottomThreeRowsTest();

        if (gameUI != null)
            gameUI.SyncKeyboardButtonVisuals();
    }

    private void TryClearBottomThreeRowsTest()
    {
        if (board == null || _locking)
            return;

        board.ClearBottomRows(3);
        InstantSettleAllFallingCells();
    }

    // —— 行为指令（虚拟按键可直接调用）——

    public void InputStartGame()
    {
        if (!_waitingToStart)
            return;
        if (gameUI != null && !gameUI.CanAcceptAction)
            return;
        BeginPlay();
    }

    public void InputMoveLeftPressed()
    {
        if (_waitingToStart || _gameOver || !_playing || _locking || _activeShape == null)
            return;

        _moveLeftHeld = true;
        _horizontalHoldDx = -1;
        _horizontalHoldTimer = 0f;
        _horizontalHoldRepeating = false;
        TryHorizontalMove(-1);
    }

    public void InputMoveLeftReleased()
    {
        _moveLeftHeld = false;
        if (_horizontalHoldDx < 0)
            ClearHorizontalHold();
    }

    public void InputMoveRightPressed()
    {
        if (_waitingToStart || _gameOver || !_playing || _locking || _activeShape == null)
            return;

        _moveRightHeld = true;
        _horizontalHoldDx = 1;
        _horizontalHoldTimer = 0f;
        _horizontalHoldRepeating = false;
        TryHorizontalMove(1);
    }

    public void InputMoveRightReleased()
    {
        _moveRightHeld = false;
        if (_horizontalHoldDx > 0)
            ClearHorizontalHold();
    }

    public void InputRotateCwPressed()
    {
        if (_waitingToStart || _gameOver || !_playing || _locking || _activeShape == null)
            return;

        _rotateCwHeld = true;
        _rotateHoldDir = 1;
        _rotateHoldTimer = 0f;
        _rotateHoldRepeating = false;
        TryRotate(clockwise: true);
    }

    public void InputRotateCwReleased()
    {
        _rotateCwHeld = false;
        if (_rotateHoldDir > 0)
            ClearRotateHold();
    }

    public void InputRotateCcwPressed()
    {
        if (_waitingToStart || _gameOver || !_playing || _locking || _activeShape == null)
            return;

        _rotateCcwHeld = true;
        _rotateHoldDir = -1;
        _rotateHoldTimer = 0f;
        _rotateHoldRepeating = false;
        TryRotate(clockwise: false);
    }

    public void InputRotateCcwReleased()
    {
        _rotateCcwHeld = false;
        if (_rotateHoldDir < 0)
            ClearRotateHold();
    }

    public void InputSoftDropPressed()
    {
        if (_waitingToStart || _gameOver || !_playing)
            return;
        _softDropHeldInput = true;
    }

    public void InputSoftDropReleased()
    {
        _softDropHeldInput = false;
    }

    public void InputHardDrop()
    {
        if (_waitingToStart || _gameOver || !_playing || _activeShape == null)
            return;
        TryHardDrop();
    }

    /// <summary>
    /// 硬降实体按钮：等待开局 → 开始；失败可重开 → 重开；对局中 → 硬降。
    /// </summary>
    public void InputHardDropOrConfirm()
    {
        if (_waitingToStart)
        {
            InputStartGame();
            return;
        }

        if (_gameOver)
        {
            InputRestart();
            return;
        }

        InputHardDrop();
    }

    public void InputRestart()
    {
        if (!_gameOver)
            return;
        if (gameUI != null && !gameUI.CanAcceptAction)
            return;
        RestartGame();
    }

    /// <summary>软降：按下立刻按软降间隔下落；松开恢复正常间隔。</summary>
    private void HandleSoftDropHold()
    {
        bool softDrop = _softDropHeldInput;
        if (fallCoord != null)
        {
            if (softDrop && !_softDropHeld)
                fallCoord.ScheduleNext(0f);
            else if (_softDropHeld && !softDrop)
                fallCoord.ScheduleNext(fallInterval);
        }

        _softDropHeld = softDrop;
    }

    /// <summary>到点降一格；排程与 Y 坐标由下落坐标系统独占。</summary>
    private void TryGravity()
    {
        if (fallCoord == null)
            return;

        bool softDrop = _softDropHeldInput;
        if (!softDrop && !enableFalling)
            return;

        if (_locking)
            return;

        if (FallAnimating)
            return;

        if (!fallCoord.IsDue)
            return;

        float interval = softDrop ? softDropInterval : fallInterval;
        if (interval < 0f)
            return;

        if (!fallCoord.TryFallOne(
                ny => board != null && _activeShape != null && board.Fits(_activeShape, PieceX, ny),
                onVisualChanged: ApplyVisual,
                onStepStarted: () =>
                {
                    BreakGlassAlongFallAt(PieceX, PieceY - 1);
                    ApplyFallingWaterExtinguish();
                    RefreshBusy();
                    fallCoord.ScheduleNext(Mathf.Max(0f, interval));
                    LogFallInterval();
                    if (_rotateHoldDir == 0 && ShouldActiveSlimeInstantLock())
                        LockAndSpawnNext();
                },
                onStepCompleted: () =>
                {
                    if (!_rotateAnimating)
                        _fallRotateKeepLocals = false;
                    ApplyActiveCellSortingOrders(PieceX, PieceY);
                    RefreshBusy();
                    if (_rotateHoldDir == 0 && ShouldActiveSlimeInstantLock())
                        LockAndSpawnNext();
                }))
        {
            if (_rotateHoldDir == 0)
                LockAndSpawnNext();
        }
    }

    private void ScheduleNextFall(float interval)
    {
        if (fallCoord != null)
            fallCoord.ScheduleNext(interval);
    }

    private void LogFallInterval()
    {
        if (!enableDebugLog || !logFallInterval)
            return;

        float now = Time.time;
        if (_lastFallTime < 0f)
            Debug.Log("[GameController] 下落间隔: 首次", this);
        else
            Debug.Log($"[GameController] 下落间隔: {now - _lastFallTime:F4}s", this);

        _lastFallTime = now;
    }

    /// <summary>水平长按 DAS/ARR（由行为指令维护按住状态）。</summary>
    private void TickHorizontalHold()
    {
        if (_locking || _activeShape == null)
        {
            ClearHorizontalHold();
            return;
        }

        if (_horizontalHoldDx < 0 && !_moveLeftHeld)
            ClearHorizontalHold();
        else if (_horizontalHoldDx > 0 && !_moveRightHeld)
            ClearHorizontalHold();

        if (_horizontalHoldDx == 0)
            return;

        _horizontalHoldTimer += Time.deltaTime;

        float das = horizontalCoord != null && horizontalCoord.Animator != null
            ? horizontalCoord.Animator.DasDelay
            : 0.15f;
        float arr = horizontalCoord != null && horizontalCoord.Animator != null
            ? horizontalCoord.Animator.ArrInterval
            : 0.15f;

        if (!_horizontalHoldRepeating)
        {
            if (_horizontalHoldTimer < das)
                return;
            _horizontalHoldRepeating = true;
            _horizontalHoldTimer = 0f;
            TryHorizontalMove(_horizontalHoldDx);
            return;
        }

        if (_horizontalHoldTimer < arr)
            return;

        _horizontalHoldTimer = 0f;
        TryHorizontalMove(_horizontalHoldDx);
    }

    private void ClearHorizontalHold()
    {
        _horizontalHoldDx = 0;
        _horizontalHoldTimer = 0f;
        _horizontalHoldRepeating = false;
        if (horizontalCoord != null)
            horizontalCoord.ReleaseHold();
    }

    private void ClearAllInputHolds()
    {
        _moveLeftHeld = false;
        _moveRightHeld = false;
        _rotateCwHeld = false;
        _rotateCcwHeld = false;
        _softDropHeldInput = false;
        _softDropHeld = false;
        ClearHorizontalHold();
        ClearRotateHold(settleLock: false);
    }

    /// <summary>旋转长按 DAS/ARR（由行为指令维护按住状态）。</summary>
    private void TickRotateHold()
    {
        if (_locking || _activeShape == null)
        {
            ClearRotateHold();
            return;
        }

        if (_rotateHoldDir > 0 && !_rotateCwHeld)
            ClearRotateHold();
        else if (_rotateHoldDir < 0 && !_rotateCcwHeld)
            ClearRotateHold();

        if (_rotateHoldDir == 0)
            return;

        // 上一段旋转动画播完再计时，避免连发打断造成位置跳动
        if (_rotateAnimating)
            return;

        _rotateHoldTimer += Time.deltaTime;

        float das = rotateAnimator != null ? rotateAnimator.DasDelay : 0.15f;
        float arr = rotateAnimator != null ? rotateAnimator.ArrInterval : 0.75f;

        if (!_rotateHoldRepeating)
        {
            if (_rotateHoldTimer < das)
                return;
            _rotateHoldRepeating = true;
            _rotateHoldTimer = 0f;
            TryRotate(clockwise: _rotateHoldDir > 0);
            return;
        }

        if (_rotateHoldTimer < arr)
            return;

        _rotateHoldTimer = 0f;
        TryRotate(clockwise: _rotateHoldDir > 0);
    }

    private void ClearRotateHold(bool settleLock = true)
    {
        bool wasHolding = _rotateHoldDir != 0;
        _rotateHoldDir = 0;
        _rotateHoldTimer = 0f;
        _rotateHoldRepeating = false;

        // 松手后再结算长按期间积压的锁定
        if (settleLock && wasHolding && !_locking)
            EvaluateLockAfterRotate();
    }

    private void TryHorizontalMove(int dx)
    {
        if (dx == 0 || _locking || horizontalCoord == null)
            return;

        if (HorizontalAnimating && dx != horizontalCoord.MoveDx)
            return;

        BeginHorizontalMove(dx);
    }

    private void TryRotate(bool clockwise)
    {
        if (_locking || _rotateAnimating)
            return;
        BeginRotate(clockwise);
    }

    private void TryHardDrop()
    {
        if (_locking)
            return;

        // 硬降：沙子/脚手架立刻结算；流体继续逐步流动
        InstantSettleAllFallingCells();

        BeginHardDrop();
    }

    private void InstantSettleAllFallingCells()
    {
        if (board == null)
            return;

        for (int i = 0; i < 32; i++)
        {
            bool any = false;
            SandRuntime sand = SandRuntime.Find(board);
            if (sand != null && sand.IsFalling)
            {
                sand.InstantSettleAll();
                any = true;
            }

            ScaffoldingRuntime scaffolding = ScaffoldingRuntime.Find(board);
            if (scaffolding != null && scaffolding.IsFalling)
            {
                scaffolding.InstantSettleAll();
                any = true;
            }

            if (!any)
                break;
        }
    }

    private bool BeginHorizontalMove(int dx)
    {
        if (dx == 0 || _activeShape == null || board == null || board.Border == null)
            return false;
        if (_locking || horizontalCoord == null)
            return false;

        EnsureActiveRoot();
        int fitY = fallCoord != null ? fallCoord.FitY : PieceY;

        return horizontalCoord.TryMove(
            dx,
            nx => board.Fits(_activeShape, nx, fitY),
            onVisualChanged: ApplyVisual,
            onBusyChanged: RefreshBusy)
            && ApplyFallingWaterExtinguish();
    }

    private bool BeginMove(int dx, int dy)
    {
        if (dy == 0 && dx != 0)
            return BeginHorizontalMove(dx);

        if (FallAnimating || _locking || fallCoord == null)
            return false;
        if (_activeShape == null || board == null || board.Border == null)
            return false;

        EnsureActiveRoot();
        return fallCoord.TryFallOne(
            ny => board.Fits(_activeShape, PieceX, ny),
            onVisualChanged: ApplyVisual,
            onStepStarted: () =>
            {
                BreakGlassAlongFallAt(PieceX, PieceY - 1);
                ApplyFallingWaterExtinguish();
                RefreshBusy();
            },
            onStepCompleted: () =>
            {
                if (!_rotateAnimating)
                    _fallRotateKeepLocals = false;
                ApplyActiveCellSortingOrders(PieceX, PieceY);
                RefreshBusy();
            });
    }

    private void BeginRotate(bool clockwise)
    {
        if (_locking || _rotateAnimating)
            return;
        if (_activeShape == null || board == null || board.Border == null)
            return;

        PieceShape targetShape = GetTargetOrientationShape(clockwise, out int targetIndex);
        if (targetShape == null)
            return;

        targetShape.EnsureCells();
        targetShape.ClampPivot();
        _activeShape.ClampPivot();

        // 轴心旋转判定：当前逻辑格上保持旋转中心，目标朝向能放下才转（不踢墙）
        int originX = PieceX;
        int originY = PieceY;
        int pivotBoardX = originX + _activeShape.pivotX;
        int pivotBoardY = originY + _activeShape.pivotY;
        int anchoredX = pivotBoardX - targetShape.pivotX;
        int anchoredY = pivotBoardY - targetShape.pivotY;
        if (!board.Fits(targetShape, anchoredX, anchoredY))
            return;

        // 仅轴心补偿（朝向间 pivot 差）
        int kickX = anchoredX - originX;
        int kickY = anchoredY - originY;

        var rotated = targetShape.Clone();
        EnsureActiveRoot();

        if (rotateAnimator != null)
            rotateAnimator.Stop();
        _rotateAnimating = false;

        // 用当前格子实际位置作起点，避免 Sync 拉回造成跳动
        _fallRotateKeepLocals = true;
        BuildRotateFromLocals(out var fromLocals);

        // 指令当下完成逻辑旋转；不打断水平/下落动画
        CommitRotateLogic(rotated, targetIndex, kickX, kickY);
        EvaluateLockAfterRotate();
        if (_locking || _activeShape == null)
            return;

        if (rotateAnimator == null || _activeCells.Count == 0 ||
            fromLocals.Count == 0 || fromLocals.Count != _activeCells.Count)
        {
            FinishRotateVisual();
            RefreshBusy();
            return;
        }

        Vector3 pivotLocal = Vector3.zero;

        _rotateAnimating = true;
        RefreshBusy();
        if (!rotateAnimator.Play(
                _activeCells,
                fromLocals,
                pivotLocal,
                clockwise,
                () =>
                {
                    FinishRotateVisual();
                    _rotateAnimating = false;
                    RefreshBusy();
                }))
        {
            FinishRotateVisual();
            _rotateAnimating = false;
            RefreshBusy();
        }
    }

    /// <summary>
    /// 立刻写入旋转后朝向，并施加轴心补偿 kick。不 Stop 水平/下落动画。
    /// </summary>
    private void CommitRotateLogic(PieceShape rotated, int targetIndex, int kickX, int kickY)
    {
        bool dbg = enableDebugLog && logFallRotateJitter;
        int oldPx = 0;
        int oldPy = 0;
        Vector3 rootBefore = Vector3.zero;
        if (dbg)
        {
            oldPx = _activeShape != null ? _activeShape.pivotX : 0;
            oldPy = _activeShape != null ? _activeShape.pivotY : 0;
            rootBefore = _activeRoot != null ? _activeRoot.localPosition : Vector3.zero;
        }

        _activeShape = rotated;
        _orientationIndex = targetIndex;

        if (horizontalCoord != null)
            horizontalCoord.ApplyKickX(kickX);

        if (fallCoord != null)
            fallCoord.NotifyRotateKickY(kickY);

        ApplyVisual();

        if (dbg)
        {
            Vector3 rootAfter = _activeRoot != null ? _activeRoot.localPosition : Vector3.zero;
            LogFallRotate(
                $"commitLogic face={targetIndex} kick=({kickX},{kickY}) pivot {oldPx},{oldPy}->{rotated.pivotX},{rotated.pivotY} " +
                $"fallAnim={FallAnimating} rootΔ={rootAfter - rootBefore} visual=({GridX:F3},{GridY:F3})");
        }
    }

    /// <summary>旋转动画结束（或无动画）时，把格子对齐到已完成的逻辑朝向。</summary>
    private void FinishRotateVisual()
    {
        _fallRotateKeepLocals = false;
        RemapActiveCellsToShapeOrder("finishVisual");
    }

    /// <summary>
    /// 旋转后的锁定判定：下方不能再落则锁定；长按连转中延后到松手。
    /// </summary>
    private void EvaluateLockAfterRotate()
    {
        if (_locking || _activeShape == null || board == null)
            return;

        if (CanFallOneStep())
            return;

        if (_rotateHoldDir != 0)
            return;

        LockAndSpawnNext();
    }

    private bool CanFallOneStep()
    {
        if (_activeShape == null || board == null)
            return false;
        // 必须用逻辑 Y：下落动画中 FitY 会跟视觉先下移，导致“下方仍空却判定不能落而锁定”
        int y = fallCoord != null ? fallCoord.LogicY : PieceY;
        return board.Fits(_activeShape, PieceX, y - 1);
    }

    /// <summary>
    /// 将现有格子按本地坐标就近匹配到当前形状扫描序，只微调位置，不销毁重建。
    /// </summary>
    private void RemapActiveCellsToShapeOrder(string reason = null)
    {
        if (_activeShape == null || board == null || board.Border == null)
            return;

        _activeShape.EnsureCells();
        float cellSize = board.Border.CellSize;

        var targets = new List<(int lx, int ly, Vector3 local)>();
        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!_activeShape.GetCell(lx, ly))
                    continue;
                targets.Add((lx, ly, CellLocal(lx, ly, cellSize)));
            }
        }

        if (targets.Count == 0)
            return;

        if (_activeCells.Count != targets.Count)
        {
            LogFallRotate($"RemapToShape countMismatch reason={reason} → RefreshActiveVisuals");
            RefreshActiveVisuals(snapRoot: false);
            return;
        }

        var pool = new List<SpriteRenderer>(_activeCells.Count);
        for (int i = 0; i < _activeCells.Count; i++)
        {
            if (_activeCells[i] == null)
            {
                LogFallRotate($"RemapToShape nullCell reason={reason} → RefreshActiveVisuals");
                RefreshActiveVisuals(snapRoot: false);
                return;
            }

            pool.Add(_activeCells[i]);
        }

        float maxSnap = 0f;
        _activeCells.Clear();
        for (int t = 0; t < targets.Count; t++)
        {
            int lx = targets[t].lx;
            int ly = targets[t].ly;
            Vector3 local = targets[t].local;

            int best = 0;
            float bestDist = float.MaxValue;
            for (int i = 0; i < pool.Count; i++)
            {
                float d = (pool[i].transform.localPosition - local).sqrMagnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = i;
                }
            }

            SpriteRenderer sr = pool[best];
            pool.RemoveAt(best);

            float snap = (sr.transform.localPosition - local).magnitude;
            if (snap > maxSnap)
                maxSnap = snap;

            int bx = PieceX + lx;
            int by = PieceY + ly;
            sr.gameObject.name = $"Active_{bx}_{by}";
            if (sr.transform.parent != _activeRoot)
                sr.transform.SetParent(_activeRoot, false);
            sr.transform.localPosition = local;
            sr.transform.localRotation = Quaternion.identity;
            sr.sortingOrder = 64 - by;
            MaskedSpriteCellVisual.RefreshSorting(sr);
            MaskedSpriteCellVisual.ApplyPlayfieldClip(sr);
            if (board.Border != null)
                MaskedSpriteCellVisual.EnsurePlayfieldTopClip(sr, board.Border, cellSize);
            TetrisBoard.ApplyPlayfieldMask(sr);
            _activeCells.Add(sr);
        }

        if (maxSnap > 1e-4f)
            LogFallRotate($"RemapToShape reason={reason} maxSnap={maxSnap:F4} fallAnim={FallAnimating} rot={_rotateAnimating}");
    }

    private PieceShape GetTargetOrientationShape(bool clockwise, out int targetIndex)
    {
        targetIndex = _orientationIndex;
        if (_orientations == null || _orientations.Length != 4)
            return null;

        // Q 顺时针 +1，E 逆时针 -1，共四个朝向
        targetIndex = (_orientationIndex + (clockwise ? 1 : 3)) % 4;
        return _orientations[targetIndex];
    }

    /// <summary>
    /// 生成四个朝向（每次顺时针 90° 并归一化），旋转中心随形状一起变换。
    /// </summary>
    private void SetupFacingShapes(PieceShape source)
    {
        var baseShape = NormalizeToOrigin(source.Clone());
        CopyShapeMeta(source, baseShape);

        _orientations = new PieceShape[4];
        var cursor = baseShape.Clone();
        for (int i = 0; i < 4; i++)
        {
            _orientations[i] = NormalizeToOrigin(cursor.Clone());
            CopyShapeMeta(source, _orientations[i]);
            cursor.RotateClockwise();
            cursor = NormalizeToOrigin(cursor);
        }

        _orientationIndex = 0;
        _activeShape = _orientations[0].Clone();
        CopyShapeMeta(source, _activeShape);
    }

    private static void CopyShapeMeta(PieceShape from, PieceShape to)
    {
        if (from == null || to == null)
            return;
        to.name = from.name;
        to.effectId = from.effectId ?? "";
        to.isSolidEntity = from.isSolidEntity;
        to.isCombustible = from.isCombustible;
        to.isFollowUpInsert = from.isFollowUpInsert;
        to.isObsidian = from.isObsidian;
        to.topExposedSprite = from.topExposedSprite;
        to.stampedSprite = from.stampedSprite;
        to.animatedFrames = from.animatedFrames;
        to.animatedFps = from.animatedFps;
        to.animatedMaskSprite = from.animatedMaskSprite;
        to.useAnimatedGrayscaleTint = from.useAnimatedGrayscaleTint;
        to.animatedGrayscaleTintColor = from.animatedGrayscaleTintColor;
        to.animatedGrayscaleTintId = from.animatedGrayscaleTintId;
        to.stampedLockSfx = from.stampedLockSfx;
        to.sourceLibrary = from.sourceLibrary;
        to.sourceJsonAssetName = from.sourceJsonAssetName;
        to.spritePath = from.spritePath ?? "";
        from.EnsureLockSfxPaths();
        if (from.lockSfxPaths != null && from.lockSfxPaths.Length > 0)
        {
            to.lockSfxPaths = new string[from.lockSfxPaths.Length];
            System.Array.Copy(from.lockSfxPaths, to.lockSfxPaths, from.lockSfxPaths.Length);
        }
        else
        {
            to.lockSfxPaths = System.Array.Empty<string>();
        }

        to.lockSfxPath = "";
    }

    private static PieceShape NormalizeToOrigin(PieceShape shape)
    {
        shape.EnsureCells();
        GetLocalBounds(shape, out int minX, out int maxX, out int minY, out int maxY);
        if (minX == int.MaxValue)
            return shape;

        if (minX == 0 && minY == 0)
            return shape;

        var normalized = shape.Clone();
        normalized.Clear();
        for (int x = minX; x <= maxX; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                if (!shape.GetCell(x, y))
                    continue;
                normalized.SetCell(x - minX, y - minY, true);
            }
        }

        normalized.pivotX = shape.pivotX - minX;
        normalized.pivotY = shape.pivotY - minY;
        normalized.ClampPivot();
        CopyShapeMeta(shape, normalized);
        return normalized;
    }

    private static void GetLocalBounds(
        PieceShape shape,
        out int minX,
        out int maxX,
        out int minY,
        out int maxY)
    {
        minX = int.MaxValue;
        maxX = int.MinValue;
        minY = int.MaxValue;
        maxY = int.MinValue;
        shape.EnsureCells();

        for (int x = 0; x < PieceShape.Size; x++)
        {
            for (int y = 0; y < PieceShape.Size; y++)
            {
                if (!shape.GetCell(x, y))
                    continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }
    }

    /// <summary>把目标朝向摆到尽量靠近当前几何中心的位置（含简单踢墙）。</summary>
    private bool TryPlaceFacingShape(PieceShape target, out int kickX, out int kickY)
    {
        kickX = 0;
        kickY = 0;

        Vector2 fromCenter = GetOccupiedCenter(_activeShape, PieceX, PieceY);
        Vector2 targetAtOrigin = GetOccupiedCenter(target, PieceX, PieceY);
        int recenterX = RoundAwayFromZero(fromCenter.x - targetAtOrigin.x);
        int recenterY = RoundAwayFromZero(fromCenter.y - targetAtOrigin.y);

        GetOccupiedBounds(_activeShape, PieceX, PieceY, out _, out _, out int fromMinY, out int fromMaxY);
        GetOccupiedBounds(target, PieceX, PieceY, out _, out _, out int toMinY, out int toMaxY);

        var kicks = new List<Vector2Int>();
        void Add(int x, int y)
        {
            var v = new Vector2Int(x, y);
            for (int i = 0; i < kicks.Count; i++)
            {
                if (kicks[i].x == v.x && kicks[i].y == v.y)
                    return;
            }
            kicks.Add(v);
        }

        Add(recenterX, recenterY);
        Add(0, fromMinY - toMinY);
        Add(0, fromMaxY - toMaxY);
        Add(recenterX, fromMinY - toMinY);
        Add(0, 0);
        Add(-1, 0);
        Add(1, 0);
        Add(0, 1);
        Add(0, -1);
        Add(-1, 1);
        Add(1, 1);
        Add(-1, -1);
        Add(1, -1);
        Add(-2, 0);
        Add(2, 0);
        Add(0, 2);
        Add(0, -2);

        float bestScore = float.MaxValue;
        bool found = false;

        for (int i = 0; i < kicks.Count; i++)
        {
            int ox = kicks[i].x;
            int oy = kicks[i].y;
            if (!board.Fits(target, PieceX + ox, PieceY + oy))
                continue;

            Vector2 toCenter = GetOccupiedCenter(target, PieceX + ox, PieceY + oy);
            float dy = Mathf.Abs(toCenter.y - fromCenter.y);
            float dx = Mathf.Abs(toCenter.x - fromCenter.x);
            float score = dy * 1000f + dx;
            if (score < bestScore)
            {
                bestScore = score;
                kickX = ox;
                kickY = oy;
                found = true;
            }
        }

        return found;
    }

    /// <summary>收集旋转起点：优先当前本地坐标，否则用形状格。</summary>
    private void BuildRotateFromLocals(out List<Vector3> fromLocals)
    {
        fromLocals = new List<Vector3>();
        if (_activeShape == null || board == null || board.Border == null)
            return;

        float cellSize = board.Border.CellSize;
        _activeShape.EnsureCells();
        int index = 0;
        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!_activeShape.GetCell(lx, ly))
                    continue;

                if (_fallRotateKeepLocals &&
                    index < _activeCells.Count &&
                    _activeCells[index] != null)
                {
                    fromLocals.Add(_activeCells[index].transform.localPosition);
                }
                else
                {
                    fromLocals.Add(CellLocal(lx, ly, cellSize));
                }

                index++;
            }
        }
    }

    private static int RoundAwayFromZero(float value)
    {
        return value >= 0f
            ? Mathf.FloorToInt(value + 0.5f)
            : Mathf.CeilToInt(value - 0.5f);
    }

    private static Vector2 GetOccupiedCenter(PieceShape shape, int originX, int originY)
    {
        float sumX = 0f;
        float sumY = 0f;
        int count = 0;
        shape.EnsureCells();

        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;

                sumX += originX + lx + 0.5f;
                sumY += originY + ly + 0.5f;
                count++;
            }
        }

        if (count == 0)
            return new Vector2(originX, originY);

        return new Vector2(sumX / count, sumY / count);
    }

    private static void GetOccupiedBounds(
        PieceShape shape,
        int originX,
        int originY,
        out int minX,
        out int maxX,
        out int minY,
        out int maxY)
    {
        minX = int.MaxValue;
        maxX = int.MinValue;
        minY = int.MaxValue;
        maxY = int.MinValue;
        shape.EnsureCells();

        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;

                int bx = originX + lx;
                int by = originY + ly;
                if (bx < minX) minX = bx;
                if (bx > maxX) maxX = bx;
                if (by < minY) minY = by;
                if (by > maxY) maxY = by;
            }
        }

        if (minX == int.MaxValue)
        {
            minX = maxX = originX;
            minY = maxY = originY;
        }
    }

    private void BeginHardDrop()
    {
        if (_locking || _activeShape == null || board == null || board.Border == null)
            return;

        // 逐格下落并碎玻璃：碎裂后继续落到新落点，避免锁在碎裂前的高度
        int targetY = ComputeHardDropTargetY(PieceY);

        if (horizontalCoord != null)
            horizontalCoord.StopAndSnap();
        if (fallCoord != null)
            fallCoord.HardDropTo(targetY, ApplyVisual);
        _fallRotateKeepLocals = false;

        if (rotateAnimator != null)
            rotateAnimator.Stop();
        _rotateAnimating = false;
        RefreshBusy();

        EnsureActiveRoot();
        SnapActiveRoot();
        RefreshActiveVisuals();
        LockAndSpawnNext();
    }

    /// <summary>
    /// 硬降落点：反复「打碎影响范围玻璃 → 下落」直到高度稳定。
    /// </summary>
    private int ComputeHardDropTargetY(int startY)
    {
        if (_activeShape == null)
            return startY;
        return SettlePieceThroughGlass(_activeShape, PieceX, startY, breakNeighbors: true);
    }

    /// <summary>
    /// 活动块穿过/压碎玻璃后落到稳定高度。
    /// breakNeighbors：同时打碎四邻玻璃（硬降/锁定沉降用）。
    /// </summary>
    private int SettlePieceThroughGlass(
        PieceShape shape,
        int originX,
        int originY,
        bool breakNeighbors)
    {
        if (shape == null || board == null)
            return originY;

        int y = originY;
        int guard = 0;
        int maxIter = board.Height + PieceShape.Size + 8;

        while (guard++ < maxIter)
        {
            int beforeY = y;

            if (breakNeighbors)
                BreakGlassAffectedAt(originX, y, shape);
            else
                BreakGlassAlongFallAt(originX, y);

            // 碎完后尽量下落，途中打碎重叠玻璃
            int fallGuard = 0;
            while (fallGuard++ < maxIter)
            {
                if (board.ShouldSlimeInstantLock(shape, originX, y))
                    break;
                if (!board.Fits(shape, originX, y - 1))
                    break;

                y--;
                BreakGlassAlongFallAt(originX, y);
                if (board != null)
                    board.ExtinguishBurningAlongFallingWaterPiece(shape, originX, y);
            }

            if (y == beforeY)
                break;
        }

        return y;
    }

    private bool ShouldActiveSlimeInstantLock() =>
        board != null &&
        _activeShape != null &&
        board.ShouldSlimeInstantLock(_activeShape, PieceX, PieceY);

    private bool ApplyFallingWaterExtinguish()
    {
        if (board == null || _activeShape == null)
            return true;

        board.ExtinguishBurningAlongFallingWaterPiece(_activeShape, PieceX, PieceY);
        return true;
    }

    private void BreakGlassAlongFallAt(int originX, int originY)
    {
        if (_activeShape != null && PieceShape.TryGetFluidPieceKind(_activeShape, out _))
            return;
        if (shapeLibrarySelector == null || board == null || _activeShape == null)
            return;
        shapeLibrarySelector.BreakGlassAlongFall(board, _activeShape, originX, originY);
    }

    private void BreakGlassAffectedAt(int originX, int originY, PieceShape shape)
    {
        if (shape != null && PieceShape.TryGetFluidPieceKind(shape, out _))
            return;
        if (shapeLibrarySelector == null || board == null || shape == null)
            return;
        shapeLibrarySelector.BreakGlassAffectedByLock(board, shape, originX, originY);
    }

    private void OnActionFinished()
    {
        RefreshBusy();
    }

    private void StopMoveAnimators()
    {
        if (horizontalCoord != null)
            horizontalCoord.Stop();
        if (fallCoord != null)
            fallCoord.Stop();
    }

    /// <summary>
    /// 根节点绑在旋转中心：下落只带动轴心，格子为相对轴心的本地偏移。
    /// </summary>
    private void ApplyVisual()
    {
        if (_activeRoot == null || board == null || board.Border == null)
            return;

        int px = _activeShape != null ? _activeShape.pivotX : 0;
        int py = _activeShape != null ? _activeShape.pivotY : 0;
        Vector3 next = board.Border.GridToLocal(GridX + px, GridY + py);

        if (enableDebugLog && logFallRotateJitter && _debugHasRootSample)
        {
            float cellSize = board.Border.CellSize;
            float thresh = cellSize * fallRotateRootJumpCells;
            Vector3 delta = next - _debugLastRootLocal;
            bool pivotChanged = px != _debugLastPivotX || py != _debugLastPivotY;
            bool concurrent = FallAnimating && _rotateAnimating;
            if (pivotChanged || (concurrent && delta.sqrMagnitude >= thresh * thresh))
            {
                Debug.Log(
                    $"[FallRotJitter] rootJump Δ={delta} |Δ|={delta.magnitude:F4} thresh={thresh:F4} " +
                    $"pivot ({_debugLastPivotX},{_debugLastPivotY})->({px},{py}) changed={pivotChanged} " +
                    $"fallAnim={FallAnimating} rot={_rotateAnimating} visual=({GridX:F3},{GridY:F3})",
                    this);
            }
        }

        _activeRoot.localPosition = next;
        _debugLastRootLocal = next;
        _debugLastPivotX = px;
        _debugLastPivotY = py;
        _debugHasRootSample = true;
    }

    private void SnapVisualToLogic()
    {
        if (horizontalCoord != null)
            horizontalCoord.SnapVisualToLogic();
        if (fallCoord != null)
            fallCoord.SnapVisualToLogic();

        ApplyVisual();
    }

    /// <summary>活动格子相对旋转中心的本地坐标。</summary>
    private Vector3 CellLocal(int lx, int ly, float cellSize)
    {
        int px = _activeShape != null ? _activeShape.pivotX : 0;
        int py = _activeShape != null ? _activeShape.pivotY : 0;
        return new Vector3((lx - px) * cellSize, (ly - py) * cellSize, 0f);
    }

    private void SnapActiveRoot()
    {
        if (_activeRoot != null)
            _activeRoot.localRotation = Quaternion.identity;
        SnapVisualToLogic();
    }

    private void LockAndSpawnNext()
    {
        if (_activeShape == null || _locking)
            return;

        _locking = true;
        _busy = true;
        _rotateAnimating = false;
        _softDropHeld = false;
        ClearHorizontalHold();
        ClearRotateHold(settleLock: false);
        _fallRotateKeepLocals = false;

        if (rotateAnimator != null)
            rotateAnimator.Stop();
        StopMoveAnimators();
        if (horizontalCoord != null)
            horizontalCoord.StopAndSnap();
        if (fallCoord != null)
            fallCoord.Stop();

        SnapActiveRoot();
        if (lockCameraImpulse != null)
            lockCameraImpulse.Play();

        StartCoroutine(LockFlashThenCommit());
    }

    private IEnumerator LockFlashThenCommit()
    {
        var overlays = new List<SpriteRenderer>();
        Sprite white = GetWhiteFlashSprite();

        HashSet<int> clearingRows = null;

        PieceShape lockedShape = _activeShape;
        int lockedX = PieceX;
        int lockedY = PieceY;

        // 先播锁定木声（主轨）
        PlayLockSfx(lockedShape);

        // 锁定前：打碎玻璃并落到稳定高度（整块）
        lockedY = SettlePieceThroughGlass(lockedShape, lockedX, lockedY, breakNeighbors: true);
        if (fallCoord != null)
            fallCoord.SetImmediate(lockedY);
        ApplyVisual();

        // before-lock（树叶等）在稳定高度调用一次
        NotifyShapeLibrariesBeforeLock(lockedShape, lockedX, lockedY);

        // before-lock 可能又碎了邻格玻璃：再沉降一次（只补玻璃，避免树木重复）
        int settledY = SettlePieceThroughGlass(lockedShape, lockedX, lockedY, breakNeighbors: true);
        if (settledY != lockedY)
        {
            lockedY = settledY;
            if (fallCoord != null)
                fallCoord.SetImmediate(lockedY);
            ApplyVisual();
        }

        if (lockedShape != null && board != null)
            clearingRows = board.PredictFullRowsAfterLock(lockedShape, lockedX, lockedY);

        bool willClearLines = clearingRows != null && clearingRows.Count > 0;
        if (board != null)
            board.SetDeferRedstoneLampAchievementNotify(willClearLines);

        if (lockedShape != null && board != null)
            board.Lock(lockedShape, lockedX, lockedY, _activeCells, _activeSprite);

        if (board != null)
            board.SetDeferRedstoneLampAchievementNotify(false);

        AchievementSystem.Instance?.NotifyPieceLocked(lockedShape);

        // 锁定后把纯白闪白绑到仍会保留的格子上（跟随格子移动）
        float cellSize = board != null && board.Border != null ? board.Border.CellSize : 1f;
        if (white != null && lockFlashDuration > 0f && lockedShape != null && board != null)
        {
            lockedShape.EnsureCells();
            for (int lx = 0; lx < PieceShape.Size; lx++)
            {
                for (int ly = 0; ly < PieceShape.Size; ly++)
                {
                    if (!lockedShape.GetCell(lx, ly))
                        continue;

                    int bx = lockedX + lx;
                    int by = lockedY + ly;
                    if (clearingRows != null && clearingRows.Contains(by))
                        continue;

                    SpriteRenderer cell = board.GetLockedCell(bx, by);
                    if (cell == null)
                        continue;

                    overlays.Add(AttachLockFlashOverlay(cell, white, cellSize));
                }
            }
        }

        int cleared = ClearFullLinesWithRewards();

        if (board != null)
        {
            int pendingLampActivations = board.ConsumePendingRedstoneLampActivations();
            if (pendingLampActivations > 0)
                AchievementSystem.Instance?.NotifyRedstoneLampActivated(pendingLampActivations);
        }

        _activeCells.Clear();
        _activeShape = null;
        // 锁定后清掉 ActivePiece 下残留（边界外未吸收的格子等）
        ClearActivePieceOrphans();

        if (lockFlashDuration > 0f && overlays.Count > 0)
        {
            float elapsed = 0f;
            while (elapsed < lockFlashDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / lockFlashDuration);
                float alpha = 1f - t;
                for (int i = 0; i < overlays.Count; i++)
                {
                    if (overlays[i] == null)
                        continue;
                    overlays[i].color = new Color(1f, 1f, 1f, alpha);
                }

                yield return null;
            }
        }

        for (int i = 0; i < overlays.Count; i++)
        {
            if (overlays[i] != null)
                Destroy(overlays[i].gameObject);
        }

        _locking = false;
        _busy = false;

        if (IsPieceAboveBoardTop(lockedShape, lockedX, lockedY))
        {
            TriggerGameOver("Piece locked above board top.");
            yield break;
        }

        SpawnNext();
    }

    /// <summary>在格子下挂纯白覆盖层，尺寸与格子对齐并跟随移动。</summary>
    private static SpriteRenderer AttachLockFlashOverlay(SpriteRenderer cell, Sprite white, float cellSize)
    {
        var go = new GameObject("LockFlashOverlay");
        go.transform.SetParent(cell.transform, false);
        go.transform.localRotation = Quaternion.identity;

        MaskedSpriteCellVisual.FitChildOverlayToCell(go.transform, white, cell, cellSize);

        var osr = go.AddComponent<SpriteRenderer>();
        osr.sprite = white;
        osr.color = Color.white;
        osr.sortingOrder = MaskedSpriteCellVisual.GetTopOverlaySortOrder(cell);
        TetrisBoard.ApplyPlayfieldMask(osr);
        return osr;
    }

    private static Sprite GetWhiteFlashSprite()
    {
        if (_whiteFlashSprite != null)
            return _whiteFlashSprite;

        var texture = Texture2D.whiteTexture;
        _whiteFlashSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            texture.width);
        return _whiteFlashSprite;
    }

    private static Sprite ResolveShapeSprite(PieceShape shape)
    {
        if (shape == null)
            return null;

        if (shape.stampedSprite != null)
            return shape.stampedSprite;

        // 再从源库补一次（防止中途 Clone 丢 stamp）
        if (shape.sourceLibrary != null)
        {
            shape.sourceLibrary.StampRuntimeMeta(shape);
            if (shape.stampedSprite != null)
                return shape.stampedSprite;
        }

        return SpritePathLoader.Load(shape.spritePath);
    }

    /// <summary>设置当前局内得分（0～积分板最高分）。</summary>
    public void SetCurrentScore(int score)
    {
        currentScore = Mathf.Max(0, score);
        if (scoreBoard != null)
            scoreBoard.SetScore(currentScore);
    }

    private void SyncCurrentScoreField()
    {
        if (scoreBoard != null)
            currentScore = scoreBoard.Score;
    }

    /// <summary>按消灭方块格数加分（消行 / 爆炸共用）。</summary>
    public void AddClearedBlockScore(int blockCount)
    {
        if (scoreBoard == null || blockCount <= 0)
            return;
        scoreBoard.AddClearedBlocks(blockCount);
        SyncCurrentScoreField();
    }

    /// <summary>消满行并结算分数/音效（锁定、沙子落地等共用）。</summary>
    public int ClearFullLinesWithRewards()
    {
        if (board == null)
            return 0;

        int cleared = board.ClearFullLines(out bool clearedUniqueRow);
        if (cleared <= 0)
            return 0;

        if (clearedUniqueRow)
            AchievementSystem.Instance?.NotifyUniqueLineCleared();

        AddClearedBlockScore(cleared * board.Width);
        if (audioController != null)
            audioController.PlayLineClearSfx(cleared);
        return cleared;
    }

    /// <summary>
    /// TNT 爆炸时清除仍在下落、尚未锁定的活动格。
    /// 锁定过程中格子已进棋盘，由棋盘清除负责。
    /// </summary>
    public void ClearActiveCellsInBlast(System.Func<int, int, bool> inBlast)
    {
        if (inBlast == null || _activeShape == null || _locking || !_playing || _gameOver)
            return;

        _activeShape.EnsureCells();
        bool removedAny = false;
        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!_activeShape.GetCell(lx, ly))
                    continue;

                int bx = PieceX + lx;
                int by = PieceY + ly;
                if (!inBlast(bx, by))
                    continue;

                _activeShape.SetCell(lx, ly, false);
                removedAny = true;
            }
        }

        if (!removedAny)
            return;

        bool anyLeft = false;
        for (int i = 0; i < PieceShape.CellCount; i++)
        {
            if (_activeShape.cells != null && _activeShape.cells[i])
            {
                anyLeft = true;
                break;
            }
        }

        if (!anyLeft)
        {
            if (rotateAnimator != null)
                rotateAnimator.Stop();
            StopMoveAnimators();
            if (horizontalCoord != null)
                horizontalCoord.StopAndSnap();
            if (fallCoord != null)
                fallCoord.Stop();

            ClearActiveVisuals();
            _activeShape = null;
            _busy = false;
            _rotateAnimating = false;
            ClearAllInputHolds();
            SpawnNext();
            return;
        }

        // 同步四朝向中当前朝向的格子，避免旋转后又长回来
        if (_orientations != null &&
            _orientationIndex >= 0 &&
            _orientationIndex < _orientations.Length &&
            _orientations[_orientationIndex] != null)
        {
            _activeShape.EnsureCells();
            _orientations[_orientationIndex].EnsureCells();
            System.Array.Copy(
                _activeShape.cells,
                _orientations[_orientationIndex].cells,
                PieceShape.CellCount);
        }

        RefreshActiveVisuals(snapRoot: true);
    }

    private void SpawnNext()
    {
        var drawn = DrawNextShape();
        if (drawn == null)
        {
            EndGame("Shape library is empty.");
            return;
        }

        SetupFacingShapes(drawn);
        _activeSprite = ResolveShapeSprite(_activeShape);
        if (_activeSprite == null)
        {
            string shapeName = _activeShape != null ? _activeShape.name : "?";
            string libName = _activeShape != null && _activeShape.sourceLibrary != null
                ? _activeShape.sourceLibrary.LibraryName
                : "(无来源库)";
            Debug.LogWarning(
                $"[GameController] 形状「{shapeName}」无贴图。请在形状库「{libName}」Inspector 填「方块贴图」。" +
                $"（JSON spritePath=「{_activeShape?.spritePath}」）",
                this);
        }

        _activeShape.EnsureCells();
        _activeShape.ClampPivot();

        // 旋转中心落在指定列（从 1 起）；整块在网格顶边之上
        int pivotCol = Mathf.Clamp(spawnPivotColumn, 1, Mathf.Max(1, board.Width)) - 1;
        int spawnX = pivotCol - _activeShape.pivotX;
        int spawnY = ComputeSpawnYAboveBoard(_activeShape);

        if (horizontalCoord != null)
            horizontalCoord.SetImmediate(spawnX);
        if (fallCoord != null)
            fallCoord.SetImmediate(spawnY);
        ScheduleNextFall(0f);
        _lastFallTime = -1f;
        _busy = false;
        _locking = false;
        _rotateAnimating = false;
        ClearAllInputHolds();
        _fallRotateKeepLocals = false;
        _debugHasRootSample = false;
        if (horizontalCoord != null)
            horizontalCoord.Stop();
        if (fallCoord != null)
            fallCoord.Stop();

        if (!board.Fits(_activeShape, PieceX, PieceY))
        {
            ClearActiveVisuals();
            _activeShape = null;
            EndGame("Cannot spawn piece.");
            return;
        }

        RefreshActiveVisuals();
        RefreshNextPiecePreview();
    }

    private void RefreshNextPiecePreview()
    {
        if (nextPiecePreview == null)
            return;

        PieceShape next = PeekNextShape();
        if (next == null)
            nextPiecePreview.Clear();
        else
            nextPiecePreview.Show(next);
    }

    /// <summary>使形状最低格刚好在棋盘顶边之上（y = Height）。</summary>
    private int ComputeSpawnYAboveBoard(PieceShape shape)
    {
        if (shape == null || board == null)
            return 0;

        shape.EnsureCells();
        int minLy = PieceShape.Size;
        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;
                if (ly < minLy)
                    minLy = ly;
            }
        }

        if (minLy >= PieceShape.Size)
            minLy = 0;

        return board.Height - minLy;
    }

    /// <summary>锁定方块是否有任意格高出棋盘顶（y &gt;= Height）。</summary>
    private bool IsPieceAboveBoardTop(PieceShape shape, int originX, int originY)
    {
        if (shape == null || board == null)
            return false;

        shape.EnsureCells();
        int h = board.Height;
        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!shape.GetCell(lx, ly))
                    continue;
                if (originY + ly >= h)
                    return true;
            }
        }

        return false;
    }

    private void TriggerGameOver(string reason)
    {
        _gameOver = true;
        _playing = false;
        _busy = false;
        _locking = false;
        ClearAllInputHolds();
        if (rotateAnimator != null)
            rotateAnimator.Stop();
        StopMoveAnimators();
        ClearActiveVisuals();
        _activeShape = null;

        RecordScoreOnGameOver();

        if (gameUI != null)
            gameUI.ShowFail();

        if (audioController != null)
            audioController.PlaySfxRandom(gameOverSfxClips);

        if (enableDebugLog)
            Debug.Log($"[GameController] Game over: {reason}", this);
    }

    private void RecordScoreOnGameOver()
    {
        int score = CurrentScore;
        int high = ScoreHistoryStore.RecordGame(score);
        if (highScoreBoard != null)
            highScoreBoard.SetHighScore(high);
    }

    private void RestartGame()
    {
        _gameOver = false;
        _playing = false;
        _waitingToStart = false;
        _busy = false;
        _locking = false;
        _rotateAnimating = false;
        _fallRotateKeepLocals = false;
        _debugHasRootSample = false;
        ClearAllInputHolds();

        if (rotateAnimator != null)
            rotateAnimator.Stop();
        StopMoveAnimators();
        StopAllCoroutines();

        ClearActiveVisuals();
        _activeShape = null;
        _activeSprite = null;
        _orientations = null;

        if (gameUI != null)
            gameUI.Hide();

        if (board != null)
            board.ClearAll();

        if (scoreBoard != null)
            scoreBoard.ResetScore();
        SyncCurrentScoreField();

        if (shapeLibrarySelector != null)
            shapeLibrarySelector.ClearFollowUps();

        _queuedNext = null;
        PrepareQueuedNext();

        if (nextPiecePreview != null)
            nextPiecePreview.Clear();

        if (board == null || board.Border == null)
            return;

        EnsureActiveRoot();
        EnterWaitingToStart();
    }

    /// <summary>冻结俄罗斯方块玩法，显示开始提示。</summary>
    private void EnterWaitingToStart()
    {
        _waitingToStart = true;
        _playing = false;
        _gameOver = false;
        _busy = false;
        _locking = false;
        ClearAllInputHolds();
        ClearActiveVisuals();
        _activeShape = null;

        if (gameUI != null)
            gameUI.ShowStartPrompt();
    }

    /// <summary>空格开始：解除冻结并生成方块。</summary>
    private void BeginPlay()
    {
        _waitingToStart = false;
        _gameOver = false;
        _playing = true;
        ClearAllInputHolds();

        if (gameUI != null)
            gameUI.Hide();

        if (shapeLibrarySelector != null)
            shapeLibrarySelector.RollWaterSessionTints();

        _queuedNext = null;
        PrepareQueuedNext();

        EnsureActiveRoot();
        SpawnNext();
    }

    private void EndGame(string reason)
    {
        TriggerGameOver(reason);
    }

    private void EnsureActiveRoot()
    {
        if (_activeRoot != null)
            return;

        Transform parent = board != null && board.Border != null
            ? board.Border.transform
            : transform;

        var existing = parent.Find("ActivePiece");
        _activeRoot = existing != null
            ? existing
            : new GameObject("ActivePiece").transform;
        _activeRoot.SetParent(parent, false);
        _activeRoot.localScale = Vector3.one;
        _activeRoot.localRotation = Quaternion.identity;
    }

    private void RefreshActiveVisuals(bool snapRoot = true)
    {
        LogFallRotate($"RefreshActiveVisuals snapRoot={snapRoot} fallAnim={FallAnimating} rot={_rotateAnimating}");
        EnsureActiveRoot();
        ClearActiveVisuals();

        if (_activeShape == null || board.Border == null)
            return;

        if (snapRoot)
            SnapVisualToLogic();
        else
            ApplyVisual();

        float cellSize = board.Border.CellSize;
        _activeShape.EnsureCells();

        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!_activeShape.GetCell(lx, ly))
                    continue;

                int bx = PieceX + lx;
                int by = PieceY + ly;
                var go = new GameObject($"Active_{bx}_{by}");
                go.transform.SetParent(_activeRoot, false);
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;

                Vector3 anchor = CellLocal(lx, ly, cellSize);
                go.transform.localPosition = anchor;

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 64 - by;
                TetrisBoard.ApplyPlayfieldMask(sr);
                if (_activeShape.animatedFrames != null && _activeShape.animatedFrames.Length > 1)
                {
                    MaskedSpriteCellVisual.Apply(
                        sr,
                        _activeShape.stampedSprite,
                        _activeShape.animatedMaskSprite,
                        _activeShape.animatedFrames,
                        _activeShape.animatedFps,
                        cellSize,
                        bx,
                        by,
                        board.Border,
                        _activeShape.useAnimatedGrayscaleTint,
                        _activeShape.animatedGrayscaleTintColor);
                }
                else
                {
                    sr.sprite = _activeSprite;
                    TetrisBoard.FitToCellCenteredAt(sr, cellSize, CellLocal(lx, ly, cellSize));
                }

                _activeCells.Add(sr);
            }
        }
    }
    private void SyncActiveCellTransforms(string reason = null)
    {
        if (_activeShape == null || board == null || board.Border == null)
            return;

        EnsureActiveRoot();
        _activeShape.EnsureCells();

        int needed = 0;
        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (_activeShape.GetCell(lx, ly))
                    needed++;
            }
        }

        if (_activeCells.Count != needed)
        {
            LogFallRotate($"Sync reason={reason} countMismatch → RefreshActiveVisuals");
            RefreshActiveVisuals(snapRoot: false);
            return;
        }

        float cellSize = board.Border.CellSize;
        float maxSnap = 0f;
        int index = 0;
        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!_activeShape.GetCell(lx, ly))
                    continue;

                var sr = _activeCells[index];
                if (sr == null)
                {
                    LogFallRotate($"Sync reason={reason} nullCell → RefreshActiveVisuals");
                    RefreshActiveVisuals(snapRoot: false);
                    return;
                }

                Vector3 target = CellLocal(lx, ly, cellSize);
                float snap = (sr.transform.localPosition - target).magnitude;
                if (snap > maxSnap)
                    maxSnap = snap;

                int bx = PieceX + lx;
                int by = PieceY + ly;
                sr.gameObject.name = $"Active_{bx}_{by}";
                if (sr.transform.parent != _activeRoot)
                    sr.transform.SetParent(_activeRoot, false);
                sr.transform.localPosition = target;
                sr.sortingOrder = 64 - by;
                MaskedSpriteCellVisual.RefreshSorting(sr);
                MaskedSpriteCellVisual.ApplyPlayfieldClip(sr);
                MaskedSpriteCellVisual.EnsurePlayfieldTopClip(sr, board.Border, cellSize);
                TetrisBoard.ApplyPlayfieldMask(sr);
                index++;
            }
        }

        bool risky = FallAnimating || _rotateAnimating || maxSnap > 1e-4f;
        if (risky)
        {
            LogFallRotate(
                $"Sync reason={reason} maxSnap={maxSnap:F4} fallAnim={FallAnimating} rot={_rotateAnimating} " +
                $"keepLocals={_fallRotateKeepLocals} ★格子被拉回形状格");
        }
    }

    private void LogFallRotate(string message)
    {
        if (!enableDebugLog || !logFallRotateJitter)
            return;
        Debug.Log($"[FallRotJitter] {message}", this);
    }

    /// <summary>每个格子 Sprite 图层顺序 = 64 - 棋盘 y。</summary>
    private void ApplyActiveCellSortingOrders(int originX, int originY)
    {
        if (_activeShape == null || _activeCells.Count == 0)
            return;

        _activeShape.EnsureCells();
        int index = 0;
        for (int lx = 0; lx < PieceShape.Size; lx++)
        {
            for (int ly = 0; ly < PieceShape.Size; ly++)
            {
                if (!_activeShape.GetCell(lx, ly))
                    continue;

                if (index < _activeCells.Count && _activeCells[index] != null)
                {
                    var sr = _activeCells[index];
                    sr.sortingOrder = 64 - (originY + ly);
                    MaskedSpriteCellVisual.RefreshSorting(sr);
                    MaskedSpriteCellVisual.ApplyPlayfieldClip(sr);
                    if (board != null && board.Border != null)
                        MaskedSpriteCellVisual.EnsurePlayfieldTopClip(sr, board.Border, board.Border.CellSize);
                }

                index++;
            }
        }
    }

    private void ClearActiveVisuals()
    {
        for (int i = 0; i < _activeCells.Count; i++)
        {
            if (_activeCells[i] != null)
                Destroy(_activeCells[i].gameObject);
        }

        _activeCells.Clear();
        ClearActivePieceOrphans();
    }

    /// <summary>销毁 ActivePiece 下未登记在列表中的残留格子。</summary>
    private void ClearActivePieceOrphans()
    {
        if (_activeRoot == null)
            return;

        for (int i = _activeRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = _activeRoot.GetChild(i);
            if (child != null)
                Destroy(child.gameObject);
        }
    }

    public PieceShape DrawNextShape()
    {
        InvalidateQueuedNextIfDrawPoolChanged();

        if (TotalShapeCount() == 0)
        {
            Debug.LogWarning("[GameController] 形状库选择器为空，或未启用任何形状库。", this);
            return null;
        }

        PieceShape shape = null;
        if (shapeLibrarySelector != null)
            shape = shapeLibrarySelector.TakeReadyFollowUp();

        if (shape == null)
        {
            shape = _queuedNext;
            _queuedNext = null;
        }

        if (shape == null && shapeLibrarySelector != null)
            shape = shapeLibrarySelector.CreateWeightedRandomClone();

        if (shape != null && shapeLibrarySelector != null)
            shape = shapeLibrarySelector.EnforceDrawHardCaps(shape);

        if (shape == null)
            return null;

        if (shapeLibrarySelector != null)
            shapeLibrarySelector.NotifyShapeDrawn(shape);

        PrepareQueuedNext();
        return shape;
    }

    /// <summary>预览下一颗：跟随优先，否则为已掷好的随机结果。</summary>
    public PieceShape PeekNextShape()
    {
        InvalidateQueuedNextIfDrawPoolChanged();

        if (TotalShapeCount() == 0)
            return null;

        if (shapeLibrarySelector != null)
        {
            PieceShape follow = shapeLibrarySelector.PeekNextFollowUp();
            if (follow != null)
                return follow;
        }

        PrepareQueuedNext();
        return _queuedNext;
    }

    private void PrepareQueuedNext()
    {
        if (shapeLibrarySelector == null)
        {
            _queuedNext = null;
            return;
        }

        InvalidateQueuedNextIfDrawPoolChanged();

        // 下一抽若必出跟随，不必预先随机
        if (shapeLibrarySelector.PeekNextFollowUp() != null)
        {
            _queuedNext = null;
            return;
        }

        if (_queuedNext == null)
        {
            PieceShape raw = shapeLibrarySelector.CreateWeightedRandomClone();
            _queuedNext = shapeLibrarySelector.EnforceDrawHardCaps(raw);
        }
    }

    /// <summary>测试库开关切换后，丢弃按旧池预抽的下一颗。</summary>
    private void InvalidateQueuedNextIfDrawPoolChanged()
    {
        if (shapeLibrarySelector == null)
            return;

        int version = shapeLibrarySelector.DrawPoolVersion;
        if (_shapeDrawPoolVersion == version)
            return;

        _shapeDrawPoolVersion = version;
        _queuedNext = null;
        RefreshNextPiecePreview();
    }

    private void EnsureShapeLibrariesReady()
    {
        if (shapeLibrarySelector != null)
            shapeLibrarySelector.EnsureReady();
    }

    private int TotalShapeCount() =>
        shapeLibrarySelector != null ? shapeLibrarySelector.TotalShapeCount : 0;

    private void NotifyShapeLibrariesBeforeLock(PieceShape shape, int originX, int originY)
    {
        if (shapeLibrarySelector == null || board == null || shape == null)
            return;

        shapeLibrarySelector.NotifyBeforeLock(board, shape, originX, originY);
    }

    private void PlayLockSfx(PieceShape shape)
    {
        if (audioController == null || shape == null)
            return;

        if (shape.stampedLockSfx != null && shape.stampedLockSfx.Length > 0)
            audioController.PlaySfxRandom(shape.stampedLockSfx);
        else
        {
            shape.EnsureLockSfxPaths();
            audioController.PlaySfxRandomFromPaths(shape.lockSfxPaths);
        }
    }
}
