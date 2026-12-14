using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 同场景开屏状态机：Unity 闪屏（期间预加载）→ 开屏动画 → 等待输入 → 摄像机移到固定游戏位 → 进入游戏。
/// 摄像机位置只在结束开屏后移到游戏状态位置。白色方块抬起时沿曲线放大视野，落下时沿曲线缩小视野，冲击波放出时再沿曲线回到原视野。
/// </summary>
[AddComponentMenu("Tetris/开屏控制器")]
[DefaultExecutionOrder(-500)]
public class SplashOpeningController : MonoBehaviour
{
    public enum OpeningState
    {
        [InspectorName("开屏播放中")]
        SplashPlaying = 0,
        [InspectorName("开屏可继续")]
        SplashReady = 1,
        [InspectorName("切到游戏位")]
        TransitioningToGame = 2,
        [InspectorName("游戏中")]
        Gameplay = 3,
    }

    private static readonly Vector3 GameCameraWorldPosition = new Vector3(0.28f, 0f, -100f);

    private static SplashOpeningController _instance;

    [Header("引用")]
    [ChineseLabel("目标摄像机")]
    [SerializeField] private Camera targetCamera;

    [ChineseLabel("开屏面板")]
    [SerializeField] private SplashOpeningPanel splashPanel;

    [ChineseLabel("方形扩大圈")]
    [SerializeField] private SplashExpandingSquareRings squareRings;

    [Header("调试")]
    [ChineseLabel("调试参数")]
    [SerializeField] private SplashOpeningDebugParams debugParams;

    [Header("开屏")]
    [ChineseLabel("占位动画时长(秒)")]
    [Tooltip("未配置白色方块时使用")]
    [SerializeField, Min(0f)] private float placeholderAnimSeconds = 1.5f;

    [ChineseLabel("长按判定(秒)")]
    [Tooltip("按住多久后出现白色方块；0=按下即出现")]
    [SerializeField, Min(0f)] private float longPressSeconds = 0.15f;

    [ChineseLabel("白方块启用延迟(秒)")]
    [Tooltip("开屏开始后该秒数内禁用白色方块交互与显示")]
    [SerializeField, Min(0f)] private float whiteSquareEnableDelaySeconds = 2f;

    [ChineseLabel("缩小后进入游戏")]
    [Tooltip("开启后：方形圈扩散一段时间后进入游戏态；关闭则停在开屏")]
    [SerializeField] private bool enterGameplayAfterSplash = true;

    [ChineseLabel("圈扩散后进入游戏延迟(秒)")]
    [Tooltip("方形圈开始向外扩散后，再等待该秒数才进入游戏")]
    [SerializeField, Min(0f)] private float enterGameplayAfterRingsDelay = 0.25f;

    [ChineseLabel("进入游戏后关闭开屏(秒)")]
    [Tooltip("进入游戏态后再过该秒数，停止并禁用全部开屏相关功能")]
    [SerializeField, Min(0f)] private float disableSplashAfterGameplaySeconds = 10f;

    [ChineseLabel("冲击波大小倍率")]
    [Tooltip("同时放大三环起始/结束边长与剪贴洞；会同步到方形扩大圈")]
    [SerializeField, Min(0.01f)] private float shockwaveSizeScale = 1f;

    [ChineseLabel("就绪后提示物体（可空）")]
    [SerializeField] private GameObject readyHintObject;

    [Header("摄像机")]
    [ChineseLabel("切到游戏位时长(秒)")]
    [SerializeField, Min(0.01f)] private float cameraPanSeconds = 0.5f;

    [ChineseLabel("切到游戏位曲线")]
    [SerializeField] private AnimationCurve cameraPanCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("抬升视野")]
    [ChineseLabel("抬起时放大视野")]
    [SerializeField] private bool liftViewZoom = true;

    [ChineseLabel("视野放大倍率")]
    [Tooltip("1 为原视野。大于 1 时白色方块抬起会把正交尺寸或视野角放大。")]
    [SerializeField, Min(1f)] private float liftViewZoomScale = 1.18f;

    [ChineseLabel("放大曲线")]
    [Tooltip("横轴时间 0→1，纵轴进度 0→1（原视野→放大视野）")]
    [SerializeField] private AnimationCurve liftViewZoomCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [ChineseLabel("视野缩小倍率")]
    [Tooltip("小于 1。落下过程中视野沿缩小曲线收到这个倍率，贴图缩到 0 并放出冲击波时再沿恢复曲线回到 1。")]
    [SerializeField, Range(0.05f, 1f)] private float liftViewShrinkScale = 0.82f;

    [ChineseLabel("缩小曲线")]
    [Tooltip("横轴时间 0→1，纵轴进度 0→1（当前放大视野→缩小视野）")]
    [SerializeField] private AnimationCurve liftViewShrinkCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [ChineseLabel("恢复时长(秒)")]
    [SerializeField, Min(0.01f)] private float liftViewRestoreSeconds = 0.55f;

    [ChineseLabel("恢复曲线")]
    [Tooltip("横轴时间 0→1，纵轴进度 0→1（缩小视野→原视野）")]
    [SerializeField] private AnimationCurve liftViewRestoreCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("状态（只读）")]
    [ChineseLabel("当前状态")]
    [SerializeField] private OpeningState currentState = OpeningState.SplashPlaying;

    private bool _released;
    private Coroutine _flowCo;
    private Coroutine _disableSplashCo;
    private bool _forceFinishRequested;
    private Vector3 _lastBlockWorldPos;
    private bool _splashFullyDisabled;
    private bool _unitySplashHoldDone;
    private Coroutine _unitySplashCo;
    private bool _liftViewRestCaptured;
    private float _liftViewRestOrtho;
    private float _liftViewRestFov;
    private bool _liftViewDropping;
    private float _liftViewDropFromScale = 1f;
    private bool _liftViewReturning;
    private float _liftViewReturnFromScale;
    private Coroutine _liftViewReturnCo;

    /// <summary>开屏未进入游戏态前，阻挡开始游戏输入。</summary>
    public static bool BlocksGameplay =>
        _instance != null &&
        _instance.isActiveAndEnabled &&
        !_instance._splashFullyDisabled &&
        !_instance._released;

    /// <summary>仍在画 Unity 闪屏（含结束后多留的 0.1s），自定义开屏尚未开播。</summary>
    public static bool IsHoldingUnitySplash =>
        _instance != null &&
        !_instance._unitySplashHoldDone &&
        !_instance._released;

    public OpeningState State => currentState;
    public bool IsReleased => _released;
    public Vector3 GameCameraPosition => GameCameraWorldPosition;
    public SplashOpeningDebugParams DebugParams => debugParams;

    public static SplashOpeningController EnsureOn(GameController host)
    {
        if (host == null)
            return null;

        var existing = FindObjectOfType<SplashOpeningController>();
        if (existing != null)
            return existing;

        // 独立开屏控制器对象（不直接挂在 GameController 上）
        var go = new GameObject("SplashOpening");
        go.transform.SetParent(host.transform, false);
        var controller = go.AddComponent<SplashOpeningController>();
        controller.EnsurePanel();
        return controller;
    }

    /// <summary>确保存在开屏面板子物体。</summary>
    public SplashOpeningPanel EnsurePanel()
    {
        if (splashPanel != null)
            return splashPanel;

        splashPanel = GetComponentInChildren<SplashOpeningPanel>(true);
        if (splashPanel != null)
            return splashPanel;

        var panelGo = new GameObject("开屏面板");
        panelGo.transform.SetParent(transform, false);
        splashPanel = panelGo.AddComponent<SplashOpeningPanel>();

        var contentGo = new GameObject("Content");
        contentGo.transform.SetParent(panelGo.transform, false);
        splashPanel.SetupRoots(panelGo, contentGo.transform);
        EnsureSquareRings();
        return splashPanel;
    }

    /// <summary>确保存在方形扩大圈组件。</summary>
    public SplashExpandingSquareRings EnsureSquareRings()
    {
        if (squareRings == null)
        {
            squareRings = GetComponentInChildren<SplashExpandingSquareRings>(true);
            if (squareRings == null)
            {
                EnsurePanel();
                Transform parent = splashPanel != null ? splashPanel.ContentRoot : transform;
                var go = new GameObject("SquareRings");
                go.transform.SetParent(parent, false);
                squareRings = go.AddComponent<SplashExpandingSquareRings>();
            }
        }

        ApplyShockwaveSizeToRings();
        return squareRings;
    }

    private void ApplyShockwaveSizeToRings()
    {
        if (squareRings == null)
            return;
        squareRings.ShockwaveSizeScale = shockwaveSizeScale;
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Debug.LogWarning("[SplashOpeningController] 场景中已有开屏控制器，忽略重复实例。", this);
            enabled = false;
            return;
        }

        _instance = this;
        _released = false;
        _forceFinishRequested = false;
        ResolveRefs();
        EnsurePanel();
        EnsureSquareRings();
        if (splashPanel != null)
            splashPanel.Hide();
        if (squareRings != null)
            squareRings.Stop();
        SetState(OpeningState.SplashPlaying);
        SetReadyHintVisible(false);

        // 尽早接管 Unity 闪屏绘制，并在闪屏期间预加载自定义开屏
        if (_unitySplashCo == null && !_unitySplashHoldDone)
            _unitySplashCo = StartCoroutine(CoHoldUnitySplashScreen());
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }

    private void Start()
    {
        if (!isActiveAndEnabled)
            return;

        if (debugParams != null && debugParams.SkipSplashOnStart)
        {
            SkipSplashImmediate();
            return;
        }

        if (_unitySplashCo == null && !_unitySplashHoldDone)
            _unitySplashCo = StartCoroutine(CoHoldUnitySplashScreen());

        _flowCo = StartCoroutine(RunStateMachine());
    }

    private void Update()
    {
        if (debugParams == null || !debugParams.EnableDebug)
            return;

        KeyCode finishKey = debugParams.ForceFinishKey;
        if (finishKey != KeyCode.None && Input.GetKeyDown(finishKey))
            RequestForceFinish();

        KeyCode restartKey = debugParams.RestartSplashKey;
        if (restartKey != KeyCode.None && Input.GetKeyDown(restartKey))
            RestartSplash();
    }

    /// <summary>调试：请求立刻结束当前开屏流程。</summary>
    public void RequestForceFinish()
    {
        if (_released)
            return;
        _forceFinishRequested = true;
    }

    /// <summary>调试：跳过开屏并立刻到游戏位。</summary>
    public void SkipSplashImmediate()
    {
        if (_flowCo != null)
        {
            StopCoroutine(_flowCo);
            _flowCo = null;
        }

        if (splashPanel != null)
        {
            splashPanel.Stop();
            splashPanel.Hide();
        }

        if (squareRings != null)
            squareRings.Stop();

        SetReadyHintVisible(false);
        SnapCameraToGame();
        SetState(OpeningState.Gameplay);
        _released = true;
        _forceFinishRequested = false;
        ScheduleDisableSplashAfterGameplay();
    }

    /// <summary>调试：从开屏重新开始。</summary>
    public void RestartSplash()
    {
        if (_flowCo != null)
        {
            StopCoroutine(_flowCo);
            _flowCo = null;
        }

        CancelDisableSplashSchedule();
        _splashFullyDisabled = false;
        if (!isActiveAndEnabled)
            enabled = true;
        gameObject.SetActive(true);

        _released = false;
        _forceFinishRequested = false;
        SetReadyHintVisible(false);
        EnsurePanel();
        if (splashPanel != null)
        {
            splashPanel.gameObject.SetActive(true);
            splashPanel.enabled = true;
        }

        SetState(OpeningState.SplashPlaying);
        _flowCo = StartCoroutine(RunStateMachine());
    }

    private IEnumerator RunStateMachine()
    {
        SetState(OpeningState.SplashPlaying);
        EnsurePanel();
        if (splashPanel != null)
            splashPanel.Hide();

        // 等 Unity 闪屏结束（期间预加载自定义开屏）
        while (!_unitySplashHoldDone && !_forceFinishRequested)
            yield return null;

        // 闪屏刚结束立刻盖住棋盘，避免 APK 上空隙帧露出 Panel 下层
        if (splashPanel != null)
            splashPanel.ShowCoverImmediate();

        // 等开局 Awake/Start 重活过完，再开启动画，避免首几帧掉帧
        yield return null;
        yield return null;

        if (_forceFinishRequested)
        {
            if (enterGameplayAfterSplash)
                yield return FinishToGameplay();
            else
            {
                SetState(OpeningState.SplashReady);
                _forceFinishRequested = false;
                _flowCo = null;
            }
            yield break;
        }

        if (splashPanel != null)
        {
            splashPanel.PrepareHoldInteraction();
            yield return CoHoldThenReleaseDrop();
        }
        else
        {
            float animLeft = ResolveAnimSeconds();
            while (animLeft > 0f && !_forceFinishRequested)
            {
                animLeft -= Time.unscaledDeltaTime;
                yield return null;
            }
        }

        if (_forceFinishRequested)
        {
            if (enterGameplayAfterSplash)
                yield return FinishToGameplay();
            else
            {
                SetState(OpeningState.SplashReady);
                _forceFinishRequested = false;
                _flowCo = null;
            }
            yield break;
        }

        // 方块缩小结束后：方形圈开始扩散，等待指定时间后再进入游戏
        EnsureSquareRings();
        if (squareRings != null && !_forceFinishRequested)
        {
            ApplyShockwaveSizeToRings();
            squareRings.PlayAt(_lastBlockWorldPos, targetCamera != null ? targetCamera : Camera.main);
            SplashWhiteBlock landBlock = splashPanel != null
                ? splashPanel.GetComponentInChildren<SplashWhiteBlock>(true)
                : null;
            if (landBlock != null)
                MobileHaptics.Pulse(landBlock.LandVibrateAmplitude);
        }

        SetReadyHintVisible(false);

        if (enterGameplayAfterSplash)
        {
            float delay = Mathf.Max(0f, enterGameplayAfterRingsDelay);
            float waited = 0f;
            while (waited < delay && !_forceFinishRequested)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            yield return FinishToGameplay(keepSplashAnims: true);
        }
        else
        {
            if (squareRings != null)
                yield return squareRings.WaitUntilFinished();
            SetState(OpeningState.SplashReady);
            _flowCo = null;
        }
    }

    /// <summary>长按出现并保持放大 → 松开播缩小。空格键在 Panel 本地 (0,0,0) 出现，鼠标/触控仍跟指针。</summary>
    private IEnumerator CoHoldThenReleaseDrop()
    {
        if (splashPanel == null)
            yield break;

        float splashElapsed = 0f;
        float holdTimer = 0f;
        bool shown = false;
        float enableDelay = Mathf.Max(0f, whiteSquareEnableDelaySeconds);
        // 锁定期内按住不松：解锁后也不算有效长按，必须先松开再重新按
        bool requirePointerRelease = false;

        while (!_forceFinishRequested)
        {
            splashElapsed += Time.unscaledDeltaTime;
            bool whiteSquareEnabled = splashElapsed >= enableDelay;
            bool spaceHeld = Input.GetKey(KeyCode.Space);
            bool pointerHeld = IsPrimaryPointerHeld();
            bool held = spaceHeld || pointerHeld;

            if (!whiteSquareEnabled)
            {
                if (held)
                    requirePointerRelease = true;
                holdTimer = 0f;
            }
            else if (requirePointerRelease)
            {
                if (!held)
                    requirePointerRelease = false;
                holdTimer = 0f;
            }
            else if (held)
            {
                holdTimer += Time.unscaledDeltaTime;
                // 空格优先：固定在 Panel 本地原点；否则跟鼠标/触控
                Vector3 world = spaceHeld
                    ? GetPanelLocalOriginWorld()
                    : PointerToWorldOnBlockPlane();

                if (!shown && holdTimer >= Mathf.Max(0f, longPressSeconds))
                {
                    if (splashPanel.CanBeginHoldAt(world))
                    {
                        shown = true;
                        _lastBlockWorldPos = world;
                        splashPanel.BeginHoldAt(world);
                    }
                }
                else if (shown)
                {
                    _lastBlockWorldPos = world;
                    splashPanel.UpdateHoldWorldPosition(world);
                    if (!splashPanel.AnyHolding())
                    {
                        // 拖出活动范围：白块已开始坠落
                        BeginLiftViewDrop();
                        break;
                    }
                }

                TickLiftCameraView();
            }
            else
            {
                if (shown)
                {
                    SplashWhiteBlock block = splashPanel.GetComponentInChildren<SplashWhiteBlock>(true);
                    if (block != null)
                        _lastBlockWorldPos = block.transform.position;
                    BeginLiftViewDrop();
                    splashPanel.ReleaseHold();
                    break;
                }

                holdTimer = 0f;
            }

            yield return null;
        }

        if (_forceFinishRequested)
        {
            splashPanel.Stop();
            StopLiftViewReturn();
            RestoreLiftCameraView();
            yield break;
        }

        while (AnyWhiteBlockBusy())
        {
            TickLiftCameraView();
            yield return null;
        }

        BeginLiftViewReturn();
    }

    private bool AnyWhiteBlockBusy()
    {
        if (splashPanel == null)
            return false;

        SplashWhiteBlock[] blocks = splashPanel.GetComponentsInChildren<SplashWhiteBlock>(true);
        for (int i = 0; i < blocks.Length; i++)
        {
            if (blocks[i] != null && (blocks[i].IsPlaying || blocks[i].IsHolding))
                return true;
        }

        return false;
    }

    /// <summary>
    /// 接管并绘制 Unity 闪屏直到结束；期间预加载自定义开屏，结束后立刻进入自定义开屏。
    /// </summary>
    private IEnumerator CoHoldUnitySplashScreen()
    {
        if (_unitySplashHoldDone)
        {
            _unitySplashCo = null;
            yield break;
        }

        if (splashPanel != null)
            splashPanel.Hide();

        bool preloaded = false;
        void TryPreloadSplash()
        {
            if (preloaded)
                return;
            preloaded = true;
            EnsurePanel();
            EnsureSquareRings();
            if (splashPanel != null)
                splashPanel.PreloadSplashVisuals();
            if (squareRings != null)
                squareRings.Preload();
        }

        // 引擎闪屏尚未结束：每帧 Draw，并趁机预加载
        if (!SplashScreen.isFinished)
        {
            TryPreloadSplash();
            while (!SplashScreen.isFinished && !_forceFinishRequested)
            {
                SplashScreen.Draw();
                yield return null;
            }
        }
        else
        {
            TryPreloadSplash();
        }

        SplashScreen.Stop(SplashScreen.StopBehavior.StopImmediate);

        // 引擎闪屏停止后立刻盖遮挡，避免与自定义开屏衔接时闪棋盘
        if (splashPanel != null)
            splashPanel.ShowCoverImmediate();

        _unitySplashHoldDone = true;
        _unitySplashCo = null;
    }

    /// <summary>开屏 Panel 本地 (0,0,0) 的世界坐标。</summary>
    private Vector3 GetPanelLocalOriginWorld()
    {
        if (splashPanel != null)
        {
            GameObject root = splashPanel.PanelRoot;
            if (root != null)
                return root.transform.TransformPoint(Vector3.zero);
        }

        float planeZ = 0f;
        SplashWhiteBlock block = splashPanel != null
            ? splashPanel.GetComponentInChildren<SplashWhiteBlock>(true)
            : null;
        if (block != null)
            planeZ = block.transform.position.z;
        return new Vector3(0f, 0f, planeZ);
    }

    private Vector3 PointerToWorldOnBlockPlane()
    {
        EnsureCamera();
        Camera cam = targetCamera != null ? targetCamera : Camera.main;
        Vector3 screen = GetPrimaryPointerScreenPosition();
        float planeZ = 0f;

        SplashWhiteBlock block = splashPanel != null
            ? splashPanel.GetComponentInChildren<SplashWhiteBlock>(true)
            : null;
        if (block != null)
            planeZ = block.transform.position.z;

        if (cam == null)
            return new Vector3(0f, 0f, planeZ);

        screen.z = Mathf.Abs(cam.transform.position.z - planeZ);
        Vector3 world = cam.ScreenToWorldPoint(screen);
        world.z = planeZ;
        return world;
    }

    private static bool IsPrimaryPointerHeld()
    {
        if (Input.touchCount > 0)
        {
            Touch t = Input.GetTouch(0);
            return t.phase != TouchPhase.Ended && t.phase != TouchPhase.Canceled;
        }

        return Input.GetMouseButton(0);
    }

    private static Vector3 GetPrimaryPointerScreenPosition()
    {
        if (Input.touchCount > 0)
            return Input.GetTouch(0).position;
        return Input.mousePosition;
    }

    private IEnumerator FinishToGameplay(bool keepSplashAnims = false)
    {
        if (!_liftViewReturning)
            RestoreLiftCameraView();

        // 切游戏态时可选保留开屏动画（冲击波圈继续播）
        // keepSplashAnims：标题/边滚不立刻清掉，随冲击波洞 VisibleOutsideMask / 文字排除裁切逐渐消失
        if (!keepSplashAnims)
        {
            if (splashPanel != null)
            {
                splashPanel.Stop();
                splashPanel.Hide();
            }

            if (squareRings != null)
                squareRings.Stop();
        }
        else if (squareRings != null)
        {
            // 圈继续扩散；松开摄像机以免与切到游戏位的平移冲突
            squareRings.ReleaseCameraShake();
        }

        SetState(OpeningState.TransitioningToGame);
        if (debugParams != null && debugParams.InstantCameraSnap)
            SnapCameraToGame();
        else
            yield return CoPanCameraToGame();

        SetState(OpeningState.Gameplay);
        _released = true;
        _forceFinishRequested = false;
        _flowCo = null;
        ScheduleDisableSplashAfterGameplay();
    }

    private void ScheduleDisableSplashAfterGameplay()
    {
        CancelDisableSplashSchedule();
        if (_splashFullyDisabled)
            return;
        _disableSplashCo = StartCoroutine(CoDisableSplashAfterDelay());
    }

    private void CancelDisableSplashSchedule()
    {
        if (_disableSplashCo == null)
            return;
        StopCoroutine(_disableSplashCo);
        _disableSplashCo = null;
    }

    private IEnumerator CoDisableSplashAfterDelay()
    {
        float delay = Mathf.Max(0f, disableSplashAfterGameplaySeconds);
        float waited = 0f;
        while (waited < delay)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }

        _disableSplashCo = null;
        DisableAllSplashFeatures();
    }

    /// <summary>停止并禁用全部开屏相关功能与物体。</summary>
    public void DisableAllSplashFeatures()
    {
        if (_splashFullyDisabled)
            return;

        CancelDisableSplashSchedule();
        if (_flowCo != null)
        {
            StopCoroutine(_flowCo);
            _flowCo = null;
        }

        SetReadyHintVisible(false);

        if (squareRings != null)
            squareRings.Stop();

        if (splashPanel != null)
            splashPanel.DisableAllSplashContent();

        // 停掉控制器下其余开屏组件
        var rings = GetComponentsInChildren<SplashExpandingSquareRings>(true);
        for (int i = 0; i < rings.Length; i++)
        {
            if (rings[i] != null)
                rings[i].Stop();
        }

        var continuous = GetComponentsInChildren<SplashContinuousSquareRings>(true);
        for (int i = 0; i < continuous.Length; i++)
        {
            if (continuous[i] != null)
                continuous[i].Stop();
        }

        var rolling = GetComponentsInChildren<SplashEdgeRollingSquare>(true);
        for (int i = 0; i < rolling.Length; i++)
        {
            if (rolling[i] != null)
                rolling[i].Stop();
        }

        var progress = GetComponentsInChildren<SplashProgressMeetLines>(true);
        for (int i = 0; i < progress.Length; i++)
        {
            if (progress[i] != null)
                progress[i].Stop();
        }

        if (splashPanel != null)
            splashPanel.gameObject.SetActive(false);

        _splashFullyDisabled = true;
        _released = true;
        enabled = false;
    }

    private float ResolveAnimSeconds()
    {
        if (debugParams != null && debugParams.TryGetOverrideAnimSeconds(out float debugSeconds))
            return Mathf.Max(0f, debugSeconds);
        if (splashPanel != null)
            return splashPanel.ResolveFallbackDuration();
        return Mathf.Max(0f, placeholderAnimSeconds);
    }

    /// <summary>仅将摄像机移动到固定游戏状态位置。</summary>
    private IEnumerator CoPanCameraToGame()
    {
        if (!EnsureCamera())
            yield break;

        Transform t = targetCamera.transform;
        Vector3 fromPos = t.position;
        Vector3 toPos = GameCameraWorldPosition;

        float duration = Mathf.Max(0.01f, cameraPanSeconds);
        float elapsed = 0f;
        AnimationCurve curve = cameraPanCurve != null && cameraPanCurve.length > 0
            ? cameraPanCurve
            : AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(elapsed / duration);
            float w = curve.Evaluate(u);
            t.position = Vector3.LerpUnclamped(fromPos, toPos, w);
            yield return null;
        }

        t.position = toPos;
        UiCameraPanState.SnapGameplayRest(targetCamera);
    }

    private void SnapCameraToGame()
    {
        if (!EnsureCamera())
            return;

        targetCamera.transform.position = GameCameraWorldPosition;
        UiCameraPanState.SnapGameplayRest(targetCamera);
    }

    private void SetState(OpeningState next) => currentState = next;

    private void ResolveRefs()
    {
        if (splashPanel == null)
            splashPanel = GetComponentInChildren<SplashOpeningPanel>(true);

        if (squareRings == null)
            squareRings = GetComponentInChildren<SplashExpandingSquareRings>(true);

        EnsureCamera();
    }

    private bool EnsureCamera()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;
        return targetCamera != null;
    }

    private void TickLiftCameraView()
    {
        if (!liftViewZoom || !EnsureCamera())
            return;

        CaptureLiftViewRest();
        float scale;
        if (_liftViewDropping)
        {
            float dropU = ReadViewDropLinear();
            float endScale = Mathf.Clamp(liftViewShrinkScale, 0.05f, 1f);
            float shaped = EvaluateViewCurve(liftViewShrinkCurve, dropU);
            scale = Mathf.Lerp(_liftViewDropFromScale, endScale, shaped);
        }
        else
        {
            float shaped = EvaluateViewCurve(liftViewZoomCurve, ReadViewLiftLinear());
            scale = Mathf.Lerp(1f, Mathf.Max(1f, liftViewZoomScale), shaped);
        }
        if (targetCamera.orthographic)
            targetCamera.orthographicSize = _liftViewRestOrtho * scale;
        else
            targetCamera.fieldOfView = _liftViewRestFov * scale;
    }

    private void CaptureLiftViewRest()
    {
        if (_liftViewRestCaptured || targetCamera == null)
            return;

        _liftViewRestOrtho = targetCamera.orthographicSize;
        _liftViewRestFov = targetCamera.fieldOfView;
        _liftViewRestCaptured = true;
    }

    private void RestoreLiftCameraView()
    {
        if (!_liftViewRestCaptured || !EnsureCamera())
            return;

        if (targetCamera.orthographic)
            targetCamera.orthographicSize = _liftViewRestOrtho;
        else
            targetCamera.fieldOfView = _liftViewRestFov;
        _liftViewRestCaptured = false;
        _liftViewDropping = false;
        _liftViewReturning = false;
    }

    private void BeginLiftViewReturn()
    {
        _liftViewDropping = false;
        if (!liftViewZoom || !_liftViewRestCaptured || !EnsureCamera())
        {
            RestoreLiftCameraView();
            return;
        }

        float endScale = Mathf.Clamp(liftViewShrinkScale, 0.05f, 1f);
        _liftViewReturnFromScale = endScale;
        StopLiftViewReturn();
        _liftViewReturning = true;
        _liftViewReturnCo = StartCoroutine(CoLiftViewReturn());
    }

    private IEnumerator CoLiftViewReturn()
    {
        float dur = Mathf.Max(0.01f, liftViewRestoreSeconds);
        float elapsed = 0f;
        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(elapsed / dur);
            float w = EvaluateViewCurve(liftViewRestoreCurve, u);
            ApplyLiftViewScale(Mathf.Lerp(_liftViewReturnFromScale, 1f, w));
            yield return null;
        }

        ApplyLiftViewScale(1f);
        _liftViewReturning = false;
        _liftViewReturnCo = null;
        _liftViewRestCaptured = false;
    }

    private void StopLiftViewReturn()
    {
        if (_liftViewReturnCo != null)
        {
            StopCoroutine(_liftViewReturnCo);
            _liftViewReturnCo = null;
        }

        _liftViewReturning = false;
    }

    private void ApplyLiftViewScale(float scale)
    {
        if (!EnsureCamera() || !_liftViewRestCaptured)
            return;

        if (targetCamera.orthographic)
            targetCamera.orthographicSize = _liftViewRestOrtho * scale;
        else
            targetCamera.fieldOfView = _liftViewRestFov * scale;
    }

    private float ReadViewLiftLinear()
    {
        return ReadWhiteBlockValue(block => block.ViewLiftLinear01);
    }

    private float ReadViewDropLinear()
    {
        return ReadWhiteBlockValue(block => block.ViewDropLinear01);
    }

    private float ReadWhiteBlockValue(System.Func<SplashWhiteBlock, float> read)
    {
        float value = 0f;
        if (splashPanel == null || read == null)
            return value;

        SplashWhiteBlock[] blocks = splashPanel.GetComponentsInChildren<SplashWhiteBlock>(true);
        for (int i = 0; i < blocks.Length; i++)
        {
            if (blocks[i] == null)
                continue;
            value = Mathf.Max(value, read(blocks[i]));
        }

        return value;
    }

    private static float EvaluateViewCurve(AnimationCurve curve, float u)
    {
        AnimationCurve source = curve != null && curve.length > 0
            ? curve
            : AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        return Mathf.Clamp01(source.Evaluate(Mathf.Clamp01(u)));
    }

    private void BeginLiftViewDrop()
    {
        if (!liftViewZoom)
            return;

        float liftU = ReadViewLiftLinear();
        float shaped = EvaluateViewCurve(liftViewZoomCurve, liftU);
        _liftViewDropFromScale = Mathf.Lerp(1f, Mathf.Max(1f, liftViewZoomScale), shaped);
        _liftViewDropping = liftU > 0.0001f;
    }

    private void SetReadyHintVisible(bool visible)
    {
        if (readyHintObject != null)
            readyHintObject.SetActive(visible);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (placeholderAnimSeconds < 0f)
            placeholderAnimSeconds = 0f;
        if (longPressSeconds < 0f)
            longPressSeconds = 0f;
        if (whiteSquareEnableDelaySeconds < 0f)
            whiteSquareEnableDelaySeconds = 0f;
        if (enterGameplayAfterRingsDelay < 0f)
            enterGameplayAfterRingsDelay = 0f;
        if (disableSplashAfterGameplaySeconds < 0f)
            disableSplashAfterGameplaySeconds = 0f;
        if (shockwaveSizeScale < 0.01f)
            shockwaveSizeScale = 0.01f;
        ApplyShockwaveSizeToRings();
        if (cameraPanSeconds < 0.01f)
            cameraPanSeconds = 0.01f;
        if (liftViewZoomScale < 1f)
            liftViewZoomScale = 1f;
        liftViewShrinkScale = Mathf.Clamp(liftViewShrinkScale, 0.05f, 1f);
        if (liftViewRestoreSeconds < 0.01f)
            liftViewRestoreSeconds = 0.01f;
        if (liftViewZoomCurve == null || liftViewZoomCurve.length == 0)
            liftViewZoomCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        if (liftViewShrinkCurve == null || liftViewShrinkCurve.length == 0)
            liftViewShrinkCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        if (liftViewRestoreCurve == null || liftViewRestoreCurve.length == 0)
            liftViewRestoreCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        if (cameraPanCurve == null || cameraPanCurve.length == 0)
            cameraPanCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    }
#endif
}
